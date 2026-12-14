// MP25: read-only summary for operational surfaces (Production Control Tower).
// It never persists a forecast and never mutates production state.

using DentalLab.Application.Forecasting.Ports;
using DentalLab.Application.Identity;
using DentalLab.Domain.Common;
using DentalLab.Domain.Forecasting;

namespace DentalLab.Application.Forecasting;

public sealed class ForecastSummaryService(
    ForecastReadinessService readiness,
    VolumeForecastService volume,
    DelayRiskForecastService delay,
    IForecastStore store,
    IClock clock)
{
    public const int SummaryHorizonDays = 7;

    public async Task<Result<ForecastSummary>> GetAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.read")) return Result<ForecastSummary>.Fail(Errors.Forbidden());
        var readinessRows = await readiness.GetAsync(ctx, ct);
        if (readinessRows.IsFailure) return Result<ForecastSummary>.Fail(readinessRows.Error!);
        var target = readinessRows.Value.FirstOrDefault(r =>
            r.TargetKey == ForecastTargets.CompletedOperations);
        var state = target?.State ?? ForecastReadinessStates.NotInstrumented;
        var ready = state is ForecastReadinessStates.ReadyWithLimitations
            or ForecastReadinessStates.ReadyForEvaluation;
        var limitations = new List<string>
        {
            "forecastBaselineOnly", "forecastNoMlModel", "forecastNoCapacity",
        };
        double? total = null, lower = null, upper = null;
        var asOf = clock.UtcNow;
        AggregateForecast? forecast = null;
        if (ready)
        {
            var generated = await volume.GenerateAsync(ctx,
                ForecastTargets.CompletedOperations, SummaryHorizonDays, persist: false, ct);
            if (generated.IsSuccess)
            {
                forecast = generated.Value;
                asOf = forecast.AsOfUtc;
                total = Math.Round(forecast.Forecast.Sum(p => p.Point), 1);
                lower = Math.Round(forecast.Forecast.Sum(p => p.Lower ?? p.Point), 1);
                upper = Math.Round(forecast.Forecast.Sum(p => p.Upper ?? p.Point), 1);
                foreach (var key in forecast.Limitations)
                    if (!limitations.Contains(key)) limitations.Add(key);
            }
        }
        var dueTasks = 0;
        var evaluated = 0;
        var overdue = 0;
        var beyond = 0;
        var delayVisible = ctx.Has("cases.read");
        if (delayVisible)
        {
            var risk = await delay.GetAsync(ctx, ct);
            if (risk.IsSuccess)
            {
                dueTasks = risk.Value.TasksWithDueDate;
                evaluated = risk.Value.Evaluated;
                overdue = risk.Value.OverdueNow;
                beyond = risk.Value.ProjectedBeyondDueDate;
            }
            else
            {
                delayVisible = false;
            }
        }

        var latest = await store.ListRunsAsync(ctx.OrgId,
            ForecastTargets.CompletedOperations, null, null, 1, ct);
        return Result<ForecastSummary>.Ok(new ForecastSummary(
            ForecastTargets.CompletedOperations, state, SummaryHorizonDays,
            total, lower, upper, asOf,
            latest.Count == 0 ? null : latest[0].GeneratedAtUtc,
            latest.Count == 0 ? null : latest[0].ModelVersion,
            dueTasks, evaluated, overdue, beyond, delayVisible,
            limitations.Distinct().ToList()));
    }
}
