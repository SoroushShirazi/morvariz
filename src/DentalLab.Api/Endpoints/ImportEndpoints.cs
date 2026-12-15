// G44: catalog CSV import endpoints. Upload is multipart/form-data (file +
// mapping JSON field); preview persists nothing but the job row. Execute
// revalidates live state and applies creates row-by-row via CatalogService.
// Cross-org/unknown ids are blind 404s via the service.

using DentalLab.Api.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Middleware;
using DentalLab.Api.Query;
using DentalLab.Api.RateLimiting;
using DentalLab.Application.Identity;
using DentalLab.Application.Import;
using DentalLab.Domain.Common;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public static class ImportEndpoints
{
    public static IEndpointRouteBuilder MapImports(this IEndpointRouteBuilder app)
    {
        var orgs = app.MapGroup("/api/v1/orgs").WithTags("Imports").RequireAuthorization();

        orgs.MapPost("/{orgId:guid}/imports/catalog", async (
                Guid orgId, IFormFile file, ImportService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                if (file is null || file.Length == 0)
                    return Fail(DomainErrors.Validation("An uploaded file is required."), http);
                // NOTE: scalar form fields do not bind alongside IFormFile in minimal
                // APIs — read the mapping explicitly from the multipart form.
                var mapping = http.Request.HasFormContentType
                    ? http.Request.Form["mapping"].ToString()
                    : null;
                await using var stream = file.OpenReadStream();
                if (file.Length > 10 * 1024 * 1024)
                    return Fail(DomainErrors.Validation("Import file must be 10 MB or smaller."), http);
                using var buffer = new MemoryStream();
                await stream.CopyToAsync(buffer, ct);
                var outcome = await service.UploadAsync(ctx, file.FileName,
                    buffer.ToArray(), mapping ?? "{}", ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/imports/{outcome.Value.JobId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("UploadCatalogImport")
            .DisableAntiforgery()
            .RequireAuthorization("perm:catalog.manage")
            .RequireRateLimiting(RateLimitPolicies.Uploads);

        orgs.MapGet("/{orgId:guid}/imports", async (
                Guid orgId, ImportService service, HttpContext http, CancellationToken ct,
                int page = 1, int pageSize = 50) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                (page, pageSize) = Paged.Of(page, pageSize);
                var outcome = await service.ListAsync(ctx,
                    page, pageSize, ct);
                return outcome.IsSuccess
                    ? Results.Ok(Paged.Of(outcome.Value.Items, outcome.Value.Total, page, pageSize))
                    : Fail(outcome.Error, http);
            })
            .WithName("ListImportJobs").RequireAuthorization("perm:catalog.read");

        var imports = app.MapGroup("/api/v1/imports").WithTags("Imports").RequireAuthorization();

        imports.MapGet("/{id:guid}", async (
                Guid id, ImportService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetImportJob").RequireAuthorization("perm:catalog.read");

        imports.MapPost("/{id:guid}/execute", async (
                Guid id, ImportService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ExecuteAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ExecuteImportJob").RequireAuthorization("perm:catalog.manage")
            .RequireRateLimiting(RateLimitPolicies.Expensive);

        return app;
    }

    private static MembershipContext? Ctx(HttpContext http) => MembershipAccess.GetContext(http);

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}
