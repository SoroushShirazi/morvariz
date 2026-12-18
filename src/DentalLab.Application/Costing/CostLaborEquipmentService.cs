// Module 09: minimum production-specific actual labor and equipment usage
// capture with independent approval, overlap/idempotency guards and rate-based
// cost generation. No planned duration is treated as actual time.

using System.Data;
using DentalLab.Application.Audit;
using DentalLab.Application.Common;
using DentalLab.Application.Costing.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Notifications;
using DentalLab.Application.Outbox;
using DentalLab.Domain.Common;
using DentalLab.Domain.Costing;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Costing;

public sealed class CostLaborEquipmentService(
    ICostingStore store,
    ICostingSourceReader reader,
    IOrganizationStore orgs,
    CostingCatalogService catalog,
    CostLedgerService ledger,
    NotificationService notifications,
    IOutboxWriter outbox,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    private static Error? EnsureOrgActive(Organization? org) =>
        org is null ? Errors.NotFound("organization", "current")
        : org.Status != OrgStatus.Active ? Errors.Forbidden("This organization is suspended; costing writes are blocked.")
        : null;

    private async Task<Result<CostingCaseFact>> LoadCaseAsync(MembershipContext ctx, Guid caseId, CancellationToken ct)
    {
        var fact = await reader.GetCaseAsync(ctx.OrgId, caseId, ct);
        if (fact is null) return Result<CostingCaseFact>.Fail(Errors.NotFound("case", caseId.ToString()));
        if (ctx.BranchId.HasValue && fact.BranchId.HasValue && ctx.BranchId != fact.BranchId)
            return Result<CostingCaseFact>.Fail(Errors.Forbidden());
        return Result<CostingCaseFact>.Ok(fact);
    }

    private async Task<Error?> ValidateTaskRefsAsync(
        Guid orgId, Guid caseId, Guid? taskId, Guid? operationId,
        CancellationToken ct, Guid? expectedEquipmentId = null)
    {
        if (taskId is { } tid)
        {
            var task = await reader.GetTaskAsync(orgId, tid, ct);
            if (task is null || task.CaseId != caseId) return Errors.Validation("Production task must belong to the case.");
        }
        if (operationId is { } oid)
        {
            var op = await reader.GetOperationAsync(orgId, oid, ct);
            if (op is null || op.CaseId != caseId) return Errors.Validation("Production operation must belong to the case.");
            if (taskId.HasValue && op.TaskId != taskId.Value) return Errors.Validation("Production operation does not belong to the selected task.");
            if (expectedEquipmentId.HasValue && op.EquipmentId.HasValue && op.EquipmentId != expectedEquipmentId)
                return Errors.Validation("Production operation used a different equipment record.");
        }
        return null;
    }

    private static Error? ValidateLaborTimes(DateTimeOffset start, DateTimeOffset end, int breakMinutes, out int durationMinutes)
    {
        durationMinutes = 0;
        if (end <= start) return Errors.Validation("Labor end time must be after start time.");
        var elapsed = (end - start).TotalMinutes;
        if (elapsed > 24 * 60) return Errors.Validation("A single labor entry cannot exceed 24 hours.");
        var wholeMinutes = (int)Math.Floor(elapsed);
        if (breakMinutes < 0) return Errors.Validation("Break minutes cannot be negative.");
        if (breakMinutes >= wholeMinutes) return Errors.Validation("Break minutes must be less than elapsed minutes.");
        durationMinutes = wholeMinutes - breakMinutes;
        if (durationMinutes <= 0) return Errors.Validation("Labor duration must be positive.");
        return null;
    }

    private static Error? ValidateEquipmentTimes(DateTimeOffset start, DateTimeOffset end, int setupMinutes, int runtimeMinutes)
    {
        if (end <= start) return Errors.Validation("Equipment usage end time must be after start time.");
        var elapsed = (end - start).TotalMinutes;
        if (elapsed > 72 * 60) return Errors.Validation("A single equipment usage entry cannot exceed 72 hours.");
        if (setupMinutes < 0 || runtimeMinutes < 0) return Errors.Validation("Setup and runtime minutes cannot be negative.");
        if (setupMinutes + runtimeMinutes <= 0) return Errors.Validation("Equipment usage requires positive setup or runtime minutes.");
        if (setupMinutes + runtimeMinutes > Math.Floor(elapsed))
            return Errors.Validation("Setup + runtime minutes cannot exceed the recorded start-to-end elapsed time.");
        return null;
    }

    // ---- Labor ----
    private async Task<IReadOnlyList<LaborEntryView>> BuildLaborViewsAsync(
        Guid orgId, IReadOnlyList<LaborEntry> rows, CancellationToken ct)
    {
        if (rows.Count == 0) return [];
        var caseNumbers = await reader.GetCaseNumbersAsync(orgId, rows.Select(r => r.CaseId).Distinct().ToList(), ct);
        var memberIds = rows.SelectMany(r => new[]
        {
            r.TechnicianMembershipId, r.CreatedByMembershipId,
            r.ApprovedByMembershipId ?? Guid.Empty, r.RejectedByMembershipId ?? Guid.Empty
        }).Distinct().ToList();
        var names = await reader.GetMemberNamesAsync(orgId, memberIds, ct);
        return rows.Select(r => new LaborEntryView(
            r.LaborEntryId, r.CaseId, caseNumbers.TryGetValue(r.CaseId, out var cn) ? cn : string.Empty,
            r.TaskId, r.OperationId, r.WorkcenterId, r.TechnicianMembershipId,
            names.TryGetValue(r.TechnicianMembershipId, out var tn) ? tn : null, r.WorkDate,
            r.StartAtUtc, r.EndAtUtc, r.BreakMinutes, r.DurationMinutes,
            CostingSupport.Round4(r.DurationMinutes / 60m), r.LaborCategory, r.IsRework, r.Note, r.Status,
            r.AdjustmentOfLaborEntryId, r.AdjustmentReason, r.CostEntryId, r.MissingRate,
            r.RejectionReason, r.ApprovedByMembershipId,
            r.ApprovedByMembershipId is { } ab && names.TryGetValue(ab, out var abn) ? abn : null,
            r.ApprovedAtUtc, r.RejectedByMembershipId, r.RejectedAtUtc, r.CreatedByMembershipId,
            names.TryGetValue(r.CreatedByMembershipId, out var cb) ? cb : null,
            r.CreatedAtUtc, r.UpdatedAtUtc, RowVersionCodec.ToToken(r.RowVersion))).ToList();
    }

    public async Task<Result<IReadOnlyList<LaborEntryView>>> ListLaborAsync(
        MembershipContext ctx, Guid? caseId = null, string? status = null, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.read")) return Result<IReadOnlyList<LaborEntryView>>.Fail(Errors.Forbidden());
        if (caseId.HasValue) { var c = await LoadCaseAsync(ctx, caseId.Value, ct); if (c.IsFailure) return Result<IReadOnlyList<LaborEntryView>>.Fail(c.Error); }
        await CostingSupport.EnsureFoundationAsync(store, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        var rows = await store.ListLaborEntriesAsync(ctx.OrgId, caseId, ct);
        if (ctx.BranchId.HasValue) rows = rows.Where(r => !r.BranchId.HasValue || r.BranchId == ctx.BranchId).ToList();
        if (!string.IsNullOrWhiteSpace(status))
        {
            var norm = LaborEntryStatuses.All.FirstOrDefault(s => string.Equals(s, status.Trim(), StringComparison.OrdinalIgnoreCase));
            rows = norm is null ? [] : rows.Where(r => r.Status == norm).ToList();
        }
        return Result<IReadOnlyList<LaborEntryView>>.Ok(await BuildLaborViewsAsync(ctx.OrgId, rows.OrderByDescending(r => r.CreatedAtUtc).ToList(), ct));
    }

    public async Task<Result<LaborEntryView>> GetLaborAsync(MembershipContext ctx, Guid laborEntryId, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.read")) return Result<LaborEntryView>.Fail(Errors.Forbidden());
        var row = await store.GetLaborEntryAsync(ctx.OrgId, laborEntryId, ct);
        if (row is null) return Result<LaborEntryView>.Fail(Errors.NotFound("labor-entry", laborEntryId.ToString()));
        if (ctx.BranchId.HasValue && row.BranchId.HasValue && ctx.BranchId != row.BranchId)
            return Result<LaborEntryView>.Fail(Errors.Forbidden());
        return Result<LaborEntryView>.Ok((await BuildLaborViewsAsync(ctx.OrgId, [row], ct))[0]);
    }

    public async Task<Result<LaborEntryView>> CreateLaborAsync(
        MembershipContext ctx, CreateLaborEntryRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.labor.record")) return Result<LaborEntryView>.Fail(Errors.Forbidden());
        var active = EnsureOrgActive(await orgs.GetAsync(ctx.OrgId, ct));
        if (active is not null) return Result<LaborEntryView>.Fail(active);
        var settings = await CostingSupport.EnsureFoundationAsync(store, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        if (!settings.CostingEnabled || !settings.LaborCostingEnabled)
            return Result<LaborEntryView>.Fail(Errors.Conflict("Labor costing is disabled for this organization."));
        var loadedCase = await LoadCaseAsync(ctx, input.CaseId, ct);
        if (loadedCase.IsFailure) return Result<LaborEntryView>.Fail(loadedCase.Error);
        if (!await reader.IsActiveMemberAsync(ctx.OrgId, input.TechnicianMembershipId, ct))
            return Result<LaborEntryView>.Fail(Errors.Validation("Technician must be an active member of this organization."));
        if (input.WorkcenterId is { } wc && await reader.GetWorkcenterAsync(ctx.OrgId, wc, ct) is null)
            return Result<LaborEntryView>.Fail(Errors.Validation("Workcenter does not exist in this organization."));
        var taskError = await ValidateTaskRefsAsync(ctx.OrgId, input.CaseId, input.TaskId, input.OperationId, ct);
        if (taskError is not null) return Result<LaborEntryView>.Fail(taskError);
        var category = LaborCategories.All.FirstOrDefault(c => string.Equals(c, input.LaborCategory?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (category is null) return Result<LaborEntryView>.Fail(Errors.Validation("Labor category must be Setup, Production, Inspection, Rework, Packaging or Other."));
        var timeError = ValidateLaborTimes(input.StartAtUtc, input.EndAtUtc, input.BreakMinutes, out var duration);
        if (timeError is not null) return Result<LaborEntryView>.Fail(timeError);
        var note = CostingSupport.BlankToNull(input.Note);
        if (note is { Length: > 1000 }) return Result<LaborEntryView>.Fail(Errors.Validation("Note is limited to 1000 characters."));
        var opKey = CostingSupport.BlankToNull(input.OpKey);
        if (opKey is { Length: > 120 }) return Result<LaborEntryView>.Fail(Errors.Validation("Idempotency key is limited to 120 characters."));
        if (opKey is not null && await store.FindLaborEntryByOpKeyAsync(ctx.OrgId, opKey, ct) is { } replay)
            return Result<LaborEntryView>.Ok((await BuildLaborViewsAsync(ctx.OrgId, [replay], ct))[0]);
        var overlaps = await store.ListOverlappingLaborAsync(ctx.OrgId, input.TechnicianMembershipId, input.StartAtUtc, input.EndAtUtc, null, ct);
        if (overlaps.Count > 0)
            return Result<LaborEntryView>.Fail(Errors.Conflict("Technician already has an active labor entry overlapping this time range."));
        var now = clock.UtcNow;
        var row = new LaborEntry
        {
            LaborEntryId = Guid.NewGuid(), OrgId = ctx.OrgId, BranchId = loadedCase.Value.BranchId,
            CaseId = input.CaseId, TaskId = input.TaskId, OperationId = input.OperationId,
            WorkcenterId = input.WorkcenterId, TechnicianMembershipId = input.TechnicianMembershipId,
            WorkDate = input.WorkDate, StartAtUtc = input.StartAtUtc, EndAtUtc = input.EndAtUtc,
            BreakMinutes = input.BreakMinutes, DurationMinutes = duration, LaborCategory = category,
            IsRework = input.IsRework || category == LaborCategories.Rework, Note = note,
            Status = LaborEntryStatuses.PendingApproval, OpKey = opKey,
            CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now, UpdatedAtUtc = now
        };
        await store.AddLaborEntryAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) when (opKey is not null)
        {
            if (await store.FindLaborEntryByOpKeyAsync(ctx.OrgId, opKey, ct) is { } raced)
                return Result<LaborEntryView>.Ok((await BuildLaborViewsAsync(ctx.OrgId, [raced], ct))[0]);
            return Result<LaborEntryView>.Fail(Errors.Conflict("Labor entry conflicted; retry."));
        }
        await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.labor.recorded", "labor-entry", row.LaborEntryId,
            $"case={row.CaseId};minutes={row.DurationMinutes};category={row.LaborCategory};rework={row.IsRework}", null, ct);
        await CostingSupport.PublishEventAsync(outbox, ctx.OrgId, "costing.labor.recorded", row.CaseId, "labor-entry", row.LaborEntryId, $"{row.DurationMinutes}min", ct);
        await CostingSupport.NotifyPermissionAsync(notifications, reader, ctx.OrgId, "costing.labor.approve",
            NotificationEvents.CostingLaborRecorded, "labor-entry", row.LaborEntryId, row.CaseId, ctx.MembershipId, "pending", ct);
        return Result<LaborEntryView>.Ok((await BuildLaborViewsAsync(ctx.OrgId, [row], ct))[0]);
    }

    private async Task<Result<(CostingSettings Settings, IReadOnlyList<CostCategory> Categories, CostPolicy Policy)>> LoadFoundationAsync(
        MembershipContext ctx, CancellationToken ct)
    {
        var settings = await CostingSupport.EnsureFoundationAsync(store, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        var categories = await store.ListCategoriesAsync(ctx.OrgId, ct);
        var policy = await catalog.EnsurePublishedPolicyAsync(ctx.OrgId, ctx.MembershipId, ct);
        return Result<(CostingSettings, IReadOnlyList<CostCategory>, CostPolicy)>.Ok((settings, categories, policy));
    }

    private async Task<Result<LaborEntryView>> ApplyLaborApprovalAsync(
        MembershipContext ctx, LaborEntry row, string? note, string? expectedRowVersion, CancellationToken ct)
    {
        if (!RowVersionCodec.Matches(expectedRowVersion, row.RowVersion))
            return Result<LaborEntryView>.Fail(Errors.Conflict("Labor entry changed concurrently; refresh and retry."));
        if (row.Status != LaborEntryStatuses.PendingApproval)
            return Result<LaborEntryView>.Fail(Errors.Conflict($"Only PendingApproval labor entries can be approved (current: {row.Status})."));
        if (row.CreatedByMembershipId == ctx.MembershipId)
            return Result<LaborEntryView>.Fail(Errors.Forbidden("Labor approval requires a different member than the recorder."));
        if (ctx.BranchId.HasValue && row.BranchId.HasValue && ctx.BranchId != row.BranchId)
            return Result<LaborEntryView>.Fail(Errors.Forbidden());
        var foundation = await LoadFoundationAsync(ctx, ct);
        if (foundation.IsFailure) return Result<LaborEntryView>.Fail(foundation.Error);
        var activeFin = await store.GetActiveFinalizationAsync(ctx.OrgId, row.CaseId, ct);
        if (activeFin is { Status: FinalizationStatuses.Finalized })
            return Result<LaborEntryView>.Fail(Errors.Conflict("Labor entry belongs to a finalized job; reopen the job or use the cost adjustment workflow."));
        await using var tx = await uow.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var now = clock.UtcNow;
        if (row.AdjustmentOfLaborEntryId is { } originalId)
        {
            var original = await store.GetLaborEntryAsync(ctx.OrgId, originalId, ct);
            if (original is null) return Result<LaborEntryView>.Fail(Errors.Validation("Adjusted labor entry original record was not found."));
            if (original.Status != LaborEntryStatuses.Approved)
                return Result<LaborEntryView>.Fail(Errors.Conflict("Only an Approved labor entry can be adjusted; pending entries should be rejected and re-recorded."));
            if (original.CostEntryId is { } originalCostId)
            {
                var originalCost = await store.GetCostEntryAsync(ctx.OrgId, originalCostId, ct);
                if (originalCost is not null)
                {
                    var reversal = await ledger.ReverseInternalAsync(ctx.OrgId, ctx.MembershipId, originalCost,
                        $"Labor adjustment approved: {row.AdjustmentReason}", row.WorkDate, $"labor-adjustment-{row.LaborEntryId:N}", ct);
                    if (reversal.IsFailure) { await tx.DisposeAsync(); return Result<LaborEntryView>.Fail(reversal.Error); }
                }
            }
            original.Status = LaborEntryStatuses.Adjusted; original.UpdatedAtUtc = now;
            await store.UpdateLaborEntryAsync(original, ct);
        }
        row.Status = LaborEntryStatuses.Approved; row.ApprovedByMembershipId = ctx.MembershipId;
        row.ApprovedAtUtc = now; row.UpdatedAtUtc = now;
        await ledger.EnsureLaborCostOnApprovalAsync(ctx, row, foundation.Value.Settings, foundation.Value.Categories, foundation.Value.Policy, ct);
        await store.UpdateLaborEntryAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.labor.approved", "labor-entry", row.LaborEntryId,
            $"minutes={row.DurationMinutes};costEntry={row.CostEntryId};missingRate={row.MissingRate}", note, ct);
        await CostingSupport.PublishEventAsync(outbox, ctx.OrgId, "costing.labor.approved", row.CaseId, "labor-entry", row.LaborEntryId,
            $"costEntry={row.CostEntryId};missingRate={row.MissingRate}", ct);
        if (row.MissingRate)
            await CostingSupport.NotifyPermissionAsync(notifications, reader, ctx.OrgId, "costing.entries.manual",
                NotificationEvents.CostingMissingData, "labor-entry", row.LaborEntryId, row.CaseId, ctx.MembershipId, "missing-rate", ct);
        else
            await CostingSupport.NotifyPermissionAsync(notifications, reader, ctx.OrgId, "costing.read",
                NotificationEvents.CostingLaborRecorded, "labor-entry", row.LaborEntryId, row.CaseId, ctx.MembershipId, "approved", ct);
        return Result<LaborEntryView>.Ok((await BuildLaborViewsAsync(ctx.OrgId, [row], ct))[0]);
    }

    public async Task<Result<LaborEntryView>> ApproveLaborAsync(
        MembershipContext ctx, Guid laborEntryId, CostDecisionRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.labor.approve")) return Result<LaborEntryView>.Fail(Errors.Forbidden());
        var active = EnsureOrgActive(await orgs.GetAsync(ctx.OrgId, ct));
        if (active is not null) return Result<LaborEntryView>.Fail(active);
        var row = await store.GetLaborEntryAsync(ctx.OrgId, laborEntryId, ct);
        if (row is null) return Result<LaborEntryView>.Fail(Errors.NotFound("labor-entry", laborEntryId.ToString()));
        return await ApplyLaborApprovalAsync(ctx, row, input.Note, input.ExpectedRowVersion, ct);
    }

    public async Task<Result<LaborEntryView>> RejectLaborAsync(
        MembershipContext ctx, Guid laborEntryId, CostDecisionRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.labor.approve")) return Result<LaborEntryView>.Fail(Errors.Forbidden());
        var active = EnsureOrgActive(await orgs.GetAsync(ctx.OrgId, ct));
        if (active is not null) return Result<LaborEntryView>.Fail(active);
        var row = await store.GetLaborEntryAsync(ctx.OrgId, laborEntryId, ct);
        if (row is null) return Result<LaborEntryView>.Fail(Errors.NotFound("labor-entry", laborEntryId.ToString()));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<LaborEntryView>.Fail(Errors.Conflict("Labor entry changed concurrently; refresh and retry."));
        if (row.Status != LaborEntryStatuses.PendingApproval)
            return Result<LaborEntryView>.Fail(Errors.Conflict("Only PendingApproval labor entries can be rejected."));
        if (row.CreatedByMembershipId == ctx.MembershipId)
            return Result<LaborEntryView>.Fail(Errors.Forbidden("Labor decisions require a different member than the recorder."));
        var note = CostingSupport.Trim(input.Note);
        if (note.Length < 3) return Result<LaborEntryView>.Fail(Errors.Validation("Rejection note of at least 3 characters is required."));
        row.Status = LaborEntryStatuses.Rejected; row.RejectedByMembershipId = ctx.MembershipId;
        row.RejectedAtUtc = clock.UtcNow; row.RejectionReason = note; row.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateLaborEntryAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result<LaborEntryView>.Fail(Errors.Conflict("Labor entry changed concurrently; refresh and retry.")); }
        await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.labor.rejected", "labor-entry", row.LaborEntryId,
            $"minutes={row.DurationMinutes}", note, ct);
        return Result<LaborEntryView>.Ok((await BuildLaborViewsAsync(ctx.OrgId, [row], ct))[0]);
    }

    public async Task<Result<LaborEntryView>> AdjustLaborAsync(
        MembershipContext ctx, Guid laborEntryId, AdjustLaborEntryRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.labor.record")) return Result<LaborEntryView>.Fail(Errors.Forbidden());
        var active = EnsureOrgActive(await orgs.GetAsync(ctx.OrgId, ct));
        if (active is not null) return Result<LaborEntryView>.Fail(active);
        var settings = await CostingSupport.EnsureFoundationAsync(store, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        if (!settings.CostingEnabled || !settings.LaborCostingEnabled)
            return Result<LaborEntryView>.Fail(Errors.Conflict("Labor costing is disabled for this organization."));
        var original = await store.GetLaborEntryAsync(ctx.OrgId, laborEntryId, ct);
        if (original is null) return Result<LaborEntryView>.Fail(Errors.NotFound("labor-entry", laborEntryId.ToString()));
        if (ctx.BranchId.HasValue && original.BranchId.HasValue && ctx.BranchId != original.BranchId)
            return Result<LaborEntryView>.Fail(Errors.Forbidden());
        if (original.Status != LaborEntryStatuses.Approved)
            return Result<LaborEntryView>.Fail(Errors.Conflict($"Only an Approved labor entry can be adjusted (current: {original.Status})."));
        var activeFinalization = await store.GetActiveFinalizationAsync(ctx.OrgId, original.CaseId, ct);
        if (activeFinalization is { Status: FinalizationStatuses.Finalized })
            return Result<LaborEntryView>.Fail(Errors.Conflict("This job has a finalized cost snapshot; use the cost adjustment workflow instead of adjusting labor time."));
        var category = LaborCategories.All.FirstOrDefault(c => string.Equals(c, input.LaborCategory?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (category is null) return Result<LaborEntryView>.Fail(Errors.Validation("Labor category is invalid."));
        var timeError = ValidateLaborTimes(input.StartAtUtc, input.EndAtUtc, input.BreakMinutes, out var duration);
        if (timeError is not null) return Result<LaborEntryView>.Fail(timeError);
        var note = CostingSupport.BlankToNull(input.Note);
        if (note is { Length: > 1000 }) return Result<LaborEntryView>.Fail(Errors.Validation("Note is limited to 1000 characters."));
        var reason = CostingSupport.Trim(input.Reason);
        if (reason.Length is < 3 or > 500) return Result<LaborEntryView>.Fail(Errors.Validation("Adjustment reason must be 3-500 characters."));
        var overlaps = await store.ListOverlappingLaborAsync(ctx.OrgId, original.TechnicianMembershipId, input.StartAtUtc, input.EndAtUtc, original.LaborEntryId, ct);
        overlaps = overlaps.Where(o => o.LaborEntryId != original.LaborEntryId && o.AdjustmentOfLaborEntryId != original.LaborEntryId).ToList();
        if (overlaps.Count > 0)
            return Result<LaborEntryView>.Fail(Errors.Conflict("Adjusted labor time overlaps another active labor entry for this technician."));
        var now = clock.UtcNow;
        var row = new LaborEntry
        {
            LaborEntryId = Guid.NewGuid(), OrgId = ctx.OrgId, BranchId = original.BranchId,
            CaseId = original.CaseId, TaskId = original.TaskId, OperationId = original.OperationId,
            WorkcenterId = original.WorkcenterId, TechnicianMembershipId = original.TechnicianMembershipId,
            WorkDate = original.WorkDate, StartAtUtc = input.StartAtUtc, EndAtUtc = input.EndAtUtc,
            BreakMinutes = input.BreakMinutes, DurationMinutes = duration, LaborCategory = category,
            IsRework = input.IsRework || category == LaborCategories.Rework, Note = note,
            Status = LaborEntryStatuses.PendingApproval, AdjustmentOfLaborEntryId = original.LaborEntryId,
            AdjustmentReason = reason, CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now, UpdatedAtUtc = now
        };
        await store.AddLaborEntryAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.labor.adjustment-recorded", "labor-entry", row.LaborEntryId,
            $"adjusts={original.LaborEntryId};minutes={row.DurationMinutes}", reason, ct);
        await CostingSupport.NotifyPermissionAsync(notifications, reader, ctx.OrgId, "costing.labor.approve",
            NotificationEvents.CostingLaborRecorded, "labor-entry", row.LaborEntryId, row.CaseId, ctx.MembershipId, "adjustment", ct);
        return Result<LaborEntryView>.Ok((await BuildLaborViewsAsync(ctx.OrgId, [row], ct))[0]);
    }

    // ---- Equipment usage ----
    private async Task<IReadOnlyList<EquipmentUsageView>> BuildUsageViewsAsync(
        Guid orgId, IReadOnlyList<EquipmentUsageEntry> rows, CancellationToken ct)
    {
        if (rows.Count == 0) return [];
        var caseNumbers = await reader.GetCaseNumbersAsync(orgId, rows.Select(r => r.CaseId).Distinct().ToList(), ct);
        var equipmentNames = await reader.GetEquipmentNamesAsync(orgId, rows.Select(r => r.EquipmentId).Distinct().ToList(), ct);
        var memberIds = rows.SelectMany(r => new[]
        {
            r.CreatedByMembershipId, r.ApprovedByMembershipId ?? Guid.Empty, r.RejectedByMembershipId ?? Guid.Empty
        }).Distinct().ToList();
        var names = await reader.GetMemberNamesAsync(orgId, memberIds, ct);
        return rows.Select(r => new EquipmentUsageView(
            r.UsageId, r.CaseId, caseNumbers.TryGetValue(r.CaseId, out var cn) ? cn : string.Empty,
            r.TaskId, r.OperationId, r.WorkcenterId, r.EquipmentId,
            equipmentNames.TryGetValue(r.EquipmentId, out var en) ? en : null, r.WorkDate,
            r.StartedAtUtc, r.EndedAtUtc, r.SetupMinutes, r.RuntimeMinutes,
            r.SetupMinutes + r.RuntimeMinutes, r.Note, r.Status, r.AdjustmentOfUsageId,
            r.AdjustmentReason, r.CostEntryId, r.MissingRate, r.RejectionReason,
            r.ApprovedByMembershipId,
            r.ApprovedByMembershipId is { } ab && names.TryGetValue(ab, out var abn) ? abn : null,
            r.ApprovedAtUtc, r.RejectedByMembershipId, r.RejectedAtUtc, r.CreatedByMembershipId,
            names.TryGetValue(r.CreatedByMembershipId, out var cb) ? cb : null,
            r.CreatedAtUtc, r.UpdatedAtUtc, RowVersionCodec.ToToken(r.RowVersion))).ToList();
    }

    public async Task<Result<IReadOnlyList<EquipmentUsageView>>> ListEquipmentUsageAsync(
        MembershipContext ctx, Guid? caseId = null, string? status = null, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.read")) return Result<IReadOnlyList<EquipmentUsageView>>.Fail(Errors.Forbidden());
        if (caseId.HasValue) { var c = await LoadCaseAsync(ctx, caseId.Value, ct); if (c.IsFailure) return Result<IReadOnlyList<EquipmentUsageView>>.Fail(c.Error); }
        await CostingSupport.EnsureFoundationAsync(store, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        var rows = await store.ListEquipmentUsageAsync(ctx.OrgId, caseId, ct);
        if (ctx.BranchId.HasValue) rows = rows.Where(r => !r.BranchId.HasValue || r.BranchId == ctx.BranchId).ToList();
        if (!string.IsNullOrWhiteSpace(status))
        {
            var norm = EquipmentUsageStatuses.All.FirstOrDefault(s => string.Equals(s, status.Trim(), StringComparison.OrdinalIgnoreCase));
            rows = norm is null ? [] : rows.Where(r => r.Status == norm).ToList();
        }
        return Result<IReadOnlyList<EquipmentUsageView>>.Ok(await BuildUsageViewsAsync(ctx.OrgId, rows.OrderByDescending(r => r.CreatedAtUtc).ToList(), ct));
    }

    public async Task<Result<EquipmentUsageView>> GetEquipmentUsageAsync(MembershipContext ctx, Guid usageId, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.read")) return Result<EquipmentUsageView>.Fail(Errors.Forbidden());
        var row = await store.GetEquipmentUsageAsync(ctx.OrgId, usageId, ct);
        if (row is null) return Result<EquipmentUsageView>.Fail(Errors.NotFound("equipment-usage", usageId.ToString()));
        if (ctx.BranchId.HasValue && row.BranchId.HasValue && ctx.BranchId != row.BranchId)
            return Result<EquipmentUsageView>.Fail(Errors.Forbidden());
        return Result<EquipmentUsageView>.Ok((await BuildUsageViewsAsync(ctx.OrgId, [row], ct))[0]);
    }

    public async Task<Result<EquipmentUsageView>> CreateEquipmentUsageAsync(
        MembershipContext ctx, CreateEquipmentUsageRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.equipment.record")) return Result<EquipmentUsageView>.Fail(Errors.Forbidden());
        var active = EnsureOrgActive(await orgs.GetAsync(ctx.OrgId, ct));
        if (active is not null) return Result<EquipmentUsageView>.Fail(active);
        var settings = await CostingSupport.EnsureFoundationAsync(store, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        if (!settings.CostingEnabled || !settings.EquipmentCostingEnabled)
            return Result<EquipmentUsageView>.Fail(Errors.Conflict("Equipment costing is disabled for this organization."));
        var loadedCase = await LoadCaseAsync(ctx, input.CaseId, ct);
        if (loadedCase.IsFailure) return Result<EquipmentUsageView>.Fail(loadedCase.Error);
        if (await reader.GetEquipmentAsync(ctx.OrgId, input.EquipmentId, ct) is null)
            return Result<EquipmentUsageView>.Fail(Errors.Validation("Equipment does not exist in this organization."));
        if (input.WorkcenterId is { } wc && await reader.GetWorkcenterAsync(ctx.OrgId, wc, ct) is null)
            return Result<EquipmentUsageView>.Fail(Errors.Validation("Workcenter does not exist in this organization."));
        var taskError = await ValidateTaskRefsAsync(ctx.OrgId, input.CaseId, input.TaskId, input.OperationId, ct, input.EquipmentId);
        if (taskError is not null) return Result<EquipmentUsageView>.Fail(taskError);
        var timeError = ValidateEquipmentTimes(input.StartedAtUtc, input.EndedAtUtc, input.SetupMinutes, input.RuntimeMinutes);
        if (timeError is not null) return Result<EquipmentUsageView>.Fail(timeError);
        var note = CostingSupport.BlankToNull(input.Note);
        if (note is { Length: > 1000 }) return Result<EquipmentUsageView>.Fail(Errors.Validation("Note is limited to 1000 characters."));
        var opKey = CostingSupport.BlankToNull(input.OpKey);
        if (opKey is { Length: > 120 }) return Result<EquipmentUsageView>.Fail(Errors.Validation("Idempotency key is limited to 120 characters."));
        if (opKey is not null && await store.FindEquipmentUsageByOpKeyAsync(ctx.OrgId, opKey, ct) is { } replay)
            return Result<EquipmentUsageView>.Ok((await BuildUsageViewsAsync(ctx.OrgId, [replay], ct))[0]);
        var overlaps = await store.ListOverlappingEquipmentUsageAsync(ctx.OrgId, input.EquipmentId, input.StartedAtUtc, input.EndedAtUtc, null, ct);
        if (overlaps.Count > 0)
            return Result<EquipmentUsageView>.Fail(Errors.Conflict("Equipment already has an active usage record overlapping this time range."));
        var batches = await store.ListSharedBatchesAsync(ctx.OrgId, ct);
        if (batches.Any(b => b.EquipmentId == input.EquipmentId && b.Status is EquipmentUsageStatuses.PendingApproval or EquipmentUsageStatuses.Approved
                && b.StartedAtUtc < input.EndedAtUtc && b.EndedAtUtc > input.StartedAtUtc))
            return Result<EquipmentUsageView>.Fail(Errors.Conflict("Equipment usage overlaps an existing shared batch record."));
        var now = clock.UtcNow;
        var row = new EquipmentUsageEntry
        {
            UsageId = Guid.NewGuid(), OrgId = ctx.OrgId, BranchId = loadedCase.Value.BranchId,
            CaseId = input.CaseId, TaskId = input.TaskId, OperationId = input.OperationId,
            WorkcenterId = input.WorkcenterId, EquipmentId = input.EquipmentId, WorkDate = input.WorkDate,
            StartedAtUtc = input.StartedAtUtc, EndedAtUtc = input.EndedAtUtc,
            SetupMinutes = input.SetupMinutes, RuntimeMinutes = input.RuntimeMinutes, Note = note,
            Status = EquipmentUsageStatuses.PendingApproval, OpKey = opKey,
            CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now, UpdatedAtUtc = now
        };
        await store.AddEquipmentUsageAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) when (opKey is not null)
        {
            if (await store.FindEquipmentUsageByOpKeyAsync(ctx.OrgId, opKey, ct) is { } raced)
                return Result<EquipmentUsageView>.Ok((await BuildUsageViewsAsync(ctx.OrgId, [raced], ct))[0]);
            return Result<EquipmentUsageView>.Fail(Errors.Conflict("Equipment usage conflicted; retry."));
        }
        await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.equipment.recorded", "equipment-usage", row.UsageId,
            $"case={row.CaseId};equipment={row.EquipmentId};setup={row.SetupMinutes};runtime={row.RuntimeMinutes}", null, ct);
        await CostingSupport.PublishEventAsync(outbox, ctx.OrgId, "costing.equipment.recorded", row.CaseId, "equipment-usage", row.UsageId,
            $"setup={row.SetupMinutes};runtime={row.RuntimeMinutes}", ct);
        await CostingSupport.NotifyPermissionAsync(notifications, reader, ctx.OrgId, "costing.equipment.approve",
            NotificationEvents.CostingEquipmentRecorded, "equipment-usage", row.UsageId, row.CaseId, ctx.MembershipId, "pending", ct);
        return Result<EquipmentUsageView>.Ok((await BuildUsageViewsAsync(ctx.OrgId, [row], ct))[0]);
    }

    private async Task<Result<EquipmentUsageView>> ApplyUsageApprovalAsync(
        MembershipContext ctx, EquipmentUsageEntry row, string? note, string? expectedRowVersion, CancellationToken ct)
    {
        if (!RowVersionCodec.Matches(expectedRowVersion, row.RowVersion))
            return Result<EquipmentUsageView>.Fail(Errors.Conflict("Equipment usage changed concurrently; refresh and retry."));
        if (row.Status != EquipmentUsageStatuses.PendingApproval)
            return Result<EquipmentUsageView>.Fail(Errors.Conflict($"Only PendingApproval equipment usage can be approved (current: {row.Status})."));
        if (row.CreatedByMembershipId == ctx.MembershipId)
            return Result<EquipmentUsageView>.Fail(Errors.Forbidden("Equipment usage approval requires a different member than the recorder."));
        if (ctx.BranchId.HasValue && row.BranchId.HasValue && ctx.BranchId != row.BranchId)
            return Result<EquipmentUsageView>.Fail(Errors.Forbidden());
        var foundation = await LoadFoundationAsync(ctx, ct);
        if (foundation.IsFailure) return Result<EquipmentUsageView>.Fail(foundation.Error);
        var activeFin = await store.GetActiveFinalizationAsync(ctx.OrgId, row.CaseId, ct);
        if (activeFin is { Status: FinalizationStatuses.Finalized })
            return Result<EquipmentUsageView>.Fail(Errors.Conflict("Equipment usage belongs to a finalized job; reopen the job or use the cost adjustment workflow."));
        await using var tx = await uow.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var now = clock.UtcNow;
        if (row.AdjustmentOfUsageId is { } originalId)
        {
            var original = await store.GetEquipmentUsageAsync(ctx.OrgId, originalId, ct);
            if (original is null) return Result<EquipmentUsageView>.Fail(Errors.Validation("Adjusted equipment usage original record was not found."));
            if (original.Status != EquipmentUsageStatuses.Approved)
                return Result<EquipmentUsageView>.Fail(Errors.Conflict("Only Approved equipment usage can be adjusted."));
            if (original.CostEntryId is { } originalCostId)
            {
                var originalCost = await store.GetCostEntryAsync(ctx.OrgId, originalCostId, ct);
                if (originalCost is not null)
                {
                    var reversal = await ledger.ReverseInternalAsync(ctx.OrgId, ctx.MembershipId, originalCost,
                        $"Equipment usage adjustment approved: {row.AdjustmentReason}", row.WorkDate, $"equipment-adjustment-{row.UsageId:N}", ct);
                    if (reversal.IsFailure) { await tx.DisposeAsync(); return Result<EquipmentUsageView>.Fail(reversal.Error); }
                }
            }
            original.Status = EquipmentUsageStatuses.Adjusted; original.UpdatedAtUtc = now;
            await store.UpdateEquipmentUsageAsync(original, ct);
        }
        row.Status = EquipmentUsageStatuses.Approved; row.ApprovedByMembershipId = ctx.MembershipId;
        row.ApprovedAtUtc = now; row.UpdatedAtUtc = now;
        await ledger.EnsureEquipmentUsageCostOnApprovalAsync(ctx, row, foundation.Value.Settings, foundation.Value.Categories, foundation.Value.Policy, ct);
        await store.UpdateEquipmentUsageAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.equipment.approved", "equipment-usage", row.UsageId,
            $"setup={row.SetupMinutes};runtime={row.RuntimeMinutes};costEntry={row.CostEntryId};missingRate={row.MissingRate}", note, ct);
        await CostingSupport.PublishEventAsync(outbox, ctx.OrgId, "costing.equipment.approved", row.CaseId, "equipment-usage", row.UsageId,
            $"costEntry={row.CostEntryId};missingRate={row.MissingRate}", ct);
        if (row.MissingRate)
            await CostingSupport.NotifyPermissionAsync(notifications, reader, ctx.OrgId, "costing.entries.manual",
                NotificationEvents.CostingMissingData, "equipment-usage", row.UsageId, row.CaseId, ctx.MembershipId, "missing-rate", ct);
        else
            await CostingSupport.NotifyPermissionAsync(notifications, reader, ctx.OrgId, "costing.read",
                NotificationEvents.CostingEquipmentRecorded, "equipment-usage", row.UsageId, row.CaseId, ctx.MembershipId, "approved", ct);
        return Result<EquipmentUsageView>.Ok((await BuildUsageViewsAsync(ctx.OrgId, [row], ct))[0]);
    }

    public async Task<Result<EquipmentUsageView>> ApproveEquipmentUsageAsync(
        MembershipContext ctx, Guid usageId, CostDecisionRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.equipment.approve")) return Result<EquipmentUsageView>.Fail(Errors.Forbidden());
        var active = EnsureOrgActive(await orgs.GetAsync(ctx.OrgId, ct));
        if (active is not null) return Result<EquipmentUsageView>.Fail(active);
        var row = await store.GetEquipmentUsageAsync(ctx.OrgId, usageId, ct);
        if (row is null) return Result<EquipmentUsageView>.Fail(Errors.NotFound("equipment-usage", usageId.ToString()));
        return await ApplyUsageApprovalAsync(ctx, row, input.Note, input.ExpectedRowVersion, ct);
    }

    public async Task<Result<EquipmentUsageView>> RejectEquipmentUsageAsync(
        MembershipContext ctx, Guid usageId, CostDecisionRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.equipment.approve")) return Result<EquipmentUsageView>.Fail(Errors.Forbidden());
        var active = EnsureOrgActive(await orgs.GetAsync(ctx.OrgId, ct));
        if (active is not null) return Result<EquipmentUsageView>.Fail(active);
        var row = await store.GetEquipmentUsageAsync(ctx.OrgId, usageId, ct);
        if (row is null) return Result<EquipmentUsageView>.Fail(Errors.NotFound("equipment-usage", usageId.ToString()));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, row.RowVersion))
            return Result<EquipmentUsageView>.Fail(Errors.Conflict("Equipment usage changed concurrently; refresh and retry."));
        if (row.Status != EquipmentUsageStatuses.PendingApproval)
            return Result<EquipmentUsageView>.Fail(Errors.Conflict("Only PendingApproval equipment usage can be rejected."));
        if (row.CreatedByMembershipId == ctx.MembershipId)
            return Result<EquipmentUsageView>.Fail(Errors.Forbidden("Equipment decisions require a different member than the recorder."));
        var note = CostingSupport.Trim(input.Note);
        if (note.Length < 3) return Result<EquipmentUsageView>.Fail(Errors.Validation("Rejection note of at least 3 characters is required."));
        row.Status = EquipmentUsageStatuses.Rejected; row.RejectedByMembershipId = ctx.MembershipId;
        row.RejectedAtUtc = clock.UtcNow; row.RejectionReason = note; row.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateEquipmentUsageAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result<EquipmentUsageView>.Fail(Errors.Conflict("Equipment usage changed concurrently; refresh and retry.")); }
        await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.equipment.rejected", "equipment-usage", row.UsageId, $"setup={row.SetupMinutes};runtime={row.RuntimeMinutes}", note, ct);
        return Result<EquipmentUsageView>.Ok((await BuildUsageViewsAsync(ctx.OrgId, [row], ct))[0]);
    }

    public async Task<Result<EquipmentUsageView>> AdjustEquipmentUsageAsync(
        MembershipContext ctx, Guid usageId, AdjustEquipmentUsageRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.equipment.record")) return Result<EquipmentUsageView>.Fail(Errors.Forbidden());
        var active = EnsureOrgActive(await orgs.GetAsync(ctx.OrgId, ct));
        if (active is not null) return Result<EquipmentUsageView>.Fail(active);
        var settings = await CostingSupport.EnsureFoundationAsync(store, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        if (!settings.CostingEnabled || !settings.EquipmentCostingEnabled)
            return Result<EquipmentUsageView>.Fail(Errors.Conflict("Equipment costing is disabled for this organization."));
        var original = await store.GetEquipmentUsageAsync(ctx.OrgId, usageId, ct);
        if (original is null) return Result<EquipmentUsageView>.Fail(Errors.NotFound("equipment-usage", usageId.ToString()));
        if (ctx.BranchId.HasValue && original.BranchId.HasValue && ctx.BranchId != original.BranchId)
            return Result<EquipmentUsageView>.Fail(Errors.Forbidden());
        if (original.Status != EquipmentUsageStatuses.Approved)
            return Result<EquipmentUsageView>.Fail(Errors.Conflict($"Only Approved equipment usage can be adjusted (current: {original.Status})."));
        var activeFinalization = await store.GetActiveFinalizationAsync(ctx.OrgId, original.CaseId, ct);
        if (activeFinalization is { Status: FinalizationStatuses.Finalized })
            return Result<EquipmentUsageView>.Fail(Errors.Conflict("This job has a finalized cost snapshot; use the cost adjustment workflow instead of adjusting usage."));
        var timeError = ValidateEquipmentTimes(input.StartedAtUtc, input.EndedAtUtc, input.SetupMinutes, input.RuntimeMinutes);
        if (timeError is not null) return Result<EquipmentUsageView>.Fail(timeError);
        var note = CostingSupport.BlankToNull(input.Note);
        if (note is { Length: > 1000 }) return Result<EquipmentUsageView>.Fail(Errors.Validation("Note is limited to 1000 characters."));
        var reason = CostingSupport.Trim(input.Reason);
        if (reason.Length is < 3 or > 500) return Result<EquipmentUsageView>.Fail(Errors.Validation("Adjustment reason must be 3-500 characters."));
        var overlaps = await store.ListOverlappingEquipmentUsageAsync(ctx.OrgId, original.EquipmentId, input.StartedAtUtc, input.EndedAtUtc, original.UsageId, ct);
        overlaps = overlaps.Where(o => o.UsageId != original.UsageId && o.AdjustmentOfUsageId != original.UsageId).ToList();
        if (overlaps.Count > 0)
            return Result<EquipmentUsageView>.Fail(Errors.Conflict("Adjusted equipment usage overlaps another active usage record."));
        var now = clock.UtcNow;
        var row = new EquipmentUsageEntry
        {
            UsageId = Guid.NewGuid(), OrgId = ctx.OrgId, BranchId = original.BranchId, CaseId = original.CaseId,
            TaskId = original.TaskId, OperationId = original.OperationId, WorkcenterId = original.WorkcenterId,
            EquipmentId = original.EquipmentId, WorkDate = original.WorkDate,
            StartedAtUtc = input.StartedAtUtc, EndedAtUtc = input.EndedAtUtc,
            SetupMinutes = input.SetupMinutes, RuntimeMinutes = input.RuntimeMinutes, Note = note,
            Status = EquipmentUsageStatuses.PendingApproval, AdjustmentOfUsageId = original.UsageId,
            AdjustmentReason = reason, CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now, UpdatedAtUtc = now
        };
        await store.AddEquipmentUsageAsync(row, ct);
        await uow.SaveChangesAsync(ct);
        await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.equipment.adjustment-recorded", "equipment-usage", row.UsageId,
            $"adjusts={original.UsageId};setup={row.SetupMinutes};runtime={row.RuntimeMinutes}", reason, ct);
        await CostingSupport.NotifyPermissionAsync(notifications, reader, ctx.OrgId, "costing.equipment.approve",
            NotificationEvents.CostingEquipmentRecorded, "equipment-usage", row.UsageId, row.CaseId, ctx.MembershipId, "adjustment", ct);
        return Result<EquipmentUsageView>.Ok((await BuildUsageViewsAsync(ctx.OrgId, [row], ct))[0]);
    }

    // ---- Shared equipment batches ----
    private async Task<IReadOnlyList<SharedEquipmentBatchView>> BuildBatchViewsAsync(
        Guid orgId, IReadOnlyList<SharedEquipmentBatch> rows, CancellationToken ct)
    {
        if (rows.Count == 0) return [];
        var batchIds = rows.Select(r => r.BatchId).ToList();
        var allAllocations = await store.ListSharedBatchAllocationsAsync(orgId, null, ct);
        var allocations = allAllocations.Where(a => batchIds.Contains(a.BatchId)).ToList();
        var caseIds = allocations.Select(a => a.CaseId).Distinct().ToList();
        var caseNumbers = await reader.GetCaseNumbersAsync(orgId, caseIds, ct);
        var equipmentNames = await reader.GetEquipmentNamesAsync(orgId, rows.Select(r => r.EquipmentId).Distinct().ToList(), ct);
        var memberIds = rows.SelectMany(r => new[]
        {
            r.CreatedByMembershipId, r.ApprovedByMembershipId ?? Guid.Empty, r.RejectedByMembershipId ?? Guid.Empty
        }).Distinct().ToList();
        var names = await reader.GetMemberNamesAsync(orgId, memberIds, ct);
        return rows.Select(r => new SharedEquipmentBatchView(
            r.BatchId, r.EquipmentId, equipmentNames.TryGetValue(r.EquipmentId, out var en) ? en : null,
            r.WorkcenterId, r.WorkDate, r.StartedAtUtc, r.EndedAtUtc, r.SetupMinutes, r.RuntimeMinutes,
            r.SetupMinutes + r.RuntimeMinutes, r.TotalQuantity, r.AllocationMethod, r.Note, r.Status,
            r.MissingRate, r.RejectionReason, r.ApprovedByMembershipId,
            r.ApprovedByMembershipId is { } ab && names.TryGetValue(ab, out var abn) ? abn : null,
            r.ApprovedAtUtc, r.RejectedByMembershipId, r.RejectedAtUtc,
            allocations.Where(a => a.BatchId == r.BatchId).Select(a => new SharedEquipmentBatchAllocationView(
                a.AllocationId, a.CaseId, caseNumbers.TryGetValue(a.CaseId, out var cn) ? cn : string.Empty,
                a.TaskId, a.Quantity, a.RuntimeMinutes, a.ShareFactor, a.AllocatedCost, a.CostEntryId)).ToList(),
            r.CreatedByMembershipId,
            names.TryGetValue(r.CreatedByMembershipId, out var cb) ? cb : null,
            r.CreatedAtUtc, r.UpdatedAtUtc, RowVersionCodec.ToToken(r.RowVersion))).ToList();
    }

    public async Task<Result<IReadOnlyList<SharedEquipmentBatchView>>> ListSharedBatchesAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.read")) return Result<IReadOnlyList<SharedEquipmentBatchView>>.Fail(Errors.Forbidden());
        await CostingSupport.EnsureFoundationAsync(store, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        var rows = await store.ListSharedBatchesAsync(ctx.OrgId, ct);
        if (ctx.BranchId.HasValue)
        {
            var filtered = new List<SharedEquipmentBatch>();
            foreach (var r in rows)
            {
                if (!r.BranchId.HasValue || r.BranchId == ctx.BranchId) filtered.Add(r);
                else
                {
                    // keep batches whose allocations include this branch's cases
                    var allocs = await store.ListSharedBatchAllocationsAsync(ctx.OrgId, r.BatchId, ct);
                    var any = false;
                    foreach (var a in allocs)
                    {
                        var fact = await reader.GetCaseAsync(ctx.OrgId, a.CaseId, ct);
                        if (fact?.BranchId == ctx.BranchId) { any = true; break; }
                    }
                    if (any) filtered.Add(r);
                }
            }
            rows = filtered;
        }
        return Result<IReadOnlyList<SharedEquipmentBatchView>>.Ok(await BuildBatchViewsAsync(ctx.OrgId, rows.OrderByDescending(r => r.CreatedAtUtc).ToList(), ct));
    }

    public async Task<Result<SharedEquipmentBatchView>> GetSharedBatchAsync(MembershipContext ctx, Guid batchId, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.read")) return Result<SharedEquipmentBatchView>.Fail(Errors.Forbidden());
        var row = await store.GetSharedBatchAsync(ctx.OrgId, batchId, ct);
        if (row is null) return Result<SharedEquipmentBatchView>.Fail(Errors.NotFound("shared-equipment-batch", batchId.ToString()));
        if (ctx.BranchId.HasValue && row.BranchId.HasValue && row.BranchId != ctx.BranchId)
            return Result<SharedEquipmentBatchView>.Fail(Errors.Forbidden());
        return Result<SharedEquipmentBatchView>.Ok((await BuildBatchViewsAsync(ctx.OrgId, [row], ct))[0]);
    }

    public async Task<Result<SharedEquipmentBatchView>> CreateSharedBatchAsync(
        MembershipContext ctx, CreateSharedEquipmentBatchRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.equipment.record")) return Result<SharedEquipmentBatchView>.Fail(Errors.Forbidden());
        var active = EnsureOrgActive(await orgs.GetAsync(ctx.OrgId, ct));
        if (active is not null) return Result<SharedEquipmentBatchView>.Fail(active);
        var settings = await CostingSupport.EnsureFoundationAsync(store, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        if (!settings.CostingEnabled || !settings.EquipmentCostingEnabled)
            return Result<SharedEquipmentBatchView>.Fail(Errors.Conflict("Equipment costing is disabled for this organization."));
        if (await reader.GetEquipmentAsync(ctx.OrgId, input.EquipmentId, ct) is null)
            return Result<SharedEquipmentBatchView>.Fail(Errors.Validation("Equipment does not exist in this organization."));
        if (input.WorkcenterId is { } wc && await reader.GetWorkcenterAsync(ctx.OrgId, wc, ct) is null)
            return Result<SharedEquipmentBatchView>.Fail(Errors.Validation("Workcenter does not exist in this organization."));
        var timeError = ValidateEquipmentTimes(input.StartedAtUtc, input.EndedAtUtc, input.SetupMinutes, input.RuntimeMinutes);
        if (timeError is not null) return Result<SharedEquipmentBatchView>.Fail(timeError);
        var method = SharedBatchAllocationMethods.All.FirstOrDefault(m => string.Equals(m, input.AllocationMethod?.Trim(), StringComparison.OrdinalIgnoreCase));
        if (method is null) return Result<SharedEquipmentBatchView>.Fail(Errors.Validation("Allocation method must be ProRataQuantity, ProRataRuntime or Equal."));
        if (input.Allocations is null || input.Allocations.Count < 2 || input.Allocations.Count > 100)
            return Result<SharedEquipmentBatchView>.Fail(Errors.Validation("A shared equipment batch requires 2-100 job allocations."));
        if (input.Allocations.Select(a => a.CaseId).Distinct().Count() != input.Allocations.Count)
            return Result<SharedEquipmentBatchView>.Fail(Errors.Validation("Shared batch allocations must target distinct cases."));
        var note = CostingSupport.BlankToNull(input.Note);
        if (note is { Length: > 1000 }) return Result<SharedEquipmentBatchView>.Fail(Errors.Validation("Note is limited to 1000 characters."));
        var opKey = CostingSupport.BlankToNull(input.OpKey);
        if (opKey is { Length: > 120 }) return Result<SharedEquipmentBatchView>.Fail(Errors.Validation("Idempotency key is limited to 120 characters."));
        if (opKey is not null && await store.FindSharedBatchByOpKeyAsync(ctx.OrgId, opKey, ct) is { } replay)
            return Result<SharedEquipmentBatchView>.Ok((await BuildBatchViewsAsync(ctx.OrgId, [replay], ct))[0]);
        var cases = new List<CostingCaseFact>();
        foreach (var alloc in input.Allocations)
        {
            var loaded = await LoadCaseAsync(ctx, alloc.CaseId, ct);
            if (loaded.IsFailure) return Result<SharedEquipmentBatchView>.Fail(loaded.Error);
            cases.Add(loaded.Value);
            if (alloc.TaskId is { } tid)
            {
                var t = await reader.GetTaskAsync(ctx.OrgId, tid, ct);
                if (t is null || t.CaseId != alloc.CaseId)
                    return Result<SharedEquipmentBatchView>.Fail(Errors.Validation("Batch allocation task must belong to its case."));
            }
            if (alloc.Quantity < 0m || ((decimal.GetBits(alloc.Quantity)[3] >> 16 & 0xFF) > 6))
                return Result<SharedEquipmentBatchView>.Fail(Errors.Validation("Allocation quantity must be non-negative and at most 6 decimals."));
            if (alloc.RuntimeMinutes is < 0m || (alloc.RuntimeMinutes.HasValue && ((decimal.GetBits(alloc.RuntimeMinutes.Value)[3] >> 16 & 0xFF) > 6)))
                return Result<SharedEquipmentBatchView>.Fail(Errors.Validation("Allocation runtime minutes must be non-negative and at most 6 decimals."));
            if (method == SharedBatchAllocationMethods.ProRataQuantity && alloc.Quantity <= 0m)
                return Result<SharedEquipmentBatchView>.Fail(Errors.Validation("ProRataQuantity allocations require positive quantities."));
            if (method == SharedBatchAllocationMethods.ProRataRuntime && (alloc.RuntimeMinutes is null or <= 0m))
                return Result<SharedEquipmentBatchView>.Fail(Errors.Validation("ProRataRuntime allocations require positive runtime minutes."));
        }
        var now = clock.UtcNow;
        var batch = new SharedEquipmentBatch
        {
            BatchId = Guid.NewGuid(), OrgId = ctx.OrgId, BranchId = cases[0].BranchId,
            WorkcenterId = input.WorkcenterId, EquipmentId = input.EquipmentId, WorkDate = input.WorkDate,
            StartedAtUtc = input.StartedAtUtc, EndedAtUtc = input.EndedAtUtc, SetupMinutes = input.SetupMinutes,
            RuntimeMinutes = input.RuntimeMinutes, TotalQuantity = input.Allocations.Sum(a => a.Quantity),
            AllocationMethod = method, Note = note, Status = EquipmentUsageStatuses.PendingApproval,
            OpKey = opKey, CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now, UpdatedAtUtc = now
        };
        var rows = input.Allocations.Select(a => new SharedEquipmentBatchAllocation
        {
            AllocationId = Guid.NewGuid(), OrgId = ctx.OrgId, BatchId = batch.BatchId, CaseId = a.CaseId,
            TaskId = a.TaskId, Quantity = a.Quantity, RuntimeMinutes = a.RuntimeMinutes, CreatedAtUtc = now
        }).ToList();
        await store.AddSharedBatchAsync(batch, ct);
        await store.AddSharedBatchAllocationsAsync(rows, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) when (opKey is not null)
        {
            if (await store.FindSharedBatchByOpKeyAsync(ctx.OrgId, opKey, ct) is { } raced)
                return Result<SharedEquipmentBatchView>.Ok((await BuildBatchViewsAsync(ctx.OrgId, [raced], ct))[0]);
            return Result<SharedEquipmentBatchView>.Fail(Errors.Conflict("Shared batch conflicted; retry."));
        }
        await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.equipment.batch-recorded", "shared-equipment-batch", batch.BatchId,
            $"equipment={batch.EquipmentId};method={method};allocations={rows.Count};setup={batch.SetupMinutes};runtime={batch.RuntimeMinutes}", null, ct);
        await CostingSupport.NotifyPermissionAsync(notifications, reader, ctx.OrgId, "costing.equipment.approve",
            NotificationEvents.CostingEquipmentRecorded, "shared-equipment-batch", batch.BatchId, null, ctx.MembershipId, "pending", ct);
        return Result<SharedEquipmentBatchView>.Ok((await BuildBatchViewsAsync(ctx.OrgId, [batch], ct))[0]);
    }

    public async Task<Result<SharedEquipmentBatchView>> ApproveSharedBatchAsync(
        MembershipContext ctx, Guid batchId, CostDecisionRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.equipment.approve")) return Result<SharedEquipmentBatchView>.Fail(Errors.Forbidden());
        var active = EnsureOrgActive(await orgs.GetAsync(ctx.OrgId, ct));
        if (active is not null) return Result<SharedEquipmentBatchView>.Fail(active);
        var batch = await store.GetSharedBatchAsync(ctx.OrgId, batchId, ct);
        if (batch is null) return Result<SharedEquipmentBatchView>.Fail(Errors.NotFound("shared-equipment-batch", batchId.ToString()));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, batch.RowVersion))
            return Result<SharedEquipmentBatchView>.Fail(Errors.Conflict("Shared batch changed concurrently; refresh and retry."));
        if (batch.Status != EquipmentUsageStatuses.PendingApproval)
            return Result<SharedEquipmentBatchView>.Fail(Errors.Conflict($"Only PendingApproval shared batches can be approved (current: {batch.Status})."));
        if (batch.CreatedByMembershipId == ctx.MembershipId)
            return Result<SharedEquipmentBatchView>.Fail(Errors.Forbidden("Shared batch approval requires a different member than the recorder."));
        var allocations = await store.ListSharedBatchAllocationsAsync(ctx.OrgId, batch.BatchId, ct);
        if (ctx.BranchId.HasValue)
        {
            foreach (var alloc in allocations)
            {
                var fact = await reader.GetCaseAsync(ctx.OrgId, alloc.CaseId, ct);
                if (fact?.BranchId is { } b && b != ctx.BranchId)
                    return Result<SharedEquipmentBatchView>.Fail(Errors.Forbidden());
            }
        }
        foreach (var alloc in allocations)
        {
            var allocFinalization = await store.GetActiveFinalizationAsync(ctx.OrgId, alloc.CaseId, ct);
            if (allocFinalization is { Status: FinalizationStatuses.Finalized })
                return Result<SharedEquipmentBatchView>.Fail(Errors.Conflict("A shared equipment batch includes a finalized job; reopen that job or record a controlled adjustment before approving the batch."));
        }
        var foundation = await LoadFoundationAsync(ctx, ct);
        if (foundation.IsFailure) return Result<SharedEquipmentBatchView>.Fail(foundation.Error);
        await using var tx = await uow.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        batch.Status = EquipmentUsageStatuses.Approved; batch.ApprovedByMembershipId = ctx.MembershipId;
        batch.ApprovedAtUtc = clock.UtcNow; batch.UpdatedAtUtc = clock.UtcNow;
        await ledger.EnsureSharedBatchOnApprovalAsync(ctx, batch, allocations, foundation.Value.Settings, foundation.Value.Categories, foundation.Value.Policy, ct);
        await store.UpdateSharedBatchAsync(batch, ct);
        await uow.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.equipment.batch-approved", "shared-equipment-batch", batch.BatchId,
            $"allocations={allocations.Count};missingRate={batch.MissingRate}", input.Note, ct);
        await CostingSupport.PublishEventAsync(outbox, ctx.OrgId, "costing.equipment.batch-approved", null, "shared-equipment-batch", batch.BatchId,
            $"allocations={allocations.Count};missingRate={batch.MissingRate}", ct);
        if (batch.MissingRate)
            await CostingSupport.NotifyPermissionAsync(notifications, reader, ctx.OrgId, "costing.entries.manual",
                NotificationEvents.CostingMissingData, "shared-equipment-batch", batch.BatchId, null, ctx.MembershipId, "missing-rate", ct);
        else
            await CostingSupport.NotifyPermissionAsync(notifications, reader, ctx.OrgId, "costing.read",
                NotificationEvents.CostingEquipmentRecorded, "shared-equipment-batch", batch.BatchId, null, ctx.MembershipId, "approved", ct);
        return Result<SharedEquipmentBatchView>.Ok((await BuildBatchViewsAsync(ctx.OrgId, [batch], ct))[0]);
    }

    public async Task<Result<SharedEquipmentBatchView>> RejectSharedBatchAsync(
        MembershipContext ctx, Guid batchId, CostDecisionRequest input, CancellationToken ct = default)
    {
        if (!ctx.Has("costing.equipment.approve")) return Result<SharedEquipmentBatchView>.Fail(Errors.Forbidden());
        var active = EnsureOrgActive(await orgs.GetAsync(ctx.OrgId, ct));
        if (active is not null) return Result<SharedEquipmentBatchView>.Fail(active);
        var batch = await store.GetSharedBatchAsync(ctx.OrgId, batchId, ct);
        if (batch is null) return Result<SharedEquipmentBatchView>.Fail(Errors.NotFound("shared-equipment-batch", batchId.ToString()));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, batch.RowVersion))
            return Result<SharedEquipmentBatchView>.Fail(Errors.Conflict("Shared batch changed concurrently; refresh and retry."));
        if (batch.Status != EquipmentUsageStatuses.PendingApproval)
            return Result<SharedEquipmentBatchView>.Fail(Errors.Conflict("Only PendingApproval shared batches can be rejected."));
        if (batch.CreatedByMembershipId == ctx.MembershipId)
            return Result<SharedEquipmentBatchView>.Fail(Errors.Forbidden("Shared batch decisions require a different member than the recorder."));
        var note = CostingSupport.Trim(input.Note);
        if (note.Length < 3) return Result<SharedEquipmentBatchView>.Fail(Errors.Validation("Rejection note of at least 3 characters is required."));
        batch.Status = EquipmentUsageStatuses.Rejected; batch.RejectedByMembershipId = ctx.MembershipId;
        batch.RejectedAtUtc = clock.UtcNow; batch.RejectionReason = note; batch.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateSharedBatchAsync(batch, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result<SharedEquipmentBatchView>.Fail(Errors.Conflict("Shared batch changed concurrently; refresh and retry.")); }
        await CostingSupport.AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "costing.equipment.batch-rejected", "shared-equipment-batch", batch.BatchId, $"allocations={batch.TotalQuantity}", note, ct);
        return Result<SharedEquipmentBatchView>.Ok((await BuildBatchViewsAsync(ctx.OrgId, [batch], ct))[0]);
    }
}
