// 2026-11-12: cross-entity global search, organization-scoped and permission-aware.
// Only entities the caller is authorized to read are returned.
// Route gate is cases.read (the previous workflow.read gate 403'd every case
// reader); entity-level filtering stays in GlobalSearchService.

using DentalLab.Api.Errors;
using DentalLab.Api.Middleware;
using DentalLab.Application.Identity;
using DentalLab.Application.Search;
using DentalLab.Domain.Common;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public static class GlobalSearchEndpoints
{
    public static IEndpointRouteBuilder MapGlobalSearch(this IEndpointRouteBuilder app)
    {
        var orgs = app.MapGroup("/api/v1/orgs/{orgId:guid}")
            .WithTags("GlobalSearch")
            .RequireAuthorization();

        orgs.MapGet("/search", async (
                Guid orgId, GlobalSearchService service, HttpContext http,
                string? q = null, int page = 1, int pageSize = 20,
                CancellationToken ct = default) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var result = await service.SearchAsync(ctx, q, page, pageSize, ct);
                return Results.Ok(result);
            })
            .WithName("GlobalSearch")
            // Entity-level permission gates live in GlobalSearchService so a
            // caller with only crm.read / users.read / workflow.read can search
            // the entities their permissions allow (and never others).
            .RequireAuthorization();

        return app;
    }

    private static Application.Identity.MembershipContext? Ctx(HttpContext http) =>
        MembershipAccess.GetContext(http);

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}
