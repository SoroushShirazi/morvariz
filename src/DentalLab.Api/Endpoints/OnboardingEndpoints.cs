// 2026-11-12: onboarding checklist driven by real system state.

using DentalLab.Api.Errors;
using DentalLab.Api.Middleware;
using DentalLab.Application.Identity;
using DentalLab.Application.Onboarding;
using DentalLab.Domain.Common;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public static class OnboardingEndpoints
{
    public static IEndpointRouteBuilder MapOnboarding(this IEndpointRouteBuilder app)
    {
        var orgs = app.MapGroup("/api/v1/orgs/{orgId:guid}")
            .WithTags("Onboarding")
            .RequireAuthorization();

        orgs.MapGet("/onboarding-checklist", async (
                Guid orgId, OnboardingService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var result = await service.GetChecklistAsync(ctx, ct);
                return Results.Ok(result);
            })
            .WithName("GetOnboardingChecklist")
            .RequireAuthorization("perm:organization.manage");

        return app;
    }

    private static Application.Identity.MembershipContext? Ctx(HttpContext http) =>
        MembershipAccess.GetContext(http);

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}
