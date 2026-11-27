// Phase 30: scheduling use cases. Plans are governed drafts; optimization is a
// deterministic bounded heuristic over real tasks, real workcells, real
// dependencies and real quality holds. Durations are explicit plan assumptions.

using System.Text.Json;
using DentalLab.Application.Audit;
using DentalLab.Application.Common;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Scheduling.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Scheduling;

namespace DentalLab.Application.Scheduling;

public sealed class SchedulingService(
    ISchedulingStore store,
    IOrganizationStore orgs,
    IAuditWriter audit,
    IClock clock)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private const string AlgorithmVersion = SchedulingEngine.AlgorithmVersion;

    private sealed record StoredUnscheduled(
        Guid TaskId, Guid CaseId, string CaseNumber, string TaskTitle, string Code, string Detail, string? DueDate);
    private sealed record StoredOutcome(
        IReadOnlyList<StoredUnscheduled> Unscheduled, IReadOnlyList<string> Warnings);

    public async Task<Result<List<SchedulingPlanSummary>>> ListAsync(MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("scheduling.read")) return Result<List<SchedulingPlanSummary>>.Fail(Errors.Forbidden());
        var plans = await store.ListPlansAsync(ctx.OrgId, ct);
        // Feature 43: branch-scoped members see only their own branch's plans.
        // Org-wide members keep full visibility. Filtering here (not just the
        // store) keeps the contract explicit even if a store forgets the scope.
        if (Enterprise.BranchScope.IsScoped(ctx))
            plans = plans.Where(p => p.BranchId == ctx.BranchId).ToList();
        // One round trip for every current version (was one query per plan).
        var versions = await store.GetCurrentVersionsAsync(
            ctx.OrgId, plans.Select(p => p.PlanId).ToList(), ct);
        var summaries = new List<SchedulingPlanSummary>();
        foreach (var plan in plans)
        {
            versions.TryGetValue(plan.PlanId, out ScheduleVersion? version);
            summaries.Add(new SchedulingPlanSummary(
                plan.PlanId, plan.Name, plan.Status, plan.BranchId,
                version?.VersionNumber ?? 0, version?.ScheduledCount ?? 0,
                version?.UnscheduledCount ?? 0, version?.SolverStatus ?? "not-optimized",
                plan.UpdatedAtUtc.ToString("O")));
        }
        return Result<List<SchedulingPlanSummary>>.Ok(summaries);
    }

    public async Task<Result<SchedulingPlanView>> GetAsync(
        MembershipContext ctx, Guid planId, CancellationToken ct = default)
    {
        if (!ctx.Has("scheduling.read")) return Result<SchedulingPlanView>.Fail(Errors.Forbidden());
        var plan = await store.GetPlanAsync(ctx.OrgId, planId, ct);
        if (plan is null) return Result<SchedulingPlanView>.Fail(Errors.NotFound("plan", planId.ToString()));
        // Branch isolation is a data boundary, not a second permission system:
        // a scoped member hitting a foreign plan sees not-found (same as cases).
        if (Enterprise.BranchScope.IsScoped(ctx) && plan.BranchId != ctx.BranchId)
            return Result<SchedulingPlanView>.Fail(Errors.NotFound("plan", planId.ToString()));
        return Result<SchedulingPlanView>.Ok(await ViewAsync(plan, ct));
    }

    public async Task<Result<SchedulingPlanView>> CreateAsync(
        MembershipContext ctx, SchedulingPlanInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("scheduling.manage")) return Result<SchedulingPlanView>.Fail(Errors.Forbidden());
        var name = (input.Name ?? string.Empty).Trim();
        if (name.Length is < 2 or > 120)
            return Result<SchedulingPlanView>.Fail(Errors.Validation("Plan name must be 2-120 characters."));
        if (input.AssumptionMinutes is < 5 or > 1440)
            return Result<SchedulingPlanView>.Fail(Errors.Validation("Duration assumption must be 5-1440 minutes."));
        if (input.WindowStartMinute < 0 || input.WindowEndMinute > 1440 || input.WindowStartMinute >= input.WindowEndMinute)
            return Result<SchedulingPlanView>.Fail(Errors.Validation("Working window must be a valid same-day interval."));
        var workdays = (input.Workdays ?? []).Where(d => d is >= 0 and <= 6).Distinct().ToArray();
        if (workdays.Length == 0)
            return Result<SchedulingPlanView>.Fail(Errors.Validation("Select at least one working day."));
        if (ctx.BranchId is not null && input.BranchId is not null && input.BranchId != ctx.BranchId)
            return Result<SchedulingPlanView>.Fail(Errors.Forbidden());
        var branchId = ctx.BranchId ?? input.BranchId;
        if (branchId is not null)
        {
            var branch = await orgs.GetBranchAsync(branchId.Value, ct);
            if (branch is null || branch.OrgId != ctx.OrgId)
                return Result<SchedulingPlanView>.Fail(Errors.NotFound("branch", branchId.Value.ToString()));
        }

        var now = clock.UtcNow;
        var plan = new SchedulePlan
        {
            PlanId = Guid.NewGuid(), OrgId = ctx.OrgId, BranchId = branchId,
            Name = name, Status = "Draft", CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = now, UpdatedAtUtc = now
        };
        var version = new ScheduleVersion
        {
            VersionId = Guid.NewGuid(), OrgId = ctx.OrgId, PlanId = plan.PlanId, VersionNumber = 1,
            Status = "Draft", AssumptionMinutes = input.AssumptionMinutes,
            WindowStartMinute = input.WindowStartMinute, WindowEndMinute = input.WindowEndMinute,
            Workdays = string.Join(',', workdays), HorizonDays = Math.Clamp(input.HorizonDays, 1, 90),
            SolverStatus = "not-optimized", AlgorithmVersion = AlgorithmVersion,
            ResultJson = JsonSerializer.Serialize(new StoredOutcome([], []), Json),
            CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now
        };
        plan.CurrentVersionId = version.VersionId;
        await store.AddPlanAsync(plan, ct);
        await store.AddVersionAsync(version, ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "scheduling.plan.created", "schedule-plan", plan.PlanId.ToString(), "success",
            detail: $"assumption={input.AssumptionMinutes}m;horizon={version.HorizonDays}d", ct: ct);
        await store.SaveChangesAsync(ct);
        return Result<SchedulingPlanView>.Ok(await ViewAsync(plan, ct));
    }

    public async Task<Result<SchedulingPlanView>> OptimizeAsync(
        MembershipContext ctx, Guid planId, CancellationToken ct = default)
    {
        if (!ctx.Has("scheduling.manage")) return Result<SchedulingPlanView>.Fail(Errors.Forbidden());
        var plan = await store.GetPlanAsync(ctx.OrgId, planId, ct);
        if (plan is null) return Result<SchedulingPlanView>.Fail(Errors.NotFound("plan", planId.ToString()));
        if (Enterprise.BranchScope.IsScoped(ctx) && plan.BranchId != ctx.BranchId)
            return Result<SchedulingPlanView>.Fail(Errors.NotFound("plan", planId.ToString()));
        var version = await store.GetCurrentVersionAsync(plan, ct);
        if (version is null) return Result<SchedulingPlanView>.Fail(Errors.NotFound("version", planId.ToString()));
        if (version.Status != "Draft")
            return Result<SchedulingPlanView>.Fail(Errors.Conflict("Only a draft version can be re-optimized."));

        var snapshot = await store.GetSnapshotAsync(ctx.OrgId, plan.BranchId, clock.UtcNow, ct);
        var pins = (await store.ListAllocationsAsync(ctx.OrgId, version.VersionId, ct))
            .Where(a => a.Locked)
            .Select(a => new SchedulingPinned(a.TaskId, a.WorkcellId, a.WorkcellName,
                a.StartUtc, a.EndUtc, a.Minutes, a.SequencedAfterTaskId, a.DurationSource))
            .ToList();
        var outcome = SchedulingEngine.Plan(new SchedulingInput(
            clock.UtcNow, snapshot.Tasks, snapshot.Resources, snapshot.Dependencies,
            snapshot.BlockedCodes, pins, version.AssumptionMinutes, CalendarOf(version)));

        await store.RemoveAllocationsAsync(ctx.OrgId, version.VersionId, ct);
        var pinnedTaskIds = pins.Select(p => p.TaskId).ToHashSet();
        foreach (var row in outcome.Allocations)
        {
            await store.AddAllocationAsync(new ScheduleAllocation
            {
                AllocationId = Guid.NewGuid(), OrgId = ctx.OrgId, VersionId = version.VersionId,
                TaskId = row.TaskId, CaseId = row.CaseId, WorkcellId = row.WorkcellId,
                WorkcellName = row.WorkcellName, StartUtc = row.StartUtc, EndUtc = row.EndUtc,
                Minutes = row.Minutes, SequencedAfterTaskId = row.AfterTaskId,
                DurationSource = row.DurationSource,
                Locked = pinnedTaskIds.Contains(row.TaskId),
                IsManual = pinnedTaskIds.Contains(row.TaskId)
            }, ct);
        }
        ApplyOutcome(version, outcome, snapshot.TaskInfo);
        plan.UpdatedAtUtc = clock.UtcNow;
        await store.UpdateVersionAsync(version, ct);
        await store.UpdatePlanAsync(plan, ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "scheduling.optimized", "schedule-plan", plan.PlanId.ToString(), "success",
            detail: $"{outcome.Status};scheduled={outcome.Allocations.Count};unscheduled={outcome.Unscheduled.Count}", ct: ct);
        await store.SaveChangesAsync(ct);
        return Result<SchedulingPlanView>.Ok(await ViewAsync(plan, ct));
    }

    public async Task<Result<SchedulingPlanView>> MoveAsync(
        MembershipContext ctx, Guid planId, Guid allocationId, SchedulingMoveRequest request, CancellationToken ct = default)
    {
        if (!ctx.Has("scheduling.manage")) return Result<SchedulingPlanView>.Fail(Errors.Forbidden());
        var plan = await store.GetPlanAsync(ctx.OrgId, planId, ct);
        if (plan is null) return Result<SchedulingPlanView>.Fail(Errors.NotFound("plan", planId.ToString()));
        if (Enterprise.BranchScope.IsScoped(ctx) && plan.BranchId != ctx.BranchId)
            return Result<SchedulingPlanView>.Fail(Errors.NotFound("plan", planId.ToString()));
        var version = await store.GetCurrentVersionAsync(plan, ct);
        if (version is null || version.Status != "Draft")
            return Result<SchedulingPlanView>.Fail(Errors.Conflict("Allocations can only change on a draft version."));
        var allocations = await store.ListAllocationsAsync(ctx.OrgId, version.VersionId, ct);
        var allocation = allocations.FirstOrDefault(a => a.AllocationId == allocationId);
        if (allocation is null) return Result<SchedulingPlanView>.Fail(Errors.NotFound("allocation", allocationId.ToString()));
        if (!DateTimeOffset.TryParse(request.StartUtc, out var start))
            return Result<SchedulingPlanView>.Fail(Errors.Validation("Start must be an ISO-8601 timestamp."));
        if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Trim().Length < 3)
            return Result<SchedulingPlanView>.Fail(Errors.Validation("A manual change reason is required."));
        // Optimistic concurrency: the plan view exposes the plan token (and the
        // move dialog echoes it), while a caller that tracked a single row may
        // hold the allocation token. Either recent witness is accepted; absent
        // skips the advisory check, stale/malformed is a 409 with reload hint.
        if (!RowVersionCodec.Matches(request.ExpectedRowVersion, plan.RowVersion)
            && !RowVersionCodec.Matches(request.ExpectedRowVersion, allocation.RowVersion))
            return Result<SchedulingPlanView>.Fail(Errors.Conflict(
                "This schedule changed in another session; reload before saving."));
        if (start < clock.UtcNow)
            return Result<SchedulingPlanView>.Fail(Errors.Validation("Cannot move an allocation into the past."));

        var snapshot = await store.GetSnapshotAsync(ctx.OrgId, plan.BranchId, clock.UtcNow, ct);
        var resource = snapshot.Resources.FirstOrDefault(r => r.WorkcellId == request.WorkcellId);
        if (resource is null)
            return Result<SchedulingPlanView>.Fail(Errors.Validation("Choose an active workcell in this plan scope."));
        var calendar = CalendarOf(version);
        start = SchedulingEngine.NextWindowStart(start, calendar);
        var end = SchedulingEngine.AddWorking(start, allocation.Minutes, calendar);
        if (end > clock.UtcNow.AddDays(version.HorizonDays))
            return Result<SchedulingPlanView>.Fail(Errors.Validation(
                $"The moved allocation ends beyond the {version.HorizonDays}-day planning horizon."));
        foreach (var other in allocations.Where(a => a.AllocationId != allocationId
                     && a.WorkcellId == request.WorkcellId && a.StartUtc < end && start < a.EndUtc))
            return Result<SchedulingPlanView>.Fail(Errors.Conflict(
                $"Overlaps {other.WorkcellName} allocation {other.TaskId} ({other.StartUtc:O}–{other.EndUtc:O})."));
        // Cross-plan double-booking: a manual move must not land on a workcell
        // interval already promised by another plan's published version.
        // Same-version overlaps are caught above; this catches foreign plans.
        // Only published/current versions count as execution facts — drafts
        // are proposals and may overlap each other freely.
        var published = await store.ListPublishedAllocationsAsync(
            ctx.OrgId, plan.BranchId, version.VersionId, ct);
        var clash = published.FirstOrDefault(a => a.WorkcellId == request.WorkcellId
            && a.StartUtc < end && start < a.EndUtc);
        if (clash is not null)
            return Result<SchedulingPlanView>.Fail(Errors.Conflict(
                $"Overlaps {clash.WorkcellName} allocation {clash.TaskId} ({clash.StartUtc:O}–{clash.EndUtc:O}) in another plan."));
        var deps = snapshot.Dependencies.Where(d => d.TaskId == allocation.TaskId).Select(d => d.DependsOnTaskId).ToList();
        foreach (var dep in deps)
        {
            var pred = allocations.FirstOrDefault(a => a.TaskId == dep);
            if (pred is not null && pred.EndUtc > start)
                return Result<SchedulingPlanView>.Fail(Errors.Conflict(
                    "The new start is before a predecessor allocation finishes."));
        }

        allocation.WorkcellId = resource.WorkcellId;
        allocation.WorkcellName = resource.Name;
        allocation.StartUtc = start;
        allocation.EndUtc = end;
        allocation.IsManual = true;
        allocation.Locked = request.Lock;
        allocation.ManualReason = request.Reason.Trim()[..Math.Min(500, request.Reason.Trim().Length)];
        // Single atomic commit: the allocation mutation and the audit row land
        // together. A split SaveChanges could commit the move and then lose the
        // trail if the second write failed.
        await store.UpdateVersionAsync(version, ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "scheduling.allocation.moved", "schedule-version", version.VersionId.ToString(), "success",
            detail: $"task={allocation.TaskId};cell={resource.Name};locked={allocation.Locked}", ct: ct);
        await store.SaveChangesAsync(ct);
        return Result<SchedulingPlanView>.Ok(await ViewAsync(plan, ct));
    }

    public async Task<Result<SchedulingPlanView>> LockAsync(
        MembershipContext ctx, Guid planId, Guid allocationId, bool locked,
        string? expectedRowVersion = null, CancellationToken ct = default)
    {
        if (!ctx.Has("scheduling.manage")) return Result<SchedulingPlanView>.Fail(Errors.Forbidden());
        var plan = await store.GetPlanAsync(ctx.OrgId, planId, ct);
        if (plan is null) return Result<SchedulingPlanView>.Fail(Errors.NotFound("plan", planId.ToString()));
        if (Enterprise.BranchScope.IsScoped(ctx) && plan.BranchId != ctx.BranchId)
            return Result<SchedulingPlanView>.Fail(Errors.NotFound("plan", planId.ToString()));
        var version = await store.GetCurrentVersionAsync(plan, ct);
        if (version is null || version.Status != "Draft")
            return Result<SchedulingPlanView>.Fail(Errors.Conflict("Allocations can only change on a draft version."));
        var allocations = await store.ListAllocationsAsync(ctx.OrgId, version.VersionId, ct);
        var allocation = allocations.FirstOrDefault(a => a.AllocationId == allocationId);
        if (allocation is null) return Result<SchedulingPlanView>.Fail(Errors.NotFound("allocation", allocationId.ToString()));
        if (!RowVersionCodec.Matches(expectedRowVersion, allocation.RowVersion))
            return Result<SchedulingPlanView>.Fail(Errors.Conflict(
                "This allocation changed in another session; reload before saving."));
        allocation.Locked = locked;
        allocation.IsManual = true;
        await store.SaveChangesAsync(ct);
        return Result<SchedulingPlanView>.Ok(await ViewAsync(plan, ct));
    }

    public async Task<Result<SchedulingPlanView>> SubmitAsync(
        MembershipContext ctx, Guid planId, string? expectedRowVersion = null, CancellationToken ct = default)
    {
        if (!ctx.Has("scheduling.manage")) return Result<SchedulingPlanView>.Fail(Errors.Forbidden());
        var plan = await store.GetPlanAsync(ctx.OrgId, planId, ct);
        if (plan is null) return Result<SchedulingPlanView>.Fail(Errors.NotFound("plan", planId.ToString()));
        if (Enterprise.BranchScope.IsScoped(ctx) && plan.BranchId != ctx.BranchId)
            return Result<SchedulingPlanView>.Fail(Errors.NotFound("plan", planId.ToString()));
        var version = await store.GetCurrentVersionAsync(plan, ct);
        if (version is null) return Result<SchedulingPlanView>.Fail(Errors.NotFound("version", planId.ToString()));
        if (version.Status != "Draft")
            return Result<SchedulingPlanView>.Fail(Errors.Conflict("Only a draft can be submitted."));
        if (!RowVersionCodec.Matches(expectedRowVersion, version.RowVersion))
            return Result<SchedulingPlanView>.Fail(Errors.Conflict(
                "This schedule changed in another session; reload before saving."));
        if (version.ScheduledCount == 0)
            return Result<SchedulingPlanView>.Fail(Errors.Validation("The plan has no scheduled operations."));
        var validation = await ValidatePlanAsync(ctx, plan, version, ct);
        if (validation.IsFailure) return Result<SchedulingPlanView>.Fail(validation.Error);
        version.Status = "InReview";
        version.SubmittedAtUtc = clock.UtcNow;
        plan.Status = "InReview";
        plan.UpdatedAtUtc = clock.UtcNow;
        await store.SaveChangesAsync(ct);
        return Result<SchedulingPlanView>.Ok(await ViewAsync(plan, ct));
    }

    public async Task<Result<SchedulingPlanView>> DecideAsync(
        MembershipContext ctx, Guid planId, SchedulingDecisionInput input, CancellationToken ct = default)
    {
        if (!ctx.Has("scheduling.approve")) return Result<SchedulingPlanView>.Fail(Errors.Forbidden());
        var plan = await store.GetPlanAsync(ctx.OrgId, planId, ct);
        if (plan is null) return Result<SchedulingPlanView>.Fail(Errors.NotFound("plan", planId.ToString()));
        if (Enterprise.BranchScope.IsScoped(ctx) && plan.BranchId != ctx.BranchId)
            return Result<SchedulingPlanView>.Fail(Errors.NotFound("plan", planId.ToString()));
        var version = await store.GetCurrentVersionAsync(plan, ct);
        if (version is null || version.Status != "InReview")
            return Result<SchedulingPlanView>.Fail(Errors.Conflict("Only a version in review can be decided."));
        var decision = (input.Decision ?? string.Empty).Trim();
        if (decision is not ("Approve" or "Reject"))
            return Result<SchedulingPlanView>.Fail(Errors.Validation("Decision must be Approve or Reject."));
        if (decision == "Reject" && string.IsNullOrWhiteSpace(input.Note))
            return Result<SchedulingPlanView>.Fail(Errors.Validation("A rejection note is required."));
        if (!RowVersionCodec.Matches(input.ExpectedRowVersion, version.RowVersion))
            return Result<SchedulingPlanView>.Fail(Errors.Conflict(
                "This schedule changed in another session; reload before saving."));
        version.Status = decision == "Approve" ? "Approved" : "Draft";
        version.DecidedByMembershipId = ctx.MembershipId;
        version.DecidedAtUtc = clock.UtcNow;
        plan.Status = decision == "Approve" ? "Approved" : "Draft";
        plan.UpdatedAtUtc = clock.UtcNow;
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "scheduling.review-decided", "schedule-plan", plan.PlanId.ToString(), "success",
            detail: $"v{version.VersionNumber};{decision}", ct: ct);
        await store.SaveChangesAsync(ct);
        return Result<SchedulingPlanView>.Ok(await ViewAsync(plan, ct));
    }

    public async Task<Result<SchedulingPlanView>> PublishAsync(
        MembershipContext ctx, Guid planId, string? expectedRowVersion = null, CancellationToken ct = default)
    {
        if (!ctx.Has("scheduling.publish")) return Result<SchedulingPlanView>.Fail(Errors.Forbidden());
        var plan = await store.GetPlanAsync(ctx.OrgId, planId, ct);
        if (plan is null) return Result<SchedulingPlanView>.Fail(Errors.NotFound("plan", planId.ToString()));
        if (Enterprise.BranchScope.IsScoped(ctx) && plan.BranchId != ctx.BranchId)
            return Result<SchedulingPlanView>.Fail(Errors.NotFound("plan", planId.ToString()));
        var version = await store.GetCurrentVersionAsync(plan, ct);
        if (version is null || version.Status != "Approved")
            return Result<SchedulingPlanView>.Fail(Errors.Conflict("Only an approved version can be published."));
        if (!RowVersionCodec.Matches(expectedRowVersion, version.RowVersion))
            return Result<SchedulingPlanView>.Fail(Errors.Conflict(
                "This schedule changed in another session; reload before saving."));

        // Shared gate with Submit, re-run against live source state: stale
        // tasks, fresh holds, overlaps, broken precedence, horizon drift and
        // cross-plan double-booking all fail closed with itemized conflicts.
        var validation = await ValidatePlanAsync(ctx, plan, version, ct);
        if (validation.IsFailure) return Result<SchedulingPlanView>.Fail(validation.Error);

        var versions = await store.ListVersionsAsync(ctx.OrgId, planId, ct);
        foreach (var previous in versions.Where(v => v.Status == "Published"))
        {
            previous.Status = "Superseded";
            await store.UpdateVersionAsync(previous, ct);
        }
        version.Status = "Published";
        version.PublishedAtUtc = clock.UtcNow;
        plan.Status = "Published";
        plan.CurrentVersionId = version.VersionId;
        plan.UpdatedAtUtc = clock.UtcNow;
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "scheduling.published", "schedule-plan", plan.PlanId.ToString(), "success",
            detail: $"v{version.VersionNumber}", ct: ct);
        await store.SaveChangesAsync(ct);
        return Result<SchedulingPlanView>.Ok(await ViewAsync(plan, ct));
    }

    public async Task<Result<SchedulingScenarioResult>> ScenarioAsync(
        MembershipContext ctx, Guid planId, SchedulingScenarioRequest request, CancellationToken ct = default)
    {
        if (!ctx.Has("scheduling.read")) return Result<SchedulingScenarioResult>.Fail(Errors.Forbidden());
        var plan = await store.GetPlanAsync(ctx.OrgId, planId, ct);
        if (plan is null) return Result<SchedulingScenarioResult>.Fail(Errors.NotFound("plan", planId.ToString()));
        if (Enterprise.BranchScope.IsScoped(ctx) && plan.BranchId != ctx.BranchId)
            return Result<SchedulingScenarioResult>.Fail(Errors.NotFound("plan", planId.ToString()));
        var version = await store.GetCurrentVersionAsync(plan, ct);
        if (version is null) return Result<SchedulingScenarioResult>.Fail(Errors.NotFound("version", planId.ToString()));
        var excluded = (request.ExcludeWorkcellIds ?? []).ToHashSet();
        var assumption = Math.Clamp(request.AssumptionMinutes ?? version.AssumptionMinutes, 5, 1440);
        var snapshot = await store.GetSnapshotAsync(ctx.OrgId, plan.BranchId, clock.UtcNow, ct);
        var resources = snapshot.Resources.Where(r => !excluded.Contains(r.WorkcellId)).ToList();
        var outcome = SchedulingEngine.Plan(new SchedulingInput(
            clock.UtcNow, snapshot.Tasks, resources, snapshot.Dependencies,
            snapshot.BlockedCodes, [], assumption, CalendarOf(version)));
        return Result<SchedulingScenarioResult>.Ok(new SchedulingScenarioResult(
            string.IsNullOrWhiteSpace(request.Name) ? "Scenario" : request.Name.Trim()[..Math.Min(80, request.Name.Trim().Length)],
            outcome.Status, outcome.Allocations.Count, outcome.Unscheduled.Count,
            outcome.TardinessMinutes, outcome.MakespanMinutes, outcome.Warnings,
            outcome.Unscheduled.Select(u => new SchedulingUnscheduledView(
                u.TaskId, u.CaseId, u.CaseNumber, u.Title, u.Code, u.Detail, null)).ToList(),
            version.TardinessMinutes, version.UnscheduledCount));
    }

    public async Task<Result<List<SchedulingVarianceRow>>> VarianceAsync(
        MembershipContext ctx, Guid planId, CancellationToken ct = default)
    {
        if (!ctx.Has("scheduling.read")) return Result<List<SchedulingVarianceRow>>.Fail(Errors.Forbidden());
        var plan = await store.GetPlanAsync(ctx.OrgId, planId, ct);
        if (plan is null) return Result<List<SchedulingVarianceRow>>.Fail(Errors.NotFound("plan", planId.ToString()));
        if (Enterprise.BranchScope.IsScoped(ctx) && plan.BranchId != ctx.BranchId)
            return Result<List<SchedulingVarianceRow>>.Fail(Errors.NotFound("plan", planId.ToString()));
        var version = await store.GetCurrentVersionAsync(plan, ct);
        if (version is null) return Result<List<SchedulingVarianceRow>>.Fail(Errors.NotFound("version", planId.ToString()));
        var snapshot = await store.GetSnapshotAsync(ctx.OrgId, plan.BranchId, clock.UtcNow, ct);
        var allocations = await store.ListAllocationsAsync(ctx.OrgId, version.VersionId, ct);
        var rows = allocations.Select(a =>
        {
            snapshot.Actuals.TryGetValue(a.TaskId, out var actual);
            var hasActual = snapshot.Actuals.ContainsKey(a.TaskId);
            var startDev = hasActual ? (int?)Math.Round((actual.StartUtc - a.StartUtc).TotalMinutes) : null;
            var endDev = hasActual ? (int?)Math.Round((actual.EndUtc - a.EndUtc).TotalMinutes) : null;
            var info = snapshot.TaskInfo.GetValueOrDefault(a.TaskId);
            return new SchedulingVarianceRow(
                a.TaskId, a.CaseId, info.CaseNumber ?? a.CaseId.ToString(), info.Title ?? "",
                a.StartUtc.ToString("O"), a.EndUtc.ToString("O"),
                hasActual ? actual.StartUtc.ToString("O") : null,
                hasActual ? actual.EndUtc.ToString("O") : null,
                a.WorkcellName, null, startDev, endDev,
                hasActual ? "actual-recorded" : "not-started");
        }).ToList();
        return Result<List<SchedulingVarianceRow>>.Ok(rows);
    }

    /// <summary>Shared Submit/Publish gate, re-run against live source state.
    /// Stale tasks, fresh holds, same-plan overlaps, broken precedence,
    /// horizon drift and cross-plan published double-booking fail closed with
    /// an itemized 409 conflict.</summary>
    private async Task<Result> ValidatePlanAsync(
        MembershipContext ctx, SchedulePlan plan, ScheduleVersion version, CancellationToken ct)
    {
        var issues = new List<string>();
        var now = clock.UtcNow;
        var horizonEnd = now.AddDays(version.HorizonDays);
        var snapshot = await store.GetSnapshotAsync(ctx.OrgId, plan.BranchId, now, ct);
        var allocations = await store.ListAllocationsAsync(ctx.OrgId, version.VersionId, ct);

        var currentIds = snapshot.Tasks.Select(t => t.TaskId).ToHashSet();
        foreach (var stale in allocations.Where(a => !currentIds.Contains(a.TaskId)).Take(5))
            issues.Add($"Task {stale.TaskId} is no longer eligible (completed, cancelled or reassigned). Re-optimize before continuing.");
        foreach (var held in allocations.Where(a => snapshot.BlockedCodes.ContainsKey(a.TaskId)).Take(5))
            issues.Add($"Task {held.TaskId} is under {snapshot.BlockedCodes[held.TaskId]}; resolve the hold before continuing.");

        foreach (var cell in allocations.GroupBy(a => a.WorkcellId))
        {
            var ordered = cell.OrderBy(a => a.StartUtc).ToList();
            for (var i = 1; i < ordered.Count; i++)
                if (ordered[i].StartUtc < ordered[i - 1].EndUtc)
                    issues.Add($"Allocations for tasks {ordered[i - 1].TaskId} and {ordered[i].TaskId} overlap on {ordered[i - 1].WorkcellName} ({ordered[i].StartUtc:O}–{ordered[i - 1].EndUtc:O}).");
        }

        var ends = allocations.ToDictionary(a => a.TaskId, a => a.EndUtc);
        var starts = allocations.ToDictionary(a => a.TaskId, a => a.StartUtc);
        foreach (var dep in snapshot.Dependencies
                     .Where(d => starts.ContainsKey(d.TaskId) && ends.ContainsKey(d.DependsOnTaskId)))
            if (ends[dep.DependsOnTaskId] > starts[dep.TaskId])
                issues.Add($"Task {dep.TaskId} starts before predecessor {dep.DependsOnTaskId} finishes.");

        foreach (var late in allocations.Where(a => a.EndUtc > horizonEnd).Take(5))
            issues.Add($"Allocation for task {late.TaskId} ends beyond the {version.HorizonDays}-day planning horizon.");

        var published = await store.ListPublishedAllocationsAsync(ctx.OrgId, plan.BranchId, version.VersionId, ct);
        foreach (var allocation in allocations)
            foreach (var clash in published
                         .Where(p => p.WorkcellId == allocation.WorkcellId
                             && p.StartUtc < allocation.EndUtc && allocation.StartUtc < p.EndUtc).Take(3))
                issues.Add($"Allocation for task {allocation.TaskId} overlaps published allocation for task {clash.TaskId} ({clash.WorkcellName} {clash.StartUtc:O}–{clash.EndUtc:O}).");

        if (issues.Count == 0) return Result.Ok();
        const int max = 8;
        var detail = issues.Count > max
            ? string.Join(" ", issues.Take(max)) + $" (+{issues.Count - max} more)"
            : string.Join(" ", issues);
        return Result.Fail(Errors.Conflict("Schedule validation failed: " + detail));
    }

    private async Task<SchedulingPlanView> ViewAsync(SchedulePlan plan, CancellationToken ct)
    {
        var version = await store.GetCurrentVersionAsync(plan, ct);
        var allocations = version is null
            ? []
            : await store.ListAllocationsAsync(plan.OrgId, version.VersionId, ct);
        var snapshot = await store.GetSnapshotAsync(plan.OrgId, plan.BranchId, clock.UtcNow, ct);
        var outcome = version is null ? null : JsonSerializer.Deserialize<StoredOutcome>(version.ResultJson, Json);
        var views = allocations.Select(a =>
        {
            var info = snapshot.TaskInfo.GetValueOrDefault(a.TaskId);
            // Due/late unify on end-of-day UTC — the same instant the snapshot
            // builds (store) and the engine plans against. No grace buffer.
            DateTimeOffset? dueAt = null;
            if (info.DueDate is { } dueStr && DateOnly.TryParse(dueStr, out var dueDate))
                dueAt = new DateTimeOffset(dueDate.ToDateTime(TimeOnly.MaxValue), TimeSpan.Zero);
            var lateness = dueAt.HasValue && a.EndUtc > dueAt.Value
                ? (int)Math.Ceiling((a.EndUtc - dueAt.Value).TotalMinutes)
                : 0;
            return new SchedulingAllocationView(
                a.AllocationId, a.TaskId, a.CaseId, info.CaseNumber ?? a.CaseId.ToString(),
                info.Title ?? "", info.Status ?? "Unknown", a.WorkcellId.ToString(), a.WorkcellName,
                a.StartUtc.ToString("O"), a.EndUtc.ToString("O"), a.Minutes, a.Locked, a.IsManual,
                a.DurationSource, lateness);
        }).ToList();
        var unscheduled = outcome?.Unscheduled.Select(u => new SchedulingUnscheduledView(
            u.TaskId, u.CaseId, u.CaseNumber, u.TaskTitle, u.Code, u.Detail, u.DueDate)).ToList() ?? [];
        return new SchedulingPlanView(
            plan.PlanId, plan.Name, plan.Status, plan.BranchId, plan.CurrentVersionId,
            plan.CreatedAtUtc.ToString("O"), plan.UpdatedAtUtc.ToString("O"),
            Convert.ToBase64String(plan.RowVersion),
            version is null ? null : new SchedulingVersionView(
                version.VersionId, version.VersionNumber, version.Status, version.AssumptionMinutes,
                version.WindowStartMinute, version.WindowEndMinute, version.Workdays, version.HorizonDays,
                version.SolverStatus, version.AlgorithmVersion, version.ScheduledCount,
                version.UnscheduledCount, version.TardinessMinutes, version.MakespanMinutes,
                version.Notes, version.CreatedAtUtc.ToString("O"),
                version.PublishedAtUtc?.ToString("O"), Convert.ToBase64String(version.RowVersion)),
            views, unscheduled, outcome?.Warnings ?? [],
            "live-source-tables", "on-request");
    }

    private static SchedulingCalendar CalendarOf(ScheduleVersion version) => new(
        version.Workdays.Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(int.Parse).ToArray(),
        version.WindowStartMinute, version.WindowEndMinute, version.HorizonDays);

    private static void ApplyOutcome(
        ScheduleVersion version, SchedulingOutcome outcome,
        IReadOnlyDictionary<Guid, (string CaseNumber, string Title, string Status, string? DueDate)> info)
    {
        version.SolverStatus = outcome.Status;
        version.AlgorithmVersion = outcome.AlgorithmVersion;
        version.ScheduledCount = outcome.Allocations.Count;
        version.UnscheduledCount = outcome.Unscheduled.Count;
        version.TardinessMinutes = outcome.TardinessMinutes;
        version.MakespanMinutes = outcome.MakespanMinutes;
        var stored = new StoredOutcome(
            outcome.Unscheduled.Select(u => new StoredUnscheduled(
                u.TaskId, u.CaseId, u.CaseNumber, u.Title, u.Code, u.Detail,
                info.GetValueOrDefault(u.TaskId).DueDate)).ToList(),
            outcome.Warnings);
        version.ResultJson = JsonSerializer.Serialize(stored, Json);
    }
}
