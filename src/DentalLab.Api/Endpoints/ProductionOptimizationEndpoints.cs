// Module 05: advanced production optimization APIs (routing configuration,
// operating calendars, optimization runs, what-if simulations, proposal review
// and planning read models). Every route is organization scoped; authorization
// is enforced by the services and route permission hints.

using DentalLab.Api.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Middleware;
using DentalLab.Application.Scheduling;
using DentalLab.Domain.Common;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public static class ProductionOptimizationEndpoints
{
    public static IEndpointRouteBuilder MapProductionOptimization(this IEndpointRouteBuilder app)
    {
        var orgs = app.MapGroup("/api/v1/orgs")
            .WithTags("Advanced Production Optimization").RequireAuthorization();

        // ---- Routings ----
        orgs.MapGet("/{orgId:guid}/production/routings", async (
            Guid orgId, ProductionRoutingService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = MembershipAccess.GetContext(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListAsync(ctx, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListProductionRoutings").RequireAuthorization("perm:scheduling.read");

        orgs.MapPost("/{orgId:guid}/production/routings", async (
            Guid orgId, RoutingCreateInput dto, ProductionRoutingService service,
            HttpContext http, CancellationToken ct) =>
        {
            var ctx = MembershipAccess.GetContext(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.CreateAsync(ctx, dto, ct);
            return outcome.IsSuccess
                ? Results.Created($"/api/v1/orgs/{orgId}/production/routings/{outcome.Value.RoutingId}", outcome.Value)
                : Fail(outcome.Error, http);
        }).WithName("CreateProductionRouting").RequireAuthorization("perm:scheduling.manage");

        orgs.MapGet("/{orgId:guid}/production/routings/{routingId:guid}", async (
            Guid orgId, Guid routingId, ProductionRoutingService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = MembershipAccess.GetContext(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetAsync(ctx, routingId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetProductionRouting").RequireAuthorization("perm:scheduling.read");

        orgs.MapPut("/{orgId:guid}/production/routings/{routingId:guid}/draft", async (
            Guid orgId, Guid routingId, RoutingDraftUpdateInput dto, ProductionRoutingService service,
            HttpContext http, CancellationToken ct) =>
        {
            var ctx = MembershipAccess.GetContext(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.UpdateDraftAsync(ctx, routingId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("UpdateProductionRoutingDraft").RequireAuthorization("perm:scheduling.manage");

        orgs.MapPost("/{orgId:guid}/production/routings/{routingId:guid}/publish", async (
            Guid orgId, Guid routingId, string? versionNotes, ProductionRoutingService service,
            HttpContext http, CancellationToken ct) =>
        {
            var ctx = MembershipAccess.GetContext(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.PublishAsync(ctx, routingId, versionNotes, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("PublishProductionRouting").RequireAuthorization("perm:scheduling.manage");

        orgs.MapPost("/{orgId:guid}/production/routings/{routingId:guid}/archive", async (
            Guid orgId, Guid routingId, ProductionRoutingService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = MembershipAccess.GetContext(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ArchiveAsync(ctx, routingId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ArchiveProductionRouting").RequireAuthorization("perm:scheduling.manage");

        orgs.MapGet("/{orgId:guid}/production/routings/{routingId:guid}/versions/{versionId:guid}", async (
            Guid orgId, Guid routingId, Guid versionId, ProductionRoutingService service,
            HttpContext http, CancellationToken ct) =>
        {
            var ctx = MembershipAccess.GetContext(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetVersionAsync(ctx, routingId, versionId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetProductionRoutingVersion").RequireAuthorization("perm:scheduling.read");

        orgs.MapPost("/{orgId:guid}/production/cases/{caseId:guid}/routing", async (
            Guid orgId, Guid caseId, ApplyRoutingRequest dto, ProductionRoutingService service,
            HttpContext http, CancellationToken ct) =>
        {
            var ctx = MembershipAccess.GetContext(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ApplyRoutingAsync(ctx, caseId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ApplyProductionRouting").RequireAuthorization("perm:scheduling.manage");

        // ---- Operating calendars, workcell profiles, unavailability ----
        orgs.MapGet("/{orgId:guid}/production/calendars", async (
            Guid orgId, ProductionPlanningSetupService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = MembershipAccess.GetContext(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListCalendarsAsync(ctx, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListProductionCalendars").RequireAuthorization("perm:scheduling.read");

        orgs.MapPost("/{orgId:guid}/production/calendars", async (
            Guid orgId, CalendarUpsertInput dto, ProductionPlanningSetupService service,
            HttpContext http, CancellationToken ct) =>
        {
            var ctx = MembershipAccess.GetContext(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.UpsertCalendarAsync(ctx, null, dto, ct);
            return outcome.IsSuccess
                ? Results.Created($"/api/v1/orgs/{orgId}/production/calendars/{outcome.Value.CalendarId}", outcome.Value)
                : Fail(outcome.Error, http);
        }).WithName("CreateProductionCalendar").RequireAuthorization("perm:scheduling.manage");

        orgs.MapGet("/{orgId:guid}/production/calendars/{calendarId:guid}", async (
            Guid orgId, Guid calendarId, ProductionPlanningSetupService service,
            HttpContext http, CancellationToken ct) =>
        {
            var ctx = MembershipAccess.GetContext(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetCalendarAsync(ctx, calendarId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetProductionCalendar").RequireAuthorization("perm:scheduling.read");

        orgs.MapPut("/{orgId:guid}/production/calendars/{calendarId:guid}", async (
            Guid orgId, Guid calendarId, CalendarUpsertInput dto, ProductionPlanningSetupService service,
            HttpContext http, CancellationToken ct) =>
        {
            var ctx = MembershipAccess.GetContext(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.UpsertCalendarAsync(ctx, calendarId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("UpdateProductionCalendar").RequireAuthorization("perm:scheduling.manage");

        orgs.MapPut("/{orgId:guid}/production/workcells/{workcellId:guid}/profile", async (
            Guid orgId, Guid workcellId, WorkcellProfileInput dto, ProductionPlanningSetupService service,
            HttpContext http, CancellationToken ct) =>
        {
            var ctx = MembershipAccess.GetContext(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.SetWorkcellProfileAsync(ctx, workcellId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("SetWorkcellCapacityProfile").RequireAuthorization("perm:scheduling.manage");

        orgs.MapGet("/{orgId:guid}/production/unavailability", async (
            Guid orgId, DateTimeOffset? fromUtc, DateTimeOffset? toUtc,
            ProductionPlanningSetupService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = MembershipAccess.GetContext(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListUnavailabilityAsync(ctx, fromUtc, toUtc, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListResourceUnavailability").RequireAuthorization("perm:scheduling.read");

        orgs.MapPost("/{orgId:guid}/production/unavailability", async (
            Guid orgId, ResourceUnavailabilityInput dto, ProductionPlanningSetupService service,
            HttpContext http, CancellationToken ct) =>
        {
            var ctx = MembershipAccess.GetContext(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.AddUnavailabilityAsync(ctx, dto, ct);
            return outcome.IsSuccess
                ? Results.Created($"/api/v1/orgs/{orgId}/production/unavailability/{outcome.Value.BlockId}", outcome.Value)
                : Fail(outcome.Error, http);
        }).WithName("CreateResourceUnavailability").RequireAuthorization("perm:scheduling.manage");

        orgs.MapDelete("/{orgId:guid}/production/unavailability/{blockId:guid}", async (
            Guid orgId, Guid blockId, ProductionPlanningSetupService service,
            HttpContext http, CancellationToken ct) =>
        {
            var ctx = MembershipAccess.GetContext(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.RemoveUnavailabilityAsync(ctx, blockId, ct);
            return outcome.IsSuccess ? Results.NoContent() : Fail(outcome.Error, http);
        }).WithName("DeleteResourceUnavailability").RequireAuthorization("perm:scheduling.manage");

        // ---- Optimization runs & proposal review lifecycle ----
        orgs.MapGet("/{orgId:guid}/production/optimization-runs", async (
            Guid orgId, Guid? branchId, int? take, ProductionOptimizationService service,
            HttpContext http, CancellationToken ct) =>
        {
            var ctx = MembershipAccess.GetContext(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListRunsAsync(ctx, branchId, take ?? 50, ct);
            return outcome.IsSuccess
                ? Results.Ok(new OptimizationRunListResponse(outcome.Value, outcome.Value.Count))
                : Fail(outcome.Error, http);
        }).WithName("ListOptimizationRuns").RequireAuthorization("perm:scheduling.read");

        orgs.MapPost("/{orgId:guid}/production/optimization-runs", async (
            Guid orgId, OptimizationRunRequest dto, ProductionOptimizationService service,
            HttpContext http, CancellationToken ct) =>
        {
            var ctx = MembershipAccess.GetContext(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.CreateRunAsync(ctx, dto, ct);
            return outcome.IsSuccess
                ? Results.Created($"/api/v1/orgs/{orgId}/production/optimization-runs/{outcome.Value.RunId}", outcome.Value)
                : Fail(outcome.Error, http);
        }).WithName("CreateOptimizationRun").RequireAuthorization("perm:scheduling.manage");

        orgs.MapGet("/{orgId:guid}/production/optimization-runs/{runId:guid}", async (
            Guid orgId, Guid runId, ProductionOptimizationService service,
            HttpContext http, CancellationToken ct) =>
        {
            var ctx = MembershipAccess.GetContext(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetRunAsync(ctx, runId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetOptimizationRun").RequireAuthorization("perm:scheduling.read");

        orgs.MapGet("/{orgId:guid}/production/optimization-runs/{runId:guid}/result", async (
            Guid orgId, Guid runId, ProductionOptimizationService service,
            HttpContext http, CancellationToken ct) =>
        {
            var ctx = MembershipAccess.GetContext(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetRunResultAsync(ctx, runId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetOptimizationRunResult").RequireAuthorization("perm:scheduling.read");

        orgs.MapPost("/{orgId:guid}/production/optimization-runs/{runId:guid}/cancel", async (
            Guid orgId, Guid runId, ProductionOptimizationService service,
            HttpContext http, CancellationToken ct) =>
        {
            var ctx = MembershipAccess.GetContext(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.CancelRunAsync(ctx, runId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("CancelOptimizationRun").RequireAuthorization("perm:scheduling.manage");

        orgs.MapPost("/{orgId:guid}/production/optimization-runs/{runId:guid}/submit", async (
            Guid orgId, Guid runId, string? expectedRowVersion, ProductionOptimizationService service,
            HttpContext http, CancellationToken ct) =>
        {
            var ctx = MembershipAccess.GetContext(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.SubmitAsync(ctx, runId, expectedRowVersion, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("SubmitOptimizationProposal").RequireAuthorization("perm:scheduling.manage");

        orgs.MapPost("/{orgId:guid}/production/optimization-runs/{runId:guid}/approve", async (
            Guid orgId, Guid runId, OptimizationDecisionRequest dto, ProductionOptimizationService service,
            HttpContext http, CancellationToken ct) =>
        {
            var ctx = MembershipAccess.GetContext(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ApproveAsync(ctx, runId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ApproveOptimizationProposal").RequireAuthorization("perm:scheduling.approve");

        orgs.MapPost("/{orgId:guid}/production/optimization-runs/{runId:guid}/reject", async (
            Guid orgId, Guid runId, OptimizationDecisionRequest dto, ProductionOptimizationService service,
            HttpContext http, CancellationToken ct) =>
        {
            var ctx = MembershipAccess.GetContext(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.RejectAsync(ctx, runId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("RejectOptimizationProposal").RequireAuthorization("perm:scheduling.approve");

        orgs.MapPost("/{orgId:guid}/production/optimization-runs/{runId:guid}/publish", async (
            Guid orgId, Guid runId, string? expectedRowVersion, ProductionOptimizationService service,
            HttpContext http, CancellationToken ct) =>
        {
            var ctx = MembershipAccess.GetContext(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.PublishAsync(ctx, runId, expectedRowVersion, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("PublishOptimizationProposal").RequireAuthorization("perm:scheduling.publish");

        // ---- Schedule review & manual adjustments ----
        orgs.MapGet("/{orgId:guid}/production/schedules/proposals/{runId:guid}", async (
            Guid orgId, Guid runId, ProductionOptimizationService service,
            HttpContext http, CancellationToken ct) =>
        {
            var ctx = MembershipAccess.GetContext(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetScheduleAsync(ctx, runId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetProductionScheduleProposal").RequireAuthorization("perm:scheduling.read");

        orgs.MapPost("/{orgId:guid}/production/schedules/proposals/{runId:guid}/allocations/{taskId:guid}/move", async (
            Guid orgId, Guid runId, Guid taskId, ProposalAllocationMoveRequest dto,
            ProductionOptimizationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = MembershipAccess.GetContext(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.MoveAllocationAsync(ctx, runId, taskId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("MoveProposalAllocation").RequireAuthorization("perm:scheduling.manage");

        orgs.MapPost("/{orgId:guid}/production/schedules/proposals/{runId:guid}/allocations/{taskId:guid}/reassign", async (
            Guid orgId, Guid runId, Guid taskId, ProposalAllocationReassignRequest dto,
            ProductionOptimizationService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = MembershipAccess.GetContext(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ReassignAllocationAsync(ctx, runId, taskId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ReassignProposalAllocation").RequireAuthorization("perm:scheduling.manage");

        orgs.MapPost("/{orgId:guid}/production/planning/tasks/{taskId:guid}/hold", async (
            Guid orgId, Guid taskId, ProposalHoldRequest dto, ProductionOptimizationService service,
            HttpContext http, CancellationToken ct) =>
        {
            var ctx = MembershipAccess.GetContext(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.HoldTaskAsync(ctx, taskId, dto, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("HoldPlanningTask").RequireAuthorization("perm:tasks.update");

        // ---- Simulations / what-if ----
        orgs.MapPost("/{orgId:guid}/production/simulations", async (
            Guid orgId, SimulationRequest dto, ProductionSimulationService service,
            HttpContext http, CancellationToken ct) =>
        {
            var ctx = MembershipAccess.GetContext(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.RunAsync(ctx, dto, ct);
            return outcome.IsSuccess
                ? Results.Created($"/api/v1/orgs/{orgId}/production/simulations/{outcome.Value.Summary.SimulationId}", outcome.Value)
                : Fail(outcome.Error, http);
        }).WithName("RunProductionSimulation").RequireAuthorization("perm:scheduling.manage");

        orgs.MapGet("/{orgId:guid}/production/simulations", async (
            Guid orgId, Guid? branchId, int? take, ProductionSimulationService service,
            HttpContext http, CancellationToken ct) =>
        {
            var ctx = MembershipAccess.GetContext(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.ListAsync(ctx, branchId, take ?? 50, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("ListProductionSimulations").RequireAuthorization("perm:scheduling.read");

        orgs.MapGet("/{orgId:guid}/production/simulations/{simulationId:guid}", async (
            Guid orgId, Guid simulationId, ProductionSimulationService service,
            HttpContext http, CancellationToken ct) =>
        {
            var ctx = MembershipAccess.GetContext(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetAsync(ctx, simulationId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetProductionSimulation").RequireAuthorization("perm:scheduling.read");

        orgs.MapGet("/{orgId:guid}/production/simulations/{simulationId:guid}/result", async (
            Guid orgId, Guid simulationId, ProductionSimulationService service,
            HttpContext http, CancellationToken ct) =>
        {
            var ctx = MembershipAccess.GetContext(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetResultAsync(ctx, simulationId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetProductionSimulationResult").RequireAuthorization("perm:scheduling.read");

        // ---- Planning workspace reads ----
        orgs.MapGet("/{orgId:guid}/production/planning/overview", async (
            Guid orgId, Guid? branchId, ProductionPlanningQueryService service,
            HttpContext http, CancellationToken ct) =>
        {
            var ctx = MembershipAccess.GetContext(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetOverviewAsync(ctx, branchId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetProductionPlanningOverview").RequireAuthorization("perm:scheduling.read");

        orgs.MapGet("/{orgId:guid}/production/planning/backlog", async (
            Guid orgId, Guid? branchId, ProductionPlanningQueryService service,
            HttpContext http, CancellationToken ct) =>
        {
            var ctx = MembershipAccess.GetContext(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetBacklogAsync(ctx, branchId, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetProductionPlanningBacklog").RequireAuthorization("perm:scheduling.read");

        orgs.MapGet("/{orgId:guid}/production/planning/resources", async (
            Guid orgId, Guid? branchId, DateTimeOffset? fromUtc, DateTimeOffset? toUtc,
            ProductionPlanningQueryService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = MembershipAccess.GetContext(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetResourcesAsync(ctx, branchId, fromUtc, toUtc, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetProductionPlanningResources").RequireAuthorization("perm:scheduling.read");

        orgs.MapGet("/{orgId:guid}/production/planning/capacity", async (
            Guid orgId, Guid? branchId, DateTimeOffset? fromUtc, DateTimeOffset? toUtc,
            ProductionPlanningQueryService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = MembershipAccess.GetContext(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetCapacityAsync(ctx, branchId, fromUtc, toUtc, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetProductionPlanningCapacity").RequireAuthorization("perm:scheduling.read");

        orgs.MapGet("/{orgId:guid}/production/planning/insights", async (
            Guid orgId, Guid? branchId, DateTimeOffset? fromUtc, DateTimeOffset? toUtc,
            ProductionPlanningQueryService service, HttpContext http, CancellationToken ct) =>
        {
            var ctx = MembershipAccess.GetContext(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetInsightsAsync(ctx, branchId, fromUtc, toUtc, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetProductionPlanningInsights").RequireAuthorization("perm:scheduling.read");

        return app;
    }

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}
