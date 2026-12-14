// Batch87: nonconformance workflow. An NCR grounds in a FAILED inspection
// (never a generic label). Linear lifecycle with explicit guards; every
// transition records actor + audit + case history. Rework linkage and
// reinspection requirements keep original history intact.

using DentalLab.Application.Audit;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Equipment.Ports;
using DentalLab.Application.Files.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Inventory.Ports;
using DentalLab.Application.Quality.Ports;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;
using DentalLab.Domain.Organization;
using DentalLab.Domain.Quality;

namespace DentalLab.Application.Quality;

public sealed record NonconformanceDetails(
    Guid NcrId, Guid CaseId, Guid InspectionId, Guid? TaskId, Guid? OperationId,
    Guid? EquipmentId, Guid? MaterialMovementId,
    string Category, string Title, string Description, Guid? EvidenceAssetId,
    Guid ReporterMembershipId, Guid? OwnerMembershipId, string Status,
    Guid? ReworkTaskId, string? ResolutionNote,
    string? OpKey, Guid CreatedByMembershipId, DateTimeOffset CreatedAtUtc);

/// <summary>Linear NCR transitions (unit-tested). Terminal = Closed.</summary>
public static class NonconformanceTransitions
{
    private static readonly Dictionary<NonconformanceStatus, NonconformanceStatus[]> Edges = new()
    {
        [NonconformanceStatus.Open] = [NonconformanceStatus.UnderInvestigation],
        [NonconformanceStatus.UnderInvestigation] = [NonconformanceStatus.ActionRequired],
        [NonconformanceStatus.ActionRequired] = [NonconformanceStatus.InRework],
        [NonconformanceStatus.InRework] = [NonconformanceStatus.AwaitingVerification],
        [NonconformanceStatus.AwaitingVerification] = [NonconformanceStatus.Resolved],
        [NonconformanceStatus.Resolved] = [NonconformanceStatus.Closed],
        [NonconformanceStatus.Closed] = []
    };

    public static bool Can(NonconformanceStatus from, NonconformanceStatus to) =>
        Edges.TryGetValue(from, out var next) && next.Contains(to);
}

public sealed class NonconformanceService(
    INonconformanceStore ncrs,
    IQualityInspectionStore inspections,
    ICaseStore cases,
    IProductionTaskStore tasks,
    IProductionOperationStore operations,
    IEquipmentStore equipment,
    IStockMovementStore movements,
    IAssetStore assets,
    ICaseAssetLinkStore caseAssets,
    IMembershipStore memberships,
    ICaseHistoryStore history,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock,
    IOrganizationStore orgs)
{
    private async Task<Result> EnsureWritableAsync(Guid orgId, CancellationToken ct)
    {
        var org = await orgs.GetAsync(orgId, ct);
        return org is null
            ? Result.Fail(Errors.NotFound("organization", orgId.ToString()))
            : org.Status != OrgStatus.Active
                ? Result.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."))
                : Result.Ok();
    }

    private static string? BlankToNull(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();

    private async Task<Result<QualityInspection>> LoadInspectionAsync(
        MembershipContext ctx, Guid inspectionId, Guid caseId, CancellationToken ct)
    {
        var inspection = await inspections.GetAsync(inspectionId, ct);
        if (inspection is null || inspection.OrgId != ctx.OrgId || inspection.CaseId != caseId)
            return Result<QualityInspection>.Fail(Errors.NotFound("inspection", inspectionId.ToString()));
        return Result<QualityInspection>.Ok(inspection);
    }

    private async Task<Result> CheckEvidenceAsync(
        MembershipContext ctx, Guid caseId, Guid? evidenceAssetId, CancellationToken ct)
    {
        if (!evidenceAssetId.HasValue) return Result.Ok();
        var asset = await assets.GetAsync(evidenceAssetId.Value, ct);
        if (asset is null || asset.OrgId != ctx.OrgId || asset.IsDeleted)
            return Result.Fail(Errors.NotFound("asset", evidenceAssetId.Value.ToString()));
        if (!await caseAssets.ExistsAsync(ctx.OrgId, caseId, evidenceAssetId.Value, ct))
            return Result.Fail(Errors.Validation("Evidence must be a file linked to the nonconformance's case."));
        return Result.Ok();
    }

    public async Task<Result<IReadOnlyList<NonconformanceDetails>>> ListForCaseAsync(
        MembershipContext ctx, Guid caseId, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.read")) return Result<IReadOnlyList<NonconformanceDetails>>.Fail(Errors.Forbidden());
        var kase = await cases.GetAsync(caseId, ct);
        if (kase is null || kase.OrgId != ctx.OrgId)
            return Result<IReadOnlyList<NonconformanceDetails>>.Fail(Errors.NotFound("case", caseId.ToString()));
        var rows = await ncrs.ListForCaseAsync(ctx.OrgId, caseId, ct);
        return Result<IReadOnlyList<NonconformanceDetails>>.Ok(rows.Select(ToDetails).ToList());
    }

    public async Task<Result<IReadOnlyList<NonconformanceDetails>>> ListOpenAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.read")) return Result<IReadOnlyList<NonconformanceDetails>>.Fail(Errors.Forbidden());
        var rows = await ncrs.ListOpenAsync(ctx.OrgId, 50, ct);
        return Result<IReadOnlyList<NonconformanceDetails>>.Ok(rows.Select(ToDetails).ToList());
    }

    public async Task<Result<NonconformanceDetails>> GetAsync(
        MembershipContext ctx, Guid ncrId, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.read")) return Result<NonconformanceDetails>.Fail(Errors.Forbidden());
        var row = await ncrs.GetAsync(ncrId, ct);
        if (row is null || row.OrgId != ctx.OrgId)
            return Result<NonconformanceDetails>.Fail(Errors.NotFound("nonconformance", ncrId.ToString()));
        return Result<NonconformanceDetails>.Ok(ToDetails(row));
    }

    public async Task<Result<NonconformanceDetails>> CreateAsync(
        MembershipContext ctx, Guid caseId, Guid inspectionId, string category,
        string title, string description, Guid? evidenceAssetId, Guid? taskId,
        Guid? operationId, Guid? equipmentId, Guid? materialMovementId, string? opKey,
        CancellationToken ct = default)
    {
        if (!ctx.Has("quality.inspect")) return Result<NonconformanceDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<NonconformanceDetails>.Fail(writable.Error);
        opKey = BlankToNull(opKey);
        if (opKey is not null)
        {
            if (opKey.Length > 100)
                return Result<NonconformanceDetails>.Fail(Errors.Validation("Idempotency key is limited to 100 characters."));
            var replay = await ncrs.GetByOpKeyAsync(ctx.OrgId, opKey, ct);
            if (replay is not null) return Result<NonconformanceDetails>.Ok(ToDetails(replay));
        }
        var loaded = await LoadInspectionAsync(ctx, inspectionId, caseId, ct);
        if (loaded.IsFailure) return Result<NonconformanceDetails>.Fail(loaded.Error);
        if (loaded.Value.Verdict != InspectionVerdict.Fail)
            return Result<NonconformanceDetails>.Fail(Errors.Conflict(
                "A nonconformance grounds in a failed inspection; passing inspections need no NCR."));
        category = BlankToNull(category) ?? "Unknown";
        if (category.Length > 64)
            return Result<NonconformanceDetails>.Fail(Errors.Validation("Category is limited to 64 characters."));
        title = (title ?? string.Empty).Trim();
        if (title.Length is < 2 or > 200)
            return Result<NonconformanceDetails>.Fail(Errors.Validation("Title is required (2-200 characters)."));
        description = (description ?? string.Empty).Trim();
        if (description.Length is < 1 or > 2000)
            return Result<NonconformanceDetails>.Fail(Errors.Validation("Description is required (1-2000 characters)."));
        var evidence = await CheckEvidenceAsync(ctx, caseId, evidenceAssetId, ct);
        if (evidence.IsFailure) return Result<NonconformanceDetails>.Fail(evidence.Error);
        var refs = await CheckRefsAsync(ctx, caseId, taskId, operationId, equipmentId, materialMovementId, ct);
        if (refs.IsFailure) return Result<NonconformanceDetails>.Fail(refs.Error);
        var row = new Nonconformance
        {
            NcrId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            CaseId = caseId,
            InspectionId = inspectionId,
            TaskId = taskId,
            OperationId = operationId,
            EquipmentId = equipmentId,
            MaterialMovementId = materialMovementId,
            Category = category,
            Title = title,
            Description = description,
            EvidenceAssetId = evidenceAssetId,
            ReporterMembershipId = ctx.MembershipId,
            Status = NonconformanceStatus.Open,
            OpKey = opKey,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow
        };
        await ncrs.AddAsync(row, ct);
        await AddHistoryAsync(ctx, caseId, "case.ncr-opened", title, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        {
            if (opKey is not null)
            {
                var replay = await ncrs.GetByOpKeyAsync(ctx.OrgId, opKey, ct);
                if (replay is not null) return Result<NonconformanceDetails>.Ok(ToDetails(replay));
            }
            return Result<NonconformanceDetails>.Fail(Errors.Conflict("Nonconformance changed concurrently; refresh and retry."));
        }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "quality.ncr.created",
            "nonconformance", row.NcrId.ToString(), "success", detail: title, ct: ct);
        return Result<NonconformanceDetails>.Ok(ToDetails(row));
    }

    public async Task<Result<NonconformanceDetails>> TransitionAsync(
        MembershipContext ctx, Guid ncrId, string toStatus, Guid? ownerId,
        string? resolutionNote, CancellationToken ct = default)
    {
        var needsOverride = toStatus is "Resolved" or "Closed";
        if (!ctx.Has(needsOverride ? "quality.override" : "quality.inspect"))
            return Result<NonconformanceDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<NonconformanceDetails>.Fail(writable.Error);
        var row = await ncrs.GetAsync(ncrId, ct);
        if (row is null || row.OrgId != ctx.OrgId)
            return Result<NonconformanceDetails>.Fail(Errors.NotFound("nonconformance", ncrId.ToString()));
        if (!Enum.TryParse<NonconformanceStatus>(toStatus, ignoreCase: true, out var to) || !Enum.IsDefined(to))
            return Result<NonconformanceDetails>.Fail(Errors.Validation("Unknown nonconformance status."));
        if (!NonconformanceTransitions.Can(row.Status, to))
            return Result<NonconformanceDetails>.Fail(Errors.Conflict(
                $"Transition {row.Status} → {to} is not allowed."));
        if (ownerId.HasValue)
        {
            var member = await memberships.GetAsync(ownerId.Value, ct);
            if (member is null || member.OrgId != ctx.OrgId || member.Status != Domain.Identity.MembershipStatus.Active)
                return Result<NonconformanceDetails>.Fail(Errors.Validation("Owner must be an active member of this organization."));
            row.OwnerMembershipId = member.MembershipId;
        }
        if (to == NonconformanceStatus.InRework && !row.ReworkTaskId.HasValue)
            return Result<NonconformanceDetails>.Fail(Errors.Conflict(
                "Link the rework task before moving to InRework."));
        if (to == NonconformanceStatus.AwaitingVerification)
        {
            var rework = row.ReworkTaskId.HasValue ? await tasks.GetAsync(row.ReworkTaskId.Value, ct) : null;
            if (rework is null || rework.OrgId != ctx.OrgId)
                return Result<NonconformanceDetails>.Fail(Errors.Conflict("Rework context is missing; cannot await verification."));
            if (rework.Status != ProductionTaskStatus.Completed)
                return Result<NonconformanceDetails>.Fail(Errors.Conflict(
                    $"Rework must be completed first (current: {rework.Status})."));
        }
        if (to == NonconformanceStatus.Resolved)
        {
            resolutionNote = BlankToNull(resolutionNote);
            if (resolutionNote is null || resolutionNote.Length < 3)
                return Result<NonconformanceDetails>.Fail(Errors.Validation("A resolution note is required (min 3 characters)."));
            if (resolutionNote.Length > 1000)
                return Result<NonconformanceDetails>.Fail(Errors.Validation("Resolution note is limited to 1000 characters."));
            if (!await HasPassingReinspectionAsync(ctx, row, ct))
                return Result<NonconformanceDetails>.Fail(Errors.Conflict(
                    "A passing reinspection after the rework is required before resolving."));
            row.ResolutionNote = resolutionNote;
        }
        row.Status = to;
        await ncrs.UpdateAsync(row, ct);
        await AddHistoryAsync(ctx, row.CaseId, $"case.ncr-{to.ToString().ToLowerInvariant()}", row.Title, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<NonconformanceDetails>.Fail(Errors.Conflict("Nonconformance changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "quality.ncr.transitioned",
            "nonconformance", row.NcrId.ToString(), "success", detail: to.ToString(), ct: ct);
        return Result<NonconformanceDetails>.Ok(ToDetails(row));
    }

    public async Task<Result<NonconformanceDetails>> LinkReworkAsync(
        MembershipContext ctx, Guid ncrId, Guid reworkTaskId, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.inspect")) return Result<NonconformanceDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<NonconformanceDetails>.Fail(writable.Error);
        var row = await ncrs.GetAsync(ncrId, ct);
        if (row is null || row.OrgId != ctx.OrgId)
            return Result<NonconformanceDetails>.Fail(Errors.NotFound("nonconformance", ncrId.ToString()));
        if (row.Status is NonconformanceStatus.Resolved or NonconformanceStatus.Closed)
            return Result<NonconformanceDetails>.Fail(Errors.Conflict($"A {row.Status} record cannot gain a rework link."));
        var task = await tasks.GetAsync(reworkTaskId, ct);
        if (task is null || task.OrgId != ctx.OrgId || task.CaseId != row.CaseId)
            return Result<NonconformanceDetails>.Fail(Errors.NotFound("task", reworkTaskId.ToString()));
        if (task.Kind != ProductionTaskKind.Rework || task.SourceInspectionId != row.InspectionId)
            return Result<NonconformanceDetails>.Fail(Errors.Validation(
                "Only the rework task created from this nonconformance's inspection can be linked."));
        row.ReworkTaskId = task.TaskId;
        if (task.TaskId != Guid.Empty) row.TaskId ??= task.TaskId;
        await ncrs.UpdateAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<NonconformanceDetails>.Fail(Errors.Conflict("Nonconformance changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "quality.ncr.rework-linked",
            "nonconformance", row.NcrId.ToString(), "success", detail: task.TaskId.ToString(), ct: ct);
        return Result<NonconformanceDetails>.Ok(ToDetails(row));
    }

    private async Task<bool> HasPassingReinspectionAsync(MembershipContext ctx, Nonconformance row, CancellationToken ct)
    {
        if (!row.ReworkTaskId.HasValue) return false;
        var rework = await tasks.GetAsync(row.ReworkTaskId.Value, ct);
        if (rework is null) return false;
        var found = await inspections.ListForCaseAsync(ctx.OrgId, row.CaseId, ct);
        return found.Any(i => i.Verdict == InspectionVerdict.Pass && i.CreatedAtUtc > rework.CreatedAtUtc);
    }

    private async Task<Result> CheckRefsAsync(
        MembershipContext ctx, Guid caseId, Guid? taskId, Guid? operationId,
        Guid? equipmentId, Guid? movementId, CancellationToken ct)
    {
        if (taskId.HasValue)
        {
            var task = await tasks.GetAsync(taskId.Value, ct);
            if (task is null || task.OrgId != ctx.OrgId || task.CaseId != caseId)
                return Result.Fail(Errors.NotFound("task", taskId.Value.ToString()));
        }
        if (operationId.HasValue)
        {
            var op = await operations.GetAsync(operationId.Value, ct);
            if (op is null || op.OrgId != ctx.OrgId)
                return Result.Fail(Errors.NotFound("operation", operationId.Value.ToString()));
            var parent = await tasks.GetAsync(op.TaskId, ct);
            if (parent is null || parent.OrgId != ctx.OrgId || parent.CaseId != caseId)
                return Result.Fail(Errors.NotFound("operation", operationId.Value.ToString()));
        }
        if (equipmentId.HasValue)
        {
            var eq = await equipment.GetAsync(equipmentId.Value, ct);
            if (eq is null || eq.OrgId != ctx.OrgId)
                return Result.Fail(Errors.NotFound("equipment", equipmentId.Value.ToString()));
        }
        if (movementId.HasValue)
        {
            var movement = await movements.GetAsync(movementId.Value, ct);
            if (movement is null || movement.OrgId != ctx.OrgId)
                return Result.Fail(Errors.NotFound("movement", movementId.Value.ToString()));
        }
        return Result.Ok();
    }

    private async Task AddHistoryAsync(MembershipContext ctx, Guid caseId, string action, string? detail, CancellationToken ct) =>
        await history.AddEventAsync(new CaseEvent
        {
            OrgId = ctx.OrgId, CaseId = caseId, Action = action,
            ActorMembershipId = ctx.MembershipId, Detail = detail, CreatedAtUtc = clock.UtcNow
        }, ct);

    private static NonconformanceDetails ToDetails(Nonconformance n) => new(
        n.NcrId, n.CaseId, n.InspectionId, n.TaskId, n.OperationId, n.EquipmentId, n.MaterialMovementId,
        n.Category, n.Title, n.Description, n.EvidenceAssetId, n.ReporterMembershipId, n.OwnerMembershipId,
        n.Status.ToString(), n.ReworkTaskId, n.ResolutionNote, n.OpKey,
        n.CreatedByMembershipId, n.CreatedAtUtc);
}
