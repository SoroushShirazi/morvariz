// B69: personal workbench endpoints. All scoping is server-side (ctx user/org);
// the bucket allowlist + paging clamps mirror the asset/notification endpoints.

using DentalLab.Api.Errors;
using DentalLab.Api.Middleware;
using DentalLab.Api.Query;
using DentalLab.Application.Identity;
using DentalLab.Application.Workbench;
using DentalLab.Domain.Common;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public static class WorkbenchEndpoints
{
    public static IEndpointRouteBuilder MapWorkbench(this IEndpointRouteBuilder app)
    {
        var workbench = app.MapGroup("/api/v1/workbench").WithTags("Workbench").RequireAuthorization();

        workbench.MapGet("/overview", async (
                WorkbenchService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.GetOverviewAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("WorkbenchOverview");

        workbench.MapGet("/items", async (
                WorkbenchService service, HttpContext http,
                string bucket = "task-open", int page = 1, int pageSize = 25,
                CancellationToken ct = default) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.Forbidden(), http);
                (page, pageSize) = Paged.Of(page, pageSize);
                var outcome = await service.GetItemsAsync(ctx, bucket ?? "task-open",
                    page, pageSize, ct);
                return outcome.IsSuccess
                    ? Results.Ok(Paged.Of(outcome.Value.Items, outcome.Value.Total, page, pageSize))
                    : Fail(outcome.Error, http);
            })
            .WithName("WorkbenchItems");

        return app;
    }

    private static MembershipContext? Ctx(HttpContext http) =>
        MembershipAccess.GetContext(http);

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}
