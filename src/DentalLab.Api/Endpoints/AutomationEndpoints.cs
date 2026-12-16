// Phase 28: Automation Builder API. Every route is organization-scoped and
// server-authoritative; no unpublished version can execute.

using DentalLab.Api.Authorization;
using DentalLab.Api.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Middleware;
using DentalLab.Api.RateLimiting;
using DentalLab.Application.Automation;
using DentalLab.Domain.Common;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public static class AutomationEndpoints
{
    public static IEndpointRouteBuilder MapAutomation(this IEndpointRouteBuilder app)
    {
        var orgs = app.MapGroup("/api/v1/orgs").WithTags("Automation").RequireAuthorization();

        orgs.MapGet("/{orgId:guid}/automation-catalog", (
                Guid orgId, AutomationService service, HttpContext http) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = service.GetCatalog(ctx);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("AutomationCatalog").RequireAuthorization("perm:automation.read");

        orgs.MapGet("/{orgId:guid}/automations", async (
                Guid orgId, AutomationService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListAutomations").RequireAuthorization("perm:automation.read");

        orgs.MapPost("/{orgId:guid}/automations", async (
                Guid orgId, AutomationDefinitionInput dto, AutomationService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.CreateAsync(ctx, dto, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/orgs/{orgId}/automations/{outcome.Value.Definition.AutomationId}", outcome.Value)
                    : Fail(outcome.Error, http);
            })
            .WithName("CreateAutomation").RequireAuthorization("perm:automation.manage")
            .AddEndpointFilter<ValidationFilter<AutomationDefinitionInput>>();

        orgs.MapPost("/{orgId:guid}/automations/ai/draft", (
                Guid orgId, AutomationDraftRequest dto, AutomationService service, HttpContext http) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = service.GenerateDraft(ctx, dto);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GenerateAutomationDraft").RequireAuthorization("perm:automation.manage")
            .RequireRateLimiting(RateLimitPolicies.Expensive);

        orgs.MapGet("/{orgId:guid}/automations/{automationId:guid}", async (
                Guid orgId, Guid automationId, AutomationService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.GetAsync(ctx, automationId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetAutomation").RequireAuthorization("perm:automation.read");

        orgs.MapDelete("/{orgId:guid}/automations/{automationId:guid}", async (
                Guid orgId, Guid automationId, AutomationService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.DeleteAsync(ctx, automationId, ct);
                return outcome.IsSuccess ? Results.NoContent() : Fail(outcome.Error, http);
            })
            .WithName("DeleteAutomation").RequireAuthorization("perm:automation.manage");

        orgs.MapPatch("/{orgId:guid}/automations/{automationId:guid}/draft", async (
                Guid orgId, Guid automationId, AutomationDraftUpdate dto, AutomationService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.UpdateDraftAsync(ctx, automationId, dto, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("UpdateAutomationDraft").RequireAuthorization("perm:automation.manage");

        orgs.MapPost("/{orgId:guid}/automations/{automationId:guid}/validate", async (
                Guid orgId, Guid automationId, AutomationService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ValidateAsync(ctx, automationId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ValidateAutomation").RequireAuthorization("perm:automation.read");

        orgs.MapPost("/{orgId:guid}/automations/{automationId:guid}/simulate", async (
                Guid orgId, Guid automationId, AutomationSimulationRequest dto,
                AutomationService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.SimulateAsync(ctx, automationId, dto, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("SimulateAutomation").RequireAuthorization("perm:automation.read");

        orgs.MapPost("/{orgId:guid}/automations/{automationId:guid}/submit", async (
                Guid orgId, Guid automationId, AutomationService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.SubmitAsync(ctx, automationId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("SubmitAutomation").RequireAuthorization("perm:automation.manage");

        orgs.MapPost("/{orgId:guid}/automations/{automationId:guid}/versions/{versionId:guid}/decision", async (
                Guid orgId, Guid automationId, Guid versionId, AutomationDecisionInput dto,
                AutomationService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.DecideAsync(ctx, automationId, versionId, dto, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("DecideAutomation").RequireAuthorization("perm:automation.approve-gate");

        orgs.MapPost("/{orgId:guid}/automations/{automationId:guid}/versions/{versionId:guid}/publish", async (
                Guid orgId, Guid automationId, Guid versionId, AutomationService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.PublishAsync(ctx, automationId, versionId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("PublishAutomation").RequireAuthorization("perm:automation.manage");

        foreach (var action in new[] { "enable", "pause", "resume", "disable", "retire" })
        {
            orgs.MapPost($"/{{orgId:guid}}/automations/{{automationId:guid}}/{action}", async (
                    Guid orgId, Guid automationId, AutomationService service,
                    HttpContext http, CancellationToken ct) =>
                {
                    var ctx = Ctx(http);
                    if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                    var outcome = await service.SetActivationAsync(ctx, automationId, action, ct);
                    return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
                })
                .WithName($"Automation_{action}")
                .RequireAuthorization(action == "retire" || action == "disable"
                    ? "perm:automation.disable" : "perm:automation.manage");
        }

        orgs.MapPost("/{orgId:guid}/automations/{automationId:guid}/execute", async (
                Guid orgId, Guid automationId, AutomationManualExecutionInput? dto,
                AutomationRuntimeService runtime, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await runtime.ExecuteManualAsync(ctx, automationId,
                    dto ?? new AutomationManualExecutionInput(null, null, null), ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ExecuteAutomation").RequireAuthorization("perm:automation.manage");

        orgs.MapGet("/{orgId:guid}/automations/{automationId:guid}/executions", async (
                Guid orgId, Guid automationId, AutomationRuntimeService runtime,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await runtime.ListExecutionsAsync(ctx, automationId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListAutomationExecutions").RequireAuthorization("perm:automation.read");

        orgs.MapGet("/{orgId:guid}/automation-executions/{executionId:guid}", async (
                Guid orgId, Guid executionId, AutomationRuntimeService runtime,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await runtime.GetExecutionAsync(ctx, executionId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetAutomationExecution").RequireAuthorization("perm:automation.read");

        orgs.MapPost("/{orgId:guid}/automation-executions/{executionId:guid}/retry", async (
                Guid orgId, Guid executionId, AutomationRuntimeService runtime,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await runtime.RetryFailedAsync(ctx, executionId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("RetryAutomationExecution").RequireAuthorization("perm:automation.manage");

        orgs.MapPost("/{orgId:guid}/automation-executions/{executionId:guid}/cancel", async (
                Guid orgId, Guid executionId, AutomationRuntimeService runtime,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await runtime.CancelAsync(ctx, executionId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("CancelAutomationExecution").RequireAuthorization("perm:automation.disable");

        orgs.MapGet("/{orgId:guid}/automations/{automationId:guid}/versions/compare", async (
                Guid orgId, Guid automationId, Guid leftVersionId, Guid rightVersionId,
                AutomationService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.CompareAsync(ctx, automationId, leftVersionId, rightVersionId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("CompareAutomationVersions").RequireAuthorization("perm:automation.read");

        return app;
    }

    private static Application.Identity.MembershipContext? Ctx(HttpContext http) =>
        MembershipAccess.GetContext(http);

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}
