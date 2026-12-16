// MP24: Document Intelligence API. Asset permissions govern metadata/content;
// knowledge.manage governs review/classification; knowledge.verify governs
// human verification. The service re-checks every id against the caller's org.

using DentalLab.Api.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Middleware;
using DentalLab.Api.RateLimiting;
using DentalLab.Application.Documents;
using DentalLab.Domain.Common;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public static class DocumentIntelligenceEndpoints
{
    public static IEndpointRouteBuilder MapDocumentIntelligence(this IEndpointRouteBuilder app)
    {
        var orgs = app.MapGroup("/api/v1/orgs").WithTags("Documents").RequireAuthorization();
        var files = app.MapGroup("/api/v1/files").WithTags("Documents").RequireAuthorization();
        var docs = app.MapGroup("/api/v1/documents").WithTags("Documents").RequireAuthorization();

        orgs.MapPost("/{orgId:guid}/documents", async (
                Guid orgId, IFormFile file, Guid? caseId, string? family, string? subtype,
                Guid? supersedesAssetId, DocumentIntelligenceService service, HttpContext http,
                CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                if (file is null || file.Length == 0)
                    return Fail(DomainErrors.Validation("An uploaded file is required."), http);
                await using var stream = file.OpenReadStream();
                var outcome = await service.UploadAsync(ctx, file.FileName,
                    file.ContentType ?? "application/octet-stream", file.Length, stream,
                    caseId, family, subtype, supersedesAssetId, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/documents/{outcome.Value.Document.DocumentId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("UploadDocument")
            .DisableAntiforgery()
            .RequireAuthorization("perm:assets.upload")
            .RequireRateLimiting(RateLimitPolicies.Uploads);

        files.MapPost("/{assetId:guid}/document-intelligence", async (
                Guid assetId, DocumentIntelligenceService service, HttpContext http,
                CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.RegisterAssetAsync(ctx, assetId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("RegisterDocumentAsset").RequireAuthorization("perm:assets.upload");

        orgs.MapGet("/{orgId:guid}/documents", async (
                Guid orgId, DocumentIntelligenceService service, HttpContext http,
                string? q = null, string? family = null, string? processingState = null,
                string? verificationState = null, string? sourceType = null, Guid? caseId = null,
                Guid? manufacturerId = null, Guid? productId = null, string? contentType = null,
                DateTimeOffset? from = null, DateTimeOffset? to = null, string? sort = null,
                bool desc = false, int page = 1, int pageSize = 25, CancellationToken ct = default) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListAsync(ctx, q, family, processingState,
                    verificationState, sourceType, caseId, manufacturerId, productId, contentType,
                    from, to, sort, desc, page, pageSize, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListDocuments").RequireAuthorization("perm:assets.read");

        orgs.MapGet("/{orgId:guid}/documents/stats", async (
                Guid orgId, DocumentIntelligenceService service, HttpContext http,
                CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.GetStatsAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("DocumentStats").RequireAuthorization("perm:assets.read");

        orgs.MapPost("/{orgId:guid}/documents/search", async (
                Guid orgId, DocumentSearchRequest dto, DocumentIntelligenceService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.SearchAsync(ctx, dto.Query, dto.Family,
                    dto.ProcessingState, dto.VerificationState, dto.CaseId,
                    dto.ManufacturerId, dto.ProductId, dto.Page, dto.PageSize, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("SearchDocuments").RequireAuthorization("perm:assets.read");

        orgs.MapGet("/{orgId:guid}/documents/processing-queue", async (
                Guid orgId, DocumentIntelligenceService service, HttpContext http,
                CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ProcessingQueueAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("DocumentProcessingQueue").RequireAuthorization("perm:assets.read");

        orgs.MapGet("/{orgId:guid}/documents/verification-queue", async (
                Guid orgId, DocumentIntelligenceService service, HttpContext http,
                CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.VerificationQueueAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("DocumentVerificationQueue").RequireAuthorization("perm:knowledge.verify");

        docs.MapGet("/{id:guid}", async (
                Guid id, DocumentIntelligenceService service, HttpContext http,
                CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetDocument").RequireAuthorization("perm:assets.read");

        docs.MapGet("/{id:guid}/text", async (
                Guid id, DocumentIntelligenceService service, HttpContext http,
                int? page = null, int take = 500, CancellationToken ct = default) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetTextAsync(ctx, id, page, take, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetDocumentText").RequireAuthorization("perm:assets.download");

        docs.MapPost("/{id:guid}/process", async (
                Guid id, DocumentIntelligenceService service, HttpContext http,
                CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.RetryAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(new { queued = true }) : Fail(outcome.Error, http);
            })
            .WithName("RetryDocumentProcessing").RequireAuthorization("perm:assets.upload");

        docs.MapPost("/{id:guid}/classify", async (
                Guid id, DocumentClassifyRequest dto, DocumentIntelligenceService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ClassifyAsync(ctx, id, dto.Family, dto.Subtype, dto.Note, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ClassifyDocument").RequireAuthorization("perm:knowledge.manage");

        docs.MapPost("/{id:guid}/fields/{candidateId:guid}/review", async (
                Guid id, Guid candidateId, DocumentReviewRequest dto,
                DocumentIntelligenceService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ReviewFieldAsync(ctx, id, candidateId,
                    dto.Decision, dto.CorrectedValue, dto.Note, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ReviewDocumentField").RequireAuthorization("perm:knowledge.manage");

        docs.MapPost("/{id:guid}/relationships/{relationshipId:guid}/review", async (
                Guid id, Guid relationshipId, DocumentRelationshipReviewRequest dto,
                DocumentIntelligenceService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ReviewRelationshipAsync(ctx, id, relationshipId,
                    dto.Decision, dto.Note, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ReviewDocumentRelationship").RequireAuthorization("perm:knowledge.manage");

        docs.MapPost("/{id:guid}/verify", async (
                Guid id, DocumentVerifyRequest dto, DocumentIntelligenceService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.VerifyAsync(ctx, id, dto.Decision, dto.Note, dto.Scope, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("VerifyDocument").RequireAuthorization("perm:knowledge.verify");

        docs.MapGet("/{id:guid}/compare", async (
                Guid id, Guid other, DocumentIntelligenceService service, HttpContext http,
                CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.CompareAsync(ctx, id, other, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("CompareDocuments").RequireAuthorization("perm:assets.download");

        return app;
    }

    private static Application.Identity.MembershipContext? Ctx(HttpContext http) =>
        MembershipAccess.GetContext(http);

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}

public sealed record DocumentSearchRequest(
    string Query, string? Family, string? ProcessingState, string? VerificationState,
    Guid? CaseId, Guid? ManufacturerId, Guid? ProductId, int Page = 1, int PageSize = 20);
