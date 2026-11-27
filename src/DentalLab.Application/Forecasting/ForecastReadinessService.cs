// MP25: forecast readiness is measured from persisted events, never assumed.
// It distinguishes insufficient history from unsupported instrumentation.

using DentalLab.Application.Forecasting.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;
using DentalLab.Domain.Forecasting;

namespace DentalLab.Application.Forecasting;

public sealed class ForecastReadinessService(
    IForecastDataStore data,
    IOrganizationStore orgs,
    IClock clock)
{
    public const int HistoryWindowDays = 84;
    public const int LoadWindowDays = 180;
    public const int AggregateSampleFloor = 20;
    public const int AggregateDayFloor = 21;
    public const int IndividualSampleFloor = 10;

    public async Task<Result<IReadOnlyList<ForecastReadiness>>> GetAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        var canProduction = ctx.Has("tasks.read");
        var canDemand = ctx.Has("cases.read");
        if (!canProduction && !canDemand) return Result<IReadOnlyList<ForecastReadiness>>.Fail(Errors.Forbidden());
        var raw = await data.LoadAsync(ctx.OrgId, clock.UtcNow.AddDays(-LoadWindowDays), ct);
        return Result<IReadOnlyList<ForecastReadiness>>.Ok(Build(raw, clock.UtcNow, canProduction, canDemand));
    }

    internal static IReadOnlyList<ForecastReadiness> Build(
        ForecastRawData raw, DateTimeOffset now, bool canProduction, bool canDemand)
    {
        var rows = new List<ForecastReadiness>();
        var completedOps = raw.Operations
            .Where(o => o.Status == ProductionOperationStatus.Done && o.CompletedAtUtc.HasValue)
            .ToList();
        var opMissing = raw.Operations.Count(o =>
            o.Status == ProductionOperationStatus.Done && !o.CompletedAtUtc.HasValue);
        var opInvalid = completedOps.Count(o => o.CompletedAtUtc < o.CreatedAtUtc);
        var submitted = raw.Cases.Where(c => c.SubmittedAtUtc.HasValue).ToList();
        var submittedMissing = raw.Cases.Count(c =>
            c.Status != CaseStatus.Draft && !c.SubmittedAtUtc.HasValue);
        var completedCases = raw.Cases.Where(c =>
            c.Status == CaseStatus.Completed && c.DecidedAtUtc.HasValue).ToList();
        var caseInvalid = completedCases.Count(c => c.DecidedAtUtc < c.CreatedAtUtc);
        var completedTasks = raw.Tasks.Where(t =>
            t.Status == ProductionTaskStatus.Completed && t.CompletedAtUtc.HasValue).ToList();
        var taskMissing = raw.Tasks.Count(t =>
            t.Status == ProductionTaskStatus.Completed && !t.CompletedAtUtc.HasValue);
        var taskInvalid = completedTasks.Count(t => t.CompletedAtUtc < t.CreatedAtUtc);
        var taskDates = completedTasks.Select(t => t.CompletedAtUtc!.Value)
            .OrderBy(v => v).ToList();
        var observationDays = taskDates.Count == 0 ? 0
            : Math.Min(365, (now - taskDates[0]).Days + 1);
        var withDue = completedTasks.Where(t => t.DueDate.HasValue).ToList();
        var active = raw.Tasks.Where(t => t.Status is ProductionTaskStatus.Open
            or ProductionTaskStatus.InProgress or ProductionTaskStatus.Blocked).ToList();
        var workcellOps = WorkcellOperations(raw);

        ForecastReadiness Add(string key, string unit, int sample, int missing, int invalid,
            DateTimeOffset? start, DateTimeOffset? end, string permission)
        {
            var state = sample == 0
                ? ForecastReadinessStates.NotInstrumented
                : sample < AggregateSampleFloor
                    ? ForecastReadinessStates.InsufficientHistory
                    : observationDays < AggregateDayFloor
                        ? ForecastReadinessStates.InsufficientHistory
                        : ForecastReadinessStates.ReadyWithLimitations;
            var explanation = state == ForecastReadinessStates.ReadyWithLimitations
                ? "forecastReadyBaselineOnly"
                : state == ForecastReadinessStates.InsufficientHistory
                    ? "forecastInsufficientHistory"
                    : "forecastNotInstrumented";
            var row = new ForecastReadiness(key, unit, state, explanation,
                Math.Min(observationDays, 365), sample, missing, invalid, start, end, permission);
            rows.Add(row);
            return row;
        }

        if (canProduction)
        {
            Add(ForecastTargets.CompletedOperations, "operations", completedOps.Count,
                opMissing, opInvalid,
                completedOps.Count == 0 ? null : completedOps.Min(o => o.CompletedAtUtc),
                completedOps.Count == 0 ? null : completedOps.Max(o => o.CompletedAtUtc),
                "tasks.read");
            var individualState = completedTasks.Count >= IndividualSampleFloor
                ? ForecastReadinessStates.ReadyWithLimitations
                : ForecastReadinessStates.InsufficientHistory;
            rows.Add(new ForecastReadiness(ForecastTargets.IndividualRemaining, "hours",
                individualState,
                individualState == ForecastReadinessStates.ReadyWithLimitations
                    ? "forecastIndividualBaselineOnly" : "forecastInsufficientIndividualHistory",
                observationDays, completedTasks.Count, taskMissing, taskInvalid,
                taskDates.Count == 0 ? null : taskDates[0],
                taskDates.Count == 0 ? null : taskDates[^1], "tasks.read"));
            var delayState = withDue.Count >= IndividualSampleFloor
                ? ForecastReadinessStates.ReadyWithLimitations
                : active.Any(t => t.DueDate.HasValue)
                    ? ForecastReadinessStates.InsufficientHistory
                    : ForecastReadinessStates.NotSupported;
            rows.Add(new ForecastReadiness(ForecastTargets.DelayRisk, "tasks", delayState,
                delayState == ForecastReadinessStates.ReadyWithLimitations
                    ? "forecastDelayBaselineOnly"
                    : delayState == ForecastReadinessStates.InsufficientHistory
                        ? "forecastInsufficientDueDateHistory" : "forecastNoDueDateTarget",
                observationDays, withDue.Count, 0,
                withDue.Count(t => t.CompletedAtUtc < t.CreatedAtUtc),
                withDue.Count == 0 ? null : withDue.Min(t => t.CompletedAtUtc),
                withDue.Count == 0 ? null : withDue.Max(t => t.CompletedAtUtc),
                "tasks.read + cases.read"));
            var wcState = raw.Workcells.Count == 0
                ? ForecastReadinessStates.NotInstrumented
                : workcellOps.Count < AggregateSampleFloor
                    ? ForecastReadinessStates.InsufficientHistory
                    : ForecastReadinessStates.ReadyWithLimitations;
            var wcStart = workcellOps.Count == 0 ? (DateTimeOffset?)null
                : workcellOps.Min(o => o.CompletedAtUtc!.Value);
            var wcObservation = wcStart is null ? 0 : Math.Min(365, (now - wcStart.Value).Days + 1);
            rows.Add(new ForecastReadiness(ForecastTargets.WorkcellCompletions, "operations",
                wcState,
                wcState == ForecastReadinessStates.ReadyWithLimitations
                    ? "forecastWorkcellBaselineOnly"
                    : wcState == ForecastReadinessStates.InsufficientHistory
                        ? "forecastInsufficientWorkcellHistory" : "forecastWorkcellNotInstrumented",
                wcObservation, workcellOps.Count, 0, 0, wcStart,
                workcellOps.Count == 0 ? null : workcellOps.Max(o => o.CompletedAtUtc),
                "tasks.read"));
            rows.Add(new ForecastReadiness("capacity", "hours",
                ForecastReadinessStates.NotSupported, "forecastCapacityNotConfigured",
                0, 0, 0, 0, null, null, "tasks.read"));
        }

        if (canDemand)
        {
            Add(ForecastTargets.SubmittedCases, "cases", submitted.Count,
                submittedMissing, 0,
                submitted.Count == 0 ? null : submitted.Min(c => c.SubmittedAtUtc),
                submitted.Count == 0 ? null : submitted.Max(c => c.SubmittedAtUtc),
                "cases.read");
            Add(ForecastTargets.CompletedCases, "cases", completedCases.Count,
                0, caseInvalid,
                completedCases.Count == 0 ? null : completedCases.Min(c => c.DecidedAtUtc),
                completedCases.Count == 0 ? null : completedCases.Max(c => c.DecidedAtUtc),
                "cases.read");
        }
        return rows;
    }

    internal static List<ProductionOperation> WorkcellOperations(ForecastRawData raw)
    {
        var equipmentToWorkcell = raw.WorkcellLinks
            .GroupBy(l => l.EquipmentId)
            .ToDictionary(g => g.Key, g => g.Select(l => l.WorkcellId).First());
        return raw.Operations
            .Where(o => o.Status == ProductionOperationStatus.Done && o.CompletedAtUtc.HasValue
                && o.EquipmentId.HasValue && equipmentToWorkcell.ContainsKey(o.EquipmentId.Value))
            .ToList();
    }
}
