// M04: identity-domain roots (M01 C1/C2 model). Credential storage lives in Infrastructure
// (ASP.NET Core Identity); THESE types own membership, roles and invitations — the authZ truth.

namespace DentalLab.Domain.Identity;

public enum MembershipStatus
{
    Active = 0,
    Suspended = 1,
    Removed = 2
}

public enum InvitationState
{
    Pending = 0,
    Accepted = 1,
    Revoked = 2
}

/// <summary>User × Organization link. Permissions NEVER come from the user alone (INV-001).</summary>
public sealed class Membership
{
    public Guid MembershipId { get; set; }
    public Guid UserId { get; set; }
    public Guid OrgId { get; set; }
    public Guid? BranchId { get; set; }
    public MembershipStatus Status { get; set; }
    public int TokenVersion { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>G41: per-member Home shortcut layout. One row per membership;
/// shortcut ids reference HomeShortcutCatalog (validated by the service, never
/// FKs — ids are stable catalog strings). Missing row = role defaults.</summary>
public sealed class MemberHomeLayout
{
    public Guid MembershipId { get; set; }
    public Guid OrgId { get; set; }
    /// <summary>JSON array of catalog shortcut ids, order-preserved (max 256 chars).</summary>
    public string ShortcutIds { get; set; } = "[]";
    /// <summary>Display-only active role context. It never grants or removes a
    /// permission — authorization always comes from the full role set (INV-001).</summary>
    public Guid? ActiveRoleId { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>G12-S1: organization skill catalog entry (e.g. "Zirconia milling").
/// Equipment authorizations live with G14; assignment guards follow both.</summary>
public sealed class Skill
{
    public Guid SkillId { get; set; }
    public Guid OrgId { get; set; }
    public string Name { get; set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>G12-S1: member holds a skill (level is a free label, never a score -
/// no ratings anywhere; used for rostering visibility, and since G12-S2 as the
/// live fact behind skill-gated task assignment).</summary>
public sealed class MemberSkill
{
    public Guid MembershipId { get; set; }
    public Guid OrgId { get; set; }
    public Guid SkillId { get; set; }
    /// <summary>Legacy free-text label retained for backward compatibility; the
    /// Module 06 proposal/verification record is the authoritative state.</summary>
    public string? Level { get; set; }
    public DateTimeOffset GrantedAtUtc { get; set; }
    /// <summary>Module 06 competence lifecycle (LegacyUnverified/SelfDeclared/
    /// PendingAssessment/UnderReview/Verified/ConditionallyQualified/Expired/
    /// Suspended/Revoked/Rejected).</summary>
    public string Status { get; set; } = "LegacyUnverified";
    public string? VerificationSource { get; set; }
    public int? ClaimedLevelOrdinal { get; set; }
    public int? VerifiedLevelOrdinal { get; set; }
    public Guid? AssessorMembershipId { get; set; }
    public DateTimeOffset? AssessedAtUtc { get; set; }
    public DateTimeOffset? EffectiveFromUtc { get; set; }
    public DateTimeOffset? ExpiresAtUtc { get; set; }
    public DateTimeOffset? NextAssessmentDueAtUtc { get; set; }
    public Guid? EvidenceDocumentId { get; set; }
    public string? EvidenceNote { get; set; }
    public string? Restrictions { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>G12-S1: member credential with expiry (e.g. hygiene certificate).
/// Expiry is a fact flag (expired/expiring), never an automated suspension —
/// no such policy exists.</summary>
public sealed class MemberCredential
{
    public Guid CredentialId { get; set; }
    public Guid OrgId { get; set; }
    public Guid MembershipId { get; set; }
    public string Name { get; set; } = string.Empty;
    public DateOnly? ExpiresAt { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>Named, organization-scoped permission bundle (M01 catalog strings).</summary>
public sealed class OrgRole
{
    public Guid RoleId { get; set; }
    public Guid OrgId { get; set; }
    public string Name { get; set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class MembershipRoleGrant
{
    public Guid MembershipId { get; set; }
    public Guid RoleId { get; set; }
}

public sealed class RolePermission
{
    public Guid RoleId { get; set; }
    public string Permission { get; set; } = string.Empty;
}

/// <summary>Single-use, time-boxed join offer. Raw tokens never persist — TokenHash only.</summary>
public sealed class Invitation
{
    public Guid InvitationId { get; set; }
    public Guid OrgId { get; set; }
    public string Email { get; set; } = string.Empty;
    public string TokenHash { get; set; } = string.Empty;
    public DateTimeOffset ExpiresAtUtc { get; set; }
    public InvitationState State { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    /// <summary>Role ids requested at invite time (JSON array); resolved against surviving org roles on accept.</summary>
    public string InvitedRoleIds { get; set; } = "[]";
    /// <summary>G06-S1: optional clinic binding for dentist-portal invitations.
    /// When set, the invite is limited to portal-ceiling roles and accept
    /// creates a DentistPortalScope tying the new membership to this clinic.</summary>
    public Guid? ClinicId { get; set; }
}

/// <summary>G06-S1: clinic scope for a dentist-portal membership. One row per
/// membership (PK), no FK (ADR-0008: Guid refs, no cross-schema FK).
/// A membership with a scope row is a portal principal: it must only ever
/// hold portal-ceiling roles, enforced in MembershipService/RoleService.</summary>
public sealed class DentistPortalScope
{
    public Guid MembershipId { get; set; }
    public Guid OrgId { get; set; }
    public Guid ClinicId { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public enum LeaveKind
{
    Leave = 0,
    Sick = 1
}

public enum LeaveRequestStatus
{
    Draft = 0,
    Submitted = 1,
    Approved = 2,
    Rejected = 3,
    Cancelled = 4
}

/// <summary>G31: time-off request (leave/sick) with human approval. Dates are
/// inclusive calendar days. No balances accrue anywhere (no accrual policy
/// exists) — this records requests + decisions only, never entitlements.</summary>
public sealed class LeaveRequest
{
    public Guid RequestId { get; set; }
    public Guid OrgId { get; set; }
    public Guid MembershipId { get; set; }
    public LeaveKind Kind { get; set; }
    public DateOnly FromDate { get; set; }
    public DateOnly ToDate { get; set; }
    public string? Reason { get; set; }
    public LeaveRequestStatus Status { get; set; } = LeaveRequestStatus.Draft;
    public Guid? ReviewedByMembershipId { get; set; }
    public string? ReviewNote { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
