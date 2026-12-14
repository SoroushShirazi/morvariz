// Phase 29: Production Control Tower read APIs. Every route is organization
// scoped; branch scope is resolved or rejected server-side (never trusted from
// the client). No write route exists.

using DentalLab.Api.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Middleware;
using DentalLab.Application.ProductionControl;
using DentalLab.Domain.Common;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public static class ProductionControlEndpoints
{
    public static IEndpointRouteBuilder MapProductionControl(this IEndpointRouteBuilder app)
    {
        var orgs = app.MapGroup("/api/v1/orgs").WithTags("Production Control").RequireAuthorization();

        orgs.MapGet("/{orgId:guid}/production-control/overview", async (
                Guid orgId, ProductionControlService service, HttpContext http,
                Guid? branchId = null, int dueSoonDays = 0, int days = 0,
                CancellationToken ct = default) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.GetOverviewAsync(ctx, branchId, dueSoonDays, days, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ProductionControlOverview")
            .RequireAuthorization("perm:tasks.read");

        orgs.MapGet("/{orgId:guid}/production-control/work-items", async (
                Guid orgId, ProductionControlService service, HttpContext http,
                string? state = null, string? search = null, Guid? branchId = null,
                int dueSoonDays = 0, int days = 0, int page = 1, int pageSize = 25,
                CancellationToken ct = default) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListWorkItemsAsync(
                    ctx, state, search, branchId, dueSoonDays, days, page, pageSize, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ProductionControlWorkItems")
            .RequireAuthorization("perm:tasks.read");

        orgs.MapGet("/{orgId:guid}/production-control/cases", async (
                Guid orgId, ProductionControlService service, HttpContext http,
                string? state = null, string? search = null, Guid? branchId = null,
                int page = 1, int pageSize = 25, CancellationToken ct = default) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListCasesAsync(ctx, state, search, branchId, page, pageSize, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ProductionControlCases")
            .RequireAuthorization("perm:tasks.read");

        orgs.MapGet("/{orgId:guid}/production-control/export", async (
                Guid orgId, ProductionControlService service, HttpContext http,
                string? grain = null, string? state = null, string? search = null,
                Guid? branchId = null, int dueSoonDays = 0, int days = 0,
                CancellationToken ct = default) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ExportAsync(ctx, grain, state, search, branchId, dueSoonDays, days, ct);
                return outcome.IsSuccess
                    ? Results.File(outcome.Value.Content, outcome.Value.ContentType, outcome.Value.FileName)
                    : Fail(outcome.Error, http);
            })
            .WithName("ProductionControlExport")
            .RequireAuthorization("perm:production.export");

        return app;
    }

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}
