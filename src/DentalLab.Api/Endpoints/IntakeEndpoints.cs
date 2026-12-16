// MP22: intake review API. Internal routes require cases.read; review/write
// routes require cases.update, decisions require orders.approve. Portal routes
// are clinic-scoped and expose only clarification data.

using DentalLab.Api.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Middleware;
using DentalLab.Api.Query;
using DentalLab.Api.RateLimiting;
using DentalLab.Application.Identity;
using DentalLab.Application.Intake;
using DentalLab.Domain.Common;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public sealed record IntakeRejectRequest(string Reason);

public static class IntakeEndpoints
{
    public static IEndpointRouteBuilder MapIntake(this IEndpointRouteBuilder app)
    {
        var orgs = app.MapGroup("/api/v1/orgs").WithTags("CaseIntake").RequireAuthorization();
        var portal = app.MapGroup("/api/v1/portal").WithTags("CaseIntake").RequireAuthorization();

        orgs.MapGet("/{orgId:guid}/intake", async (
                Guid orgId, string? q, string? status, int? page, int? pageSize,
                IntakeReviewService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var (p, ps) = Paged.Of(page ?? 1, pageSize ?? 50);
                var outcome = await service.ListAsync(ctx, q, status, p, ps, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListIntakeQueue").RequireAuthorization("perm:cases.read");

        orgs.MapGet("/{orgId:guid}/intake/{caseId:guid}", async (
                Guid orgId, Guid caseId, IntakeReviewService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.GetAsync(ctx, caseId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetIntakeDetail").RequireAuthorization("perm:cases.read");

        orgs.MapPost("/{orgId:guid}/intake/{caseId:guid}/analyze", async (
                Guid orgId, Guid caseId, IntakeAnalyzeRequest? dto,
                IntakeReviewService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.AnalyzeAsync(ctx, caseId, dto?.Reprocess ?? false, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("AnalyzeIntake").RequireAuthorization("perm:cases.update")
            .RequireRateLimiting(RateLimitPolicies.Expensive);

        orgs.MapPost("/{orgId:guid}/intake/{caseId:guid}/candidates/{candidateId:guid}/review", async (
                Guid orgId, Guid caseId, Guid candidateId, IntakeCandidateDecision dto,
                IntakeReviewService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ReviewCandidateAsync(ctx, caseId, candidateId, dto, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("ReviewIntakeCandidate").RequireAuthorization("perm:cases.update");

        orgs.MapPost("/{orgId:guid}/intake/{caseId:guid}/apply", async (
                Guid orgId, Guid caseId, IntakeApplyRequest dto,
                IntakeReviewService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ApplyAsync(ctx, caseId, dto, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("ApplyIntakeCorrections").RequireAuthorization("perm:cases.update");

        orgs.MapPost("/{orgId:guid}/intake/{caseId:guid}/clarify", async (
                Guid orgId, Guid caseId, IntakeClarifyRequest dto,
                IntakeReviewService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ClarifyAsync(ctx, caseId, dto, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("CreateIntakeClarification").RequireAuthorization("perm:cases.update");

        orgs.MapPost("/{orgId:guid}/intake/{caseId:guid}/clarifications/{id:guid}/resolve", async (
                Guid orgId, Guid caseId, Guid id, IntakeReviewService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ResolveClarificationAsync(ctx, caseId, id, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("ResolveIntakeClarification").RequireAuthorization("perm:cases.update");

        orgs.MapPost("/{orgId:guid}/intake/{caseId:guid}/accept", async (
                Guid orgId, Guid caseId, IntakeReviewService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.AcceptAsync(ctx, caseId, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("AcceptIntake").RequireAuthorization("perm:orders.approve");

        orgs.MapPost("/{orgId:guid}/intake/{caseId:guid}/reject", async (
                Guid orgId, Guid caseId, IntakeRejectRequest dto,
                IntakeReviewService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.RejectAsync(ctx, caseId, dto.Reason, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("RejectIntake").RequireAuthorization("perm:orders.approve");

        portal.MapGet("/cases/{caseId:guid}/intake", async (
                Guid caseId, PortalIntakeService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetMyAsync(ctx, caseId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetPortalIntake").RequireAuthorization("perm:portal.read");

        portal.MapPost("/cases/{caseId:guid}/intake/clarifications/{id:guid}/respond", async (
                Guid caseId, Guid id, IntakeClarifyResponseRequest dto,
                PortalIntakeService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.RespondAsync(ctx, caseId, id, dto.Response, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("RespondPortalIntakeClarification").RequireAuthorization("perm:portal.read");

        return app;
    }

    private static MembershipContext? Ctx(HttpContext http) => MembershipAccess.GetContext(http);

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}
