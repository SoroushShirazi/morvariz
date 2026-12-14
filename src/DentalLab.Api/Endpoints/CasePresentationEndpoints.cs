// Interactive dental case presentation endpoints. Internal and clinic routes are
// deliberately separate: each fixes its audience and its authorization policy,
// so a frontend toggle can never widen access.

using DentalLab.Api.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Middleware;
using DentalLab.Application.Cases;
using DentalLab.Application.Identity;
using DentalLab.Domain.Common;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public static class CasePresentationEndpoints
{
    public static IEndpointRouteBuilder MapCasePresentation(this IEndpointRouteBuilder app)
    {
        var orgs = app.MapGroup("/api/v1/orgs").WithTags("CasePresentation").RequireAuthorization();
        var portal = app.MapGroup("/api/v1/portal").WithTags("CasePresentation").RequireAuthorization();

        orgs.MapGet("/{orgId:guid}/cases/{caseId:guid}/presentation", async (
                Guid orgId, Guid caseId, CasePresentationService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.GetInternalAsync(ctx, caseId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("CasePresentationInternal")
            .RequireAuthorization("perm:cases.read");

        portal.MapGet("/cases/{caseId:guid}/presentation", async (
                Guid caseId, CasePresentationService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetClinicAsync(ctx, caseId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("CasePresentationClinic")
            .RequireAuthorization("perm:portal.read");

        return app;
    }

    private static MembershipContext? Ctx(HttpContext http) => MembershipAccess.GetContext(http);

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}
