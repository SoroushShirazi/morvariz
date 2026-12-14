// G48: reliability + recovery center endpoint. Read-only, non-destructive, gated
// by audit.read. The org route segment is the authorization anchor (mismatch is
// Forbidden); the service scopes every figure to the caller's org. Backup is
// honestly reported as unverified — no restore is ever triggered here.

using DentalLab.Api.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Middleware;
using DentalLab.Application.Identity;
using DentalLab.Application.Ops;
using DentalLab.Domain.Common;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public static class OpsEndpoints
{
    public static IEndpointRouteBuilder MapOps(this IEndpointRouteBuilder app)
    {
        var orgs = app.MapGroup("/api/v1/orgs").WithTags("Ops").RequireAuthorization();

        orgs.MapGet("/{orgId:guid}/ops/health", async (
                Guid orgId, OpsService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                if (ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.HealthAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetOpsHealth").RequireAuthorization("perm:audit.read");

        return app;
    }

    private static MembershipContext? Ctx(HttpContext http) => MembershipAccess.GetContext(http);

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}
