// 2026-11-12: active role context (display-only). It never grants or removes a
// server-side permission; authorization always comes from the full role set.
// Reads/writes are self-service (own membership) or users.manage at the service
// layer — the same honesty contract as the home-layout endpoints (G41:
// authenticated only, no route perm). Role ids are validated: the role must
// exist in the org AND be held by the member.

using DentalLab.Api.Errors;
using DentalLab.Api.Middleware;
using DentalLab.Application.Identity;
using DentalLab.Domain.Common;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public sealed record SetRoleContextRequest(Guid? RoleId);

public static class RoleContextEndpoints
{
    public static IEndpointRouteBuilder MapRoleContext(this IEndpointRouteBuilder app)
    {
        var orgs = app.MapGroup("/api/v1/orgs/{orgId:guid}")
            .WithTags("RoleContext")
            .RequireAuthorization();

        orgs.MapGet("/members/{membershipId:guid}/role-context", async (
                Guid orgId, Guid membershipId, HomeLayoutService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.GetAsync(ctx, membershipId, ct);
                return outcome.IsSuccess ? Results.Ok(new { outcome.Value.ActiveRoleId }) : Fail(outcome.Error, http);
            })
            .WithName("GetRoleContext");

        orgs.MapPut("/members/{membershipId:guid}/role-context", async (
                Guid orgId, Guid membershipId, SetRoleContextRequest? input, HomeLayoutService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.SetActiveRoleAsync(ctx, membershipId, input?.RoleId, ct);
                return outcome.IsSuccess ? Results.Ok(new { outcome.Value.ActiveRoleId }) : Fail(outcome.Error, http);
            })
            .WithName("SetRoleContext");

        orgs.MapGet("/members/{membershipId:guid}/roles", async (
                Guid orgId, Guid membershipId, HomeLayoutService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListMemberRolesAsync(ctx, membershipId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListMemberRoles");

        return app;
    }

    private static Application.Identity.MembershipContext? Ctx(HttpContext http) =>
        MembershipAccess.GetContext(http);

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}
