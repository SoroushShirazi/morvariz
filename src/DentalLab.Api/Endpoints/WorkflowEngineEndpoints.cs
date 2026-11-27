// 2026-11-12: configurable workflow engine API — authoring + runtime.
// All routes are organization-scoped and server-authoritative; foreign org ids are
// rejected at the boundary before any service call.

using DentalLab.Api.Errors;
using DentalLab.Api.Middleware;
using DentalLab.Application.Identity;
using DentalLab.Application.Workflows.Engine;
using DentalLab.Domain.Common;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public static class WorkflowEngineEndpoints
{
    public static IEndpointRouteBuilder MapWorkflowEngine(this IEndpointRouteBuilder app)
    {
        var orgs = app.MapGroup("/api/v1/orgs/{orgId:guid}")
            .WithTags("Workflow")
            .RequireAuthorization();

        // -------- authoring --------

        orgs.MapGet("/workflow-definitions", async (
                Guid orgId, WorkflowEngineService service, HttpContext http,
                CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListWorkflowDefinitions")
            .RequireAuthorization("perm:workflow.read");

        orgs.MapPost("/workflow-definitions", async (
                Guid orgId, WorkflowDefinitionInput input, WorkflowEngineService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.CreateAsync(ctx, input, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("CreateWorkflowDefinition")
            .RequireAuthorization("perm:workflow.manage");

        orgs.MapGet("/workflow-definitions/{definitionId:guid}", async (
                Guid orgId, Guid definitionId, WorkflowEngineService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.GetAsync(ctx, definitionId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetWorkflowDefinition")
            .RequireAuthorization("perm:workflow.read");

        orgs.MapPatch("/workflow-definitions/{definitionId:guid}/draft", async (
                Guid orgId, Guid definitionId, WorkflowDraftInput input, WorkflowEngineService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.UpdateDraftAsync(ctx, definitionId, input, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("UpdateWorkflowDraft")
            .RequireAuthorization("perm:workflow.manage");

        orgs.MapPost("/workflow-definitions/{definitionId:guid}/validate", async (
                Guid orgId, Guid definitionId, WorkflowEngineService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ValidateAsync(ctx, definitionId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ValidateWorkflowDefinition")
            .RequireAuthorization("perm:workflow.read");

        orgs.MapPost("/workflow-definitions/{definitionId:guid}/publish", async (
                Guid orgId, Guid definitionId, string? changeSummary, WorkflowEngineService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.PublishAsync(ctx, definitionId, changeSummary, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("PublishWorkflowDefinition")
            .RequireAuthorization("perm:workflow.publish");

        // -------- runtime --------

        orgs.MapPost("/cases/{caseId:guid}/workflow-instances", async (
                Guid orgId, Guid caseId, StartWorkflowInput input, WorkflowEngineService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.StartAsync(ctx, caseId, input, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("StartWorkflowInstance")
            .RequireAuthorization("perm:workflow.execute");

        orgs.MapGet("/workflow-instances", async (
                Guid orgId, WorkflowEngineService service, HttpContext http,
                Guid? caseId = null, string? status = null,
                int page = 1, int pageSize = 50, CancellationToken ct = default) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListInstancesAsync(ctx, caseId, status, page, pageSize, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListWorkflowInstances")
            .RequireAuthorization("perm:workflow.read");

        orgs.MapGet("/workflow-instances/{instanceId:guid}", async (
                Guid orgId, Guid instanceId, WorkflowEngineService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.GetInstanceAsync(ctx, instanceId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetWorkflowInstance")
            .RequireAuthorization("perm:workflow.read");

        orgs.MapPost("/workflow-instances/{instanceId:guid}/pause", async (
                Guid orgId, Guid instanceId, WorkflowEngineService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.PauseInstanceAsync(ctx, instanceId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("PauseWorkflowInstance")
            .RequireAuthorization("perm:workflow.execute");

        orgs.MapPost("/workflow-instances/{instanceId:guid}/resume", async (
                Guid orgId, Guid instanceId, WorkflowEngineService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ResumeInstanceAsync(ctx, instanceId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ResumeWorkflowInstance")
            .RequireAuthorization("perm:workflow.execute");

        orgs.MapPost("/workflow-instances/{instanceId:guid}/cancel", async (
                Guid orgId, Guid instanceId, string? reason, WorkflowEngineService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.CancelInstanceAsync(ctx, instanceId, reason, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("CancelWorkflowInstance")
            .RequireAuthorization("perm:workflow.manage");

        // -------- task actions --------

        orgs.MapPost("/workflow-tasks/{taskId:guid}/start", async (
                Guid orgId, Guid taskId, WorkflowEngineService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.StartTaskAsync(ctx, taskId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("StartWorkflowTask")
            .RequireAuthorization("perm:workflow.execute");

        orgs.MapPost("/workflow-tasks/{taskId:guid}/complete", async (
                Guid orgId, Guid taskId, WorkflowTaskActionInput? input, WorkflowEngineService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.CompleteTaskAsync(ctx, taskId, input ?? new(), ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("CompleteWorkflowTask")
            .RequireAuthorization("perm:workflow.execute");

        orgs.MapPost("/workflow-tasks/{taskId:guid}/approve", async (
                Guid orgId, Guid taskId, WorkflowTaskActionInput? input, WorkflowEngineService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ApproveTaskAsync(ctx, taskId, input ?? new(), ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ApproveWorkflowTask")
            .RequireAuthorization("perm:workflow.execute");

        orgs.MapPost("/workflow-tasks/{taskId:guid}/reject", async (
                Guid orgId, Guid taskId, WorkflowRejectInput input, WorkflowEngineService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.RejectTaskAsync(ctx, taskId, input, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("RejectWorkflowTask")
            .RequireAuthorization("perm:workflow.execute");

        orgs.MapPost("/workflow-tasks/{taskId:guid}/return", async (
                Guid orgId, Guid taskId, WorkflowReturnInput input, WorkflowEngineService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ReturnTaskAsync(ctx, taskId, input, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ReturnWorkflowTask")
            .RequireAuthorization("perm:workflow.execute");

        orgs.MapPost("/workflow-tasks/{taskId:guid}/pause", async (
                Guid orgId, Guid taskId, string? reason, WorkflowEngineService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.PauseTaskAsync(ctx, taskId, reason, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("PauseWorkflowTask")
            .RequireAuthorization("perm:workflow.execute");

        orgs.MapPost("/workflow-tasks/{taskId:guid}/resume", async (
                Guid orgId, Guid taskId, WorkflowEngineService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ResumeTaskAsync(ctx, taskId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ResumeWorkflowTask")
            .RequireAuthorization("perm:workflow.execute");

        orgs.MapPost("/workflow-tasks/{taskId:guid}/assign", async (
                Guid orgId, Guid taskId, WorkflowAssignInput input, WorkflowEngineService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.AssignTaskAsync(ctx, taskId, input, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("AssignWorkflowTask")
            .RequireAuthorization("perm:workflow.assign");

        // -------- my / team tasks --------

        orgs.MapGet("/workflow-tasks", async (
                Guid orgId, WorkflowEngineService service, HttpContext http,
                string bucket = "my", int page = 1, int pageSize = 50,
                CancellationToken ct = default) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListTasksAsync(ctx, bucket, page, pageSize, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListWorkflowTasks")
            .RequireAuthorization("perm:tasks.read");

        return app;
    }

    private static Application.Identity.MembershipContext? Ctx(HttpContext http) =>
        MembershipAccess.GetContext(http);

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}
