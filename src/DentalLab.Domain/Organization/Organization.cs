// M04: organization roots (M01 C2 model, network-first: org → branches).
// An Organization IS the tenant (OrgId == tenantId). Branches are sub-scopes, never isolation boundaries.

namespace DentalLab.Domain.Organization;

public enum OrgStatus
{
    Active = 0,
    Suspended = 1,
    Archived = 2
}

public sealed class Organization
{
    public Guid OrgId { get; set; }
    public string LegalName { get; set; } = string.Empty;
    public OrgStatus Status { get; set; }
    public string TimeZone { get; set; } = "UTC";
    public Guid OwnerMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class Branch
{
    public Guid BranchId { get; set; }
    public Guid OrgId { get; set; }
    public string Name { get; set; } = string.Empty;
    /// <summary>Batch88: short branch code (optional, org-unique when set).</summary>
    public string? Code { get; set; }
    /// <summary>Batch88: local contact details, stored verbatim (never invented).</summary>
    public string? ContactName { get; set; }
    public string? Phone { get; set; }
    public string? Address { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>Refresh-token record: opaque token, hash persisted, single-use rotation.</summary>
public sealed class RefreshToken
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid MembershipId { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public DateTimeOffset ExpiresAtUtc { get; set; }
    public DateTimeOffset? RevokedAtUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    /// <summary>Optimistic-concurrency token: two simultaneous refreshes cannot both
    /// consume the challenge — the loser gets a concurrency conflict (fail closed).</summary>
    public byte[] RowVersion { get; set; } = [];
}
