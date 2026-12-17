// Clinic portal role presets (Feature 01 — Clinic Portal).
// These are built-in organization roles whose permission sets stay inside the
// portal ceiling. They are materialized as ordinary OrgRole rows so invitations,
// role assignment and role editing keep using the single authorization truth.

namespace DentalLab.Application.Identity;

public sealed record PortalRolePreset(string Key, string Name, IReadOnlySet<string> Permissions);

public static class PortalRolePresets
{
    public const string ClinicOwnerName = "Clinic Owner";
    public const string ClinicAdminName = "Clinic Administrator";
    public const string ClinicCoordinatorName = "Clinic Coordinator";
    public const string ClinicBillingName = "Clinic Billing";
    public const string ClinicReadOnlyName = "Clinic Read-only";

    public const string OwnerKey = "clinic-owner";
    public const string AdminKey = "clinic-admin";
    public const string DentistKey = "dentist";
    public const string CoordinatorKey = "clinic-coordinator";
    public const string BillingKey = "clinic-billing";
    public const string ReadOnlyKey = "clinic-read-only";

    private static HashSet<string> Set(params string[] permissions) => new(permissions, StringComparer.Ordinal);

    public static readonly PortalRolePreset ClinicOwner = new(
        OwnerKey, ClinicOwnerName,
        Set(
            "portal.read", "portal.orders.create", "portal.files.upload", "portal.revision.request",
            "portal.communicate", "portal.approve", "portal.profile.manage", "portal.users.manage",
            "portal.invoices.read", "portal.payments.read"));

    public static readonly PortalRolePreset ClinicAdmin = new(
        AdminKey, ClinicAdminName,
        Set(
            "portal.read", "portal.orders.create", "portal.files.upload", "portal.revision.request",
            "portal.communicate", "portal.profile.manage", "portal.users.manage",
            "portal.invoices.read", "portal.payments.read"));

    public static readonly PortalRolePreset Dentist = new(
        DentistKey, OrganizationService.DentistRoleName,
        Set(
            "portal.read", "portal.orders.create", "portal.files.upload", "portal.revision.request",
            "portal.communicate", "portal.approve"));

    public static readonly PortalRolePreset ClinicCoordinator = new(
        CoordinatorKey, ClinicCoordinatorName,
        Set(
            "portal.read", "portal.orders.create", "portal.files.upload", "portal.revision.request",
            "portal.communicate"));

    public static readonly PortalRolePreset ClinicBilling = new(
        BillingKey, ClinicBillingName,
        Set("portal.read", "portal.invoices.read", "portal.payments.read"));

    public static readonly PortalRolePreset ClinicReadOnly = new(
        ReadOnlyKey, ClinicReadOnlyName,
        Set("portal.read"));

    public static readonly IReadOnlyList<PortalRolePreset> All =
    [
        ClinicOwner, ClinicAdmin, Dentist, ClinicCoordinator, ClinicBilling, ClinicReadOnly,
    ];

    public static readonly IReadOnlyList<string> BuiltInNames =
        All.Select(p => p.Name).ToArray();

    public static PortalRolePreset? FindByName(string? name) =>
        name is null ? null : All.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.Ordinal));

    public static PortalRolePreset? FindByKey(string? key) =>
        key is null ? null : All.FirstOrDefault(p => string.Equals(p.Key, key, StringComparison.Ordinal));

    public static string? KeyForName(string? name) => FindByName(name)?.Key;
}
