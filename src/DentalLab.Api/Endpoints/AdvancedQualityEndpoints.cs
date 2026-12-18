// Module 07: Advanced Quality Plans API surface. Every route is
// organization-scoped; services enforce tenant/branch authorization,
// fine-grained permissions, rowversion concurrency and server-side decisions.
// Legacy /quality/* endpoints remain unchanged.

using DentalLab.Api.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Middleware;
using DentalLab.Application.Common;
using DentalLab.Application.Identity;
using DentalLab.Application.Quality;
using DentalLab.Domain.Common;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public static class AdvancedQualityEndpoints
{
    public static IEndpointRouteBuilder MapAdvancedQuality(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/v1/orgs/{orgId:guid}/quality")
            .WithTags("Advanced Quality").RequireAuthorization();

        // ---- Settings ----
        g.MapGet("/settings", async (Guid orgId, QualityPlanCatalogService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetSettingsAsync(ctx, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetQualityPlanSettings").RequireAuthorization("perm:quality.read");

        g.MapPut("/settings", async (Guid orgId, QualityProgramSettingsInput dto, QualityPlanCatalogService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.UpdateSettingsAsync(ctx, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("UpdateQualityPlanSettings").RequireAuthorization("perm:quality.plans.manage");

        // ---- Stages ----
        g.MapGet("/stages", async (Guid orgId, bool? includeInactive, QualityPlanCatalogService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListStagesAsync(ctx, includeInactive ?? true, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListQualityStages").RequireAuthorization("perm:quality.read");

        g.MapPost("/stages", async (Guid orgId, QualityStageInput dto, QualityPlanCatalogService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.CreateStageAsync(ctx, dto, ct);
            return outcome.IsSuccess
                ? Results.Created($"/api/v1/orgs/{orgId}/quality/stages/{outcome.Value.StageId}", outcome.Value)
                : Fail(outcome.Error, http);
        }).WithName("CreateQualityStage").RequireAuthorization("perm:quality.plans.manage");

        g.MapPut("/stages/{stageId:guid}", async (Guid orgId, Guid stageId, QualityStageInput dto, QualityPlanCatalogService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.UpdateStageAsync(ctx, stageId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("UpdateQualityStage").RequireAuthorization("perm:quality.plans.manage");

        // ---- Typed inspection plan templates ----
        g.MapPost("/plan-templates/validate", async (Guid orgId, ValidateTemplateSchemaRequest dto, QualityPlanTemplateService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            if (!ctx.Has("quality.read")) return Fail(DomainErrors.Forbidden(), http);
            var outcome = service.ValidateSchema(dto.Schema);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ValidateQualityPlanTemplateSchema").RequireAuthorization("perm:quality.read");

        g.MapGet("/plan-templates", async (Guid orgId, string? query, string? status, QualityPlanTemplateService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListAsync(ctx, query, status, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListQualityPlanTemplates").RequireAuthorization("perm:quality.read");

        g.MapPost("/plan-templates", async (Guid orgId, CreateInspectionTemplateRequest dto, QualityPlanTemplateService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.CreateAsync(ctx, dto, ct);
            return outcome.IsSuccess
                ? Results.Created($"/api/v1/orgs/{orgId}/quality/plan-templates/{outcome.Value.TemplateId}", outcome.Value)
                : Fail(outcome.Error, http);
        }).WithName("CreateQualityPlanTemplate").RequireAuthorization("perm:quality.plans.manage");

        g.MapGet("/plan-templates/{templateId:guid}", async (Guid orgId, Guid templateId, QualityPlanTemplateService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetAsync(ctx, templateId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetQualityPlanTemplate").RequireAuthorization("perm:quality.read");

        g.MapPut("/plan-templates/{templateId:guid}/draft", async (Guid orgId, Guid templateId, UpdateInspectionTemplateDraftRequest dto, QualityPlanTemplateService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.UpdateDraftAsync(ctx, templateId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("UpdateQualityPlanTemplateDraft").RequireAuthorization("perm:quality.plans.manage");

        g.MapGet("/plan-templates/{templateId:guid}/versions", async (Guid orgId, Guid templateId, QualityPlanTemplateService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListVersionsAsync(ctx, templateId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListQualityPlanTemplateVersions").RequireAuthorization("perm:quality.read");

        g.MapPost("/plan-templates/{templateId:guid}/versions", async (Guid orgId, Guid templateId, AddInspectionTemplateVersionRequest dto, QualityPlanTemplateService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.AddVersionAsync(ctx, templateId, dto, ct);
            return outcome.IsSuccess
                ? Results.Created($"/api/v1/orgs/{orgId}/quality/plan-templates/{templateId}/versions/{outcome.Value.TemplateVersionId}", outcome.Value)
                : Fail(outcome.Error, http);
        }).WithName("AddQualityPlanTemplateVersion").RequireAuthorization("perm:quality.plans.manage");

        g.MapPost("/plan-templates/{templateId:guid}/submit", async (Guid orgId, Guid templateId, QualityPlanTemplateService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.SubmitAsync(ctx, templateId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("SubmitQualityPlanTemplate").RequireAuthorization("perm:quality.plans.manage");

        g.MapPost("/plan-templates/{templateId:guid}/approve", async (Guid orgId, Guid templateId, QualityPlanTemplateService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ApproveAsync(ctx, templateId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ApproveQualityPlanTemplate").RequireAuthorization("perm:quality.plans.approve");

        g.MapPost("/plan-templates/{templateId:guid}/publish", async (Guid orgId, Guid templateId, QualityPlanTemplateService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.PublishAsync(ctx, templateId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("PublishQualityPlanTemplate").RequireAuthorization("perm:quality.plans.approve");

        g.MapPost("/plan-templates/{templateId:guid}/archive", async (Guid orgId, Guid templateId, QualityPlanTemplateService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ArchiveAsync(ctx, templateId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ArchiveQualityPlanTemplate").RequireAuthorization("perm:quality.plans.manage");

        // ---- Quality plans ----
        g.MapGet("/plans", async (Guid orgId, string? query, string? status, QualityPlanService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListPlansAsync(ctx, query, status, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListQualityPlans").RequireAuthorization("perm:quality.read");

        g.MapPost("/plans", async (Guid orgId, CreateQualityPlanRequest dto, QualityPlanService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.CreateAsync(ctx, dto, ct);
            return outcome.IsSuccess
                ? Results.Created($"/api/v1/orgs/{orgId}/quality/plans/{outcome.Value.PlanId}", outcome.Value)
                : Fail(outcome.Error, http);
        }).WithName("CreateQualityPlan").RequireAuthorization("perm:quality.plans.manage");

        g.MapGet("/plans/{planId:guid}", async (Guid orgId, Guid planId, QualityPlanService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetPlanAsync(ctx, planId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetQualityPlan").RequireAuthorization("perm:quality.read");

        g.MapPut("/plans/{planId:guid}/draft", async (Guid orgId, Guid planId, UpdateQualityPlanDraftRequest dto, QualityPlanService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.UpdateDraftAsync(ctx, planId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("UpdateQualityPlanDraft").RequireAuthorization("perm:quality.plans.manage");

        g.MapGet("/plans/{planId:guid}/versions", async (Guid orgId, Guid planId, QualityPlanService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListVersionsAsync(ctx, planId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListQualityPlanVersions").RequireAuthorization("perm:quality.read");

        g.MapPost("/plans/{planId:guid}/versions", async (Guid orgId, Guid planId, CreateQualityPlanVersionRequest? dto, QualityPlanService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.CreateVersionAsync(ctx, planId, dto, ct);
            return outcome.IsSuccess
                ? Results.Created($"/api/v1/orgs/{orgId}/quality/plans/{planId}", outcome.Value)
                : Fail(outcome.Error, http);
        }).WithName("CreateQualityPlanVersion").RequireAuthorization("perm:quality.plans.manage");

        g.MapPost("/plans/{planId:guid}/submit", async (Guid orgId, Guid planId, QualityPlanService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.SubmitAsync(ctx, planId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("SubmitQualityPlan").RequireAuthorization("perm:quality.plans.manage");

        g.MapPost("/plans/{planId:guid}/approve", async (Guid orgId, Guid planId, QualityPlanService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ApproveAsync(ctx, planId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ApproveQualityPlan").RequireAuthorization("perm:quality.plans.approve");

        g.MapPost("/plans/{planId:guid}/publish", async (Guid orgId, Guid planId, QualityPlanService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.PublishAsync(ctx, planId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("PublishQualityPlan").RequireAuthorization("perm:quality.plans.approve");

        g.MapPost("/plans/{planId:guid}/archive", async (Guid orgId, Guid planId, QualityPlanService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ArchiveAsync(ctx, planId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ArchiveQualityPlan").RequireAuthorization("perm:quality.plans.manage");

        // ---- Applicability + generation ----
        g.MapPost("/applicability/evaluate", async (Guid orgId, EvaluateApplicabilityRequest dto, QualityPlanService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.EvaluateApplicabilityAsync(ctx, dto.CaseId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("EvaluateQualityPlanApplicability").RequireAuthorization("perm:quality.read");

        g.MapPost("/applicability/generate", async (Guid orgId, GeneratePlanInspectionsRequest dto, QualityPlanInspectionService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GenerateFromApplicabilityAsync(ctx, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GenerateQualityPlanInspections").RequireAuthorization("perm:quality.inspect");

        // ---- Plan inspections ----
        g.MapGet("/plan-inspections", async (Guid orgId, Guid? caseId, Guid? assignedTo, Guid? planVersionId,
            string? status, string? stageCode, DateTimeOffset? fromUtc, DateTimeOffset? toUtc,
            int? page, int? pageSize, QualityPlanInspectionService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListAsync(ctx, caseId, assignedTo, planVersionId, status, stageCode,
                fromUtc, toUtc, page ?? 1, pageSize ?? 25, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListQualityPlanInspections").RequireAuthorization("perm:quality.read");

        g.MapPost("/plan-inspections", async (Guid orgId, CreatePlanInspectionRequest dto, QualityPlanInspectionService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.CreateManualAsync(ctx, dto, ct);
            return outcome.IsSuccess
                ? Results.Created($"/api/v1/orgs/{orgId}/quality/plan-inspections/{outcome.Value.Summary.InspectionId}", outcome.Value)
                : Fail(outcome.Error, http);
        }).WithName("CreateQualityPlanInspection").RequireAuthorization("perm:quality.inspect");

        g.MapGet("/plan-inspections/{inspectionId:guid}", async (Guid orgId, Guid inspectionId, QualityPlanInspectionService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetAsync(ctx, inspectionId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetQualityPlanInspection").RequireAuthorization("perm:quality.read");

        g.MapGet("/plan-inspections/{inspectionId:guid}/history", async (Guid orgId, Guid inspectionId, QualityPlanInspectionService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetHistoryAsync(ctx, inspectionId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetQualityPlanInspectionHistory").RequireAuthorization("perm:quality.read");

        g.MapPost("/plan-inspections/{inspectionId:guid}/assign", async (Guid orgId, Guid inspectionId, AssignPlanInspectionRequest dto, QualityPlanInspectionService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.AssignAsync(ctx, inspectionId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("AssignQualityPlanInspection").RequireAuthorization("perm:quality.review");

        g.MapPost("/plan-inspections/{inspectionId:guid}/start", async (Guid orgId, Guid inspectionId, QualityPlanInspectionService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.StartAsync(ctx, inspectionId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("StartQualityPlanInspection").RequireAuthorization("perm:quality.inspect");

        g.MapPut("/plan-inspections/{inspectionId:guid}/draft", async (Guid orgId, Guid inspectionId, SaveInspectionValuesRequest dto, QualityPlanInspectionService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.SaveDraftAsync(ctx, inspectionId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("SaveQualityPlanInspectionDraft").RequireAuthorization("perm:quality.inspect");

        g.MapPost("/plan-inspections/{inspectionId:guid}/evidence", async (Guid orgId, Guid inspectionId, HttpContext http,
            QualityPlanInspectionService service, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            if (!http.Request.HasFormContentType) return Fail(DomainErrors.Validation("Multipart form data is required."), http);
            var form = await http.Request.ReadFormAsync(ct);
            var file = form.Files.FirstOrDefault();
            if (file is null || file.Length == 0) return Fail(DomainErrors.Validation("An evidence file is required."), http);
            var fieldCode = form["fieldCode"].FirstOrDefault();
            var description = form["description"].FirstOrDefault();
            await using var stream = file.OpenReadStream();
            var outcome = await service.UploadEvidenceAsync(ctx, inspectionId, fieldCode, description,
                file.FileName, file.ContentType, stream, ct);
            return outcome.IsSuccess
                ? Results.Created($"/api/v1/orgs/{orgId}/quality/evidence/{outcome.Value.EvidenceId}", outcome.Value)
                : Fail(outcome.Error, http);
        }).WithName("UploadQualityInspectionEvidence").RequireAuthorization("perm:quality.inspect");

        g.MapGet("/evidence/{evidenceId:guid}/download", async (Guid orgId, Guid evidenceId, QualityPlanInspectionService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.DownloadEvidenceAsync(ctx, evidenceId, ct);
            if (outcome.IsFailure) return Fail(outcome.Error, http);
            var file = outcome.Value;
            return Results.File(file.Content, file.ContentType, fileDownloadName: file.FileName);
        }).WithName("DownloadQualityInspectionEvidence").RequireAuthorization("perm:quality.read");

        g.MapPost("/plan-inspections/{inspectionId:guid}/submit", async (Guid orgId, Guid inspectionId, SubmitPlanInspectionRequest dto, QualityPlanInspectionService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.SubmitAsync(ctx, inspectionId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("SubmitQualityPlanInspection").RequireAuthorization("perm:quality.inspect");

        g.MapPost("/plan-inspections/{inspectionId:guid}/review", async (Guid orgId, Guid inspectionId, ReviewPlanInspectionRequest dto, QualityPlanInspectionService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ReviewAsync(ctx, inspectionId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ReviewQualityPlanInspection").RequireAuthorization("perm:quality.review");

        g.MapPost("/plan-inspections/{inspectionId:guid}/conditional-accept", async (Guid orgId, Guid inspectionId, ConditionalAcceptRequest dto, QualityPlanInspectionService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ConditionalAcceptAsync(ctx, inspectionId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ConditionallyAcceptQualityPlanInspection").RequireAuthorization("perm:quality.release");

        g.MapPost("/plan-inspections/{inspectionId:guid}/cancel", async (Guid orgId, Guid inspectionId, CancelPlanInspectionRequest dto, QualityPlanInspectionService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.CancelAsync(ctx, inspectionId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("CancelQualityPlanInspection").RequireAuthorization("perm:quality.review");

        g.MapPost("/plan-inspections/{inspectionId:guid}/reinspect", async (Guid orgId, Guid inspectionId, ReinspectRequest dto, QualityPlanInspectionService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ReinspectAsync(ctx, inspectionId, dto, ct);
            return outcome.IsSuccess
                ? Results.Created($"/api/v1/orgs/{orgId}/quality/plan-inspections/{outcome.Value.Summary.InspectionId}", outcome.Value)
                : Fail(outcome.Error, http);
        }).WithName("ReinspectQualityPlanInspection").RequireAuthorization("perm:quality.inspect");

        // ---- Plan nonconformances ----
        g.MapGet("/plan-nonconformances", async (Guid orgId, Guid? caseId, Guid? inspectionId, string? status,
            string? severity, int? page, int? pageSize, QualityPlanNonconformanceService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListAsync(ctx, caseId, inspectionId, status, severity, page ?? 1, pageSize ?? 25, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListQualityPlanNonconformances").RequireAuthorization("perm:quality.read");

        g.MapPost("/plan-nonconformances", async (Guid orgId, CreatePlanNonconformanceRequest dto, QualityPlanNonconformanceService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.CreateAsync(ctx, dto, ct);
            return outcome.IsSuccess
                ? Results.Created($"/api/v1/orgs/{orgId}/quality/plan-nonconformances/{outcome.Value.NcrId}", outcome.Value)
                : Fail(outcome.Error, http);
        }).WithName("CreateQualityPlanNonconformance").RequireAuthorization("perm:quality.inspect");

        g.MapGet("/plan-nonconformances/{ncrId:guid}", async (Guid orgId, Guid ncrId, QualityPlanNonconformanceService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetAsync(ctx, ncrId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetQualityPlanNonconformance").RequireAuthorization("perm:quality.read");

        g.MapPut("/plan-nonconformances/{ncrId:guid}", async (Guid orgId, Guid ncrId, UpdatePlanNonconformanceRequest dto, QualityPlanNonconformanceService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.UpdateAsync(ctx, ncrId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("UpdateQualityPlanNonconformance").RequireAuthorization("perm:quality.inspect");

        g.MapPost("/plan-nonconformances/{ncrId:guid}/disposition", async (Guid orgId, Guid ncrId, DispositionPlanNonconformanceRequest dto, QualityPlanNonconformanceService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.DispositionAsync(ctx, ncrId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("DispositionQualityPlanNonconformance").RequireAuthorization("perm:quality.review");

        g.MapPost("/plan-nonconformances/{ncrId:guid}/request-rework", async (Guid orgId, Guid ncrId, RequestPlanReworkRequest dto, QualityPlanNonconformanceService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.RequestReworkAsync(ctx, ncrId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("RequestQualityPlanRework").RequireAuthorization("perm:quality.inspect");

        g.MapPost("/plan-nonconformances/{ncrId:guid}/close", async (Guid orgId, Guid ncrId, ClosePlanNonconformanceRequest dto, QualityPlanNonconformanceService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.CloseAsync(ctx, ncrId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("CloseQualityPlanNonconformance").RequireAuthorization("perm:quality.review");

        // ---- Plan holds ----
        g.MapGet("/plan-holds", async (Guid orgId, Guid? caseId, string? status, bool? blockingOnly,
            int? page, int? pageSize, QualityPlanHoldService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListAsync(ctx, caseId, status, blockingOnly ?? false,
                page ?? 1, pageSize ?? 25, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListQualityPlanHolds").RequireAuthorization("perm:quality.read");

        g.MapPost("/plan-holds", async (Guid orgId, CreatePlanHoldRequest dto, QualityPlanHoldService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.CreateAsync(ctx, dto, ct);
            return outcome.IsSuccess
                ? Results.Created($"/api/v1/orgs/{orgId}/quality/plan-holds/{outcome.Value.HoldId}", outcome.Value)
                : Fail(outcome.Error, http);
        }).WithName("CreateQualityPlanHold").RequireAuthorization("perm:quality.inspect");

        g.MapGet("/plan-holds/{holdId:guid}", async (Guid orgId, Guid holdId, QualityPlanHoldService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetAsync(ctx, holdId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetQualityPlanHold").RequireAuthorization("perm:quality.read");

        g.MapPost("/plan-holds/{holdId:guid}/assign", async (Guid orgId, Guid holdId, AssignPlanHoldRequest dto, QualityPlanHoldService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.AssignAsync(ctx, holdId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("AssignQualityPlanHold").RequireAuthorization("perm:quality.review");

        g.MapPost("/plan-holds/{holdId:guid}/request-release", async (Guid orgId, Guid holdId, PlanHoldDecisionRequest dto, QualityPlanHoldService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.RequestReleaseAsync(ctx, holdId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("RequestQualityPlanHoldRelease").RequireAuthorization("perm:quality.inspect");

        g.MapPost("/plan-holds/{holdId:guid}/release", async (Guid orgId, Guid holdId, PlanHoldDecisionRequest dto, QualityPlanHoldService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ReleaseAsync(ctx, holdId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ReleaseQualityPlanHold").RequireAuthorization("perm:quality.release");

        // ---- Releases queue / details ----
        g.MapGet("/releases", async (Guid orgId, string? status, Guid? caseId, int? page, int? pageSize,
            QualityReleaseService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListQueueAsync(ctx, status, caseId, page ?? 1, pageSize ?? 25, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListQualityReleaseQueue").RequireAuthorization("perm:quality.read");

        g.MapGet("/releases/{releaseId:guid}", async (Guid orgId, Guid releaseId, QualityReleaseService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetQueueItemAsync(ctx, releaseId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetQualityReleaseQueueItem").RequireAuthorization("perm:quality.read");

        // ---- Analytics + command center ----
        g.MapGet("/analytics", async (Guid orgId, DateTimeOffset? fromUtc, DateTimeOffset? toUtc,
            QualityPlanAnalyticsService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetAnalyticsAsync(ctx, fromUtc, toUtc, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetQualityPlanAnalytics").RequireAuthorization("perm:quality.read");

        g.MapGet("/overview", async (Guid orgId, QualityPlanAnalyticsService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetCommandCenterAsync(ctx, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetQualityPlanCommandCenter").RequireAuthorization("perm:quality.read");

        return app;
    }

    private static MembershipContext? Ctx(HttpContext http) => MembershipAccess.GetContext(http);

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}
