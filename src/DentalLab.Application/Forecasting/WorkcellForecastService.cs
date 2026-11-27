// MP25: workcell throughput forecast. Workcell membership comes only from
// explicit equipment links. Capacity is not configured, so no utilization or
// available-slot number is invented.

using DentalLab.Application.Audit;
using DentalLab.Application.Forecasting.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;
using DentalLab.Domain.Forecasting;

namespace DentalLab.Application.Forecasting;

public sealed class WorkcellForecastService(
    IForecastDataStore data,
    IForecastStore store,
    IAuditWriter audit,
    IClock clock)
{
    public async Task<Result<IReadOnlyList<WorkcellForecast>>> GetAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.read")) return Result<IReadOnlyList<WorkcellForecast>>.Fail(Errors.Forbidden());
        var now = clock.UtcNow;
        var asOf = new DateTimeOffset(now.Year, now.Month, now.Day, now.Hour, 0, 0, TimeSpan.Zero);
        var raw = await data.LoadAsync(ctx.OrgId, now.AddDays(-ForecastReadinessService.LoadWindowDays), ct);
        var equipmentToCell = raw.WorkcellLinks.GroupBy(l => l.EquipmentId)
            .ToDictionary(g => g.Key, g => g.Select(l => l.WorkcellId).First());
        var activeOperations = raw.Operations.Where(o =>
            o.Status is ProductionOperationStatus.Pending or ProductionOperationStatus.InProgress).ToList();
        var rows = new List<WorkcellForecast>();
        foreach (var cell in raw.Workcells.Where(w => w.IsActive).OrderBy(w => w.Name))
        {
            var cellOps = raw.Operations.Where(o => o.Status == ProductionOperationStatus.Done
                && o.CompletedAtUtc.HasValue && o.EquipmentId.HasValue
                && equipmentToCell.GetValueOrDefault(o.EquipmentId.Value) == cell.WorkcellId).ToList();
            var activeOps = activeOperations.Where(o => o.EquipmentId.HasValue
                && equipmentToCell.GetValueOrDefault(o.EquipmentId.Value) == cell.WorkcellId).ToList();
            var activeTasks = activeOps.Select(o => o.TaskId).Distinct().Count();
            var start = DateOnly.FromDateTime(asOf.AddDays(-ForecastReadinessService.HistoryWindowDays).UtcDateTime);
            var end = DateOnly.FromDateTime(asOf.AddDays(-1).UtcDateTime);
            var series = ForecastMath.BuildDaily(
                cellOps.Select(o => o.CompletedAtUtc!.Value), start, end);
            var limitations = new List<string>
            {
                "forecastBaselineOnly", "forecastNoMlModel", "forecastEmpiricalInterval",
                "forecastWorkcellEquipmentLinksOnly", "forecastNoCapacity", "forecastNoShiftCalendar",
                "forecastUtcCalendar",
            };
            if (raw.Operations.Any(o => !o.EquipmentId.HasValue))
                limitations.Add("forecastOperationsWithoutEquipmentExcluded");
            var readiness = cellOps.Count < ForecastReadinessService.AggregateSampleFloor
                ? ForecastReadinessStates.InsufficientHistory
                : series.ObservationDays < ForecastReadinessService.AggregateDayFloor
                    ? ForecastReadinessStates.InsufficientHistory
                    : ForecastReadinessStates.ReadyWithLimitations;
            IReadOnlyList<ForecastPointView> points = [];
            if (readiness == ForecastReadinessStates.ReadyWithLimitations)
            {
                var dedupe = $"workcell:{cell.WorkcellId}:7:{ForecastModelCatalog.ModelVersion}:{asOf:O}";
                var existing = await store.FindByDedupeAsync(ctx.OrgId, dedupe, ct);
                if (existing is not null)
                {
                    points = ForecastJson.ToPoints(
                        await store.ListPointsAsync(ctx.OrgId, existing.RunId, ct), "operations");
                    limitations = ForecastJson.DeserializeLimitations(existing.LimitationsJson).ToList();
                }
                else
                {
                    var forecast = ForecastMath.Forecast(series,
                        DateOnly.FromDateTime(asOf.UtcDateTime), 7);
                    var run = new ForecastRun
                    {
                        RunId = Guid.NewGuid(), OrgId = ctx.OrgId,
                        TargetKey = ForecastTargets.WorkcellCompletions,
                        ScopeKind = ForecastScopeKinds.Workcell, ScopeId = cell.WorkcellId,
                        HorizonDays = 7, AsOfUtc = asOf, GeneratedAtUtc = now,
                        Readiness = readiness, ModelKey = ForecastModelCatalog.ModelKey,
                        ModelVersion = ForecastModelCatalog.ModelVersion,
                        ObservationDays = series.ObservationDays, SampleSize = cellOps.Count,
                        HistoryStartUtc = new DateTimeOffset(series.Start.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero),
                        HistoryEndUtc = new DateTimeOffset(series.End.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero),
                        Method = "weekday-seasonal-median-v1",
                        MetricsJson = ForecastJson.SerializeMetrics(null),
                        LimitationsJson = ForecastJson.SerializeLimitations(limitations),
                        DedupeKey = dedupe, CreatedByMembershipId = ctx.MembershipId
                    };
                    await store.AddRunAsync(run, ct);
                    var pointRows = forecast.Select((p, i) => new ForecastPoint
                    {
                        PointId = Guid.NewGuid(), OrgId = ctx.OrgId, RunId = run.RunId,
                        Ordinal = i, PeriodDate = p.Date, SeriesKey = cell.WorkcellId.ToString(),
                        PointValue = p.Value.Point, LowerValue = p.Value.Lower,
                        UpperValue = p.Value.Upper, Unit = "operations"
                    }).ToList();
                    await store.AddPointsAsync(pointRows, ct);
                    await store.SaveChangesAsync(ct);
                    await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
                        "forecast.workcell-generated", "forecast-run", run.RunId.ToString(), "success",
                        detail: $"workcell={cell.WorkcellId};samples={cellOps.Count}", ct: ct);
                    points = ForecastJson.ToPoints(pointRows, "operations");
                }
            }
            rows.Add(new WorkcellForecast(cell.WorkcellId, cell.Name, cell.Category,
                activeOps.Count, activeTasks, cellOps.Count, readiness, points,
                false, "forecastCapacityNotConfigured", limitations));
        }
        return Result<IReadOnlyList<WorkcellForecast>>.Ok(rows);
    }
}
