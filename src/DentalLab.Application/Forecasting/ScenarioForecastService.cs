// MP25: hypothetical backlog simulation using observed completion throughput.
// It never writes a task, assignment, schedule or capacity configuration.

using DentalLab.Application.Audit;
using DentalLab.Application.Forecasting.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;
using DentalLab.Domain.Forecasting;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Forecasting;

public sealed class ScenarioForecastService(
    IForecastDataStore data,
    IForecastStore store,
    IOrganizationStore orgs,
    IAuditWriter audit,
    IClock clock)
{
    public async Task<Result<ScenarioResult>> RunAsync(
        MembershipContext ctx, ScenarioInputs inputs, CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.read")) return Result<ScenarioResult>.Fail(Errors.Forbidden());
        var validation = Validate(inputs);
        if (validation is not null) return Result<ScenarioResult>.Fail(validation);
        var now = clock.UtcNow;
        var asOf = new DateTimeOffset(now.Year, now.Month, now.Day, now.Hour, 0, 0, TimeSpan.Zero);
        var raw = await data.LoadAsync(ctx.OrgId, now.AddDays(-ForecastReadinessService.LoadWindowDays), ct);
        var start = DateOnly.FromDateTime(asOf.AddDays(-28).UtcDateTime);
        var end = DateOnly.FromDateTime(asOf.AddDays(-1).UtcDateTime);
        var series = ForecastMath.BuildDaily(raw.Operations
            .Where(o => o.Status == ProductionOperationStatus.Done && o.CompletedAtUtc.HasValue)
            .Select(o => o.CompletedAtUtc!.Value), start, end);
        var daily = series.Values.Values.Select(v => (double)v).ToList();
        var median = ForecastMath.Median(daily);
        var p25 = ForecastMath.Quantile(daily, 0.25);
        var p75 = ForecastMath.Quantile(daily, 0.75);
        var active = raw.Tasks.Count(t => t.Status is ProductionTaskStatus.Open
            or ProductionTaskStatus.InProgress or ProductionTaskStatus.Blocked);
        var baseBacklog = Math.Max(0, active * (1 - inputs.ReduceBacklogPercent / 100));
        var limitations = new List<string>
        {
            "forecastScenarioHypothetical", "forecastObservedThroughputNotCapacity",
            "forecastNoAssignmentsChanged", "forecastDurationMultiplierAssumption",
            "forecastAdditionalVolumeAssumption", "forecastUtcCalendar",
            "forecastNoShiftCalendar", "forecastNoCapacity",
        };
        if (series.Events < ForecastReadinessService.AggregateSampleFloor)
        {
            limitations.Add("forecastInsufficientThroughputHistory");
            return Result<ScenarioResult>.Ok(new ScenarioResult(
                null, asOf, ForecastModelCatalog.ModelVersion, inputs, [], 0, 0, 0,
                baseBacklog, baseBacklog, null, null,
                ForecastReadinessStates.InsufficientHistory, series.Events,
                series.ObservationDays, limitations));
        }

        var scenarioStart = DateOnly.FromDateTime(asOf.UtcDateTime);
        var rows = new List<ScenarioPoint>();
        double baselineBacklog = baseBacklog, scenarioBacklog = baseBacklog;
        double baselineTotal = 0, scenarioTotal = 0, scenarioLower = 0, scenarioUpper = 0;
        for (var i = 0; i < inputs.HorizonDays; i++)
        {
            var date = scenarioStart.AddDays(i);
            var baselineCompletions = Math.Min(baselineBacklog, median);
            baselineBacklog = Math.Max(0, baselineBacklog - baselineCompletions);
            var capacity = median / inputs.DurationMultiplier;
            var lowerCapacity = p25 / inputs.DurationMultiplier;
            var upperCapacity = p75 / inputs.DurationMultiplier;
            var completions = Math.Min(scenarioBacklog, capacity);
            var completionsLower = Math.Min(scenarioBacklog, lowerCapacity);
            var completionsUpper = Math.Min(scenarioBacklog, upperCapacity);
            scenarioBacklog = Math.Max(0,
                scenarioBacklog - completions + inputs.AdditionalDailyOperations);
            baselineTotal += baselineCompletions;
            scenarioTotal += completions;
            scenarioLower += completionsLower;
            scenarioUpper += completionsUpper;
            rows.Add(new ScenarioPoint(i + 1, date,
                Math.Round(baselineCompletions, 1), Math.Round(completions, 1),
                Math.Round(baselineBacklog, 1), Math.Round(scenarioBacklog, 1),
                Math.Round(completionsLower, 1), Math.Round(completionsUpper, 1)));
        }
        return Result<ScenarioResult>.Ok(new ScenarioResult(
            null, asOf, ForecastModelCatalog.ModelVersion, inputs, rows,
            Math.Round(baselineTotal, 1), Math.Round(scenarioTotal, 1),
            Math.Round(scenarioTotal - baselineTotal, 1),
            Math.Round(baselineBacklog, 1), Math.Round(scenarioBacklog, 1),
            Math.Round(scenarioLower, 1), Math.Round(scenarioUpper, 1),
            ForecastReadinessStates.ReadyWithLimitations, series.Events,
            series.ObservationDays, limitations));
    }

    public async Task<Result<ScenarioRow>> SaveAsync(
        MembershipContext ctx, string name, ScenarioInputs inputs, CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.read")) return Result<ScenarioRow>.Fail(Errors.Forbidden());
        var org = await orgs.GetAsync(ctx.OrgId, ct);
        if (org is null) return Result<ScenarioRow>.Fail(Errors.NotFound("organization", ctx.OrgId.ToString()));
        if (org.Status != OrgStatus.Active)
            return Result<ScenarioRow>.Fail(Errors.Forbidden(
                "This organization is suspended; scenarios cannot be saved."));
        name = (name ?? string.Empty).Trim();
        if (name.Length is < 2 or > 120)
            return Result<ScenarioRow>.Fail(Errors.Validation("Scenario name must be 2-120 characters."));
        var result = await RunAsync(ctx, inputs, ct);
        if (result.IsFailure) return Result<ScenarioRow>.Fail(result.Error!);
        if (result.Value.Points.Count == 0)
            return Result<ScenarioRow>.Fail(Errors.Conflict(
                "The scenario cannot be saved because historical throughput is insufficient."));
        var scenario = new ForecastScenario
        {
            ScenarioId = Guid.NewGuid(), OrgId = ctx.OrgId, Name = name,
            BaselineAsOfUtc = result.Value.BaselineAsOfUtc,
            InputsJson = ForecastJson.Serialize(inputs),
            ResultJson = ForecastJson.Serialize(result.Value),
            ModelVersion = ForecastModelCatalog.ModelVersion,
            CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = clock.UtcNow
        };
        await store.AddScenarioAsync(scenario, ct);
        await store.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "forecast.scenario-saved", "forecast-scenario", scenario.ScenarioId.ToString(), "success",
            detail: $"horizon={inputs.HorizonDays};multiplier={inputs.DurationMultiplier};added={inputs.AdditionalDailyOperations}",
            ct: ct);
        return Result<ScenarioRow>.Ok(ToRow(scenario, result.Value with { ScenarioId = scenario.ScenarioId }));
    }

    public async Task<Result<IReadOnlyList<ScenarioRow>>> ListAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.read")) return Result<IReadOnlyList<ScenarioRow>>.Fail(Errors.Forbidden());
        var rows = await store.ListScenariosAsync(ctx.OrgId, 30, ct);
        return Result<IReadOnlyList<ScenarioRow>>.Ok(rows.Select(s => ToRow(s, Parse(s))).ToList());
    }

    private static ScenarioResult Parse(ForecastScenario scenario)
    {
        try
        {
            var result = ForecastJson.Deserialize<ScenarioResult>(scenario.ResultJson);
            return result ?? new ScenarioResult(scenario.ScenarioId, scenario.BaselineAsOfUtc,
                scenario.ModelVersion, ForecastJson.Deserialize<ScenarioInputs>(scenario.InputsJson) ?? Defaults(),
                [], 0, 0, 0, 0, 0, null, null, ForecastReadinessStates.InsufficientHistory,
                0, 0, ["forecastScenarioCorrupt"]);
        }
        catch
        {
            return new ScenarioResult(scenario.ScenarioId, scenario.BaselineAsOfUtc,
                scenario.ModelVersion, Defaults(), [], 0, 0, 0, 0, 0, null, null,
                ForecastReadinessStates.InsufficientHistory, 0, 0, ["forecastScenarioCorrupt"]);
        }
    }

    private static ScenarioInputs Defaults() => new(0, 1, 7, 0);

    private static ScenarioRow ToRow(ForecastScenario scenario, ScenarioResult result) =>
        new(scenario.ScenarioId, scenario.Name, scenario.BaselineAsOfUtc,
            scenario.CreatedAtUtc, scenario.ModelVersion,
            ForecastJson.Deserialize<ScenarioInputs>(scenario.InputsJson) ?? Defaults(), result);

    private static Error? Validate(ScenarioInputs inputs)
    {
        if (inputs.AdditionalDailyOperations is < 0 or > 100)
            return Errors.Validation("Additional daily operations must be 0-100.");
        if (inputs.DurationMultiplier is < 0.5 or > 2.0)
            return Errors.Validation("Duration multiplier must be between 0.5 and 2.0.");
        if (inputs.HorizonDays is < 7 or > 30)
            return Errors.Validation("Scenario horizon must be 7-30 days.");
        if (inputs.ReduceBacklogPercent is < 0 or > 100)
            return Errors.Validation("Backlog reduction must be 0-100%.");
        return null;
    }
}
