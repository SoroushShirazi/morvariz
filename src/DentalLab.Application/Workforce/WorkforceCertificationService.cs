// Module 06: certification catalog and technician certification lifecycle.
// Expiry validity is computed from the current date in the organization time
// zone; a stored Verified status never overrides an elapsed expiry date.

using System.Text.Json;
using DentalLab.Application.Audit;
using DentalLab.Application.Common;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Notifications;
using DentalLab.Application.Workforce.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Workforce;

namespace DentalLab.Application.Workforce;

public sealed class WorkforceCertificationService(
    IWorkforceManagementStore store,
    IOrganizationStore orgs,
    IMembershipStore memberships,
    WorkforceRosterLoader loader,
    WorkforceRevalidationService revalidation,
    NotificationService notifications,
    IAuditWriter audit,
    IClock clock)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private async Task<(WorkforceSettings Settings, IReadOnlyList<int> WarningDays, string OrgTimeZone, DateOnly Today)> ContextAsync(
        Guid orgId, CancellationToken ct)
    {
        var s = await store.GetSettingsAsync(orgId, ct) ?? new WorkforceSettings { OrgId = orgId, UpdatedAtUtc = clock.UtcNow };
        var tz = await WorkforceSupport.OrgTimeZoneAsync(orgs, orgId, ct);
        DateOnly today;
        try { today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.UtcNow, TimeZoneInfo.FindSystemTimeZoneById(tz)).DateTime); }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException) { today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime); }
        return (s, s.WarningDays(), tz, today);
    }

    private async Task<Error?> CheckSoDAsync(MembershipContext ctx, Guid subjectMembershipId, string? reason, CancellationToken ct)
    {
        if (ctx.MembershipId != subjectMembershipId) return null;
        var s = await store.GetSettingsAsync(ctx.OrgId, ct) ?? new WorkforceSettings { OrgId = ctx.OrgId };
        if (!s.SeparationOfDutiesEnabled) return null;
        if (!s.AllowSelfApprovalException)
            return Errors.Forbidden("Separation of duties: a technician cannot verify their own certification.");
        if (!ctx.Has("workforce.manage"))
            return Errors.Forbidden("The self-approval exception requires workforce.manage in addition to verification permission.");
        if (string.IsNullOrWhiteSpace(reason))
            return Errors.Validation("A written reason is required when using the configured self-approval exception.");
        return null;
    }

    private async Task<Result> ValidateDocumentAsync(Guid orgId, Guid membershipId, Guid? documentId, CancellationToken ct)
    {
        if (documentId is null) return Result.Ok();
        var doc = await store.GetDocumentAsync(orgId, documentId.Value, ct);
        if (doc is null) return Result.Fail(Errors.NotFound("workforce-document", documentId.Value.ToString()));
        if (doc.MembershipId != membershipId)
            return Result.Fail(Errors.Validation("Supporting document must belong to the same technician."));
        return Result.Ok();
    }

    private async Task TryRevalidateAsync(MembershipContext ctx, Guid membershipId, string trigger, string reason, CancellationToken ct)
    {
        try { await revalidation.RevalidateForMembershipAsync(ctx.OrgId, ctx.MembershipId, membershipId, trigger, reason, ct); }
        catch (Exception ex) when (ex is not OperationCanceledException) { /* non-blocking review marker */ }
    }

    private async Task NotifyReviewersAsync(Guid orgId, Guid actor, string eventType, Guid certId, string suffix, CancellationToken ct)
    {
        var users = await store.ListUserIdsForPermissionAsync(orgId, "workforce.verify", ct);
        await WorkforceSupport.SafeNotifyAsync(store, notifications, orgId, users, eventType, "workforce",
            "certification", certId, actor, suffix, ct);
    }

    // ---------------------------------------------------------------------
    // Certification type catalog
    // ---------------------------------------------------------------------
    private static IReadOnlyList<string> ParseOps(string json)
    {
        try { return JsonSerializer.Deserialize<List<string>>(json, Json) ?? []; }
        catch (JsonException) { return []; }
    }
    private static IReadOnlyList<Guid> ParseSkillIds(string json)
    {
        try { return JsonSerializer.Deserialize<List<Guid>>(json, Json) ?? []; }
        catch (JsonException) { return []; }
    }

    private static CertificationTypeView ToTypeView(CertificationType t) => new(
        t.CertificationTypeId, t.Code, t.Name, t.IssuingOrganization, t.RequiredIssuingBody, t.Description,
        t.Category, t.DefaultValidityMonths, t.RenewalRequirements, t.IsMandatory, ParseOps(t.ApplicableOperationsJson),
        ParseSkillIds(t.ApplicableSkillIdsJson), t.IsActive, WorkforceSupport.Iso(t.UpdatedAtUtc),
        RowVersionCodec.ToToken(t.RowVersion) ?? string.Empty);

    public async Task<Result<IReadOnlyList<CertificationTypeView>>> ListTypesAsync(
        MembershipContext ctx, bool activeOnly = false, CancellationToken ct = default)
    {
        if (!ctx.Has("workforce.read")) return Result<IReadOnlyList<CertificationTypeView>>.Fail(Errors.Forbidden());
        var rows = await store.ListCertificationTypesAsync(ctx.OrgId, activeOnly, ct);
        return Result<IReadOnlyList<CertificationTypeView>>.Ok(rows.Select(ToTypeView).ToList());
    }

    private async Task<Result> ValidateTypeAsync(
        Guid orgId, Guid? excludeId, string code, string name, int? validityMonths, string? issuingOrg,
        string? requiredBody, string? description, string? renewal, IReadOnlyList<string>? ops,
        IReadOnlyList<Guid>? skillIds, CancellationToken ct)
    {
        if (code.Length is < 1 or > 64) return Result.Fail(Errors.Validation("Certification type code is required (1-64 characters)."));
        if (name.Length is < 2 or > 150) return Result.Fail(Errors.Validation("Certification type name is required (2-150 characters)."));
        if (validityMonths is { } vm && vm is < 1 or > 240) return Result.Fail(Errors.Validation("Default validity months must be 1-240."));
        if (WorkforceSupport.BlankToNull(issuingOrg) is { Length: > 200 }) return Result.Fail(Errors.Validation("Issuing organization is limited to 200 characters."));
        if (WorkforceSupport.BlankToNull(requiredBody) is { Length: > 200 }) return Result.Fail(Errors.Validation("Required issuing body is limited to 200 characters."));
        if (WorkforceSupport.BlankToNull(description) is { Length: > 2000 }) return Result.Fail(Errors.Validation("Description is limited to 2000 characters."));
        if (WorkforceSupport.BlankToNull(renewal) is { Length: > 1000 }) return Result.Fail(Errors.Validation("Renewal requirements are limited to 1000 characters."));
        var existing = await store.ListCertificationTypesAsync(orgId, false, ct);
        if (existing.Any(t => t.CertificationTypeId != excludeId && string.Equals(t.Code, code, StringComparison.OrdinalIgnoreCase)))
            return Result.Fail(Errors.Conflict("A certification type with this code already exists."));
        if (ops is { Count: > 50 } || ops?.Any(o => string.IsNullOrWhiteSpace(o) || o.Trim().Length > 100) == true)
            return Result.Fail(Errors.Validation("Applicable operations support up to 50 entries (max 100 chars each)."));
        if (skillIds is { Count: > 100 }) return Result.Fail(Errors.Validation("Too many applicable skills."));
        if (skillIds is { Count: > 0 })
        {
            var skills = (await store.ListSkillsAsync(orgId, ct)).Select(s => s.SkillId).ToHashSet();
            var missing = skillIds.FirstOrDefault(id => !skills.Contains(id));
            if (missing != Guid.Empty) return Result.Fail(Errors.NotFound("skill", missing.ToString()));
        }
        return Result.Ok();
    }

    public async Task<Result<CertificationTypeView>> CreateTypeAsync(
        MembershipContext ctx, CertificationTypeInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("workforce.skills.manage")) return Result<CertificationTypeView>.Fail(Errors.Forbidden());
        var writable = await WorkforceSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CertificationTypeView>.Fail(writable.Error);
        var code = (input.Code ?? string.Empty).Trim().ToUpperInvariant();
        var name = (input.Name ?? string.Empty).Trim();
        var validation = await ValidateTypeAsync(ctx.OrgId, null, code, name, input.DefaultValidityMonths,
            input.IssuingOrganization, input.RequiredIssuingBody, input.Description, input.RenewalRequirements,
            input.ApplicableOperations, input.ApplicableSkillIds, ct);
        if (validation.IsFailure) return Result<CertificationTypeView>.Fail(validation.Error);
        var now = clock.UtcNow;
        var row = new CertificationType
        {
            CertificationTypeId = Guid.NewGuid(), OrgId = ctx.OrgId, Code = code, Name = name,
            IssuingOrganization = WorkforceSupport.BlankToNull(input.IssuingOrganization),
            RequiredIssuingBody = WorkforceSupport.BlankToNull(input.RequiredIssuingBody),
            Description = WorkforceSupport.BlankToNull(input.Description),
            Category = WorkforceSupport.BlankToNull(input.Category),
            DefaultValidityMonths = input.DefaultValidityMonths,
            RenewalRequirements = WorkforceSupport.BlankToNull(input.RenewalRequirements),
            IsMandatory = input.IsMandatory ?? false,
            ApplicableOperationsJson = JsonSerializer.Serialize(
                (input.ApplicableOperations ?? []).Select(o => o.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList(), Json),
            ApplicableSkillIdsJson = JsonSerializer.Serialize(
                (input.ApplicableSkillIds ?? []).Distinct().ToList(), Json),
            IsActive = input.IsActive ?? true, CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = now, UpdatedAtUtc = now
        };
        await store.AddCertificationTypeAsync(row, ct);
        await store.SaveChangesAsync(ct);
        await WorkforceSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "workforce.certification-type.created",
            "certification-type", row.CertificationTypeId, "success", $"{code};{name}", ct);
        return Result<CertificationTypeView>.Ok(ToTypeView(row));
    }

    public async Task<Result<CertificationTypeView>> UpdateTypeAsync(
        MembershipContext ctx, Guid typeId, CertificationTypeInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("workforce.skills.manage")) return Result<CertificationTypeView>.Fail(Errors.Forbidden());
        var writable = await WorkforceSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<CertificationTypeView>.Fail(writable.Error);
        var row = await store.GetCertificationTypeAsync(ctx.OrgId, typeId, ct);
        if (row is null) return Result<CertificationTypeView>.Fail(Errors.NotFound("certification-type", typeId.ToString()));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<CertificationTypeView>.Fail(Errors.Conflict("Certification type changed concurrently; reload and retry."));
        var code = (input.Code ?? string.Empty).Trim().ToUpperInvariant();
        var name = (input.Name ?? string.Empty).Trim();
        var validation = await ValidateTypeAsync(ctx.OrgId, typeId, code, name, input.DefaultValidityMonths,
            input.IssuingOrganization, input.RequiredIssuingBody, input.Description, input.RenewalRequirements,
            input.ApplicableOperations, input.ApplicableSkillIds, ct);
        if (validation.IsFailure) return Result<CertificationTypeView>.Fail(validation.Error);
        row.Code = code;
        row.Name = name;
        row.IssuingOrganization = WorkforceSupport.BlankToNull(input.IssuingOrganization);
        row.RequiredIssuingBody = WorkforceSupport.BlankToNull(input.RequiredIssuingBody);
        row.Description = WorkforceSupport.BlankToNull(input.Description);
        row.Category = WorkforceSupport.BlankToNull(input.Category);
        row.DefaultValidityMonths = input.DefaultValidityMonths;
        row.RenewalRequirements = WorkforceSupport.BlankToNull(input.RenewalRequirements);
        row.IsMandatory = input.IsMandatory ?? row.IsMandatory;
        row.ApplicableOperationsJson = JsonSerializer.Serialize(
            (input.ApplicableOperations ?? []).Select(o => o.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList(), Json);
        row.ApplicableSkillIdsJson = JsonSerializer.Serialize((input.ApplicableSkillIds ?? []).Distinct().ToList(), Json);
        row.IsActive = input.IsActive ?? row.IsActive;
        row.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateCertificationTypeAsync(row, ct);
        try { await store.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<CertificationTypeView>.Fail(Errors.Conflict("Certification type changed concurrently; reload and retry.")); }
        await WorkforceSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "workforce.certification-type.updated",
            "certification-type", row.CertificationTypeId, "success", $"{code};{name}", ct);
        return Result<CertificationTypeView>.Ok(ToTypeView(row));
    }

    // ---------------------------------------------------------------------
    // Technician certifications
    // ---------------------------------------------------------------------
    private async Task<TechnicianCertificationView> ToViewAsync(
        Guid orgId, TechnicianCertification c, Dictionary<Guid, string> names,
        Dictionary<Guid, CertificationType> types, Dictionary<Guid, WorkforceDocument> docs,
        IReadOnlyList<int> warningDays, DateOnly today)
    {
        var effective = WorkforceSupport.EffectiveCertificationStatus(c, today, warningDays);
        int? days = c.ExpiryDate is { } e ? e.DayNumber - today.DayNumber : null;
        types.TryGetValue(c.CertificationTypeId, out var type);
        var docName = c.SupportingDocumentId is { } did ? docs.GetValueOrDefault(did)?.FileName : null;
        return new TechnicianCertificationView(
            c.CertificationId, c.MembershipId, names.GetValueOrDefault(c.MembershipId, "?"), c.CertificationTypeId,
            type?.Code ?? "?", type?.Name ?? "?", c.CertificateNumber, c.IssuingOrganization, c.IssueDate,
            c.ExpiryDate, c.Status, effective, days, c.VerificationMethod, c.ReviewerMembershipId,
            c.ReviewerMembershipId is { } rid ? names.GetValueOrDefault(rid) : null, c.SupportingDocumentId,
            docName, c.Restrictions, c.RenewalStatus, c.Notes,
            c.SubmittedAtUtc.HasValue ? WorkforceSupport.Iso(c.SubmittedAtUtc) : null,
            c.VerifiedAtUtc.HasValue ? WorkforceSupport.Iso(c.VerifiedAtUtc) : null,
            c.RenewalOfCertificationId, c.SupersededByCertificationId, WorkforceSupport.Iso(c.CreatedAtUtc),
            WorkforceSupport.Iso(c.UpdatedAtUtc), RowVersionCodec.ToToken(c.RowVersion) ?? string.Empty);
    }

    private async Task<List<TechnicianCertificationView>> BuildViewsAsync(
        Guid orgId, IReadOnlyList<TechnicianCertification> rows, CancellationToken ct)
    {
        var names = (await store.ListMemberIdentitiesAsync(orgId, ct)).ToDictionary(m => m.MembershipId, m => m.DisplayName);
        var types = (await store.ListCertificationTypesAsync(orgId, false, ct)).ToDictionary(t => t.CertificationTypeId);
        var docs = (await store.ListDocumentsAsync(orgId, null, ct)).ToDictionary(d => d.DocumentId);
        var (_, warnings, _, today) = await ContextAsync(orgId, ct);
        var views = new List<TechnicianCertificationView>();
        foreach (var r in rows) views.Add(await ToViewAsync(orgId, r, names, types, docs, warnings, today));
        return views;
    }

    public async Task<Result<IReadOnlyList<TechnicianCertificationView>>> ListAsync(
        MembershipContext ctx, Guid? membershipId = null, string? status = null, bool? expiring = null,
        CancellationToken ct = default)
    {
        if (membershipId is { } mid)
        {
            if (ctx.MembershipId != mid && !ctx.Has("workforce.read") && !ctx.Has("users.read"))
                return Result<IReadOnlyList<TechnicianCertificationView>>.Fail(Errors.Forbidden());
            var member = await store.GetMemberIdentityAsync(ctx.OrgId, mid, ct);
            if (member is null) return Result<IReadOnlyList<TechnicianCertificationView>>.Fail(Errors.NotFound("technician", mid.ToString()));
            if (ctx.BranchId.HasValue && member.BranchId != ctx.BranchId)
                return Result<IReadOnlyList<TechnicianCertificationView>>.Fail(Errors.Forbidden());
        }
        else if (!ctx.Has("workforce.read") && !ctx.Has("users.read"))
            return Result<IReadOnlyList<TechnicianCertificationView>>.Fail(Errors.Forbidden());
        var rows = await store.ListTechnicianCertificationsAsync(ctx.OrgId, membershipId, ct);
        if (ctx.BranchId.HasValue)
        {
            var identities = (await store.ListMemberIdentitiesAsync(ctx.OrgId, ct))
                .Where(m => m.BranchId == ctx.BranchId).Select(m => m.MembershipId).ToHashSet();
            rows = rows.Where(r => identities.Contains(r.MembershipId)).ToList();
        }
        var views = await BuildViewsAsync(ctx.OrgId, rows, ct);
        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!CertificationStatuses.IsKnown(status) && status != CertificationStatuses.ExpiringSoon)
                return Result<IReadOnlyList<TechnicianCertificationView>>.Fail(Errors.Validation("Unknown certification status filter."));
            views = views.Where(v => string.Equals(v.EffectiveStatus, status, StringComparison.OrdinalIgnoreCase)
                || string.Equals(v.Status, status, StringComparison.OrdinalIgnoreCase)).ToList();
        }
        if (expiring == true) views = views.Where(v => v.EffectiveStatus == CertificationStatuses.ExpiringSoon).ToList();
        if (expiring == false) views = views.Where(v => v.EffectiveStatus != CertificationStatuses.ExpiringSoon).ToList();
        return Result<IReadOnlyList<TechnicianCertificationView>>.Ok(views
            .OrderBy(v => v.ExpiryDate ?? DateOnly.MaxValue).ThenBy(v => v.MemberName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(v => v.CertificationId).ToList());
    }

    public async Task<Result<TechnicianCertificationDetailView>> GetAsync(
        MembershipContext ctx, Guid certificationId, CancellationToken ct = default)
    {
        var row = await store.GetTechnicianCertificationAsync(ctx.OrgId, certificationId, ct);
        if (row is null) return Result<TechnicianCertificationDetailView>.Fail(Errors.NotFound("certification", certificationId.ToString()));
        if (ctx.MembershipId != row.MembershipId && !ctx.Has("workforce.read") && !ctx.Has("users.read"))
            return Result<TechnicianCertificationDetailView>.Fail(Errors.Forbidden());
        if (ctx.BranchId.HasValue)
        {
            var m = await store.GetMemberIdentityAsync(ctx.OrgId, row.MembershipId, ct);
            if (m is null || m.BranchId != ctx.BranchId) return Result<TechnicianCertificationDetailView>.Fail(Errors.Forbidden());
        }
        var view = (await BuildViewsAsync(ctx.OrgId, [row], ct)).Single();
        var names = (await store.ListMemberIdentitiesAsync(ctx.OrgId, ct)).ToDictionary(m => m.MembershipId, m => m.DisplayName);
        var history = (await store.ListCertificationHistoryAsync(ctx.OrgId, certificationId, ct))
            .Select(h => new CertificationStateHistoryView(h.HistoryId, h.PreviousStatus, h.NewStatus,
                h.ActorMembershipId, names.GetValueOrDefault(h.ActorMembershipId), h.Note,
                WorkforceSupport.Iso(h.OccurredAtUtc))).ToList();
        return Result<TechnicianCertificationDetailView>.Ok(new TechnicianCertificationDetailView(view, history));
    }

    private DateOnly? ComputeDefaultExpiry(CertificationType type, DateOnly? issueDate)
    {
        if (type.DefaultValidityMonths is not { } months || months <= 0) return null;
        var basis = issueDate ?? DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        try { return basis.AddMonths(months); }
        catch (ArgumentOutOfRangeException) { return null; }
    }

    public async Task<Result<TechnicianCertificationView>> CreateAsync(
        MembershipContext ctx, TechnicianCertificationCreateInput input, CancellationToken ct = default)
    {
        var writable = await WorkforceSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<TechnicianCertificationView>.Fail(writable.Error);
        if (ctx.MembershipId != input.MembershipId && !ctx.Has("workforce.manage"))
            return Result<TechnicianCertificationView>.Fail(Errors.Forbidden());
        var member = await memberships.GetAsync(input.MembershipId, ct);
        if (member is null || member.OrgId != ctx.OrgId || member.Status != Domain.Identity.MembershipStatus.Active)
            return Result<TechnicianCertificationView>.Fail(Errors.NotFound("technician", input.MembershipId.ToString()));
        var type = await store.GetCertificationTypeAsync(ctx.OrgId, input.CertificationTypeId, ct);
        if (type is null) return Result<TechnicianCertificationView>.Fail(Errors.NotFound("certification-type", input.CertificationTypeId.ToString()));
        if (!type.IsActive) return Result<TechnicianCertificationView>.Fail(Errors.Validation("Certification type is inactive."));
        if (input.IssueDate.HasValue && input.ExpiryDate.HasValue && input.ExpiryDate < input.IssueDate)
            return Result<TechnicianCertificationView>.Fail(Errors.Validation("Expiry date cannot precede issue date."));
        var expiry = input.ExpiryDate ?? ComputeDefaultExpiry(type, input.IssueDate);
        if (input.CertificateNumber is { Length: > 100 } || input.IssuingOrganization is { Length: > 200 })
            return Result<TechnicianCertificationView>.Fail(Errors.Validation("Certificate number/issuing organization is too long."));
        if (input.Notes is { Length: > 1000 }) return Result<TechnicianCertificationView>.Fail(Errors.Validation("Notes are limited to 1000 characters."));
        var docCheck = await ValidateDocumentAsync(ctx.OrgId, input.MembershipId, input.SupportingDocumentId, ct);
        if (docCheck.IsFailure) return Result<TechnicianCertificationView>.Fail(docCheck.Error);
        var now = clock.UtcNow;
        var row = new TechnicianCertification
        {
            CertificationId = Guid.NewGuid(), OrgId = ctx.OrgId, MembershipId = input.MembershipId,
            CertificationTypeId = input.CertificationTypeId,
            CertificateNumber = WorkforceSupport.BlankToNull(input.CertificateNumber),
            IssuingOrganization = WorkforceSupport.BlankToNull(input.IssuingOrganization) ?? type.IssuingOrganization,
            IssueDate = input.IssueDate, ExpiryDate = expiry, Status = CertificationStatuses.Draft,
            SupportingDocumentId = input.SupportingDocumentId, Notes = WorkforceSupport.BlankToNull(input.Notes),
            CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now, UpdatedAtUtc = now
        };
        await store.AddTechnicianCertificationAsync(row, ct);
        await store.AddCertificationHistoryAsync(new CertificationStateHistory
        {
            HistoryId = Guid.NewGuid(), OrgId = ctx.OrgId, CertificationId = row.CertificationId,
            PreviousStatus = string.Empty, NewStatus = row.Status, ActorMembershipId = ctx.MembershipId,
            Note = "Certification record created", OccurredAtUtc = now
        }, ct);
        await store.SaveChangesAsync(ct);
        await WorkforceSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "workforce.certification.created",
            "certification", row.CertificationId, "success", $"member={row.MembershipId};type={row.CertificationTypeId}", ct);
        return Result<TechnicianCertificationView>.Ok((await BuildViewsAsync(ctx.OrgId, [row], ct)).Single());
    }

    public async Task<Result<TechnicianCertificationView>> SubmitAsync(
        MembershipContext ctx, Guid certificationId, TechnicianCertificationSubmitInput? input = null,
        CancellationToken ct = default)
    {
        var writable = await WorkforceSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<TechnicianCertificationView>.Fail(writable.Error);
        var row = await store.GetTechnicianCertificationAsync(ctx.OrgId, certificationId, ct);
        if (row is null) return Result<TechnicianCertificationView>.Fail(Errors.NotFound("certification", certificationId.ToString()));
        if (ctx.MembershipId != row.MembershipId && !ctx.Has("workforce.manage"))
            return Result<TechnicianCertificationView>.Fail(Errors.Forbidden());
        if (row.Status != CertificationStatuses.Draft)
            return Result<TechnicianCertificationView>.Fail(Errors.Conflict($"Only draft certifications can be submitted (current: {row.Status})."));
        var now = clock.UtcNow;
        var previous = row.Status;
        row.Status = CertificationStatuses.Submitted;
        row.SubmittedAtUtc = now;
        row.Notes = WorkforceSupport.AppendAuditDetail(row.Notes, WorkforceSupport.BlankToNull(input?.Note) ?? "Submitted for verification");
        row.UpdatedAtUtc = now;
        await store.UpdateTechnicianCertificationAsync(row, ct);
        await store.AddCertificationHistoryAsync(new CertificationStateHistory
        {
            HistoryId = Guid.NewGuid(), OrgId = ctx.OrgId, CertificationId = row.CertificationId,
            PreviousStatus = previous, NewStatus = row.Status, ActorMembershipId = ctx.MembershipId,
            Note = WorkforceSupport.BlankToNull(input?.Note) ?? "Submitted for verification", OccurredAtUtc = now
        }, ct);
        await store.SaveChangesAsync(ct);
        await WorkforceSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "workforce.certification.submitted",
            "certification", row.CertificationId, "success", $"member={row.MembershipId}", ct);
        await NotifyReviewersAsync(ctx.OrgId, ctx.MembershipId, NotificationEvents.WorkforceCertificationSubmitted,
            row.CertificationId, row.CertificationId.ToString("N"), ct);
        return Result<TechnicianCertificationView>.Ok((await BuildViewsAsync(ctx.OrgId, [row], ct)).Single());
    }

    public async Task<Result<TechnicianCertificationDetailView>> VerifyAsync(
        MembershipContext ctx, Guid certificationId, TechnicianCertificationVerifyInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("workforce.verify")) return Result<TechnicianCertificationDetailView>.Fail(Errors.Forbidden());
        var writable = await WorkforceSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<TechnicianCertificationDetailView>.Fail(writable.Error);
        var row = await store.GetTechnicianCertificationAsync(ctx.OrgId, certificationId, ct);
        if (row is null) return Result<TechnicianCertificationDetailView>.Fail(Errors.NotFound("certification", certificationId.ToString()));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<TechnicianCertificationDetailView>.Fail(Errors.Conflict("Certification changed concurrently; reload and retry."));
        if (row.Status is not (CertificationStatuses.Submitted or CertificationStatuses.PendingVerification))
            return Result<TechnicianCertificationDetailView>.Fail(Errors.Conflict(
                $"Only submitted certifications can be verified (current: {row.Status})."));
        var note = WorkforceSupport.BlankToNull(input.Note);
        if (note is null || note.Length is < 3 or > 1000)
            return Result<TechnicianCertificationDetailView>.Fail(Errors.Validation("A verification note is required (3-1000 characters)."));
        var sod = await CheckSoDAsync(ctx, row.MembershipId, note, ct);
        if (sod is not null) return Result<TechnicianCertificationDetailView>.Fail(sod);
        var (_, _, _, today) = await ContextAsync(ctx.OrgId, ct);
        var type = await store.GetCertificationTypeAsync(ctx.OrgId, row.CertificationTypeId, ct);
        if (type is null) return Result<TechnicianCertificationDetailView>.Fail(Errors.NotFound("certification-type", row.CertificationTypeId.ToString()));
        var issue = input.IssueDate ?? row.IssueDate;
        var expiry = input.ExpiryDate ?? row.ExpiryDate ?? ComputeDefaultExpiry(type, issue);
        if (issue.HasValue && expiry.HasValue && expiry < issue)
            return Result<TechnicianCertificationDetailView>.Fail(Errors.Validation("Expiry date cannot precede issue date."));
        if (expiry.HasValue && expiry.Value < today)
            return Result<TechnicianCertificationDetailView>.Fail(Errors.Validation("Cannot verify a certification that is already expired."));
        var issuing = WorkforceSupport.BlankToNull(input.IssuingOrganization) ?? row.IssuingOrganization ?? type.IssuingOrganization;
        if (!string.IsNullOrWhiteSpace(type.RequiredIssuingBody)
            && !string.Equals(WorkforceSupport.BlankToNull(issuing), type.RequiredIssuingBody, StringComparison.OrdinalIgnoreCase))
            return Result<TechnicianCertificationDetailView>.Fail(Errors.Validation(
                $"This certification type requires issuing body '{type.RequiredIssuingBody}'."));
        if (input.Restrictions is { Length: > 500 }) return Result<TechnicianCertificationDetailView>.Fail(Errors.Validation("Restrictions are limited to 500 characters."));
        var now = clock.UtcNow;
        var previous = row.Status;
        row.CertificateNumber = WorkforceSupport.BlankToNull(input.CertificateNumber) ?? row.CertificateNumber;
        row.IssuingOrganization = issuing;
        row.IssueDate = issue;
        row.ExpiryDate = expiry;
        row.Status = CertificationStatuses.Verified;
        row.VerificationMethod = WorkforceSupport.BlankToNull(input.VerificationMethod) ?? "Document/evidence review";
        row.ReviewerMembershipId = ctx.MembershipId;
        row.VerifiedAtUtc = now;
        row.Restrictions = WorkforceSupport.BlankToNull(input.Restrictions);
        row.Notes = WorkforceSupport.AppendAuditDetail(row.Notes, $"Verified: {note}");
        if (row.RenewalOfCertificationId.HasValue) row.RenewalStatus = CertificationRenewalStatuses.Approved;
        row.UpdatedAtUtc = now;
        await store.UpdateTechnicianCertificationAsync(row, ct);
        await store.AddCertificationHistoryAsync(new CertificationStateHistory
        {
            HistoryId = Guid.NewGuid(), OrgId = ctx.OrgId, CertificationId = row.CertificationId,
            PreviousStatus = previous, NewStatus = row.Status, ActorMembershipId = ctx.MembershipId,
            Note = note, OccurredAtUtc = now
        }, ct);
        if (row.RenewalOfCertificationId is { } oldId && oldId != row.CertificationId)
        {
            var old = await store.GetTechnicianCertificationAsync(ctx.OrgId, oldId, ct);
            if (old is not null && old.Status != CertificationStatuses.Superseded)
            {
                var oldPrev = old.Status;
                old.Status = CertificationStatuses.Superseded;
                old.SupersededByCertificationId = row.CertificationId;
                old.RenewalStatus = CertificationRenewalStatuses.Approved;
                old.UpdatedAtUtc = now;
                await store.UpdateTechnicianCertificationAsync(old, ct);
                await store.AddCertificationHistoryAsync(new CertificationStateHistory
                {
                    HistoryId = Guid.NewGuid(), OrgId = ctx.OrgId, CertificationId = old.CertificationId,
                    PreviousStatus = oldPrev, NewStatus = CertificationStatuses.Superseded,
                    ActorMembershipId = ctx.MembershipId,
                    Note = $"Superseded by renewal {row.CertificationId}", OccurredAtUtc = now
                }, ct);
            }
        }
        try { await store.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<TechnicianCertificationDetailView>.Fail(Errors.Conflict("Certification changed concurrently; reload and retry.")); }
        await WorkforceSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "workforce.certification.verified",
            "certification", row.CertificationId, "success",
            $"member={row.MembershipId};type={row.CertificationTypeId};expiry={expiry:yyyy-MM-dd};note={note}", ct);
        await WorkforceSupport.SafeNotifyMembershipAsync(store, memberships, notifications, ctx.OrgId,
            row.MembershipId, row.RenewalOfCertificationId.HasValue
                ? NotificationEvents.WorkforceCertificationRenewalDecided : NotificationEvents.WorkforceCertificationVerified,
            "certification", row.CertificationId, ctx.MembershipId, $"{row.CertificationId:N}:verified", ct);
        await TryRevalidateAsync(ctx, row.MembershipId, "certification-verified",
            $"Certification {type.Name} verified; expiry {expiry:yyyy-MM-dd}.", ct);
        return await GetAsync(ctx, row.CertificationId, ct);
    }

    public async Task<Result<TechnicianCertificationDetailView>> RejectAsync(
        MembershipContext ctx, Guid certificationId, TechnicianCertificationRejectInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("workforce.verify")) return Result<TechnicianCertificationDetailView>.Fail(Errors.Forbidden());
        var writable = await WorkforceSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<TechnicianCertificationDetailView>.Fail(writable.Error);
        var row = await store.GetTechnicianCertificationAsync(ctx.OrgId, certificationId, ct);
        if (row is null) return Result<TechnicianCertificationDetailView>.Fail(Errors.NotFound("certification", certificationId.ToString()));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<TechnicianCertificationDetailView>.Fail(Errors.Conflict("Certification changed concurrently; reload and retry."));
        if (row.Status is not (CertificationStatuses.Submitted or CertificationStatuses.PendingVerification))
            return Result<TechnicianCertificationDetailView>.Fail(Errors.Conflict($"Only submitted certifications can be rejected (current: {row.Status})."));
        var reason = WorkforceSupport.BlankToNull(input.Reason);
        if (reason is null || reason.Length is < 3 or > 1000)
            return Result<TechnicianCertificationDetailView>.Fail(Errors.Validation("A rejection reason is required (3-1000 characters)."));
        var sod = await CheckSoDAsync(ctx, row.MembershipId, reason, ct);
        if (sod is not null) return Result<TechnicianCertificationDetailView>.Fail(sod);
        var now = clock.UtcNow;
        var previous = row.Status;
        row.Status = CertificationStatuses.Rejected;
        row.ReviewerMembershipId = ctx.MembershipId;
        row.Notes = WorkforceSupport.AppendAuditDetail(row.Notes, $"Rejected: {reason}");
        if (row.RenewalOfCertificationId.HasValue) row.RenewalStatus = CertificationRenewalStatuses.Rejected;
        row.UpdatedAtUtc = now;
        await store.UpdateTechnicianCertificationAsync(row, ct);
        await store.AddCertificationHistoryAsync(new CertificationStateHistory
        {
            HistoryId = Guid.NewGuid(), OrgId = ctx.OrgId, CertificationId = row.CertificationId,
            PreviousStatus = previous, NewStatus = row.Status, ActorMembershipId = ctx.MembershipId,
            Note = reason, OccurredAtUtc = now
        }, ct);
        if (row.RenewalOfCertificationId is { } oldId)
        {
            var old = await store.GetTechnicianCertificationAsync(ctx.OrgId, oldId, ct);
            if (old is not null && old.Status == CertificationStatuses.Verified)
            {
                old.RenewalStatus = CertificationRenewalStatuses.Rejected;
                old.UpdatedAtUtc = now;
                await store.UpdateTechnicianCertificationAsync(old, ct);
            }
        }
        await store.SaveChangesAsync(ct);
        await WorkforceSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "workforce.certification.rejected",
            "certification", row.CertificationId, "success", $"member={row.MembershipId};{reason}", ct);
        await WorkforceSupport.SafeNotifyMembershipAsync(store, memberships, notifications, ctx.OrgId,
            row.MembershipId, row.RenewalOfCertificationId.HasValue
                ? NotificationEvents.WorkforceCertificationRenewalDecided : NotificationEvents.WorkforceCertificationRejected,
            "certification", row.CertificationId, ctx.MembershipId, $"{row.CertificationId:N}:rejected", ct);
        return await GetAsync(ctx, row.CertificationId, ct);
    }

    public async Task<Result<TechnicianCertificationView>> RenewAsync(
        MembershipContext ctx, Guid certificationId, TechnicianCertificationRenewInput input,
        CancellationToken ct = default)
    {
        var writable = await WorkforceSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<TechnicianCertificationView>.Fail(writable.Error);
        var old = await store.GetTechnicianCertificationAsync(ctx.OrgId, certificationId, ct);
        if (old is null) return Result<TechnicianCertificationView>.Fail(Errors.NotFound("certification", certificationId.ToString()));
        if (ctx.MembershipId != old.MembershipId && !ctx.Has("workforce.manage"))
            return Result<TechnicianCertificationView>.Fail(Errors.Forbidden());
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, old.RowVersion))
            return Result<TechnicianCertificationView>.Fail(Errors.Conflict("Certification changed concurrently; reload and retry."));
        var (_, warnings, _, today) = await ContextAsync(ctx.OrgId, ct);
        var eff = WorkforceSupport.EffectiveCertificationStatus(old, today, warnings);
        if (eff is not (CertificationStatuses.Verified or CertificationStatuses.ExpiringSoon or CertificationStatuses.Expired))
            return Result<TechnicianCertificationView>.Fail(Errors.Conflict($"Only verified, expiring or expired certifications can be renewed (current: {eff})."));
        var type = await store.GetCertificationTypeAsync(ctx.OrgId, old.CertificationTypeId, ct);
        if (type is null) return Result<TechnicianCertificationView>.Fail(Errors.NotFound("certification-type", old.CertificationTypeId.ToString()));
        var issue = input.IssueDate ?? DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var expiry = input.ExpiryDate ?? ComputeDefaultExpiry(type, issue);
        if (input.ExpiryDate.HasValue && expiry.HasValue && expiry < issue)
            return Result<TechnicianCertificationView>.Fail(Errors.Validation("Expiry date cannot precede issue date."));
        if (expiry.HasValue && old.ExpiryDate.HasValue && expiry.Value <= old.ExpiryDate.Value)
            return Result<TechnicianCertificationView>.Fail(Errors.Validation("Renewed expiry must be after the previous expiry date."));
        var docCheck = await ValidateDocumentAsync(ctx.OrgId, old.MembershipId, input.SupportingDocumentId, ct);
        if (docCheck.IsFailure) return Result<TechnicianCertificationView>.Fail(docCheck.Error);
        var now = clock.UtcNow;
        var renewal = new TechnicianCertification
        {
            CertificationId = Guid.NewGuid(), OrgId = ctx.OrgId, MembershipId = old.MembershipId,
            CertificationTypeId = old.CertificationTypeId,
            CertificateNumber = WorkforceSupport.BlankToNull(input.CertificateNumber) ?? old.CertificateNumber,
            IssuingOrganization = WorkforceSupport.BlankToNull(input.IssuingOrganization) ?? old.IssuingOrganization,
            IssueDate = issue, ExpiryDate = expiry, Status = CertificationStatuses.Submitted,
            SupportingDocumentId = input.SupportingDocumentId ?? old.SupportingDocumentId,
            RenewalOfCertificationId = old.CertificationId, RenewalStatus = CertificationRenewalStatuses.Requested,
            SubmittedAtUtc = now, Notes = WorkforceSupport.BlankToNull(input.Notes),
            CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now, UpdatedAtUtc = now
        };
        await store.AddTechnicianCertificationAsync(renewal, ct);
        await store.AddCertificationHistoryAsync(new CertificationStateHistory
        {
            HistoryId = Guid.NewGuid(), OrgId = ctx.OrgId, CertificationId = renewal.CertificationId,
            PreviousStatus = string.Empty, NewStatus = CertificationStatuses.Submitted,
            ActorMembershipId = ctx.MembershipId, Note = $"Renewal of {old.CertificationId}", OccurredAtUtc = now
        }, ct);
        old.RenewalStatus = CertificationRenewalStatuses.Requested;
        old.UpdatedAtUtc = now;
        await store.UpdateTechnicianCertificationAsync(old, ct);
        await store.AddCertificationHistoryAsync(new CertificationStateHistory
        {
            HistoryId = Guid.NewGuid(), OrgId = ctx.OrgId, CertificationId = old.CertificationId,
            PreviousStatus = old.Status, NewStatus = old.Status, ActorMembershipId = ctx.MembershipId,
            Note = $"Renewal requested ({renewal.CertificationId})", OccurredAtUtc = now
        }, ct);
        await store.SaveChangesAsync(ct);
        await WorkforceSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "workforce.certification.renewal-submitted",
            "certification", renewal.CertificationId, "success",
            $"member={renewal.MembershipId};renews={old.CertificationId};expiry={expiry:yyyy-MM-dd}", ct);
        await NotifyReviewersAsync(ctx.OrgId, ctx.MembershipId, NotificationEvents.WorkforceCertificationRenewalSubmitted,
            renewal.CertificationId, renewal.CertificationId.ToString("N"), ct);
        return Result<TechnicianCertificationView>.Ok((await BuildViewsAsync(ctx.OrgId, [renewal], ct)).Single());
    }

    public async Task<Result<TechnicianCertificationDetailView>> SetStatusAsync(
        MembershipContext ctx, Guid certificationId, TechnicianCertificationStatusInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("workforce.verify")) return Result<TechnicianCertificationDetailView>.Fail(Errors.Forbidden());
        var writable = await WorkforceSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<TechnicianCertificationDetailView>.Fail(writable.Error);
        var row = await store.GetTechnicianCertificationAsync(ctx.OrgId, certificationId, ct);
        if (row is null) return Result<TechnicianCertificationDetailView>.Fail(Errors.NotFound("certification", certificationId.ToString()));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<TechnicianCertificationDetailView>.Fail(Errors.Conflict("Certification changed concurrently; reload and retry."));
        var target = (input.Status ?? string.Empty).Trim();
        if (target is not (CertificationStatuses.Suspended or CertificationStatuses.Revoked or CertificationStatuses.Verified))
            return Result<TechnicianCertificationDetailView>.Fail(Errors.Validation("Status must be Suspended, Revoked or Verified (reinstate)."));
        var reason = WorkforceSupport.BlankToNull(input.Reason);
        if (reason is null || reason.Length is < 3 or > 500)
            return Result<TechnicianCertificationDetailView>.Fail(Errors.Validation("A status reason is required (3-500 characters)."));
        var (_, _, _, today) = await ContextAsync(ctx.OrgId, ct);
        var current = WorkforceSupport.EffectiveCertificationStatus(row, today, (await ContextAsync(ctx.OrgId, ct)).WarningDays);
        if (target is CertificationStatuses.Suspended or CertificationStatuses.Revoked)
        {
            if (current is not (CertificationStatuses.Verified or CertificationStatuses.ExpiringSoon))
                return Result<TechnicianCertificationDetailView>.Fail(Errors.Conflict("Only a currently valid certification can be suspended or revoked."));
            if (target == CertificationStatuses.Revoked && row.Status == CertificationStatuses.Revoked)
                return Result<TechnicianCertificationDetailView>.Fail(Errors.Conflict("Certification is already revoked."));
        }
        else
        {
            if (row.Status is not (CertificationStatuses.Suspended or CertificationStatuses.Revoked))
                return Result<TechnicianCertificationDetailView>.Fail(Errors.Conflict("Only a suspended or revoked certification can be reinstated."));
            if (row.ExpiryDate.HasValue && row.ExpiryDate.Value < today)
                return Result<TechnicianCertificationDetailView>.Fail(Errors.Validation("An expired certification cannot be reinstated; use renewal."));
        }
        var sod = await CheckSoDAsync(ctx, row.MembershipId, reason, ct);
        if (sod is not null) return Result<TechnicianCertificationDetailView>.Fail(sod);
        var now = clock.UtcNow;
        var previous = row.Status;
        row.Status = target;
        row.ReviewerMembershipId = ctx.MembershipId;
        row.Notes = WorkforceSupport.AppendAuditDetail(row.Notes, $"{previous} -> {target}: {reason}");
        row.UpdatedAtUtc = now;
        await store.UpdateTechnicianCertificationAsync(row, ct);
        await store.AddCertificationHistoryAsync(new CertificationStateHistory
        {
            HistoryId = Guid.NewGuid(), OrgId = ctx.OrgId, CertificationId = row.CertificationId,
            PreviousStatus = previous, NewStatus = target, ActorMembershipId = ctx.MembershipId,
            Note = reason, OccurredAtUtc = now
        }, ct);
        await store.SaveChangesAsync(ct);
        await WorkforceSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "workforce.certification.status",
            "certification", row.CertificationId, "success", $"member={row.MembershipId};{previous}->{target};{reason}", ct);
        await WorkforceSupport.SafeNotifyMembershipAsync(store, memberships, notifications, ctx.OrgId,
            row.MembershipId, target == CertificationStatuses.Verified
                ? NotificationEvents.WorkforceCertificationVerified : NotificationEvents.WorkforceCertificationSuspended,
            "certification", row.CertificationId, ctx.MembershipId, $"{row.CertificationId:N}:{target}:{now.UtcTicks}", ct);
        await TryRevalidateAsync(ctx, row.MembershipId, "certification-status-changed",
            $"Certification {previous} -> {target}: {reason}", ct);
        return await GetAsync(ctx, row.CertificationId, ct);
    }
}
