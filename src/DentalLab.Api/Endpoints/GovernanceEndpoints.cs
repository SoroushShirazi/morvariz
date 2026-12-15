// M04: organization governance endpoints. Every route is authenticated; mutations additionally
// require catalog permissions (perm:* policies) AND service-level actor checks (defense in depth).
// Path orgIds that disagree with the caller's membership org are rejected before touching services.

using System.Security.Claims;
using DentalLab.Api.Authorization;
using DentalLab.Api.Errors;
using DentalLab.Api.RateLimiting;
using DomainErrors = DentalLab.Domain.Common.Errors;
using DentalLab.Api.Identity;
using DentalLab.Api.Middleware;
using DentalLab.Api.Query;
using DentalLab.Application.Audit;
using DentalLab.Application.Identity;
using DentalLab.Domain.Common;

namespace DentalLab.Api.Endpoints;

public static class GovernanceEndpoints
{
    public static IEndpointRouteBuilder MapGovernance(this IEndpointRouteBuilder app)
    {
        var orgs = app.MapGroup("/api/v1/orgs").WithTags("Organizations").RequireAuthorization();

        orgs.MapPost("/", async (
                CreateOrganizationRequest dto, OrganizationService service, HttpContext http, CancellationToken ct) =>
            {
                var userId = Sub(http);
                if (userId is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.CreateAsync(userId.Value, dto.LegalName, dto.TimeZone, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/orgs/{outcome.Value}", new { orgId = outcome.Value })
                    : Fail(outcome.Error, http);
            })
            .WithName("CreateOrganization")
            .AllowMemberless()
            .AddEndpointFilter<ValidationFilter<CreateOrganizationRequest>>();

        orgs.MapGet("/{orgId:guid}", async (
                Guid orgId, OrganizationService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.GetAsync(ctx, orgId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetOrganization");

        orgs.MapPost("/{orgId:guid}/branches", async (
                Guid orgId, CreateBranchRequest dto, OrganizationService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.CreateBranchAsync(ctx, dto.Name, ct, dto.Code);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/orgs/{orgId}/branches/{outcome.Value}", new { branchId = outcome.Value })
                    : Fail(outcome.Error, http);
            })
            .WithName("CreateBranch").RequireAuthorization("perm:branches.manage")
            .AddEndpointFilter<ValidationFilter<CreateBranchRequest>>();

        orgs.MapGet("/{orgId:guid}/branches", async (
                Guid orgId, OrganizationService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListBranchesAsync(ctx, orgId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListBranches");

        orgs.MapPatch("/{orgId:guid}/branches/{branchId:guid}/deactivate", async (
                Guid orgId, Guid branchId, OrganizationService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.DeactivateBranchAsync(ctx, branchId, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("DeactivateBranch").RequireAuthorization("perm:branches.manage");

        orgs.MapPatch("/{orgId:guid}/branches/{branchId:guid}/reactivate", async (
                Guid orgId, Guid branchId, OrganizationService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ReactivateBranchAsync(ctx, branchId, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ReactivateBranch").RequireAuthorization("perm:branches.manage");

        orgs.MapPut("/{orgId:guid}/branches/{branchId:guid}", async (
                Guid orgId, Guid branchId, UpdateBranchRequest dto, OrganizationService service,
                HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.UpdateBranchAsync(ctx, branchId, dto.Name, dto.Code,
                    dto.ContactName, dto.Phone, dto.Address, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("UpdateBranch").RequireAuthorization("perm:branches.manage")
            .AddEndpointFilter<ValidationFilter<UpdateBranchRequest>>();

        orgs.MapPost("/{orgId:guid}/transfer-ownership", async (
                Guid orgId, TransferOwnershipRequest dto, OrganizationService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.TransferOwnershipAsync(ctx, dto.TargetMembershipId, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("TransferOwnership").RequireAuthorization("perm:ownership.transfer")
            .AddEndpointFilter<ValidationFilter<TransferOwnershipRequest>>();

        orgs.MapGet("/{orgId:guid}/members", async (
                Guid orgId, MembershipService service, HttpContext http,
                string? q = null, string? status = null, CancellationToken ct = default) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListMembersAsync(ctx, q, status, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListMembers").RequireAuthorization("perm:users.read");

        orgs.MapPost("/{orgId:guid}/invitations", async (
                Guid orgId, InviteRequest dto, MembershipService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.InviteAsync(ctx, dto.Email, dto.RoleIds, dto.ClinicId, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/invitations/{outcome.Value}", new { invitationId = outcome.Value })
                    : Fail(outcome.Error, http);
            })
            .WithName("InviteMember").RequireAuthorization("perm:users.invite")
            .AddEndpointFilter<ValidationFilter<InviteRequest>>();

        orgs.MapGet("/{orgId:guid}/invitations", async (
                Guid orgId, bool? includeAll, MembershipService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListInvitationsAsync(ctx, includeAll == true, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListInvitations").RequireAuthorization("perm:users.invite");

        orgs.MapGet("/{orgId:guid}/roles", async (
                Guid orgId, RoleService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListRoles").RequireAuthorization("perm:roles.manage");

        orgs.MapPost("/{orgId:guid}/roles", async (
                Guid orgId, RoleUpsertRequest dto, RoleService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.CreateAsync(ctx, dto.Name, [], ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/roles/{outcome.Value}", new { roleId = outcome.Value })
                    : Fail(outcome.Error, http);
            })
            .WithName("CreateRole").RequireAuthorization("perm:roles.manage")
            .AddEndpointFilter<ValidationFilter<RoleUpsertRequest>>();

        orgs.MapGet("/{orgId:guid}/audit", async (
                Guid orgId, string? action, DateTimeOffset? from, DateTimeOffset? to,
                int page, int pageSize, string? actor, string? resourceKind, string? resourceId,
                IAuditReader reader, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                (page, pageSize) = Paged.Of(page, pageSize);
                var query = new AuditQuery(orgId, action, from, to,
                    page, pageSize,
                    actor, resourceKind, resourceId);
                var pageResult = await reader.QueryAsync(orgId, query.Action, query.From, query.To,
                    query.Page, query.PageSize, ct, actor: query.Actor, resourceKind: query.ResourceKind, resourceId: query.ResourceId);
                return Results.Ok(Paged.Of(pageResult.Items, pageResult.Total, page, pageSize));
            })
            .WithName("QueryAudit").RequireAuthorization("perm:audit.read");

        // G45: server-side full-history export (audit.export was defined but unused).
        // Same filters as the list, hard-capped at 2000 rows with explicit
        // truncation headers; streamed as an attachment download (bearer cannot
        // ride a plain <a href>, the UI uses fetch + blob like asset downloads).
        orgs.MapGet("/{orgId:guid}/audit/export", async (
                Guid orgId, string? action, DateTimeOffset? from, DateTimeOffset? to,
                string? actor, string? resourceKind, string? resourceId,
                AuditExportService exporter, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await exporter.ExportAsync(ctx, action, from, to, ct, actor, resourceKind, resourceId);
                if (outcome.IsFailure) return Fail(outcome.Error, http);
                var export = outcome.Value!;
                var slug = new string((string.IsNullOrWhiteSpace(action) ? "all" : action)
                    .Take(40).Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray()).Trim('-');
                if (slug.Length == 0) slug = "all";
                http.Response.Headers["X-Export-Total"] = export.Total.ToString(System.Globalization.CultureInfo.InvariantCulture);
                http.Response.Headers["X-Export-Rows"] = export.RowCount.ToString(System.Globalization.CultureInfo.InvariantCulture);
                http.Response.Headers["X-Export-Truncated"] = export.Truncated ? "true" : "false";
                var bytes = System.Text.Encoding.UTF8.GetBytes(export.Csv);
                return Results.Stream(new MemoryStream(bytes), "text/csv", $"audit-{slug}-full.csv");
            })
            .WithName("ExportAudit").RequireAuthorization("perm:audit.export");

        var members = app.MapGroup("/api/v1/memberships").WithTags("Memberships").RequireAuthorization();

        members.MapPatch("/{id:guid}/suspend", async (
                Guid id, SuspendRequest dto, MembershipService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.SuspendAsync(ctx, id, dto.Reason, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("SuspendMembership").RequireAuthorization("perm:users.manage")
            .AddEndpointFilter<ValidationFilter<SuspendRequest>>();

        members.MapPatch("/{id:guid}/remove", async (
                Guid id, SuspendRequest dto, MembershipService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.RemoveAsync(ctx, id, dto.Reason, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("RemoveMembership").RequireAuthorization("perm:users.manage")
            .AddEndpointFilter<ValidationFilter<SuspendRequest>>();

        members.MapPatch("/{id:guid}/reactivate", async (
                Guid id, MembershipService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ReactivateAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("ReactivateMembership").RequireAuthorization("perm:users.manage");

        members.MapPut("/{id:guid}/roles", async (
                Guid id, SetRolesRequest dto, MembershipService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.SetRolesAsync(ctx, id, dto.RoleIds, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("SetMemberRoles").RequireAuthorization("perm:roles.manage")
            .AddEndpointFilter<ValidationFilter<SetRolesRequest>>();

        members.MapPatch("/{id:guid}/branch", async (
                Guid id, SetBranchRequest dto, MembershipService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.SetBranchAsync(ctx, id, dto.BranchId, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("SetMemberBranch").RequireAuthorization("perm:users.manage");

        // G41: per-member Home shortcuts. Authenticated only (no route perm):
        // the service allows self-service or users.manage, blind 404 otherwise.
        // Data authZ is untouched — this stores display preferences only.
        members.MapGet("/{id:guid}/home", async (
                Guid id, HomeLayoutService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetHomeLayout");

        members.MapPut("/{id:guid}/home", async (
                Guid id, UpdateHomeLayoutRequest dto, HomeLayoutService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.UpdateAsync(ctx, id, dto.ShortcutIds, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("UpdateHomeLayout");

        // G12-S1: skill catalog + member capabilities (users.read to see,
        // users.manage to change; levels are labels, expiry is a fact flag).
        orgs.MapGet("/{orgId:guid}/skills", async (
                Guid orgId, SkillService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListSkillsAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListSkills").RequireAuthorization("perm:users.read");

        orgs.MapPost("/{orgId:guid}/skills", async (
                Guid orgId, CreateSkillRequest dto, SkillService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.CreateSkillAsync(ctx, dto.Name, ct);
                return outcome.IsSuccess ? Results.Created($"/api/v1/skills/{outcome.Value.SkillId}", outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("CreateSkill").RequireAuthorization("perm:users.manage")
            .AddEndpointFilter<ValidationFilter<CreateSkillRequest>>();

        members.MapGet("/{id:guid}/capabilities", async (
                Guid id, SkillService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.CapabilitiesAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetMemberCapabilities").RequireAuthorization("perm:users.read");

        // Effective-permissions attribution (read-only): which roles grant each
        // of the member's permissions, and whether ownership alone grants them.
        // Same users.read gate and blind 404 as the roster — no data leaks.
        app.MapGet("/api/v1/me/permissions", async (
                MembershipService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetOwnPermissionsAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetMyPermissions").RequireAuthorization();

        members.MapGet("/{id:guid}/effective-permissions", async (
                Guid id, MembershipService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GetEffectivePermissionsAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GetMemberEffectivePermissions").RequireAuthorization("perm:users.read");

        members.MapPost("/{id:guid}/skills", async (
                Guid id, GrantSkillRequest dto, SkillService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.GrantSkillAsync(ctx, id, dto.SkillId, dto.Level, ct);
                return outcome.IsSuccess ? Results.Created($"/api/v1/memberships/{id}/skills/{dto.SkillId}", outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("GrantMemberSkill").RequireAuthorization("perm:users.manage")
            .AddEndpointFilter<ValidationFilter<GrantSkillRequest>>();

        members.MapDelete("/{id:guid}/skills/{skillId:guid}", async (
                Guid id, Guid skillId, SkillService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.RevokeSkillAsync(ctx, id, skillId, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("RevokeMemberSkill").RequireAuthorization("perm:users.manage");

        members.MapPost("/{id:guid}/credentials", async (
                Guid id, AddCredentialRequest dto, SkillService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.AddCredentialAsync(ctx, id, dto.Name, dto.ExpiresAt, ct);
                return outcome.IsSuccess ? Results.Created($"/api/v1/credentials/{outcome.Value.CredentialId}", outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("AddMemberCredential").RequireAuthorization("perm:users.manage")
            .AddEndpointFilter<ValidationFilter<AddCredentialRequest>>();

        var credentials = app.MapGroup("/api/v1/credentials").WithTags("Credentials").RequireAuthorization();

        credentials.MapDelete("/{id:guid}", async (
                Guid id, SkillService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.RemoveCredentialAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("RemoveMemberCredential").RequireAuthorization("perm:users.manage");

        // G31: time-off requests with human approval. Creation/listing are
        // authenticated; the service scopes reads (own vs managed) and gates
        // every transition (self + users.manage, never self-approval).
        // Approve/reject also carry a route-level users.manage policy. Submit/cancel
        // stay authenticated-only (self-scoped): the route knows only the request id,
        // so "self or users.manage" is enforced by LeaveService.OwnOrManagedAsync.
        orgs.MapPost("/{orgId:guid}/leave-requests", async (
                Guid orgId, CreateLeaveRequest dto, LeaveService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.CreateAsync(ctx, dto.Kind, dto.FromDate, dto.ToDate, dto.Reason, ct);
                return outcome.IsSuccess ? Results.Created($"/api/v1/leave-requests/{outcome.Value.RequestId}", outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("CreateLeaveRequest")
            .AddEndpointFilter<ValidationFilter<CreateLeaveRequest>>();

        orgs.MapGet("/{orgId:guid}/leave-requests", async (
                Guid orgId, LeaveService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null || ctx.OrgId != orgId) return Fail(DomainErrors.Forbidden(), http);
                var outcome = await service.ListAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListLeaveRequests");

        var leaves = app.MapGroup("/api/v1/leave-requests").WithTags("Leave").RequireAuthorization();

        // Self-scoped: the requester (or users.manage) may submit; no route perm.
        leaves.MapPost("/{id:guid}/submit", async (
                Guid id, LeaveService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.SubmitAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("SubmitLeaveRequest");

        leaves.MapPost("/{id:guid}/approve", async (
                Guid id, ReviewLeaveRequest dto, LeaveService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ApproveAsync(ctx, id, dto.Note, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ApproveLeaveRequest").RequireAuthorization("perm:users.manage")
            .AddEndpointFilter<ValidationFilter<ReviewLeaveRequest>>();

        leaves.MapPost("/{id:guid}/reject", async (
                Guid id, ReviewLeaveRequest dto, LeaveService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.RejectAsync(ctx, id, dto.Note ?? string.Empty, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("RejectLeaveRequest").RequireAuthorization("perm:users.manage")
            .AddEndpointFilter<ValidationFilter<ReviewLeaveRequest>>();

        // Self-scoped: the requester (or users.manage) may cancel; no route perm.
        leaves.MapPost("/{id:guid}/cancel", async (
                Guid id, LeaveService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.CancelAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("CancelLeaveRequest");

        var roles = app.MapGroup("/api/v1/roles").WithTags("Roles").RequireAuthorization("perm:roles.manage");

        roles.MapPut("/{id:guid}", async (
                Guid id, RoleUpsertRequest dto, RoleService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.RenameAsync(ctx, id, dto.Name, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("RenameRole")
            .AddEndpointFilter<ValidationFilter<RoleUpsertRequest>>();

        roles.MapDelete("/{id:guid}", async (
                Guid id, RoleService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.DeleteAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("DeleteRole");

        roles.MapPut("/{id:guid}/permissions", async (
                Guid id, SetPermissionsRequest dto, RoleService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.SetPermissionsAsync(ctx, id, dto.Permissions, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("SetRolePermissions")
            .AddEndpointFilter<ValidationFilter<SetPermissionsRequest>>();

        roles.MapGet("/permissions", async (
                RoleService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.ListPermissionsAsync(ctx, ct);
                return outcome.IsSuccess ? Results.Ok(outcome.Value) : Fail(outcome.Error, http);
            })
            .WithName("ListPermissions");

        var invitations = app.MapGroup("/api/v1/invitations").WithTags("Invitations");

        invitations.MapPost("/accept", async (
                AcceptInviteRequest dto, MembershipService service, HttpContext http, CancellationToken ct) =>
            {
                var outcome = await service.AcceptAsync(dto.Token, dto.UserName, dto.Password, ct);
                return outcome.IsSuccess
                    ? Results.Created($"/api/v1/memberships/{outcome.Value}", new { membershipId = outcome.Value })
                    : Fail(outcome.Error, http);
            })
            .WithName("AcceptInvitation")
            .AddEndpointFilter<ValidationFilter<AcceptInviteRequest>>()
            .RequireRateLimiting(RateLimitPolicies.Register);

        invitations.MapPost("/{id:guid}/revoke", async (
                Guid id, MembershipService service, HttpContext http, CancellationToken ct) =>
            {
                var ctx = Ctx(http);
                if (ctx is null) return Fail(DomainErrors.AuthenticationFailed(), http);
                var outcome = await service.RevokeAsync(ctx, id, ct);
                return outcome.IsSuccess ? Results.Ok() : Fail(outcome.Error, http);
            })
            .WithName("RevokeInvitation").RequireAuthorization("perm:users.invite");

        return app;
    }

    private static MembershipContext? Ctx(HttpContext http) => MembershipAccess.GetContext(http);

    private static Guid? Sub(HttpContext http)
    {
        var sub = http.User.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? http.User.FindFirst("sub")?.Value;
        return Guid.TryParse(sub, out var id) ? id : null;
    }

    private static IResult Fail(Error error, HttpContext http) =>
        ProblemFactory.ToResult(error, CorrelationIdMiddleware.GetCorrelationId(http), http);
}
