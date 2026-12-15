// MP21: copilot HTTP surface. Every route is org-anchored and requires
// perm:ai.read. The question text is bounded server-side, no tool names or
// provider settings are accepted from the client, and there is no mutation
// endpoint.

using DentalLab.Api.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Middleware;
using DentalLab.Api.RateLimiting;
using DentalLab.Application.AI;
using DentalLab.Application.Identity;
using DentalLab.Domain.Common;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public static class CopilotEndpoints
{
    public static IEndpointRouteBuilder MapCopilot(this IEndpointRouteBuilder app)
    {
        var orgs = app.MapGroup("/api/v1/orgs").WithTags("Copilot").RequireAuthorization();

        orgs.MapPost("/{orgId:guid}/copilot/ask", async (
                Guid orgId, CopilotAskRequest dto, CopilotService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.AskAsync(ctx, dto, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("AskCopilot").RequireAuthorization("perm:ai.read")
            .RequireRateLimiting(RateLimitPolicies.Expensive);

        orgs.MapGet("/{orgId:guid}/copilot/capabilities", (
                Guid orgId, string? lang, CopilotService service, HttpContext http) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = service.GetCapabilities(ctx, lang);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetCopilotCapabilities").RequireAuthorization("perm:ai.read");

        orgs.MapPost("/{orgId:guid}/copilot/feedback", async (
                Guid orgId, CopilotFeedbackRequest dto, CopilotService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.RecordFeedbackAsync(ctx, dto, ct);
                return outcome.IsSuccess ? Results.NoContent() : Fail(outcome.Error, http);
            })
            .WithName("PostCopilotFeedback").RequireAuthorization("perm:ai.read");

        return app;
    }

    private static MembershipContext? Ctx(HttpContext http) => MembershipAccess.GetContext(http);

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}
