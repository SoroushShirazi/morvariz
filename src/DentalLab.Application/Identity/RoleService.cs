// M04: org-scoped role administration. Unknown permission strings are rejected at grant time
// (PermissionCatalog), so a typo can never become a privilege. Deletes require zero grants.

using DentalLab.Application.Audit;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Identity;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Identity;

public sealed class RoleService(
    IRoleStore roles,
    IMembershipStore memberships,
    IDentistPortalScopeStore scopes,
    IOrganizationStore orgs,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    private async Task<Result> EnsureWritableAsync(Guid orgId, CancellationToken ct)
    {
        var org = await orgs.GetAsync(orgId, ct);
        return org is null
            ? Result.Fail(Errors.NotFound("organization", orgId.ToString()))
            : org.Status != OrgStatus.Active
                ? Result.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."))
                : Result.Ok();
    }

    public async Task<Result<Guid>> CreateAsync(
        MembershipContext ctx, string name, IReadOnlyList<string> permissions, CancellationToken ct = default)
    {
        if (!ctx.Has("roles.manage")) return Result<Guid>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<Guid>.Fail(writable.Error);
        if (string.IsNullOrWhiteSpace(name)) return Result<Guid>.Fail(Errors.Validation("Role name is required."));
        if (await roles.NameExistsAsync(ctx.OrgId, name.Trim(), ct))
            return Result<Guid>.Fail(Errors.Conflict("A role with this name already exists."));
        var unknown = permissions.Where(p => !PermissionCatalog.IsKnown(p)).ToList();
        if (unknown.Count > 0)
            return Result<Guid>.Fail(Errors.Validation("Unknown permissions: " + string.Join(",", unknown)));

        var role = new OrgRole { OrgId = ctx.OrgId, Name = name.Trim(), CreatedAtUtc = clock.UtcNow };
        await roles.AddAsync(role, ct);
        await roles.SetPermissionsAsync(role.RoleId, permissions, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "role.created",
            "role", role.RoleId.ToString(), "success", detail: name.Trim(), ct: ct);
        return Result<Guid>.Ok(role.RoleId);
    }

    public async Task<Result> SetPermissionsAsync(
        MembershipContext ctx, Guid roleId, IReadOnlyList<string> permissions, CancellationToken ct = default)
    {
        if (!ctx.Has("roles.manage")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var role = await roles.GetAsync(roleId, ct);
        if (role is null || role.OrgId != ctx.OrgId) return Result.Fail(Errors.NotFound("role", roleId.ToString()));
        var unknown = permissions.Where(p => !PermissionCatalog.IsKnown(p)).ToList();
        if (unknown.Count > 0)
            return Result.Fail(Errors.Validation("Unknown permissions: " + string.Join(",", unknown)));

        if (!ctx.IsOwner)
        {
            var missing = permissions.Where(p => !ctx.Has(p)).ToList();
            if (missing.Count > 0)
                return Result.Fail(Errors.Forbidden("You cannot grant permissions you do not hold: " + string.Join(",", missing)));
        }

        // G06-S1 ceiling: permissions edited onto a role held by any
        // clinic-scoped membership must stay inside the portal ceiling.
        // Coherence: portal.approve requires portal.read.
        if (!PermissionCatalog.IsValidPortalGrantSet(permissions))
        {
            foreach (var memberId in await roles.ListMembershipIdsByRoleAsync(roleId, ct))
            {
                if (await scopes.GetByMembershipAsync(memberId, ct) is not null)
                    return Result.Fail(Errors.Forbidden("Clinic grants carrying portal.approve must also carry portal.read."));
            }
        }
        if (permissions.Any(p => !PermissionCatalog.PortalCeiling.Contains(p)))
        {
            foreach (var memberId in await roles.ListMembershipIdsByRoleAsync(roleId, ct))
            {
                if (await scopes.GetByMembershipAsync(memberId, ct) is not null)
                    return Result.Fail(Errors.Forbidden("This role is held by clinic-scoped memberships; only portal permissions may be added."));
            }
        }

        await roles.SetPermissionsAsync(roleId, permissions, ct);
        // Permissions changed under live tokens: bump every grantee so outstanding tokens
        // fail the version check on next use (fail-closed); members transparently re-login.
        foreach (var memberId in await roles.ListMembershipIdsByRoleAsync(roleId, ct))
        {
            var member = await memberships.GetAsync(memberId, ct);
            if (member is null) continue;
            member.TokenVersion++;
            await memberships.UpdateAsync(member, ct);
        }
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "role.changed",
            "role", roleId.ToString(), "success", detail: string.Join(",", permissions), ct: ct);
        return Result.Ok();
    }

    public async Task<Result> RenameAsync(
        MembershipContext ctx, Guid roleId, string name, CancellationToken ct = default)
    {
        if (!ctx.Has("roles.manage")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var role = await roles.GetAsync(roleId, ct);
        if (role is null || role.OrgId != ctx.OrgId) return Result.Fail(Errors.NotFound("role", roleId.ToString()));
        if (OrganizationService.IsBuiltInRoleName(role.Name))
            return Result.Fail(Errors.Conflict("Built-in roles cannot be renamed."));
        if (string.IsNullOrWhiteSpace(name)) return Result.Fail(Errors.Validation("Role name is required."));
        if (await roles.NameExistsAsync(ctx.OrgId, name.Trim(), ct) && !string.Equals(role.Name, name.Trim(), StringComparison.Ordinal))
            return Result.Fail(Errors.Conflict("A role with this name already exists."));
        role.Name = name.Trim();
        await roles.UpdateAsync(role, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "role.renamed",
            "role", roleId.ToString(), "success", detail: role.Name, ct: ct);
        return Result.Ok();
    }

    public async Task<Result> DeleteAsync(MembershipContext ctx, Guid roleId, CancellationToken ct = default)    {
        if (!ctx.Has("roles.manage")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var role = await roles.GetAsync(roleId, ct);
        if (role is null || role.OrgId != ctx.OrgId) return Result.Fail(Errors.NotFound("role", roleId.ToString()));
        if (OrganizationService.IsBuiltInRoleName(role.Name))
            return Result.Fail(Errors.Conflict("Built-in roles cannot be deleted."));
        if (await roles.HasGrantsAsync(roleId, ct))
            return Result.Fail(Errors.Conflict("Role is granted to members; reassign them first."));
        await roles.DeleteAsync(role, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "role.deleted",
            "role", roleId.ToString(), "success", detail: role.Name, ct: ct);
        return Result.Ok();
    }

    public async Task<Result<IReadOnlyList<string>>> ListPermissionsAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("roles.manage")) return Result<IReadOnlyList<string>>.Fail(Errors.Forbidden());
        await Task.CompletedTask;
        return Result<IReadOnlyList<string>>.Ok(PermissionCatalog.All.OrderBy(p => p).ToList());
    }

    public async Task<Result<IReadOnlyList<RoleDetails>>> ListAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("roles.manage")) return Result<IReadOnlyList<RoleDetails>>.Fail(Errors.Forbidden());
        await EnsurePortalPresetsAsync(ctx.OrgId, ct);
        var all = await roles.ListByOrgAsync(ctx.OrgId, ct);
        var counts = await roles.CountGrantsByOrgAsync(ctx.OrgId, ct);
        var result = new List<RoleDetails>();
        foreach (var role in all)
            result.Add(new RoleDetails(role.RoleId, role.Name, await roles.GetPermissionsAsync(role.RoleId, ct),
                counts.TryGetValue(role.RoleId, out var n) ? n : 0));
        return Result<IReadOnlyList<RoleDetails>>.Ok(result);
    }

    /// <summary>Feature 01: backfill built-in clinic portal presets the first
    /// time an organization's roles are listed. New organizations are seeded at
    /// creation; this keeps pre-existing organizations on the same role model
    /// without a destructive data migration. Only the exact legacy Dentist
    /// baseline is migrated; customized roles are never widened.</summary>
    private async Task EnsurePortalPresetsAsync(Guid orgId, CancellationToken ct)
    {
        var existing = await roles.ListByOrgAsync(orgId, ct);
        var changed = false;
        foreach (var preset in PortalRolePresets.All)
        {
            var role = existing.FirstOrDefault(r => r.Name == preset.Name);
            if (role is null)
            {
                var created = new OrgRole { OrgId = orgId, Name = preset.Name, CreatedAtUtc = clock.UtcNow };
                await roles.AddAsync(created, ct);
                await roles.SetPermissionsAsync(created.RoleId, preset.Permissions, ct);
                existing.Add(created);
                changed = true;
                continue;
            }
            if (preset.Name == OrganizationService.DentistRoleName)
            {
                var current = new HashSet<string>(await roles.GetPermissionsAsync(role.RoleId, ct), StringComparer.Ordinal);
                if (current.SetEquals(PermissionCatalog.LegacyDentistBaseline))
                {
                    current.UnionWith(PermissionCatalog.DentistRolePermissions);
                    await roles.SetPermissionsAsync(role.RoleId, current, ct);
                    changed = true;
                }
            }
        }
        if (changed) await uow.SaveChangesAsync(ct);
    }
}
