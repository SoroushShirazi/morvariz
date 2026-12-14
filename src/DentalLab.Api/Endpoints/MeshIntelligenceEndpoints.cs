// MP14: Advanced Mesh Intelligence routes.
// Asset-scoped authorization; reads require assets.read, analysis/review writes
// require design.upload (existing technical-work permission). No source bytes are
// modified; analysis persists immutable rows keyed to exact asset versions.
using DentalLab.Api.Errors;
using DentalLab.Api.Middleware;
using DentalLab.Application.Mesh;
using DentalLab.Domain.Common;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public static class MeshIntelligenceEndpoints
{
    public static IEndpointRouteBuilder MapMeshIntelligence(this IEndpointRouteBuilder app)
    {
        var assets = app.MapGroup("/api/v1/assets").WithTags("Mesh Intelligence").RequireAuthorization();

        assets.MapGet("/{assetId:guid}/mesh-analysis", async (
                Guid assetId, MeshAnalysisService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetHistoryAsync(ctx, assetId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListMeshAnalyses").RequireAuthorization("perm:assets.read");

        assets.MapGet("/{assetId:guid}/mesh-analysis/{analysisId:guid}", async (
                Guid assetId, Guid analysisId, MeshAnalysisService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetAsync(ctx, assetId, analysisId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetMeshAnalysis").RequireAuthorization("perm:assets.read");

        assets.MapPost("/{assetId:guid}/mesh-analysis", async (
                Guid assetId, MeshAnalysisService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.RunAsync(ctx, assetId, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/assets/{assetId}/mesh-analysis/{outcome.Value.AnalysisId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("RunMeshAnalysis").RequireAuthorization("perm:design.upload");

        assets.MapPatch("/{assetId:guid}/mesh-analysis/{analysisId:guid}/findings/{findingId:guid}", async (
                Guid assetId, Guid analysisId, Guid findingId, ReviewMeshFindingRequest dto,
                MeshAnalysisService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ReviewFindingAsync(ctx, assetId, analysisId, findingId,
                    dto.Disposition, dto.Note, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ReviewMeshFinding").RequireAuthorization("perm:design.upload");

        assets.MapPost("/{assetId:guid}/mesh-analysis/{analysisId:guid}/derived", async (
                Guid assetId, Guid analysisId, CreateMeshDerivedRequest dto,
                MeshAnalysisService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.CreateDerivedAsync(ctx, assetId, analysisId, dto.Operation, ct);
                return outcome.IsSuccess
                    ? Results.Json(outcome.Value, statusCode: StatusCodes.Status201Created)
                    : Fail(outcome.Error, http);
            })
            .WithName("CreateMeshDerivedAsset").RequireAuthorization("perm:assets.upload");

        return app;
    }

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}

public sealed record ReviewMeshFindingRequest(string? Disposition, string? Note);
public sealed record CreateMeshDerivedRequest(string Operation);
