// Module 07: controlled quality holds. Automated failure holds are created in
// the same unit of work as the failed inspection/NCR; a legacy QualityHold
// mirror preserves existing planning, execution, case and release enforcement.
// Release is gated by NCR closure and passed reinspection where applicable.

using DentalLab.Application.Audit;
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

public sealed class QualityPlanHoldService(
    IAdvancedQualityStore store,
    IQualityHoldStore legacyHolds,
    IOrganizationStore orgs,
    IMembershipStore memberships,
    NotificationService notifications,
    IUnitOfWork uow,
    IAuditWriter audit,
    IClock clock)
{
    public async Task<Result<QualityPlanHoldPageView>> ListAsync(
        MembershipContext ctx, Guid? caseId = null, string? status = null, bool blockingOnly = false,
        int page = 1, int pageSize = 25, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.read")) return Result<QualityPlanHoldPageView>.Fail(Errors.Forbidden());
        pageSize = pageSize is < 1 or > 200 ? 25 : pageSize;
        page = page < 1 ? 1 : page;
        var (rows, total) = await store.SearchHoldsAsync(ctx.OrgId, caseId, status, blockingOnly, page, pageSize, ct);
        var names = await store.GetMemberNamesAsync(ctx.OrgId, rows.SelectMany(r => new[] { r.AssignedToMembershipId ?? Guid.Empty, r.CreatedByMembershipId, r.ReleasedByMembershipId ?? Guid.Empty }).ToList(), ct);
        var cases = await store.GetCaseNumbersAsync(ctx.OrgId, rows.Select(r => r.CaseId).ToList(), ct);
        return Result<QualityPlanHoldPageView>.Ok(new QualityPlanHoldPageView(
            rows.Select(r => ToView(r, cases, names)).ToList(), total, page, pageSize));
    }

    public async Task<Result<QualityPlanHoldView>> GetAsync(
        MembershipContext ctx, Guid holdId, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.read")) return Result<QualityPlanHoldView>.Fail(Errors.Forbidden());
        var row = await store.GetHoldAsync(ctx.OrgId, holdId, ct);
        if (row is null) return Result<QualityPlanHoldView>.Fail(Errors.NotFound("quality-plan-hold", holdId.ToString()));
        return Result<QualityPlanHoldView>.Ok(await ToViewAsync(ctx.OrgId, row, ct));
    }

    public async Task<Result<QualityPlanHoldView>> CreateAsync(
        MembershipContext ctx, CreatePlanHoldRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.inspect")) return Result<QualityPlanHoldView>.Fail(Errors.Forbidden());
        var writable = await QualityPlanSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<QualityPlanHoldView>.Fail(writable.Error);
        var facts = await store.LoadCaseContextAsync(ctx.OrgId, input.CaseId, ct);
        if (facts is null) return Result<QualityPlanHoldView>.Fail(Errors.NotFound("case", input.CaseId.ToString()));
        if (ctx.BranchId.HasValue && facts.BranchId.HasValue && ctx.BranchId != facts.BranchId)
            return Result<QualityPlanHoldView>.Fail(Errors.Forbidden());
        var reason = (input.Reason ?? string.Empty).Trim();
        if (reason.Length is < 3 or > 1000)
            return Result<QualityPlanHoldView>.Fail(Errors.Validation("Hold reason is required (3-1000 characters)."));
        var requiredAction = (input.RequiredAction ?? string.Empty).Trim();
        if (requiredAction.Length is < 3 or > 1000)
            return Result<QualityPlanHoldView>.Fail(Errors.Validation("Required action is required (3-1000 characters)."));
        var scopeKind = string.IsNullOrWhiteSpace(input.ScopeKind) ? "Case" : input.ScopeKind.Trim();
        if (scopeKind is not ("Case" or "Inspection" or "Task" or "ProductionOrder"))
            return Result<QualityPlanHoldView>.Fail(Errors.Validation("Hold scope must be Case, Inspection, Task or ProductionOrder."));
        var scopeId = input.ScopeId ?? (scopeKind == "Inspection" && input.InspectionId.HasValue ? input.InspectionId.Value : input.CaseId);
        if (input.AssignedToMembershipId is { } assigned && !await IsActiveMemberAsync(ctx.OrgId, assigned, ct))
            return Result<QualityPlanHoldView>.Fail(Errors.Validation("Assigned member must be active in this organization."));
        if (input.InspectionId is { } inspectionId)
        {
            var inspection = await store.GetInspectionAsync(ctx.OrgId, inspectionId, ct);
            if (inspection is null || inspection.CaseId != input.CaseId)
                return Result<QualityPlanHoldView>.Fail(Errors.Validation("Inspection does not belong to this case."));
        }
        if (input.NcrId is { } ncrId)
        {
            var ncr = await store.GetNcrAsync(ctx.OrgId, ncrId, ct);
            if (ncr is null || ncr.CaseId != input.CaseId)
                return Result<QualityPlanHoldView>.Fail(Errors.Validation("Nonconformance does not belong to this case."));
        }
        var row = await CreateCoreAsync(ctx.OrgId, ctx.MembershipId, input.CaseId, facts.BranchId,
            input.InspectionId, input.NcrId, scopeKind, scopeId, reason, "manual", requiredAction,
            input.AssignedToMembershipId, now: clock.UtcNow, ct);
        await uow.SaveChangesAsync(ct);
        await QualityPlanSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "quality.plan-hold.created",
            "quality-plan-hold", row.HoldId, $"case={input.CaseId};scope={scopeKind}:{scopeId}", ct);
        await QualityPlanSupport.NotifyMembershipsAsync(notifications, memberships, ctx.OrgId,
            input.AssignedToMembershipId.HasValue ? [input.AssignedToMembershipId.Value] : [],
            NotificationEvents.QualityHoldCreated, "quality-plan-hold", row.HoldId, input.CaseId,
            ctx.MembershipId, null, ct, uow);
        return Result<QualityPlanHoldView>.Ok(await ToViewAsync(ctx.OrgId, row, ct));
    }

    internal async Task<QualityPlanHold> CreateCoreAsync(
        Guid orgId, Guid actorMembershipId, Guid caseId, Guid? branchId, Guid? inspectionId,
        Guid? ncrId, string scopeKind, Guid scopeId, string reason, string trigger,
        string requiredAction, Guid? assignedToMembershipId, DateTimeOffset now, CancellationToken ct)
    {
        var legacy = new QualityHold
        {
            HoldId = Guid.NewGuid(), OrgId = orgId, ScopeKind = HoldScopeKind.Case, ScopeId = caseId,
            Reason = $"Quality plan hold: {reason}", Status = QualityHoldStatus.Active,
            CreatedByMembershipId = actorMembershipId, CreatedAtUtc = now
        };
        await legacyHolds.AddAsync(legacy, ct);
        var row = new QualityPlanHold
        {
            HoldId = Guid.NewGuid(), OrgId = orgId, BranchId = branchId, CaseId = caseId,
            InspectionId = inspectionId, NcrId = ncrId, ScopeKind = scopeKind, ScopeId = scopeId,
            Reason = reason, Trigger = trigger, RequiredAction = requiredAction,
            Status = QualityPlanHoldStatus.Active, AssignedToMembershipId = assignedToMembershipId,
            LegacyHoldId = legacy.HoldId, CreatedByMembershipId = actorMembershipId,
            CreatedAtUtc = now, UpdatedAtUtc = now
        };
        await store.AddHoldAsync(row, ct);
        return row;
    }

    public async Task<Result<QualityPlanHoldView>> AssignAsync(
        MembershipContext ctx, Guid holdId, AssignPlanHoldRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.review") && !ctx.Has("quality.inspect"))
            return Result<QualityPlanHoldView>.Fail(Errors.Forbidden());
        var writable = await QualityPlanSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<QualityPlanHoldView>.Fail(writable.Error);
        var row = await store.GetHoldAsync(ctx.OrgId, holdId, ct);
        if (row is null) return Result<QualityPlanHoldView>.Fail(Errors.NotFound("quality-plan-hold", holdId.ToString()));
        if (row.Status is QualityPlanHoldStatus.Released or QualityPlanHoldStatus.Cancelled)
            return Result<QualityPlanHoldView>.Fail(Errors.Conflict("Released or cancelled holds cannot be reassigned."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<QualityPlanHoldView>.Fail(Errors.Conflict("Hold changed concurrently; refresh and retry."));
        if (!await IsActiveMemberAsync(ctx.OrgId, input.MembershipId, ct))
            return Result<QualityPlanHoldView>.Fail(Errors.Validation("Assigned member must be active in this organization."));
        row.AssignedToMembershipId = input.MembershipId;
        row.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateHoldAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await QualityPlanSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "quality.plan-hold.assigned",
            "quality-plan-hold", row.HoldId, $"member={input.MembershipId}", ct);
        return Result<QualityPlanHoldView>.Ok(await ToViewAsync(ctx.OrgId, row, ct));
    }

    public async Task<Result<QualityPlanHoldView>> RequestReleaseAsync(
        MembershipContext ctx, Guid holdId, PlanHoldDecisionRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.inspect") && !ctx.Has("quality.release") && !ctx.Has("quality.review"))
            return Result<QualityPlanHoldView>.Fail(Errors.Forbidden());
        var writable = await QualityPlanSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<QualityPlanHoldView>.Fail(writable.Error);
        var row = await store.GetHoldAsync(ctx.OrgId, holdId, ct);
        if (row is null) return Result<QualityPlanHoldView>.Fail(Errors.NotFound("quality-plan-hold", holdId.ToString()));
        if (row.Status is QualityPlanHoldStatus.Released or QualityPlanHoldStatus.Cancelled)
            return Result<QualityPlanHoldView>.Fail(Errors.Conflict("Hold is already closed."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<QualityPlanHoldView>.Fail(Errors.Conflict("Hold changed concurrently; refresh and retry."));
        row.Status = QualityPlanHoldStatus.ReleaseRequested;
        row.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateHoldAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await QualityPlanSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "quality.plan-hold.release-requested",
            "quality-plan-hold", row.HoldId, QualityPlanSupport.BlankToNull(input.Note), ct);
        await QualityPlanSupport.NotifyPermissionAsync(notifications, memberships, ctx.OrgId, "quality.release",
            NotificationEvents.QualityHoldReleased, "quality-plan-hold", row.HoldId, row.CaseId,
            ctx.MembershipId, "request-" + row.RowVersion.Length, ct, uow);
        return Result<QualityPlanHoldView>.Ok(await ToViewAsync(ctx.OrgId, row, ct));
    }

    public async Task<Result<QualityPlanHoldView>> ReleaseAsync(
        MembershipContext ctx, Guid holdId, PlanHoldDecisionRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.release") && !ctx.Has("quality.override"))
            return Result<QualityPlanHoldView>.Fail(Errors.Forbidden());
        var writable = await QualityPlanSupport.EnsureWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<QualityPlanHoldView>.Fail(writable.Error);
        var row = await store.GetHoldAsync(ctx.OrgId, holdId, ct);
        if (row is null) return Result<QualityPlanHoldView>.Fail(Errors.NotFound("quality-plan-hold", holdId.ToString()));
        if (row.Status is QualityPlanHoldStatus.Released or QualityPlanHoldStatus.Cancelled)
            return Result<QualityPlanHoldView>.Fail(Errors.Conflict("Hold is already closed."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<QualityPlanHoldView>.Fail(Errors.Conflict("Hold changed concurrently; refresh and retry."));
        var note = QualityPlanSupport.BlankToNull(input.Note);
        if (note is { Length: > 1000 }) return Result<QualityPlanHoldView>.Fail(Errors.Validation("Release note is limited to 1000 characters."));

        // Controlled release conditions: linked NCR must be closed and any failed inspection must have passed reinspection.
        if (row.NcrId is { } ncrId)
        {
            var ncr = await store.GetNcrAsync(ctx.OrgId, ncrId, ct);
            if (ncr is not null && ncr.Status is not (QualityPlanNonconformanceStatus.Closed or QualityPlanNonconformanceStatus.Cancelled))
                return Result<QualityPlanHoldView>.Fail(Errors.Conflict(
                    $"Nonconformance {ncr.NcrId} must be closed or cancelled before this hold can be released (current: {ncr.Status})."));
        }
        if (row.InspectionId is { } inspectionId)
        {
            var inspection = await store.GetInspectionAsync(ctx.OrgId, inspectionId, ct);
            if (inspection is not null && inspection.Status is QualityInspectionStatus.Failed or QualityInspectionStatus.ConditionallyAccepted or QualityInspectionStatus.UnderReview or QualityInspectionStatus.Submitted)
            {
                var reinspections = await store.ListInspectionsByOriginalAsync(ctx.OrgId, inspectionId, ct);
                if (!reinspections.Any(r => r.Status == QualityInspectionStatus.Passed))
                    return Result<QualityPlanHoldView>.Fail(Errors.Conflict(
                        "A passed reinspection is required before this hold can be released."));
            }
        }

        var now = clock.UtcNow;
        row.Status = QualityPlanHoldStatus.Released;
        row.ReleasedByMembershipId = ctx.MembershipId;
        row.ReleasedAtUtc = now;
        row.ReleaseNote = note;
        row.UpdatedAtUtc = now;
        await store.UpdateHoldAsync(row, ct);
        if (row.LegacyHoldId is { } legacyId)
        {
            var legacy = await legacyHolds.GetAsync(legacyId, ct);
            if (legacy is not null && legacy.OrgId == ctx.OrgId && legacy.Status == QualityHoldStatus.Active)
            {
                legacy.Status = QualityHoldStatus.Released;
                legacy.ReleasedByMembershipId = ctx.MembershipId;
                legacy.ReleasedAtUtc = now;
                legacy.ReleaseNote = note ?? "Released through advanced quality hold workflow";
                await legacyHolds.UpdateAsync(legacy, ct);
            }
        }
        await uow.SaveChangesAsync(ct);
        await QualityPlanSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "quality.plan-hold.released",
            "quality-plan-hold", row.HoldId, $"case={row.CaseId}", ct);
        await QualityPlanSupport.NotifyMembershipsAsync(notifications, memberships, ctx.OrgId,
            [row.CreatedByMembershipId, row.AssignedToMembershipId ?? Guid.Empty],
            NotificationEvents.QualityHoldReleased, "quality-plan-hold", row.HoldId, row.CaseId,
            ctx.MembershipId, null, ct, uow);
        return Result<QualityPlanHoldView>.Ok(await ToViewAsync(ctx.OrgId, row, ct));
    }

    private async Task<bool> IsActiveMemberAsync(Guid orgId, Guid membershipId, CancellationToken ct)
    {
        var m = await memberships.GetAsync(membershipId, ct);
        return m is not null && m.OrgId == orgId && m.Status == MembershipStatus.Active;
    }

    internal async Task<QualityPlanHoldView> ToViewAsync(Guid orgId, QualityPlanHold row, CancellationToken ct)
    {
        var cases = await store.GetCaseNumbersAsync(orgId, [row.CaseId], ct);
        var names = await store.GetMemberNamesAsync(orgId, [row.AssignedToMembershipId ?? Guid.Empty,
            row.CreatedByMembershipId, row.ReleasedByMembershipId ?? Guid.Empty], ct);
        return ToView(row, cases, names);
    }

    internal static QualityPlanHoldView ToView(QualityPlanHold h, IReadOnlyDictionary<Guid, string> cases,
        IReadOnlyDictionary<Guid, string> names) => new(
        h.HoldId, h.CaseId, cases.GetValueOrDefault(h.CaseId), h.InspectionId, h.NcrId,
        h.ScopeKind, h.ScopeId, h.Reason, h.Trigger, h.RequiredAction, h.Status.ToString(),
        h.AssignedToMembershipId, h.AssignedToMembershipId.HasValue ? names.GetValueOrDefault(h.AssignedToMembershipId.Value) : null,
        h.LegacyHoldId, h.CreatedByMembershipId, h.CreatedAtUtc, h.UpdatedAtUtc,
        h.ReleasedByMembershipId, h.ReleasedAtUtc, h.ReleaseNote,
        RowVersionCodec.ToToken(h.RowVersion) ?? string.Empty);
}
