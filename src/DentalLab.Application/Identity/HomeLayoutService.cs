// G41 (fazes 401-410): per-member Home shortcut layouts (REQ-ROLE-HOME).
// Read-only data authZ is NEVER touched here: this persists only which catalog
// shortcuts a member pins on their own Home page. Missing row = role defaults
// (applied client-side); an explicitly emptied row stays empty (IsCustomized).
// Reads/writes are self-service (own membership) or users.manage; foreign or
// unknown memberships are blind 404s. Catalog ids are stable strings (never
// FKs); unknown ids are rejected, never stored.

using DentalLab.Application.Audit;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Identity;

namespace DentalLab.Application.Identity;

public sealed record HomeLayoutDetails(
    Guid MembershipId, IReadOnlyList<string> ShortcutIds, bool IsCustomized,
    DateTimeOffset? UpdatedAtUtc, Guid? ActiveRoleId);

public sealed record MemberRoleRef(Guid RoleId, string Name);

public static class HomeShortcutCatalog
{
    public const int MaxShortcuts = 12;

    public static readonly IReadOnlyList<string> All =
    [
        "cases", "queue", "shipments", "finance", "inventory",
        "procurement", "members", "audit", "catalog", "desk",
    ];

    // First-run defaults by role name (stable defaults, user-overridable).
    public static readonly IReadOnlyList<string> AdministratorDefaults =
        ["queue", "shipments", "finance", "inventory", "procurement", "members"];

    public static readonly IReadOnlyList<string> MemberDefaults =
        ["queue", "cases", "inventory", "desk", "shipments", "catalog"];
}

public sealed class HomeLayoutService(
    IMembershipStore memberships,
    IHomeLayoutStore layouts,
    IRoleStore roles,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock)
{
    public async Task<Result<HomeLayoutDetails>> GetAsync(
        MembershipContext ctx, Guid membershipId, CancellationToken ct = default)
    {
        var gate = await CheckAccessAsync(ctx, membershipId, ct);
        if (gate is not null) return Result<HomeLayoutDetails>.Fail(gate);
        var row = await layouts.GetAsync(membershipId, ct);
        if (row is null)
            return Result<HomeLayoutDetails>.Ok(new HomeLayoutDetails(membershipId, [], false, null, null));
        return Result<HomeLayoutDetails>.Ok(new HomeLayoutDetails(
            membershipId, Parse(row.ShortcutIds), true, row.UpdatedAtUtc, row.ActiveRoleId));
    }

    public async Task<Result<HomeLayoutDetails>> UpdateAsync(
        MembershipContext ctx, Guid membershipId, IReadOnlyList<string>? shortcutIds,
        CancellationToken ct = default)
    {
        var gate = await CheckAccessAsync(ctx, membershipId, ct);
        if (gate is not null) return Result<HomeLayoutDetails>.Fail(gate);
        var member = await memberships.GetAsync(membershipId, ct);
        if (member is null || member.OrgId != ctx.OrgId)
            return Result<HomeLayoutDetails>.Fail(Errors.NotFound("membership", membershipId.ToString()));
        if (member.Status != MembershipStatus.Active)
            return Result<HomeLayoutDetails>.Fail(Errors.Validation("Only active members have a Home layout."));

        var ids = (shortcutIds ?? []).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct().ToList();
        if (ids.Count > HomeShortcutCatalog.MaxShortcuts)
            return Result<HomeLayoutDetails>.Fail(
                Errors.Validation($"At most {HomeShortcutCatalog.MaxShortcuts} shortcuts."));
        var unknown = ids.FirstOrDefault(s => !HomeShortcutCatalog.All.Contains(s));
        if (unknown is not null)
            return Result<HomeLayoutDetails>.Fail(Errors.Validation($"Unknown shortcut '{unknown}'."));

        var json = System.Text.Json.JsonSerializer.Serialize(ids);
        var existing = await layouts.GetAsync(membershipId, ct);
        if (existing is null)
        {
            await layouts.AddAsync(new MemberHomeLayout
            {
                MembershipId = membershipId,
                OrgId = ctx.OrgId,
                ShortcutIds = json,
                UpdatedAtUtc = clock.UtcNow,
            }, ct);
        }
        else
        {
            existing.ShortcutIds = json;
            existing.UpdatedAtUtc = clock.UtcNow;
            await layouts.UpdateAsync(existing, ct);
        }
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "home-layout.updated",
            "membership", membershipId.ToString(), "success", ct: ct);
        return Result<HomeLayoutDetails>.Ok(new HomeLayoutDetails(membershipId, ids, true, clock.UtcNow, existing?.ActiveRoleId));
    }

    public async Task<Result<HomeLayoutDetails>> SetActiveRoleAsync(
        MembershipContext ctx, Guid membershipId, Guid? roleId, CancellationToken ct = default)
    {
        var gate = await CheckAccessAsync(ctx, membershipId, ct);
        if (gate is not null) return Result<HomeLayoutDetails>.Fail(gate);
        var member = await memberships.GetAsync(membershipId, ct);
        if (member is null || member.OrgId != ctx.OrgId)
            return Result<HomeLayoutDetails>.Fail(Errors.NotFound("membership", membershipId.ToString()));
        if (member.Status != MembershipStatus.Active)
            return Result<HomeLayoutDetails>.Fail(Errors.Validation("Only active members have a Home layout."));

        // Active role context is display-only: it never grants or removes a
        // permission. Authorization always comes from the full role set (INV-001).
        // The role must exist in this org AND be held by the member; foreign or
        // unheld roles are blind 404s (same honesty as the rest of this service).
        if (roleId is not null)
        {
            var role = await roles.GetAsync(roleId.Value, ct);
            if (role is null || role.OrgId != ctx.OrgId)
                return Result<HomeLayoutDetails>.Fail(Errors.NotFound("role", roleId.Value.ToString()));
            var held = await roles.GetMemberRoleIdsAsync(membershipId, ct);
            if (!held.Contains(roleId.Value))
                return Result<HomeLayoutDetails>.Fail(Errors.Validation("The role is not assigned to this member."));
        }
        var existing = await layouts.GetAsync(membershipId, ct);
        if (existing is null)
        {
            await layouts.AddAsync(new MemberHomeLayout
            {
                MembershipId = membershipId,
                OrgId = ctx.OrgId,
                ShortcutIds = "[]",
                ActiveRoleId = roleId,
                UpdatedAtUtc = clock.UtcNow,
            }, ct);
        }
        else
        {
            existing.ActiveRoleId = roleId;
            existing.UpdatedAtUtc = clock.UtcNow;
            await layouts.UpdateAsync(existing, ct);
        }
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "home-layout.role-context",
            "membership", membershipId.ToString(), "success", detail: roleId?.ToString(), ct: ct);
        return Result<HomeLayoutDetails>.Ok(new HomeLayoutDetails(
            membershipId, Parse(existing?.ShortcutIds ?? "[]"), true, clock.UtcNow, roleId));
    }

    public async Task<Result<IReadOnlyList<MemberRoleRef>>> ListMemberRolesAsync(
        MembershipContext ctx, Guid membershipId, CancellationToken ct = default)
    {
        var gate = await CheckAccessAsync(ctx, membershipId, ct);
        if (gate is not null) return Result<IReadOnlyList<MemberRoleRef>>.Fail(gate);
        var member = await memberships.GetAsync(membershipId, ct);
        if (member is null || member.OrgId != ctx.OrgId)
            return Result<IReadOnlyList<MemberRoleRef>>.Fail(Errors.NotFound("membership", membershipId.ToString()));
        var held = await roles.GetMemberRoleIdsAsync(membershipId, ct);
        var all = await roles.ListByOrgAsync(ctx.OrgId, ct);
        var result = all.Where(r => held.Contains(r.RoleId))
            .OrderBy(r => r.Name)
            .Select(r => new MemberRoleRef(r.RoleId, r.Name))
            .ToList();
        return Result<IReadOnlyList<MemberRoleRef>>.Ok(result);
    }

    private async Task<Error?> CheckAccessAsync(
        MembershipContext ctx, Guid membershipId, CancellationToken ct)
    {
        if (ctx.MembershipId == membershipId) return null;
        if (ctx.Has("users.manage"))
        {
            var member = await memberships.GetAsync(membershipId, ct);
            if (member is null || member.OrgId != ctx.OrgId)
                return Errors.NotFound("membership", membershipId.ToString());
            return null;
        }
        // Non-managers may only touch their own row; anything else is blind.
        var other = await memberships.GetAsync(membershipId, ct);
        if (other is null || other.OrgId != ctx.OrgId)
            return Errors.NotFound("membership", membershipId.ToString());
        return Errors.Forbidden();
    }

    internal static IReadOnlyList<string> Parse(string json)
    {
        try
        {
            var ids = System.Text.Json.JsonSerializer.Deserialize<List<string>>(json);
            return ids?.Where(HomeShortcutCatalog.All.Contains).Distinct().ToList() ?? [];
        }
        catch (System.Text.Json.JsonException)
        {
            return [];
        }
    }
}
