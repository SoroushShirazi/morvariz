// M04: shared read models for governance screens (service-owned shapes, not HTTP contracts).

namespace DentalLab.Application.Identity;

public sealed record OrgDetails(Guid OrgId, string LegalName, string Status, string TimeZone, Guid OwnerMembershipId);
public sealed record BranchDetails(Guid BranchId, string Name, bool IsActive,
    string? Code = null, string? ContactName = null, string? Phone = null, string? Address = null);
public sealed record MemberDetails(
    Guid MembershipId, Guid UserId, string UserName, string Email, string Status,
    Guid? BranchId, IReadOnlyList<string> Roles);
public sealed record RoleDetails(Guid RoleId, string Name, IReadOnlyList<string> Permissions, int MemberCount = 0);
public sealed record InvitationDetails(
    Guid InvitationId, string Email, string State, DateTimeOffset ExpiresAtUtc, DateTimeOffset CreatedAtUtc,
    Guid? ClinicId = null);

// Effective-permissions attribution: WHICH role grants each permission, plus
// whether ownership alone grants it (owner bypass in MembershipContext.Has).
// Read-only explanation of the server's actual resolution logic —
// union of the member's role grants, or the full catalog for the owner.
public sealed record EffectivePermissionGrant(Guid RoleId, string RoleName);
public sealed record EffectivePermissionEntry(
    string Permission, IReadOnlyList<EffectivePermissionGrant> GrantedBy, bool ViaOwner);
public sealed record EffectivePermissionsDetails(
    Guid MembershipId, bool IsOwner, IReadOnlyList<EffectivePermissionEntry> Permissions);
