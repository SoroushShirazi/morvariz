// Batch88: minimal workcell — a named production grouping within an
// optional branch. Equipment links are explicit rows (same-org validated);
// people are assigned via production tasks, not rosters (no HR records).
// Capacity is derived from recorded work, never from configured promises.

namespace DentalLab.Domain.Equipment;

public sealed class Workcell
{
    public Guid WorkcellId { get; set; }
    public Guid OrgId { get; set; }
    public Guid? BranchId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Code { get; set; }
    public string? Category { get; set; }
    public bool IsActive { get; set; } = true;
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>Explicit workcell↔equipment link (same-org validated).</summary>
public sealed class WorkcellEquipmentLink
{
    public Guid WorkcellEquipmentLinkId { get; set; }
    public Guid OrgId { get; set; }
    public Guid WorkcellId { get; set; }
    public Guid EquipmentId { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}
