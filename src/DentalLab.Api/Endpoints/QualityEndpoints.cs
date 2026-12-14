// Batch87: quality registry, genealogy, and metrics. Reads need
// quality.read; NCR writes quality.inspect (resolve/close need
// quality.override); investigations quality.inspect; corrective actions
// capa.manage; holds create quality.inspect / release quality.override;
// templates create/submit quality.inspect, approve/release quality.override.

using DentalLab.Api.Authorization;
using DentalLab.Api.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Middleware;
using DentalLab.Application.Quality;
using DentalLab.Domain.Common;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public static class QualityEndpoints
{
    public static IEndpointRouteBuilder MapQuality(this IEndpointRouteBuilder app)
    {
        var orgs = app.MapGroup("/api/v1/orgs").WithTags("Quality").RequireAuthorization();
        var q = app.MapGroup("/api/v1/quality").WithTags("Quality").RequireAuthorization();
        var cases = app.MapGroup("/api/v1/cases").WithTags("Quality").RequireAuthorization();

        orgs.MapGet("/{orgId:guid}/quality/templates", async (
                Guid orgId, QualityTemplateService service, HttpContext http,
                string? query = null, string? category = null, CancellationToken ct = default) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.SearchAsync(ctx, query, category, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("SearchQualityTemplates").RequireAuthorization("perm:quality.read");

        orgs.MapPost("/{orgId:guid}/quality/templates", async (
                Guid orgId, Quality.CreateTemplateRequest dto, QualityTemplateService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.CreateAsync(ctx, dto.Title, dto.Category, dto.Stage, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/quality/templates/{outcome.Value.TemplateId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("CreateQualityTemplate").RequireAuthorization("perm:quality.inspect")
            .AddEndpointFilter<ValidationFilter<Quality.CreateTemplateRequest>>();

        q.MapGet("/templates/{id:guid}", async (
                Guid id, QualityTemplateService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetQualityTemplate").RequireAuthorization("perm:quality.read");

        q.MapGet("/templates/{id:guid}/revisions", async (
                Guid id, QualityTemplateService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListRevisionsAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListQualityTemplateRevisions").RequireAuthorization("perm:quality.read");

        q.MapPost("/templates/{id:guid}/revisions", async (
                Guid id, Quality.AddTemplateRevisionRequest dto, QualityTemplateService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.AddRevisionAsync(ctx, id, dto.Title, dto.ItemsJson, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/quality/templates/{id}/revisions/{outcome.Value.RevisionId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("AddQualityTemplateRevision").RequireAuthorization("perm:quality.inspect")
            .AddEndpointFilter<ValidationFilter<Quality.AddTemplateRevisionRequest>>();

        q.MapPost("/templates/{id:guid}/submit", async (
                Guid id, QualityTemplateService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.SubmitAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("SubmitQualityTemplate").RequireAuthorization("perm:quality.inspect");

        q.MapPost("/templates/{id:guid}/request-changes", async (
                Guid id, QualityTemplateService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.RequestChangesAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("RequestQualityTemplateChanges").RequireAuthorization("perm:quality.inspect");

        q.MapPost("/templates/{id:guid}/approve", async (
                Guid id, QualityTemplateService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ApproveAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ApproveQualityTemplate").RequireAuthorization("perm:quality.override");

        q.MapPost("/templates/{id:guid}/release", async (
                Guid id, QualityTemplateService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ReleaseAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ReleaseQualityTemplate").RequireAuthorization("perm:quality.override");

        q.MapPost("/templates/{id:guid}/supersede", async (
                Guid id, Quality.SupersedeTemplateRequest dto, QualityTemplateService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.SupersedeAsync(ctx, id, dto.SupersedingTemplateId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("SupersedeQualityTemplate").RequireAuthorization("perm:quality.inspect")
            .AddEndpointFilter<ValidationFilter<Quality.SupersedeTemplateRequest>>();

        q.MapPost("/templates/{id:guid}/archive", async (
                Guid id, QualityTemplateService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ArchiveAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ArchiveQualityTemplate").RequireAuthorization("perm:quality.inspect");

        orgs.MapGet("/{orgId:guid}/quality/ncrs/open", async (
                Guid orgId, NonconformanceService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListOpenAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListOpenNonconformances").RequireAuthorization("perm:quality.read");

        cases.MapGet("/{id:guid}/ncrs", async (
                Guid id, NonconformanceService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListForCaseAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListCaseNonconformances").RequireAuthorization("perm:quality.read");

        cases.MapPost("/{id:guid}/ncrs", async (
                Guid id, Quality.CreateNonconformanceRequest dto, NonconformanceService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.CreateAsync(ctx, id, dto.InspectionId, dto.Category,
                    dto.Title, dto.Description, dto.EvidenceAssetId, dto.TaskId, dto.OperationId,
                    dto.EquipmentId, dto.MaterialMovementId, dto.OpKey, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/quality/ncrs/{outcome.Value.NcrId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("CreateNonconformance").RequireAuthorization("perm:quality.inspect")
            .AddEndpointFilter<ValidationFilter<Quality.CreateNonconformanceRequest>>();

        q.MapGet("/ncrs/{id:guid}", async (
                Guid id, NonconformanceService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetNonconformance").RequireAuthorization("perm:quality.read");

        q.MapPost("/ncrs/{id:guid}/transitions", async (
                Guid id, Quality.TransitionNonconformanceRequest dto, NonconformanceService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.TransitionAsync(ctx, id, dto.ToStatus, dto.OwnerId, dto.ResolutionNote, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("TransitionNonconformance").RequireAuthorization("perm:quality.inspect")
            .AddEndpointFilter<ValidationFilter<Quality.TransitionNonconformanceRequest>>();

        q.MapPost("/ncrs/{id:guid}/rework-link", async (
                Guid id, Quality.LinkReworkRequest dto, NonconformanceService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.LinkReworkAsync(ctx, id, dto.ReworkTaskId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("LinkNcrRework").RequireAuthorization("perm:quality.inspect")
            .AddEndpointFilter<ValidationFilter<Quality.LinkReworkRequest>>();

        q.MapGet("/ncrs/{id:guid}/investigation", async (
                Guid id, InvestigationService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetByNcrAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetNcrInvestigation").RequireAuthorization("perm:quality.read");

        q.MapPost("/ncrs/{id:guid}/investigation", async (
                Guid id, Quality.StartInvestigationRequest dto, InvestigationService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.StartAsync(ctx, id, dto.OwnerId, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/quality/investigations/{outcome.Value.InvestigationId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("StartNcrInvestigation").RequireAuthorization("perm:quality.inspect")
            .AddEndpointFilter<ValidationFilter<Quality.StartInvestigationRequest>>();

        q.MapPut("/investigations/{id:guid}", async (
                Guid id, Quality.UpdateInvestigationRequest dto, InvestigationService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.UpdateFindingsAsync(ctx, id, dto.Findings, dto.Cause, dto.CauseStatus, dto.ReviewerId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("UpdateInvestigation").RequireAuthorization("perm:quality.inspect")
            .AddEndpointFilter<ValidationFilter<Quality.UpdateInvestigationRequest>>();

        q.MapPost("/investigations/{id:guid}/close", async (
                Guid id, InvestigationService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.CloseAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("CloseInvestigation").RequireAuthorization("perm:quality.inspect");

        q.MapGet("/investigations/{id:guid}/actions", async (
                Guid id, InvestigationService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListActionsAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListCorrectiveActions").RequireAuthorization("perm:quality.read");

        q.MapPost("/investigations/{id:guid}/actions", async (
                Guid id, Quality.CreateCorrectiveActionRequest dto, InvestigationService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.CreateActionAsync(ctx, id, dto.Title, dto.ResponsibleId, dto.DueDate, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/quality/actions/{outcome.Value.ActionId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("CreateCorrectiveAction").RequireAuthorization("perm:capa.manage")
            .AddEndpointFilter<ValidationFilter<Quality.CreateCorrectiveActionRequest>>();

        q.MapPost("/actions/{id:guid}/complete", async (
                Guid id, Quality.CompleteActionRequest dto, InvestigationService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.CompleteActionAsync(ctx, id, dto.Note, dto.EvidenceAssetId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("CompleteCorrectiveAction").RequireAuthorization("perm:capa.manage")
            .AddEndpointFilter<ValidationFilter<Quality.CompleteActionRequest>>();

        q.MapPost("/actions/{id:guid}/verify", async (
                Guid id, Quality.VerifyActionRequest dto, InvestigationService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.VerifyActionAsync(ctx, id, dto.Result, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("VerifyCorrectiveAction").RequireAuthorization("perm:capa.manage")
            .AddEndpointFilter<ValidationFilter<Quality.VerifyActionRequest>>();

        q.MapPost("/actions/{id:guid}/close", async (
                Guid id, InvestigationService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.CloseActionAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("CloseCorrectiveAction").RequireAuthorization("perm:capa.manage");

        q.MapGet("/actions/{id:guid}", async (
                Guid id, InvestigationService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetActionAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetCorrectiveAction").RequireAuthorization("perm:quality.read");

        q.MapGet("/actions/{id:guid}/effectiveness", async (
                Guid id, InvestigationService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListEffectivenessAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListCapaEffectiveness").RequireAuthorization("perm:quality.read");

        q.MapPost("/actions/{id:guid}/effectiveness", async (
                Guid id, Quality.SubmitCapaEffectivenessRequest dto, InvestigationService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.SubmitEffectivenessAsync(ctx, id, dto.Method,
                    dto.WindowStart, dto.WindowEnd, dto.Result, dto.EvidenceAssetId, dto.Note, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/quality/actions/{id}/effectiveness", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("SubmitCapaEffectiveness").RequireAuthorization("perm:capa.manage")
            .AddEndpointFilter<ValidationFilter<Quality.SubmitCapaEffectivenessRequest>>();

        orgs.MapGet("/{orgId:guid}/quality/holds", async (
                Guid orgId, QualityHoldService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListRecentAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListQualityHolds").RequireAuthorization("perm:quality.read");

        orgs.MapPost("/{orgId:guid}/quality/holds", async (
                Guid orgId, Quality.CreateHoldRequest dto, QualityHoldService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.CreateAsync(ctx, dto.ScopeKind, dto.ScopeId, dto.Reason, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/quality/holds/{outcome.Value.HoldId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("CreateQualityHold").RequireAuthorization("perm:quality.inspect")
            .AddEndpointFilter<ValidationFilter<Quality.CreateHoldRequest>>();

        q.MapPost("/holds/{id:guid}/release", async (
                Guid id, Quality.ReleaseHoldRequest dto, QualityHoldService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ReleaseAsync(ctx, id, dto.ReleaseNote, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ReleaseQualityHold").RequireAuthorization("perm:quality.override")
            .AddEndpointFilter<ValidationFilter<Quality.ReleaseHoldRequest>>();

        cases.MapGet("/{id:guid}/genealogy", async (
                Guid id, ProductGenealogyService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetCaseGenealogyAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetCaseGenealogy").RequireAuthorization("perm:quality.read");

        orgs.MapGet("/{orgId:guid}/quality/impact/lot", async (
                Guid orgId, ProductGenealogyService service, HttpContext http,
                Guid itemId, string lot, CancellationToken ct = default) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.LotImpactAsync(ctx, itemId, lot, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("LotImpact").RequireAuthorization("perm:quality.read");

        orgs.MapGet("/{orgId:guid}/quality/impact/equipment", async (
                Guid orgId, ProductGenealogyService service, HttpContext http,
                Guid equipmentId, DateTimeOffset? from = null, DateTimeOffset? to = null,
                CancellationToken ct = default) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.EquipmentImpactAsync(ctx, equipmentId, from, to, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("EquipmentImpact").RequireAuthorization("perm:quality.read");

        orgs.MapGet("/{orgId:guid}/quality/metrics", async (
                Guid orgId, QualityMetricsService service, HttpContext http,
                int days = 30, CancellationToken ct = default) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.GetAsync(ctx, days, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("QualityMetrics").RequireAuthorization("perm:quality.read");

        // Phase 35: inspection results require an independent review before they
        // can participate as approved final-inspection evidence.
        orgs.MapGet("/{orgId:guid}/quality/inspections/pending-review", async (
                Guid orgId, InspectionReviewService service, HttpContext http,
                int limit = 50, CancellationToken ct = default) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListPendingAsync(ctx, limit, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("PendingInspectionReviews").RequireAuthorization("perm:quality.read");

        cases.MapGet("/{id:guid}/inspections/{inspectionId:guid}/workspace", async (
                Guid id, Guid inspectionId, InspectionWorkspaceService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetAsync(ctx, id, inspectionId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("InspectionWorkspace").RequireAuthorization("perm:quality.read");

        q.MapPost("/inspections/{id:guid}/review", async (
                Guid id, Quality.ReviewInspectionRequest dto, InspectionReviewService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ReviewAsync(ctx, id, dto.Decision, dto.Note, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ReviewInspection").RequireAuthorization("perm:quality.override");

        // Phase 35: product quality release is separate from Case completion and
        // shipment dispatch. Readiness is evaluated from live source records.
        orgs.MapGet("/{orgId:guid}/quality/releases/readiness", async (
                Guid orgId, Guid caseId, QualityReleaseService service, HttpContext http,
                CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.EvaluateAsync(ctx, caseId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("QualityReleaseReadiness").RequireAuthorization("perm:quality.read");

        cases.MapGet("/{id:guid}/quality-releases", async (
                Guid id, QualityReleaseService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListForCaseAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListQualityReleases").RequireAuthorization("perm:quality.read");

        cases.MapPost("/{id:guid}/quality-releases", async (
                Guid id, Quality.RequestQualityReleaseRequest dto, QualityReleaseService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.RequestAsync(ctx, id, dto.Note, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/quality/releases/{outcome.Value.ReleaseId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("RequestQualityRelease").RequireAuthorization("perm:quality.inspect");

        q.MapPost("/releases/{id:guid}/decision", async (
                Guid id, Quality.DecideQualityReleaseRequest dto, QualityReleaseService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.DecideAsync(ctx, id, dto.Decision, dto.Note, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("DecideQualityRelease").RequireAuthorization("perm:quality.override");

        q.MapPost("/releases/{id:guid}/restrict", async (
                Guid id, Quality.RestrictQualityReleaseRequest dto, QualityReleaseService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.RestrictAsync(ctx, id, dto.Reason, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("RestrictQualityRelease").RequireAuthorization("perm:quality.override");

        return app;
    }

    private static Application.Identity.MembershipContext? Ctx(HttpContext http) =>
        MembershipAccess.GetContext(http);

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}
