// Studio: case-scoped measurement endpoints.
// Routes hang off /api/v1/cases/{caseId} so the case is the authorization anchor; the asset
// must be attached to that case (checked in StudioService). Cross-org ids are blind 404s.

using DentalLab.Api.Errors;
using DentalLab.Api.Middleware;
using DentalLab.Application.Studio;
using DentalLab.Domain.Common;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public static class StudioEndpoints
{
    public static IEndpointRouteBuilder MapStudio(this IEndpointRouteBuilder app)
    {
        var cases = app.MapGroup("/api/v1/cases").WithTags("Studio").RequireAuthorization();

        cases.MapGet("/{caseId:guid}/measurements", async (
                Guid caseId, Guid? assetId, StudioService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListAsync(ctx, caseId, assetId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListCaseMeasurements").RequireAuthorization("perm:design.read");

        cases.MapPost("/{caseId:guid}/measurements", async (
                Guid caseId, CreateMeasurementRequest dto, StudioService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.CreateAsync(ctx, caseId, new MeasurementInput(
                    dto.AssetId, dto.Label, dto.AX, dto.AY, dto.AZ, dto.BX, dto.BY, dto.BZ,
                    dto.ScaleIsMillimetres, dto.Tooth), ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/cases/{caseId}/measurements/{outcome.Value.MeasurementId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("CreateCaseMeasurement").RequireAuthorization("perm:design.upload");

        cases.MapDelete("/{caseId:guid}/measurements/{measurementId:guid}", async (
                Guid caseId, Guid measurementId, StudioService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.DeleteAsync(ctx, caseId, measurementId, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("DeleteCaseMeasurement").RequireAuthorization("perm:design.upload");

        cases.MapPatch("/{caseId:guid}/measurements/{measurementId:guid}", async (
                Guid caseId, Guid measurementId, RenameMeasurementRequest dto, StudioService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = MembershipAccess.GetContext(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.RenameAsync(ctx, caseId, measurementId, dto.Label, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("RenameCaseMeasurement").RequireAuthorization("perm:design.upload");

        return app;
    }

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}

public sealed record CreateMeasurementRequest(
    Guid AssetId, string? Label,
    double AX, double AY, double AZ, double BX, double BY, double BZ,
    bool ScaleIsMillimetres, string? Tooth = null);

public sealed record RenameMeasurementRequest(string? Label);
