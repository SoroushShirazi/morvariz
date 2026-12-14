// MP15: precision measurement routes. They extend the existing case-scoped
// measurement authority (design.read / design.upload); the asset must be attached
// to the case, so cross-case and cross-org ids remain blind 404s.

using DentalLab.Api.Errors;
using DentalLab.Api.Middleware;
using DentalLab.Application.Studio;
using DentalLab.Domain.Common;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public static class PrecisionMeasurementEndpoints
{
    public static IEndpointRouteBuilder MapPrecisionMeasurements(this IEndpointRouteBuilder app)
    {
        var cases = app.MapGroup("/api/v1/cases").WithTags("Precision Measurement").RequireAuthorization();

        cases.MapGet("/{caseId:guid}/precision-measurements", async (
                Guid caseId, Guid? assetId, PrecisionMeasurementService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                if (!assetId.HasValue) return Fail(DomainErrors.Validation("assetId is required."), http);
                var outcome = await service.GetWorkspaceAsync(ctx, caseId, assetId.Value, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetPrecisionMeasurementWorkspace").RequireAuthorization("perm:design.read");

        cases.MapGet("/{caseId:guid}/precision-measurements/{measurementId:guid}", async (
                Guid caseId, Guid measurementId, PrecisionMeasurementService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetAsync(ctx, caseId, measurementId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetPrecisionMeasurement").RequireAuthorization("perm:design.read");

        cases.MapPost("/{caseId:guid}/precision-measurements", async (
                Guid caseId, CreatePrecisionMeasurementRequest dto, PrecisionMeasurementService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.CreateAsync(ctx, caseId, new PrecisionMeasurementInput(
                    dto.Type, dto.AssetId, dto.Name, dto.Note, dto.FeatureKey, dto.Tooth,
                    (dto.Anchors ?? []).Select(a => new PrecisionMeasurementAnchor(a.X, a.Y, a.Z, a.FaceIndex)).ToList()), ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/cases/{caseId}/precision-measurements/{outcome.Value.MeasurementId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("CreatePrecisionMeasurement").RequireAuthorization("perm:design.upload");

        cases.MapPatch("/{caseId:guid}/precision-measurements/{measurementId:guid}", async (
                Guid caseId, Guid measurementId, UpdatePrecisionMeasurementRequest dto,
                PrecisionMeasurementService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.UpdateMetadataAsync(ctx, caseId, measurementId,
                    dto.Name, dto.Note, dto.FeatureKey, dto.Tooth, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("UpdatePrecisionMeasurement").RequireAuthorization("perm:design.upload");

        cases.MapPost("/{caseId:guid}/precision-measurements/{measurementId:guid}/archive", async (
                Guid caseId, Guid measurementId, PrecisionMeasurementService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ArchiveAsync(ctx, caseId, measurementId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ArchivePrecisionMeasurement").RequireAuthorization("perm:design.upload");

        cases.MapPost("/{caseId:guid}/precision-measurements/compare", async (
                Guid caseId, ComparePrecisionMeasurementsRequest dto, PrecisionMeasurementService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.CompareAsync(ctx, caseId, dto.EarlierId, dto.LaterId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ComparePrecisionMeasurements").RequireAuthorization("perm:design.read");

        cases.MapPost("/{caseId:guid}/precision-measurements/section", async (
                Guid caseId, PrecisionSectionRequest dto, PrecisionMeasurementService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ComputeSectionAsync(ctx, caseId, dto, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ComputePrecisionSection").RequireAuthorization("perm:design.read");

        cases.MapPost("/{caseId:guid}/precision-measurements/section-axis", async (
                Guid caseId, PrecisionAxisSectionRequest dto, PrecisionMeasurementService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ComputeAxisSectionAsync(ctx, caseId, dto, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ComputePrecisionAxisSection").RequireAuthorization("perm:design.read");

        cases.MapPost("/{caseId:guid}/precision-measurements/surface-path", async (
                Guid caseId, PrecisionSurfacePathRequest dto, PrecisionMeasurementService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ComputeSurfacePathAsync(ctx, caseId, dto.AssetId,
                    dto.AX, dto.AY, dto.AZ, dto.BX, dto.BY, dto.BZ, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ComputePrecisionSurfacePath").RequireAuthorization("perm:design.read");

        cases.MapPost("/{caseId:guid}/precision-measurements/unit-declaration", async (
                Guid caseId, PrecisionUnitDeclarationRequest dto, PrecisionMeasurementService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.DeclareUnitAsync(ctx, caseId, dto.AssetId, dto.Unit, dto.Note, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("DeclarePrecisionUnit").RequireAuthorization("perm:design.upload");

        return app;
    }

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}

public sealed record PrecisionAnchorRequest(double X, double Y, double Z, int? FaceIndex = null);

public sealed record CreatePrecisionMeasurementRequest(
    string Type,
    Guid AssetId,
    string? Name,
    string? Note,
    string? FeatureKey,
    string? Tooth,
    PrecisionAnchorRequest[]? Anchors);

public sealed record UpdatePrecisionMeasurementRequest(
    string? Name, string? Note, string? FeatureKey, string? Tooth);

public sealed record ComparePrecisionMeasurementsRequest(Guid EarlierId, Guid LaterId);

public sealed record PrecisionSurfacePathRequest(
    Guid AssetId, double AX, double AY, double AZ, double BX, double BY, double BZ);

public sealed record PrecisionUnitDeclarationRequest(Guid AssetId, string Unit, string? Note);
