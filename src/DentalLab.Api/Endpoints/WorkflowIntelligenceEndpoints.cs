// MP23: workflow intelligence read API + append-only human insight review.
// Organization ownership is checked at the route and re-checked in the
// service; no workflow/case/task mutation endpoint exists here.

using DentalLab.Api.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Middleware;
using DentalLab.Api.Query;
using DentalLab.Application.Identity;
using DentalLab.Application.Workflows;
using DentalLab.Domain.Common;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public static class WorkflowIntelligenceEndpoints
{
    public static IEndpointRouteBuilder MapWorkflowIntelligence(this IEndpointRouteBuilder app)
    {
        var orgs = app.MapGroup("/api/v1/orgs")
            .WithTags("WorkflowIntelligence").RequireAuthorization();

        orgs.MapGet("/{orgId:guid}/workflow-intelligence/overview", async (
                Guid orgId, string? workflow, int days, WorkflowIntelligenceService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.GetOverviewAsync(ctx, workflow, days <= 0 ? 30 : days, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("WorkflowIntelligenceOverview");

        orgs.MapGet("/{orgId:guid}/workflow-intelligence/instances", async (
                Guid orgId, string? workflow, string? status, string? kind,
                string? assignedTo, string? workcell, string? q, int page, int pageSize,
                int days, WorkflowIntelligenceService service, HttpContext http,
                CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                (page, pageSize) = Paged.Of(page, pageSize, max: 100);
                var outcome = await service.ListInstancesAsync(
                    ctx, workflow, status, kind, assignedTo, workcell, q,
                    page, pageSize,
                    days <= 0 ? 30 : days, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("WorkflowIntelligenceInstances");

        orgs.MapPost("/{orgId:guid}/workflow-intelligence/insights/review", async (
                Guid orgId, WorkflowInsightReviewRequest dto,
                WorkflowIntelligenceService service, HttpContext http,
                CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ReviewInsightAsync(ctx, dto, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ReviewWorkflowInsight");

        return app;
    }

    private static MembershipContext? Ctx(HttpContext http) => MembershipAccess.GetContext(http);

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}
