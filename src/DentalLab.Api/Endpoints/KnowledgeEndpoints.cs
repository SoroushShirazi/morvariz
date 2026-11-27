// Batch85: knowledge directory + controlled documents. Every route is
// authenticated; reads require knowledge.read, writes knowledge.manage,
// verification knowledge.verify, approval/release knowledge.approve.
// Cross-org ids are blind 404s. Restricted docs are invisible to read-only
// members (blind 404, enforced in the service).

using DentalLab.Api.Authorization;
using DentalLab.Api.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Middleware;
using DentalLab.Application.Knowledge;
using DentalLab.Domain.Common;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public static class KnowledgeEndpoints
{
    public static IEndpointRouteBuilder MapKnowledge(this IEndpointRouteBuilder app)
    {
        var orgs = app.MapGroup("/api/v1/orgs").WithTags("Knowledge").RequireAuthorization();
        var kb = app.MapGroup("/api/v1/knowledge").WithTags("Knowledge").RequireAuthorization();

        orgs.MapGet("/{orgId:guid}/knowledge/manufacturers", async (
                Guid orgId, ManufacturerService service, HttpContext http,
                string? q = null, bool? isActive = null, CancellationToken ct = default) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.SearchAsync(ctx, q, isActive, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("SearchManufacturers").RequireAuthorization("perm:knowledge.read");

        orgs.MapPost("/{orgId:guid}/knowledge/manufacturers", async (
                Guid orgId, Knowledge.CreateManufacturerRequest dto, ManufacturerService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.CreateAsync(ctx, dto.Name, dto.TradingName, dto.Country,
                    dto.Website, dto.SupportChannel, dto.ExternalId, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/knowledge/manufacturers/{outcome.Value.ManufacturerId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("CreateManufacturer").RequireAuthorization("perm:knowledge.manage")
            .AddEndpointFilter<ValidationFilter<Knowledge.CreateManufacturerRequest>>();

        kb.MapGet("/manufacturers/{id:guid}", async (
                Guid id, ManufacturerService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetManufacturer").RequireAuthorization("perm:knowledge.read");

        kb.MapPut("/manufacturers/{id:guid}", async (
                Guid id, Knowledge.UpdateManufacturerRequest dto, ManufacturerService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.UpdateAsync(ctx, id, dto.Name, dto.TradingName, dto.Country,
                    dto.Website, dto.SupportChannel, dto.ExternalId, dto.IsActive, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("UpdateManufacturer").RequireAuthorization("perm:knowledge.manage")
            .AddEndpointFilter<ValidationFilter<Knowledge.UpdateManufacturerRequest>>();

        orgs.MapGet("/{orgId:guid}/knowledge/products", async (
                Guid orgId, ProductService service, HttpContext http,
                string? q = null, string? category = null, CancellationToken ct = default) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.SearchAsync(ctx, q, category, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("SearchKnowledgeProducts").RequireAuthorization("perm:knowledge.read");

        orgs.MapGet("/{orgId:guid}/knowledge/manufacturers/{manufacturerId:guid}/products", async (
                Guid orgId, Guid manufacturerId, ProductService service, HttpContext http,
                CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListByManufacturerAsync(ctx, manufacturerId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListProductsByManufacturer").RequireAuthorization("perm:knowledge.read");

        orgs.MapPost("/{orgId:guid}/knowledge/products", async (
                Guid orgId, Knowledge.CreateKnowledgeProductRequest dto, ProductService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.CreateAsync(ctx, dto.ManufacturerId, dto.Name, dto.Family,
                    dto.ProductCode, dto.CatalogNumber, dto.Category, dto.Description,
                    dto.DeclaredForm, dto.DeclaredDimensions, dto.InternalItemId, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/knowledge/products/{outcome.Value.ProductId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("CreateKnowledgeProduct").RequireAuthorization("perm:knowledge.manage")
            .AddEndpointFilter<ValidationFilter<Knowledge.CreateKnowledgeProductRequest>>();

        kb.MapGet("/products/{id:guid}", async (
                Guid id, ProductService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetKnowledgeProduct").RequireAuthorization("perm:knowledge.read");

        kb.MapPut("/products/{id:guid}", async (
                Guid id, Knowledge.UpdateKnowledgeProductRequest dto, ProductService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.UpdateAsync(ctx, id, dto.Name, dto.Family,
                    dto.ProductCode, dto.CatalogNumber, dto.Category, dto.Description,
                    dto.DeclaredForm, dto.DeclaredDimensions, dto.InternalItemId, dto.IsActive, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("UpdateKnowledgeProduct").RequireAuthorization("perm:knowledge.manage")
            .AddEndpointFilter<ValidationFilter<Knowledge.UpdateKnowledgeProductRequest>>();

        orgs.MapGet("/{orgId:guid}/knowledge/documents", async (
                Guid orgId, TechDocService service, HttpContext http,
                string? q = null, string? type = null, string? status = null,
                CancellationToken ct = default) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.SearchAsync(ctx, q, type, status, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("SearchTechDocs").RequireAuthorization("perm:knowledge.read");

        orgs.MapGet("/{orgId:guid}/knowledge/verification-queue", async (
                Guid orgId, TechDocService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.VerificationQueueAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("TechDocVerificationQueue").RequireAuthorization("perm:knowledge.read");

        orgs.MapPost("/{orgId:guid}/knowledge/documents", async (
                Guid orgId, Knowledge.CreateTechDocRequest dto, TechDocService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.CreateAsync(ctx, dto.Title, dto.Type, dto.Access, dto.SupersedesDocId, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/knowledge/documents/{outcome.Value.DocId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("CreateTechDoc").RequireAuthorization("perm:knowledge.manage")
            .AddEndpointFilter<ValidationFilter<Knowledge.CreateTechDocRequest>>();

        kb.MapGet("/documents/{id:guid}", async (
                Guid id, TechDocService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetTechDoc").RequireAuthorization("perm:knowledge.read");

        kb.MapPut("/documents/{id:guid}", async (
                Guid id, Knowledge.UpdateTechDocRequest dto, TechDocService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.UpdateAsync(ctx, id, dto.Title, dto.Type, dto.Access, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("UpdateTechDoc").RequireAuthorization("perm:knowledge.manage")
            .AddEndpointFilter<ValidationFilter<Knowledge.UpdateTechDocRequest>>();

        kb.MapPost("/documents/{id:guid}/revisions", async (
                Guid id, Knowledge.AddTechDocRevisionRequest dto, TechDocService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.AddRevisionAsync(ctx, id, dto.AssetId, dto.ExternalUrl,
                    dto.SourceType, dto.SourceUrl, dto.PublicationDate, dto.Language,
                    dto.LicenseNote, dto.Reason, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/knowledge/revisions/{outcome.Value.RevisionId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("AddTechDocRevision").RequireAuthorization("perm:knowledge.manage")
            .AddEndpointFilter<ValidationFilter<Knowledge.AddTechDocRevisionRequest>>();

        kb.MapPost("/documents/{id:guid}/submit", async (
                Guid id, Knowledge.SubmitTechDocRequest dto, TechDocService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.SubmitAsync(ctx, id, dto.ReviewerMembershipId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("SubmitTechDoc").RequireAuthorization("perm:knowledge.manage")
            .AddEndpointFilter<ValidationFilter<Knowledge.SubmitTechDocRequest>>();

        kb.MapPost("/documents/{id:guid}/approve", async (
                Guid id, TechDocService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ApproveAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ApproveTechDoc").RequireAuthorization("perm:knowledge.approve");

        kb.MapPost("/documents/{id:guid}/release", async (
                Guid id, TechDocService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ReleaseAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ReleaseTechDoc").RequireAuthorization("perm:knowledge.approve");

        kb.MapPost("/documents/{id:guid}/request-changes", async (
                Guid id, TechDocService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.RequestChangesAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("RequestTechDocChanges").RequireAuthorization("perm:knowledge.manage");

        kb.MapPost("/documents/{id:guid}/supersede", async (
                Guid id, Knowledge.SupersedeTechDocRequest dto, TechDocService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.SupersedeAsync(ctx, id, dto.SupersedingDocId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("SupersedeTechDoc").RequireAuthorization("perm:knowledge.manage")
            .AddEndpointFilter<ValidationFilter<Knowledge.SupersedeTechDocRequest>>();

        kb.MapPost("/documents/{id:guid}/archive", async (
                Guid id, TechDocService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ArchiveAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ArchiveTechDoc").RequireAuthorization("perm:knowledge.manage");

        kb.MapPost("/revisions/{revisionId:guid}/verify", async (
                Guid revisionId, Knowledge.VerifyRevisionRequest dto, TechDocService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.VerifyAsync(ctx, revisionId, dto.Decision, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("VerifyTechDocRevision").RequireAuthorization("perm:knowledge.verify")
            .AddEndpointFilter<ValidationFilter<Knowledge.VerifyRevisionRequest>>();

        kb.MapPut("/revisions/{revisionId:guid}/steps", async (
                Guid revisionId, Knowledge.SetTechDocStepsRequest dto, TechDocService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.SetStepsAsync(ctx, revisionId, dto.Steps, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("SetTechDocSteps").RequireAuthorization("perm:knowledge.manage")
            .AddEndpointFilter<ValidationFilter<Knowledge.SetTechDocStepsRequest>>();

        kb.MapPost("/documents/{id:guid}/links", async (
                Guid id, Knowledge.AddTechDocLinkRequest dto, TechDocService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.AddLinkAsync(ctx, id, dto.TargetKind, dto.TargetId, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/knowledge/documents/{id}/links/{outcome.Value.LinkId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("AddTechDocLink").RequireAuthorization("perm:knowledge.manage")
            .AddEndpointFilter<ValidationFilter<Knowledge.AddTechDocLinkRequest>>();

        kb.MapDelete("/documents/{id:guid}/links/{linkId:guid}", async (
                Guid id, Guid linkId, TechDocService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.RemoveLinkAsync(ctx, id, linkId, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("RemoveTechDocLink").RequireAuthorization("perm:knowledge.manage");

        orgs.MapGet("/{orgId:guid}/knowledge/search", async (
                Guid orgId, KnowledgeAdvisor advisor, HttpContext http,
                string q, string kind = "all", CancellationToken ct = default) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await advisor.SearchAsync(ctx, q, kind, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("KnowledgeSearch").RequireAuthorization("perm:knowledge.read");

        orgs.MapGet("/{orgId:guid}/knowledge/context", async (
                Guid orgId, KnowledgeAdvisor advisor, HttpContext http,
                string targetKind, Guid targetId, CancellationToken ct = default) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await advisor.GetContextAsync(ctx, targetKind, targetId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("KnowledgeContext").RequireAuthorization("perm:knowledge.read");

        return app;
    }

    private static Application.Identity.MembershipContext? Ctx(HttpContext http) =>
        MembershipAccess.GetContext(http);

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}
