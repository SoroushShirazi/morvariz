// Module 08: CAPA & Root Cause Analysis API surface. Every route is
// organization-scoped, authenticated and permission-checked; services enforce
// tenant/branch checks, rowversion concurrency, separation of duties and
// server-side lifecycle/closure validation.

using DentalLab.Api.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Middleware;
using DentalLab.Application.Capa;
using DentalLab.Application.Identity;
using DentalLab.Application.Queue;
using DentalLab.Domain.Common;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public sealed record CapaExpectedVersionRequest(string? ExpectedRowVersion);
public sealed record CapaReasonRequest(string? Reason, string? Note, string? ExpectedRowVersion);

public static class AdvancedCapaEndpoints
{
    public static IEndpointRouteBuilder MapAdvancedCapa(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/v1/orgs/{orgId:guid}/capa")
            .WithTags("CAPA & Root Cause Analysis").RequireAuthorization();

        // ---- Settings / catalog / risk models ----
        g.MapGet("/settings", async (Guid orgId, CapaCatalogService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetSettingsAsync(ctx, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetCapaSettings").RequireAuthorization("perm:capa.read");

        g.MapPut("/settings", async (Guid orgId, CapaSettingsInput dto, CapaCatalogService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.UpdateSettingsAsync(ctx, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("UpdateCapaSettings").RequireAuthorization("perm:capa.settings.manage");

        g.MapGet("/classifications", async (Guid orgId, bool? activeOnly, CapaCatalogService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListClassificationsAsync(ctx, activeOnly ?? false, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListCapaClassifications").RequireAuthorization("perm:capa.read");

        g.MapPost("/classifications", async (Guid orgId, CapaClassificationInput dto, CapaCatalogService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.CreateClassificationAsync(ctx, dto, ct);
            return outcome.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/capa/classifications/{outcome.Value.ClassificationId}", outcome.Value) : Fail(outcome.Error, http);
        }).WithName("CreateCapaClassification").RequireAuthorization("perm:capa.settings.manage");

        g.MapPut("/classifications/{classificationId:guid}", async (Guid orgId, Guid classificationId, CapaClassificationInput dto, CapaCatalogService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.UpdateClassificationAsync(ctx, classificationId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("UpdateCapaClassification").RequireAuthorization("perm:capa.settings.manage");

        g.MapGet("/risk-models", async (Guid orgId, bool? activeOnly, CapaCatalogService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListRiskModelsAsync(ctx, activeOnly ?? false, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListCapaRiskModels").RequireAuthorization("perm:capa.read");

        g.MapPost("/risk-models", async (Guid orgId, CapaRiskModelInput dto, CapaCatalogService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.CreateRiskModelAsync(ctx, dto, ct);
            return outcome.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/capa/risk-models/{outcome.Value.RiskModelId}", outcome.Value) : Fail(outcome.Error, http);
        }).WithName("CreateCapaRiskModel").RequireAuthorization("perm:capa.settings.manage");

        g.MapPut("/risk-models/{riskModelId:guid}", async (Guid orgId, Guid riskModelId, CapaRiskModelInput dto, CapaCatalogService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.UpdateRiskModelAsync(ctx, riskModelId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("UpdateCapaRiskModel").RequireAuthorization("perm:capa.settings.manage");

        g.MapPost("/risk-models/{riskModelId:guid}/approve", async (Guid orgId, Guid riskModelId, CapaCatalogService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ApproveRiskModelAsync(ctx, riskModelId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ApproveCapaRiskModel").RequireAuthorization("perm:capa.settings.manage");

        // ---- Source discovery ----
        g.MapGet("/sources", async (Guid orgId, string? sourceType, string? query, int? limit, CapaManagementService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.SearchSourcesAsync(ctx, sourceType, query, limit ?? 30, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("SearchCapaSources").RequireAuthorization("perm:capa.read");

        g.MapGet("/sources/{sourceType}/{sourceId:guid}", async (Guid orgId, string sourceType, Guid sourceId, CapaManagementService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.PreviewSourceAsync(ctx, sourceType, sourceId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("PreviewCapaSource").RequireAuthorization("perm:capa.read");

        // ---- Static analytics / overview routes before /{capaId} ----
        g.MapGet("/overview", async (Guid orgId, CapaAnalyticsService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetOverviewAsync(ctx, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetCapaCommandCenter").RequireAuthorization("perm:capa.analytics");

        g.MapGet("/analytics", async (Guid orgId, DateTimeOffset? fromUtc, DateTimeOffset? toUtc, CapaAnalyticsService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetAnalyticsAsync(ctx, fromUtc, toUtc, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetCapaAnalytics").RequireAuthorization("perm:capa.analytics");

        g.MapGet("/analytics/overview", async (Guid orgId, DateTimeOffset? fromUtc, DateTimeOffset? toUtc, CapaAnalyticsService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetAnalyticsAsync(ctx, fromUtc, toUtc, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetCapaAnalyticsOverview").RequireAuthorization("perm:capa.analytics");

        g.MapGet("/analytics/status", async (Guid orgId, DateTimeOffset? fromUtc, DateTimeOffset? toUtc, CapaAnalyticsService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetAnalyticsAsync(ctx, fromUtc, toUtc, ct);
            return outcome.IsSuccess ? Results.Ok(new { fromUtc = outcome.Value.FromUtc, toUtc = outcome.Value.ToUtc, generatedAtUtc = outcome.Value.GeneratedAtUtc, byStatus = outcome.Value.ByStatus, definitions = outcome.Value.Definitions }) : Fail(outcome.Error, http);
        }).WithName("GetCapaStatusAnalytics").RequireAuthorization("perm:capa.analytics");

        g.MapGet("/analytics/root-causes", async (Guid orgId, CapaAnalyticsService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetRootCauseAnalyticsAsync(ctx, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetCapaRootCauseAnalytics").RequireAuthorization("perm:capa.analytics");

        g.MapGet("/analytics/actions", async (Guid orgId, CapaAnalyticsService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetActionAnalyticsAsync(ctx, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetCapaActionAnalytics").RequireAuthorization("perm:capa.analytics");

        g.MapGet("/analytics/effectiveness", async (Guid orgId, CapaAnalyticsService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetEffectivenessAnalyticsAsync(ctx, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetCapaEffectivenessAnalytics").RequireAuthorization("perm:capa.analytics");

        g.MapGet("/analytics/recurrence", async (Guid orgId, CapaAnalyticsService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetRecurrenceAnalyticsAsync(ctx, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetCapaRecurrenceAnalytics").RequireAuthorization("perm:capa.analytics");

        g.MapGet("/analytics/durations", async (Guid orgId, CapaAnalyticsService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetDurationAnalyticsAsync(ctx, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetCapaDurationAnalytics").RequireAuthorization("perm:capa.analytics");

        g.MapGet("/analytics/overdue", async (Guid orgId, CapaAnalyticsService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetOverdueAnalyticsAsync(ctx, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetCapaOverdueAnalytics").RequireAuthorization("perm:capa.analytics");

        // ---- Maintenance sweep ----
        g.MapPost("/maintenance/scan", async (Guid orgId, CapaMaintenanceService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            if (!ctx.Has("capa.manage")) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ScanAsync(ctx.OrgId, ctx.MembershipId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ScanCapaMaintenance").RequireAuthorization("perm:capa.manage");

        g.MapPost("/maintenance/scan-job", async (Guid orgId, IJobQueue queue, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            if (!ctx.Has("capa.manage")) return Fail(DomainErrors.Forbidden(), http);
            var payload = System.Text.Json.JsonSerializer.Serialize(new { orgId = ctx.OrgId, actorMembershipId = ctx.MembershipId });
            var enqueued = await queue.EnqueueAsync(new JobRequest(
                CapaJobTypes.MaintenanceScan, payload, ctx.OrgId,
                $"capa-maintenance:{ctx.OrgId:N}:{DateTimeOffset.UtcNow:yyyyMMddHH}",
                Priority: 40), ct);
            return enqueued.IsSuccess
                ? Results.Accepted($"/api/v1/orgs/{orgId}/capa/maintenance/scan-job", new { jobId = enqueued.Value })
                : Fail(enqueued.Error, http);
        }).WithName("EnqueueCapaMaintenanceScan").RequireAuthorization("perm:capa.manage");

        // ---- CAPA directory / lifecycle ----
        g.MapGet("/", async (Guid orgId, string? query, string? status, string? classification, string? riskCategory,
            string? priority, Guid? ownerMembershipId, Guid? departmentOrgUnitId, Guid? workCenterId,
            string? sourceType, DateOnly? createdFrom, DateOnly? createdTo, DateOnly? dueFrom, DateOnly? dueTo,
            bool? overdueOnly, int? page, int? pageSize, CapaManagementService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListAsync(ctx, query, status, classification, riskCategory, priority,
                ownerMembershipId, departmentOrgUnitId, workCenterId, sourceType, createdFrom, createdTo,
                dueFrom, dueTo, overdueOnly ?? false, page ?? 1, pageSize ?? 25, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListCapas").RequireAuthorization("perm:capa.read");

        g.MapPost("/", async (Guid orgId, CreateCapaRequest dto, CapaManagementService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.CreateAsync(ctx, dto, ct);
            return outcome.IsSuccess
                ? Results.Created($"/api/v1/orgs/{orgId}/capa/{outcome.Value.CapaId}", outcome.Value)
                : Fail(outcome.Error, http);
        }).WithName("CreateCapa").RequireAuthorization("perm:capa.manage");

        g.MapPost("/from-source", async (Guid orgId, CreateCapaFromSourceRequest dto, CapaManagementService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.CreateFromSourceAsync(ctx, dto, ct);
            return outcome.IsSuccess
                ? Results.Created($"/api/v1/orgs/{orgId}/capa/{outcome.Value.CapaId}", outcome.Value)
                : Fail(outcome.Error, http);
        }).WithName("CreateCapaFromSource").RequireAuthorization("perm:capa.manage");

        g.MapGet("/{capaId:guid}", async (Guid orgId, Guid capaId, CapaManagementService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetAsync(ctx, capaId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetCapa").RequireAuthorization("perm:capa.read");

        g.MapPut("/{capaId:guid}", async (Guid orgId, Guid capaId, UpdateCapaRequest dto, CapaManagementService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.UpdateAsync(ctx, capaId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("UpdateCapa").RequireAuthorization("perm:capa.manage");

        g.MapPost("/{capaId:guid}/submit", async (Guid orgId, Guid capaId, string? expectedRowVersion, CapaManagementService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.SubmitAsync(ctx, capaId, expectedRowVersion, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("SubmitCapa").RequireAuthorization("perm:capa.manage");

        g.MapPost("/{capaId:guid}/start-review", async (Guid orgId, Guid capaId, CapaDecisionRequest dto, CapaManagementService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.StartReviewAsync(ctx, capaId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("StartCapaReview").RequireAuthorization("perm:capa.review");

        g.MapPost("/{capaId:guid}/approve-problem-statement", async (Guid orgId, Guid capaId, CapaDecisionRequest dto, CapaManagementService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ApproveProblemStatementAsync(ctx, capaId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ApproveCapaProblemStatement").RequireAuthorization("perm:capa.review");

        g.MapPost("/{capaId:guid}/assign", async (Guid orgId, Guid capaId, AssignCapaRequest dto, CapaManagementService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.AssignAsync(ctx, capaId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("AssignCapa").RequireAuthorization("perm:capa.manage");

        g.MapPost("/{capaId:guid}/reject", async (Guid orgId, Guid capaId, CapaDecisionRequest dto, CapaManagementService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.RejectAsync(ctx, capaId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("RejectCapa").RequireAuthorization("perm:capa.review");

        g.MapPost("/{capaId:guid}/cancel", async (Guid orgId, Guid capaId, CapaDecisionRequest dto, CapaManagementService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.CancelAsync(ctx, capaId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("CancelCapa").RequireAuthorization("perm:capa.manage");

        g.MapPost("/{capaId:guid}/reopen", async (Guid orgId, Guid capaId, CapaReopenRequest dto, CapaManagementService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ReopenAsync(ctx, capaId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ReopenCapa").RequireAuthorization("perm:capa.reopen");

        g.MapGet("/{capaId:guid}/history", async (Guid orgId, Guid capaId, CapaManagementService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetHistoryAsync(ctx, capaId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetCapaHistory").RequireAuthorization("perm:capa.read");

        // ---- Problem statement / scope / impact ----
        g.MapGet("/{capaId:guid}/problem-statement", async (Guid orgId, Guid capaId, CapaManagementService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetProblemStatementAsync(ctx, capaId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetCapaProblemStatement").RequireAuthorization("perm:capa.read");

        g.MapGet("/{capaId:guid}/problem-statement/history", async (Guid orgId, Guid capaId, CapaManagementService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListProblemStatementsAsync(ctx, capaId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListCapaProblemStatements").RequireAuthorization("perm:capa.read");

        g.MapPost("/{capaId:guid}/problem-statement", async (Guid orgId, Guid capaId, CapaProblemStatementInput dto, CapaManagementService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.SaveProblemStatementAsync(ctx, capaId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("SaveCapaProblemStatement").RequireAuthorization("perm:capa.manage");

        g.MapGet("/{capaId:guid}/scope", async (Guid orgId, Guid capaId, CapaManagementService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListScopesAsync(ctx, capaId, ct);
            if (outcome.IsFailure) return Fail(outcome.Error, http);
            return outcome.Value.Count == 0 ? Results.NotFound() : Results.Ok(outcome.Value[0]);
        }).WithName("GetCapaScope").RequireAuthorization("perm:capa.read");

        g.MapGet("/{capaId:guid}/scope/history", async (Guid orgId, Guid capaId, CapaManagementService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListScopesAsync(ctx, capaId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListCapaScopeHistory").RequireAuthorization("perm:capa.read");

        g.MapPost("/{capaId:guid}/scope", async (Guid orgId, Guid capaId, CapaScopeInput dto, CapaManagementService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.SaveScopeAsync(ctx, capaId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("SaveCapaScope").RequireAuthorization("perm:capa.manage");

        g.MapGet("/{capaId:guid}/impact-assessments", async (Guid orgId, Guid capaId, CapaManagementService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListImpactsAsync(ctx, capaId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListCapaImpactAssessments").RequireAuthorization("perm:capa.read");

        g.MapPost("/{capaId:guid}/impact-assessments", async (Guid orgId, Guid capaId, CapaImpactInput dto, CapaManagementService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.AddImpactAsync(ctx, capaId, dto, ct);
            return outcome.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/capa/{capaId}/impact-assessments/{outcome.Value.ImpactId}", outcome.Value) : Fail(outcome.Error, http);
        }).WithName("AddCapaImpactAssessment").RequireAuthorization("perm:capa.manage");

        // ---- Sources / related incidents ----
        g.MapGet("/{capaId:guid}/sources", async (Guid orgId, Guid capaId, CapaManagementService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListSourcesAsync(ctx, capaId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListCapaSources").RequireAuthorization("perm:capa.read");

        g.MapPost("/{capaId:guid}/sources", async (Guid orgId, Guid capaId, CapaSourceInput dto, CapaManagementService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.AddSourceAsync(ctx, capaId, dto, ct);
            return outcome.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/capa/{capaId}/sources/{outcome.Value.SourceRefId}", outcome.Value) : Fail(outcome.Error, http);
        }).WithName("AddCapaSource").RequireAuthorization("perm:capa.manage");

        g.MapDelete("/{capaId:guid}/sources/{sourceRefId:guid}", async (Guid orgId, Guid capaId, Guid sourceRefId, CapaManagementService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.RemoveSourceAsync(ctx, capaId, sourceRefId, ct);
            return outcome.IsSuccess ? Results.NoContent() : Fail(outcome.Error, http);
        }).WithName("RemoveCapaSource").RequireAuthorization("perm:capa.manage");

        g.MapGet("/{capaId:guid}/related-incidents", async (Guid orgId, Guid capaId, CapaManagementService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListRelatedIncidentsAsync(ctx, capaId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListCapaRelatedIncidents").RequireAuthorization("perm:capa.read");

        g.MapPost("/{capaId:guid}/related-incidents/refresh", async (Guid orgId, Guid capaId, CapaManagementService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.RefreshRelatedIncidentsAsync(ctx, capaId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("RefreshCapaRelatedIncidents").RequireAuthorization("perm:capa.manage");

        g.MapPost("/related-incidents/{relationId:guid}/review", async (Guid orgId, Guid relationId, CapaRelatedIncidentReviewRequest dto, CapaManagementService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ReviewRelatedIncidentAsync(ctx, relationId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ReviewCapaRelatedIncident").RequireAuthorization("perm:capa.manage");

        // ---- Containment ----
        g.MapGet("/{capaId:guid}/containment-actions", async (Guid orgId, Guid capaId, CapaContainmentService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListAsync(ctx, capaId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListCapaContainmentActions").RequireAuthorization("perm:capa.read");

        g.MapPost("/{capaId:guid}/containment-actions", async (Guid orgId, Guid capaId, CapaContainmentInput dto, CapaContainmentService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.CreateAsync(ctx, capaId, dto, ct);
            return outcome.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/capa/containment-actions/{outcome.Value.ContainmentId}", outcome.Value) : Fail(outcome.Error, http);
        }).WithName("CreateCapaContainmentAction").RequireAuthorization("perm:capa.manage");

        g.MapGet("/containment-actions/{containmentId:guid}", async (Guid orgId, Guid containmentId, CapaContainmentService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetAsync(ctx, containmentId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetCapaContainmentAction").RequireAuthorization("perm:capa.read");

        g.MapPut("/containment-actions/{containmentId:guid}", async (Guid orgId, Guid containmentId, CapaContainmentInput dto, CapaContainmentService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.UpdateAsync(ctx, containmentId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("UpdateCapaContainmentAction").RequireAuthorization("perm:capa.manage");

        g.MapPost("/containment-actions/{containmentId:guid}/approve", async (Guid orgId, Guid containmentId, CapaContainmentDecisionRequest dto, CapaContainmentService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ApproveAsync(ctx, containmentId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ApproveCapaContainmentAction").RequireAuthorization("perm:capa.containment.approve");

        g.MapPost("/containment-actions/{containmentId:guid}/reject", async (Guid orgId, Guid containmentId, CapaContainmentDecisionRequest dto, CapaContainmentService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.RejectAsync(ctx, containmentId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("RejectCapaContainmentAction").RequireAuthorization("perm:capa.containment.approve");

        g.MapPost("/containment-actions/{containmentId:guid}/start", async (Guid orgId, Guid containmentId, CapaContainmentDecisionRequest dto, CapaContainmentService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.StartAsync(ctx, containmentId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("StartCapaContainmentAction").RequireAuthorization("perm:capa.manage");

        g.MapPost("/containment-actions/{containmentId:guid}/complete", async (Guid orgId, Guid containmentId, CapaContainmentDecisionRequest dto, CapaContainmentService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.CompleteAsync(ctx, containmentId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("CompleteCapaContainmentAction").RequireAuthorization("perm:capa.manage");

        g.MapPost("/containment-actions/{containmentId:guid}/review", async (Guid orgId, Guid containmentId, CapaContainmentReviewRequest dto, CapaContainmentService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ReviewAsync(ctx, containmentId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ReviewCapaContainmentAction").RequireAuthorization("perm:capa.containment.approve");

        g.MapPost("/containment-actions/{containmentId:guid}/release", async (Guid orgId, Guid containmentId, CapaContainmentReleaseRequest dto, CapaContainmentService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ReleaseAsync(ctx, containmentId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ReleaseCapaContainmentAction").RequireAuthorization("perm:capa.containment.approve");

        // ---- Risk assessments ----
        g.MapGet("/{capaId:guid}/risk-assessments", async (Guid orgId, Guid capaId, CapaRiskService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListAsync(ctx, capaId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListCapaRiskAssessments").RequireAuthorization("perm:capa.read");

        g.MapPost("/{capaId:guid}/risk-assessments", async (Guid orgId, Guid capaId, CapaRiskAssessmentInput dto, CapaRiskService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.CreateAsync(ctx, capaId, dto, ct);
            return outcome.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/capa/risk-assessments/{outcome.Value.AssessmentId}", outcome.Value) : Fail(outcome.Error, http);
        }).WithName("CreateCapaRiskAssessment").RequireAuthorization("perm:capa.manage");

        g.MapGet("/risk-assessments/{assessmentId:guid}", async (Guid orgId, Guid assessmentId, CapaRiskService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetAsync(ctx, assessmentId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetCapaRiskAssessment").RequireAuthorization("perm:capa.read");

        g.MapPut("/risk-assessments/{assessmentId:guid}", async (Guid orgId, Guid assessmentId, CapaRiskAssessmentInput dto, CapaRiskService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.UpdateDraftAsync(ctx, assessmentId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("UpdateCapaRiskAssessmentDraft").RequireAuthorization("perm:capa.manage");

        g.MapPost("/risk-assessments/{assessmentId:guid}/submit", async (Guid orgId, Guid assessmentId, CapaDecisionRequest dto, CapaRiskService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.SubmitAsync(ctx, assessmentId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("SubmitCapaRiskAssessment").RequireAuthorization("perm:capa.manage");

        g.MapPost("/risk-assessments/{assessmentId:guid}/approve", async (Guid orgId, Guid assessmentId, CapaRiskReviewRequest dto, CapaRiskService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ReviewAsync(ctx, assessmentId, dto with { Decision = "Approve" }, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ApproveCapaRiskAssessment").RequireAuthorization("perm:capa.review");

        g.MapPost("/risk-assessments/{assessmentId:guid}/reject", async (Guid orgId, Guid assessmentId, CapaRiskReviewRequest dto, CapaRiskService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ReviewAsync(ctx, assessmentId, dto with { Decision = "Reject" }, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("RejectCapaRiskAssessment").RequireAuthorization("perm:capa.review");

        // ---- Investigation / findings / evidence ----
        g.MapGet("/{capaId:guid}/investigation", async (Guid orgId, Guid capaId, CapaInvestigationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetLatestInvestigationAsync(ctx, capaId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetCapaInvestigation").RequireAuthorization("perm:capa.read");

        g.MapPost("/{capaId:guid}/investigation", async (Guid orgId, Guid capaId, CapaInvestigationInput dto, CapaInvestigationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.CreateInvestigationAsync(ctx, capaId, dto, ct);
            return outcome.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/capa/investigations/{outcome.Value.InvestigationId}", outcome.Value) : Fail(outcome.Error, http);
        }).WithName("CreateCapaInvestigation").RequireAuthorization("perm:capa.manage");

        g.MapGet("/{capaId:guid}/investigations", async (Guid orgId, Guid capaId, CapaInvestigationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListInvestigationsAsync(ctx, capaId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListCapaInvestigations").RequireAuthorization("perm:capa.read");

        g.MapGet("/investigations/{investigationId:guid}", async (Guid orgId, Guid investigationId, CapaInvestigationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetInvestigationAsync(ctx, investigationId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetCapaInvestigationById").RequireAuthorization("perm:capa.read");

        g.MapPut("/investigations/{investigationId:guid}", async (Guid orgId, Guid investigationId, CapaInvestigationUpdateRequest dto, CapaInvestigationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.UpdateInvestigationAsync(ctx, investigationId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("UpdateCapaInvestigation").RequireAuthorization("perm:capa.manage");

        g.MapPost("/investigations/{investigationId:guid}/submit", async (Guid orgId, Guid investigationId, CapaInvestigationSubmitRequest dto, CapaInvestigationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.SubmitInvestigationAsync(ctx, investigationId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("SubmitCapaInvestigation").RequireAuthorization("perm:capa.manage");

        g.MapPost("/investigations/{investigationId:guid}/review", async (Guid orgId, Guid investigationId, CapaInvestigationReviewRequest dto, CapaInvestigationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ReviewInvestigationAsync(ctx, investigationId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ReviewCapaInvestigation").RequireAuthorization("perm:capa.rootcause.review");

        g.MapGet("/investigations/{investigationId:guid}/participants", async (Guid orgId, Guid investigationId, CapaInvestigationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListParticipantsAsync(ctx, investigationId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListCapaInvestigationParticipants").RequireAuthorization("perm:capa.read");

        g.MapPost("/investigations/{investigationId:guid}/participants", async (Guid orgId, Guid investigationId, CapaParticipantInput dto, CapaInvestigationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.AddParticipantAsync(ctx, investigationId, dto, ct);
            return outcome.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/capa/investigations/{investigationId}/participants/{outcome.Value.ParticipantId}", outcome.Value) : Fail(outcome.Error, http);
        }).WithName("AddCapaInvestigationParticipant").RequireAuthorization("perm:capa.manage");

        g.MapDelete("/investigations/{investigationId:guid}/participants/{participantId:guid}", async (Guid orgId, Guid investigationId, Guid participantId, CapaInvestigationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.RemoveParticipantAsync(ctx, investigationId, participantId, ct);
            return outcome.IsSuccess ? Results.NoContent() : Fail(outcome.Error, http);
        }).WithName("RemoveCapaInvestigationParticipant").RequireAuthorization("perm:capa.manage");

        g.MapGet("/investigations/{investigationId:guid}/activities", async (Guid orgId, Guid investigationId, CapaInvestigationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListActivitiesAsync(ctx, investigationId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListCapaInvestigationActivities").RequireAuthorization("perm:capa.read");

        g.MapPost("/investigations/{investigationId:guid}/activities", async (Guid orgId, Guid investigationId, CapaActivityInput dto, CapaInvestigationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.AddActivityAsync(ctx, investigationId, dto, ct);
            return outcome.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/capa/investigations/{investigationId}/activities/{outcome.Value.ActivityId}", outcome.Value) : Fail(outcome.Error, http);
        }).WithName("AddCapaInvestigationActivity").RequireAuthorization("perm:capa.manage");

        g.MapGet("/{capaId:guid}/findings", async (Guid orgId, Guid capaId, CapaInvestigationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListFindingsAsync(ctx, capaId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListCapaFindings").RequireAuthorization("perm:capa.read");

        g.MapPost("/investigations/{investigationId:guid}/findings", async (Guid orgId, Guid investigationId, CapaFindingInput dto, CapaInvestigationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.CreateFindingAsync(ctx, investigationId, dto, ct);
            return outcome.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/capa/findings/{outcome.Value.FindingId}", outcome.Value) : Fail(outcome.Error, http);
        }).WithName("CreateCapaFinding").RequireAuthorization("perm:capa.manage");

        g.MapPut("/findings/{findingId:guid}", async (Guid orgId, Guid findingId, CapaFindingInput dto, CapaInvestigationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.UpdateFindingAsync(ctx, findingId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("UpdateCapaFinding").RequireAuthorization("perm:capa.manage");

        g.MapPost("/findings/{findingId:guid}/submit", async (Guid orgId, Guid findingId, string? expectedRowVersion, CapaInvestigationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.SubmitFindingAsync(ctx, findingId, expectedRowVersion, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("SubmitCapaFinding").RequireAuthorization("perm:capa.manage");

        g.MapPost("/findings/{findingId:guid}/review", async (Guid orgId, Guid findingId, CapaFindingReviewRequest dto, CapaInvestigationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ReviewFindingAsync(ctx, findingId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ReviewCapaFinding").RequireAuthorization("perm:capa.review");

        g.MapGet("/{capaId:guid}/evidence", async (Guid orgId, Guid capaId, Guid? actionId, CapaInvestigationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListEvidenceAsync(ctx, capaId, actionId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListCapaEvidence").RequireAuthorization("perm:capa.read");

        g.MapPost("/{capaId:guid}/evidence", async (Guid orgId, Guid capaId, CapaInvestigationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            if (!http.Request.HasFormContentType) return Fail(DomainErrors.Validation("Multipart form data is required."), http);
            var form = await http.Request.ReadFormAsync(ct);
            var file = form.Files.FirstOrDefault();
            if (file is null || file.Length == 0) return Fail(DomainErrors.Validation("An evidence file is required."), http);
            if (file.Length > 10_000_000) return Fail(DomainErrors.Validation("Evidence file exceeds the 10 MB limit."), http);
            await using var stream = file.OpenReadStream();
            var outcome = await service.UploadEvidenceAsync(ctx, capaId, ParseGuid(form["investigationId"].FirstOrDefault()),
                ParseGuid(form["activityId"].FirstOrDefault()), ParseGuid(form["actionId"].FirstOrDefault()),
                ParseGuid(form["findingId"].FirstOrDefault()), ParseGuid(form["rootCauseId"].FirstOrDefault()),
                ParseGuid(form["checkId"].FirstOrDefault()), form["category"].FirstOrDefault(), form["title"].FirstOrDefault(),
                form["description"].FirstOrDefault(), form["sourceReference"].FirstOrDefault(),
                file.FileName, file.ContentType, stream, ct);
            return outcome.IsSuccess
                ? Results.Created($"/api/v1/orgs/{orgId}/capa/evidence/{outcome.Value.EvidenceId}/download", outcome.Value)
                : Fail(outcome.Error, http);
        }).WithName("UploadCapaEvidence").RequireAuthorization("perm:capa.manage");

        g.MapGet("/evidence/{evidenceId:guid}/download", async (Guid orgId, Guid evidenceId, CapaInvestigationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.DownloadEvidenceAsync(ctx, evidenceId, ct);
            if (outcome.IsFailure) return Fail(outcome.Error, http);
            var file = outcome.Value;
            return Results.File(file.Content, file.ContentType, fileDownloadName: file.FileName);
        }).WithName("DownloadCapaEvidence").RequireAuthorization("perm:capa.read");

        // ---- RCA analyses / root causes / contributing factors ----
        g.MapGet("/investigations/{investigationId:guid}/analysis", async (Guid orgId, Guid investigationId, CapaInvestigationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListAnalysesAsync(ctx, investigationId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListCapaRcaAnalyses").RequireAuthorization("perm:capa.read");

        MapRcaCreate(g, "five-whys", "FiveWhys", "CreateCapaFiveWhys");
        MapRcaCreate(g, "fishbone", "Fishbone", "CreateCapaFishbone");
        MapRcaCreate(g, "fault-tree", "FaultTree", "CreateCapaFaultTree");
        MapRcaCreate(g, "cause-effect", "CauseEffectMapping", "CreateCapaCauseEffect");
        MapRcaUpdate(g, "five-whys", "UpdateCapaFiveWhys");
        MapRcaUpdate(g, "fishbone", "UpdateCapaFishbone");
        MapRcaUpdate(g, "fault-tree", "UpdateCapaFaultTree");
        MapRcaUpdate(g, "cause-effect", "UpdateCapaCauseEffect");

        g.MapGet("/analyses/{analysisId:guid}", async (Guid orgId, Guid analysisId, CapaInvestigationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetAnalysisAsync(ctx, analysisId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetCapaRcaAnalysis").RequireAuthorization("perm:capa.read");

        g.MapPut("/analyses/{analysisId:guid}", async (Guid orgId, Guid analysisId, CapaRcaAnalysisInput dto, CapaInvestigationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.UpdateAnalysisAsync(ctx, analysisId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("UpdateCapaRcaAnalysis").RequireAuthorization("perm:capa.manage");

        g.MapGet("/{capaId:guid}/root-causes", async (Guid orgId, Guid capaId, CapaInvestigationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListRootCausesAsync(ctx, capaId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListCapaRootCauses").RequireAuthorization("perm:capa.read");

        g.MapPost("/{capaId:guid}/root-causes", async (Guid orgId, Guid capaId, CapaRootCauseInput dto, CapaInvestigationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.CreateRootCauseAsync(ctx, capaId, dto, ct);
            return outcome.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/capa/root-causes/{outcome.Value.RootCauseId}", outcome.Value) : Fail(outcome.Error, http);
        }).WithName("CreateCapaRootCause").RequireAuthorization("perm:capa.manage");

        g.MapPut("/root-causes/{rootCauseId:guid}", async (Guid orgId, Guid rootCauseId, CapaRootCauseInput dto, CapaInvestigationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.UpdateRootCauseAsync(ctx, rootCauseId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("UpdateCapaRootCause").RequireAuthorization("perm:capa.manage");

        g.MapPost("/root-causes/{rootCauseId:guid}/submit", async (Guid orgId, Guid rootCauseId, string? expectedRowVersion, CapaInvestigationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.SubmitRootCauseAsync(ctx, rootCauseId, expectedRowVersion, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("SubmitCapaRootCause").RequireAuthorization("perm:capa.manage");

        g.MapPost("/root-causes/{rootCauseId:guid}/approve", async (Guid orgId, Guid rootCauseId, CapaRootCauseReviewRequest dto, CapaInvestigationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ReviewRootCauseAsync(ctx, rootCauseId, dto with { Decision = "Approve" }, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ApproveCapaRootCause").RequireAuthorization("perm:capa.rootcause.review");

        g.MapPost("/root-causes/{rootCauseId:guid}/reject", async (Guid orgId, Guid rootCauseId, CapaRootCauseReviewRequest dto, CapaInvestigationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ReviewRootCauseAsync(ctx, rootCauseId, dto with { Decision = "Reject" }, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("RejectCapaRootCause").RequireAuthorization("perm:capa.rootcause.review");

        g.MapPost("/root-causes/{rootCauseId:guid}/supersede", async (Guid orgId, Guid rootCauseId, CapaSupersedeRootCauseRequest dto, CapaInvestigationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.SupersedeRootCauseAsync(ctx, rootCauseId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("SupersedeCapaRootCause").RequireAuthorization("perm:capa.manage");

        g.MapGet("/{capaId:guid}/contributing-factors", async (Guid orgId, Guid capaId, CapaInvestigationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListContributingFactorsAsync(ctx, capaId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListCapaContributingFactors").RequireAuthorization("perm:capa.read");

        g.MapPost("/{capaId:guid}/contributing-factors", async (Guid orgId, Guid capaId, CapaContributingFactorInput dto, CapaInvestigationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.CreateContributingFactorAsync(ctx, capaId, dto, ct);
            return outcome.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/capa/contributing-factors/{outcome.Value.FactorId}", outcome.Value) : Fail(outcome.Error, http);
        }).WithName("CreateCapaContributingFactor").RequireAuthorization("perm:capa.manage");

        g.MapPost("/contributing-factors/{factorId:guid}/confirm", async (Guid orgId, Guid factorId, CapaFactorReviewRequest dto, CapaInvestigationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ReviewContributingFactorAsync(ctx, factorId, dto with { Decision = "Confirm" }, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ConfirmCapaContributingFactor").RequireAuthorization("perm:capa.rootcause.review");

        g.MapPost("/contributing-factors/{factorId:guid}/reject", async (Guid orgId, Guid factorId, CapaFactorReviewRequest dto, CapaInvestigationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ReviewContributingFactorAsync(ctx, factorId, dto with { Decision = "Reject" }, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("RejectCapaContributingFactor").RequireAuthorization("perm:capa.rootcause.review");

        // ---- Actions ----
        g.MapGet("/{capaId:guid}/actions", async (Guid orgId, Guid capaId, string? type, CapaActionService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListAsync(ctx, capaId, type, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListCapaActions").RequireAuthorization("perm:capa.read");

        g.MapPost("/{capaId:guid}/actions", async (Guid orgId, Guid capaId, CapaActionInput dto, CapaActionService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.CreateAsync(ctx, capaId, dto, ct);
            return outcome.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/capa/actions/{outcome.Value.ActionId}", outcome.Value) : Fail(outcome.Error, http);
        }).WithName("CreateCapaAction").RequireAuthorization("perm:capa.manage");

        g.MapGet("/actions/{actionId:guid}", async (Guid orgId, Guid actionId, CapaActionService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetAsync(ctx, actionId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetCapaAction").RequireAuthorization("perm:capa.read");

        g.MapPut("/actions/{actionId:guid}", async (Guid orgId, Guid actionId, CapaActionUpdateRequest dto, CapaActionService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.UpdateDraftAsync(ctx, actionId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("UpdateCapaActionDraft").RequireAuthorization("perm:capa.manage");

        g.MapPost("/actions/{actionId:guid}/submit", async (Guid orgId, Guid actionId, string? expectedRowVersion, CapaActionService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.SubmitAsync(ctx, actionId, expectedRowVersion, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("SubmitCapaAction").RequireAuthorization("perm:capa.manage");

        g.MapPost("/actions/{actionId:guid}/approve", async (Guid orgId, Guid actionId, CapaActionDecisionRequest dto, CapaActionService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ReviewAsync(ctx, actionId, dto with { Reason = "Approve" }, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ApproveCapaAction").RequireAuthorization("perm:capa.actions.approve");

        g.MapPost("/actions/{actionId:guid}/reject", async (Guid orgId, Guid actionId, CapaActionDecisionRequest dto, CapaActionService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ReviewAsync(ctx, actionId, dto with { Reason = "Reject" }, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("RejectCapaAction").RequireAuthorization("perm:capa.actions.approve");

        g.MapPost("/actions/{actionId:guid}/assign", async (Guid orgId, Guid actionId, CapaActionAssignRequest dto, CapaActionService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.AssignAsync(ctx, actionId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("AssignCapaAction").RequireAuthorization("perm:capa.manage");

        g.MapPost("/actions/{actionId:guid}/start", async (Guid orgId, Guid actionId, CapaActionDecisionRequest dto, CapaActionService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.StartAsync(ctx, actionId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("StartCapaAction").RequireAuthorization("perm:capa.manage");

        g.MapPost("/actions/{actionId:guid}/block", async (Guid orgId, Guid actionId, CapaActionDecisionRequest dto, CapaActionService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.BlockAsync(ctx, actionId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("BlockCapaAction").RequireAuthorization("perm:capa.manage");

        g.MapPost("/actions/{actionId:guid}/unblock", async (Guid orgId, Guid actionId, CapaActionDecisionRequest dto, CapaActionService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.UnblockAsync(ctx, actionId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("UnblockCapaAction").RequireAuthorization("perm:capa.manage");

        g.MapPost("/actions/{actionId:guid}/complete", async (Guid orgId, Guid actionId, CapaActionDecisionRequest dto, CapaActionService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.CompleteAsync(ctx, actionId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("CompleteCapaAction").RequireAuthorization("perm:capa.manage");

        g.MapPost("/actions/{actionId:guid}/evidence", async (Guid orgId, Guid actionId, CapaActionEvidenceRequest dto, CapaActionService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.LinkEvidenceAsync(ctx, actionId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("LinkCapaActionEvidence").RequireAuthorization("perm:capa.manage");

        g.MapPut("/actions/{actionId:guid}/coverage", async (Guid orgId, Guid actionId, CapaActionCoverageRequest dto, CapaActionService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.UpdateCoverageAsync(ctx, actionId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("UpdateCapaActionCoverage").RequireAuthorization("perm:capa.manage");

        g.MapPost("/actions/{actionId:guid}/verify-change", async (Guid orgId, Guid actionId, CapaActionChangeVerifyRequest dto, CapaActionService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.VerifyChangeAsync(ctx, actionId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("VerifyCapaActionChange").RequireAuthorization("perm:capa.manage");

        g.MapGet("/actions/{actionId:guid}/history", async (Guid orgId, Guid actionId, CapaActionService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListHistoryAsync(ctx, actionId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetCapaActionHistory").RequireAuthorization("perm:capa.read");

        g.MapPost("/actions/{actionId:guid}/extend-deadline", async (Guid orgId, Guid actionId, CapaDeadlineExtensionRequest dto, CapaActionService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.RequestExtensionAsync(ctx, actionId, dto, ct);
            return outcome.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/capa/deadline-extensions/{outcome.Value.ExtensionId}", outcome.Value) : Fail(outcome.Error, http);
        }).WithName("RequestCapaDeadlineExtension").RequireAuthorization("perm:capa.manage");

        g.MapGet("/actions/{actionId:guid}/extensions", async (Guid orgId, Guid actionId, CapaActionService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListExtensionsAsync(ctx, actionId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListCapaDeadlineExtensions").RequireAuthorization("perm:capa.read");

        g.MapPost("/deadline-extensions/{extensionId:guid}/approve", async (Guid orgId, Guid extensionId, CapaDeadlineExtensionDecisionRequest dto, CapaActionService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.DecideExtensionAsync(ctx, extensionId, dto with { Decision = "Approve" }, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ApproveCapaDeadlineExtension").RequireAuthorization("perm:capa.actions.approve");

        g.MapPost("/deadline-extensions/{extensionId:guid}/reject", async (Guid orgId, Guid extensionId, CapaDeadlineExtensionDecisionRequest dto, CapaActionService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.DecideExtensionAsync(ctx, extensionId, dto with { Decision = "Reject" }, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("RejectCapaDeadlineExtension").RequireAuthorization("perm:capa.actions.approve");

        g.MapGet("/actions/{actionId:guid}/dependencies", async (Guid orgId, Guid actionId, CapaActionService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListDependenciesAsync(ctx, actionId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListCapaActionDependencies").RequireAuthorization("perm:capa.read");

        g.MapPost("/actions/{actionId:guid}/dependencies", async (Guid orgId, Guid actionId, CapaActionDependencyRequest dto, CapaActionService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.AddDependencyAsync(ctx, actionId, dto, ct);
            return outcome.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/capa/action-dependencies/{outcome.Value.DependencyId}", outcome.Value) : Fail(outcome.Error, http);
        }).WithName("AddCapaActionDependency").RequireAuthorization("perm:capa.manage");

        g.MapDelete("/actions/{actionId:guid}/dependencies/{dependencyId:guid}", async (Guid orgId, Guid actionId, Guid dependencyId, CapaActionService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.RemoveDependencyAsync(ctx, dependencyId, ct);
            return outcome.IsSuccess ? Results.NoContent() : Fail(outcome.Error, http);
        }).WithName("RemoveCapaActionDependency").RequireAuthorization("perm:capa.manage");

        // ---- Effectiveness ----
        g.MapGet("/{capaId:guid}/effectiveness", async (Guid orgId, Guid capaId, CapaEffectivenessService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var plans = await service.ListPlansAsync(ctx, capaId, ct);
            if (plans.IsFailure) return Fail(plans.Error, http);
            var checks = await service.ListChecksAsync(ctx, capaId, ct);
            if (checks.IsFailure) return Fail(checks.Error, http);
            return Results.Ok(new { plans = plans.Value, checks = checks.Value });
        }).WithName("GetCapaEffectivenessWorkspace").RequireAuthorization("perm:capa.read");

        g.MapGet("/{capaId:guid}/effectiveness-plans", async (Guid orgId, Guid capaId, CapaEffectivenessService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListPlansAsync(ctx, capaId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListCapaEffectivenessPlans").RequireAuthorization("perm:capa.read");

        g.MapPost("/{capaId:guid}/effectiveness-plans", async (Guid orgId, Guid capaId, CapaEffectivenessPlanInput dto, CapaEffectivenessService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.CreatePlanAsync(ctx, capaId, dto, ct);
            return outcome.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/capa/effectiveness-plans/{outcome.Value.PlanId}", outcome.Value) : Fail(outcome.Error, http);
        }).WithName("CreateCapaEffectivenessPlan").RequireAuthorization("perm:capa.manage");

        g.MapGet("/effectiveness-plans/{planId:guid}", async (Guid orgId, Guid planId, CapaEffectivenessService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetPlanAsync(ctx, planId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetCapaEffectivenessPlan").RequireAuthorization("perm:capa.read");

        g.MapPut("/effectiveness-plans/{planId:guid}", async (Guid orgId, Guid planId, CapaEffectivenessPlanInput dto, CapaEffectivenessService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.UpdatePlanAsync(ctx, planId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("UpdateCapaEffectivenessPlanDraft").RequireAuthorization("perm:capa.manage");

        g.MapPost("/effectiveness-plans/{planId:guid}/submit", async (Guid orgId, Guid planId, string? expectedRowVersion, CapaEffectivenessService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.SubmitPlanAsync(ctx, planId, expectedRowVersion, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("SubmitCapaEffectivenessPlan").RequireAuthorization("perm:capa.manage");

        g.MapPost("/effectiveness-plans/{planId:guid}/approve", async (Guid orgId, Guid planId, CapaEffectivenessPlanReviewRequest dto, CapaEffectivenessService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ReviewPlanAsync(ctx, planId, dto with { Decision = "Approve" }, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ApproveCapaEffectivenessPlan").RequireAuthorization("perm:capa.effectiveness.verify");

        g.MapPost("/effectiveness-plans/{planId:guid}/reject", async (Guid orgId, Guid planId, CapaEffectivenessPlanReviewRequest dto, CapaEffectivenessService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ReviewPlanAsync(ctx, planId, dto with { Decision = "Reject" }, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("RejectCapaEffectivenessPlan").RequireAuthorization("perm:capa.effectiveness.verify");

        g.MapPost("/effectiveness-plans/{planId:guid}/checks", async (Guid orgId, Guid planId, CapaEffectivenessCheckInput dto, CapaEffectivenessService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.CreateCheckAsync(ctx, planId, dto, ct);
            return outcome.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/capa/effectiveness-checks/{outcome.Value.CheckId}", outcome.Value) : Fail(outcome.Error, http);
        }).WithName("CreateCapaEffectivenessCheck").RequireAuthorization("perm:capa.effectiveness.verify");

        g.MapGet("/effectiveness-checks/{checkId:guid}", async (Guid orgId, Guid checkId, CapaEffectivenessService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetCheckAsync(ctx, checkId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetCapaEffectivenessCheck").RequireAuthorization("perm:capa.read");

        g.MapPost("/effectiveness-checks/{checkId:guid}/submit", async (Guid orgId, Guid checkId, string? expectedRowVersion, CapaEffectivenessService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.SubmitCheckAsync(ctx, checkId, expectedRowVersion, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("SubmitCapaEffectivenessCheck").RequireAuthorization("perm:capa.effectiveness.verify");

        g.MapPost("/effectiveness-checks/{checkId:guid}/review", async (Guid orgId, Guid checkId, CapaEffectivenessCheckReviewRequest dto, CapaEffectivenessService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ReviewCheckAsync(ctx, checkId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ReviewCapaEffectivenessCheck").RequireAuthorization("perm:capa.effectiveness.verify");

        // ---- Recurrence / closure / reopening ----
        g.MapGet("/{capaId:guid}/recurrence-monitors", async (Guid orgId, Guid capaId, CapaClosureService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListRecurrenceMonitorsAsync(ctx, capaId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListCapaRecurrenceMonitors").RequireAuthorization("perm:capa.read");

        g.MapPost("/{capaId:guid}/recurrence-monitors", async (Guid orgId, Guid capaId, CapaRecurrenceMonitorInput dto, CapaClosureService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.CreateRecurrenceMonitorAsync(ctx, capaId, dto, ct);
            return outcome.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/capa/{capaId}/recurrence-monitors/{outcome.Value.MonitorId}", outcome.Value) : Fail(outcome.Error, http);
        }).WithName("CreateCapaRecurrenceMonitor").RequireAuthorization("perm:capa.manage");

        g.MapGet("/{capaId:guid}/closure-readiness", async (Guid orgId, Guid capaId, CapaClosureService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetClosureReadinessAsync(ctx, capaId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetCapaClosureReadiness").RequireAuthorization("perm:capa.read");

        g.MapPost("/{capaId:guid}/request-closure", async (Guid orgId, Guid capaId, CapaClosureRequestInput dto, CapaClosureService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.RequestClosureAsync(ctx, capaId, dto, ct);
            return outcome.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/capa/{capaId}/closure-decisions/{outcome.Value.DecisionId}", outcome.Value) : Fail(outcome.Error, http);
        }).WithName("RequestCapaClosure").RequireAuthorization("perm:capa.manage");

        g.MapPost("/{capaId:guid}/approve-closure", async (Guid orgId, Guid capaId, CapaClosureDecisionRequest dto, CapaClosureService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ApproveClosureAsync(ctx, capaId, dto with { Decision = "Approve" }, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ApproveCapaClosure").RequireAuthorization("perm:capa.close");

        g.MapPost("/{capaId:guid}/reject-closure", async (Guid orgId, Guid capaId, CapaClosureDecisionRequest dto, CapaClosureService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ApproveClosureAsync(ctx, capaId, dto with { Decision = "Reject" }, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("RejectCapaClosure").RequireAuthorization("perm:capa.close");

        g.MapGet("/{capaId:guid}/closure-decisions", async (Guid orgId, Guid capaId, CapaClosureService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListDecisionsAsync(ctx, capaId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListCapaClosureDecisions").RequireAuthorization("perm:capa.read");

        g.MapGet("/{capaId:guid}/reopenings", async (Guid orgId, Guid capaId, CapaClosureService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListReopeningsAsync(ctx, capaId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListCapaReopenings").RequireAuthorization("perm:capa.read");

        // ---- Internal collaboration (reuses Module 02) ----
        g.MapGet("/{capaId:guid}/collaboration", async (Guid orgId, Guid capaId, CapaManagementService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListCollaborationLinksAsync(ctx, capaId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListCapaCollaborationLinks").RequireAuthorization("perm:capa.read");

        g.MapPost("/{capaId:guid}/collaboration", async (Guid orgId, Guid capaId, CapaCreateCollaborationRequest dto, CapaCollaborationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.CreateInternalConversationAsync(ctx, capaId, dto, ct);
            return outcome.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/capa/{capaId}/collaboration/{outcome.Value.LinkId}", outcome.Value) : Fail(outcome.Error, http);
        }).WithName("CreateCapaInternalConversation").RequireAuthorization("perm:capa.manage");

        g.MapGet("/{capaId:guid}/collaboration/{linkId:guid}", async (Guid orgId, Guid capaId, Guid linkId, CapaCollaborationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetConversationAsync(ctx, capaId, linkId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetCapaCollaborationConversation").RequireAuthorization("perm:capa.read");

        g.MapPost("/{capaId:guid}/collaboration/{linkId:guid}/messages", async (Guid orgId, Guid capaId, Guid linkId, CapaCollaborationMessageRequest dto, CapaCollaborationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.SendMessageAsync(ctx, capaId, linkId, dto, ct);
            return outcome.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/capa/{capaId}/collaboration/{linkId}/messages/{outcome.Value.MessageId}", outcome.Value) : Fail(outcome.Error, http);
        }).WithName("SendCapaCollaborationMessage").RequireAuthorization("perm:capa.read");

        return app;
    }

    private static void MapRcaCreate(RouteGroupBuilder g, string path, string method, string name)
    {
        g.MapPost($"/investigations/{{investigationId:guid}}/{path}", async (Guid orgId, Guid investigationId, CapaRcaAnalysisInput dto,
            CapaInvestigationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.CreateAnalysisAsync(ctx, investigationId, method, dto, ct);
            return outcome.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/capa/analyses/{outcome.Value.AnalysisId}", outcome.Value) : Fail(outcome.Error, http);
        }).WithName(name).RequireAuthorization("perm:capa.manage");
    }

    private static void MapRcaUpdate(RouteGroupBuilder g, string path, string name)
    {
        g.MapPut($"/{path}/{{analysisId:guid}}", async (Guid orgId, Guid analysisId, CapaRcaAnalysisInput dto,
            CapaInvestigationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.UpdateAnalysisAsync(ctx, analysisId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName(name).RequireAuthorization("perm:capa.manage");
    }

    private static Guid? ParseGuid(string? value) => Guid.TryParse(value, out var id) && id != Guid.Empty ? id : null;
    private static MembershipContext? Ctx(HttpContext http) => MembershipAccess.GetContext(http);
    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}
