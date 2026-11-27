// MP27: Knowledge Assistant API. All routes are organization-scoped and
// require knowledge.read; source snippets additionally require assets.download
// inside the application service. Every result is evidence-derived; there is
// no external model or arbitrary query surface.

using DentalLab.Api.Authorization;
using DentalLab.Api.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Middleware;
using DentalLab.Api.RateLimiting;
using DentalLab.Application.KnowledgeAssistant;
using DentalLab.Domain.Common;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public static class KnowledgeAssistantEndpoints
{
    public static IEndpointRouteBuilder MapKnowledgeAssistant(this IEndpointRouteBuilder app)
    {
        var orgs = app.MapGroup("/api/v1/orgs").WithTags("Knowledge Assistant")
            .RequireAuthorization();

        orgs.MapGet("/{orgId:guid}/knowledge-assistant/capabilities", (
                Guid orgId, KnowledgeAssistantService service, HttpContext http) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = service.GetCapability(ctx);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("KnowledgeAssistantCapabilities")
            .RequireAuthorization("perm:knowledge.read");

        orgs.MapPost("/{orgId:guid}/knowledge-assistant/search", async (
                Guid orgId, DentalLab.Api.KnowledgeAssistant.KnowledgeQueryRequest dto,
                KnowledgeAssistantService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.SearchAsync(ctx, new KnowledgeSearchRequest(
                    dto.Query, dto.SourceKind, dto.VerifiedOnly, dto.ManufacturerId, dto.ProductId), ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("SearchKnowledgeAssistant")
            .RequireAuthorization("perm:knowledge.read")
            .RequireRateLimiting(RateLimitPolicies.AiAsk)
            .AddEndpointFilter<ValidationFilter<DentalLab.Api.KnowledgeAssistant.KnowledgeQueryRequest>>();

        orgs.MapPost("/{orgId:guid}/knowledge-assistant/ask", async (
                Guid orgId, DentalLab.Api.KnowledgeAssistant.KnowledgeQueryRequest dto,
                KnowledgeAssistantService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.AskAsync(ctx, new KnowledgeAskRequest(
                    dto.Query, dto.SourceKind, dto.VerifiedOnly, dto.ManufacturerId, dto.ProductId), ct);
                if (outcome.IsFailure) return Fail(outcome.Error, http);
                // No evidence is an honest no-grounded-answer outcome, never a
                // successful empty answer. The UI also runs SearchAsync so any
                // accessible (but unverified) sources remain visible beside
                // this typed problem state.
                if (outcome.Value.Status == KnowledgeAnswerStatus.Insufficient)
                    return Fail(DomainErrors.AiKnowledgeEmpty(), http);
                if (outcome.Value.Status == KnowledgeAnswerStatus.UnverifiedOnly)
                    return Fail(DomainErrors.AiUngroundedAnswer(), http);
                return Results.Ok(outcome.Value);
            })
            .WithName("AskKnowledgeAssistant")
            .RequireAuthorization("perm:knowledge.read")
            .RequireRateLimiting(RateLimitPolicies.AiAsk)
            .AddEndpointFilter<ValidationFilter<DentalLab.Api.KnowledgeAssistant.KnowledgeQueryRequest>>();

        orgs.MapGet("/{orgId:guid}/knowledge-assistant/citations/{citationId}", async (
                Guid orgId, string citationId, KnowledgeAssistantService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ResolveCitationAsync(ctx, citationId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ResolveKnowledgeCitation")
            .RequireAuthorization("perm:knowledge.read");

        orgs.MapPost("/{orgId:guid}/knowledge-assistant/compare", async (
                Guid orgId, DentalLab.Api.KnowledgeAssistant.KnowledgeCompareRequestDto dto,
                KnowledgeAssistantService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.CompareAsync(ctx,
                    new KnowledgeCompareRequest(dto.LeftDocumentId, dto.RightDocumentId), ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("CompareKnowledgeRevisions")
            .RequireAuthorization("perm:knowledge.read")
            .RequireRateLimiting(RateLimitPolicies.AiAsk)
            .AddEndpointFilter<ValidationFilter<DentalLab.Api.KnowledgeAssistant.KnowledgeCompareRequestDto>>();

        orgs.MapPost("/{orgId:guid}/knowledge-assistant/feedback", async (
                Guid orgId, DentalLab.Api.KnowledgeAssistant.KnowledgeFeedbackRequestDto dto,
                KnowledgeFeedbackService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.SubmitAsync(ctx, new KnowledgeFeedbackInput(
                    dto.Query, dto.AnswerStatus, dto.Category, dto.Comment,
                    dto.CitationIds ?? []), ct);
                return outcome.IsSuccess
                    ? Results.Created(
                        $"/api/v1/orgs/{orgId}/knowledge-assistant/feedback/{outcome.Value.FeedbackId}",
                        outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("SubmitKnowledgeFeedback")
            .RequireAuthorization("perm:knowledge.read")
            .AddEndpointFilter<ValidationFilter<DentalLab.Api.KnowledgeAssistant.KnowledgeFeedbackRequestDto>>();

        return app;
    }

    private static Application.Identity.MembershipContext? Ctx(HttpContext http) =>
        MembershipAccess.GetContext(http);

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}
