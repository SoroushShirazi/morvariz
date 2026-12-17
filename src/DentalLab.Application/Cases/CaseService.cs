// M06: dental case intake + prescription lifecycle (REQ-CSE-01..09, D07 slices).
// Reads need cases.read; intake cases.create; edits cases.update; cancel cases.cancel;
// accept/reject orders.approve; assign cases.assign. Every mutation is audited and recorded
// in case history (events); post-accept changes are immutable revisions (REQ-CSE-05).
// Snapshots at accept immunize the case against later catalog/price edits (REQ-CSE-04).
// Rush affects queue priority only — pricing weight needs commercial policy (OQ-B03 OPEN),
// so no surcharge is invented here.

using System.Text.Json;
using DentalLab.Application.Audit;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Catalog.Ports;
using DentalLab.Application.Common;
using DentalLab.Application.Crm.Ports;
using DentalLab.Application.Files.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Notifications;
using DentalLab.Application.Portal;
using DentalLab.Application.Enterprise;
using DentalLab.Application.Quality.Ports;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;
using DentalLab.Domain.Organization;
using DentalLab.Domain.Quality;

namespace DentalLab.Application.Cases;

public sealed record CaseCancelPreview(decimal Amount, string Currency, string Note);

public sealed class CaseService(
    ICaseStore cases,
    ICaseLineStore lines,
    ICaseHistoryStore history,
    IClinicStore clinics,
    IDentistStore dentists,
    ICatalogStore catalog,
    IPriceListStore prices,
    IOrganizationStore orgs,
    IMembershipStore memberships,
    IAssetStore assets,
    ICaseAssetLinkStore caseAssets,
    NotificationService notifications,
    ICaseTrackingRealtimePublisher trackingRealtime,
    ICaseTrackingNotifier trackingNotifier,
    IQualityReleaseStore qualityReleases,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock,
    Integration.DeliveryService partnerEvents)
{
    /// <summary>Workflow version bound into accept snapshots (REQ-CSE-04).</summary>
    public const int CurrentWorkflowVersion = 1;

    /// <summary>Phase 45: clinic-scoped dentist intake. A portal membership
    /// holding portal.orders.create may create/edit/submit ONLY drafts of its
    /// own scope clinic. The scope clinic always comes from the server-side
    /// scope, never from a client payload.</summary>
    private static bool CanPortalIntake(MembershipContext ctx, Guid clinicId) =>
        ctx.Has("portal.orders.create") && ctx.PortalClinicId.HasValue && ctx.PortalClinicId.Value == clinicId;

    public async Task<Result<(Guid CaseId, IReadOnlyList<DuplicateSuspicion> Warnings, bool Replay)>> CreateAsync(
        MembershipContext ctx, Guid clinicId, Guid? dentistId, string patientRef,
        string priority, DateOnly? dueDate, string? notes,
        IReadOnlyList<CaseLineInput> lineInputs, Guid? branchId = null, string? idempotencyKey = null, CancellationToken ct = default)
    {
        if (!ctx.Has("cases.create") && !CanPortalIntake(ctx, clinicId))
            return Result<(Guid, IReadOnlyList<DuplicateSuspicion>, bool)>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<(Guid, IReadOnlyList<DuplicateSuspicion>, bool)>.Fail(writable.Error);
        // A10: client idempotency keys are opaque, trimmed, max 100 chars.
        idempotencyKey = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim();
        if (idempotencyKey is not null && idempotencyKey.Length > 100)
            return Result<(Guid, IReadOnlyList<DuplicateSuspicion>, bool)>.Fail(Errors.Validation("Idempotency key is limited to 100 characters."));

        var clinic = await clinics.GetAsync(clinicId, ct);
        if (clinic is null || clinic.OrgId != ctx.OrgId)
            return Result<(Guid, IReadOnlyList<DuplicateSuspicion>, bool)>.Fail(Errors.NotFound("clinic", clinicId.ToString()));
        if (!clinic.IsActive)
            return Result<(Guid, IReadOnlyList<DuplicateSuspicion>, bool)>.Fail(Errors.Validation("Cases cannot be opened for a deactivated clinic."));

        if (dentistId.HasValue)
        {
            var dentist = await dentists.GetAsync(dentistId.Value, ct);
            if (dentist is null || dentist.OrgId != ctx.OrgId || dentist.ClinicId != clinicId)
                return Result<(Guid, IReadOnlyList<DuplicateSuspicion>, bool)>.Fail(Errors.NotFound("dentist", dentistId.Value.ToString()));
            if (!dentist.IsActive)
                return Result<(Guid, IReadOnlyList<DuplicateSuspicion>, bool)>.Fail(Errors.Validation("Cases cannot reference a deactivated dentist."));
        }

        if (branchId.HasValue)
        {
            var branch = await orgs.GetBranchAsync(branchId.Value, ct);
            if (branch is null || branch.OrgId != ctx.OrgId)
                return Result<(Guid, IReadOnlyList<DuplicateSuspicion>, bool)>.Fail(Errors.NotFound("branch", branchId.Value.ToString()));
            if (!branch.IsActive)
                return Result<(Guid, IReadOnlyList<DuplicateSuspicion>, bool)>.Fail(Errors.Validation("Cases cannot be assigned to an inactive branch."));
        }
        // Feature 43: branch-scoped members can only create cases in their own branch.
        if (BranchScope.IsScoped(ctx) && branchId != ctx.BranchId)
            return Result<(Guid, IReadOnlyList<DuplicateSuspicion>, bool)>.Fail(Errors.Forbidden(
                "Branch-scoped members can only create cases in their own branch."));

        patientRef = (patientRef ?? string.Empty).Trim();
        if (patientRef.Length < 1 || patientRef.Length > 100)
            return Result<(Guid, IReadOnlyList<DuplicateSuspicion>, bool)>.Fail(Errors.Validation("Patient reference is required (1-100 characters, opaque)."));

        if (!Enum.TryParse<CasePriority>(priority, ignoreCase: true, out var prio))
            return Result<(Guid, IReadOnlyList<DuplicateSuspicion>, bool)>.Fail(Errors.Validation("Priority must be Normal or Rush."));

        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        if (dueDate.HasValue && dueDate.Value < today)
            return Result<(Guid, IReadOnlyList<DuplicateSuspicion>, bool)>.Fail(Errors.Validation("Due date cannot be in the past."));

        notes = BlankToNull(notes);
        if (notes is not null && notes.Length > 2000)
            return Result<(Guid, IReadOnlyList<DuplicateSuspicion>, bool)>.Fail(Errors.Validation("Notes are limited to 2000 characters."));

        if (lineInputs is null || lineInputs.Count == 0)
            return Result<(Guid, IReadOnlyList<DuplicateSuspicion>, bool)>.Fail(Errors.Validation("At least one case line is required."));
        if (lineInputs.Count > 64)
            return Result<(Guid, IReadOnlyList<DuplicateSuspicion>, bool)>.Fail(Errors.Validation("A case holds at most 64 lines."));

        foreach (var input in lineInputs)
        {
            var lineError = await ValidateLineAsync(ctx.OrgId, input, ct);
            if (lineError is not null)
                return Result<(Guid, IReadOnlyList<DuplicateSuspicion>, bool)>.Fail(lineError);
        }

        // A10: idempotent intake — a retried request with a known key returns the
        // original case instead of a duplicate. A reused key with different order
        // content is a crossed request (409), never a silent replay.
        if (idempotencyKey is not null)
        {
            var prior = await cases.FindByIdempotencyKeyAsync(ctx.OrgId, idempotencyKey, ct);
            if (prior is not null)
            {
                var priorCheck = await VerifyIdempotencySignatureAsync(
                    ctx.OrgId, prior, clinicId, dentistId, patientRef, lineInputs, branchId, priority, dueDate, ct);
                if (priorCheck.IsFailure)
                    return Result<(Guid, IReadOnlyList<DuplicateSuspicion>, bool)>.Fail(priorCheck.Error);
                var priorTeeth = lineInputs.Select(l => l.Tooth.Trim()).ToList();
                var priorWarnings = await FindDuplicatesAsync(ctx.OrgId, prior.CaseId, clinicId, patientRef, priorTeeth, ct);
                return Result<(Guid, IReadOnlyList<DuplicateSuspicion>, bool)>.Ok((prior.CaseId, priorWarnings, true));
            }
        }

        var kase = new Case
        {
            OrgId = ctx.OrgId,
            CaseNumber = await NextCaseNumberAsync(ctx.OrgId, ct),
            Status = CaseStatus.Draft,
            ClinicId = clinicId,
            DentistId = dentistId,
            PatientRef = patientRef,
            Priority = prio,
            DueDate = dueDate,
            Notes = notes,
            BranchId = branchId,
            IdempotencyKey = idempotencyKey,
            CreatedByMembershipId = ctx.MembershipId,
            WorkflowVersion = CurrentWorkflowVersion,
            CreatedAtUtc = clock.UtcNow
        };
        await cases.AddAsync(kase, ct);
        foreach (var input in lineInputs)
        {
            var createLine = new CaseLine
            {
                OrgId = ctx.OrgId,
                CaseId = kase.CaseId,
                CatalogItemId = input.CatalogItemId,
                Tooth = input.Tooth.Trim(),
                Shade = input.Shade.Trim(),
                Material = BlankToNull(input.Material),
                Quantity = input.Quantity,
                Notes = BlankToNull(input.Notes),
                CreatedAtUtc = clock.UtcNow
            };
            ApplyDentalFields(createLine, input);
            await lines.AddAsync(createLine, ct);
        }

        try { await uow.SaveChangesAsync(ct); }
        catch (UniqueIndexConflictException ex) when (ex.IndexName == "UX_Case_Org_Key")
        {
            // Idempotency-key race: a duplicate request committed first. Re-read
            // by key — a missing row here means the index report was stale, so
            // fail closed instead of inventing a case id.
            if (idempotencyKey is null)
                return Result<(Guid, IReadOnlyList<DuplicateSuspicion>, bool)>.Fail(Errors.Conflict("Case changed concurrently; refresh and retry."));
            var raced = await cases.FindByIdempotencyKeyAsync(ctx.OrgId, idempotencyKey, ct);
            if (raced is null)
                return Result<(Guid, IReadOnlyList<DuplicateSuspicion>, bool)>.Fail(Errors.Conflict("Case changed concurrently; refresh and retry."));
            var racedCheck = await VerifyIdempotencySignatureAsync(
                ctx.OrgId, raced, clinicId, dentistId, patientRef, lineInputs, branchId, priority, dueDate, ct);
            if (racedCheck.IsFailure)
                return Result<(Guid, IReadOnlyList<DuplicateSuspicion>, bool)>.Fail(racedCheck.Error);
            var racedTeeth = lineInputs.Select(l => l.Tooth.Trim()).ToList();
            var racedWarnings = await FindDuplicatesAsync(ctx.OrgId, raced.CaseId, clinicId, patientRef, racedTeeth, ct);
            return Result<(Guid, IReadOnlyList<DuplicateSuspicion>, bool)>.Ok((raced.CaseId, racedWarnings, true));
        }
        catch (UniqueIndexConflictException ex) when (ex.IndexName == "UX_Case_Org_Number")
        {
            // Case-number race (unique index): retry with a freshly counted number.
            // One retry covered 2-way races; bursts need a bounded loop. Each attempt
            // re-reads the count, so colliding writers spread across numbers instead
            // of piling on the same candidate. The budget stays small and failure
            // stays an explicit, actionable 409 — never a silent duplicate.
            // (UniqueIndexConflictException derives from ConcurrencyConflictException,
            // so the old generic catch already fired — this explicit branch documents
            // the index contract and keeps RowVersion losses on the path below.)
            const int MaxNumberAttempts = 8;
            var saved = false;
            for (var attempt = 1; attempt < MaxNumberAttempts && !saved; attempt++)
            {
                // Stagger colliding writers: recounts only diverge once a winner
                // commits, so back off briefly to let a commit land. Bounded and
                // cancellable; the happy path never waits.
                await Task.Delay(TimeSpan.FromMilliseconds(20 * attempt), ct);
                kase.CaseNumber = await NextCaseNumberAsync(ctx.OrgId, ct, attempt);
                try { await uow.SaveChangesAsync(ct); saved = true; }
                catch (UniqueIndexConflictException inner) when (inner.IndexName == "UX_Case_Org_Number") { /* next attempt recounts */ }
                catch (ConcurrencyConflictException) { break; }
            }
            if (!saved)
                return Result<(Guid, IReadOnlyList<DuplicateSuspicion>, bool)>.Fail(Errors.Conflict("Case number collided concurrently; retry the intake."));
        }
        catch (ConcurrencyConflictException)
        {
            return Result<(Guid, IReadOnlyList<DuplicateSuspicion>, bool)>.Fail(Errors.Conflict("Case changed concurrently; refresh and retry."));
        }

        var teeth = lineInputs.Select(l => l.Tooth.Trim()).ToList();
        var warnings = await FindDuplicatesAsync(ctx.OrgId, kase.CaseId, clinicId, patientRef, teeth, ct);
        await AddEventAsync(ctx, kase.CaseId, "case.created",
            warnings.Count > 0 ? $"duplicate-suspicion: {warnings.Count} open case(s)" : null, ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "case.created",
            "case", kase.CaseId.ToString(), "success", detail: kase.CaseNumber, ct: ct);
        return Result<(Guid, IReadOnlyList<DuplicateSuspicion>, bool)>.Ok((kase.CaseId, warnings, false));
    }

    /// <summary>Idempotency signature: a replayed key must describe the same
    /// order (clinic + dentist + branch + priority + due-date + opaque patient
    /// ref + line identity). Notes are free text and excluded. Anything else is
    /// a crossed request and fails instead of returning the wrong case.</summary>
    private async Task<Result> VerifyIdempotencySignatureAsync(
        Guid orgId, Case prior, Guid clinicId, Guid? dentistId, string patientRef,
        IReadOnlyList<CaseLineInput> lineInputs, Guid? branchId, string priority,
        DateOnly? dueDate, CancellationToken ct)
    {
        if (prior.ClinicId != clinicId
            || prior.DentistId != dentistId
            || prior.BranchId != branchId
            || !string.Equals(prior.Priority.ToString(), (priority ?? string.Empty).Trim(), StringComparison.OrdinalIgnoreCase)
            || prior.DueDate != dueDate
            || !string.Equals(prior.PatientRef, (patientRef ?? string.Empty).Trim(), StringComparison.Ordinal))
            return Result.Fail(Errors.Conflict("This idempotency key was already used for a different order."));
        var priorLines = await lines.ListByCaseAsync(orgId, prior.CaseId, ct);
        string Sig(CaseLine l) => $"{l.CatalogItemId:N}|{l.Tooth}|{l.Quantity}";
        string InSig(CaseLineInput l) => $"{l.CatalogItemId:N}|{l.Tooth.Trim()}|{l.Quantity}";
        var want = lineInputs.Select(InSig).OrderBy(s => s, StringComparer.Ordinal).ToList();
        var have = priorLines.Where(l => l.Status == CaseLineStatus.Active).Select(Sig).OrderBy(s => s, StringComparer.Ordinal).ToList();
        if (!want.SequenceEqual(have, StringComparer.Ordinal))
            return Result.Fail(Errors.Conflict("This idempotency key was already used for a different order."));
        return Result.Ok();
    }

    public async Task<Result> SubmitAsync(MembershipContext ctx, Guid caseId, CancellationToken ct = default)
    {
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("case", caseId.ToString()));
        var branchDenial = BranchScope.RequireBranchAccess(ctx, kase.BranchId);
        if (branchDenial is not null) return Result.Fail(branchDenial);
        if (!ctx.Has("cases.update") && !CanPortalIntake(ctx, kase.ClinicId))
            return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        if (kase.Status != CaseStatus.Draft)
            return Result.Fail(Errors.Conflict($"Only draft cases can be submitted (current: {kase.Status})."));

        kase.Status = CaseStatus.Submitted;
        kase.SubmittedAtUtc = clock.UtcNow;
        await cases.UpdateAsync(kase, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result.Fail(Errors.Conflict("Case changed concurrently; refresh and retry.")); }
        await partnerEvents.FanOutAsync(ctx.OrgId,
            Domain.Integration.PartnerEventTypes.PrescriptionSubmitted, $"case:{caseId:N}:Submitted", kase.CaseNumber,
            JsonSerializer.Serialize(new { caseNumber = kase.CaseNumber, status = "Submitted" }), ct);
        await AddEventAsync(ctx, caseId, "case.submitted", null, ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "case.submitted",
            "case", caseId.ToString(), "success", ct: ct);
        return Result.Ok();
    }

    public async Task<Result> AcceptAsync(MembershipContext ctx, Guid caseId, CancellationToken ct = default)
    {
        if (!ctx.Has("orders.approve")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("case", caseId.ToString()));
        var branchDenialAccept = BranchScope.RequireBranchAccess(ctx, kase.BranchId);
        if (branchDenialAccept is not null) return Result.Fail(branchDenialAccept);
        if (kase.Status != CaseStatus.Submitted)
            return Result.Fail(Errors.Conflict($"Only submitted cases can be accepted (current: {kase.Status})."));

        var caseLines = await lines.ListByCaseAsync(ctx.OrgId, caseId, ct);
        var active = caseLines.Where(l => l.Status == CaseLineStatus.Active).ToList();
        if (active.Count == 0)
            return Result.Fail(Errors.Validation("Cases without active lines cannot be accepted."));

        // REQ-CSE-04: bind workflow version + snapshot clinic/dentist/catalog/price/tooth state.
        var acceptDate = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var snapshotLines = new List<object>();
        foreach (var line in active)
        {
            var item = await catalog.GetAsync(line.CatalogItemId, ct);
            if (item is null || item.OrgId != ctx.OrgId || !item.IsActive)
                return Result.Fail(Errors.Validation($"Line tooth {line.Tooth} references an unavailable catalog item."));
            var (price, currency, basis) = await ResolvePriceAsync(ctx.OrgId, kase.ClinicId, item, acceptDate, ct);
            line.SnapshotUnitPrice = price;
            line.SnapshotCurrency = currency;
            line.SnapshotItemName = item.Name;
            line.SnapshotItemCode = item.Code;
            await lines.UpdateAsync(line, ct);
            snapshotLines.Add(new
            {
                tooth = line.Tooth, shade = line.Shade, material = line.Material,
                quantity = line.Quantity, itemCode = item.Code, itemName = item.Name,
                unitPrice = price, currency, basis
            });
        }

        var clinic = await clinics.GetAsync(kase.ClinicId, ct);
        string? dentistName = null;
        if (kase.DentistId.HasValue)
            dentistName = (await dentists.GetAsync(kase.DentistId.Value, ct))?.FullName;
        kase.WorkflowVersion = CurrentWorkflowVersion;
        kase.AcceptedSnapshotJson = JsonSerializer.Serialize(new
        {
            workflowVersion = CurrentWorkflowVersion,
            acceptedAt = clock.UtcNow,
            clinic = new { id = kase.ClinicId, name = clinic?.Name },
            dentist = kase.DentistId.HasValue ? new { id = kase.DentistId.Value, name = dentistName } : null,
            lines = snapshotLines
        });
        kase.Status = CaseStatus.Accepted;
        kase.DecidedAtUtc = clock.UtcNow;
        await cases.UpdateAsync(kase, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result.Fail(Errors.Conflict("Case changed concurrently; refresh and retry.")); }
        await partnerEvents.FanOutAsync(ctx.OrgId,
            Domain.Integration.PartnerEventTypes.CaseStatusChanged, $"case:{caseId:N}:Accepted", kase.CaseNumber,
            JsonSerializer.Serialize(new { caseNumber = kase.CaseNumber, status = "Accepted" }), ct);
        await AddEventAsync(ctx, caseId, "case.accepted", $"workflow v{CurrentWorkflowVersion}, {active.Count} line(s)", ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "case.accepted",
            "case", caseId.ToString(), "success", ct: ct);
        return Result.Ok();
    }

    public async Task<Result> RejectAsync(
        MembershipContext ctx, Guid caseId, string reason, CancellationToken ct = default)
    {
        if (!ctx.Has("orders.approve")) return Result.Fail(Errors.Forbidden());
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length < 3)
            return Result.Fail(Errors.Validation("A reason is required."));
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("case", caseId.ToString()));
        var branchDenialReject = BranchScope.RequireBranchAccess(ctx, kase.BranchId);
        if (branchDenialReject is not null) return Result.Fail(branchDenialReject);
        if (kase.Status != CaseStatus.Submitted)
            return Result.Fail(Errors.Conflict($"Only submitted cases can be rejected (current: {kase.Status})."));

        kase.Status = CaseStatus.Rejected;
        kase.DecidedAtUtc = clock.UtcNow;
        await cases.UpdateAsync(kase, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result.Fail(Errors.Conflict("Case changed concurrently; refresh and retry.")); }
        await partnerEvents.FanOutAsync(ctx.OrgId,
            Domain.Integration.PartnerEventTypes.CaseStatusChanged, $"case:{caseId:N}:Rejected", kase.CaseNumber,
            JsonSerializer.Serialize(new { caseNumber = kase.CaseNumber, status = "Rejected" }), ct);
        await AddEventAsync(ctx, caseId, "case.rejected", reason.Trim(), ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "case.rejected",
            "case", caseId.ToString(), "success", reason: reason.Trim(), ct: ct);
        return Result.Ok();
    }

    /// <summary>
    /// Draft correction (incomplete-flow): header + full line replacement while still a Draft.
    /// Pre-accept changes are corrections, not revisions (REQ-CSE-05 governs post-accept only).
    /// </summary>
    /// <summary>
    /// Adds one treatment/order line to a draft case (the patient's lab order). Kept separate from
    /// UpdateDraftAsync so a single tooth can be added without resending the whole line set.
    /// Duplicate (same tooth + catalog item among active lines) is a 409, not a silent second row.
    /// </summary>
    public async Task<Result<CaseLineDetails>> AddLineAsync(
        MembershipContext ctx, Guid caseId, CaseLineInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("cases.update")) return Result<CaseLineDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CaseLineDetails>.Fail(writable.Error);

        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<CaseLineDetails>.Fail(Errors.NotFound("case", caseId.ToString()));
        var branchDenialAddLine = BranchScope.RequireBranchAccess(ctx, kase.BranchId);
        if (branchDenialAddLine is not null) return Result<CaseLineDetails>.Fail(branchDenialAddLine);
        if (kase.Status != CaseStatus.Draft)
            return Result<CaseLineDetails>.Fail(Errors.Conflict("Only draft cases can accept new lines (use revision after submit)."));

        var lineError = await ValidateLineAsync(ctx.OrgId, input, ct);
        if (lineError is not null) return Result<CaseLineDetails>.Fail(lineError);

        var existing = await lines.ListByCaseAsync(ctx.OrgId, caseId, ct);
        if (existing.Count >= 64)
            return Result<CaseLineDetails>.Fail(Errors.Validation("A case holds at most 64 lines."));
        if (existing.Any(l => l.Status == CaseLineStatus.Active
                              && string.Equals((l.Tooth ?? string.Empty).Trim(), (input.Tooth ?? string.Empty).Trim(), StringComparison.Ordinal)
                              && l.CatalogItemId == input.CatalogItemId))
            return Result<CaseLineDetails>.Fail(Errors.Conflict("This tooth already has an active line for that catalog item."));

        var line = new CaseLine
        {
            CaseLineId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            CaseId = caseId,
            CatalogItemId = input.CatalogItemId,
            Tooth = (input.Tooth ?? string.Empty).Trim(),
            Shade = input.Shade.Trim(),
            Material = BlankToNull(input.Material),
            Quantity = input.Quantity,
            Notes = BlankToNull(input.Notes),
            Status = CaseLineStatus.Active,
            CreatedAtUtc = clock.UtcNow
        };
        ApplyDentalFields(line, input);
        await lines.AddAsync(line, ct);
        await history.AddEventAsync(new CaseEvent
        {
            OrgId = ctx.OrgId,
            CaseId = caseId,
            Action = "case.line-added",
            ActorMembershipId = ctx.MembershipId,
            Detail = $"{input.Tooth} · {input.Shade}",
            CreatedAtUtc = clock.UtcNow
        }, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        {
            // Parallel duplicate won the race at the unique index: same 409 as the pre-check.
            return Result<CaseLineDetails>.Fail(Errors.Conflict("This tooth already has an active line for that catalog item."));
        }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "case.line-added",
            "case", caseId.ToString(), "success", detail: $"{input.Tooth} · {input.Shade}", ct: ct);
        return Result<CaseLineDetails>.Ok(ToLineDetails(line));
    }

    /// <summary>Draft edit (header + full line replacement). expectedRowVersion is the
    /// optional base64 token the caller read; a stale token is rejected as a 409 conflict.</summary>
    public async Task<Result> UpdateDraftAsync(
        MembershipContext ctx, Guid caseId, string patientRef, string priority,
        DateOnly? dueDate, string? notes, Guid? dentistId,
        IReadOnlyList<CaseLineInput> lineInputs, CancellationToken ct = default,
        string? expectedRowVersion = null)
    {
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("case", caseId.ToString()));
        var branchDenialDraft = BranchScope.RequireBranchAccess(ctx, kase.BranchId);
        if (branchDenialDraft is not null) return Result.Fail(branchDenialDraft);
        if (!ctx.Has("cases.update") && !CanPortalIntake(ctx, kase.ClinicId))
            return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        if (kase.Status != CaseStatus.Draft)
            return Result.Fail(Errors.Conflict("Only draft cases can be edited (use revision after submit)."));

        // Optional optimistic concurrency: a caller that read a version must still hold it,
        // otherwise a concurrent edit would be silently overwritten (last write wins).
        // EF's own rowversion check still guards the save below (race after this read).
        if (!RowVersionCodec.Matches(expectedRowVersion, kase.RowVersion))
            return Result.Fail(Errors.Conflict("This case changed in another session; reload before saving."));

        patientRef = (patientRef ?? string.Empty).Trim();
        if (patientRef.Length < 1 || patientRef.Length > 100)
            return Result.Fail(Errors.Validation("Patient reference is required (1-100 characters, opaque)."));
        if (!Enum.TryParse<CasePriority>(priority, ignoreCase: true, out var prio))
            return Result.Fail(Errors.Validation("Priority must be Normal or Rush."));
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        if (dueDate.HasValue && dueDate.Value < today)
            return Result.Fail(Errors.Validation("Due date cannot be in the past."));
        notes = BlankToNull(notes);
        if (notes is not null && notes.Length > 2000)
            return Result.Fail(Errors.Validation("Notes are limited to 2000 characters."));
        if (lineInputs is null || lineInputs.Count == 0)
            return Result.Fail(Errors.Validation("At least one case line is required."));
        if (lineInputs.Count > 64)
            return Result.Fail(Errors.Validation("A case holds at most 64 lines."));
        foreach (var input in lineInputs)
        {
            var lineError = await ValidateLineAsync(ctx.OrgId, input, ct);
            if (lineError is not null) return Result.Fail(lineError);
        }
        if (dentistId.HasValue)
        {
            var dentist = await dentists.GetAsync(dentistId.Value, ct);
            if (dentist is null || dentist.OrgId != ctx.OrgId || dentist.ClinicId != kase.ClinicId)
                return Result.Fail(Errors.NotFound("dentist", dentistId.Value.ToString()));
            if (!dentist.IsActive)
                return Result.Fail(Errors.Validation("Cases cannot reference a deactivated dentist."));
        }

        kase.PatientRef = patientRef;
        kase.Priority = prio;
        kase.DueDate = dueDate;
        kase.Notes = notes;
        kase.DentistId = dentistId;
        await cases.UpdateAsync(kase, ct);

        var existing = await lines.ListByCaseAsync(ctx.OrgId, caseId, ct);
        foreach (var old in existing)
            await lines.RemoveAsync(old, ct);
        foreach (var input in lineInputs)
        {
            var draftLine = new CaseLine
            {
                OrgId = ctx.OrgId,
                CaseId = caseId,
                CatalogItemId = input.CatalogItemId,
                Tooth = input.Tooth.Trim(),
                Shade = input.Shade.Trim(),
                Material = BlankToNull(input.Material),
                Quantity = input.Quantity,
                Notes = BlankToNull(input.Notes),
                CreatedAtUtc = clock.UtcNow
            };
            ApplyDentalFields(draftLine, input);
            await lines.AddAsync(draftLine, ct);
        }
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result.Fail(Errors.Conflict("Case changed concurrently; refresh and retry.")); }
        await AddEventAsync(ctx, caseId, "case.draft-updated", $"{lineInputs.Count} line(s)", ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "case.draft-updated",
            "case", caseId.ToString(), "success", ct: ct);
        return Result.Ok();
    }

    /// <summary>
    /// MP22: controlled correction of a Submitted case during intake review.
    /// Keeps the case Submitted (no silent acceptance), records an immutable
    /// revision, and preserves the original submission in CaseRevisions/audit.
    /// </summary>
    public async Task<Result> CorrectSubmittedIntakeAsync(
        MembershipContext ctx, Guid caseId, string patientRef, string priority,
        DateOnly? dueDate, string? notes, IReadOnlyList<CaseLineInput> lineInputs,
        string reason, CancellationToken ct = default)
    {
        if (!ctx.Has("cases.update")) return Result.Fail(Errors.Forbidden());
        reason = (reason ?? string.Empty).Trim();
        if (reason.Length is < 3 or > 500)
            return Result.Fail(Errors.Validation("A correction reason of 3-500 characters is required."));
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("case", caseId.ToString()));
        var branchDenialCorrect = BranchScope.RequireBranchAccess(ctx, kase.BranchId);
        if (branchDenialCorrect is not null) return Result.Fail(branchDenialCorrect);
        if (kase.Status != CaseStatus.Submitted)
            return Result.Fail(Errors.Conflict("Intake corrections apply only to Submitted cases."));

        patientRef = (patientRef ?? string.Empty).Trim();
        if (patientRef.Length < 1 || patientRef.Length > 100)
            return Result.Fail(Errors.Validation("Patient reference is required (1-100 characters, opaque)."));
        if (!Enum.TryParse<CasePriority>(priority, ignoreCase: true, out var prio))
            return Result.Fail(Errors.Validation("Priority must be Normal or Rush."));
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        if (dueDate.HasValue && dueDate.Value < today)
            return Result.Fail(Errors.Validation("Due date cannot be in the past."));
        notes = BlankToNull(notes);
        if (notes is not null && notes.Length > 2000)
            return Result.Fail(Errors.Validation("Notes are limited to 2000 characters."));
        if (lineInputs is null || lineInputs.Count == 0)
            return Result.Fail(Errors.Validation("At least one case line is required."));
        if (lineInputs.Count > 64)
            return Result.Fail(Errors.Validation("A case holds at most 64 lines."));
        foreach (var input in lineInputs)
        {
            var lineError = await ValidateLineAsync(ctx.OrgId, input, ct);
            if (lineError is not null) return Result.Fail(lineError);
        }

        var existingLines = await lines.ListByCaseAsync(ctx.OrgId, caseId, ct);
        var linesChanged = existingLines.Count != lineInputs.Count
            || existingLines.Select((line, index) => !LineMatches(line, lineInputs[index])).Any(changed => changed);
        var headerChanged = !string.Equals(kase.PatientRef, patientRef, StringComparison.Ordinal)
            || kase.Priority != prio
            || kase.DueDate != dueDate
            || !string.Equals(kase.Notes, notes, StringComparison.Ordinal);
        if (!headerChanged && !linesChanged)
            return Result.Ok();

        var diff = new Dictionary<string, object?>
        {
            ["patientRef"] = new { from = kase.PatientRef, to = patientRef },
            ["priority"] = new { from = kase.Priority.ToString(), to = prio.ToString() },
            ["dueDate"] = new { from = kase.DueDate?.ToString("yyyy-MM-dd"), to = dueDate?.ToString("yyyy-MM-dd") },
            ["notes"] = new { from = kase.Notes, to = notes },
            ["lines"] = new
            {
                from = existingLines.Select(l => new
                {
                    l.CatalogItemId, l.Tooth, l.Shade, l.Material, l.Quantity, l.Notes,
                    l.ShadeSystem, l.ImplantSystem, l.ImplantComponentRef,
                    l.ProsthesisGroupId, l.UnitRole
                }),
                to = lineInputs.Select(l => new
                {
                    l.CatalogItemId, l.Tooth, l.Shade, l.Material, l.Quantity, l.Notes,
                    l.ShadeSystem, l.ImplantSystem, l.ImplantComponentRef,
                    l.ProsthesisGroupId, l.UnitRole
                }),
            },
        };
        var number = await history.CountRevisionsAsync(ctx.OrgId, caseId, ct) + 1;
        await history.AddRevisionAsync(new CaseRevision
        {
            OrgId = ctx.OrgId,
            CaseId = caseId,
            RevisionNumber = number,
            ChangedByMembershipId = ctx.MembershipId,
            Reason = reason.Trim(),
            DiffJson = JsonSerializer.Serialize(diff),
            CreatedAtUtc = clock.UtcNow
        }, ct);

        kase.PatientRef = patientRef;
        kase.Priority = prio;
        kase.DueDate = dueDate;
        kase.Notes = notes;
        await cases.UpdateAsync(kase, ct);

        if (linesChanged)
        {
            foreach (var old in existingLines)
                await lines.RemoveAsync(old, ct);
            foreach (var input in lineInputs)
            {
                var line = new CaseLine
                {
                    OrgId = ctx.OrgId,
                    CaseId = caseId,
                    CatalogItemId = input.CatalogItemId,
                    Tooth = input.Tooth.Trim(),
                    Shade = input.Shade.Trim(),
                    Material = BlankToNull(input.Material),
                    Quantity = input.Quantity,
                    Notes = BlankToNull(input.Notes),
                    CreatedAtUtc = clock.UtcNow
                };
                ApplyDentalFields(line, input);
                await lines.AddAsync(line, ct);
            }
        }
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result.Fail(Errors.Conflict("Case changed concurrently; refresh and retry.")); }

        await AddEventAsync(ctx, caseId, "case.intake-corrected",
            $"r{number}: {reason.Trim()}", ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "case.intake-corrected", "case", caseId.ToString(), "success",
            reason: reason.Trim(), ct: ct);
        return Result.Ok();
    }

    /// <summary>
    /// Module 03: controlled prescription amendment applied by the clinic against
    /// a submitted or accepted case. Uses the existing revision/quality-release
    /// invalidation rules and replaces active lines while preserving history.
    /// </summary>
    public async Task<Result> AmendPrescriptionIntakeAsync(
        MembershipContext ctx, Guid caseId, string patientRef, string priority,
        DateOnly? dueDate, string? notes, IReadOnlyList<CaseLineInput> lineInputs,
        string reason, CancellationToken ct = default)
    {
        reason = (reason ?? string.Empty).Trim();
        if (reason.Length is < 3 or > 500)
            return Result.Fail(Errors.Validation("An amendment reason of 3-500 characters is required."));
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("case", caseId.ToString()));
        var branchDenial = BranchScope.RequireBranchAccess(ctx, kase.BranchId);
        if (branchDenial is not null) return Result.Fail(branchDenial);
        if (!ctx.Has("cases.update") && !CanPortalIntake(ctx, kase.ClinicId))
            return Result.Fail(Errors.Forbidden());
        if (kase.Status is not (CaseStatus.Submitted or CaseStatus.Accepted))
            return Result.Fail(Errors.Conflict($"Only submitted or accepted cases can be amended (current: {kase.Status})."));

        patientRef = (patientRef ?? string.Empty).Trim();
        if (patientRef.Length < 1 || patientRef.Length > 100)
            return Result.Fail(Errors.Validation("Patient reference is required (1-100 characters, opaque)."));
        if (!Enum.TryParse<CasePriority>(priority, ignoreCase: true, out var prio))
            return Result.Fail(Errors.Validation("Priority must be Normal or Rush."));
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        if (dueDate.HasValue && dueDate.Value < today)
            return Result.Fail(Errors.Validation("Due date cannot be in the past."));
        notes = BlankToNull(notes);
        if (notes is not null && notes.Length > 2000)
            return Result.Fail(Errors.Validation("Notes are limited to 2000 characters."));
        if (lineInputs is null || lineInputs.Count == 0)
            return Result.Fail(Errors.Validation("At least one case line is required."));
        if (lineInputs.Count > 64)
            return Result.Fail(Errors.Validation("A case holds at most 64 lines."));
        foreach (var input in lineInputs)
        {
            var lineError = await ValidateLineAsync(ctx.OrgId, input, ct);
            if (lineError is not null) return Result.Fail(lineError);
        }

        var existingLines = await lines.ListByCaseAsync(ctx.OrgId, caseId, ct);
        var linesChanged = existingLines.Count != lineInputs.Count
            || existingLines.Select((line, index) => !LineMatches(line, lineInputs[index])).Any(changed => changed);
        var headerChanged = !string.Equals(kase.PatientRef, patientRef, StringComparison.Ordinal)
            || kase.Priority != prio
            || kase.DueDate != dueDate
            || !string.Equals(kase.Notes, notes, StringComparison.Ordinal);
        if (!headerChanged && !linesChanged)
            return Result.Fail(Errors.Validation("The amendment changes nothing."));

        var diff = new Dictionary<string, object?>
        {
            ["patientRef"] = new { from = kase.PatientRef, to = patientRef },
            ["priority"] = new { from = kase.Priority.ToString(), to = prio.ToString() },
            ["dueDate"] = new { from = kase.DueDate?.ToString("yyyy-MM-dd"), to = dueDate?.ToString("yyyy-MM-dd") },
            ["notes"] = new { from = kase.Notes, to = notes },
            ["lines"] = new
            {
                from = existingLines.Select(l => new
                {
                    l.CatalogItemId, l.Tooth, l.Shade, l.Material, l.Quantity, l.Notes,
                    l.ShadeSystem, l.ImplantSystem, l.ImplantComponentRef,
                    l.ProsthesisGroupId, l.UnitRole
                }),
                to = lineInputs.Select(l => new
                {
                    l.CatalogItemId, l.Tooth, l.Shade, l.Material, l.Quantity, l.Notes,
                    l.ShadeSystem, l.ImplantSystem, l.ImplantComponentRef,
                    l.ProsthesisGroupId, l.UnitRole
                }),
            },
        };
        var number = await history.CountRevisionsAsync(ctx.OrgId, caseId, ct) + 1;
        await history.AddRevisionAsync(new CaseRevision
        {
            OrgId = ctx.OrgId, CaseId = caseId, RevisionNumber = number,
            ChangedByMembershipId = ctx.MembershipId, Reason = reason,
            DiffJson = JsonSerializer.Serialize(diff), CreatedAtUtc = clock.UtcNow
        }, ct);

        var wasAccepted = kase.Status == CaseStatus.Accepted;
        kase.PatientRef = patientRef;
        kase.Priority = prio;
        kase.DueDate = dueDate;
        kase.Notes = notes;
        if (wasAccepted)
        {
            kase.Status = CaseStatus.Submitted;
            foreach (var release in await qualityReleases.ListForCaseAsync(ctx.OrgId, caseId, ct))
            {
                if (release.Status is QualityReleaseStatus.Approved or QualityReleaseStatus.Pending)
                {
                    release.Status = QualityReleaseStatus.Restricted;
                    release.RestrictedByMembershipId = ctx.MembershipId;
                    release.RestrictedAtUtc = clock.UtcNow;
                    release.RestrictionReason = $"Prescription amended (r{number}); re-approval required.";
                    await qualityReleases.UpdateAsync(release, ct);
                }
            }
        }
        await cases.UpdateAsync(kase, ct);

        if (linesChanged)
        {
            foreach (var old in existingLines) await lines.RemoveAsync(old, ct);
            foreach (var input in lineInputs)
            {
                var line = new CaseLine
                {
                    OrgId = ctx.OrgId, CaseId = caseId, CatalogItemId = input.CatalogItemId,
                    Tooth = input.Tooth.Trim(), Shade = input.Shade.Trim(),
                    Material = BlankToNull(input.Material), Quantity = input.Quantity,
                    Notes = BlankToNull(input.Notes), CreatedAtUtc = clock.UtcNow
                };
                ApplyDentalFields(line, input);
                await lines.AddAsync(line, ct);
            }
        }
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result.Fail(Errors.Conflict("Case changed concurrently; refresh and retry.")); }

        await AddEventAsync(ctx, caseId, "case.revised",
            $"r{number} prescription amendment{(wasAccepted ? " (re-approval required)" : "")}: {reason}", ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "prescription.amendment-applied", "case", caseId.ToString(), "success",
            reason: reason, ct: ct);
        return Result.Ok();
    }

    /// <summary>
    /// Post-accept change (REQ-CSE-05/07): records an immutable revision and returns the case
    /// to Submitted for re-approval. Due-date changes always ride this path (never silent edits).
    /// </summary>
    public async Task<Result> ReviseAsync(
        MembershipContext ctx, Guid caseId, string reason,
        string? notes, DateOnly? dueDate, string? priority, Guid? dentistId,
        CancellationToken ct = default, string? expectedRowVersion = null)
    {
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length < 3)
            return Result.Fail(Errors.Validation("A reason is required."));
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("case", caseId.ToString()));
        var branchDenialRevise = BranchScope.RequireBranchAccess(ctx, kase.BranchId);
        if (branchDenialRevise is not null) return Result.Fail(branchDenialRevise);
        if (!ctx.Has("cases.update") && !CanPortalIntake(ctx, kase.ClinicId))
            return Result.Fail(Errors.Forbidden());
        if (kase.Status != CaseStatus.Accepted && kase.Status != CaseStatus.Submitted)
            return Result.Fail(Errors.Conflict($"Only submitted or accepted cases can be revised (current: {kase.Status})."));

        // Optional optimistic concurrency: a caller that read a version must still hold it,
        // otherwise a concurrent revision would be silently overwritten (last write wins).
        // EF's own rowversion check still guards the save below (race after this read).
        if (!RowVersionCodec.Matches(expectedRowVersion, kase.RowVersion))
            return Result.Fail(Errors.Conflict("This case changed in another session; reload before saving."));

        var diff = new Dictionary<string, object?>();
        if (notes is not null && BlankToNull(notes) != kase.Notes)
        {
            if (notes.Trim().Length > 2000) return Result.Fail(Errors.Validation("Notes are limited to 2000 characters."));
            diff["notes"] = new { from = kase.Notes, to = BlankToNull(notes) };
            kase.Notes = BlankToNull(notes);
        }
        if (dueDate.HasValue && dueDate.Value != kase.DueDate)
        {
            var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
            if (dueDate.Value < today) return Result.Fail(Errors.Validation("Due date cannot be in the past."));
            diff["dueDate"] = new { from = kase.DueDate?.ToString("yyyy-MM-dd"), to = dueDate.Value.ToString("yyyy-MM-dd") };
            kase.DueDate = dueDate.Value;
        }
        if (priority is not null && Enum.TryParse<CasePriority>(priority, ignoreCase: true, out var prio) && prio != kase.Priority)
        {
            diff["priority"] = new { from = kase.Priority.ToString(), to = prio.ToString() };
            kase.Priority = prio;
        }
        else if (priority is not null && !Enum.TryParse<CasePriority>(priority, ignoreCase: true, out _))
            return Result.Fail(Errors.Validation("Priority must be Normal or Rush."));
        if (dentistId.HasValue && dentistId.Value != kase.DentistId)
        {
            var dentist = await dentists.GetAsync(dentistId.Value, ct);
            if (dentist is null || dentist.OrgId != ctx.OrgId || dentist.ClinicId != kase.ClinicId)
                return Result.Fail(Errors.NotFound("dentist", dentistId.Value.ToString()));
            if (!dentist.IsActive) return Result.Fail(Errors.Validation("Cases cannot reference a deactivated dentist."));
            diff["dentistId"] = new { from = kase.DentistId?.ToString(), to = dentistId.Value.ToString() };
            kase.DentistId = dentistId.Value;
        }
        if (diff.Count == 0)
            return Result.Fail(Errors.Validation("Revision changes nothing."));

        var number = await history.CountRevisionsAsync(ctx.OrgId, caseId, ct) + 1;
        await history.AddRevisionAsync(new CaseRevision
        {
            OrgId = ctx.OrgId,
            CaseId = caseId,
            RevisionNumber = number,
            ChangedByMembershipId = ctx.MembershipId,
            Reason = reason.Trim(),
            DiffJson = JsonSerializer.Serialize(diff),
            CreatedAtUtc = clock.UtcNow
        }, ct);
        var wasAccepted = kase.Status == CaseStatus.Accepted;
        kase.Status = CaseStatus.Submitted;
        // A revision invalidates any prior quality decision: the old approved
        // release must not keep a revised case dispatchable, and a pending one
        // must not be approvable against pre-revision evidence.
        foreach (var release in await qualityReleases.ListForCaseAsync(ctx.OrgId, caseId, ct))
        {
            if (release.Status is QualityReleaseStatus.Approved or QualityReleaseStatus.Pending)
            {
                release.Status = QualityReleaseStatus.Restricted;
                release.RestrictedByMembershipId = ctx.MembershipId;
                release.RestrictedAtUtc = clock.UtcNow;
                release.RestrictionReason = $"Case revised (r{number}); re-approval required.";
                await qualityReleases.UpdateAsync(release, ct);
            }
        }
        await cases.UpdateAsync(kase, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result.Fail(Errors.Conflict("Case changed concurrently; refresh and retry.")); }
        await AddEventAsync(ctx, caseId, "case.revised",
            wasAccepted ? $"r{number} (re-approval required): {reason.Trim()}" : $"r{number}: {reason.Trim()}", ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "case.revised",
            "case", caseId.ToString(), "success", reason: reason.Trim(), ct: ct);
        return Result.Ok();
    }

    public async Task<Result<CaseCancelPreview>> CancelAsync(
        MembershipContext ctx, Guid caseId, string reason, CancellationToken ct = default)
    {
        if (!ctx.Has("cases.cancel")) return Result<CaseCancelPreview>.Fail(Errors.Forbidden());
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length < 3)
            return Result<CaseCancelPreview>.Fail(Errors.Validation("A reason is required."));
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CaseCancelPreview>.Fail(writable.Error);
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<CaseCancelPreview>.Fail(Errors.NotFound("case", caseId.ToString()));
        var branchDenialCancel = BranchScope.RequireBranchAccess(ctx, kase.BranchId);
        if (branchDenialCancel is not null) return Result<CaseCancelPreview>.Fail(branchDenialCancel);
        if (kase.Status is CaseStatus.Rejected or CaseStatus.Cancelled or CaseStatus.Completed)
            return Result<CaseCancelPreview>.Fail(Errors.Conflict($"Case is already {kase.Status} and cannot be cancelled."));

        var preview = await CompensationPreviewAsync(ctx.OrgId, caseId, ct);
        kase.Status = CaseStatus.Cancelled;
        kase.DecidedAtUtc = clock.UtcNow;
        await cases.UpdateAsync(kase, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<CaseCancelPreview>.Fail(Errors.Conflict("Case changed concurrently; refresh and retry.")); }
        await partnerEvents.FanOutAsync(ctx.OrgId,
            Domain.Integration.PartnerEventTypes.CaseStatusChanged, $"case:{caseId:N}:Cancelled", kase.CaseNumber,
            JsonSerializer.Serialize(new { caseNumber = kase.CaseNumber, status = "Cancelled" }), ct);
        await AddEventAsync(ctx, caseId, "case.cancelled",
            $"{reason.Trim()} | compensation preview: {preview.Amount} {preview.Currency}", ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "case.cancelled",
            "case", caseId.ToString(), "success", reason: reason.Trim(), ct: ct);
        return Result<CaseCancelPreview>.Ok(preview);
    }

    /// <summary>
    /// Per-line cancel on accepted cases (REQ-CSE-06). Lines on draft/submitted cases are
    /// edited via intake correction, not cancellation. Preview is informational: no finance
    /// module exists yet to post the release pair (recorded limitation, not silent behavior).
    /// </summary>
    public async Task<Result<CaseCancelPreview>> CancelLineAsync(
        MembershipContext ctx, Guid caseId, Guid caseLineId, string reason, CancellationToken ct = default)
    {
        if (!ctx.Has("cases.cancel")) return Result<CaseCancelPreview>.Fail(Errors.Forbidden());
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length < 3)
            return Result<CaseCancelPreview>.Fail(Errors.Validation("A reason is required."));
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CaseCancelPreview>.Fail(writable.Error);
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<CaseCancelPreview>.Fail(Errors.NotFound("case", caseId.ToString()));
        var branchDenialCancelLine = BranchScope.RequireBranchAccess(ctx, kase.BranchId);
        if (branchDenialCancelLine is not null) return Result<CaseCancelPreview>.Fail(branchDenialCancelLine);
        if (kase.Status != CaseStatus.Accepted)
            return Result<CaseCancelPreview>.Fail(Errors.Conflict("Lines can only be cancelled on accepted cases."));
        var line = await lines.GetAsync(caseLineId, ct);
        if (line is null || line.OrgId != ctx.OrgId || line.CaseId != caseId)
            return Result<CaseCancelPreview>.Fail(Errors.NotFound("case line", caseLineId.ToString()));
        if (line.Status == CaseLineStatus.Cancelled)
            return Result<CaseCancelPreview>.Fail(Errors.Conflict("Line is already cancelled."));

        var item = await catalog.GetAsync(line.CatalogItemId, ct);
        var preview = new CaseCancelPreview(
            (line.SnapshotUnitPrice ?? item?.BasePrice ?? 0m) * line.Quantity,
            line.SnapshotCurrency ?? item?.Currency ?? "USD",
            "Preview only: releases when the finance slice posts the ledger pair (M15).");
        line.Status = CaseLineStatus.Cancelled;
        await lines.UpdateAsync(line, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<CaseCancelPreview>.Fail(Errors.Conflict("Case changed concurrently; refresh and retry.")); }
        await AddEventAsync(ctx, caseId, "case.line-cancelled",
            $"tooth {line.Tooth}: {reason.Trim()} | preview {preview.Amount} {preview.Currency}", ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "case.line-cancelled",
            "case", caseId.ToString(), "success", reason: reason.Trim(), ct: ct);
        return Result<CaseCancelPreview>.Ok(preview);
    }

    public async Task<Result> CompleteAsync(MembershipContext ctx, Guid caseId, CancellationToken ct = default)
    {
        if (!ctx.Has("cases.update")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("case", caseId.ToString()));
        var branchDenialComplete = BranchScope.RequireBranchAccess(ctx, kase.BranchId);
        if (branchDenialComplete is not null) return Result.Fail(branchDenialComplete);
        if (kase.Status != CaseStatus.Accepted)
            return Result.Fail(Errors.Conflict($"Only accepted cases can be completed (current: {kase.Status})."));

        kase.Status = CaseStatus.Completed;
        kase.DecidedAtUtc = clock.UtcNow;
        await cases.UpdateAsync(kase, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result.Fail(Errors.Conflict("Case changed concurrently; refresh and retry.")); }
        await partnerEvents.FanOutAsync(ctx.OrgId,
            Domain.Integration.PartnerEventTypes.CaseStatusChanged, $"case:{caseId:N}:Completed", kase.CaseNumber,
            JsonSerializer.Serialize(new { caseNumber = kase.CaseNumber, status = "Completed" }), ct);
        await AddEventAsync(ctx, caseId, "case.completed", null, ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "case.completed",
            "case", caseId.ToString(), "success", ct: ct);
        return Result.Ok();
    }

    public async Task<Result> AssignAsync(
        MembershipContext ctx, Guid caseId, Guid membershipId, CancellationToken ct = default)
    {
        if (!ctx.Has("cases.assign")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("case", caseId.ToString()));
        if (BranchScope.IsScoped(ctx) && kase.BranchId != ctx.BranchId)
            return Result.Fail(Errors.NotFound("case", caseId.ToString()));
        if (kase.Status is CaseStatus.Rejected or CaseStatus.Cancelled or CaseStatus.Completed)
            return Result.Fail(Errors.Conflict($"Closed cases cannot be assigned (current: {kase.Status})."));
        var target = await memberships.GetAsync(membershipId, ct);
        if (target is null || target.OrgId != ctx.OrgId || target.Status != Domain.Identity.MembershipStatus.Active)
            return Result.Fail(Errors.Validation("Assignment requires an active member of this organization."));

        kase.AssignedMembershipId = membershipId;
        await cases.UpdateAsync(kase, ct);
        // B68: assignee inbox (same UoW; idempotent per key). Self-assignment notifies nobody.
        if (target.UserId != Guid.Empty && target.UserId != ctx.UserId)
            _ = await notifications.CreateAsync(ctx.OrgId, target.UserId, NotificationEvents.CaseAssigned,
                "case", "case", kase.CaseId, kase.CaseId, ctx.MembershipId, ct,
                dedupeKey: $"{NotificationEvents.CaseAssigned}:case:{kase.CaseId:N}:{target.UserId:N}");
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result.Fail(Errors.Conflict("Case changed concurrently; refresh and retry.")); }
        await AddEventAsync(ctx, caseId, "case.assigned", membershipId.ToString(), ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "case.assigned",
            "case", caseId.ToString(), "success", ct: ct);
        return Result.Ok();
    }

    public async Task<Result<CaseDetails>> GetAsync(
        MembershipContext ctx, Guid caseId, CancellationToken ct = default)
    {
        if (!ctx.Has("cases.read")) return Result<CaseDetails>.Fail(Errors.Forbidden());
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<CaseDetails>.Fail(Errors.NotFound("case", caseId.ToString()));
        // Feature 43: branch-scoped members only read their own branch's cases.
        if (BranchScope.IsScoped(ctx) && kase.BranchId != ctx.BranchId)
            return Result<CaseDetails>.Fail(Errors.NotFound("case", caseId.ToString()));
        return Result<CaseDetails>.Ok(await ToDetailsAsync(ctx.OrgId, kase, ct));
    }

    public async Task<Result<CasePage>> SearchAsync(
        MembershipContext ctx, string? query, string? status, string? priority, Guid? clinicId,
        bool includeClosed, string sort, int page, int pageSize,
        string? assignedTo = null, string? due = null, CancellationToken ct = default)
    {
        if (!ctx.Has("cases.read")) return Result<CasePage>.Fail(Errors.Forbidden());
        if (status is not null && !Enum.TryParse<CaseStatus>(status, ignoreCase: true, out _))
            return Result<CasePage>.Fail(Errors.Validation("Unknown status filter."));
        if (priority is not null && !Enum.TryParse<CasePriority>(priority, ignoreCase: true, out _))
            return Result<CasePage>.Fail(Errors.Validation("Unknown priority filter."));
        if (clinicId.HasValue)
        {
            var clinic = await clinics.GetAsync(clinicId.Value, ct);
            if (clinic is null || clinic.OrgId != ctx.OrgId)
                return Result<CasePage>.Fail(Errors.NotFound("clinic", clinicId.Value.ToString()));
        }

        // Assignee filter: "me" (caller), "unassigned", a membership id, or omitted (anyone).
        // A foreign or unknown membership id filters to nothing — it never leaks or errors.
        Guid? assigneeId = null;
        var onlyUnassigned = false;
        if (!string.IsNullOrWhiteSpace(assignedTo))
        {
            if (string.Equals(assignedTo, "me", StringComparison.OrdinalIgnoreCase))
                assigneeId = ctx.MembershipId;
            else if (string.Equals(assignedTo, "unassigned", StringComparison.OrdinalIgnoreCase))
                onlyUnassigned = true;
            else if (Guid.TryParse(assignedTo, out var parsed))
            {
                var member = await memberships.GetAsync(parsed, ct);
                if (member is null || member.OrgId != ctx.OrgId || member.Status != Domain.Identity.MembershipStatus.Active)
                    return Result<CasePage>.Ok(new CasePage([], 0));
                assigneeId = parsed;
            }
            else return Result<CasePage>.Fail(Errors.Validation("Unknown assignee filter."));
        }

        // Due-date window in whole days (server date): overdue | today | week (next 7 days).
        DateOnly? dueFrom = null;
        DateOnly? dueTo = null;
        if (!string.IsNullOrWhiteSpace(due))
        {
            var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
            if (string.Equals(due, "overdue", StringComparison.OrdinalIgnoreCase))
                dueTo = today.AddDays(-1);
            else if (string.Equals(due, "today", StringComparison.OrdinalIgnoreCase))
                dueFrom = dueTo = today;
            else if (string.Equals(due, "week", StringComparison.OrdinalIgnoreCase))
                dueTo = today.AddDays(7);
            else return Result<CasePage>.Fail(Errors.Validation("Unknown due filter."));
        }

        sort = sort is "due" or "created" or "number" ? sort : "due";
        // Feature 43: branch-scoped members search within their branch only.
        var result = await cases.SearchAsync(ctx.OrgId, BlankToNull(query), status, priority, clinicId,
            includeClosed, sort, page <= 0 ? 1 : page, pageSize is < 1 or > 200 ? 50 : pageSize,
            assigneeId, onlyUnassigned, dueFrom, dueTo, ct, branchId: ctx.BranchId);
        var items = new List<CaseDetails>();
        foreach (var kase in result.Items)
            items.Add(await ToDetailsAsync(ctx.OrgId, kase, ct));
        return Result<CasePage>.Ok(new CasePage(items, result.Total));
    }

    public async Task<Result<IReadOnlyList<CaseLineDetails>>> ListLinesAsync(
        MembershipContext ctx, Guid caseId, CancellationToken ct = default)
    {
        if (!ctx.Has("cases.read")) return Result<IReadOnlyList<CaseLineDetails>>.Fail(Errors.Forbidden());
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<IReadOnlyList<CaseLineDetails>>.Fail(Errors.NotFound("case", caseId.ToString()));
        var rows = await lines.ListByCaseAsync(ctx.OrgId, caseId, ct);
        return Result<IReadOnlyList<CaseLineDetails>>.Ok(rows.Select(ToLineDetails).ToList());
    }

    public async Task<Result<IReadOnlyList<CaseRevisionDetails>>> ListRevisionsAsync(
        MembershipContext ctx, Guid caseId, CancellationToken ct = default)
    {
        if (!ctx.Has("cases.read")) return Result<IReadOnlyList<CaseRevisionDetails>>.Fail(Errors.Forbidden());
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<IReadOnlyList<CaseRevisionDetails>>.Fail(Errors.NotFound("case", caseId.ToString()));
        var rows = await history.ListRevisionsAsync(ctx.OrgId, caseId, ct);
        return Result<IReadOnlyList<CaseRevisionDetails>>.Ok(rows.Select(r =>
            new CaseRevisionDetails(r.CaseRevisionId, r.RevisionNumber, r.ChangedByMembershipId,
                r.Reason, r.DiffJson, r.CreatedAtUtc)).ToList());
    }

    public async Task<Result<IReadOnlyList<CaseEventDetails>>> ListEventsAsync(
        MembershipContext ctx, Guid caseId, CancellationToken ct = default)
    {
        if (!ctx.Has("cases.read")) return Result<IReadOnlyList<CaseEventDetails>>.Fail(Errors.Forbidden());
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<IReadOnlyList<CaseEventDetails>>.Fail(Errors.NotFound("case", caseId.ToString()));
        var rows = await history.ListEventsAsync(ctx.OrgId, caseId, ct);
        return Result<IReadOnlyList<CaseEventDetails>>.Ok(rows.Select(e =>
            new CaseEventDetails(e.CaseEventId, e.Action, e.ActorMembershipId,
                e.Reason, e.Detail, e.CreatedAtUtc)).ToList());
    }

    /// <summary>Phase 67: dashboard case inflow/completion over trailing UTC
    /// days, aggregated from immutable history events (never from sampled audit
    /// reads). Bounded window (default 30, max 90); out-of-range is a 422.</summary>
    public async Task<Result<CaseFlow>> CaseFlowAsync(
        MembershipContext ctx, int days, CancellationToken ct = default)
    {
        if (!ctx.Has("cases.read")) return Result<CaseFlow>.Fail(Errors.Forbidden());
        if (days is < 1 or > 90)
            return Result<CaseFlow>.Fail(Errors.Validation("Days must be between 1 and 90."));
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var start = today.AddDays(-days + 1);
        var since = start.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var points = await history.ListByOrgActionsSinceAsync(
            ctx.OrgId, ["case.submitted", "case.completed"], since, ct);
        var result = new List<CaseFlowDay>(days);
        for (var i = 0; i < days; i++)
        {
            var date = start.AddDays(i);
            var submitted = 0;
            var completed = 0;
            foreach (var p in points)
            {
                if (DateOnly.FromDateTime(p.At.UtcDateTime) != date) continue;
                if (p.Action == "case.submitted") submitted++;
                else if (p.Action == "case.completed") completed++;
            }
            result.Add(new CaseFlowDay(date, submitted, completed));
        }
        return Result<CaseFlow>.Ok(new CaseFlow(result, days, "utc-day"));
    }

    /// <summary>
    /// Append-only timeline entry. Notes never mutate workflow state; any member who can
    /// update the case may record progress. Empty/oversize bodies are validation errors.
    /// G10: kind is Message (default), Decision, or Approval; replyToNoteId threads a
    /// follow-up to an earlier entry in the same case; attachmentAssetId references a
    /// file already linked to the case. All three are optional and backward-compatible.
    /// </summary>
    public async Task<Result<CaseNoteDetails>> AddNoteAsync(
        MembershipContext ctx, Guid caseId, string body, CancellationToken ct = default)
        => await AddNoteAsync(ctx, caseId, body, null, null, null, ct);

    public async Task<Result<CaseNoteDetails>> AddNoteAsync(
        MembershipContext ctx, Guid caseId, string body, string? kind,
        Guid? replyToNoteId, Guid? attachmentAssetId, CancellationToken ct = default)
    {
        if (!ctx.Has("cases.update")) return Result<CaseNoteDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CaseNoteDetails>.Fail(writable.Error);
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<CaseNoteDetails>.Fail(Errors.NotFound("case", caseId.ToString()));

        body = (body ?? string.Empty).Trim();
        if (body.Length < 1 || body.Length > 2000)
            return Result<CaseNoteDetails>.Fail(Errors.Validation("Note must be 1-2000 characters."));

        var normalizedKind = string.IsNullOrWhiteSpace(kind) ? "Message" : kind.Trim();
        if (normalizedKind is not ("Message" or "Decision" or "Approval"))
            return Result<CaseNoteDetails>.Fail(Errors.Validation("Kind must be Message, Decision, or Approval."));

        if (replyToNoteId.HasValue)
        {
            var parent = await history.GetNoteAsync(replyToNoteId.Value, ct);
            if (parent is null || parent.OrgId != ctx.OrgId || parent.CaseId != caseId)
                return Result<CaseNoteDetails>.Fail(Errors.NotFound("case-note", replyToNoteId.Value.ToString()));
        }

        if (attachmentAssetId.HasValue)
        {
            var asset = await assets.GetAsync(attachmentAssetId.Value, ct);
            if (asset is null || asset.OrgId != ctx.OrgId || asset.IsDeleted)
                return Result<CaseNoteDetails>.Fail(Errors.NotFound("asset", attachmentAssetId.Value.ToString()));
            if (!await caseAssets.ExistsAsync(ctx.OrgId, caseId, attachmentAssetId.Value, ct))
                return Result<CaseNoteDetails>.Fail(Errors.Validation("Attachment must be a file linked to this case."));
        }

        var note = new CaseNote
        {
            CaseNoteId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            CaseId = caseId,
            AuthorMembershipId = ctx.MembershipId,
            Body = body,
            Kind = normalizedKind,
            ReplyToNoteId = replyToNoteId,
            AttachmentAssetId = attachmentAssetId,
            CreatedAtUtc = clock.UtcNow
        };
        await history.AddNoteAsync(note, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "case.note-added",
            "case", caseId.ToString(), "success", detail: normalizedKind, ct: ct);
        if (normalizedKind == "Message")
        {
            // Feature 37: clinic-visible messages publish a tracking signal;
            // notifications never break the note flow.
            trackingRealtime.Publish(ctx.OrgId, kase.ClinicId, kase.CaseId, "comment", note.CaseNoteId);
            try
            {
                await trackingNotifier.LabReplyAsync(ctx.OrgId, kase.ClinicId, kase.CaseId, note.CaseNoteId, ct);
            }
            catch (Exception)
            {
            }
        }
        return Result<CaseNoteDetails>.Ok(
            new CaseNoteDetails(note.CaseNoteId, note.AuthorMembershipId, note.Body, note.CreatedAtUtc,
                note.Kind, note.ReplyToNoteId, note.AttachmentAssetId));
    }

    public async Task<Result<IReadOnlyList<CaseNoteDetails>>> ListNotesAsync(
        MembershipContext ctx, Guid caseId, CancellationToken ct = default)
    {
        if (!ctx.Has("cases.read")) return Result<IReadOnlyList<CaseNoteDetails>>.Fail(Errors.Forbidden());
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<IReadOnlyList<CaseNoteDetails>>.Fail(Errors.NotFound("case", caseId.ToString()));
        var rows = await history.ListNotesAsync(ctx.OrgId, caseId, ct);
        return Result<IReadOnlyList<CaseNoteDetails>>.Ok(rows.Select(n =>
            new CaseNoteDetails(n.CaseNoteId, n.AuthorMembershipId, n.Body, n.CreatedAtUtc,
                string.IsNullOrWhiteSpace(n.Kind) ? "Message" : n.Kind, n.ReplyToNoteId, n.AttachmentAssetId)).ToList());
    }

    /// <summary>Batch84: maps clinician-supplied dental fields (stored verbatim,
    /// validated for length in ValidateLineAsync; never converted or inferred).</summary>
    private static bool LineMatches(CaseLine line, CaseLineInput input) =>
        line.CatalogItemId == input.CatalogItemId
        && string.Equals(line.Tooth, input.Tooth.Trim(), StringComparison.Ordinal)
        && string.Equals(line.Shade, input.Shade.Trim(), StringComparison.Ordinal)
        && string.Equals(line.Material, BlankToNull(input.Material), StringComparison.Ordinal)
        && line.Quantity == input.Quantity
        && string.Equals(line.Notes, BlankToNull(input.Notes), StringComparison.Ordinal)
        && string.Equals(line.ShadeSystem, BlankToNull(input.ShadeSystem), StringComparison.Ordinal)
        && string.Equals(line.ImplantSystem, BlankToNull(input.ImplantSystem), StringComparison.Ordinal)
        && string.Equals(line.ImplantComponentRef, BlankToNull(input.ImplantComponentRef), StringComparison.Ordinal)
        && line.ProsthesisGroupId == input.ProsthesisGroupId
        && string.Equals(line.UnitRole, BlankToNull(input.UnitRole), StringComparison.Ordinal);

    private static void ApplyDentalFields(CaseLine line, CaseLineInput input)
    {
        line.ShadeSystem = BlankToNull(input.ShadeSystem);
        line.ImplantSystem = BlankToNull(input.ImplantSystem);
        line.ImplantComponentRef = BlankToNull(input.ImplantComponentRef);
        line.ProsthesisGroupId = input.ProsthesisGroupId;
        line.UnitRole = BlankToNull(input.UnitRole);
    }

    private async Task<Error?> ValidateLineAsync(Guid orgId, CaseLineInput input, CancellationToken ct)    {
        var item = await catalog.GetAsync(input.CatalogItemId, ct);
        if (item is null || item.OrgId != orgId)
            return Errors.NotFound("catalog item", input.CatalogItemId.ToString());
        if (!item.IsActive)
            return Errors.Validation($"Catalog item '{item.Code}' is retired.");
        if (!ToothNumbering.IsValidFdi(input.Tooth))
            return Errors.Validation("Tooth must be FDI notation (11-48 permanent, 51-85 deciduous).");
        if (string.IsNullOrWhiteSpace(input.Shade) || input.Shade.Trim().Length > 50)
            return Errors.Validation("Shade is required per line (1-50 characters).");
        if (input.ShadeSystem is not null && input.ShadeSystem.Trim().Length > 32)
            return Errors.Validation("Shade system is limited to 32 characters.");
        if (input.Material is not null && input.Material.Trim().Length > 100)
            return Errors.Validation("Material is limited to 100 characters.");
        if (input.ImplantSystem is not null && input.ImplantSystem.Trim().Length > 100)
            return Errors.Validation("Implant system is limited to 100 characters.");
        if (input.ImplantComponentRef is not null && input.ImplantComponentRef.Trim().Length > 100)
            return Errors.Validation("Implant component reference is limited to 100 characters.");
        if (input.UnitRole is not null && input.UnitRole.Trim().Length > 32)
            return Errors.Validation("Unit role is limited to 32 characters.");
        if (input.Quantity is < 1 or > 32)
            return Errors.Validation("Quantity must be 1-32 per line.");
        if (input.Notes is not null && input.Notes.Trim().Length > 2000)
            return Errors.Validation("Line notes are limited to 2000 characters.");
        return null;
    }

    private async Task<List<DuplicateSuspicion>> FindDuplicatesAsync(
        Guid orgId, Guid excludeCaseId, Guid clinicId, string patientRef,
        IReadOnlyList<string> teeth, CancellationToken ct)
    {
        // REQ-CSE-03: warn, never auto-merge. Same clinic + same opaque ref + open + tooth overlap.
        var open = await cases.ListOpenByClinicPatientAsync(orgId, clinicId, patientRef, ct);
        var result = new List<DuplicateSuspicion>();
        foreach (var other in open.Where(c => c.CaseId != excludeCaseId))
        {
            var otherLines = await lines.ListByCaseAsync(orgId, other.CaseId, ct);
            var overlap = otherLines
                .Where(l => l.Status == CaseLineStatus.Active)
                .Select(l => l.Tooth)
                .Intersect(teeth, StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (overlap.Count > 0)
                result.Add(new DuplicateSuspicion(other.CaseId, other.CaseNumber, other.PatientRef, overlap));
        }
        return result;
    }

    private async Task<(decimal Price, string Currency, string Basis)> ResolvePriceAsync(
        Guid orgId, Guid clinicId, DentalLab.Domain.Catalog.CatalogItem item,
        DateOnly date, CancellationToken ct)
    {
        // Same order as PricingService (REQ-PRC-02): override → active list → base.
        var overrideRow = await prices.GetOverrideAsync(clinicId, item.ItemId, ct);
        if (overrideRow is not null) return (overrideRow.UnitPrice, item.Currency, "override");
        var window = (await prices.ListByOrgAsync(orgId, ct))
            .Where(l => l.IsActive && l.ValidFrom <= date && date <= l.ValidTo)
            .OrderBy(l => l.ValidFrom)
            .FirstOrDefault();
        if (window is not null)
        {
            var row = await prices.GetItemAsync(window.ListId, item.ItemId, ct);
            if (row is not null) return (row.UnitPrice, window.Currency, $"list {window.Name}");
        }
        return (item.BasePrice, item.Currency, "base");
    }

    private async Task<CaseCancelPreview> CompensationPreviewAsync(Guid orgId, Guid caseId, CancellationToken ct)
    {
        var rows = (await lines.ListByCaseAsync(orgId, caseId, ct))
            .Where(l => l.Status == CaseLineStatus.Active).ToList();
        decimal amount = 0m;
        var currency = "USD";
        foreach (var line in rows)
        {
            var item = await catalog.GetAsync(line.CatalogItemId, ct);
            amount += (line.SnapshotUnitPrice ?? item?.BasePrice ?? 0m) * line.Quantity;
            currency = line.SnapshotCurrency ?? item?.Currency ?? currency;
        }
        return new CaseCancelPreview(amount, currency,
            "Preview only: releases when the finance slice posts the ledger pair (M15).");
    }

    /// <summary>Count-based candidate with an existence bump. Concurrent readers may
    /// compute the same candidate; the caller retries with a growing attempt
    /// offset (each attempt re-reads the count), and the unique index is the
    /// final arbiter — a number is never issued twice.</summary>
    private async Task<string> NextCaseNumberAsync(Guid orgId, CancellationToken ct, int attempt = 0)
    {
        var prefix = $"C-{clock.UtcNow:yyyy}-";
        var seq = await cases.CountForNumberPrefixAsync(orgId, prefix, ct) + 1 + attempt;
        var candidate = $"{prefix}{seq:D4}";
        return await cases.NumberExistsAsync(orgId, candidate, ct)
            ? $"{prefix}{seq + 1:D4}"
            : candidate;
    }

    private async Task<CaseDetails> ToDetailsAsync(Guid orgId, Case kase, CancellationToken ct)
    {
        var clinic = await clinics.GetAsync(kase.ClinicId, ct);
        string? dentistName = null;
        if (kase.DentistId.HasValue)
        {
            var dentist = await dentists.GetAsync(kase.DentistId.Value, ct);
            if (dentist is not null && dentist.OrgId == orgId) dentistName = dentist.FullName;
        }
        var lineCount = (await lines.ListByCaseAsync(orgId, kase.CaseId, ct)).Count;
        var revisionCount = await history.CountRevisionsAsync(orgId, kase.CaseId, ct);
        return new CaseDetails(kase.CaseId, kase.CaseNumber, kase.Status.ToString(),
            kase.ClinicId, clinic?.Name ?? "?", kase.DentistId, dentistName, kase.PatientRef,
            kase.Priority.ToString(), kase.DueDate, kase.Notes, kase.AssignedMembershipId,
            kase.WorkflowVersion, kase.AcceptedSnapshotJson is not null,
            kase.CreatedAtUtc, lineCount, revisionCount, kase.BranchId, kase.SubmittedAtUtc,
            RowVersionCodec.ToToken(kase.RowVersion));
    }

    private static CaseLineDetails ToLineDetails(CaseLine l) => new(
        l.CaseLineId, l.CatalogItemId, l.Tooth, l.Shade, l.Material, l.Quantity,
        l.SnapshotUnitPrice, l.SnapshotCurrency, l.SnapshotItemName, l.SnapshotItemCode,
        l.Status.ToString(), l.Notes, l.ShadeSystem, l.ImplantSystem, l.ImplantComponentRef,
        l.ProsthesisGroupId, l.UnitRole);

    private async Task AddEventAsync(
        MembershipContext ctx, Guid caseId, string action, string? detail, CancellationToken ct)
    {
        var eventId = Guid.NewGuid();
        await history.AddEventAsync(new CaseEvent
        {
            CaseEventId = eventId,
            OrgId = ctx.OrgId,
            CaseId = caseId,
            Action = action,
            ActorMembershipId = ctx.MembershipId,
            Detail = detail,
            CreatedAtUtc = clock.UtcNow
        }, ct);
        await uow.SaveChangesAsync(ct);
        // Feature 37: committed case events publish a tracking signal.
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is not null && kase.OrgId == ctx.OrgId)
        {
            trackingRealtime.Publish(ctx.OrgId, kase.ClinicId, caseId, "status", eventId);
            try
            {
                await trackingNotifier.CaseEventAsync(ctx.OrgId, kase.ClinicId, caseId, eventId, action, ct);
            }
            catch (Exception)
            {
            }
        }
    }

    private async Task<Result> EnsureWritableAsync(Guid orgId, CancellationToken ct)
    {
        var org = await orgs.GetAsync(orgId, ct);
        return org is null
            ? Result.Fail(Errors.NotFound("organization", orgId.ToString()))
            : org.Status != OrgStatus.Active
                ? Result.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."))
                : Result.Ok();
    }

    private static string? BlankToNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
