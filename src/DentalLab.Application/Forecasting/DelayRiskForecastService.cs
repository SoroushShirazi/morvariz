// MP25: target-based delay analysis only where a due date was explicitly
// recorded. The historical miss rate is a baseline frequency, not a calibrated
// probability. No SLA is inferred.

using DentalLab.Application.Forecasting.Ports;
using DentalLab.Application.Identity;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;
using DentalLab.Domain.Forecasting;

namespace DentalLab.Application.Forecasting;

public sealed class DelayRiskForecastService(
    IForecastDataStore data,
    IClock clock)
{
    public async Task<Result<DelayRiskSummary>> GetAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.read") || !ctx.Has("cases.read"))
            return Result<DelayRiskSummary>.Fail(Errors.Forbidden());
        var now = clock.UtcNow;
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var raw = await data.LoadAsync(ctx.OrgId, now.AddDays(-ForecastReadinessService.LoadWindowDays), ct);
        var cases = raw.Cases.ToDictionary(c => c.CaseId, c => c.CaseNumber);
        var completed = raw.Tasks.Where(t => t.Status == ProductionTaskStatus.Completed
            && t.CompletedAtUtc.HasValue && t.CompletedAtUtc > t.CreatedAtUtc).ToList();
        var activeWithDue = raw.Tasks.Where(t => t.Status is ProductionTaskStatus.Open
            or ProductionTaskStatus.InProgress or ProductionTaskStatus.Blocked)
            .Where(t => t.DueDate.HasValue)
            .OrderBy(t => t.DueDate)
            .Take(200).ToList();

        var rows = new List<DelayRiskRow>();
        foreach (var task in activeWithDue)
        {
            var cohort = completed.Where(t => t.Priority == task.Priority).ToList();
            var durationSamples = cohort.Select(t => ForecastMath.HoursBetween(
                t.CreatedAtUtc, t.CompletedAtUtc!.Value)).Where(h => h >= 0).ToList();
            var dueCohort = cohort.Where(t => t.DueDate.HasValue).ToList();
            var misses = dueCohort.Count(t =>
                DateOnly.FromDateTime(t.CompletedAtUtc!.Value.UtcDateTime) > t.DueDate!.Value);
            var limitations = new List<string>
            {
                "forecastDelayBaselineOnly", "forecastNoCalibratedProbability",
                "forecastSimpleTotalDurationBaseline", "forecastUtcCalendar",
                "forecastNoBusinessCalendar", "forecastNoSla",
            };
            if (task.Status == ProductionTaskStatus.Blocked)
                limitations.Add("forecastBlockedResolutionNotModeled");
            if (durationSamples.Count < ForecastReadinessService.IndividualSampleFloor
                || dueCohort.Count < ForecastReadinessService.IndividualSampleFloor)
            {
                rows.Add(new DelayRiskRow(task.TaskId, task.CaseId,
                    cases.GetValueOrDefault(task.CaseId), task.Title, task.Status.ToString(),
                    task.Priority.ToString(), task.DueDate!.Value,
                    task.DueDate.Value < today, ForecastReadinessStates.InsufficientHistory,
                    null, null, null, dueCohort.Count, misses,
                    dueCohort.Count == 0 ? null : (double)misses / dueCohort.Count,
                    limitations));
                continue;
            }
            var median = ForecastMath.Median(durationSamples);
            var elapsed = ForecastMath.HoursBetween(task.CreatedAtUtc, now);
            var remaining = Math.Max(0, median - elapsed);
            var completedOnDate = DateOnly.FromDateTime(now.AddHours(remaining).UtcDateTime);
            var beyond = task.Status == ProductionTaskStatus.Blocked
                ? (bool?)null : completedOnDate > task.DueDate.Value;
            if (remaining <= 0) limitations.Add("forecastElapsedExceedsHistoricalMedian");
            rows.Add(new DelayRiskRow(task.TaskId, task.CaseId,
                cases.GetValueOrDefault(task.CaseId), task.Title, task.Status.ToString(),
                task.Priority.ToString(), task.DueDate.Value, task.DueDate.Value < today,
                task.Status == ProductionTaskStatus.Blocked
                    ? ForecastReadinessStates.ModelUnavailable
                    : ForecastReadinessStates.ReadyWithLimitations,
                task.Status == ProductionTaskStatus.Blocked ? null : Math.Round(remaining, 2),
                task.Status == ProductionTaskStatus.Blocked ? null : completedOnDate,
                beyond, dueCohort.Count, misses,
                dueCohort.Count == 0 ? null : (double)misses / dueCohort.Count, limitations));
        }

        var evaluated = rows.Count(r => r.RemainingPointHours.HasValue);
        var allDueCompleted = completed.Where(t => t.DueDate.HasValue).ToList();
        var allMisses = allDueCompleted.Count(t =>
            DateOnly.FromDateTime(t.CompletedAtUtc!.Value.UtcDateTime) > t.DueDate!.Value);
        var summary = new DelayRiskSummary(now, rows.Count, evaluated,
            rows.Count(r => r.OverdueNow), rows.Count(r => r.ProjectedBeyondDueDate == true),
            allDueCompleted.Count, allMisses,
            allDueCompleted.Count == 0 ? null : (double)allMisses / allDueCompleted.Count,
            allDueCompleted.Count == 0
                ? ["forecastNoDueDateTarget"]
                : ["forecastDelayBaselineOnly", "forecastNoCalibratedProbability",
                   "forecastNoSla", "forecastUtcCalendar"],
            rows);
        return Result<DelayRiskSummary>.Ok(summary);
    }
}
