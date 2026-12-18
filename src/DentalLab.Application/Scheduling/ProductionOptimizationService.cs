// Module 05: advanced production optimization runs, simulation/what-if
// scenarios, proposal review/publication and validated manual adjustments.
// The optimizer is a deterministic heuristic; proposals never alter task
// execution state or inventory and publication is human-approved and audited.

using System.Text.Json;
using DentalLab.Application.Audit;
using DentalLab.Application.Cases;
using DentalLab.Application.Common;
using DentalLab.Application.Enterprise;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Notifications;
using DentalLab.Application.Queue;
using DentalLab.Application.Scheduling.Ports;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;
using DentalLab.Domain.Scheduling;

namespace DentalLab.Application.Scheduling;

public sealed class ProductionOptimizationService(
    IProductionOptimizationStore store,
    ISchedulingStore legacy,
    ProductionPlanningSnapshotBuilder snapshots,
    IJobQueue jobs,
    ProductionService production,
    ProductionOptimizationNotifier notifier,
    IAuditWriter audit,
    IOrganizationStore orgs,
    IClock clock)
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private sealed record LegacyStoredUnscheduled(
        Guid TaskId, Guid CaseId, string CaseNumber, string TaskTitle, string Code, string Detail, string? DueDate);

    private sealed record LegacyStoredOutcome(
        IReadOnlyList<LegacyStoredUnscheduled> Unscheduled, IReadOnlyList<string> Warnings);

    // -----------------------------------------------------------------------
    // Runs (list / get / request / cancel)
    // -----------------------------------------------------------------------

    public async Task<Result<IReadOnlyList<OptimizationRunView>>> ListRunsAsync(
        MembershipContext ctx, Guid? branchId, int take = 50, CancellationToken ct = default)
    {
        if (!ctx.Has("scheduling.read")) return Result<IReadOnlyList<OptimizationRunView>>.Fail(Errors.Forbidden());
        var filter = BranchScope.ResolveBranchFilter(ctx, branchId, out var effective);
        if (filter is not null) return Result<IReadOnlyList<OptimizationRunView>>.Fail(filter);
        var rows = await store.ListRunsAsync(ctx.OrgId, effective, take, ct);
        var views = new List<OptimizationRunView>();
        foreach (var run in rows) views.Add(await ToRunViewAsync(run, ct));
        return Result<IReadOnlyList<OptimizationRunView>>.Ok(views);
    }

    public async Task<Result<OptimizationRunView>> GetRunAsync(
        MembershipContext ctx, Guid runId, CancellationToken ct = default)
    {
        if (!ctx.Has("scheduling.read")) return Result<OptimizationRunView>.Fail(Errors.Forbidden());
        var run = await store.GetRunAsync(ctx.OrgId, runId, ct);
        if (run is null || !BranchScope.CanAccess(ctx, run.BranchId))
            return Result<OptimizationRunView>.Fail(Errors.NotFound("optimization-run", runId.ToString()));
        return Result<OptimizationRunView>.Ok(await ToRunViewAsync(run, ct));
    }

    public async Task<Result<OptimizationRunResultView>> GetRunResultAsync(
        MembershipContext ctx, Guid runId, CancellationToken ct = default)
    {
        if (!ctx.Has("scheduling.read")) return Result<OptimizationRunResultView>.Fail(Errors.Forbidden());
        var run = await store.GetRunAsync(ctx.OrgId, runId, ct);
        if (run is null || !BranchScope.CanAccess(ctx, run.BranchId))
            return Result<OptimizationRunResultView>.Fail(Errors.NotFound("optimization-run", runId.ToString()));
        return Result<OptimizationRunResultView>.Ok(await ToResultViewAsync(run, ct));
    }

    public async Task<Result<OptimizationRunView>> CreateRunAsync(
        MembershipContext ctx, OptimizationRunRequest request, CancellationToken ct = default)
    {
        if (!ctx.Has("scheduling.manage")) return Result<OptimizationRunView>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable is not null) return Result<OptimizationRunView>.Fail(writable);
        var filter = BranchScope.ResolveBranchFilter(ctx, request.BranchId, out var branchId);
        if (filter is not null) return Result<OptimizationRunView>.Fail(filter);
        if (branchId.HasValue)
        {
            var branch = await orgs.GetBranchAsync(branchId.Value, ct);
            if (branch is null || branch.OrgId != ctx.OrgId)
                return Result<OptimizationRunView>.Fail(Errors.NotFound("branch", branchId.Value.ToString()));
        }
        if (request.PreserveLockedFromActive == true)
            return Result<OptimizationRunView>.Fail(Errors.Validation(
                "Locked-allocation preservation is not supported by this heuristic optimizer; adjust locks on the proposal instead."));
        var idempotencyKey = string.IsNullOrWhiteSpace(request.IdempotencyKey)
            ? null : request.IdempotencyKey.Trim();
        if (idempotencyKey is { Length: > 100 })
            return Result<OptimizationRunView>.Fail(Errors.Validation("IdempotencyKey is limited to 100 characters."));
        if (idempotencyKey is not null)
        {
            var existing = await store.FindRunByIdempotencyKeyAsync(ctx.OrgId, idempotencyKey, ct);
            if (existing is not null)
            {
                if (!BranchScope.CanAccess(ctx, existing.BranchId))
                    return Result<OptimizationRunView>.Fail(Errors.NotFound("optimization-run", existing.RunId.ToString()));
                return Result<OptimizationRunView>.Ok(await ToRunViewAsync(existing, ct));
            }
        }

        var now = clock.UtcNow;
        var horizonDays = request.HorizonDays ?? 7;
        if (horizonDays is < 1 or > ProductionOptimizationEngine.MaxHorizonDays)
            return Result<OptimizationRunView>.Fail(Errors.Validation(
                $"HorizonDays must be 1-{ProductionOptimizationEngine.MaxHorizonDays}."));
        var horizonStart = request.HorizonStartUtc ?? DefaultHorizonStart(now);
        if (horizonStart < now.AddMinutes(-1))
            return Result<OptimizationRunView>.Fail(Errors.Validation("Horizon start cannot be in the past."));
        var horizonEnd = horizonStart.AddDays(horizonDays);
        var defaultDuration = request.DefaultDurationMinutes ?? 60;
        if (defaultDuration is < 5 or > 1440)
            return Result<OptimizationRunView>.Fail(Errors.Validation("DefaultDurationMinutes must be 5-1440."));
        var policy = string.IsNullOrWhiteSpace(request.PriorityPolicy)
            ? OptimizationPolicies.DueDateFirst : request.PriorityPolicy.Trim();
        if (!OptimizationPolicies.IsKnown(policy))
            return Result<OptimizationRunView>.Fail(Errors.Validation(
                "PriorityPolicy must be DueDateFirst, PriorityFirst or Balanced."));
        var weights = MergeWeights(request.Weights);
        var input = await snapshots.BuildAsync(ctx.OrgId, branchId, horizonStart, horizonEnd, horizonDays,
            policy, defaultDuration, weights, ct);
        var issues = ProductionOptimizationEngine.ValidateInput(input);
        if (issues.Count > 0)
            return Result<OptimizationRunView>.Fail(Errors.Validation(string.Join(" ", issues)));

        var run = new OptimizationRun
        {
            RunId = Guid.NewGuid(), OrgId = ctx.OrgId, BranchId = branchId,
            Status = OptimizationRunStatuses.Queued,
            AlgorithmName = ProductionOptimizationEngine.AlgorithmName,
            AlgorithmVersion = ProductionOptimizationEngine.AlgorithmVersion,
            PriorityPolicy = policy, DefaultDurationMinutes = defaultDuration,
            HorizonDays = horizonDays, HorizonStartUtc = horizonStart, HorizonEndUtc = horizonEnd,
            InputHash = ProductionPlanningSnapshotBuilder.ComputeHash(input),
            InputJson = ProductionPlanningSnapshotBuilder.Serialize(input),
            ConstraintsJson = JsonSerializer.Serialize(PlanningHardConstraints.All, Json),
            WeightsJson = JsonSerializer.Serialize(weights, Json),
            IdempotencyKey = idempotencyKey, RequestedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = now
        };
        await store.AddRunAsync(run, ct);
        var enqueued = await jobs.EnqueueAsync(new JobRequest(
            ProductionOptimizationJobTypes.Run,
            JsonSerializer.Serialize(new ProductionOptimizationJobPayload(run.RunId), Json),
            ctx.OrgId, $"production-optimization-run:{run.RunId:N}", Priority: 40, CommitImmediately: false), ct);
        if (enqueued.IsFailure) return Result<OptimizationRunView>.Fail(enqueued.Error!);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "production.optimization.requested", "optimization-run", run.RunId.ToString(), "success",
            detail: $"tasks={input.Tasks.Count};horizon={horizonDays}d;policy={policy};hash={run.InputHash[..12]}", ct: ct);
        try { await store.SaveChangesAsync(ct); }
        catch (UniqueIndexConflictException)
        {
            if (idempotencyKey is not null)
            {
                var existing = await store.FindRunByIdempotencyKeyAsync(ctx.OrgId, idempotencyKey, ct);
                if (existing is not null && BranchScope.CanAccess(ctx, existing.BranchId))
                    return Result<OptimizationRunView>.Ok(await ToRunViewAsync(existing, ct));
            }
            return Result<OptimizationRunView>.Fail(Errors.Conflict("The optimization run conflicted with a concurrent request; retry."));
        }
        catch (ConcurrencyConflictException)
        { return Result<OptimizationRunView>.Fail(Errors.Conflict("The optimization run changed concurrently; retry.")); }
        return Result<OptimizationRunView>.Ok(await ToRunViewAsync(run, ct));
    }

    public async Task<Result<OptimizationRunView>> CancelRunAsync(
        MembershipContext ctx, Guid runId, CancellationToken ct = default)
    {
        if (!ctx.Has("scheduling.manage")) return Result<OptimizationRunView>.Fail(Errors.Forbidden());
        var run = await store.GetRunAsync(ctx.OrgId, runId, ct);
        if (run is null || !BranchScope.CanAccess(ctx, run.BranchId))
            return Result<OptimizationRunView>.Fail(Errors.NotFound("optimization-run", runId.ToString()));
        if (run.Status is OptimizationRunStatuses.Proposed or OptimizationRunStatuses.UnderReview
            or OptimizationRunStatuses.Approved)
            return Result<OptimizationRunView>.Fail(Errors.Conflict(
                "A completed proposal cannot be cancelled; reject or supersede it through review instead."));
        if (run.Status is not (OptimizationRunStatuses.Queued or OptimizationRunStatuses.Running))
            return Result<OptimizationRunView>.Fail(Errors.Conflict(
                $"Only queued or running optimization runs can be cancelled (current: {run.Status})."));
        var now = clock.UtcNow;
        run.CancelRequested = true;
        run.Status = OptimizationRunStatuses.Cancelled;
        run.CompletedAtUtc ??= now;
        run.ErrorCode = "cancelled";
        run.ErrorMessage = "Optimization run was cancelled before publication.";
        await store.UpdateRunAsync(run, ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "production.optimization.cancelled", "optimization-run", run.RunId.ToString(), "success", ct: ct);
        try { await store.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<OptimizationRunView>.Fail(Errors.Conflict("The optimization run changed concurrently; refresh and retry.")); }
        return Result<OptimizationRunView>.Ok(await ToRunViewAsync(run, ct));
    }

    // -----------------------------------------------------------------------
    // Proposal review lifecycle
    // -----------------------------------------------------------------------

    public async Task<Result<OptimizationRunView>> SubmitAsync(
        MembershipContext ctx, Guid runId, string? expectedRowVersion = null, CancellationToken ct = default)
    {
        if (!ctx.Has("scheduling.manage")) return Result<OptimizationRunView>.Fail(Errors.Forbidden());
        var loaded = await LoadVisibleRunAsync(ctx, runId, ct);
        if (loaded.IsFailure) return Result<OptimizationRunView>.Fail(loaded.Error!);
        var run = loaded.Value;
        if (run.Status != OptimizationRunStatuses.Proposed)
            return Result<OptimizationRunView>.Fail(Errors.Conflict(
                $"Only a proposed optimization run can be submitted for review (current: {run.Status})."));
        if (!RowVersionCodec.Matches(expectedRowVersion, run.RowVersion))
            return Result<OptimizationRunView>.Fail(Errors.Conflict(
                "This proposal changed in another session; reload before submitting."));
        var proposal = await LoadProposalAsync(run, ct);
        if (proposal.Error is not null) return Result<OptimizationRunView>.Fail(proposal.Error);
        var result = TryParseResult(run.ResultJson);
        if (result is null || result.Allocations.Count == 0)
            return Result<OptimizationRunView>.Fail(Errors.Conflict("The proposal has no scheduled allocations to review."));
        var now = clock.UtcNow;
        run.Status = OptimizationRunStatuses.UnderReview;
        await store.UpdateRunAsync(run, ct);
        proposal.Plan!.Status = "InReview";
        proposal.Plan.UpdatedAtUtc = now;
        proposal.Version!.Status = "InReview";
        proposal.Version.SubmittedAtUtc = now;
        await legacy.UpdatePlanAsync(proposal.Plan, ct);
        await legacy.UpdateVersionAsync(proposal.Version, ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "production.optimization.submitted", "optimization-run", run.RunId.ToString(), "success",
            detail: $"scheduled={result.Allocations.Count};unscheduled={result.Unscheduled.Count}", ct: ct);
        try { await store.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<OptimizationRunView>.Fail(Errors.Conflict("The proposal changed concurrently; refresh and retry.")); }
        await notifier.NotifyPermissionAsync(ctx.OrgId, "scheduling.approve",
            NotificationEvents.ProductionScheduleSubmitted, run.RunId, ctx.MembershipId,
            $"submitted:{run.Status}", ct);
        return Result<OptimizationRunView>.Ok(await ToRunViewAsync(run, ct));
    }

    public async Task<Result<OptimizationRunView>> ApproveAsync(
        MembershipContext ctx, Guid runId, OptimizationDecisionRequest request, CancellationToken ct = default)
    {
        if (!ctx.Has("scheduling.approve")) return Result<OptimizationRunView>.Fail(Errors.Forbidden());
        return await DecideAsync(ctx, runId, request, approve: true, ct);
    }

    public async Task<Result<OptimizationRunView>> RejectAsync(
        MembershipContext ctx, Guid runId, OptimizationDecisionRequest request, CancellationToken ct = default)
    {
        if (!ctx.Has("scheduling.approve")) return Result<OptimizationRunView>.Fail(Errors.Forbidden());
        return await DecideAsync(ctx, runId, request, approve: false, ct);
    }

    private async Task<Result<OptimizationRunView>> DecideAsync(
        MembershipContext ctx, Guid runId, OptimizationDecisionRequest request, bool approve, CancellationToken ct)
    {
        var loaded = await LoadVisibleRunAsync(ctx, runId, ct);
        if (loaded.IsFailure) return Result<OptimizationRunView>.Fail(loaded.Error!);
        var run = loaded.Value;
        if (run.Status != OptimizationRunStatuses.UnderReview)
            return Result<OptimizationRunView>.Fail(Errors.Conflict(
                $"Only a proposal under review can be decided (current: {run.Status})."));
        if (!RowVersionCodec.Matches(request.ExpectedRowVersion, run.RowVersion))
            return Result<OptimizationRunView>.Fail(Errors.Conflict(
                "This proposal changed in another session; reload before deciding."));
        var note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        if (note is { Length: > 1000 })
            return Result<OptimizationRunView>.Fail(Errors.Validation("Decision note is limited to 1000 characters."));
        if (!approve && string.IsNullOrWhiteSpace(note))
            return Result<OptimizationRunView>.Fail(Errors.Validation("A rejection reason is required."));
        var proposal = await LoadProposalAsync(run, ct);
        if (proposal.Error is not null) return Result<OptimizationRunView>.Fail(proposal.Error);
        var now = clock.UtcNow;
        run.Status = approve ? OptimizationRunStatuses.Approved : OptimizationRunStatuses.Rejected;
        run.DecidedByMembershipId = ctx.MembershipId;
        run.DecidedAtUtc = now;
        run.DecisionNote = note;
        await store.UpdateRunAsync(run, ct);
        proposal.Plan!.Status = approve ? "Approved" : "Rejected";
        proposal.Plan.UpdatedAtUtc = now;
        proposal.Version!.Status = approve ? "Approved" : "Rejected";
        proposal.Version.DecidedByMembershipId = ctx.MembershipId;
        proposal.Version.DecidedAtUtc = now;
        await legacy.UpdatePlanAsync(proposal.Plan, ct);
        await legacy.UpdateVersionAsync(proposal.Version, ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            approve ? "production.optimization.approved" : "production.optimization.rejected",
            "optimization-run", run.RunId.ToString(), "success",
            detail: note, reason: note, ct: ct);
        try { await store.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<OptimizationRunView>.Fail(Errors.Conflict("The proposal changed concurrently; refresh and retry.")); }
        var requesterUserId = await notifier.UserIdForMembershipAsync(ctx.OrgId, run.RequestedByMembershipId, ct);
        await notifier.NotifyUsersAsync(ctx.OrgId, requesterUserId is { } uid ? [uid] : [],
            approve ? NotificationEvents.ProductionScheduleApproved : NotificationEvents.ProductionScheduleRejected,
            run.RunId, ctx.MembershipId, $"decided:{run.Status}", ct);
        return Result<OptimizationRunView>.Ok(await ToRunViewAsync(run, ct));
    }

    public async Task<Result<OptimizationRunView>> PublishAsync(
        MembershipContext ctx, Guid runId, string? expectedRowVersion = null, CancellationToken ct = default)
    {
        if (!ctx.Has("scheduling.publish")) return Result<OptimizationRunView>.Fail(Errors.Forbidden());
        var loaded = await LoadVisibleRunAsync(ctx, runId, ct);
        if (loaded.IsFailure) return Result<OptimizationRunView>.Fail(loaded.Error!);
        var run = loaded.Value;
        if (run.Status != OptimizationRunStatuses.Approved)
            return Result<OptimizationRunView>.Fail(Errors.Conflict(
                $"Only an approved proposal can be published (current: {run.Status})."));
        if (run.ProposalPlanId is null || run.ProposalVersionId is null)
            return Result<OptimizationRunView>.Fail(Errors.Conflict("The proposal mirror is missing; re-run optimization."));
        if (!RowVersionCodec.Matches(expectedRowVersion, run.RowVersion))
            return Result<OptimizationRunView>.Fail(Errors.Conflict(
                "This proposal changed in another session; reload before publishing."));
        var proposal = await LoadProposalAsync(run, ct);
        if (proposal.Error is not null) return Result<OptimizationRunView>.Fail(proposal.Error);
        var plan = proposal.Plan!;
        var version = proposal.Version!;
        var result = TryParseResult(run.ResultJson);
        if (result is null)
            return Result<OptimizationRunView>.Fail(Errors.Conflict("The optimization result is missing; re-run optimization."));

        var now = clock.UtcNow;
        var weights = ParseJson<OptimizationWeights>(run.WeightsJson) ?? OptimizationWeights.Default;
        var live = await snapshots.BuildAsync(run.OrgId, run.BranchId, run.HorizonStartUtc, run.HorizonEndUtc,
            run.HorizonDays, run.PriorityPolicy, run.DefaultDurationMinutes, weights, ct);
        var liveHash = ProductionPlanningSnapshotBuilder.ComputeHash(live);
        if (!string.Equals(liveHash, run.InputHash, StringComparison.Ordinal))
        {
            await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
                "production.optimization.publish-rejected", "optimization-run", run.RunId.ToString(),
                "denied", detail: "Stale planning inputs detected; stored hash does not match live snapshot.",
                ct: ct);
            await SafeSaveAsync(ct);
            return Result<OptimizationRunView>.Fail(Errors.Conflict(
                "Planning inputs changed since this proposal was generated; regenerate and review a new optimization run.",
                "proposal.stale"));
        }

        var issues = new List<string>();
        foreach (var allocation in result.Allocations)
        {
            var placement = ProductionOptimizationEngine.ValidateAllocationPlacement(
                live, result.Allocations, allocation, now);
            foreach (var issue in placement)
                issues.Add($"Task '{allocation.TaskTitle}': {issue}");
        }

        // Previous active module-05 schedules in the same branch scope are
        // superseded atomically by this publication; every other published
        // schedule (legacy or other scope) must not overlap.
        var previousActive = (await store.ListPublishedRunsAsync(run.OrgId, run.BranchId, ct))
            .Where(r => r.BranchId == run.BranchId && r.RunId != run.RunId).ToList();
        var supersededVersionIds = previousActive
            .Where(r => r.ProposalVersionId.HasValue).Select(r => r.ProposalVersionId!.Value).ToList();
        var otherPublished = await store.ListPublishedAllocationsExcludingAsync(
            run.OrgId, run.BranchId, supersededVersionIds, ct);
        foreach (var allocation in result.Allocations)
        {
            foreach (var clash in otherPublished.Where(p => p.WorkcellId == allocation.WorkcellId
                         && p.StartUtc < allocation.EndUtc && allocation.StartUtc < p.EndUtc).Take(2))
            {
                issues.Add(
                    $"Allocation for task '{allocation.TaskTitle}' overlaps published allocation {clash.AllocationId} on '{clash.WorkcellName}' ({clash.StartUtc:O}-{clash.EndUtc:O}).");
            }
        }
        if (issues.Count > 0)
        {
            var detail = string.Join(" ", issues.Take(8))
                + (issues.Count > 8 ? $" (+{issues.Count - 8} more)" : "");
            await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
                "production.optimization.publish-rejected", "optimization-run", run.RunId.ToString(),
                "denied", detail: detail, ct: ct);
            await SafeSaveAsync(ct);
            return Result<OptimizationRunView>.Fail(Errors.Conflict(
                "Schedule publication validation failed: " + detail, "proposal.invalid"));
        }

        // Activation row serializes concurrent publication per org/branch scope.
        try
        {
            var branchKey = run.BranchId ?? Guid.Empty;
        var activation = await store.GetActivationAsync(ctx.OrgId, branchKey, ct);
        var activationIsNew = activation is null;
        if (activation is null)
        {
            activation = new ProductionScheduleActivation
            {
                OrgId = ctx.OrgId, BranchKey = branchKey, BranchId = run.BranchId
            };
            await store.AddActivationAsync(activation, ct);
        }
        activation.ActiveRunId = run.RunId;
        activation.ActivePlanId = plan.PlanId;
        activation.ActiveVersionId = version.VersionId;
        activation.PublishedAtUtc = now;
        activation.UpdatedAtUtc = now;
        if (!activationIsNew) await store.UpdateActivationAsync(activation, ct);

        foreach (var previous in previousActive)
        {
            previous.Status = OptimizationRunStatuses.Superseded;
            previous.SupersededByRunId = run.RunId;
            await store.UpdateRunAsync(previous, ct);
            if (previous.ProposalPlanId is { } prevPlanId)
            {
                var prevPlan = await legacy.GetPlanAsync(ctx.OrgId, prevPlanId, ct);
                if (prevPlan is not null)
                {
                    prevPlan.Status = "Superseded";
                    prevPlan.UpdatedAtUtc = now;
                    await legacy.UpdatePlanAsync(prevPlan, ct);
                }
            }
            if (previous.ProposalVersionId is { } prevVersionId)
            {
                var prevVersion = await legacy.GetVersionAsync(ctx.OrgId, prevVersionId, ct);
                if (prevVersion is not null)
                {
                    prevVersion.Status = "Superseded";
                    await legacy.UpdateVersionAsync(prevVersion, ct);
                }
            }
            await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
                "production.schedule.superseded", "optimization-run", previous.RunId.ToString(), "success",
                detail: $"supersededBy={run.RunId}", ct: ct);
        }

        run.Status = OptimizationRunStatuses.Published;
        run.PublishedAtUtc = now;
        run.PublishedByMembershipId = ctx.MembershipId;
        await store.UpdateRunAsync(run, ct);
        plan.Status = "Published";
        plan.CurrentVersionId = version.VersionId;
        plan.UpdatedAtUtc = now;
        version.Status = "Published";
        version.PublishedAtUtc = now;
        await legacy.UpdatePlanAsync(plan, ct);
        await legacy.UpdateVersionAsync(version, ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "production.optimization.published", "optimization-run", run.RunId.ToString(), "success",
            detail: $"plan={plan.PlanId};version={version.VersionId};scheduled={result.Allocations.Count};superseded={previousActive.Count}",
            ct: ct);
        try { await store.SaveChangesAsync(ct); }
        catch (UniqueIndexConflictException)
        {
            return Result<OptimizationRunView>.Fail(Errors.Conflict(
                "Another schedule publication completed concurrently; reload and review the active schedule.",
                "production.publish-conflict"));
        }
            catch (ConcurrencyConflictException)
            {
                return Result<OptimizationRunView>.Fail(Errors.Conflict(
                    "Another schedule publication or change completed concurrently; reload and retry.",
                    "production.publish-conflict"));
            }
        }
        catch (UniqueIndexConflictException)
        {
            return Result<OptimizationRunView>.Fail(Errors.Conflict(
                "Another schedule publication completed concurrently; reload and review the active schedule.",
                "production.publish-conflict"));
        }
        catch (ConcurrencyConflictException)
        {
            return Result<OptimizationRunView>.Fail(Errors.Conflict(
                "Another schedule publication or change completed concurrently; reload and retry.",
                "production.publish-conflict"));
        }

        var publishedRequester = await notifier.UserIdForMembershipAsync(ctx.OrgId, run.RequestedByMembershipId, ct);
        await notifier.NotifyUsersAsync(ctx.OrgId, publishedRequester is { } puid ? [puid] : [],
            NotificationEvents.ProductionSchedulePublished, run.RunId, ctx.MembershipId,
            $"published:{run.RunId:N}", ct);
        foreach (var previous in previousActive)
        {
            var prevRequester = await notifier.UserIdForMembershipAsync(ctx.OrgId, previous.RequestedByMembershipId, ct);
            await notifier.NotifyUsersAsync(ctx.OrgId, prevRequester is { } prid ? [prid] : [],
                NotificationEvents.ProductionScheduleSuperseded, previous.RunId, ctx.MembershipId,
                $"supersededBy:{run.RunId:N}", ct);
        }
        return Result<OptimizationRunView>.Ok(await ToRunViewAsync(run, ct));
    }

    // -----------------------------------------------------------------------
    // Schedule review / execution state overlay
    // -----------------------------------------------------------------------

    public async Task<Result<ScheduleDetailView>> GetScheduleAsync(
        MembershipContext ctx, Guid runId, CancellationToken ct = default)
    {
        if (!ctx.Has("scheduling.read")) return Result<ScheduleDetailView>.Fail(Errors.Forbidden());
        var loaded = await LoadVisibleRunAsync(ctx, runId, ct);
        if (loaded.IsFailure) return Result<ScheduleDetailView>.Fail(loaded.Error!);
        var run = loaded.Value;
        var runView = await ToRunViewAsync(run, ct);
        var result = TryParseResult(run.ResultJson);
        var states = new List<ScheduleExecutionStateView>();
        if (result is not null && result.Allocations.Count > 0)
        {
            var input = TryParseInput(run.InputJson);
            var names = input?.Technicians.ToDictionary(t => t.MembershipId, t => t.DisplayName)
                ?? new Dictionary<Guid, string>();
            var rows = await store.GetTaskStatesAsync(ctx.OrgId, result.Allocations.Select(a => a.TaskId).ToList(), ct);
            var byTask = rows.ToDictionary(r => r.TaskId);
            var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
            foreach (var allocation in result.Allocations)
            {
                byTask.TryGetValue(allocation.TaskId, out var state);
                var status = state?.Status ?? "Unknown";
                var overdue = state?.DueDate is { } due && due < today
                    && status is "Open" or "InProgress" or "Blocked";
                states.Add(new ScheduleExecutionStateView(
                    allocation.TaskId, status, state?.StatusNote,
                    state?.AssignedMembershipId,
                    state?.AssignedMembershipId is { } aid && names.TryGetValue(aid, out var name) ? name : null,
                    state?.StartedAtUtc, state?.CompletedAtUtc, overdue));
            }
        }
        var prior = (await store.ListPublishedAndSupersededRunsAsync(ctx.OrgId, run.BranchId, 20, ct))
            .Where(r => r.BranchId == run.BranchId && r.RunId != run.RunId)
            .Select(r => r).ToList();
        var priorViews = new List<OptimizationRunView>();
        foreach (var p in prior) priorViews.Add(await ToRunViewAsync(p, ct));
        var activation = await store.GetActivationAsync(ctx.OrgId, run.BranchId ?? Guid.Empty, ct);
        var isActive = run.Status == OptimizationRunStatuses.Published
            && activation?.ActiveRunId == run.RunId;
        return Result<ScheduleDetailView>.Ok(new ScheduleDetailView(
            runView, result, isActive, states, priorViews));
    }

    // -----------------------------------------------------------------------
    // Manual adjustments (validated against the same hard constraints)
    // -----------------------------------------------------------------------

    public async Task<Result<ScheduleDetailView>> MoveAllocationAsync(
        MembershipContext ctx, Guid runId, Guid taskId, ProposalAllocationMoveRequest request,
        CancellationToken ct = default)
    {
        if (!ctx.Has("scheduling.manage")) return Result<ScheduleDetailView>.Fail(Errors.Forbidden());
        var reason = (request.Reason ?? string.Empty).Trim();
        if (reason.Length is < 3 or > 500)
            return Result<ScheduleDetailView>.Fail(Errors.Validation("A manual move reason is required (3-500 characters)."));
        if (request.WorkcellId == Guid.Empty)
            return Result<ScheduleDetailView>.Fail(Errors.Validation("WorkcellId is required."));
        var loaded = await LoadEditableProposalAsync(ctx, runId, ct);
        if (loaded.Error is not null) return Result<ScheduleDetailView>.Fail(loaded.Error);
        var run = loaded.Run!;
        var input = loaded.Input!;
        var result = loaded.Result!;
        var existing = result.Allocations.FirstOrDefault(a => a.TaskId == taskId);
        if (existing is null)
            return Result<ScheduleDetailView>.Fail(Errors.NotFound("proposal-allocation", taskId.ToString()));
        if (!RowVersionCodec.Matches(request.ExpectedRowVersion, run.RowVersion))
            return Result<ScheduleDetailView>.Fail(Errors.Conflict(
                "This proposal changed in another session; reload before adjusting."));
        var cell = input.Workcells.FirstOrDefault(w => w.WorkcellId == request.WorkcellId && w.IsActive);
        if (cell is null)
            return Result<ScheduleDetailView>.Fail(Errors.Validation(
                "Choose an active workcell from the proposal snapshot."));

        Guid? techId = request.ClearTechnician ? null : request.TechnicianMembershipId ?? existing.TechnicianMembershipId;
        var tech = techId is { } tid ? input.Technicians.FirstOrDefault(t => t.MembershipId == tid) : null;
        if (techId.HasValue && (tech is null || !tech.IsActive))
            return Result<ScheduleDetailView>.Fail(Errors.Validation("Choose an active technician from the proposal snapshot."));
        Guid? eqId = request.ClearEquipment ? null : request.EquipmentId ?? existing.EquipmentId;
        var eq = eqId is { } eid ? input.Equipment.FirstOrDefault(e => e.EquipmentId == eid) : null;
        if (eqId.HasValue && eq is null)
            return Result<ScheduleDetailView>.Fail(Errors.Validation("Choose equipment from the proposal snapshot."));

        var candidate = existing with
        {
            WorkcellId = cell.WorkcellId,
            WorkcellName = cell.Name,
            StartUtc = request.StartUtc,
            EndUtc = request.StartUtc.AddMinutes(existing.Minutes),
            TechnicianMembershipId = techId,
            TechnicianName = tech?.DisplayName,
            EquipmentId = eqId,
            EquipmentName = eq?.Name,
            Locked = request.Lock ?? existing.Locked,
            IsManual = true,
            ManualReason = reason
        };
        var updated = result.Allocations.Select(a => a.TaskId == taskId ? candidate : a).ToList();
        var issues = ProductionOptimizationEngine.ValidateAllocationPlacement(input, updated, candidate, clock.UtcNow);
        if (issues.Count > 0)
        {
            await AuditManualAsync(ctx, run.RunId, "production.proposal.manual-move-rejected",
                $"task={taskId};requested={JsonSerializer.Serialize(new { cell = cell.Name, startUtc = candidate.StartUtc.ToString("O"), endUtc = candidate.EndUtc.ToString("O"), technician = candidate.TechnicianName, equipment = candidate.EquipmentName })}",
                reason, "denied", ct);
            await SafeSaveAsync(ct);
            return Result<ScheduleDetailView>.Fail(Errors.Conflict(
                "Manual move rejected: " + string.Join(" ", issues.Take(5)), "proposal.manual-conflict"));
        }
        var applyError = await ApplyManualAdjustmentAsync(ctx, run, input, result, updated, existing, candidate,
            "production.proposal.manual-moved", reason, ct);
        if (applyError is not null) return Result<ScheduleDetailView>.Fail(applyError);
        return await GetScheduleAsync(ctx, run.RunId, ct);
    }

    public async Task<Result<ScheduleDetailView>> ReassignAllocationAsync(
        MembershipContext ctx, Guid runId, Guid taskId, ProposalAllocationReassignRequest request,
        CancellationToken ct = default)
    {
        if (!ctx.Has("scheduling.manage")) return Result<ScheduleDetailView>.Fail(Errors.Forbidden());
        var reason = (request.Reason ?? string.Empty).Trim();
        if (reason.Length is < 3 or > 500)
            return Result<ScheduleDetailView>.Fail(Errors.Validation("A reassignment reason is required (3-500 characters)."));
        var loaded = await LoadEditableProposalAsync(ctx, runId, ct);
        if (loaded.Error is not null) return Result<ScheduleDetailView>.Fail(loaded.Error);
        var run = loaded.Run!;
        var input = loaded.Input!;
        var result = loaded.Result!;
        var existing = result.Allocations.FirstOrDefault(a => a.TaskId == taskId);
        if (existing is null)
            return Result<ScheduleDetailView>.Fail(Errors.NotFound("proposal-allocation", taskId.ToString()));
        if (!RowVersionCodec.Matches(request.ExpectedRowVersion, run.RowVersion))
            return Result<ScheduleDetailView>.Fail(Errors.Conflict(
                "This proposal changed in another session; reload before adjusting."));
        Guid? techId = request.ClearTechnician ? null : request.TechnicianMembershipId;
        if (!request.ClearTechnician && !techId.HasValue)
            return Result<ScheduleDetailView>.Fail(Errors.Validation("TechnicianMembershipId is required unless clearing."));
        var tech = techId is { } tid ? input.Technicians.FirstOrDefault(t => t.MembershipId == tid) : null;
        if (techId.HasValue && (tech is null || !tech.IsActive))
            return Result<ScheduleDetailView>.Fail(Errors.Validation("Choose an active technician from the proposal snapshot."));
        var candidate = existing with
        {
            TechnicianMembershipId = techId,
            TechnicianName = tech?.DisplayName,
            IsManual = true,
            ManualReason = reason
        };
        var updated = result.Allocations.Select(a => a.TaskId == taskId ? candidate : a).ToList();
        var issues = ProductionOptimizationEngine.ValidateAllocationPlacement(input, updated, candidate, clock.UtcNow);
        if (issues.Count > 0)
        {
            await AuditManualAsync(ctx, run.RunId, "production.proposal.manual-reassign-rejected",
                $"task={taskId};requestedTechnician={tech?.DisplayName ?? "cleared"};requestedMembership={techId}",
                reason, "denied", ct);
            await SafeSaveAsync(ct);
            return Result<ScheduleDetailView>.Fail(Errors.Conflict(
                "Manual reassignment rejected: " + string.Join(" ", issues.Take(5)), "proposal.manual-conflict"));
        }
        var applyError = await ApplyManualAdjustmentAsync(ctx, run, input, result, updated, existing, candidate,
            "production.proposal.manual-reassigned", reason, ct);
        if (applyError is not null) return Result<ScheduleDetailView>.Fail(applyError);
        return await GetScheduleAsync(ctx, run.RunId, ct);
    }

    private async Task<Error?> ApplyManualAdjustmentAsync(
        MembershipContext ctx, OptimizationRun run, ProductionOptimizationInput input,
        OptimizationResult result, IReadOnlyList<OptimizationAllocationView> updated,
        OptimizationAllocationView before, OptimizationAllocationView after, string action, string reason,
        CancellationToken ct)
    {
        var now = clock.UtcNow;
        var newResult = ProductionOptimizationEngine.Recalculate(input, result, updated);
        run.ResultJson = JsonSerializer.Serialize(newResult, Json);
        await store.UpdateRunAsync(run, ct);
        if (run.ProposalVersionId is { } versionId)
        {
            var version = await legacy.GetVersionAsync(ctx.OrgId, versionId, ct);
            if (version is not null)
            {
                version.ScheduledCount = newResult.Allocations.Count;
                version.UnscheduledCount = newResult.Unscheduled.Count;
                version.TardinessMinutes = Math.Max(0, newResult.Metrics.TotalLatenessMinutes);
                version.MakespanMinutes = newResult.Metrics.MakespanMinutes;
                version.SolverStatus = newResult.Status;
                version.ResultJson = SerializeLegacyOutcome(newResult, input);
                await legacy.UpdateVersionAsync(version, ct);
                var allocations = await legacy.ListAllocationsAsync(ctx.OrgId, versionId, ct);
                var mirror = allocations.FirstOrDefault(a => a.TaskId == after.TaskId);
                if (mirror is not null)
                {
                    mirror.WorkcellId = after.WorkcellId;
                    mirror.WorkcellName = after.WorkcellName;
                    mirror.StartUtc = after.StartUtc;
                    mirror.EndUtc = after.EndUtc;
                    mirror.Minutes = after.Minutes;
                    mirror.Locked = after.Locked;
                    mirror.IsManual = true;
                    mirror.ManualReason = reason.Length > 500 ? reason[..500] : reason;
                }
            }
        }
        var detail = $"task={after.TaskId};by={ctx.MembershipId};at={now:O};"
            + $"before={JsonSerializer.Serialize(new { workcell = before.WorkcellName, startUtc = before.StartUtc.ToString("O"), endUtc = before.EndUtc.ToString("O"), technician = before.TechnicianName, equipment = before.EquipmentName })};"
            + $"after={JsonSerializer.Serialize(new { workcell = after.WorkcellName, startUtc = after.StartUtc.ToString("O"), endUtc = after.EndUtc.ToString("O"), technician = after.TechnicianName, equipment = after.EquipmentName })}";
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), action,
            "optimization-run", run.RunId.ToString(), "success", detail: detail, reason: reason, ct: ct);
        try { await store.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Errors.Conflict("This proposal changed concurrently; reload and retry."); }
        return null;
    }

    private async Task AuditManualAsync(
        MembershipContext ctx, Guid runId, string action, string detail, string reason, string outcome,
        CancellationToken ct)
    {
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), action,
            "optimization-run", runId.ToString(), outcome, detail: detail, reason: reason, ct: ct);
    }

    /// <summary>Planning workspace hold delegates to the owning production domain.</summary>
    public async Task<Result<TaskDetails>> HoldTaskAsync(
        MembershipContext ctx, Guid taskId, ProposalHoldRequest request, CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.update")) return Result<TaskDetails>.Fail(Errors.Forbidden());
        var reason = (request.Reason ?? string.Empty).Trim();
        if (reason.Length is < 1 or > 2000)
            return Result<TaskDetails>.Fail(Errors.Validation("A hold reason is required (1-2000 characters)."));
        var result = await production.BlockTaskAsync(ctx, taskId, reason, ct);
        if (result.IsFailure) return result;
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "production.planning.task-held", "task", taskId.ToString(), "success",
            detail: $"delegated=task-blocked;case={result.Value.CaseId}", reason: reason, ct: ct);
        try { await store.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { }
        return result;
    }

    private async Task<Result> SafeSaveAsync(CancellationToken ct)
    {
        try { await store.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { }
        return Result.Ok();
    }

    private sealed record EditableProposal(
        OptimizationRun? Run, ProductionOptimizationInput? Input, OptimizationResult? Result, Error? Error);

    private async Task<EditableProposal> LoadEditableProposalAsync(
        MembershipContext ctx, Guid runId, CancellationToken ct)
    {
        var loaded = await LoadVisibleRunAsync(ctx, runId, ct);
        if (loaded.IsFailure) return new EditableProposal(null, null, null, loaded.Error!);
        var run = loaded.Value;
        if (run.Status != OptimizationRunStatuses.Proposed)
            return new EditableProposal(null, null, null, Errors.Conflict(
                $"Manual adjustments are only allowed on a proposed schedule (current: {run.Status})."));
        var input = TryParseInput(run.InputJson);
        var result = TryParseResult(run.ResultJson);
        if (input is null || result is null)
            return new EditableProposal(null, null, null, Errors.Conflict(
                "The proposal result or snapshot is missing; re-run optimization."));
        return new EditableProposal(run, input, result, null);
    }

    private async Task<Result<OptimizationRun>> LoadVisibleRunAsync(
        MembershipContext ctx, Guid runId, CancellationToken ct)
    {
        var run = await store.GetRunAsync(ctx.OrgId, runId, ct);
        if (run is null || !BranchScope.CanAccess(ctx, run.BranchId))
            return Result<OptimizationRun>.Fail(Errors.NotFound("optimization-run", runId.ToString()));
        return Result<OptimizationRun>.Ok(run);
    }

    private async Task<(SchedulePlan? Plan, ScheduleVersion? Version, Error? Error)> LoadProposalAsync(
        OptimizationRun run, CancellationToken ct)
    {
        if (run.ProposalPlanId is null || run.ProposalVersionId is null)
            return (null, null, Errors.Conflict("The proposal mirror is missing; re-run optimization."));
        var plan = await legacy.GetPlanAsync(run.OrgId, run.ProposalPlanId.Value, ct);
        var version = await legacy.GetVersionAsync(run.OrgId, run.ProposalVersionId.Value, ct);
        if (plan is null || version is null || version.PlanId != plan.PlanId)
            return (plan, version, Errors.Conflict("The proposal mirror is missing; re-run optimization."));
        return (plan, version, null);
    }

    // -----------------------------------------------------------------------
    // View mapping helpers (also used by executor / planning queries)
    // -----------------------------------------------------------------------

    /// <summary>Default planning starts at the next half-hour boundary so a
    /// proposal does not become in-past while it is being reviewed.</summary>
    public static DateTimeOffset DefaultHorizonStart(DateTimeOffset now)
    {
        var step = TimeSpan.FromMinutes(30).Ticks;
        var utcTicks = now.UtcTicks;
        var rounded = ((utcTicks + step - 1) / step) * step;
        var start = new DateTimeOffset(rounded, TimeSpan.Zero);
        return start <= now ? start.AddMinutes(30) : start;
    }

    public static OptimizationWeights MergeWeights(OptimizationWeightsInput? input)
    {
        var d = OptimizationWeights.Default;
        return new OptimizationWeights(
            input?.Lateness ?? d.Lateness,
            input?.MaxLateness ?? d.MaxLateness,
            input?.CompletionTime ?? d.CompletionTime,
            input?.WorkloadBalance ?? d.WorkloadBalance,
            input?.Disruption ?? d.Disruption);
    }

    public static OptimizationResult? TryParseResult(string? json) => ParseJson<OptimizationResult>(json);

    public static ProductionOptimizationInput? TryParseInput(string? json) =>
        ParseJson<ProductionOptimizationInput>(json);

    public static T? ParseJson<T>(string? json) where T : class
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try { return JsonSerializer.Deserialize<T>(json, Json); }
        catch (JsonException) { return null; }
    }

    public static string SerializeLegacyOutcome(OptimizationResult result, ProductionOptimizationInput input)
    {
        var tasks = input.Tasks.ToDictionary(t => t.TaskId);
        var outcome = new LegacyStoredOutcome(
            result.Unscheduled.Select(u => new LegacyStoredUnscheduled(
                u.TaskId, u.CaseId, u.CaseNumber, u.TaskTitle, u.Code, u.Detail,
                tasks.TryGetValue(u.TaskId, out var task) && task.DueAtUtc is { } due
                    ? DateOnly.FromDateTime(due.UtcDateTime).ToString("yyyy-MM-dd") : null)).ToList(),
            result.Warnings);
        return JsonSerializer.Serialize(outcome, Json);
    }

    private async Task<OptimizationRunView> ToRunViewAsync(OptimizationRun run, CancellationToken ct)
    {
        var result = TryParseResult(run.ResultJson);
        var weights = ParseJson<OptimizationWeights>(run.WeightsJson) ?? OptimizationWeights.Default;
        var constraints = ParseJson<List<string>>(run.ConstraintsJson) ?? [];
        SchedulePlan? plan = null;
        ScheduleVersion? version = null;
        if (run.ProposalPlanId is { } planId) plan = await legacy.GetPlanAsync(run.OrgId, planId, ct);
        if (run.ProposalVersionId is { } versionId) version = await legacy.GetVersionAsync(run.OrgId, versionId, ct);
        return new OptimizationRunView(
            run.RunId, run.OrgId, run.BranchId, run.Status, run.AlgorithmName, run.AlgorithmVersion,
            run.PriorityPolicy, run.DefaultDurationMinutes, run.HorizonDays, run.HorizonStartUtc,
            run.HorizonEndUtc, run.InputHash, weights, constraints,
            run.ProposalPlanId, run.ProposalVersionId, version?.Status, plan?.Status,
            result?.Allocations.Count, result?.Unscheduled.Count, result?.Metrics.LateCount,
            run.ErrorCode, run.ErrorMessage, run.CancelRequested,
            run.CreatedAtUtc, run.StartedAtUtc, run.CompletedAtUtc, run.DurationMs,
            run.DecidedByMembershipId, run.DecidedAtUtc, run.DecisionNote,
            run.PublishedAtUtc, run.PublishedByMembershipId, run.SupersededByRunId,
            Convert.ToBase64String(run.RowVersion));
    }

    private async Task<OptimizationRunResultView> ToResultViewAsync(OptimizationRun run, CancellationToken ct)
    {
        ScheduleVersion? version = null;
        if (run.ProposalVersionId is { } vid) version = await legacy.GetVersionAsync(run.OrgId, vid, ct);
        return new OptimizationRunResultView(
            run.RunId, run.Status, run.ErrorCode, run.ErrorMessage, TryParseResult(run.ResultJson),
            version?.Status, Convert.ToBase64String(run.RowVersion));
    }

    private async Task<Error?> EnsureWritableAsync(Guid orgId, CancellationToken ct)
    {
        var org = await orgs.GetAsync(orgId, ct);
        if (org is null) return Errors.NotFound("organization", orgId.ToString());
        if (org.Status != DentalLab.Domain.Organization.OrgStatus.Active)
            return Errors.Forbidden("This organization is suspended; writes are blocked.");
        return null;
    }
}

/// <summary>Best-effort in-app notifications for proposal lifecycle events.
/// Failures never propagate into the already-committed business action.</summary>
public sealed class ProductionOptimizationNotifier(
    NotificationService notifications, IProductionOptimizationStore store)
{
    public async Task<Guid?> UserIdForMembershipAsync(Guid orgId, Guid membershipId, CancellationToken ct = default) =>
        await store.GetUserIdForMembershipAsync(orgId, membershipId, ct);

    public async Task NotifyPermissionAsync(
        Guid orgId, string permission, string eventType, Guid runId, Guid actorMembershipId,
        string dedupeSuffix, CancellationToken ct = default)
    {
        try
        {
            var userIds = await store.GetMemberUserIdsForPermissionAsync(orgId, permission, CancellationToken.None);
            await NotifyUsersAsync(orgId, userIds, eventType, runId, actorMembershipId, dedupeSuffix, ct);
        }
        catch
        {
            // best-effort by contract
        }
    }

    public async Task NotifyUsersAsync(
        Guid orgId, IEnumerable<Guid> recipientUserIds, string eventType, Guid runId, Guid actorMembershipId,
        string dedupeSuffix, CancellationToken ct = default)
    {
        try
        {
            var actorUserId = await store.GetUserIdForMembershipAsync(orgId, actorMembershipId, CancellationToken.None);
            var recipientIds = recipientUserIds.Where(id => id != Guid.Empty).Distinct().ToList();
            if (recipientIds.Count == 0 && actorUserId is { } aid) recipientIds.Add(aid);
            var created = false;
            foreach (var userId in recipientIds)
            {
                if (actorUserId == userId) continue;
                var dedupe = $"production-opt:{eventType}:{runId:N}:{userId:N}:{dedupeSuffix}";
                var result = await notifications.CreateAsync(orgId, userId, eventType, "production",
                    "optimization-run", runId, null, actorMembershipId, CancellationToken.None, dedupe);
                if (result.IsSuccess) created = true;
            }
            if (created) await store.SaveChangesAsync(CancellationToken.None);
        }
        catch
        {
            // best-effort by contract
        }
    }
}
