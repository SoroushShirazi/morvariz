// Module 09: Job Costing & Profitability API surface. Every route is
// organization-scoped, authenticated, permission-checked and branch/tenant
// guarded in the application services. Domain entities never cross the API.

using DentalLab.Api.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Middleware;
using DentalLab.Application.Costing;
using DentalLab.Application.Identity;
using DentalLab.Application.Queue;
using DentalLab.Domain.Common;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public static class AdvancedCostingEndpoints
{
    public static IEndpointRouteBuilder MapAdvancedCosting(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/v1/orgs/{orgId:guid}/costing")
            .WithTags("Job Costing & Profitability").RequireAuthorization();

        // ---- Settings / categories ----
        g.MapGet("/settings", async (Guid orgId, CostingCatalogService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.GetSettingsAsync(ctx, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("GetCostingSettings").RequireAuthorization("perm:costing.read");

        g.MapPut("/settings", async (Guid orgId, CostingSettingsInput dto, CostingCatalogService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.UpdateSettingsAsync(ctx, dto, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("UpdateCostingSettings").RequireAuthorization("perm:costing.settings.manage");

        g.MapGet("/categories", async (Guid orgId, bool? activeOnly, CostingCatalogService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.ListCategoriesAsync(ctx, activeOnly ?? false, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("ListCostCategories").RequireAuthorization("perm:costing.read");

        g.MapPost("/categories", async (Guid orgId, CostCategoryInput dto, CostingCatalogService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.CreateCategoryAsync(ctx, dto, ct);
            return r.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/costing/categories/{r.Value.CategoryId}", r.Value) : Fail(r.Error, http);
        }).WithName("CreateCostCategory").RequireAuthorization("perm:costing.settings.manage");

        g.MapPut("/categories/{categoryId:guid}", async (Guid orgId, Guid categoryId, CostCategoryInput dto, CostingCatalogService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.UpdateCategoryAsync(ctx, categoryId, dto, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("UpdateCostCategory").RequireAuthorization("perm:costing.settings.manage");

        // ---- Policies ----
        g.MapGet("/policies", async (Guid orgId, string? code, CostingCatalogService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.ListPoliciesAsync(ctx, code, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("ListCostPolicies").RequireAuthorization("perm:costing.read");

        g.MapGet("/policies/{policyId:guid}", async (Guid orgId, Guid policyId, CostingCatalogService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.GetPolicyAsync(ctx, policyId, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("GetCostPolicy").RequireAuthorization("perm:costing.read");

        g.MapGet("/policies/{policyId:guid}/versions", async (Guid orgId, Guid policyId, CostingCatalogService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.ListPolicyVersionsAsync(ctx, policyId, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("ListCostPolicyVersions").RequireAuthorization("perm:costing.read");

        g.MapPost("/policies", async (Guid orgId, CostPolicyInput dto, CostingCatalogService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.CreatePolicyAsync(ctx, dto, ct);
            return r.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/costing/policies/{r.Value.PolicyId}", r.Value) : Fail(r.Error, http);
        }).WithName("CreateCostPolicy").RequireAuthorization("perm:costing.policies.manage");

        g.MapPut("/policies/{policyId:guid}", async (Guid orgId, Guid policyId, CostPolicyInput dto, CostingCatalogService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.UpdatePolicyAsync(ctx, policyId, dto, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("UpdateCostPolicy").RequireAuthorization("perm:costing.policies.manage");

        g.MapPost("/policies/{policyId:guid}/submit", async (Guid orgId, Guid policyId, string? expectedRowVersion, CostingCatalogService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.SubmitPolicyAsync(ctx, policyId, expectedRowVersion, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("SubmitCostPolicy").RequireAuthorization("perm:costing.policies.manage");

        g.MapPost("/policies/{policyId:guid}/approve", async (Guid orgId, Guid policyId, CostDecisionRequest dto, CostingCatalogService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.ApprovePolicyAsync(ctx, policyId, dto.Note, dto.ExpectedRowVersion, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("ApproveCostPolicy").RequireAuthorization("perm:costing.policies.approve");

        g.MapPost("/policies/{policyId:guid}/reject", async (Guid orgId, Guid policyId, CostDecisionRequest dto, CostingCatalogService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.RejectPolicyAsync(ctx, policyId, dto.Note, dto.ExpectedRowVersion, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("RejectCostPolicy").RequireAuthorization("perm:costing.policies.approve");

        g.MapPost("/policies/{policyId:guid}/publish", async (Guid orgId, Guid policyId, string? expectedRowVersion, CostingCatalogService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.PublishPolicyAsync(ctx, policyId, expectedRowVersion, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("PublishCostPolicy").RequireAuthorization("perm:costing.policies.manage");

        // ---- Rates / exchange rates ----
        g.MapGet("/rates", async (Guid orgId, CostingCatalogService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.ListRatesAsync(ctx, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("ListCostRates").RequireAuthorization("perm:costing.read");

        g.MapGet("/rates/{rateId:guid}", async (Guid orgId, Guid rateId, CostingCatalogService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.GetRateAsync(ctx, rateId, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("GetCostRate").RequireAuthorization("perm:costing.read");

        g.MapPost("/rates", async (Guid orgId, CostRateInput dto, CostingCatalogService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.CreateRateAsync(ctx, dto, ct);
            return r.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/costing/rates/{r.Value.RateId}", r.Value) : Fail(r.Error, http);
        }).WithName("CreateCostRate").RequireAuthorization("perm:costing.rates.manage");

        g.MapPut("/rates/{rateId:guid}", async (Guid orgId, Guid rateId, CostRateInput dto, CostingCatalogService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.UpdateRateAsync(ctx, rateId, dto, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("UpdateCostRate").RequireAuthorization("perm:costing.rates.manage");

        g.MapPost("/rates/{rateId:guid}/submit", async (Guid orgId, Guid rateId, string? expectedRowVersion, CostingCatalogService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.SubmitRateAsync(ctx, rateId, expectedRowVersion, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("SubmitCostRate").RequireAuthorization("perm:costing.rates.manage");

        g.MapPost("/rates/{rateId:guid}/approve", async (Guid orgId, Guid rateId, CostDecisionRequest dto, CostingCatalogService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.ApproveRateAsync(ctx, rateId, dto.Note, dto.ExpectedRowVersion, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("ApproveCostRate").RequireAuthorization("perm:costing.rates.approve");

        g.MapPost("/rates/{rateId:guid}/reject", async (Guid orgId, Guid rateId, CostDecisionRequest dto, CostingCatalogService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.RejectRateAsync(ctx, rateId, dto.Note, dto.ExpectedRowVersion, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("RejectCostRate").RequireAuthorization("perm:costing.rates.approve");

        g.MapPost("/rates/{rateId:guid}/publish", async (Guid orgId, Guid rateId, string? expectedRowVersion, CostingCatalogService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.PublishRateAsync(ctx, rateId, expectedRowVersion, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("PublishCostRate").RequireAuthorization("perm:costing.rates.manage");

        g.MapGet("/exchange-rates", async (Guid orgId, CostingCatalogService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.ListExchangeRatesAsync(ctx, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("ListExchangeRates").RequireAuthorization("perm:costing.read");

        g.MapPost("/exchange-rates", async (Guid orgId, ExchangeRateInput dto, CostingCatalogService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.CreateExchangeRateAsync(ctx, dto, ct);
            return r.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/costing/exchange-rates/{r.Value.ExchangeRateId}", r.Value) : Fail(r.Error, http);
        }).WithName("CreateExchangeRate").RequireAuthorization("perm:costing.rates.manage");

        // ---- Estimates ----
        g.MapGet("/jobs/{caseId:guid}/estimates", async (Guid orgId, Guid caseId, CostEstimateService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.ListCaseEstimatesAsync(ctx, caseId, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("ListJobCostEstimates").RequireAuthorization("perm:costing.read");

        g.MapPost("/jobs/{caseId:guid}/estimates", async (Guid orgId, Guid caseId, CreateCostEstimateRequest dto, CostEstimateService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.CreateEstimateAsync(ctx, caseId, dto, ct);
            return r.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/costing/estimates/{r.Value.EstimateId}", r.Value) : Fail(r.Error, http);
        }).WithName("CreateCostEstimate").RequireAuthorization("perm:costing.estimates.manage");

        g.MapGet("/estimates/{estimateId:guid}", async (Guid orgId, Guid estimateId, CostEstimateService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.GetEstimateAsync(ctx, estimateId, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("GetCostEstimate").RequireAuthorization("perm:costing.read");

        g.MapPut("/estimates/{estimateId:guid}", async (Guid orgId, Guid estimateId, UpdateCostEstimateDraftRequest dto, CostEstimateService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.UpdateDraftAsync(ctx, estimateId, dto, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("UpdateCostEstimateDraft").RequireAuthorization("perm:costing.estimates.manage");

        g.MapPost("/estimates/{estimateId:guid}/calculate", async (Guid orgId, Guid estimateId, string? expectedRowVersion, CostEstimateService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.CalculateAsync(ctx, estimateId, expectedRowVersion, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("CalculateCostEstimate").RequireAuthorization("perm:costing.estimates.manage");

        g.MapPost("/estimates/{estimateId:guid}/submit", async (Guid orgId, Guid estimateId, string? expectedRowVersion, CostEstimateService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.SubmitAsync(ctx, estimateId, expectedRowVersion, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("SubmitCostEstimate").RequireAuthorization("perm:costing.estimates.manage");

        g.MapPost("/estimates/{estimateId:guid}/approve", async (Guid orgId, Guid estimateId, CostDecisionRequest dto, CostEstimateService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.ApproveAsync(ctx, estimateId, dto, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("ApproveCostEstimate").RequireAuthorization("perm:costing.estimates.approve");

        g.MapPost("/estimates/{estimateId:guid}/reject", async (Guid orgId, Guid estimateId, CostDecisionRequest dto, CostEstimateService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.RejectAsync(ctx, estimateId, dto, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("RejectCostEstimate").RequireAuthorization("perm:costing.estimates.approve");

        g.MapPost("/estimates/{estimateId:guid}/revise", async (Guid orgId, Guid estimateId, ReviseCostEstimateRequest dto, CostEstimateService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.ReviseAsync(ctx, estimateId, dto, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("ReviseCostEstimate").RequireAuthorization("perm:costing.estimates.manage");

        g.MapGet("/estimates/{estimateId:guid}/versions", async (Guid orgId, Guid estimateId, CostEstimateService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.ListVersionsAsync(ctx, estimateId, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("ListCostEstimateVersions").RequireAuthorization("perm:costing.read");

        // ---- Jobs / entry explorer / breakdown / variance / profitability ----
        g.MapGet("/overview", async (Guid orgId, CostProfitabilityService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.GetOverviewAsync(ctx, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("GetCostingOverview").RequireAuthorization("perm:costing.read");

        g.MapGet("/jobs", async (Guid orgId, string? query, Guid? clinicId, string? productCategory, string? productionStatus,
            string? costingStatus, string? varianceOutcome, string? marginCategory, DateOnly? createdFrom, DateOnly? createdTo,
            string? currency, int? page, int? pageSize, CostProfitabilityService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.ListJobsAsync(ctx, query, clinicId, productCategory, productionStatus, costingStatus,
                varianceOutcome, marginCategory, createdFrom, createdTo, currency, page ?? 1, pageSize ?? 25, ct);
            return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("ListCostingJobs").RequireAuthorization("perm:costing.read");

        g.MapGet("/jobs/{caseId:guid}", async (Guid orgId, Guid caseId, CostProfitabilityService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.GetJobDetailAsync(ctx, caseId, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("GetCostingJob").RequireAuthorization("perm:costing.read");

        g.MapGet("/jobs/{caseId:guid}/summary", async (Guid orgId, Guid caseId, CostProfitabilityService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.GetJobDetailAsync(ctx, caseId, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("GetCostingJobSummary").RequireAuthorization("perm:costing.read");

        g.MapGet("/jobs/{caseId:guid}/variance", async (Guid orgId, Guid caseId, CostProfitabilityService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.GetVarianceAsync(ctx, caseId, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("GetCostingJobVariance").RequireAuthorization("perm:costing.read");

        g.MapGet("/jobs/{caseId:guid}/profitability", async (Guid orgId, Guid caseId, CostProfitabilityService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.GetProfitabilityAsync(ctx, caseId, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("GetCostingJobProfitability").RequireAuthorization("perm:costing.read");

        g.MapGet("/jobs/{caseId:guid}/cost-breakdown", async (Guid orgId, Guid caseId, CostProfitabilityService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.GetBreakdownAsync(ctx, caseId, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("GetCostingJobBreakdown").RequireAuthorization("perm:costing.read");

        g.MapGet("/jobs/{caseId:guid}/entries", async (Guid orgId, Guid caseId, string? query, string? categoryCode, string? sourceModule,
            string? entryState, DateOnly? fromDate, DateOnly? toDate, int? page, int? pageSize, CostLedgerService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.ListEntriesAsync(ctx, caseId, query, categoryCode, sourceModule, entryState, fromDate, toDate, page ?? 1, pageSize ?? 50, ct);
            return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("ListJobCostEntries").RequireAuthorization("perm:costing.read");

        g.MapGet("/jobs/{caseId:guid}/wip", async (Guid orgId, Guid caseId, CostProfitabilityService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.GetWipAsync(ctx, ct);
            if (r.IsFailure) return Fail(r.Error, http);
            var row = r.Value.Items.FirstOrDefault(i => i.CaseId == caseId);
            return row is null ? Fail(DomainErrors.NotFound("wip-job", caseId.ToString()), http) : Results.Ok(row);
        }).WithName("GetCaseWip").RequireAuthorization("perm:costing.read");

        // ---- Cost entries / adjustments / sync ----
        g.MapGet("/entries", async (Guid orgId, Guid? caseId, string? query, string? categoryCode, string? sourceModule,
            string? entryState, DateOnly? fromDate, DateOnly? toDate, int? page, int? pageSize, CostLedgerService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.ListEntriesAsync(ctx, caseId, query, categoryCode, sourceModule, entryState, fromDate, toDate, page ?? 1, pageSize ?? 25, ct);
            return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("ListCostEntries").RequireAuthorization("perm:costing.read");

        g.MapPost("/entries", async (Guid orgId, CreateManualCostEntryRequest dto, CostLedgerService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.CreateManualEntryAsync(ctx, dto, ct);
            return r.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/costing/entries/{r.Value.EntryId}", r.Value) : Fail(r.Error, http);
        }).WithName("CreateManualCostEntry").RequireAuthorization("perm:costing.entries.manual");

        g.MapGet("/entries/{entryId:guid}", async (Guid orgId, Guid entryId, CostLedgerService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.GetEntryAsync(ctx, entryId, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("GetCostEntry").RequireAuthorization("perm:costing.read");

        g.MapGet("/entries/{entryId:guid}/history", async (Guid orgId, Guid entryId, CostLedgerService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.ListEntryHistoryAsync(ctx, entryId, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("ListCostEntryHistory").RequireAuthorization("perm:costing.read");

        g.MapPost("/entries/{entryId:guid}/verify", async (Guid orgId, Guid entryId, string? expectedRowVersion, CostLedgerService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.VerifyEntryAsync(ctx, entryId, expectedRowVersion, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("VerifyCostEntry").RequireAuthorization("perm:costing.entries.approve");

        g.MapPost("/entries/{entryId:guid}/convert", async (Guid orgId, Guid entryId, string? expectedRowVersion, CostLedgerService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.ConvertEntryAsync(ctx, entryId, expectedRowVersion, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("ConvertCostEntry").RequireAuthorization("perm:costing.entries.approve");

        g.MapPost("/entries/{entryId:guid}/reverse", async (Guid orgId, Guid entryId, ReverseCostEntryRequest dto, CostLedgerService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.ReverseEntryAsync(ctx, entryId, dto, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("ReverseCostEntry").RequireAuthorization("perm:costing.entries.adjust");

        g.MapPost("/jobs/{caseId:guid}/sync-sources", async (Guid orgId, Guid caseId, CostLedgerService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.SyncSourcesAsync(ctx, caseId, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("SyncJobCostSources").RequireAuthorization("perm:costing.entries.manual");

        g.MapPost("/integrate-sources", async (Guid orgId, CostLedgerService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            if (!ctx.Has("costing.entries.manual")) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.SyncSourcesAsync(ctx, null, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("IntegrateCostSources").RequireAuthorization("perm:costing.entries.manual");

        g.MapGet("/adjustments", async (Guid orgId, Guid? caseId, string? status, CostLedgerService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.ListAdjustmentsAsync(ctx, caseId, status, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("ListCostAdjustments").RequireAuthorization("perm:costing.read");

        g.MapPost("/jobs/{caseId:guid}/adjustments", async (Guid orgId, Guid caseId, CreateCostAdjustmentRequest dto, CostLedgerService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.CreateAdjustmentAsync(ctx, caseId, dto, ct);
            return r.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/costing/adjustments/{r.Value.AdjustmentId}", r.Value) : Fail(r.Error, http);
        }).WithName("CreateCostAdjustment").RequireAuthorization("perm:costing.entries.adjust");

        g.MapGet("/adjustments/{adjustmentId:guid}", async (Guid orgId, Guid adjustmentId, CostLedgerService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.GetAdjustmentAsync(ctx, adjustmentId, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("GetCostAdjustment").RequireAuthorization("perm:costing.read");

        g.MapPost("/adjustments/{adjustmentId:guid}/approve", async (Guid orgId, Guid adjustmentId, CostDecisionRequest dto, CostLedgerService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.ApproveAdjustmentAsync(ctx, adjustmentId, dto, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("ApproveCostAdjustment").RequireAuthorization("perm:costing.adjustments.approve");

        g.MapPost("/adjustments/{adjustmentId:guid}/reject", async (Guid orgId, Guid adjustmentId, CostDecisionRequest dto, CostLedgerService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.RejectAdjustmentAsync(ctx, adjustmentId, dto, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("RejectCostAdjustment").RequireAuthorization("perm:costing.adjustments.approve");

        // ---- Labor ----
        g.MapGet("/labor/entries", async (Guid orgId, Guid? caseId, string? status, CostLaborEquipmentService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.ListLaborAsync(ctx, caseId, status, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("ListLaborEntries").RequireAuthorization("perm:costing.read");

        g.MapPost("/labor/entries", async (Guid orgId, CreateLaborEntryRequest dto, CostLaborEquipmentService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.CreateLaborAsync(ctx, dto, ct);
            return r.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/costing/labor/entries/{r.Value.LaborEntryId}", r.Value) : Fail(r.Error, http);
        }).WithName("CreateLaborEntry").RequireAuthorization("perm:costing.labor.record");

        g.MapGet("/labor/entries/{laborEntryId:guid}", async (Guid orgId, Guid laborEntryId, CostLaborEquipmentService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.GetLaborAsync(ctx, laborEntryId, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("GetLaborEntry").RequireAuthorization("perm:costing.read");

        g.MapPost("/labor/entries/{laborEntryId:guid}/approve", async (Guid orgId, Guid laborEntryId, CostDecisionRequest dto, CostLaborEquipmentService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.ApproveLaborAsync(ctx, laborEntryId, dto, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("ApproveLaborEntry").RequireAuthorization("perm:costing.labor.approve");

        g.MapPost("/labor/entries/{laborEntryId:guid}/reject", async (Guid orgId, Guid laborEntryId, CostDecisionRequest dto, CostLaborEquipmentService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.RejectLaborAsync(ctx, laborEntryId, dto, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("RejectLaborEntry").RequireAuthorization("perm:costing.labor.approve");

        g.MapPost("/labor/entries/{laborEntryId:guid}/adjust", async (Guid orgId, Guid laborEntryId, AdjustLaborEntryRequest dto, CostLaborEquipmentService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.AdjustLaborAsync(ctx, laborEntryId, dto, ct);
            return r.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/costing/labor/entries/{r.Value.LaborEntryId}", r.Value) : Fail(r.Error, http);
        }).WithName("AdjustLaborEntry").RequireAuthorization("perm:costing.labor.record");

        // ---- Equipment usage / batches ----
        g.MapGet("/equipment/usage", async (Guid orgId, Guid? caseId, string? status, CostLaborEquipmentService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.ListEquipmentUsageAsync(ctx, caseId, status, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("ListEquipmentUsage").RequireAuthorization("perm:costing.read");

        g.MapPost("/equipment/usage", async (Guid orgId, CreateEquipmentUsageRequest dto, CostLaborEquipmentService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.CreateEquipmentUsageAsync(ctx, dto, ct);
            return r.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/costing/equipment/usage/{r.Value.UsageId}", r.Value) : Fail(r.Error, http);
        }).WithName("CreateEquipmentUsage").RequireAuthorization("perm:costing.equipment.record");

        g.MapGet("/equipment/usage/{usageId:guid}", async (Guid orgId, Guid usageId, CostLaborEquipmentService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.GetEquipmentUsageAsync(ctx, usageId, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("GetEquipmentUsage").RequireAuthorization("perm:costing.read");

        g.MapPost("/equipment/usage/{usageId:guid}/approve", async (Guid orgId, Guid usageId, CostDecisionRequest dto, CostLaborEquipmentService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.ApproveEquipmentUsageAsync(ctx, usageId, dto, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("ApproveEquipmentUsage").RequireAuthorization("perm:costing.equipment.approve");

        g.MapPost("/equipment/usage/{usageId:guid}/reject", async (Guid orgId, Guid usageId, CostDecisionRequest dto, CostLaborEquipmentService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.RejectEquipmentUsageAsync(ctx, usageId, dto, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("RejectEquipmentUsage").RequireAuthorization("perm:costing.equipment.approve");

        g.MapPost("/equipment/usage/{usageId:guid}/adjust", async (Guid orgId, Guid usageId, AdjustEquipmentUsageRequest dto, CostLaborEquipmentService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.AdjustEquipmentUsageAsync(ctx, usageId, dto, ct);
            return r.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/costing/equipment/usage/{r.Value.UsageId}", r.Value) : Fail(r.Error, http);
        }).WithName("AdjustEquipmentUsage").RequireAuthorization("perm:costing.equipment.record");

        g.MapGet("/equipment/batches", async (Guid orgId, CostLaborEquipmentService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.ListSharedBatchesAsync(ctx, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("ListSharedEquipmentBatches").RequireAuthorization("perm:costing.read");

        g.MapPost("/equipment/batches", async (Guid orgId, CreateSharedEquipmentBatchRequest dto, CostLaborEquipmentService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.CreateSharedBatchAsync(ctx, dto, ct);
            return r.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/costing/equipment/batches/{r.Value.BatchId}", r.Value) : Fail(r.Error, http);
        }).WithName("CreateSharedEquipmentBatch").RequireAuthorization("perm:costing.equipment.record");

        g.MapGet("/equipment/batches/{batchId:guid}", async (Guid orgId, Guid batchId, CostLaborEquipmentService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.GetSharedBatchAsync(ctx, batchId, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("GetSharedEquipmentBatch").RequireAuthorization("perm:costing.read");

        g.MapPost("/equipment/batches/{batchId:guid}/approve", async (Guid orgId, Guid batchId, CostDecisionRequest dto, CostLaborEquipmentService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.ApproveSharedBatchAsync(ctx, batchId, dto, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("ApproveSharedEquipmentBatch").RequireAuthorization("perm:costing.equipment.approve");

        g.MapPost("/equipment/batches/{batchId:guid}/reject", async (Guid orgId, Guid batchId, CostDecisionRequest dto, CostLaborEquipmentService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.RejectSharedBatchAsync(ctx, batchId, dto, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("RejectSharedEquipmentBatch").RequireAuthorization("perm:costing.equipment.approve");

        // ---- Overhead ----
        g.MapGet("/overhead/policies", async (Guid orgId, string? code, CostOverheadService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.ListPoliciesAsync(ctx, code, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("ListOverheadPolicies").RequireAuthorization("perm:costing.read");

        g.MapGet("/overhead/policies/{policyId:guid}", async (Guid orgId, Guid policyId, CostOverheadService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.GetPolicyAsync(ctx, policyId, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("GetOverheadPolicy").RequireAuthorization("perm:costing.read");

        g.MapGet("/overhead/policies/{policyId:guid}/versions", async (Guid orgId, Guid policyId, CostOverheadService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.ListPolicyVersionsAsync(ctx, policyId, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("ListOverheadPolicyVersions").RequireAuthorization("perm:costing.read");

        g.MapPost("/overhead/policies", async (Guid orgId, OverheadPolicyInput dto, CostOverheadService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.CreatePolicyAsync(ctx, dto, ct);
            return r.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/costing/overhead/policies/{r.Value.PolicyId}", r.Value) : Fail(r.Error, http);
        }).WithName("CreateOverheadPolicy").RequireAuthorization("perm:costing.overhead.manage");

        g.MapPut("/overhead/policies/{policyId:guid}", async (Guid orgId, Guid policyId, OverheadPolicyInput dto, CostOverheadService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.UpdatePolicyAsync(ctx, policyId, dto, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("UpdateOverheadPolicy").RequireAuthorization("perm:costing.overhead.manage");

        g.MapPost("/overhead/policies/{policyId:guid}/submit", async (Guid orgId, Guid policyId, string? expectedRowVersion, CostOverheadService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.SubmitPolicyAsync(ctx, policyId, expectedRowVersion, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("SubmitOverheadPolicy").RequireAuthorization("perm:costing.overhead.manage");

        g.MapPost("/overhead/policies/{policyId:guid}/approve", async (Guid orgId, Guid policyId, CostDecisionRequest dto, CostOverheadService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.ApprovePolicyAsync(ctx, policyId, dto, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("ApproveOverheadPolicy").RequireAuthorization("perm:costing.overhead.approve");

        g.MapPost("/overhead/policies/{policyId:guid}/reject", async (Guid orgId, Guid policyId, CostDecisionRequest dto, CostOverheadService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.RejectPolicyAsync(ctx, policyId, dto, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("RejectOverheadPolicy").RequireAuthorization("perm:costing.overhead.approve");

        g.MapPost("/overhead/policies/{policyId:guid}/publish", async (Guid orgId, Guid policyId, string? expectedRowVersion, CostOverheadService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.PublishPolicyAsync(ctx, policyId, expectedRowVersion, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("PublishOverheadPolicy").RequireAuthorization("perm:costing.overhead.manage");

        g.MapPost("/overhead/allocations/calculate", async (Guid orgId, CalculateOverheadRequest dto, CostOverheadService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.CalculateAsync(ctx, dto, ct);
            return r.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/costing/overhead/allocations/{r.Value.RunKey}", r.Value) : Fail(r.Error, http);
        }).WithName("CalculateOverheadAllocation").RequireAuthorization("perm:costing.overhead.run");

        g.MapGet("/overhead/allocations", async (Guid orgId, Guid? policyId, Guid? caseId, CostOverheadService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.ListAllocationsAsync(ctx, policyId, caseId, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("ListOverheadAllocations").RequireAuthorization("perm:costing.read");

        g.MapGet("/overhead/allocations/{allocationId:guid}", async (Guid orgId, Guid allocationId, CostOverheadService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.GetAllocationAsync(ctx, allocationId, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("GetOverheadAllocation").RequireAuthorization("perm:costing.read");

        g.MapPost("/overhead/allocations/{allocationId:guid}/reverse", async (Guid orgId, Guid allocationId, ReverseOverheadAllocationRequest dto, CostOverheadService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.ReverseAllocationAsync(ctx, allocationId, dto, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("ReverseOverheadAllocation").RequireAuthorization("perm:costing.overhead.run");

        // ---- WIP / finalization / reconciliation ----
        g.MapGet("/wip", async (Guid orgId, CostProfitabilityService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.GetWipAsync(ctx, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("GetWipOverview").RequireAuthorization("perm:costing.read");

        g.MapGet("/wip/{caseId:guid}", async (Guid orgId, Guid caseId, CostProfitabilityService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.GetWipAsync(ctx, ct);
            if (r.IsFailure) return Fail(r.Error, http);
            var row = r.Value.Items.FirstOrDefault(i => i.CaseId == caseId);
            return row is null ? Fail(DomainErrors.NotFound("wip-job", caseId.ToString()), http) : Results.Ok(row);
        }).WithName("GetWipJob").RequireAuthorization("perm:costing.read");

        g.MapGet("/finalization/queue", async (Guid orgId, CostFinalizationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.GetQueueAsync(ctx, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("GetCostFinalizationQueue").RequireAuthorization("perm:costing.read");

        g.MapGet("/jobs/{caseId:guid}/finalization-readiness", async (Guid orgId, Guid caseId, CostFinalizationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.GetReadinessAsync(ctx, caseId, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("GetCostFinalizationReadiness").RequireAuthorization("perm:costing.read");

        g.MapPost("/jobs/{caseId:guid}/finalize", async (Guid orgId, Guid caseId, string? expectedRowVersion, CostFinalizationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.FinalizeJobAsync(ctx, caseId, expectedRowVersion, ct);
            return r.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/costing/finalizations/{r.Value.FinalizationId}", r.Value) : Fail(r.Error, http);
        }).WithName("FinalizeJobCost").RequireAuthorization("perm:costing.finalize");

        g.MapGet("/finalizations/{finalizationId:guid}", async (Guid orgId, Guid finalizationId, CostFinalizationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.GetFinalizationAsync(ctx, finalizationId, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("GetJobCostFinalization").RequireAuthorization("perm:costing.read");

        g.MapPost("/finalizations/{finalizationId:guid}/approve", async (Guid orgId, Guid finalizationId, CostDecisionRequest dto, CostFinalizationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.ApproveAsync(ctx, finalizationId, dto, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("ApproveJobCostFinalization").RequireAuthorization("perm:costing.finalize");

        g.MapPost("/finalizations/{finalizationId:guid}/reject", async (Guid orgId, Guid finalizationId, CostDecisionRequest dto, CostFinalizationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.RejectAsync(ctx, finalizationId, dto, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("RejectJobCostFinalization").RequireAuthorization("perm:costing.finalize");

        g.MapPost("/jobs/{caseId:guid}/reopen", async (Guid orgId, Guid caseId, ReopenJobRequest dto, CostFinalizationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.ReopenJobAsync(ctx, caseId, dto, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("ReopenFinalizedJobCost").RequireAuthorization("perm:costing.reopen");

        g.MapPost("/jobs/{caseId:guid}/reconciliation", async (Guid orgId, Guid caseId, CostFinalizationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.ReconcileAsync(ctx, caseId, ct);
            return r.IsSuccess ? Results.Created($"/api/v1/orgs/{orgId}/costing/jobs/{caseId}/reconciliations/{r.Value.ReconciliationId}", r.Value) : Fail(r.Error, http);
        }).WithName("ReconcileJobCost").RequireAuthorization("perm:costing.finalize");

        g.MapGet("/jobs/{caseId:guid}/reconciliations", async (Guid orgId, Guid caseId, CostFinalizationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.ListReconciliationsAsync(ctx, caseId, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("ListJobCostReconciliations").RequireAuthorization("perm:costing.read");

        // ---- Profitability / pricing intelligence / analytics ----
        g.MapGet("/profitability/overview", async (Guid orgId, CostProfitabilityService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.GetProfitabilityOverviewAsync(ctx, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("GetProfitabilityOverview").RequireAuthorization("perm:costing.profitability.read");

        g.MapGet("/profitability/by-clinic", async (Guid orgId, CostProfitabilityService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.GetClinicProfitabilityAsync(ctx, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("GetClinicProfitability").RequireAuthorization("perm:costing.profitability.read");

        g.MapGet("/profitability/by-product", async (Guid orgId, CostProfitabilityService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.GetProductProfitabilityAsync(ctx, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("GetProductProfitability").RequireAuthorization("perm:costing.profitability.read");

        g.MapGet("/profitability/by-work-center", async (Guid orgId, CostProfitabilityService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.GetWorkcenterProfitabilityAsync(ctx, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("GetWorkcenterProfitability").RequireAuthorization("perm:costing.profitability.read");

        g.MapGet("/pricing-intelligence", async (Guid orgId, CostProfitabilityService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.GetPricingIntelligenceAsync(ctx, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("GetCostPricingIntelligence").RequireAuthorization("perm:costing.profitability.read");

        g.MapGet("/analytics/variance", async (Guid orgId, CostProfitabilityService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.GetVarianceAnalyticsAsync(ctx, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("GetCostVarianceAnalytics").RequireAuthorization("perm:costing.analytics");

        g.MapGet("/analytics/cost-trends", async (Guid orgId, CostProfitabilityService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.GetCostTrendsAsync(ctx, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("GetCostTrends").RequireAuthorization("perm:costing.analytics");

        g.MapGet("/analytics/rework-cost", async (Guid orgId, CostProfitabilityService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.GetReworkCostAnalyticsAsync(ctx, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("GetReworkCostAnalytics").RequireAuthorization("perm:costing.analytics");

        g.MapGet("/analytics/estimation-accuracy", async (Guid orgId, CostProfitabilityService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.GetEstimationAccuracyAsync(ctx, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("GetEstimationAccuracy").RequireAuthorization("perm:costing.analytics");

        // ---- Maintenance / export ----
        g.MapGet("/maintenance/issues", async (Guid orgId, string? status, Guid? caseId, CostingMaintenanceService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.ListIssuesAsync(ctx, status, caseId, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("ListCostingDataIssues").RequireAuthorization("perm:costing.read");

        g.MapPost("/maintenance/scan", async (Guid orgId, CostingMaintenanceService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.ScanAsync(ctx, ct); return r.IsSuccess ? Results.Ok(r.Value) : Fail(r.Error, http);
        }).WithName("ScanCostingMaintenance").RequireAuthorization("perm:costing.entries.manual");

        g.MapPost("/maintenance/scan-job", async (Guid orgId, IJobQueue queue, HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            if (!ctx.Has("costing.entries.manual")) return Fail(DomainErrors.Forbidden(), http);
            var payload = System.Text.Json.JsonSerializer.Serialize(new { orgId = ctx.OrgId, actorMembershipId = ctx.MembershipId });
            var enqueued = await queue.EnqueueAsync(new JobRequest(
                CostingJobTypes.MaintenanceScan, payload, ctx.OrgId,
                $"costing-maintenance:{ctx.OrgId:N}:{DateTimeOffset.UtcNow:yyyyMMddHH}", Priority: 40), ct);
            return enqueued.IsSuccess
                ? Results.Accepted($"/api/v1/orgs/{orgId}/costing/maintenance/scan-job", new { jobId = enqueued.Value })
                : Fail(enqueued.Error, http);
        }).WithName("EnqueueCostingMaintenanceScan").RequireAuthorization("perm:costing.entries.manual");

        g.MapGet("/export/jobs.csv", async (Guid orgId, string? query, Guid? clinicId, string? productCategory,
            string? productionStatus, string? costingStatus, string? varianceOutcome, string? marginCategory,
            DateOnly? createdFrom, DateOnly? createdTo, string? currency, CostProfitabilityService service,
            HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http); if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            if (!ctx.Has("costing.export")) return Fail(DomainErrors.Forbidden(), http);
            var r = await service.ExportJobsCsvAsync(ctx, query, clinicId, productCategory, productionStatus,
                costingStatus, varianceOutcome, marginCategory, createdFrom, createdTo, currency, ct);
            if (r.IsFailure) return Fail(r.Error, http);
            return Results.File(System.Text.Encoding.UTF8.GetBytes(r.Value), "text/csv; charset=utf-8", $"job-costing-{DateTime.UtcNow:yyyyMMddHHmmss}.csv");
        }).WithName("ExportCostingJobs").RequireAuthorization("perm:costing.export");

        return app;
    }

    private static MembershipContext? Ctx(HttpContext http) => MembershipAccess.GetContext(http);
    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}
