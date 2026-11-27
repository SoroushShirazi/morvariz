// MP26: quality-intelligence API. Reads are analytical and tenant-scoped;
// the only write is a human review of an insight (never a quality record).

using DentalLab.Api.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Middleware;
using DentalLab.Application.QualityIntelligence;
using DentalLab.Domain.Common;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public static class QualityIntelligenceEndpoints
{
    public static IEndpointRouteBuilder MapQualityIntelligence(this IEndpointRouteBuilder app)
    {
        var orgs = app.MapGroup("/api/v1/orgs").WithTags("QualityIntelligence")
            .RequireAuthorization();

        orgs.MapGet("/{orgId:guid}/quality-intelligence/metrics", (Guid orgId, HttpContext http) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                if (!ctx.Has("quality.read")) return Fail(DomainErrors.Forbidden(), http);
                return Results.Ok(QualityMetricCatalog.All);
            })
            .WithName("QualityIntelligenceMetrics");

        orgs.MapGet("/{orgId:guid}/quality-intelligence/report", async (
                Guid orgId, int? days, QualityPatternService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.GetReportAsync(ctx, days ?? QualityPatternService.DefaultDays, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("QualityIntelligenceReport").RequireAuthorization("perm:quality.read");

        orgs.MapPost("/{orgId:guid}/quality-intelligence/insights/review", async (
                Guid orgId, QualityInsightReviewRequest dto, QualityInsightReviewService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ReviewAsync(ctx, dto, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ReviewQualityInsight").RequireAuthorization("perm:quality.inspect");

        return app;
    }

    private static Application.Identity.MembershipContext? Ctx(HttpContext http) =>
        MembershipAccess.GetContext(http);

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}
