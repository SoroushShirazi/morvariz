// 2026-11-12: organizational structure API (units/departments/teams/positions).
// Structure is descriptive, never an authorization source: roles remain the only
// permission source. All routes are organization-scoped and server-authoritative.

using DentalLab.Api.Errors;
using DentalLab.Api.Middleware;
using DentalLab.Application.Identity;
using DentalLab.Application.OrgStructure;
using DentalLab.Domain.Common;
using DomainErrors = DentalLab.Domain.Common.Errors;

namespace DentalLab.Api.Endpoints;

public static class OrgStructureEndpoints
{
    public static IEndpointRouteBuilder MapOrgStructure(this IEndpointRouteBuilder app)
    {
        var orgs = app.MapGroup("/api/v1/orgs/{orgId:guid}")
            .WithTags("OrgStructure")
            .RequireAuthorization();

        // -------- units --------

        orgs.MapGet("/org-units", async (
                Guid orgId, OrgStructureService service, HttpContext http,
                CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListUnitsAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListOrgUnits")
            .RequireAuthorization("perm:org.structure.read");

        orgs.MapPost("/org-units", async (
                Guid orgId, OrgUnitInput input, OrgStructureService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.CreateUnitAsync(ctx, input, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("CreateOrgUnit")
            .RequireAuthorization("perm:org.structure.manage");

        orgs.MapPatch("/org-units/{unitId:guid}", async (
                Guid orgId, Guid unitId, OrgUnitInput input, OrgStructureService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.UpdateUnitAsync(ctx, unitId, input, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("UpdateOrgUnit")
            .RequireAuthorization("perm:org.structure.manage");

        orgs.MapPost("/org-units/{unitId:guid}/members", async (
                Guid orgId, Guid unitId, OrgUnitMemberInput input, OrgStructureService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.AddMemberAsync(ctx, unitId, input, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("AddOrgUnitMember")
            .RequireAuthorization("perm:org.structure.manage");

        orgs.MapDelete("/org-units/{unitId:guid}/members/{membershipId:guid}", async (
                Guid orgId, Guid unitId, Guid membershipId, OrgStructureService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.RemoveMemberAsync(ctx, unitId, membershipId, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("RemoveOrgUnitMember")
            .RequireAuthorization("perm:org.structure.manage");

        // -------- positions --------

        orgs.MapGet("/job-positions", async (
                Guid orgId, OrgStructureService service, HttpContext http,
                CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListPositionsAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListJobPositions")
            .RequireAuthorization("perm:org.structure.read");

        orgs.MapPost("/job-positions", async (
                Guid orgId, JobPositionInput input, OrgStructureService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.CreatePositionAsync(ctx, input, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("CreateJobPosition")
            .RequireAuthorization("perm:org.structure.manage");

        orgs.MapPatch("/job-positions/{positionId:guid}", async (
                Guid orgId, Guid positionId, JobPositionInput input, OrgStructureService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.UpdatePositionAsync(ctx, positionId, input, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("UpdateJobPosition")
            .RequireAuthorization("perm:org.structure.manage");

        // -------- membership positions --------

        orgs.MapGet("/members/{membershipId:guid}/positions", async (
                Guid orgId, Guid membershipId, OrgStructureService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListMembershipPositionsAsync(ctx, membershipId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListMembershipPositions")
            .RequireAuthorization("perm:org.structure.read");

        orgs.MapPost("/members/{membershipId:guid}/positions", async (
                Guid orgId, Guid membershipId, MembershipPositionInput input, OrgStructureService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.AssignPositionAsync(ctx, membershipId, input, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("AssignMembershipPosition")
            .RequireAuthorization("perm:org.structure.manage");

        orgs.MapDelete("/members/positions/{membershipPositionId:guid}", async (
                Guid orgId, Guid membershipPositionId, OrgStructureService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.EndPositionAsync(ctx, membershipPositionId, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("EndMembershipPosition")
            .RequireAuthorization("perm:org.structure.manage");

        return app;
    }

    private static Application.Identity.MembershipContext? Ctx(HttpContext http) =>
        MembershipAccess.GetContext(http);

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}
