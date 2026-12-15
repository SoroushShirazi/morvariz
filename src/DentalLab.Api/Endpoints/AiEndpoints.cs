// Batch 47: AI assistance endpoints. Read-only assistance; no mutations.
// Org anchor enforced before service calls; perm:ai.read for summaries,
// perm:ai.execute for automation advice. Never calls providers directly —
// all generation flows through LaboratoryCopilotService / AiAutomationAdvisor.

using DentalLab.Api.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Middleware;
using DentalLab.Api.RateLimiting;
using DentalLab.Application.AI;
using DentalLab.Application.Identity;
using DentalLab.Domain.Common;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public sealed record AutomationAdviseRequest(
    string PlainLanguage,
    string? ProposedTrigger,
    string[]? ProposedConditions,
    string[]? ProposedActions);

public static class AiEndpoints
{
    public static IEndpointRouteBuilder MapAi(this IEndpointRouteBuilder app)
    {
        var orgs = app.MapGroup("/api/v1/orgs").WithTags("AI").RequireAuthorization();

        orgs.MapGet("/{orgId:guid}/ai/workload-summary", async (
                Guid orgId, LaboratoryCopilotService copilot, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await copilot.SummarizeWorkloadAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(ToDto(outcome.Value)) : Fail(outcome.Error, http);
            })
            .WithName("GetAiWorkloadSummary").RequireAuthorization("perm:ai.read")
            .RequireRateLimiting(RateLimitPolicies.Expensive);

        orgs.MapGet("/{orgId:guid}/ai/cases/{caseId:guid}/explanation", async (
                Guid orgId, Guid caseId, LaboratoryCopilotService copilot, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await copilot.ExplainCaseAsync(ctx, caseId, ct);
                return outcome.IsSuccess ? Results.Ok(ToDto(outcome.Value)) : Fail(outcome.Error, http);
            })
            .WithName("GetAiCaseExplanation").RequireAuthorization("perm:ai.read")
            .RequireRateLimiting(RateLimitPolicies.Expensive);

        orgs.MapGet("/{orgId:guid}/ai/failures", async (
                Guid orgId, LaboratoryCopilotService copilot, HttpContext http, CancellationToken ct,
                int take = 5) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await copilot.ExplainFailuresAsync(ctx, take, ct);
                return outcome.IsSuccess ? Results.Ok(ToDto(outcome.Value)) : Fail(outcome.Error, http);
            })
            .WithName("GetAiFailureExplanation").RequireAuthorization("perm:ai.read")
            .RequireRateLimiting(RateLimitPolicies.Expensive);

        orgs.MapGet("/{orgId:guid}/ai/cases/{caseId:guid}/discussion-summary", async (
                Guid orgId, Guid caseId, LaboratoryCopilotService copilot, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await copilot.SummarizeDiscussionAsync(ctx, caseId, ct);
                return outcome.IsSuccess ? Results.Ok(ToDto(outcome.Value)) : Fail(outcome.Error, http);
            })
            .WithName("GetAiDiscussionSummary").RequireAuthorization("perm:ai.read")
            .RequireRateLimiting(RateLimitPolicies.Expensive);

        orgs.MapGet("/{orgId:guid}/ai/cases/{caseId:guid}/qc-explanation", async (
                Guid orgId, Guid caseId, LaboratoryCopilotService copilot, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await copilot.ExplainQcWorkflowAsync(ctx, caseId, ct);
                return outcome.IsSuccess ? Results.Ok(ToDto(outcome.Value)) : Fail(outcome.Error, http);
            })
            .WithName("GetAiQcExplanation").RequireAuthorization("perm:ai.read")
            .RequireRateLimiting(RateLimitPolicies.Expensive);

        orgs.MapPost("/{orgId:guid}/ai/automation-advice", async (
                Guid orgId, AutomationAdviseRequest dto, AiAutomationAdvisor advisor,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                if (dto.PlainLanguage is null || dto.PlainLanguage.Length > 2000)
                    return Fail(DomainErrors.Validation("plainLanguage is required (max 2000 chars)."), http);
                var outcome = await advisor.AdviseAsync(ctx, new AutomationDraftProposal(
                    dto.PlainLanguage,
                    dto.ProposedTrigger,
                    dto.ProposedConditions ?? [],
                    dto.ProposedActions ?? []), ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("PostAiAutomationAdvice").RequireAuthorization("perm:ai.execute")
            .RequireRateLimiting(RateLimitPolicies.Expensive);

        return app;
    }

    private static MembershipContext? Ctx(HttpContext http) => MembershipAccess.GetContext(http);

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);

    private static object ToDto(AiGroundedAnswer a) => new
    {
        useCase = a.UseCase,
        answerMarkdown = a.AnswerMarkdown,
        sources = a.Sources.Select(s => new { kind = s.Kind, id = s.Id, label = s.Label, occurredAtUtc = s.OccurredAtUtc }),
        limitations = a.Limitations,
        followUp = a.FollowUp,
        humanReviewWarning = a.HumanReviewWarning,
        dataAsOfUtc = a.DataAsOfUtc,
        generatedAtUtc = a.GeneratedAtUtc,
        provider = a.Provider,
        model = a.Model,
        confidence = a.Confidence,
    };
}
