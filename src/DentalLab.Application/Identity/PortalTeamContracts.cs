// Feature 01 — Clinic Portal team management contracts. Only portal-safe
// fields are exposed: members' portal roles, pending invitations for the
// caller's clinic and the assignable portal role list.

namespace DentalLab.Application.Identity;

public sealed record PortalTeamRole(
    Guid RoleId, string Name, string? PresetKey, IReadOnlyList<string> Permissions);

public sealed record PortalTeamMember(
    Guid MembershipId, string UserName, string Email, string Status, bool IsSelf,
    DateTimeOffset JoinedAtUtc, IReadOnlyList<PortalTeamRole> Roles);

public sealed record PortalTeamInvitation(
    Guid InvitationId, string Email, DateTimeOffset ExpiresAtUtc, DateTimeOffset CreatedAtUtc,
    bool IsExpired, IReadOnlyList<PortalTeamRole> Roles);

public sealed record PortalTeamOverview(
    IReadOnlyList<PortalTeamMember> Members,
    IReadOnlyList<PortalTeamInvitation> Invitations,
    IReadOnlyList<PortalTeamRole> Roles);

/// <summary>Safe clinic team history entry. Raw staff identities are never
/// exposed; actor is reduced to you / clinic / laboratory / system.</summary>
public sealed record PortalTeamHistoryEntry(
    Guid Id, string Action, string Target, string Actor, string Outcome,
    string? Reason, DateTimeOffset OccurredAtUtc);
