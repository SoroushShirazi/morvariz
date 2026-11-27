// MP25: production forecasting API. Every response is typed and carries
// readiness, method, model version and limitations. No endpoint mutates a
// production record; scenarios and feedback are separate audit records.
// Route gates: tasks.read on the whole surface (the base forecast permission the
// services also enforce) plus cases.read where every code path needs it (delay risk).

using DentalLab.Api.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Middleware;
using DentalLab.Application.Forecasting;
using DentalLab.Domain.Common;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public static class ProductionForecastingEndpoints
{
    public static IEndpointRouteBuilder MapProductionForecasting(this IEndpointRouteBuilder app)
    {
        var orgs = app.MapGroup("/api/v1/orgs").WithTags("ProductionForecasting")
            .RequireAuthorization();

        orgs.MapGet("/{orgId:guid}/forecasting/readiness", async (
                Guid orgId, ForecastReadinessService service, HttpContext http,
                CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.GetAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ForecastReadiness").RequireAuthorization("perm:tasks.read");

        orgs.MapGet("/{orgId:guid}/forecasting/permissions", (Guid orgId, HttpContext http) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                return Results.Ok(new ForecastPermissions(
                    ctx.Has("tasks.read"), ctx.Has("cases.read"),
                    ctx.Has("tasks.read") && ctx.Has("cases.read")));
            })
            .WithName("ForecastPermissions").RequireAuthorization("perm:tasks.read");

        orgs.MapGet("/{orgId:guid}/forecasting/models", (
                Guid orgId, ForecastHistoryService service, HttpContext http) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = service.Models(ctx);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ForecastModels").RequireAuthorization("perm:tasks.read");

        orgs.MapGet("/{orgId:guid}/forecasting/coverage", async (
                Guid orgId, ForecastHistoryService service, HttpContext http,
                CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.CoverageAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ForecastCoverage").RequireAuthorization("perm:tasks.read");

        orgs.MapGet("/{orgId:guid}/forecasting/summary", async (
                Guid orgId, ForecastSummaryService service, HttpContext http,
                CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.GetAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ForecastSummary").RequireAuthorization("perm:tasks.read");

        orgs.MapGet("/{orgId:guid}/forecasting/monitoring", async (
                Guid orgId, ForecastMonitoringService service, HttpContext http,
                CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.GetAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ForecastMonitoring").RequireAuthorization("perm:tasks.read");

        orgs.MapPost("/{orgId:guid}/forecasting/runs", async (
                Guid orgId, ForecastRequest dto, VolumeForecastService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.GenerateAsync(ctx, dto.TargetKey, dto.HorizonDays, ct: ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GenerateForecastRun").RequireAuthorization("perm:tasks.read");

        orgs.MapGet("/{orgId:guid}/forecasting/runs", async (
                Guid orgId, ForecastHistoryService service, HttpContext http,
                string? targetKey = null, int take = 20, CancellationToken ct = default) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListRunsAsync(ctx, targetKey, take, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListForecastRuns").RequireAuthorization("perm:tasks.read");

        orgs.MapGet("/{orgId:guid}/forecasting/runs/{runId:guid}", async (
                Guid orgId, Guid runId, ForecastHistoryService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.GetRunAsync(ctx, runId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetForecastRun").RequireAuthorization("perm:tasks.read");

        orgs.MapGet("/{orgId:guid}/forecasting/candidates", async (
                Guid orgId, IndividualForecastService service, HttpContext http,
                CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.CandidatesAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ForecastIndividualCandidates").RequireAuthorization("perm:tasks.read");

        orgs.MapPost("/{orgId:guid}/forecasting/individual/{taskId:guid}", async (
                Guid orgId, Guid taskId, IndividualForecastService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.GenerateAsync(ctx, taskId, ct: ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ForecastIndividualTask").RequireAuthorization("perm:tasks.read");

        orgs.MapGet("/{orgId:guid}/forecasting/individual/{taskId:guid}/history", async (
                Guid orgId, Guid taskId, IndividualForecastService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.HistoryAsync(ctx, taskId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ForecastIndividualHistory").RequireAuthorization("perm:tasks.read");

        orgs.MapGet("/{orgId:guid}/forecasting/workcells", async (
                Guid orgId, WorkcellForecastService service, HttpContext http,
                CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.GetAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ForecastWorkcells").RequireAuthorization("perm:tasks.read");

        orgs.MapGet("/{orgId:guid}/forecasting/delay-risk", async (
                Guid orgId, DelayRiskForecastService service, HttpContext http,
                CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.GetAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ForecastDelayRisk")
            .RequireAuthorization("perm:tasks.read").RequireAuthorization("perm:cases.read");

        orgs.MapPost("/{orgId:guid}/forecasting/scenarios/run", async (
                Guid orgId, ScenarioInputs inputs, ScenarioForecastService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.RunAsync(ctx, inputs, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("RunForecastScenario").RequireAuthorization("perm:tasks.read");

        orgs.MapPost("/{orgId:guid}/forecasting/scenarios", async (
                Guid orgId, ScenarioSaveRequest dto, ScenarioForecastService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.SaveAsync(ctx, dto.Name, dto.Inputs, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/orgs/{orgId}/forecasting/scenarios", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("SaveForecastScenario").RequireAuthorization("perm:tasks.read");

        orgs.MapGet("/{orgId:guid}/forecasting/scenarios", async (
                Guid orgId, ScenarioForecastService service, HttpContext http,
                CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListForecastScenarios").RequireAuthorization("perm:tasks.read");

        orgs.MapPost("/{orgId:guid}/forecasting/feedback", async (
                Guid orgId, ForecastFeedbackRequest dto, ForecastHistoryService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.FeedbackAsync(ctx, dto, ct);
                return outcome.IsSuccess ? Results.Ok(new { recorded = true }) : Fail(outcome.Error, http);
            })
            .WithName("RecordForecastFeedback").RequireAuthorization("perm:tasks.read");

        return app;
    }

    private static Application.Identity.MembershipContext? Ctx(HttpContext http) =>
        MembershipAccess.GetContext(http);

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}

public sealed record ForecastRequest(string TargetKey, int HorizonDays);
