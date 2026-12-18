// Module 04: Case 360 workspace read endpoints (staff + clinic portal).

using DentalLab.Api.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Middleware;
using DentalLab.Application.Cases;
using DentalLab.Application.Identity;
using DentalLab.Domain.Common;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public static class CaseWorkspaceEndpoints
{
    public static IEndpointRouteBuilder MapCaseWorkspace(this IEndpointRouteBuilder app)
    {
        var cases = app.MapGroup("/api/v1/cases").WithTags("CaseWorkspace").RequireAuthorization();
        cases.MapGet("/{id:guid}/workspace", async (
                Guid id, CaseWorkspaceService service, HttpContext http, CancellationToken ct,
                string? lang = null) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetStaffWorkspaceAsync(ctx, id, lang, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error!, http);
            })
            .WithName("GetCaseWorkspace").RequireAuthorization("perm:cases.read");

        cases.MapGet("/{id:guid}/workspace/timeline", async (
                Guid id, CaseWorkspaceService service, HttpContext http, CancellationToken ct,
                string? cursor = null, int? limit = null) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetStaffTimelineAsync(ctx, id, cursor, limit, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error!, http);
            })
            .WithName("GetCaseWorkspaceTimeline").RequireAuthorization("perm:cases.read");

        cases.MapGet("/{id:guid}/workspace/attention", async (
                Guid id, CaseWorkspaceService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetStaffAttentionAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error!, http);
            })
            .WithName("GetCaseWorkspaceAttention").RequireAuthorization("perm:cases.read");

        var portal = app.MapGroup("/api/v1/portal/cases").WithTags("PortalCaseWorkspace").RequireAuthorization();
        portal.MapGet("/{caseId:guid}/workspace", async (
                Guid caseId, CaseWorkspaceService service, HttpContext http, CancellationToken ct,
                string? lang = null) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetPortalWorkspaceAsync(ctx, caseId, lang, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error!, http);
            })
            .WithName("GetPortalCaseWorkspace").RequireAuthorization("perm:portal.read");

        portal.MapGet("/{caseId:guid}/workspace/timeline", async (
                Guid caseId, CaseWorkspaceService service, HttpContext http, CancellationToken ct,
                string? cursor = null, int? limit = null) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetPortalTimelineAsync(ctx, caseId, cursor, limit, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error!, http);
            })
            .WithName("GetPortalCaseWorkspaceTimeline").RequireAuthorization("perm:portal.read");

        portal.MapGet("/{caseId:guid}/workspace/attention", async (
                Guid caseId, CaseWorkspaceService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetPortalAttentionAsync(ctx, caseId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error!, http);
            })
            .WithName("GetPortalCaseWorkspaceAttention").RequireAuthorization("perm:portal.read");

        return app;
    }

    private static MembershipContext? Ctx(HttpContext http) => MembershipAccess.GetContext(http);

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}
