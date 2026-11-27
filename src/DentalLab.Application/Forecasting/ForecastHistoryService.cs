// MP25: forecast history, model transparency, coverage and feedback. Feedback
// is append-only evidence, never automatic training data.

using DentalLab.Application.Audit;
using DentalLab.Application.Forecasting.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Forecasting;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Forecasting;

public sealed class ForecastHistoryService(
    IForecastStore store,
    ForecastReadinessService readiness,
    IOrganizationStore orgs,
    IAuditWriter audit,
    IClock clock)
{
    public async Task<Result<IReadOnlyList<ForecastRunRow>>> ListRunsAsync(
        MembershipContext ctx, string? targetKey, int take, CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.read") && !ctx.Has("cases.read"))
            return Result<IReadOnlyList<ForecastRunRow>>.Fail(Errors.Forbidden());
        var rows = await store.ListRunsAsync(ctx.OrgId, targetKey, null, null,
            Math.Clamp(take, 1, 50), ct);
        return Result<IReadOnlyList<ForecastRunRow>>.Ok(ForecastJson.ToRows(rows));
    }

    public async Task<Result<ForecastRunDetail>> GetRunAsync(
        MembershipContext ctx, Guid runId, CancellationToken ct = default)
    {
        var run = await store.GetRunAsync(ctx.OrgId, runId, ct);
        if (run is null) return Result<ForecastRunDetail>.Fail(Errors.NotFound("forecast-run", runId.ToString()));
        if (!CanRead(ctx, run.TargetKey)) return Result<ForecastRunDetail>.Fail(Errors.Forbidden());
        var points = await store.ListPointsAsync(ctx.OrgId, runId, ct);
        return Result<ForecastRunDetail>.Ok(new ForecastRunDetail(
            ForecastJson.ToRows([run])[0],
            ForecastJson.ToPoints(points, VolumeForecastService.UnitFor(run.TargetKey))));
    }

    public Result<IReadOnlyList<ForecastModelInfo>> Models(MembershipContext ctx)
    {
        if (!ctx.Has("tasks.read") && !ctx.Has("cases.read"))
            return Result<IReadOnlyList<ForecastModelInfo>>.Fail(Errors.Forbidden());
        var limitations = new[]
        {
            "forecastBaselineOnly", "forecastNoMlModel", "forecastNoProvider",
            "forecastEmpiricalInterval", "forecastNoCalibration",
            "forecastUtcCalendar", "forecastNoCapacity",
        };
        var rows = new List<ForecastModelInfo>
        {
            new(ForecastModelCatalog.ModelKey, ForecastModelCatalog.ModelVersion,
                ForecastModelCatalog.Algorithm, ForecastModelCatalog.Status,
                ForecastTargets.All, limitations, false),
            new("cohort-duration-quantiles-v1", ForecastModelCatalog.ModelVersion,
                ForecastModelCatalog.IndividualAlgorithm, "active-deterministic-baseline",
                [ForecastTargets.IndividualRemaining, ForecastTargets.DelayRisk],
                [.. limitations, "forecastNoCausalClaim"], false),
            new("observed-throughput-backlog-v1", ForecastModelCatalog.ModelVersion,
                ForecastModelCatalog.ScenarioAlgorithm, "hypothetical-only",
                ["scenario"], [.. limitations, "forecastScenarioHypothetical"], false),
        };
        return Result<IReadOnlyList<ForecastModelInfo>>.Ok(rows);
    }

    public async Task<Result<IReadOnlyList<ForecastCoverage>>> CoverageAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        var rows = await readiness.GetAsync(ctx, ct);
        if (rows.IsFailure) return Result<IReadOnlyList<ForecastCoverage>>.Fail(rows.Error!);
        return Result<IReadOnlyList<ForecastCoverage>>.Ok(rows.Value.Select(r => new ForecastCoverage(
            r.TargetKey, r.SampleSize + r.MissingTimestamps, r.SampleSize,
            r.MissingTimestamps, r.InvalidOrder, r.State)).ToList());
    }

    public async Task<Result> FeedbackAsync(
        MembershipContext ctx, ForecastFeedbackRequest request, CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.read")) return Result.Fail(Errors.Forbidden());
        var org = await orgs.GetAsync(ctx.OrgId, ct);
        if (org is null) return Result.Fail(Errors.NotFound("organization", ctx.OrgId.ToString()));
        if (org.Status != OrgStatus.Active)
            return Result.Fail(Errors.Forbidden("This organization is suspended; feedback cannot be written."));
        if (!ForecastTargets.All.Contains(request.TargetKey))
            return Result.Fail(Errors.Validation("Unknown forecast target."));
        if (request.RunId.HasValue)
        {
            var run = await store.GetRunAsync(ctx.OrgId, request.RunId.Value, ct);
            if (run is null || run.TargetKey != request.TargetKey)
                return Result.Fail(Errors.NotFound("forecast-run", request.RunId.Value.ToString()));
        }
        var reason = string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim();
        if (reason is { Length: > 500 })
            return Result.Fail(Errors.Validation("Feedback reason is limited to 500 characters."));
        await store.AddFeedbackAsync(new ForecastFeedback
        {
            FeedbackId = Guid.NewGuid(), OrgId = ctx.OrgId, RunId = request.RunId,
            TargetKey = request.TargetKey, Helpful = request.Helpful, Reason = reason,
            CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = clock.UtcNow
        }, ct);
        await store.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            "forecast.feedback", "forecast-run", request.RunId?.ToString() ?? request.TargetKey,
            "success", detail: $"helpful={(request.Helpful ? "1" : "0")}", ct: ct);
        return Result.Ok();
    }

    private static bool CanRead(MembershipContext ctx, string targetKey) => targetKey switch
    {
        ForecastTargets.SubmittedCases or ForecastTargets.CompletedCases => ctx.Has("cases.read"),
        _ => ctx.Has("tasks.read")
    };
}
