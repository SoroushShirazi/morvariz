// CAD/CAM production visualization API: read-only composition endpoints.
// Authorization is explicit at the route (tasks.read) and re-checked in the
// service; every related section is additionally scoped by the caller's own
// permissions. No write endpoints are introduced.

using DentalLab.Api.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Middleware;
using DentalLab.Application.Cases;
using DentalLab.Application.Identity;
using DentalLab.Domain.Common;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public static class ProductionVisualizationEndpoints
{
    public static IEndpointRouteBuilder MapProductionVisualization(this IEndpointRouteBuilder app)
    {
        var orgs = app.MapGroup("/api/v1/orgs").WithTags("Production").RequireAuthorization();

        orgs.MapGet("/{orgId:guid}/production/visualization", async (
                Guid orgId, ProductionVisualizationService service, HttpContext http,
                string? q = null, string? status = null, string? kind = null,
                string? priority = null, Guid? assignedTo = null, Guid? workcellId = null,
                Guid? equipmentId = null, string? sort = null, int page = 1, int pageSize = 25,
                CancellationToken ct = default) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListAsync(
                    ctx, orgId, q, status, kind, priority, assignedTo,
                    workcellId, equipmentId, sort, page, pageSize, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ProductionVisualization")
            .RequireAuthorization("perm:tasks.read");

        orgs.MapGet("/{orgId:guid}/production/visualization/jobs/{taskId:guid}", async (
                Guid orgId, Guid taskId, ProductionVisualizationService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.GetAsync(ctx, orgId, taskId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ProductionVisualizationJob")
            .RequireAuthorization("perm:tasks.read");

        return app;
    }

    private static MembershipContext? Ctx(HttpContext http) => MembershipAccess.GetContext(http);

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}
