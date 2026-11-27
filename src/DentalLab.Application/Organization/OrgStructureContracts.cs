// Organizational structure contracts. Distinct from roles: units/teams/positions
// describe the org chart; permissions remain role-only.

namespace DentalLab.Application.OrgStructure;

public sealed record OrgMemberInfo(Guid MembershipId, string DisplayName, string? Email);

public sealed record OrgUnitMemberRef(
    Guid MembershipId, string DisplayName, string? Email, bool IsLead, DateTimeOffset JoinedAtUtc);

public sealed record OrgUnitView(
    Guid OrgUnitId, Guid? ParentId, string Name, string Kind, string? Description,
    Guid? ManagerMembershipId, string? ManagerName, int SortOrder, bool IsActive,
    int MemberCount, IReadOnlyList<OrgUnitMemberRef> Members);

public sealed record OrgUnitInput(
    string Name, string Kind = "Department", Guid? ParentId = null,
    Guid? ManagerMembershipId = null, string? Description = null,
    int SortOrder = 0, bool IsActive = true);

public sealed record OrgUnitMemberInput(Guid MembershipId, bool IsLead = false);

public sealed record JobPositionView(
    Guid JobPositionId, string Title, string? Code, string? Description, bool IsActive,
    int AssignedCount);

public sealed record JobPositionInput(
    string Title, string? Code = null, string? Description = null, bool IsActive = true);

public sealed record MembershipPositionView(
    Guid MembershipPositionId, Guid MembershipId, string MemberName,
    Guid JobPositionId, string PositionTitle, Guid? OrgUnitId, string? OrgUnitName,
    bool IsPrimary, DateTimeOffset EffectiveFromUtc, DateTimeOffset? EffectiveToUtc);

public sealed record MembershipPositionInput(
    Guid MembershipId, Guid JobPositionId, Guid? OrgUnitId = null,
    bool IsPrimary = false);
