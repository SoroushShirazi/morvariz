// Phase 34: unified production execution readiness and workbench API.
// Read-only orchestration: every response identifies the source domain and
// record. No route posts inventory, equipment, quality or schedule changes.

using DentalLab.Api.Authorization;
using DentalLab.Api.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Middleware;
using DentalLab.Application.Identity;
using DentalLab.Application.ProductionExecution;
using DentalLab.Domain.Common;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public static class ProductionExecutionEndpoints
{
    public static IEndpointRouteBuilder MapProductionExecution(this IEndpointRouteBuilder app)
    {
        var orgs = app.MapGroup("/api/v1/orgs/{orgId:guid}/execution-center")
            .WithTags("Production Execution").RequireAuthorization();

        orgs.MapGet("/overview", async (Guid orgId, ProductionExecutionService service,
            HttpContext http, CancellationToken ct) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetOverviewAsync(ctx, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetProductionExecutionOverview")
            .RequireAuthorization("perm:tasks.read");

        orgs.MapGet("/queue", async (Guid orgId, ProductionExecutionService service,
            HttpContext http, string? scope = null, string? status = null, int page = 1,
            int pageSize = 25, CancellationToken ct = default) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetQueueAsync(ctx, scope, status, page, pageSize, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetProductionExecutionQueue")
            .RequireAuthorization("perm:tasks.read");

        orgs.MapGet("/readiness/tasks/{taskId:guid}", async (Guid orgId, Guid taskId,
            ProductionExecutionService service, HttpContext http, string? stage = null,
            CancellationToken ct = default) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            if (!IsStage(stage)) return Fail(DomainErrors.Validation("Stage must be Preparation or Execution."), http);
            var outcome = await service.GetTaskReadinessAsync(ctx, taskId, stage, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetProductionTaskReadiness")
            .RequireAuthorization("perm:tasks.read");

        orgs.MapPost("/readiness/tasks/{taskId:guid}/revalidate", async (Guid orgId, Guid taskId,
            ProductionExecutionService service, HttpContext http, string? stage = null,
            CancellationToken ct = default) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            if (!IsStage(stage)) return Fail(DomainErrors.Validation("Stage must be Preparation or Execution."), http);
            var outcome = await service.GetTaskReadinessAsync(ctx, taskId, stage, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("RevalidateProductionTaskReadiness")
            .RequireAuthorization("perm:tasks.read");

        orgs.MapGet("/workspace/tasks/{taskId:guid}", async (Guid orgId, Guid taskId,
            ProductionExecutionService service, HttpContext http, string? stage = null,
            CancellationToken ct = default) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            if (!IsStage(stage)) return Fail(DomainErrors.Validation("Stage must be Preparation or Execution."), http);
            var outcome = await service.GetWorkspaceAsync(ctx, taskId, stage, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetProductionExecutionWorkspace")
            .RequireAuthorization("perm:tasks.read");

        orgs.MapGet("/exceptions", async (Guid orgId, ProductionExecutionService service,
            HttpContext http, int limit = 50, CancellationToken ct = default) =>
        {
            var ctx = Ctx(http);
            if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
            var outcome = await service.GetExceptionsAsync(ctx, limit, ct);
            return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
        }).WithName("GetProductionExecutionExceptions")
            .RequireAuthorization("perm:tasks.read");

        return app;
    }

    private static bool IsStage(string? stage) => string.IsNullOrWhiteSpace(stage)
        || string.Equals(stage, ExecutionReadinessStage.Preparation, StringComparison.OrdinalIgnoreCase)
        || string.Equals(stage, ExecutionReadinessStage.Execution, StringComparison.OrdinalIgnoreCase);

    private static MembershipContext? Ctx(HttpContext http) => MembershipAccess.GetContext(http);

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}
