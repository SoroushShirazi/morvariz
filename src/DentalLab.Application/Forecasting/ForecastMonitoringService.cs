// MP25: read-only monitoring. Volume/mix changes are observed measured values;
// there is no invented drift threshold, alert, retraining trigger or rollback.

using DentalLab.Application.Forecasting.Ports;
using DentalLab.Application.Identity;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;
using DentalLab.Domain.Forecasting;

namespace DentalLab.Application.Forecasting;

public sealed class ForecastMonitoringService(
    IForecastDataStore data,
    IForecastStore store,
    IClock clock)
{
    private const int WindowDays = 28;
    private const int RunScanCap = 50;

    public async Task<Result<ForecastMonitoring>> GetAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.read")) return Result<ForecastMonitoring>.Fail(Errors.Forbidden());
        var now = clock.UtcNow;
        var recentStart = now.AddDays(-WindowDays);
        var priorStart = now.AddDays(-WindowDays * 2);
        var raw = await data.LoadAsync(ctx.OrgId, priorStart, ct);

        var completedOps = raw.Operations
            .Where(o => o.Status == ProductionOperationStatus.Done && o.CompletedAtUtc.HasValue)
            .ToList();
        var submitted = raw.Cases.Where(c => c.SubmittedAtUtc.HasValue).ToList();
        var completedCases = raw.Cases.Where(c =>
            c.Status == CaseStatus.Completed && c.DecidedAtUtc.HasValue).ToList();
        var completedTasks = raw.Tasks.Where(t =>
            t.Status == ProductionTaskStatus.Completed && t.CompletedAtUtc.HasValue).ToList();

        static int CountBetween(IEnumerable<DateTimeOffset> events, DateTimeOffset from, DateTimeOffset to) =>
            events.Count(e => e >= from && e < to);

        var signals = new List<MonitoringSignal>
        {
            Signal("completed_operations", completedOps.Select(o => o.CompletedAtUtc!.Value),
                recentStart, priorStart, now, "operations", "forecastMonitorVolumeChange"),
            Signal("submitted_cases", submitted.Select(c => c.SubmittedAtUtc!.Value),
                recentStart, priorStart, now, "cases", "forecastMonitorDemandChange"),
            Signal("completed_cases", completedCases.Select(c => c.DecidedAtUtc!.Value),
                recentStart, priorStart, now, "cases", "forecastMonitorCompletedCasesChange"),
            ShareSignal("rework_share", completedTasks,
                t => t.Kind == ProductionTaskKind.Rework, recentStart, priorStart, now),
            ShareSignal("equipment_linked_operations", completedOps,
                o => o.EquipmentId.HasValue, recentStart, priorStart, now),
        };

        var runs = await store.ListRunsAsync(ctx.OrgId, null, null, null, 200, ct);
        var individualRuns = runs
            .Where(r => r.TargetKey == ForecastTargets.IndividualRemaining)
            .Take(RunScanCap).ToList();
        var errors = new List<double>();
        var scanned = 0;
        foreach (var run in individualRuns)
        {
            if (!run.ScopeId.HasValue) continue;
            var task = raw.Tasks.FirstOrDefault(t => t.TaskId == run.ScopeId.Value);
            if (task?.CompletedAtUtc is null || task.CompletedAtUtc.Value < run.AsOfUtc) continue;
            var points = await store.ListPointsAsync(ctx.OrgId, run.RunId, ct);
            var point = points.FirstOrDefault();
            if (point is null) continue;
            var actual = ForecastMath.HoursBetween(run.AsOfUtc, task.CompletedAtUtc.Value);
            errors.Add(Math.Abs(actual - point.PointValue));
            scanned++;
        }

        var latest = await store.ListRunsAsync(ctx.OrgId,
            ForecastTargets.CompletedOperations, null, null, 1, ct);
        ForecastErrorMetrics? metrics = null;
        if (latest.Count > 0)
            metrics = ForecastJson.DeserializeMetrics(latest[0].MetricsJson);

        var limitations = new List<string>
        {
            "forecastBaselineOnly", "forecastNoMlModel", "forecastNoCalibration",
            "forecastNoDriftThreshold", "forecastNoAutoRetraining",
            "forecastMonitorNoAlerts",
        };
        if (errors.Count == 0) limitations.Add("forecastNoReconciledOutcomes");
        if (metrics is null) limitations.Add("forecastNoStoredEvaluation");
        if (individualRuns.Count >= RunScanCap) limitations.Add("forecastMonitorRunCap");

        var median = errors.Count == 0 ? (double?)null
            : Math.Round(ForecastMath.Median(errors.Select(e => (double)e).ToList()), 2);
        return Result<ForecastMonitoring>.Ok(new ForecastMonitoring(
            now, runs.Count == 0 ? "NO_PREDICTIONS_YET" : "ACTIVE_OBSERVATION",
            ForecastModelCatalog.ModelKey, ForecastModelCatalog.ModelVersion,
            runs.Count, individualRuns.Count, scanned,
            errors.Count == 0 ? null : Math.Round(errors.Average(), 2), median,
            metrics?.IntervalCoverage, metrics?.Mae, metrics?.BaselineMae,
            metrics?.CandidateMae, metrics?.TestDays, signals, limitations));
    }

    private static MonitoringSignal Signal(
        string key, IEnumerable<DateTimeOffset> events, DateTimeOffset recentStart,
        DateTimeOffset priorStart, DateTimeOffset now, string unit, string noteKey)
    {
        var list = events.ToList();
        var recent = list.Count(e => e >= recentStart && e < now);
        var prior = list.Count(e => e >= priorStart && e < recentStart);
        return new MonitoringSignal(key, recent, prior,
            prior == 0 ? null : Math.Round((double)(recent - prior) / prior, 3),
            unit, noteKey);
    }

    private static MonitoringSignal ShareSignal<T>(
        string key, IEnumerable<T> rows, Func<T, bool> predicate,
        DateTimeOffset recentStart, DateTimeOffset priorStart, DateTimeOffset now)
    {
        var list = rows.ToList();
        double? Recent(IEnumerable<T> items)
        {
            var segment = items.ToList();
            return segment.Count == 0 ? null
                : Math.Round((double)segment.Count(predicate) / segment.Count, 3);
        }
        var recentRows = list.Where(r => Timestamp(r) is { } at && at >= recentStart && at < now);
        var priorRows = list.Where(r => Timestamp(r) is { } at && at >= priorStart && at < recentStart);
        var recent = Recent(recentRows);
        var prior = Recent(priorRows);
        return new MonitoringSignal(key, recent, prior,
            recent.HasValue && prior is > 0
                ? Math.Round((recent.Value - prior.Value) / prior.Value, 3) : null,
            "share", "forecastMonitorMixChange");
    }

    private static DateTimeOffset? Timestamp<T>(T row) => row switch
    {
        ProductionTask task => task.CompletedAtUtc,
        ProductionOperation operation => operation.CompletedAtUtc,
        _ => null,
    };
}
