// M04: organization + branch governance (network-first: org → branches; branches are sub-scopes).
// Suspended orgs keep scoped reads but block writes (REQ-ORG-01) — enforced here, not in UI.

using DentalLab.Application.Audit;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Identity;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Identity;

public sealed class OrganizationService(
    IOrganizationStore orgs,
    IMembershipStore memberships,
    IRoleStore roles,
    IDentistPortalScopeStore portalScopes,
    DentalLab.Application.Saas.SaasQuotaService quotas,
    DentalLab.Application.Saas.SaasEntitlementService entitlements,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    private static readonly string[] AdministratorPermissions =
    [
        "users.read", "users.invite", "users.manage", "users.suspend", "users.export",
        "roles.manage", "organization.manage", "branches.manage", "audit.read",
        "crm.read", "crm.write", "crm.deactivate",
        "catalog.read", "catalog.manage", "catalog.retire",
        "pricing.read", "pricing.manage",
        "knowledge.read", "knowledge.manage", "knowledge.verify", "knowledge.approve",
        "integrations.read", "integrations.manage", "integrations.revoke", "imports.execute",
        "saas.read", "saas.manage",
        "notifications.read",
        // H1/H3: retention and report lifecycle are governance capabilities an
        // administrator owns. `reports.view` travels with `reports.manage` so a
        // manager can actually read what it manages (roles-and-permissions.md:
        // Lab Manager = reports view + export). Both are backfilled for existing
        // orgs by M138; granting them here keeps new orgs consistent.
        "retention.manage", "reports.view", "reports.manage"
    ];

    private static readonly string[] MemberPermissions = ["users.read", "notifications.read"];

    /// <summary>G06-S1: the dentist-portal role. Exactly the portal ceiling —
    /// nothing more. Seeded per org (new orgs at creation, existing orgs lazily
    /// on first clinic-bound invite via <see cref="EnsureDentistRoleAsync"/>).
    /// <see cref="PermissionCatalog.DentistRolePermissions"/> documents the
    /// minimum the portal UI expects; the catalog test keeps the ceiling a
    /// superset so a shrink cannot silently 403 a live clinic action.</summary>
    public const string DentistRoleName = "Dentist";

    /// <summary>B68: staff role names. <see cref="EnsureMemberNotificationAccessAsync"/>
    /// in <c>MembershipService</c> grants the inbox permission to these roles only.</summary>
    public const string AdministratorRoleName = "Administrator";
    public const string MemberRoleName = "Member";

    /// <summary>Seeded roles whose names are load-bearing invariants (backend
    /// lookups and portal guarantees depend on them). They cannot be renamed
    /// or deleted through the roles API. Clinic portal presets are included so
    /// their permission sets cannot be silently repurposed.</summary>
    public static bool IsBuiltInRoleName(string name) =>
        name is AdministratorRoleName or MemberRoleName or DentistRoleName
        || PortalRolePresets.BuiltInNames.Contains(name, StringComparer.Ordinal);

    public async Task<Result<Guid>> CreateAsync(
        Guid userId, string legalName, string timeZone, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(legalName)) return Result<Guid>.Fail(Errors.Validation("Legal name is required."));
        if (await orgs.NameExistsAsync(legalName.Trim(), ct))
            return Result<Guid>.Fail(Errors.Conflict("An organization with this name already exists."));

        var org = new Organization
        {
            LegalName = legalName.Trim(),
            Status = OrgStatus.Active,
            TimeZone = string.IsNullOrWhiteSpace(timeZone) ? "UTC" : timeZone.Trim(),
            CreatedAtUtc = clock.UtcNow
        };
        await orgs.AddAsync(org, ct);

        var owner = new Membership
        {
            UserId = userId, OrgId = org.OrgId, Status = MembershipStatus.Active,
            CreatedAtUtc = clock.UtcNow
        };
        await memberships.AddAsync(owner, ct);
        org.OwnerMembershipId = owner.MembershipId;
        await orgs.UpdateAsync(org, ct);

        var admin = new OrgRole { OrgId = org.OrgId, Name = AdministratorRoleName, CreatedAtUtc = clock.UtcNow };
        var member = new OrgRole { OrgId = org.OrgId, Name = MemberRoleName, CreatedAtUtc = clock.UtcNow };
        await roles.AddAsync(admin, ct);
        await roles.AddAsync(member, ct);
        await roles.SetPermissionsAsync(admin.RoleId, AdministratorPermissions, ct);
        await roles.SetPermissionsAsync(member.RoleId, MemberPermissions, ct);
        await roles.SetMemberRolesAsync(owner.MembershipId, [admin.RoleId], ct);

        // Built-in clinic portal presets: Owner, Administrator, Dentist,
        // Coordinator, Billing, Read-only. Materializing them per org keeps
        // invitations and the portal team screen on the ordinary OrgRole path.
        foreach (var preset in PortalRolePresets.All)
        {
            var role = new OrgRole { OrgId = org.OrgId, Name = preset.Name, CreatedAtUtc = clock.UtcNow };
            await roles.AddAsync(role, ct);
            await roles.SetPermissionsAsync(role.RoleId, preset.Permissions, ct);
        }

        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(org.OrgId, "user", userId.ToString(), "organization.created",
            "organization", org.OrgId.ToString(), "success", detail: org.LegalName, ct: ct);
        return Result<Guid>.Ok(org.OrgId);
    }

    /// <summary>G06-S1: idempotent Dentist-role backfill for orgs created
    /// before the role existed. Called on the clinic-bound invite path; creates
    /// the ceiling-only role when missing, otherwise returns the survivor.
    /// Phase 45: also grants ceiling permissions added after the role was
    /// created (additive only — never removes or grants staff permissions).
    /// A role carrying a non-portal grant is left untouched; the caller's
    /// ceiling check then rejects assigning it to a clinic membership.</summary>
    public async Task<Result<Guid>> EnsureDentistRoleAsync(Guid orgId, CancellationToken ct = default)
    {
        await EnsurePortalRolesAsync(orgId, ct);
        var role = (await roles.ListByOrgAsync(orgId, ct))
            .FirstOrDefault(r => r.Name == DentistRoleName)
            ?? throw new InvalidOperationException("Portal role presets could not be ensured.");
        return Result<Guid>.Ok(role.RoleId);
    }

    /// <summary>Idempotent backfill of the built-in clinic portal presets for
    /// organizations created before Feature 01. A legacy seeded Dentist role
    /// (exactly the old three-permission baseline) is migrated to the expanded
    /// dentist baseline; any customized role is left untouched.</summary>
    public async Task EnsurePortalRolesAsync(Guid orgId, CancellationToken ct = default)
    {
        var existing = await roles.ListByOrgAsync(orgId, ct);
        foreach (var preset in PortalRolePresets.All)
        {
            var role = existing.FirstOrDefault(r => r.Name == preset.Name);
            if (role is null)
            {
                var created = new OrgRole { OrgId = orgId, Name = preset.Name, CreatedAtUtc = clock.UtcNow };
                await roles.AddAsync(created, ct);
                await roles.SetPermissionsAsync(created.RoleId, preset.Permissions, ct);
                existing.Add(created);
                continue;
            }
            if (preset.Name == DentistRoleName)
            {
                var current = new HashSet<string>(await roles.GetPermissionsAsync(role.RoleId, ct), StringComparer.Ordinal);
                if (current.SetEquals(PermissionCatalog.LegacyDentistBaseline))
                {
                    current.UnionWith(PermissionCatalog.DentistRolePermissions);
                    await roles.SetPermissionsAsync(role.RoleId, current, ct);
                }
            }
        }
    }

    public async Task<Result> TransferOwnershipAsync(
        MembershipContext ctx, Guid targetMembershipId, CancellationToken ct = default)
    {
        var org = await orgs.GetAsync(ctx.OrgId, ct);
        if (org is null) return Result.Fail(Errors.NotFound("organization", ctx.OrgId.ToString()));
        // Fresh-row check (never the ambient IsOwner snapshot): only the membership currently
        // recorded as owner may transfer. Stale snapshots cannot resurrect lost ownership.
        if (org.OwnerMembershipId != ctx.MembershipId)
            return Result.Fail(Errors.Forbidden("Only the current owner can transfer ownership."));
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var target = await memberships.GetAsync(targetMembershipId, ct);
        if (target is null || target.OrgId != ctx.OrgId || target.Status != MembershipStatus.Active)
            return Result.Fail(Errors.Validation("Ownership can only transfer to an active member of this organization."));
        // Ownership is a full staff bypass: clinic-scoped portal logins and
        // zero-role invitees must never receive it, and the target must already
        // hold the governance capability the transfer UI promises.
        if (await portalScopes.GetByMembershipAsync(targetMembershipId, ct) is not null)
            return Result.Fail(Errors.Conflict("Ownership cannot transfer to a clinic-scoped portal member."));
        var targetPermissions = await memberships.GetPermissionsAsync(targetMembershipId, ct);
        if (!targetPermissions.Contains("roles.manage", StringComparer.Ordinal))
            return Result.Fail(Errors.Validation("Ownership can only transfer to a member holding roles.manage."));

        org.OwnerMembershipId = target.MembershipId;
        await orgs.UpdateAsync(org, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return Result.Fail(Errors.Conflict("Ownership changed concurrently; refresh and retry.")); }

        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "ownership.transferred",
            "membership", targetMembershipId.ToString(), "success", ct: ct);
        return Result.Ok();
    }

    public async Task<Result<Guid>> CreateBranchAsync(
        MembershipContext ctx, string name, CancellationToken ct = default, string? code = null)
    {
        if (!ctx.Has("branches.manage")) return Result<Guid>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<Guid>.Fail(writable.Error);
        if (string.IsNullOrWhiteSpace(name)) return Result<Guid>.Fail(Errors.Validation("Branch name is required."));
        code = BlankToNull(code);
        if (code is not null)
        {
            if (code.Length > 32 || !System.Text.RegularExpressions.Regex.IsMatch(code, "^[A-Za-z0-9-]{1,32}$"))
                return Result<Guid>.Fail(Errors.Validation("Branch code must be 1-32 characters (letters, digits, dashes)."));
            if (await orgs.BranchCodeExistsAsync(ctx.OrgId, code, null, ct))
                return Result<Guid>.Fail(Errors.Conflict($"Branch code '{code}' already exists."));
        }
        if (await orgs.BranchNameExistsAsync(ctx.OrgId, name.Trim(), ct))
            return Result<Guid>.Fail(Errors.Conflict("A branch with this name already exists."));

        // Feature 45: when the subscription sets an explicit branch limit, the
        // limit governs. When it does not (null = unlimited), branch management
        // requires the enterprise.branches entitlement so a plan without branch
        // rights cannot create unlimited branches.
        var entitled = await entitlements.EvaluateAsync(ctx.OrgId,
            DentalLab.Domain.Saas.SaasFeatureKeys.EnterpriseBranches, ct);
        var probe = await quotas.DecideAsync(ctx.OrgId,
            DentalLab.Application.Saas.SaasQuotaService.MeterBranches, 0, ct);
        if (probe.IsFailure) return Result<Guid>.Fail(probe.Error);
        if (!probe.Value.Allowed)
            return Result<Guid>.Fail(probe.Value.Limit is null
                ? Errors.Forbidden(probe.Value.Reason)
                : Errors.Conflict(probe.Value.Reason));
        if (!entitled.Allowed && probe.Value.Limit is null)
            return Result<Guid>.Fail(Errors.Forbidden(
                "Branch management is not included in the current plan."));

        var branch = new Branch { OrgId = ctx.OrgId, Name = name.Trim(), Code = code, CreatedAtUtc = clock.UtcNow };
        var guarded = await quotas.GuardAsync(ctx.OrgId, DentalLab.Application.Saas.SaasQuotaService.MeterBranches, 1, async () =>
        {
            await orgs.AddBranchAsync(branch, ct);
            await uow.SaveChangesAsync(ct);
            return Result<Guid>.Ok(branch.BranchId);
        }, ct);
        if (guarded.IsFailure) return Result<Guid>.Fail(guarded.Error);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "branch.created",
            "branch", branch.BranchId.ToString(), "success", detail: branch.Name, ct: ct);
        return Result<Guid>.Ok(guarded.Value);
    }

    public async Task<Result> DeactivateBranchAsync(
        MembershipContext ctx, Guid branchId, CancellationToken ct = default)
    {
        if (!ctx.Has("branches.manage")) return Result.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return writable;
        var branch = await orgs.GetBranchAsync(branchId, ct);
        if (branch is null || branch.OrgId != ctx.OrgId) return Result.Fail(Errors.NotFound("branch", branchId.ToString()));

        var members = await memberships.ListByOrgAsync(ctx.OrgId, ct);
        var scoped = members.Where(m => m.BranchId == branchId && m.Status == MembershipStatus.Active).ToList();
        if (scoped.Count > 0)
            return Result.Fail(Errors.Conflict($"Branch has {scoped.Count} active scoped member(s); reassign them first."));

        branch.IsActive = false;
        await orgs.UpdateBranchAsync(branch, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "branch.deactivated",
            "branch", branchId.ToString(), "success", ct: ct);
        return Result.Ok();
    }

    internal async Task<Result> EnsureWritableAsync(Guid orgId, CancellationToken ct)
    {
        var org = await orgs.GetAsync(orgId, ct);
        return org is null
            ? Result.Fail(Errors.NotFound("organization", orgId.ToString()))
            : org.Status != OrgStatus.Active
                ? Result.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."))
                : Result.Ok();
    }

    public async Task<Result<OrgDetails>> GetAsync(MembershipContext ctx, Guid orgId, CancellationToken ct = default)
    {
        if (ctx.OrgId != orgId) return Result<OrgDetails>.Fail(Errors.Forbidden());
        var org = await orgs.GetAsync(orgId, ct);
        if (org is null) return Result<OrgDetails>.Fail(Errors.NotFound("organization", orgId.ToString()));
        return Result<OrgDetails>.Ok(new OrgDetails(org.OrgId, org.LegalName, org.Status.ToString(),
            org.TimeZone, org.OwnerMembershipId));
    }

    public async Task<Result<IReadOnlyList<BranchDetails>>> ListBranchesAsync(
        MembershipContext ctx, Guid orgId, CancellationToken ct = default)
    {
        if (ctx.OrgId != orgId) return Result<IReadOnlyList<BranchDetails>>.Fail(Errors.Forbidden());
        var branches = await orgs.ListBranchesAsync(orgId, ct);
        return Result<IReadOnlyList<BranchDetails>>.Ok(
            branches.Select(ToBranchDetails).ToList());
    }

    private static string? BlankToNull(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();

    private static BranchDetails ToBranchDetails(Branch b) => new(
        b.BranchId, b.Name, b.IsActive, b.Code, b.ContactName, b.Phone, b.Address);

    private static (string? Value, Error? Error) CleanOptional(string? v, int max, string field)
    {
        v = BlankToNull(v);
        return v is not null && v.Length > max
            ? (null, Errors.Validation($"{field} is limited to {max} characters."))
            : (v, null);
    }

    /// <summary>Batch88: updates branch identity/contact fields (no moves, no deletes).</summary>
    public async Task<Result<BranchDetails>> UpdateBranchAsync(
        MembershipContext ctx, Guid branchId, string name, string? code,
        string? contactName, string? phone, string? address, CancellationToken ct = default)
    {
        if (!ctx.Has("branches.manage")) return Result<BranchDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<BranchDetails>.Fail(writable.Error);
        var branch = await orgs.GetBranchAsync(branchId, ct);
        if (branch is null || branch.OrgId != ctx.OrgId)
            return Result<BranchDetails>.Fail(Errors.NotFound("branch", branchId.ToString()));
        name = (name ?? string.Empty).Trim();
        if (name.Length is < 1 or > 200)
            return Result<BranchDetails>.Fail(Errors.Validation("Branch name is required (1-200 characters)."));
        code = BlankToNull(code);
        if (code is not null)
        {
            if (code.Length > 32 || !System.Text.RegularExpressions.Regex.IsMatch(code, "^[A-Za-z0-9-]{1,32}$"))
                return Result<BranchDetails>.Fail(Errors.Validation("Branch code must be 1-32 characters (letters, digits, dashes)."));
            if (await orgs.BranchCodeExistsAsync(ctx.OrgId, code, branchId, ct))
                return Result<BranchDetails>.Fail(Errors.Conflict($"Branch code '{code}' already exists."));
        }
        var contact = CleanOptional(contactName, 200, "Contact name");
        if (contact.Error is not null) return Result<BranchDetails>.Fail(contact.Error);
        var phoneClean = CleanOptional(phone, 50, "Phone");
        if (phoneClean.Error is not null) return Result<BranchDetails>.Fail(phoneClean.Error);
        var addressClean = CleanOptional(address, 500, "Address");
        if (addressClean.Error is not null) return Result<BranchDetails>.Fail(addressClean.Error);
        if (!string.Equals(branch.Name, name, StringComparison.Ordinal)
            && await orgs.BranchNameExistsAsync(ctx.OrgId, name, ct))
            return Result<BranchDetails>.Fail(Errors.Conflict("A branch with this name already exists."));
        branch.Name = name;
        branch.Code = code;
        branch.ContactName = contact.Value;
        branch.Phone = phoneClean.Value;
        branch.Address = addressClean.Value;
        await orgs.UpdateBranchAsync(branch, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<BranchDetails>.Fail(Errors.Conflict("Branch changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "branch.updated",
            "branch", branch.BranchId.ToString(), "success", detail: name, ct: ct);
        return Result<BranchDetails>.Ok(ToBranchDetails(branch));
    }

    /// <summary>Batch88: symmetric reactivate (deactivation stays blocked by assigned members).</summary>
    public async Task<Result<BranchDetails>> ReactivateBranchAsync(
        MembershipContext ctx, Guid branchId, CancellationToken ct = default)
    {
        if (!ctx.Has("branches.manage")) return Result<BranchDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<BranchDetails>.Fail(writable.Error);
        var branch = await orgs.GetBranchAsync(branchId, ct);
        if (branch is null || branch.OrgId != ctx.OrgId)
            return Result<BranchDetails>.Fail(Errors.NotFound("branch", branchId.ToString()));
        if (branch.IsActive)
            return Result<BranchDetails>.Fail(Errors.Conflict("The branch is already active."));
        branch.IsActive = true;
        await orgs.UpdateBranchAsync(branch, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<BranchDetails>.Fail(Errors.Conflict("Branch changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "branch.reactivated",
            "branch", branchId.ToString(), "success", ct: ct);
        return Result<BranchDetails>.Ok(ToBranchDetails(branch));
    }
}
