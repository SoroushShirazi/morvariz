// MP25: individual remaining-duration estimation from comparable completed
// cohorts. Blocked work is not given a fabricated resolution estimate, and
// dependencies/equipment/material are not silently treated as modelled.

using DentalLab.Application.Audit;
using DentalLab.Application.Forecasting.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;
using DentalLab.Domain.Forecasting;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Forecasting;

public sealed class IndividualForecastService(
    IForecastDataStore data,
    IForecastStore store,
    IOrganizationStore orgs,
    IAuditWriter audit,
    IClock clock)
{
    public async Task<Result<IReadOnlyList<IndividualCandidate>>> CandidatesAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.read")) return Result<IReadOnlyList<IndividualCandidate>>.Fail(Errors.Forbidden());
        var raw = await data.LoadAsync(ctx.OrgId, clock.UtcNow.AddDays(-ForecastReadinessService.LoadWindowDays), ct);
        var names = WorkcellNames(raw);
        var map = TaskWorkcellMap(raw);
        var cases = raw.Cases.ToDictionary(c => c.CaseId, c => c.CaseNumber);
        var rows = raw.Tasks
            .Where(t => t.Status is ProductionTaskStatus.Open
                or ProductionTaskStatus.InProgress or ProductionTaskStatus.Blocked)
            .OrderBy(t => t.Status == ProductionTaskStatus.Blocked ? 0 : t.Status == ProductionTaskStatus.Open ? 1 : 2)
            .ThenByDescending(t => t.DueDate ?? DateOnly.MaxValue)
            .Take(200)
            .Select(t => new IndividualCandidate(
                t.TaskId, t.CaseId, cases.GetValueOrDefault(t.CaseId), t.Title,
                t.Status.ToString(), t.Priority.ToString(), t.Kind.ToString(), t.DueDate,
                t.CreatedAtUtc, t.StartedAtUtc,
                t.Status == ProductionTaskStatus.Blocked ? t.StatusNote : null,
                map.GetValueOrDefault(t.TaskId, []).Select(id => names.GetValueOrDefault(id, "?")).ToList(),
                t.Status != ProductionTaskStatus.Blocked))
            .ToList();
        return Result<IReadOnlyList<IndividualCandidate>>.Ok(rows);
    }

    public async Task<Result<IndividualForecast>> GenerateAsync(
        MembershipContext ctx, Guid taskId, bool persist = true, CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.read")) return Result<IndividualForecast>.Fail(Errors.Forbidden());
        var org = await orgs.GetAsync(ctx.OrgId, ct);
        if (org is null) return Result<IndividualForecast>.Fail(Errors.NotFound("organization", ctx.OrgId.ToString()));
        var now = clock.UtcNow;
        var raw = await data.LoadAsync(ctx.OrgId, now.AddDays(-ForecastReadinessService.LoadWindowDays), ct);
        var task = raw.Tasks.FirstOrDefault(t => t.TaskId == taskId);
        if (task is null) return Result<IndividualForecast>.Fail(Errors.NotFound("task", taskId.ToString()));
        if (task.Status is ProductionTaskStatus.Completed or ProductionTaskStatus.Cancelled)
            return Result<IndividualForecast>.Fail(Errors.Conflict(
                "Only active production tasks can receive a remaining-duration estimate."));

        var names = WorkcellNames(raw);
        var map = TaskWorkcellMap(raw);
        var cells = map.GetValueOrDefault(taskId, []);
        var cellNames = cells.Select(id => names.GetValueOrDefault(id, "?")).ToList();
        var caseNumber = raw.Cases.FirstOrDefault(c => c.CaseId == task.CaseId)?.CaseNumber;
        var limitations = BaseLimitations();
        var asOf = new DateTimeOffset(now.Year, now.Month, now.Day, now.Hour, 0, 0, TimeSpan.Zero);
        var elapsed = ForecastMath.HoursBetween(
            task.Status == ProductionTaskStatus.InProgress && task.StartedAtUtc.HasValue
                ? task.StartedAtUtc.Value : task.CreatedAtUtc, now);

        if (task.Status == ProductionTaskStatus.Blocked)
        {
            limitations.Add("forecastBlockedResolutionNotModeled");
            return Result<IndividualForecast>.Ok(new IndividualForecast(
                task.TaskId, task.CaseId, caseNumber, task.Title, task.Status.ToString(),
                task.Priority.ToString(), task.Kind.ToString(), asOf, null, null,
                ForecastReadinessStates.ModelUnavailable, "cohort-duration-quantiles-v1",
                "blocked", 0, Math.Round(elapsed, 2), null, null, null, null, null,
                task.DueDate, null, task.StatusNote, cellNames, limitations));
        }
        if (task.Status == ProductionTaskStatus.InProgress && !task.StartedAtUtc.HasValue)
        {
            limitations.Add("forecastMissingStartTimestamp");
            return Result<IndividualForecast>.Ok(new IndividualForecast(
                task.TaskId, task.CaseId, caseNumber, task.Title, task.Status.ToString(),
                task.Priority.ToString(), task.Kind.ToString(), asOf, null, null,
                ForecastReadinessStates.IncompleteEventData, "cohort-duration-quantiles-v1",
                "missing-start", 0, Math.Round(elapsed, 2), null, null, null, null, null,
                task.DueDate, null, null, cellNames, limitations));
        }

        var completed = raw.Tasks
            .Where(t => t.Status == ProductionTaskStatus.Completed && t.CompletedAtUtc.HasValue)
            .Where(t => t.CompletedAtUtc > t.CreatedAtUtc)
            .ToList();
        var cohort = SelectCohort(completed, task, cells, map, out var cohortKey, out var cohortFallback);
        if (cohortFallback) limitations.Add("forecastReworkCohortFallback");
        if (cohort.Count < ForecastReadinessService.IndividualSampleFloor)
        {
            limitations.Add("forecastInsufficientCohort");
            return Result<IndividualForecast>.Ok(new IndividualForecast(
                task.TaskId, task.CaseId, caseNumber, task.Title, task.Status.ToString(),
                task.Priority.ToString(), task.Kind.ToString(), asOf, null, null,
                ForecastReadinessStates.InsufficientHistory, "cohort-duration-quantiles-v1",
                cohortKey, cohort.Count, Math.Round(elapsed, 2), null, null, null, null, null,
                task.DueDate, null, null, cellNames, limitations));
        }

        double medianWait = 0, p25Wait = 0, p75Wait = 0;
        var processing = new List<double>();
        if (task.Status == ProductionTaskStatus.Open)
        {
            var waits = cohort.Where(t => t.StartedAtUtc.HasValue)
                .Select(t => ForecastMath.HoursBetween(t.CreatedAtUtc, t.StartedAtUtc!.Value))
                .Where(h => h >= 0).ToList();
            processing = cohort.Where(t => t.StartedAtUtc.HasValue)
                .Select(t => ForecastMath.HoursBetween(t.StartedAtUtc!.Value, t.CompletedAtUtc!.Value))
                .Where(h => h >= 0).ToList();
            if (waits.Count < ForecastReadinessService.IndividualSampleFloor
                || processing.Count < ForecastReadinessService.IndividualSampleFloor)
            {
                limitations.Add("forecastCohortStageTimestampsIncomplete");
                return Result<IndividualForecast>.Ok(new IndividualForecast(
                    task.TaskId, task.CaseId, caseNumber, task.Title, task.Status.ToString(),
                    task.Priority.ToString(), task.Kind.ToString(), asOf, null, null,
                    ForecastReadinessStates.IncompleteEventData, "cohort-duration-quantiles-v1",
                    cohortKey, cohort.Count, Math.Round(elapsed, 2), null, null, null, null, null,
                    task.DueDate, null, null, cellNames, limitations));
            }
            medianWait = ForecastMath.Median(waits);
            p25Wait = ForecastMath.Quantile(waits, 0.25);
            p75Wait = ForecastMath.Quantile(waits, 0.75);
        }
        else
        {
            processing = cohort.Where(t => t.StartedAtUtc.HasValue)
                .Select(t => ForecastMath.HoursBetween(
                    t.StartedAtUtc!.Value, t.CompletedAtUtc!.Value)).Where(h => h >= 0).ToList();
            if (processing.Count < ForecastReadinessService.IndividualSampleFloor)
            {
                limitations.Add("forecastCohortStageTimestampsIncomplete");
                return Result<IndividualForecast>.Ok(new IndividualForecast(
                    task.TaskId, task.CaseId, caseNumber, task.Title, task.Status.ToString(),
                    task.Priority.ToString(), task.Kind.ToString(), asOf, null, null,
                    ForecastReadinessStates.IncompleteEventData, "cohort-duration-quantiles-v1",
                    cohortKey, cohort.Count, Math.Round(elapsed, 2), null, null, null, null, null,
                    task.DueDate, null, null, cellNames, limitations));
            }
        }

        var point = task.Status == ProductionTaskStatus.Open
            ? Math.Max(0, medianWait - elapsed) + ForecastMath.Median(processing)
            : ForecastMath.Median(processing) - elapsed;
        var lower = task.Status == ProductionTaskStatus.Open
            ? Math.Max(0, p25Wait - elapsed) + ForecastMath.Quantile(processing, 0.25)
            : ForecastMath.Quantile(processing, 0.25) - elapsed;
        var upper = task.Status == ProductionTaskStatus.Open
            ? Math.Max(0, p75Wait - elapsed) + ForecastMath.Quantile(processing, 0.75)
            : ForecastMath.Quantile(processing, 0.75) - elapsed;
        point = Math.Max(0, point);
        lower = Math.Max(0, lower);
        upper = Math.Max(0, upper);
        lower = Math.Min(lower, point);
        upper = Math.Max(upper, point);
        if (point <= 0) limitations.Add("forecastElapsedExceedsHistoricalMedian");
        var projectedLower = DateOnly.FromDateTime(asOf.AddHours(lower).UtcDateTime);
        var projectedUpper = DateOnly.FromDateTime(asOf.AddHours(upper).UtcDateTime);
        var pointDate = DateOnly.FromDateTime(asOf.AddHours(point).UtcDateTime);
        var beyondDue = task.DueDate.HasValue ? pointDate > task.DueDate.Value : (bool?)null;

        var dedupe = $"individual:{task.TaskId}:{ForecastModelCatalog.ModelVersion}:{asOf:O}:{task.Status}";
        ForecastRun? run = null;
        if (persist)
        {
            var existing = await store.FindByDedupeAsync(ctx.OrgId, dedupe, ct);
            if (existing is null)
            {
                if (org.Status != OrgStatus.Active)
                    return Result<IndividualForecast>.Fail(Errors.Forbidden(
                        "This organization is suspended; forecast snapshots are read-only."));
                run = new ForecastRun
                {
                    RunId = Guid.NewGuid(), OrgId = ctx.OrgId, TargetKey = ForecastTargets.IndividualRemaining,
                    ScopeKind = ForecastScopeKinds.Task, ScopeId = task.TaskId, HorizonDays = 0,
                    AsOfUtc = asOf, GeneratedAtUtc = now, Readiness = ForecastReadinessStates.ReadyWithLimitations,
                    ModelKey = ForecastModelCatalog.ModelKey, ModelVersion = ForecastModelCatalog.ModelVersion,
                    ObservationDays = 0, SampleSize = cohort.Count,
                    Method = "cohort-duration-quantiles-v1",
                    LimitationsJson = ForecastJson.SerializeLimitations(limitations),
                    DedupeKey = dedupe, CreatedByMembershipId = ctx.MembershipId
                };
                await store.AddRunAsync(run, ct);
                await store.AddPointsAsync([new ForecastPoint
                {
                    PointId = Guid.NewGuid(), OrgId = ctx.OrgId, RunId = run.RunId, Ordinal = 0,
                    PeriodDate = pointDate, SeriesKey = task.TaskId.ToString(),
                    PointValue = Math.Round(point, 2), LowerValue = Math.Round(lower, 2),
                    UpperValue = Math.Round(upper, 2), Unit = "hours"
                }], ct);
                await store.SaveChangesAsync(ct);
                await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
                    "forecast.individual-generated", "forecast-run", run.RunId.ToString(), "success",
                    detail: $"task={task.TaskId};cohort={cohortKey};samples={cohort.Count}", ct: ct);
            }
            else
            {
                run = existing;
            }
        }

        return Result<IndividualForecast>.Ok(new IndividualForecast(
            task.TaskId, task.CaseId, caseNumber, task.Title, task.Status.ToString(),
            task.Priority.ToString(), task.Kind.ToString(), asOf,
            run?.GeneratedAtUtc ?? now, run?.RunId,
            ForecastReadinessStates.ReadyWithLimitations, "cohort-duration-quantiles-v1",
            cohortKey, cohort.Count, Math.Round(elapsed, 2),
            Math.Round(point, 2), Math.Round(lower, 2), Math.Round(upper, 2),
            projectedLower, projectedUpper, task.DueDate, beyondDue, null, cellNames, limitations));
    }

    public async Task<Result<IReadOnlyList<IndividualHistoryRow>>> HistoryAsync(
        MembershipContext ctx, Guid taskId, CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.read")) return Result<IReadOnlyList<IndividualHistoryRow>>.Fail(Errors.Forbidden());
        var runs = await store.ListRunsAsync(ctx.OrgId, ForecastTargets.IndividualRemaining,
            ForecastScopeKinds.Task, taskId, 20, ct);
        var rows = new List<IndividualHistoryRow>();
        var raw = await data.LoadAsync(ctx.OrgId, clock.UtcNow.AddDays(-ForecastReadinessService.LoadWindowDays), ct);
        var task = raw.Tasks.FirstOrDefault(t => t.TaskId == taskId);
        foreach (var run in runs)
        {
            var points = await store.ListPointsAsync(ctx.OrgId, run.RunId, ct);
            var point = points.FirstOrDefault();
            if (point is null) continue;
            double? actual = task?.CompletedAtUtc is null ? null
                : ForecastMath.HoursBetween(run.AsOfUtc, task.CompletedAtUtc.Value);
            var active = task is not null
                && task.Status is ProductionTaskStatus.Open
                    or ProductionTaskStatus.InProgress or ProductionTaskStatus.Blocked;
            var lastChange = task is null ? (DateTimeOffset?)null
                : task.StartedAtUtc is { } started && started > task.CreatedAtUtc
                    ? started : task.CreatedAtUtc;
            var sourceChanged = active && lastChange.HasValue && lastChange.Value > run.AsOfUtc;
            rows.Add(new IndividualHistoryRow(run.RunId, run.AsOfUtc, run.GeneratedAtUtc,
                run.Readiness, point.PointValue, point.LowerValue, point.UpperValue,
                task?.CompletedAtUtc, actual,
                actual.HasValue ? Math.Round(Math.Abs(actual.Value - point.PointValue), 2) : null,
                sourceChanged, sourceChanged ? lastChange : null, task?.Status.ToString(),
                ForecastJson.DeserializeLimitations(run.LimitationsJson)));
        }
        return Result<IReadOnlyList<IndividualHistoryRow>>.Ok(rows);
    }

    private static List<ProductionTask> SelectCohort(
        List<ProductionTask> completed, ProductionTask task, HashSet<Guid> cells,
        Dictionary<Guid, HashSet<Guid>> taskCells, out string key, out bool fallback)
    {
        fallback = false;
        var sameKind = completed.Where(t => t.Kind == task.Kind).ToList();
        var sameCells = sameKind.Where(t => taskCells.GetValueOrDefault(t.TaskId, [])
            .Overlaps(cells)).ToList();
        if (cells.Count > 0 && sameCells.Count >= ForecastReadinessService.IndividualSampleFloor)
        { key = "workcell-kind"; return sameCells; }
        var samePriority = sameKind.Where(t => t.Priority == task.Priority).ToList();
        if (samePriority.Count >= ForecastReadinessService.IndividualSampleFloor)
        { key = "priority-kind"; return samePriority; }
        if (sameKind.Count >= ForecastReadinessService.IndividualSampleFloor)
        { key = "kind"; return sameKind; }
        var standard = completed.Where(t => t.Kind == ProductionTaskKind.Standard).ToList();
        if (standard.Count >= ForecastReadinessService.IndividualSampleFloor)
        {
            fallback = task.Kind == ProductionTaskKind.Rework;
            key = "standard-fallback";
            return standard;
        }
        key = "none";
        return [];
    }

    private static List<string> BaseLimitations() =>
    [
        "forecastBaselineOnly", "forecastNoMlModel", "forecastUtcCalendar",
        "forecastNoBusinessCalendar", "forecastDependencyNotModeled",
        "forecastEquipmentStateNotModeled", "forecastMaterialStateNotModeled",
    ];

    internal static Dictionary<Guid, HashSet<Guid>> TaskWorkcellMap(ForecastRawData raw)
    {
        var equipmentToCell = raw.WorkcellLinks.GroupBy(l => l.EquipmentId)
            .ToDictionary(g => g.Key, g => g.Select(l => l.WorkcellId).First());
        return raw.Operations
            .Where(o => o.EquipmentId.HasValue && equipmentToCell.ContainsKey(o.EquipmentId.Value))
            .GroupBy(o => o.TaskId)
            .ToDictionary(g => g.Key,
                g => g.Select(o => equipmentToCell[o.EquipmentId!.Value]).ToHashSet());
    }

    internal static Dictionary<Guid, string> WorkcellNames(ForecastRawData raw) =>
        raw.Workcells.ToDictionary(w => w.WorkcellId, w => w.Name);
}
