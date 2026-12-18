// Module 07: advanced quality nonconformance control (failure classification,
// severity, disposition, rework through ProductionService, closure gating and
// reinspection linkage). CAPA/root cause analysis remains Module 08.

using System.Text.Json;
using DentalLab.Application.Audit;
using DentalLab.Application.Cases;
using DentalLab.Application.Common;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Notifications;
using DentalLab.Application.Quality.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Identity;
using DentalLab.Domain.Organization;
using DentalLab.Domain.Quality;

namespace DentalLab.Application.Quality;

public sealed class QualityPlanNonconformanceService(
    IAdvancedQualityStore store,
    ProductionService production,
    IOrganizationStore orgs,
    IMembershipStore memberships,
    NotificationService notifications,
    IUnitOfWork uow,
    IAuditWriter audit,
    IClock clock)
{
    public async Task<Result<QualityPlanNonconformancePageView>> ListAsync(
        MembershipContext ctx, Guid? caseId = null, Guid? inspectionId = null, string? status = null,
        string? severity = null, int page = 1, int pageSize = 25, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.read")) return Result<QualityPlanNonconformancePageView>.Fail(Errors.Forbidden());
        pageSize = pageSize is < 1 or > 200 ? 25 : pageSize;
        page = page < 1 ? 1 : page;
        var (rows, total) = await store.SearchNcrsAsync(ctx.OrgId, caseId, inspectionId, status, severity, page, pageSize, ct);
        var views = await ToViewsAsync(ctx.OrgId, rows, ct);
        return Result<QualityPlanNonconformancePageView>.Ok(new QualityPlanNonconformancePageView(views, total, page, pageSize));
    }

    public async Task<Result<QualityPlanNonconformanceView>> GetAsync(
        MembershipContext ctx, Guid ncrId, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.read")) return Result<QualityPlanNonconformanceView>.Fail(Errors.Forbidden());
        var row = await store.GetNcrAsync(ctx.OrgId, ncrId, ct);
        if (row is null) return Result<QualityPlanNonconformanceView>.Fail(Errors.NotFound("quality-plan-ncr", ncrId.ToString()));
        return Result<QualityPlanNonconformanceView>.Ok((await ToViewsAsync(ctx.OrgId, [row], ct))[0]);
    }

    public async Task<Result<QualityPlanNonconformanceView>> CreateAsync(
        MembershipContext ctx, CreatePlanNonconformanceRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.inspect")) return Result<QualityPlanNonconformanceView>.Fail(Errors.Forbidden());
        var writable = await QualityPlanSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<QualityPlanNonconformanceView>.Fail(writable.Error);
        var facts = await store.LoadCaseContextAsync(ctx.OrgId, input.CaseId, ct);
        if (facts is null) return Result<QualityPlanNonconformanceView>.Fail(Errors.NotFound("case", input.CaseId.ToString()));
        if (ctx.BranchId.HasValue && facts.BranchId.HasValue && ctx.BranchId != facts.BranchId)
            return Result<QualityPlanNonconformanceView>.Fail(Errors.Forbidden());
        var category = QualityFailureCategories.All.FirstOrDefault(c => string.Equals(c, input.Category, StringComparison.OrdinalIgnoreCase));
        if (category is null)
            return Result<QualityPlanNonconformanceView>.Fail(Errors.Validation("Unknown nonconformance category."));
        var severity = QualityPlanSupport.NormalizeSeverity(input.Severity);
        var title = (input.Title ?? string.Empty).Trim();
        var description = (input.Description ?? string.Empty).Trim();
        if (title.Length is < 2 or > 200) return Result<QualityPlanNonconformanceView>.Fail(Errors.Validation("Title is required (2-200 characters)."));
        if (description.Length is < 5 or > 4000) return Result<QualityPlanNonconformanceView>.Fail(Errors.Validation("Description is required (5-4000 characters)."));
        if (input.AssignedToMembershipId is { } assigned && !await IsActiveMemberAsync(ctx.OrgId, assigned, ct))
            return Result<QualityPlanNonconformanceView>.Fail(Errors.Validation("Assigned member must be active in this organization."));
        var opKey = QualityPlanSupport.BlankToNull(input.OpKey);
        if (opKey is { Length: > 200 }) return Result<QualityPlanNonconformanceView>.Fail(Errors.Validation("Idempotency key is limited to 200 characters."));
        if (opKey is not null && await store.FindNcrByOpKeyAsync(ctx.OrgId, opKey, ct) is { } existing)
            return Result<QualityPlanNonconformanceView>.Ok((await ToViewsAsync(ctx.OrgId, [existing], ct))[0]);
        Guid? inspectionId = input.InspectionId;
        if (inspectionId is { } iid)
        {
            var inspection = await store.GetInspectionAsync(ctx.OrgId, iid, ct);
            if (inspection is null || inspection.CaseId != input.CaseId)
                return Result<QualityPlanNonconformanceView>.Fail(Errors.Validation("Inspection does not belong to this case."));
        }
        if (input.EvidenceId is { } evidenceId)
        {
            var evidence = await store.GetEvidenceAsync(ctx.OrgId, evidenceId, ct);
            if (evidence is null || (inspectionId.HasValue && evidence.InspectionId != inspectionId))
                return Result<QualityPlanNonconformanceView>.Fail(Errors.Validation("Evidence reference is not valid for this inspection."));
        }
        var now = clock.UtcNow;
        var row = new QualityPlanNonconformance
        {
            NcrId = Guid.NewGuid(), OrgId = ctx.OrgId, BranchId = facts.BranchId, CaseId = input.CaseId,
            InspectionId = inspectionId, FailedCriteriaJson = null, Category = category, Severity = severity,
            Title = title, Description = description, EvidenceId = input.EvidenceId,
            Status = QualityPlanNonconformanceStatus.Open, Disposition = QualityPlanDisposition.None,
            AssignedToMembershipId = input.AssignedToMembershipId, OpKey = opKey,
            CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now, UpdatedAtUtc = now
        };
        await store.AddNcrAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await QualityPlanSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "quality.plan-ncr.created",
            "quality-plan-ncr", row.NcrId, $"case={input.CaseId};severity={severity};category={category}", ct);
        await QualityPlanSupport.NotifyMembershipsAsync(notifications, memberships, ctx.OrgId,
            [row.AssignedToMembershipId ?? Guid.Empty, row.CreatedByMembershipId],
            NotificationEvents.QualityNonconformanceCreated, "quality-plan-ncr", row.NcrId, row.CaseId,
            ctx.MembershipId, null, ct, uow);
        return Result<QualityPlanNonconformanceView>.Ok((await ToViewsAsync(ctx.OrgId, [row], ct))[0]);
    }

    internal async Task<QualityPlanNonconformance> CreateAutoForInspectionAsync(
        Guid orgId, Guid actorMembershipId, Guid caseId, Guid? branchId, Guid inspectionId,
        IReadOnlyList<QualityDecisionFieldResult> failedFields, string? evidenceSummary, DateTimeOffset now, CancellationToken ct)
    {
        var opKey = $"auto-ncr:{inspectionId:N}";
        var existing = await store.FindNcrByOpKeyAsync(orgId, opKey, ct);
        if (existing is not null) return existing;
        var first = failedFields.FirstOrDefault();
        var category = first?.FailureCategory ?? QualityFailureCategories.Other;
        var severity = failedFields.Any(f => f.Criticality == QualityCriticalities.Critical) ? "Critical"
            : failedFields.Any(f => f.Criticality == QualityCriticalities.Major) ? "Major" : "Moderate";
        var codes = failedFields.Select(f => f.FieldCode).Distinct().ToList();
        var ncrTitle = codes.Count > 0
            ? $"Quality inspection failure: {string.Join(", ", codes.Take(4))}" + (codes.Count > 4 ? $" (+{codes.Count - 4})" : "")
            : "Quality inspection rejected during independent review";
        var row = new QualityPlanNonconformance
        {
            NcrId = Guid.NewGuid(), OrgId = orgId, BranchId = branchId, CaseId = caseId,
            InspectionId = inspectionId,
            FailedCriteriaJson = JsonSerializer.Serialize(codes, QualityPlanSupport.Json),
            Category = category, Severity = severity,
            Title = ncrTitle,
            Description = $"Automatically recorded from failed inspection {inspectionId}: " + string.Join("; ",
                failedFields.Select(f => $"{f.FieldCode}: {f.Message ?? "failed"}")) + (evidenceSummary ?? ""),
            Status = QualityPlanNonconformanceStatus.Open, Disposition = QualityPlanDisposition.None,
            OpKey = opKey, CreatedByMembershipId = actorMembershipId, CreatedAtUtc = now, UpdatedAtUtc = now
        };
        if (row.Title.Length > 200) row.Title = row.Title[..200];
        if (row.Description.Length > 4000) row.Description = row.Description[..4000];
        await store.AddNcrAsync(row, ct);
        return row;
    }

    public async Task<Result<QualityPlanNonconformanceView>> UpdateAsync(
        MembershipContext ctx, Guid ncrId, UpdatePlanNonconformanceRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.inspect") && !ctx.Has("quality.review"))
            return Result<QualityPlanNonconformanceView>.Fail(Errors.Forbidden());
        var writable = await QualityPlanSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<QualityPlanNonconformanceView>.Fail(writable.Error);
        var row = await store.GetNcrAsync(ctx.OrgId, ncrId, ct);
        if (row is null) return Result<QualityPlanNonconformanceView>.Fail(Errors.NotFound("quality-plan-ncr", ncrId.ToString()));
        if (row.Status is QualityPlanNonconformanceStatus.Closed or QualityPlanNonconformanceStatus.Cancelled)
            return Result<QualityPlanNonconformanceView>.Fail(Errors.Conflict("Closed nonconformances cannot be edited."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<QualityPlanNonconformanceView>.Fail(Errors.Conflict("Nonconformance changed concurrently; refresh and retry."));
        if (input.Severity is not null) row.Severity = QualityPlanSupport.NormalizeSeverity(input.Severity);
        if (input.Category is not null)
        {
            var category = QualityFailureCategories.All.FirstOrDefault(c => string.Equals(c, input.Category, StringComparison.OrdinalIgnoreCase));
            if (category is null) return Result<QualityPlanNonconformanceView>.Fail(Errors.Validation("Unknown nonconformance category."));
            row.Category = category;
        }
        if (input.AssignedToMembershipId is { } assignedTo)
        {
            if (!await IsActiveMemberAsync(ctx.OrgId, assignedTo, ct))
                return Result<QualityPlanNonconformanceView>.Fail(Errors.Validation("Assigned member must be active in this organization."));
            row.AssignedToMembershipId = assignedTo;
        }
        row.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateNcrAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await QualityPlanSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "quality.plan-ncr.updated",
            "quality-plan-ncr", row.NcrId, null, ct);
        return Result<QualityPlanNonconformanceView>.Ok((await ToViewsAsync(ctx.OrgId, [row], ct))[0]);
    }

    public async Task<Result<QualityPlanNonconformanceView>> DispositionAsync(
        MembershipContext ctx, Guid ncrId, DispositionPlanNonconformanceRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.review") && !ctx.Has("quality.release") && !ctx.Has("quality.override"))
            return Result<QualityPlanNonconformanceView>.Fail(Errors.Forbidden());
        var writable = await QualityPlanSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<QualityPlanNonconformanceView>.Fail(writable.Error);
        var row = await store.GetNcrAsync(ctx.OrgId, ncrId, ct);
        if (row is null) return Result<QualityPlanNonconformanceView>.Fail(Errors.NotFound("quality-plan-ncr", ncrId.ToString()));
        if (row.Status is QualityPlanNonconformanceStatus.Closed or QualityPlanNonconformanceStatus.Cancelled)
            return Result<QualityPlanNonconformanceView>.Fail(Errors.Conflict("Closed nonconformances cannot be dispositioned."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<QualityPlanNonconformanceView>.Fail(Errors.Conflict("Nonconformance changed concurrently; refresh and retry."));
        var disposition = QualityPlanDispositions.All.FirstOrDefault(d => string.Equals(d, input.Disposition, StringComparison.OrdinalIgnoreCase));
        if (disposition is null) return Result<QualityPlanNonconformanceView>.Fail(Errors.Validation("Unknown disposition."));
        if (disposition == QualityPlanDispositions.None)
            return Result<QualityPlanNonconformanceView>.Fail(Errors.Validation("Select a controlled disposition."));
        var note = (input.Note ?? string.Empty).Trim();
        if (note.Length is < 3 or > 1000) return Result<QualityPlanNonconformanceView>.Fail(Errors.Validation("Disposition note is required (3-1000 characters)."));
        if (input.AssignedToMembershipId is { } assigned && !await IsActiveMemberAsync(ctx.OrgId, assigned, ct))
            return Result<QualityPlanNonconformanceView>.Fail(Errors.Validation("Assigned member must be active in this organization."));
        row.Disposition = Enum.Parse<QualityPlanDisposition>(disposition);
        row.DispositionNote = note;
        if (input.AssignedToMembershipId.HasValue) row.AssignedToMembershipId = input.AssignedToMembershipId;
        row.Status = disposition switch
        {
            QualityPlanDispositions.Rework or QualityPlanDispositions.Repair => QualityPlanNonconformanceStatus.ReworkRequired,
            QualityPlanDispositions.Reinspect => QualityPlanNonconformanceStatus.RetestRequired,
            QualityPlanDispositions.Reject => QualityPlanNonconformanceStatus.Rejected,
            _ => QualityPlanNonconformanceStatus.DispositionPending
        };
        row.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateNcrAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await QualityPlanSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "quality.plan-ncr.dispositioned",
            "quality-plan-ncr", row.NcrId, $"disposition={disposition};status={row.Status}", ct);
        await QualityPlanSupport.NotifyMembershipsAsync(notifications, memberships, ctx.OrgId,
            [row.AssignedToMembershipId ?? Guid.Empty, row.CreatedByMembershipId],
            NotificationEvents.QualityNonconformanceCreated, "quality-plan-ncr", row.NcrId, row.CaseId,
            ctx.MembershipId, "disposition-" + row.RowVersion.Length, ct, uow);
        return Result<QualityPlanNonconformanceView>.Ok((await ToViewsAsync(ctx.OrgId, [row], ct))[0]);
    }

    public async Task<Result<QualityPlanNonconformanceView>> RequestReworkAsync(
        MembershipContext ctx, Guid ncrId, RequestPlanReworkRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.inspect") && !ctx.Has("quality.review"))
            return Result<QualityPlanNonconformanceView>.Fail(Errors.Forbidden());
        var writable = await QualityPlanSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<QualityPlanNonconformanceView>.Fail(writable.Error);
        var row = await store.GetNcrAsync(ctx.OrgId, ncrId, ct);
        if (row is null) return Result<QualityPlanNonconformanceView>.Fail(Errors.NotFound("quality-plan-ncr", ncrId.ToString()));
        if (row.Status is QualityPlanNonconformanceStatus.Closed or QualityPlanNonconformanceStatus.Cancelled)
            return Result<QualityPlanNonconformanceView>.Fail(Errors.Conflict("Closed nonconformances cannot request rework."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<QualityPlanNonconformanceView>.Fail(Errors.Conflict("Nonconformance changed concurrently; refresh and retry."));
        if (row.ReworkTaskId.HasValue)
            return Result<QualityPlanNonconformanceView>.Ok((await ToViewsAsync(ctx.OrgId, [row], ct))[0]);
        var sourceInspection = row.InspectionId ?? row.NcrId;
        var task = await production.CreateQualityReworkTaskAsync(ctx, row.CaseId, sourceInspection, new TaskInput(
            input.Title, input.Notes, input.AssignedMembershipId, input.DueDate, input.RequiredSkillId, input.Priority), ct);
        if (task.IsFailure) return Result<QualityPlanNonconformanceView>.Fail(task.Error);
        row.ReworkTaskId = task.Value.TaskId;
        row.Disposition = QualityPlanDisposition.Rework;
        row.DispositionNote = QualityPlanSupport.BlankToNull(input.Notes) ?? "Rework requested";
        row.AssignedToMembershipId = input.AssignedMembershipId ?? row.AssignedToMembershipId;
        row.Status = QualityPlanNonconformanceStatus.ReworkRequired;
        row.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateNcrAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await QualityPlanSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "quality.plan-ncr.rework-requested",
            "quality-plan-ncr", row.NcrId, $"task={task.Value.TaskId}", ct);
        await QualityPlanSupport.NotifyMembershipsAsync(notifications, memberships, ctx.OrgId,
            [input.AssignedMembershipId ?? Guid.Empty, row.AssignedToMembershipId ?? Guid.Empty],
            NotificationEvents.QualityReworkAssigned, "quality-plan-ncr", row.NcrId, row.CaseId,
            ctx.MembershipId, "rework-" + task.Value.TaskId, ct, uow);
        return Result<QualityPlanNonconformanceView>.Ok((await ToViewsAsync(ctx.OrgId, [row], ct))[0]);
    }

    public async Task<Result<QualityPlanNonconformanceView>> CloseAsync(
        MembershipContext ctx, Guid ncrId, ClosePlanNonconformanceRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.review") && !ctx.Has("quality.release") && !ctx.Has("quality.override"))
            return Result<QualityPlanNonconformanceView>.Fail(Errors.Forbidden());
        var writable = await QualityPlanSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<QualityPlanNonconformanceView>.Fail(writable.Error);
        var row = await store.GetNcrAsync(ctx.OrgId, ncrId, ct);
        if (row is null) return Result<QualityPlanNonconformanceView>.Fail(Errors.NotFound("quality-plan-ncr", ncrId.ToString()));
        if (row.Status == QualityPlanNonconformanceStatus.Closed)
            return Result<QualityPlanNonconformanceView>.Fail(Errors.Conflict("Nonconformance is already closed."));
        if (row.Status == QualityPlanNonconformanceStatus.Cancelled)
            return Result<QualityPlanNonconformanceView>.Fail(Errors.Conflict("Cancelled nonconformance cannot be closed."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<QualityPlanNonconformanceView>.Fail(Errors.Conflict("Nonconformance changed concurrently; refresh and retry."));
        var note = (input.ResolutionNote ?? string.Empty).Trim();
        if (note.Length is < 3 or > 2000) return Result<QualityPlanNonconformanceView>.Fail(Errors.Validation("Resolution note is required (3-2000 characters)."));
        if (row.Disposition is QualityPlanDisposition.None)
            return Result<QualityPlanNonconformanceView>.Fail(Errors.Conflict("A controlled disposition is required before closing."));
        if (row.Disposition is QualityPlanDisposition.Rework or QualityPlanDisposition.Repair or QualityPlanDisposition.Reinspect)
        {
            if (row.ReinspectionId is null)
                return Result<QualityPlanNonconformanceView>.Fail(Errors.Conflict(
                    "A completed passed reinspection is required before closing rework/retest nonconformance."));
            var reinspection = await store.GetInspectionAsync(ctx.OrgId, row.ReinspectionId.Value, ct);
            if (reinspection is null || reinspection.Status != QualityInspectionStatus.Passed)
                return Result<QualityPlanNonconformanceView>.Fail(Errors.Conflict(
                    "The linked reinspection must be Passed before closing this nonconformance."));
        }
        row.Status = QualityPlanNonconformanceStatus.Closed;
        row.ResolutionNote = note;
        row.ClosedAtUtc = clock.UtcNow;
        row.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateNcrAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await QualityPlanSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "quality.plan-ncr.closed",
            "quality-plan-ncr", row.NcrId, note, ct);
        return Result<QualityPlanNonconformanceView>.Ok((await ToViewsAsync(ctx.OrgId, [row], ct))[0]);
    }

    private async Task<bool> IsActiveMemberAsync(Guid orgId, Guid membershipId, CancellationToken ct)
    {
        var m = await memberships.GetAsync(membershipId, ct);
        return m is not null && m.OrgId == orgId && m.Status == MembershipStatus.Active;
    }

    internal async Task<List<QualityPlanNonconformanceView>> ToViewsAsync(
        Guid orgId, IReadOnlyList<QualityPlanNonconformance> rows, CancellationToken ct)
    {
        var cases = await store.GetCaseNumbersAsync(orgId, rows.Select(r => r.CaseId).ToList(), ct);
        var names = await store.GetMemberNamesAsync(orgId, rows.SelectMany(r =>
            new[] { r.AssignedToMembershipId ?? Guid.Empty, r.CreatedByMembershipId }).ToList(), ct);
        var output = new List<QualityPlanNonconformanceView>();
        foreach (var r in rows)
        {
            Guid? planVersionId = null, templateVersionId = null;
            if (r.InspectionId is { } inspectionId)
            {
                var inspection = await store.GetInspectionAsync(orgId, inspectionId, ct);
                planVersionId = inspection?.PlanVersionId;
                templateVersionId = inspection?.TemplateVersionId;
            }
            IReadOnlyList<string> failed = [];
            if (!string.IsNullOrWhiteSpace(r.FailedCriteriaJson))
            {
                try { failed = JsonSerializer.Deserialize<List<string>>(r.FailedCriteriaJson, QualityPlanSupport.Json) ?? []; }
                catch (JsonException) { failed = []; }
            }
            output.Add(new QualityPlanNonconformanceView(
                r.NcrId, r.CaseId, cases.GetValueOrDefault(r.CaseId), r.InspectionId,
                planVersionId, templateVersionId, failed, r.Category, r.Severity, r.Title, r.Description,
                r.EvidenceId, r.Status.ToString(), r.Disposition.ToString(), r.DispositionNote,
                r.AssignedToMembershipId, r.AssignedToMembershipId.HasValue ? names.GetValueOrDefault(r.AssignedToMembershipId.Value) : null,
                r.ReworkTaskId, r.ReinspectionId, r.ResolutionNote, r.CreatedByMembershipId,
                r.CreatedAtUtc, r.UpdatedAtUtc, r.ClosedAtUtc, RowVersionCodec.ToToken(r.RowVersion) ?? string.Empty));
        }
        return output;
    }
}
