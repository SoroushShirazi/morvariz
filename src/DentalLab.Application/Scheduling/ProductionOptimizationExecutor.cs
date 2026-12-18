// Module 05: background execution of optimization runs. The durable job row
// shares the run's unit of work; execution is idempotent and resumable, and
// cancellation is honoured before and after the deterministic heuristic pass.

using System.Text.Json;
using DentalLab.Application.Audit;
using DentalLab.Application.Notifications;
using DentalLab.Application.Scheduling.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Scheduling;

namespace DentalLab.Application.Scheduling;

public static class ProductionOptimizationJobTypes
{
    public const string Run = "production.optimization.run";
}

public sealed record ProductionOptimizationJobPayload(Guid RunId);

public sealed class ProductionOptimizationExecutor(
    IProductionOptimizationStore store,
    ISchedulingStore legacy,
    ProductionOptimizationNotifier notifier,
    IAuditWriter audit,
    IClock clock)
{
    public async Task<Result> ExecuteRunAsync(
        Guid tenantId, Guid runId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty || runId == Guid.Empty)
            return Result.Fail(Errors.Validation("Optimization execution requires a tenant and run id."));
        var run = await store.GetRunAsync(tenantId, runId, ct);
        if (run is null) return Result.Ok();
        if (run.Status is OptimizationRunStatuses.Proposed or OptimizationRunStatuses.UnderReview
            or OptimizationRunStatuses.Approved or OptimizationRunStatuses.Rejected
            or OptimizationRunStatuses.Published or OptimizationRunStatuses.Superseded
            or OptimizationRunStatuses.Failed or OptimizationRunStatuses.Cancelled)
            return Result.Ok();
        var now = clock.UtcNow;
        if (run.CancelRequested)
        {
            run.Status = OptimizationRunStatuses.Cancelled;
            run.CompletedAtUtc ??= now;
            run.ErrorCode = "cancelled";
            run.ErrorMessage = "Optimization run was cancelled before execution.";
            await store.UpdateRunAsync(run, ct);
            await audit.WriteAsync(tenantId, "system", "production-optimization-worker",
                "production.optimization.cancelled", "optimization-run", run.RunId.ToString(), "success",
                detail: "cancelled-before-execution", ct: ct);
            await SafeSaveAsync(ct);
            return Result.Ok();
        }
        run.Status = OptimizationRunStatuses.Running;
        run.StartedAtUtc ??= now;
        await store.UpdateRunAsync(run, ct);
        try { await store.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result.Ok(); }

        var input = ProductionOptimizationService.TryParseInput(run.InputJson);
        OptimizationResult result;
        if (input is null)
        {
            await FailAsync(run, "invalid-input", "The stored optimization snapshot could not be read.", ct);
            return Result.Ok();
        }
        var issues = ProductionOptimizationEngine.ValidateInput(input);
        if (issues.Count > 0)
        {
            await FailAsync(run, "invalid-input",
                string.Join(" ", issues).Length > 900
                    ? string.Join(" ", issues)[..900] : string.Join(" ", issues), ct);
            return Result.Ok();
        }
        try
        {
            result = ProductionOptimizationEngine.Schedule(input, ct);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            await FailAsync(run, "engine-error",
                "The scheduling engine could not complete this run; no proposal was created.", ct);
            return Result.Ok();
        }

        var fresh = await store.ReloadRunAsync(tenantId, runId, ct);
        if (fresh is null) return Result.Ok();
        var completedAt = clock.UtcNow;
        if (fresh.CancelRequested || fresh.Status == OptimizationRunStatuses.Cancelled)
        {
            fresh.Status = OptimizationRunStatuses.Cancelled;
            fresh.CancelRequested = true;
            fresh.CompletedAtUtc ??= completedAt;
            fresh.ErrorCode = "cancelled";
            fresh.ErrorMessage = "Optimization run was cancelled while the heuristic engine was running.";
            fresh.DurationMs = DurationMs(fresh, completedAt);
            await store.UpdateRunAsync(fresh, ct);
            await audit.WriteAsync(tenantId, "system", "production-optimization-worker",
                "production.optimization.cancelled", "optimization-run", fresh.RunId.ToString(), "success",
                detail: $"cancelled-during-execution;durationMs={fresh.DurationMs}", ct: ct);
            await SafeSaveAsync(ct);
            return Result.Ok();
        }
        if (fresh.Status is not (OptimizationRunStatuses.Running or OptimizationRunStatuses.Queued))
            return Result.Ok();

        fresh.ResultJson = JsonSerializer.Serialize(result, ProductionOptimizationService.Json);
        fresh.CompletedAtUtc = completedAt;
        fresh.DurationMs = DurationMs(fresh, completedAt);
        if (result.Allocations.Count == 0)
        {
            fresh.Status = OptimizationRunStatuses.Failed;
            fresh.ErrorCode = input.Tasks.Count == 0 ? "no-tasks" : "infeasible";
            fresh.ErrorMessage = input.Tasks.Count == 0
                ? "No open production tasks were in scope for this optimization run."
                : $"No task could be scheduled within the horizon ({result.Unscheduled.Count} unscheduled). Review the explanations in the result.";
            await store.UpdateRunAsync(fresh, ct);
            await audit.WriteAsync(tenantId, "system", "production-optimization-worker",
                "production.optimization.failed", "optimization-run", fresh.RunId.ToString(), "failure",
                detail: $"code={fresh.ErrorCode};unscheduled={result.Unscheduled.Count}", ct: ct);
            await SafeSaveAsync(ct);
            return Result.Ok();
        }

        if (fresh.ProposalPlanId is null)
        {
            var planId = Guid.NewGuid();
            var versionId = Guid.NewGuid();
            var plan = new SchedulePlan
            {
                PlanId = planId, OrgId = tenantId, BranchId = fresh.BranchId,
                Name = $"Optimization {fresh.RunId.ToString("N")[..8]}",
                Status = "Draft", CurrentVersionId = versionId,
                CreatedByMembershipId = fresh.RequestedByMembershipId,
                CreatedAtUtc = completedAt, UpdatedAtUtc = completedAt
            };
            var version = new ScheduleVersion
            {
                VersionId = versionId, OrgId = tenantId, PlanId = planId, VersionNumber = 1,
                Status = "Draft", AssumptionMinutes = fresh.DefaultDurationMinutes,
                WindowStartMinute = 480, WindowEndMinute = 1020, Workdays = "1,2,3,4,5",
                HorizonDays = fresh.HorizonDays, SolverStatus = result.Status,
                AlgorithmVersion = result.AlgorithmVersion,
                ScheduledCount = result.Allocations.Count,
                UnscheduledCount = result.Unscheduled.Count,
                TardinessMinutes = Math.Max(0, result.Metrics.TotalLatenessMinutes),
                MakespanMinutes = result.Metrics.MakespanMinutes,
                Notes = Truncate($"{result.AlgorithmName} {result.AlgorithmVersion}: deterministic heuristic (not proven optimal).", 1000),
                ResultJson = ProductionOptimizationService.SerializeLegacyOutcome(result, input),
                CreatedByMembershipId = fresh.RequestedByMembershipId, CreatedAtUtc = completedAt
            };
            await legacy.AddPlanAsync(plan, ct);
            await legacy.AddVersionAsync(version, ct);
            var deps = input.Dependencies.GroupBy(d => d.TaskId)
                .ToDictionary(g => g.Key, g => g.Select(x => x.DependsOnTaskId).OrderBy(id => id).ToList());
            foreach (var allocation in result.Allocations)
            {
                Guid? sequencedAfter = deps.TryGetValue(allocation.TaskId, out var preds) && preds.Count > 0
                    ? preds[0] : null;
                await legacy.AddAllocationAsync(new ScheduleAllocation
                {
                    AllocationId = Guid.NewGuid(), OrgId = tenantId, VersionId = versionId,
                    TaskId = allocation.TaskId, CaseId = allocation.CaseId,
                    WorkcellId = allocation.WorkcellId, WorkcellName = allocation.WorkcellName,
                    StartUtc = allocation.StartUtc, EndUtc = allocation.EndUtc,
                    Minutes = allocation.Minutes, SequencedAfterTaskId = sequencedAfter,
                    DurationSource = Truncate(allocation.DurationSource, 40),
                    Locked = allocation.Locked, IsManual = allocation.IsManual,
                    ManualReason = allocation.ManualReason
                }, ct);
            }
            fresh.ProposalPlanId = planId;
            fresh.ProposalVersionId = versionId;
        }

        fresh.Status = OptimizationRunStatuses.Proposed;
        await store.UpdateRunAsync(fresh, ct);
        await audit.WriteAsync(tenantId, "system", "production-optimization-worker",
            "production.optimization.completed", "optimization-run", fresh.RunId.ToString(), "success",
            detail: $"status={result.Status};scheduled={result.Allocations.Count};unscheduled={result.Unscheduled.Count};durationMs={fresh.DurationMs}", ct: ct);
        try { await store.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result.Ok(); }

        var requesterUserId = await notifier.UserIdForMembershipAsync(tenantId, fresh.RequestedByMembershipId, ct);
        await notifier.NotifyUsersAsync(tenantId,
            requesterUserId is { } uid ? [uid] : [],
            NotificationEvents.ProductionScheduleProposed, fresh.RunId, fresh.RequestedByMembershipId,
            $"proposed:{fresh.RunId:N}", ct);
        return Result.Ok();
    }

    private async Task FailAsync(OptimizationRun run, string code, string message, CancellationToken ct)
    {
        var now = clock.UtcNow;
        run.Status = OptimizationRunStatuses.Failed;
        run.CompletedAtUtc = now;
        run.DurationMs = DurationMs(run, now);
        run.ErrorCode = code;
        run.ErrorMessage = Truncate(message, 1000);
        await store.UpdateRunAsync(run, ct);
        await audit.WriteAsync(run.OrgId, "system", "production-optimization-worker",
            "production.optimization.failed", "optimization-run", run.RunId.ToString(), "failure",
            detail: $"code={code}", ct: ct);
        await SafeSaveAsync(ct);
    }

    private async Task SafeSaveAsync(CancellationToken ct)
    {
        try { await store.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { }
    }

    private static long DurationMs(OptimizationRun run, DateTimeOffset completedAt) =>
        (long)Math.Max(0, (completedAt - (run.StartedAtUtc ?? run.CreatedAtUtc)).TotalMilliseconds);

    private static string Truncate(string value, int max) =>
        value.Length <= max ? value : value[..max];
}
