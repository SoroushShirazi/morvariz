// M04/G06/Phase 71: permission-catalog invariants. Pure static checks (no I/O).
// The clinic collaboration decision route is gated on portal.approve, so the
// Dentist (clinic-portal) role must keep every portal capability the ceiling
// admits — otherwise the UI offers an action that always answers 403.

using DentalLab.Application.Identity;

namespace DentalLab.UnitTests;

public sealed class PermissionCatalogTests
{
    [Fact]
    public void Portal_ceiling_is_a_superset_of_the_dentist_role()
    {
        var missing = PermissionCatalog.DentistRolePermissions
            .Where(p => !PermissionCatalog.PortalCeiling.Contains(p))
            .OrderBy(p => p, StringComparer.Ordinal)
            .ToList();

        Assert.True(missing.Count == 0,
            "Dentist role permissions missing from the portal ceiling: " + string.Join(", ", missing));
    }

    [Fact]
    public void Portal_ceiling_contains_only_known_catalog_permissions()
    {
        Assert.All(PermissionCatalog.PortalCeiling, permission =>
            Assert.True(PermissionCatalog.IsKnown(permission),
                $"Portal ceiling contains an unknown permission: {permission}"));
    }

    [Fact]
    public void Dentist_role_can_decide_collaboration_approvals()
    {
        // POST /portal/cases/{id}/collaboration/approvals is gated on this exact
        // permission; the clinic UI offers the action, so both the ceiling and the
        // role baseline must carry it (the Phase 71 regression this guards).
        Assert.Contains("portal.approve", PermissionCatalog.PortalCeiling);
        Assert.Contains("portal.approve", PermissionCatalog.DentistRolePermissions);
    }

    [Fact]
    public void Portal_ceiling_is_portal_only()
    {
        Assert.All(PermissionCatalog.PortalCeiling, permission =>
            Assert.StartsWith("portal.", permission, StringComparison.Ordinal));
    }

    [Fact]
    public void Dentist_role_never_carries_staff_permissions()
    {
        Assert.All(PermissionCatalog.DentistRolePermissions, permission =>
            Assert.StartsWith("portal.", permission, StringComparison.Ordinal));
    }

    [Fact]
    public void Portal_role_shape_requires_read_and_rejects_staff_grants()
    {
        Assert.True(PermissionCatalog.IsPortalRole(["portal.read"]));
        Assert.True(PermissionCatalog.IsPortalRole(
            ["portal.read", "portal.orders.create", "portal.approve"]));
        Assert.False(PermissionCatalog.IsPortalRole([]));
        Assert.False(PermissionCatalog.IsPortalRole(["portal.orders.create"]));
        Assert.False(PermissionCatalog.IsPortalRole(["portal.read", "cases.read"]));
    }

    [Fact]
    public void Portal_grant_set_requires_approve_implies_read()
    {
        Assert.True(PermissionCatalog.IsValidPortalGrantSet([]));
        Assert.True(PermissionCatalog.IsValidPortalGrantSet(["portal.read"]));
        Assert.True(PermissionCatalog.IsValidPortalGrantSet(
            ["portal.read", "portal.orders.create", "portal.approve"]));
        Assert.False(PermissionCatalog.IsValidPortalGrantSet(["portal.approve"]));
        Assert.False(PermissionCatalog.IsValidPortalGrantSet(
            ["portal.approve", "portal.orders.create"]));
    }
}
