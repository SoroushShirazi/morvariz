// Module 03: Smart Prescription Builder HTTP endpoints (staff admin + portal).

using DentalLab.Api.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Middleware;
using DentalLab.Api.RateLimiting;
using DentalLab.Application.Identity;
using DentalLab.Application.Prescriptions;
using DentalLab.Domain.Common;
using DomainErrors = DentalLab.Domain.Common.Errors;
using Microsoft.AspNetCore.RateLimiting;

namespace DentalLab.Api.Endpoints;

public sealed class PrescriptionDraftValidateRequest
{
    public Dictionary<string, System.Text.Json.JsonElement>? Values { get; set; }
}

public static class PrescriptionEndpoints
{
    public static IEndpointRouteBuilder MapPrescriptions(this IEndpointRouteBuilder app)
    {
        MapStaff(app);
        MapPortal(app);
        return app;
    }

    private static void MapStaff(IEndpointRouteBuilder app)
    {
        var staff = app.MapGroup("/api/v1/orgs/{orgId:guid}/prescriptions")
            .WithTags("Prescriptions").RequireAuthorization();
        const string manage = "perm:catalog.manage";

        staff.MapGet("/templates", async (
                Guid orgId, PrescriptionTemplateService service, HttpContext http, CancellationToken ct,
                string? status = null, string? category = null, string? search = null,
                int page = 1, int pageSize = 50) =>
            {
                if (!TryCtx(http, orgId, out var ctx, out var fail)) return fail!;
                var outcome = await service.ListTemplatesAsync(ctx, orgId, status, category, search, page, pageSize, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("RxListTemplates").RequireAuthorization(manage);

        staff.MapPost("/templates", async (
                Guid orgId, PrescriptionTemplateCreateInput dto, PrescriptionTemplateService service,
                HttpContext http, CancellationToken ct) =>
            {
                if (!TryCtx(http, orgId, out var ctx, out var fail)) return fail!;
                var outcome = await service.CreateTemplateAsync(ctx, orgId, dto, ct);
                if (outcome.IsFailure) return Fail(outcome.Error, http);
                return Results.Created($"/api/v1/orgs/{orgId}/prescriptions/templates/{outcome.Value.Template.TemplateId}", outcome.Value);
            })
            .WithName("RxCreateTemplate").RequireAuthorization(manage);

        staff.MapGet("/templates/{templateId:guid}", async (
                Guid orgId, Guid templateId, PrescriptionTemplateService service,
                HttpContext http, CancellationToken ct) =>
            {
                if (!TryCtx(http, orgId, out var ctx, out var fail)) return fail!;
                var outcome = await service.GetTemplateAsync(ctx, orgId, templateId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("RxGetTemplate").RequireAuthorization(manage);

        staff.MapPut("/templates/{templateId:guid}/draft", async (
                Guid orgId, Guid templateId, PrescriptionTemplateDraftInput dto,
                PrescriptionTemplateService service, HttpContext http, CancellationToken ct) =>
            {
                if (!TryCtx(http, orgId, out var ctx, out var fail)) return fail!;
                var outcome = await service.UpdateDraftAsync(ctx, orgId, templateId, dto, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("RxUpdateTemplateDraft").RequireAuthorization(manage);

        staff.MapPost("/templates/{templateId:guid}/validate", async (
                Guid orgId, Guid templateId, PrescriptionTemplateService service,
                HttpContext http, CancellationToken ct) =>
            {
                if (!TryCtx(http, orgId, out var ctx, out var fail)) return fail!;
                var outcome = await service.ValidateDraftAsync(ctx, orgId, templateId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("RxValidateTemplate").RequireAuthorization(manage);

        staff.MapPost("/templates/{templateId:guid}/preview", async (
                Guid orgId, Guid templateId, PrescriptionTemplatePreviewInput dto,
                PrescriptionTemplateService service, HttpContext http, CancellationToken ct) =>
            {
                if (!TryCtx(http, orgId, out var ctx, out var fail)) return fail!;
                var outcome = await service.PreviewAsync(ctx, orgId, templateId, dto, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("RxPreviewTemplate").RequireAuthorization(manage);

        staff.MapPost("/templates/{templateId:guid}/publish", async (
                Guid orgId, Guid templateId, PrescriptionTemplatePublishInput dto,
                PrescriptionTemplateService service, HttpContext http, CancellationToken ct) =>
            {
                if (!TryCtx(http, orgId, out var ctx, out var fail)) return fail!;
                var outcome = await service.PublishAsync(ctx, orgId, templateId, dto, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("RxPublishTemplate").RequireAuthorization(manage);

        staff.MapPost("/templates/{templateId:guid}/archive", async (
                Guid orgId, Guid templateId, PrescriptionTemplateService service,
                HttpContext http, CancellationToken ct) =>
            {
                if (!TryCtx(http, orgId, out var ctx, out var fail)) return fail!;
                var outcome = await service.ArchiveAsync(ctx, orgId, templateId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("RxArchiveTemplate").RequireAuthorization(manage);

        staff.MapPost("/templates/{templateId:guid}/duplicate", async (
                Guid orgId, Guid templateId, PrescriptionTemplateDuplicateInput dto,
                PrescriptionTemplateService service, HttpContext http, CancellationToken ct) =>
            {
                if (!TryCtx(http, orgId, out var ctx, out var fail)) return fail!;
                var outcome = await service.DuplicateAsync(ctx, orgId, templateId, dto, ct);
                if (outcome.IsFailure) return Fail(outcome.Error, http);
                return Results.Created($"/api/v1/orgs/{orgId}/prescriptions/templates/{outcome.Value.Template.TemplateId}", outcome.Value);
            })
            .WithName("RxDuplicateTemplate").RequireAuthorization(manage);

        staff.MapGet("/templates/{templateId:guid}/versions", async (
                Guid orgId, Guid templateId, PrescriptionTemplateService service,
                HttpContext http, CancellationToken ct) =>
            {
                if (!TryCtx(http, orgId, out var ctx, out var fail)) return fail!;
                var outcome = await service.ListVersionsAsync(ctx, orgId, templateId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("RxListTemplateVersions").RequireAuthorization(manage);

        staff.MapGet("/templates/{templateId:guid}/versions/{versionId:guid}", async (
                Guid orgId, Guid templateId, Guid versionId, PrescriptionTemplateService service,
                HttpContext http, CancellationToken ct) =>
            {
                if (!TryCtx(http, orgId, out var ctx, out var fail)) return fail!;
                var outcome = await service.GetVersionAsync(ctx, orgId, templateId, versionId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("RxGetTemplateVersion").RequireAuthorization(manage);

        staff.MapGet("/templates/{templateId:guid}/compare", async (
                Guid orgId, Guid templateId, PrescriptionTemplateService service,
                HttpContext http, CancellationToken ct, Guid? from = null, Guid? to = null) =>
            {
                if (!TryCtx(http, orgId, out var ctx, out var fail)) return fail!;
                if (from is null || to is null)
                    return Fail(DomainErrors.Validation("from and to version ids are required."), http);
                var outcome = await service.CompareVersionsAsync(ctx, orgId, templateId, from.Value, to.Value, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("RxCompareTemplateVersions").RequireAuthorization(manage);

        staff.MapGet("/lookups", async (
                Guid orgId, PrescriptionLookupService service, HttpContext http, CancellationToken ct) =>
            {
                if (!TryCtx(http, orgId, out var ctx, out var fail)) return fail!;
                var outcome = await service.GetStaffLookupsAsync(ctx, orgId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("RxStaffLookups").RequireAuthorization(manage);

        staff.MapPost("/lookups/options", async (
                Guid orgId, PrescriptionLookupOptionInput dto, PrescriptionLookupService service,
                HttpContext http, CancellationToken ct) =>
            {
                if (!TryCtx(http, orgId, out var ctx, out var fail)) return fail!;
                var outcome = await service.AddOptionAsync(ctx, orgId, dto, ct);
                if (outcome.IsFailure) return Fail(outcome.Error, http);
                return Results.Created($"/api/v1/orgs/{orgId}/prescriptions/lookups/options/{outcome.Value.OptionId}", outcome.Value);
            })
            .WithName("RxAddLookupOption").RequireAuthorization(manage);

        staff.MapPut("/lookups/options/{optionId:guid}", async (
                Guid orgId, Guid optionId, PrescriptionLookupOptionInput dto,
                PrescriptionLookupService service, HttpContext http, CancellationToken ct) =>
            {
                if (!TryCtx(http, orgId, out var ctx, out var fail)) return fail!;
                var outcome = await service.UpdateOptionAsync(ctx, orgId, optionId, dto, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("RxUpdateLookupOption").RequireAuthorization(manage);

        staff.MapGet("/cases/{caseId:guid}/prescriptions", async (
                Guid orgId, Guid caseId, PrescriptionSubmissionService service,
                HttpContext http, CancellationToken ct, string? lang = null) =>
            {
                if (!TryCtx(http, orgId, out var ctx, out var fail)) return fail!;
                var outcome = await service.GetStaffCasePrescriptionsAsync(ctx, orgId, caseId, lang, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("RxCasePrescriptions").RequireAuthorization("perm:cases.read");

        staff.MapGet("/submissions/{submissionId:guid}", async (
                Guid orgId, Guid submissionId, PrescriptionSubmissionService service,
                HttpContext http, CancellationToken ct, string? lang = null) =>
            {
                if (!TryCtx(http, orgId, out var ctx, out var fail)) return fail!;
                var outcome = await service.GetStaffSubmissionAsync(ctx, orgId, submissionId, lang, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("RxStaffSubmission").RequireAuthorization("perm:cases.read");

        staff.MapPost("/submissions/{submissionId:guid}/amendment-requests", async (
                Guid orgId, Guid submissionId, PrescriptionAmendmentRequestInput dto,
                PrescriptionSubmissionService service, HttpContext http, CancellationToken ct) =>
            {
                if (!TryCtx(http, orgId, out var ctx, out var fail)) return fail!;
                var key = http.Request.Headers.TryGetValue("Idempotency-Key", out var kv) ? kv.ToString() : null;
                var outcome = await service.RequestAmendmentAsync(ctx, orgId, submissionId, dto, key, ct);
                if (outcome.IsFailure) return Fail(outcome.Error, http);
                return Results.Created(
                    $"/api/v1/portal/prescriptions/submissions/{submissionId}", outcome.Value);
            })
            .WithName("RxRequestAmendment").RequireAuthorization("perm:cases.update");
    }

    private static void MapPortal(IEndpointRouteBuilder app)
    {
        var portal = app.MapGroup("/api/v1/portal/prescriptions")
            .WithTags("PortalPrescriptions").RequireAuthorization();

        portal.MapGet("/templates", async (
                PrescriptionTemplateService service, HttpContext http, CancellationToken ct, string? lang = null) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListPortalTemplatesAsync(ctx, lang, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("RxPortalTemplates").RequireAuthorization("perm:portal.read");

        portal.MapGet("/templates/{templateId:guid}", async (
                Guid templateId, PrescriptionTemplateService service, HttpContext http,
                CancellationToken ct, string? lang = null) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetPortalTemplateAsync(ctx, templateId, lang, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("RxPortalTemplate").RequireAuthorization("perm:portal.read");

        portal.MapGet("/lookups", async (
                PrescriptionLookupService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                if (!ctx.Has("portal.read") || ctx.PortalClinicId is null)
                    return Fail(DomainErrors.Forbidden(), http);
                var catalog = await service.GetPortalLookupsAsync(ctx.OrgId, ct);
                return Results.Ok(catalog);
            })
            .WithName("RxPortalLookups").RequireAuthorization("perm:portal.read");

        portal.MapGet("/drafts", async (
                PrescriptionSubmissionService service, HttpContext http, CancellationToken ct,
                int page = 1, int pageSize = 20) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListDraftsAsync(ctx, page, pageSize, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("RxPortalDrafts").RequireAuthorization("perm:portal.orders.create");

        portal.MapPost("/drafts", async (
                PrescriptionDraftCreateInput dto, PrescriptionSubmissionService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var key = http.Request.Headers.TryGetValue("Idempotency-Key", out var kv) ? kv.ToString() : null;
                var outcome = await service.CreateDraftAsync(ctx, dto, key, ct);
                if (outcome.IsFailure) return Fail(outcome.Error, http);
                return Results.Created($"/api/v1/portal/prescriptions/drafts/{outcome.Value.DraftId}", outcome.Value);
            })
            .WithName("RxPortalCreateDraft").RequireAuthorization("perm:portal.orders.create");

        portal.MapGet("/drafts/{draftId:guid}", async (
                Guid draftId, PrescriptionSubmissionService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetDraftAsync(ctx, draftId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("RxPortalGetDraft").RequireAuthorization("perm:portal.orders.create");

        portal.MapPut("/drafts/{draftId:guid}", async (
                Guid draftId, PrescriptionDraftUpdateInput dto, PrescriptionSubmissionService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.UpdateDraftAsync(ctx, draftId, dto, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("RxPortalUpdateDraft").RequireAuthorization("perm:portal.orders.create");

        portal.MapPost("/drafts/{draftId:guid}/validate", async (
                Guid draftId, PrescriptionDraftValidateRequest dto, PrescriptionSubmissionService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ValidateDraftAsync(ctx, draftId, dto.Values, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("RxPortalValidateDraft").RequireAuthorization("perm:portal.orders.create");

        portal.MapPost("/drafts/{draftId:guid}/discard", async (
                Guid draftId, PrescriptionSubmissionService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.DiscardDraftAsync(ctx, draftId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("RxPortalDiscardDraft").RequireAuthorization("perm:portal.orders.create");

        portal.MapPost("/drafts/{draftId:guid}/submit", async (
                Guid draftId, PrescriptionSubmissionService service, HttpContext http,
                CancellationToken ct, string? lang = null) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var key = http.Request.Headers.TryGetValue("Idempotency-Key", out var kv) ? kv.ToString() : null;
                var outcome = await service.SubmitDraftAsync(ctx, draftId, key, lang, ct);
                if (outcome.IsFailure) return MapOutcomeFailure(outcome, http);
                return Results.Created(
                    $"/api/v1/portal/prescriptions/submissions/{outcome.Value!.SubmissionId}", outcome.Value);
            })
            .WithName("RxPortalSubmitDraft").RequireAuthorization("perm:portal.orders.create");

        portal.MapPost("/uploads", async (
                IFormFile file, PrescriptionSubmissionService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                if (file is null || file.Length == 0)
                    return Fail(DomainErrors.Validation("An uploaded file is required."), http);
                await using var stream = file.OpenReadStream();
                var outcome = await service.UploadAttachmentAsync(ctx, file.FileName,
                    file.ContentType ?? "application/octet-stream", file.Length, stream, ct);
                if (outcome.IsFailure) return Fail(outcome.Error, http);
                return Results.Created(
                    $"/api/v1/portal/prescriptions/uploads/{outcome.Value.AssetId}", outcome.Value);
            })
            .WithName("RxPortalUploadAttachment").RequireAuthorization("perm:portal.orders.create")
            .DisableAntiforgery().RequireRateLimiting(RateLimitPolicies.Uploads);

        portal.MapGet("/uploads/{assetId:guid}/content", async (
                Guid assetId, PrescriptionSubmissionService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.DownloadUploadAssetAsync(ctx, assetId, ct);
                if (outcome.IsFailure) return Fail(outcome.Error, http);
                var file = outcome.Value;
                return Results.Stream(file.Content, file.ContentType, file.FileName, enableRangeProcessing: false);
            })
            .WithName("RxPortalUploadContent").RequireAuthorization("perm:portal.read");

        portal.MapGet("/submissions", async (
                PrescriptionSubmissionService service, HttpContext http, CancellationToken ct,
                int page = 1, int pageSize = 20, string? lang = null) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListPortalSubmissionsAsync(ctx, page, pageSize, lang, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("RxPortalSubmissions").RequireAuthorization("perm:portal.read");

        portal.MapGet("/submissions/{submissionId:guid}", async (
                Guid submissionId, PrescriptionSubmissionService service, HttpContext http,
                CancellationToken ct, string? lang = null) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetPortalSubmissionAsync(ctx, submissionId, lang, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("RxPortalSubmission").RequireAuthorization("perm:portal.read");

        portal.MapPost("/amendments/{amendmentId:guid}/submit", async (
                Guid amendmentId, PrescriptionAmendmentSubmitInput dto,
                PrescriptionSubmissionService service, HttpContext http, CancellationToken ct,
                string? lang = null) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var key = http.Request.Headers.TryGetValue("Idempotency-Key", out var kv) ? kv.ToString() : null;
                var outcome = await service.SubmitAmendmentAsync(ctx, amendmentId, dto, key, lang, ct);
                if (outcome.IsFailure) return MapOutcomeFailure(outcome, http);
                return Results.Created(
                    $"/api/v1/portal/prescriptions/submissions/{outcome.Value!.SubmissionId}", outcome.Value);
            })
            .WithName("RxPortalSubmitAmendment").RequireAuthorization("perm:portal.orders.create");
    }

    private static bool TryCtx(HttpContext http, Guid orgId, out MembershipContext ctx, out IResult? fail)
    {
        ctx = Ctx(http)!;
        fail = null;
        if (ctx is null)
        {
            fail = Fail(DomainErrors.AuthenticationFailed(), http);
            return false;
        }
        if (ctx.OrgId != orgId)
        {
            fail = Fail(DomainErrors.Forbidden(), http);
            return false;
        }
        return true;
    }

    private static IResult MapOutcomeFailure<T>(PrescriptionOutcome<T> outcome, HttpContext http)
    {
        if (outcome.IsValidationFailure)
        {
            var fields = outcome.ValidationIssues
                .GroupBy(i => i.FieldKey is { Length: > 0 } fk ? fk : i.Path)
                .ToDictionary(g => g.Key, g => g.Select(i => i.Message).Distinct().ToArray());
            return ProblemFactory.ValidationResult(
                fields, CorrelationIdMiddleware.GetCorrelationId(http), http);
        }
        return Fail(outcome.Error ?? DomainErrors.Unexpected(), http);
    }

    private static MembershipContext? Ctx(HttpContext http) => MembershipAccess.GetContext(http);

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}
