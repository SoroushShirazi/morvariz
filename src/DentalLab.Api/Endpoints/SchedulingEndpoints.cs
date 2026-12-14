// Phase 30: scheduling APIs. Every route is organization scoped and
// authorization is enforced in the service. This API never mutates production
// execution records; it only manages schedule plans and allocations.

using DentalLab.Api.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Middleware;
using DentalLab.Application.Scheduling;
using DentalLab.Domain.Common;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public static class SchedulingEndpoints
{
    public static IEndpointRouteBuilder MapScheduling(this IEndpointRouteBuilder app)
    {
        var orgs = app.MapGroup("/api/v1/orgs").WithTags("Production Scheduling").RequireAuthorization();

        orgs.MapGet("/{orgId:guid}/scheduling/plans", async (
                Guid orgId, SchedulingService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListSchedules").RequireAuthorization("perm:scheduling.read");

        orgs.MapPost("/{orgId:guid}/scheduling/plans", async (
                Guid orgId, SchedulingPlanInput dto, SchedulingService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.CreateAsync(ctx, dto, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/orgs/{orgId}/scheduling/plans/{outcome.Value.PlanId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("CreateSchedule").RequireAuthorization("perm:scheduling.manage");

        orgs.MapGet("/{orgId:guid}/scheduling/plans/{planId:guid}", async (
                Guid orgId, Guid planId, SchedulingService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.GetAsync(ctx, planId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetSchedule").RequireAuthorization("perm:scheduling.read");

        orgs.MapPost("/{orgId:guid}/scheduling/plans/{planId:guid}/optimize", async (
                Guid orgId, Guid planId, SchedulingService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.OptimizeAsync(ctx, planId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("OptimizeSchedule").RequireAuthorization("perm:scheduling.manage");

        orgs.MapPost("/{orgId:guid}/scheduling/plans/{planId:guid}/allocations/{allocationId:guid}/move", async (
                Guid orgId, Guid planId, Guid allocationId, SchedulingMoveRequest dto,
                SchedulingService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.MoveAsync(ctx, planId, allocationId, dto, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("MoveScheduleAllocation").RequireAuthorization("perm:scheduling.manage");

        orgs.MapPost("/{orgId:guid}/scheduling/plans/{planId:guid}/allocations/{allocationId:guid}/lock", async (
                Guid orgId, Guid planId, Guid allocationId, bool? locked, string? expectedRowVersion,
                SchedulingService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.LockAsync(ctx, planId, allocationId, locked ?? true, expectedRowVersion, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("LockScheduleAllocation").RequireAuthorization("perm:scheduling.manage");

        orgs.MapPost("/{orgId:guid}/scheduling/plans/{planId:guid}/submit", async (
                Guid orgId, Guid planId, string? expectedRowVersion, SchedulingService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.SubmitAsync(ctx, planId, expectedRowVersion, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("SubmitSchedule").RequireAuthorization("perm:scheduling.manage");

        orgs.MapPost("/{orgId:guid}/scheduling/plans/{planId:guid}/decision", async (
                Guid orgId, Guid planId, SchedulingDecisionInput dto, SchedulingService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.DecideAsync(ctx, planId, dto, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("DecideSchedule").RequireAuthorization("perm:scheduling.approve");

        orgs.MapPost("/{orgId:guid}/scheduling/plans/{planId:guid}/publish", async (
                Guid orgId, Guid planId, string? expectedRowVersion, SchedulingService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.PublishAsync(ctx, planId, expectedRowVersion, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("PublishSchedule").RequireAuthorization("perm:scheduling.publish");

        orgs.MapPost("/{orgId:guid}/scheduling/plans/{planId:guid}/scenario", async (
                Guid orgId, Guid planId, SchedulingScenarioRequest dto, SchedulingService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ScenarioAsync(ctx, planId, dto, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("SimulateScheduleScenario").RequireAuthorization("perm:scheduling.read");

        orgs.MapGet("/{orgId:guid}/scheduling/plans/{planId:guid}/variance", async (
                Guid orgId, Guid planId, SchedulingService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.VarianceAsync(ctx, planId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ScheduleVariance").RequireAuthorization("perm:scheduling.read");

        return app;
    }

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}
