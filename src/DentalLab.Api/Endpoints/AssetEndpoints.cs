// M07: digital asset endpoints. Uploads stream through IFileStore (allowlist + size + sniffing),
// downloads require assets.download and re-check the caller's org, and cross-org ids are blind
// 404s. Attachment routes are case-scoped so the case itself is the authorization anchor.

using DentalLab.Api.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Middleware;
using DentalLab.Api.Query;
using DentalLab.Api.RateLimiting;
using DentalLab.Application.Files;
using DentalLab.Domain.Common;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public static class AssetEndpoints
{
    public static IEndpointRouteBuilder MapAssets(this IEndpointRouteBuilder app)
    {
        var orgs = app.MapGroup("/api/v1/orgs").WithTags("Assets").RequireAuthorization();
        var assets = app.MapGroup("/api/v1/files").WithTags("Assets").RequireAuthorization();
        var cases = app.MapGroup("/api/v1/cases").WithTags("Assets").RequireAuthorization();

        // Upload: multipart/form-data (file + optional caseId). Streaming, so 200MB files never
        // land in memory; size/type rules live in FileStorage options and IFileStore.
        // Scalar options (caseId, supersedesAssetId) come from the query string:
        // minimal APIs do not bind scalar multipart fields alongside IFormFile.
        orgs.MapPost("/{orgId:guid}/files", async (
                Guid orgId, IFormFile file, Guid? caseId, Guid? supersedesAssetId, DigitalAssetService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                if (file is null || file.Length == 0)
                    return Fail(DomainErrors.Validation("An uploaded file is required."), http);

                await using var stream = file.OpenReadStream();
                var outcome = await service.UploadAsync(ctx, file.FileName,
                    file.ContentType ?? "application/octet-stream", file.Length, stream, caseId, ct, supersedesAssetId);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/files/{outcome.Value.AssetId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("UploadAsset")
            .DisableAntiforgery()
            .RequireAuthorization("perm:assets.upload")
            .RequireRateLimiting(RateLimitPolicies.Uploads);

        // Asset Library search: org-wide, read-only. All filters optional;
        // the service validates paging, sort fields, ranges, and query length.
        orgs.MapGet("/{orgId:guid}/assets", async (
                Guid orgId, DigitalAssetService service, HttpContext http,
                string? q = null, Guid? caseId = null, string? contentType = null,
                DateTimeOffset? from = null, DateTimeOffset? to = null, string? sort = null, bool desc = false,
                int page = 1, int pageSize = 50, CancellationToken ct = default) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                (page, pageSize) = Paged.Of(page, pageSize);
                var outcome = await service.SearchAsync(ctx, caseId, q, contentType,
                    from, to, sort, desc, page, pageSize, ct);
                return outcome.IsSuccess
                    ? Results.Ok(new
                    {
                        items = outcome.Value.Items.Select(i => new
                        {
                            assetId = i.Asset.AssetId,
                            orgId = i.Asset.OrgId,
                            fileName = i.Asset.FileName,
                            contentType = i.Asset.ContentType,
                            sizeBytes = i.Asset.SizeBytes,
                            sha256 = i.Asset.Sha256,
                            createdAtUtc = i.Asset.CreatedAtUtc,
                            uploadedByMembershipId = i.Asset.UploadedByMembershipId,
                            version = i.Asset.Version,
                            supersedesAssetId = i.Asset.SupersedesAssetId,
                            caseIds = i.CaseIds,
                        }),
                        total = outcome.Value.Total,
                        page,
                        pageSize,
                        max = Paged.DefaultMax,
                    })
                    : Fail(outcome.Error, http);
            })
            .WithName("SearchAssets").RequireAuthorization("perm:assets.read");

        assets.MapGet("/{id:guid}", async (
                Guid id, DigitalAssetService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetAsset").RequireAuthorization("perm:assets.read");

        assets.MapGet("/{id:guid}/content", async (
                Guid id, DigitalAssetService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.DownloadAsync(ctx, id, ct);
                if (outcome.IsFailure) return Fail(outcome.Error, http);

                var file = outcome.Value;
                // Streamed, attachment-disposition, and never a public URL: private bytes only.
                return Results.Stream(file.Content, file.ContentType, file.FileName, enableRangeProcessing: false);
            })
            .WithName("DownloadAsset").RequireAuthorization("perm:assets.download");

        assets.MapDelete("/{id:guid}", async (
                Guid id, DigitalAssetService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.DeleteAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("DeleteAsset").RequireAuthorization("perm:assets.delete");

        cases.MapGet("/{id:guid}/attachments", async (
                Guid id, DigitalAssetService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListForCaseAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListCaseAttachments").RequireAuthorization("perm:assets.read");

        cases.MapPost("/{id:guid}/attachments", async (
                Guid id, AttachAssetRequest dto, DigitalAssetService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.AttachAsync(ctx, id, dto.AssetId, dto.Role, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("AttachAsset").RequireAuthorization("perm:assets.upload")
            .AddEndpointFilter<ValidationFilter<AttachAssetRequest>>();

        cases.MapPost("/{id:guid}/attachments/{assetId:guid}/role", async (
                Guid id, Guid assetId, SetLinkRoleRequest dto, DigitalAssetService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.SetLinkRoleAsync(ctx, id, assetId, dto.Role, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("SetAttachmentRole").RequireAuthorization("perm:assets.upload")
            .AddEndpointFilter<ValidationFilter<SetLinkRoleRequest>>();

        cases.MapDelete("/{id:guid}/attachments/{assetId:guid}", async (
                Guid id, Guid assetId, DigitalAssetService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.DetachAsync(ctx, id, assetId, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("DetachAsset").RequireAuthorization("perm:assets.upload");

        return app;
    }

    private static Application.Identity.MembershipContext? Ctx(HttpContext http) =>
        MembershipAccess.GetContext(http);

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}

public sealed record AttachAssetRequest(Guid AssetId, string? Role);
public sealed record SetLinkRoleRequest(string? Role);
