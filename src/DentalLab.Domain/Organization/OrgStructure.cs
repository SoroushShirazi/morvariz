// Organizational structure is deliberately separate from RBAC: a unit/team/position
// describes where someone works and who leads it; permissions still come only from
// roles (INV-001). Every row is tenant-scoped by OrgId and fail-closed filtered.

namespace DentalLab.Domain.Organization;

public enum OrgUnitKind
{
    Unit = 0,
    Department = 1,
    Team = 2
}

public sealed class OrgUnit
{
    public Guid OrgUnitId { get; set; }
    public Guid OrgId { get; set; }
    public Guid? ParentId { get; set; }
    public string Name { get; set; } = string.Empty;
    public OrgUnitKind Kind { get; set; } = OrgUnitKind.Department;
    public Guid? ManagerMembershipId { get; set; }
    public string? Description { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class OrgUnitMember
{
    public Guid OrgUnitMemberId { get; set; }
    public Guid OrgId { get; set; }
    public Guid OrgUnitId { get; set; }
    public Guid MembershipId { get; set; }
    public bool IsLead { get; set; }
    public DateTimeOffset JoinedAtUtc { get; set; }
}

public sealed class JobPosition
{
    public Guid JobPositionId { get; set; }
    public Guid OrgId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Code { get; set; }
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class MembershipPosition
{
    public Guid MembershipPositionId { get; set; }
    public Guid OrgId { get; set; }
    public Guid MembershipId { get; set; }
    public Guid JobPositionId { get; set; }
    public Guid? OrgUnitId { get; set; }
    public bool IsPrimary { get; set; }
    public DateTimeOffset EffectiveFromUtc { get; set; }
    public DateTimeOffset? EffectiveToUtc { get; set; }
}
