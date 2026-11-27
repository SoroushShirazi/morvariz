// MP16: exact-version model comparison routes.

using DentalLab.Api.Errors;
using DentalLab.Api.Middleware;
using DentalLab.Application.Comparison;
using DentalLab.Domain.Common;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public static class ModelComparisonEndpoints
{
    public static IEndpointRouteBuilder MapModelComparison(this IEndpointRouteBuilder app)
    {
        var assets = app.MapGroup("/api/v1/assets").WithTags("Model Comparison").RequireAuthorization();

        assets.MapGet("/{assetId:guid}/mesh-comparisons", async (
                Guid assetId, ModelComparisonService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetWorkspaceAsync(ctx, assetId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetModelComparisonWorkspace").RequireAuthorization("perm:assets.read");

        assets.MapGet("/{assetId:guid}/mesh-comparisons/{comparisonId:guid}", async (
                Guid assetId, Guid comparisonId, ModelComparisonService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetAsync(ctx, comparisonId, ct);
                return outcome.IsSuccess && outcome.Value.TargetAssetId == assetId
                    ? Results.Ok(outcome.Value)
                    : outcome.IsSuccess
                        ? Fail(DomainErrors.NotFound("comparison", comparisonId.ToString()), http)
                        : Fail(outcome.Error, http);
            })
            .WithName("GetModelComparison").RequireAuthorization("perm:assets.read");

        assets.MapPost("/{assetId:guid}/mesh-comparisons", async (
                Guid assetId, CreateModelComparisonRequest dto, ModelComparisonService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.RunAsync(ctx, assetId, dto.ReferenceAssetId, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/assets/{assetId}/mesh-comparisons/{outcome.Value.ComparisonId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("RunModelComparison").RequireAuthorization("perm:design.upload");

        return app;
    }

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}

public sealed record CreateModelComparisonRequest(Guid ReferenceAssetId);
