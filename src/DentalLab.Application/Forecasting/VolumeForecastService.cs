// MP25: aggregate volume forecasting. A weekday seasonal median is compared
// against a rolling-mean baseline using time-ordered backtesting. Intervals are
// empirical P20-P80 values from history, not invented confidence intervals.

using DentalLab.Application.Audit;
using DentalLab.Application.Forecasting.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Forecasting;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Forecasting;

public sealed class VolumeForecastService(
    IForecastDataStore data,
    IForecastStore store,
    IOrganizationStore orgs,
    IAuditWriter audit,
    IClock clock)
{
    public async Task<Result<AggregateForecast>> GenerateAsync(
        MembershipContext ctx, string targetKey, int horizonDays,
        bool persist = true, CancellationToken ct = default)
    {
        if (!ForecastTargets.Aggregate.Contains(targetKey))
            return Result<AggregateForecast>.Fail(Errors.Validation("Unknown aggregate forecast target."));
        var needsCases = targetKey is ForecastTargets.SubmittedCases or ForecastTargets.CompletedCases;
        if (needsCases && !ctx.Has("cases.read"))
            return Result<AggregateForecast>.Fail(Errors.Forbidden());
        if (!needsCases && !ctx.Has("tasks.read"))
            return Result<AggregateForecast>.Fail(Errors.Forbidden());
        if (horizonDays is < 1 or > 30)
            return Result<AggregateForecast>.Fail(Errors.Validation("Horizon must be 1-30 days."));
        var org = await orgs.GetAsync(ctx.OrgId, ct);
        if (org is null) return Result<AggregateForecast>.Fail(Errors.NotFound("organization", ctx.OrgId.ToString()));

        var now = clock.UtcNow;
        var asOf = new DateTimeOffset(now.Year, now.Month, now.Day, now.Hour, 0, 0, TimeSpan.Zero);
        var dedupe = $"aggregate:{targetKey}:{horizonDays}:{ForecastModelCatalog.ModelVersion}:{asOf:O}";
        var existing = await store.FindByDedupeAsync(ctx.OrgId, dedupe, ct);
        if (existing is not null)
            return Result<AggregateForecast>.Ok(await BuildFromRunAsync(existing, ct));

        if (org.Status != OrgStatus.Active)
            return Result<AggregateForecast>.Fail(Errors.Forbidden(
                "This organization is suspended; forecast snapshots are read-only."));

        var raw = await data.LoadAsync(ctx.OrgId, now.AddDays(-ForecastReadinessService.LoadWindowDays), ct);
        var start = DateOnly.FromDateTime(asOf.AddDays(-ForecastReadinessService.HistoryWindowDays).UtcDateTime);
        var end = DateOnly.FromDateTime(asOf.AddDays(-1).UtcDateTime);
        var series = ForecastMath.SeriesFor(raw, targetKey, start, end);
        var readinessRows = ForecastReadinessService.Build(raw, now,
            ctx.Has("tasks.read"), ctx.Has("cases.read"));
        var readiness = readinessRows.FirstOrDefault(r => r.TargetKey == targetKey);
        var missing = readiness?.MissingTimestamps ?? 0;
        var invalid = readiness?.InvalidOrder ?? 0;
        var history = Enumerable.Range(0, 21).Select(i =>
        {
            var date = DateOnly.FromDateTime(asOf.AddDays(-20 + i).UtcDateTime);
            return new ForecastActualPoint(date, series.On(date), UnitFor(targetKey));
        }).ToList();

        var limitations = Limitations(targetKey, missing, invalid, series.Events);
        if (readiness is null || readiness.State is ForecastReadinessStates.InsufficientHistory
            or ForecastReadinessStates.NotInstrumented or ForecastReadinessStates.NotSupported)
        {
            return Result<AggregateForecast>.Ok(new AggregateForecast(
                Guid.Empty, targetKey, ForecastScopeKinds.Organization, null, horizonDays,
                asOf, now, readiness?.State ?? ForecastReadinessStates.InsufficientHistory,
                UnitFor(targetKey), ForecastModelCatalog.ModelKey, ForecastModelCatalog.ModelVersion,
                "weekday-seasonal-median-v1", series.ObservationDays, series.Events,
                series.Start.ToDateTime(TimeOnly.MinValue), series.End.ToDateTime(TimeOnly.MaxValue),
                history, [], null, limitations));
        }

        var forecast = ForecastMath.Forecast(series, DateOnly.FromDateTime(asOf.UtcDateTime), horizonDays);
        var metrics = ForecastMath.Backtest(series, DateOnly.FromDateTime(asOf.UtcDateTime));
        if (metrics.TestDays < ForecastMath.MinBacktestDays)
            limitations.Add("forecastBacktestInsufficient");
        var metricView = new ForecastErrorMetrics(
            metrics.Mae, metrics.Wape, metrics.Coverage, metrics.BaselineMae,
            metrics.CandidateMae, metrics.TestDays, metrics.TestDays, "forecastBacktestLast14Days");
        if (!persist)
        {
            return Result<AggregateForecast>.Ok(new AggregateForecast(
                Guid.Empty, targetKey, ForecastScopeKinds.Organization, null, horizonDays,
                asOf, now, readiness?.State ?? ForecastReadinessStates.ReadyWithLimitations,
                UnitFor(targetKey), ForecastModelCatalog.ModelKey, ForecastModelCatalog.ModelVersion,
                "weekday-seasonal-median-v1", series.ObservationDays, series.Events,
                new DateTimeOffset(series.Start.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero),
                new DateTimeOffset(series.End.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero),
                history, forecast.Select(p => new ForecastPointView(
                    p.Date, p.Value.Point, p.Value.Lower, p.Value.Upper, UnitFor(targetKey))).ToList(),
                metricView, limitations));
        }

        var run = new ForecastRun
        {
            RunId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            TargetKey = targetKey,
            ScopeKind = ForecastScopeKinds.Organization,
            HorizonDays = horizonDays,
            AsOfUtc = asOf,
            GeneratedAtUtc = now,
            ModelKey = ForecastModelCatalog.ModelKey,
            ModelVersion = ForecastModelCatalog.ModelVersion,
            Readiness = readiness?.State ?? ForecastReadinessStates.ReadyWithLimitations,
            ObservationDays = series.ObservationDays,
            SampleSize = series.Events,
            HistoryStartUtc = series.Start.ToDateTime(TimeOnly.MinValue),
            HistoryEndUtc = series.End.ToDateTime(TimeOnly.MaxValue),
            Method = "weekday-seasonal-median-v1",
            MetricsJson = ForecastJson.SerializeMetrics(new ForecastErrorMetrics(
                metrics.Mae, metrics.Wape, metrics.Coverage, metrics.BaselineMae,
                metrics.CandidateMae, metrics.TestDays, metrics.TestDays, "forecastBacktestLast14Days")),
            LimitationsJson = ForecastJson.SerializeLimitations(limitations),
            DedupeKey = dedupe,
            CreatedByMembershipId = ctx.MembershipId
        };
        await store.AddRunAsync(run, ct);
        await store.AddPointsAsync(forecast.Select((p, i) => new ForecastPoint
        {
            PointId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            RunId = run.RunId,
            Ordinal = i,
            PeriodDate = p.Date,
            SeriesKey = targetKey,
            PointValue = p.Value.Point,
            LowerValue = p.Value.Lower,
            UpperValue = p.Value.Upper,
            Unit = UnitFor(targetKey)
        }).ToList(), ct);
        await store.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "forecast.generated", "forecast-run", run.RunId.ToString(), "success",
            detail: $"target={targetKey};horizon={horizonDays};samples={series.Events};model={run.ModelVersion}",
            ct: ct);
        return Result<AggregateForecast>.Ok(await BuildFromRunAsync(run, ct));
    }

    private async Task<AggregateForecast> BuildFromRunAsync(ForecastRun run, CancellationToken ct)
    {
        var points = await store.ListPointsAsync(run.OrgId, run.RunId, ct);
        var raw = await data.LoadAsync(run.OrgId,
            run.AsOfUtc.AddDays(-ForecastReadinessService.LoadWindowDays), ct);
        var start = DateOnly.FromDateTime(run.AsOfUtc.AddDays(-ForecastReadinessService.HistoryWindowDays).UtcDateTime);
        var end = DateOnly.FromDateTime(run.AsOfUtc.AddDays(-1).UtcDateTime);
        var series = ForecastMath.SeriesFor(raw, run.TargetKey, start, end);
        var history = Enumerable.Range(0, 21).Select(i =>
        {
            var date = DateOnly.FromDateTime(run.AsOfUtc.AddDays(-20 + i).UtcDateTime);
            return new ForecastActualPoint(date, series.On(date), UnitFor(run.TargetKey));
        }).ToList();
        return new AggregateForecast(
            run.RunId, run.TargetKey, run.ScopeKind, run.ScopeId, run.HorizonDays,
            run.AsOfUtc, run.GeneratedAtUtc, run.Readiness, UnitFor(run.TargetKey),
            run.ModelKey, run.ModelVersion, run.Method, run.ObservationDays, run.SampleSize,
            run.HistoryStartUtc, run.HistoryEndUtc, history,
            ForecastJson.ToPoints(points, UnitFor(run.TargetKey)),
            ForecastJson.DeserializeMetrics(run.MetricsJson),
            ForecastJson.DeserializeLimitations(run.LimitationsJson));
    }

    internal static string UnitFor(string targetKey) => targetKey switch
    {
        ForecastTargets.CompletedOperations => "operations",
        ForecastTargets.SubmittedCases or ForecastTargets.CompletedCases => "cases",
        ForecastTargets.WorkcellCompletions => "operations",
        _ => "count"
    };

    private static List<string> Limitations(string targetKey, int missing, int invalid, int samples)
    {
        var list = new List<string>
        {
            "forecastBaselineOnly", "forecastNoMlModel", "forecastEmpiricalInterval",
            "forecastUtcCalendar", "forecastNoShiftCalendar", "forecastNoCapacity",
            "forecastNoBusinessCalendar",
        };
        if (missing > 0) list.Add("forecastMissingTimestamps");
        if (invalid > 0) list.Add("forecastInvalidEventOrder");
        if (samples < ForecastReadinessService.AggregateSampleFloor) list.Add("forecastSmallSample");
        return list;
    }
}
