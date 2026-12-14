// Phase 34 material requirements: the production/planning owner of what a task
// needs. This is intentionally NOT an inventory reservation or a stock ledger:
// quantities here are planned requirements; Inventory owns availability, lots,
// reservations, issues and consumption.

namespace DentalLab.Domain.Cases;

/// <summary>Whether a requirement may be satisfied by any eligible stock or
/// requires an accepted, non-expired, non-quarantined lot.</summary>
public enum MaterialLotPolicy
{
    Any = 0,
    EligibleLot = 1
}

public enum MaterialRequirementStatus
{
    Active = 0,
    Cancelled = 1
}

public sealed class ProductionMaterialRequirement
{
    public Guid RequirementId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CaseId { get; set; }
    public Guid TaskId { get; set; }
    /// <summary>Inventory item reference, validated by the production service.</summary>
    public Guid ItemId { get; set; }
    public decimal Quantity { get; set; }
    public string Unit { get; set; } = "pc";
    public MaterialLotPolicy LotPolicy { get; set; } = MaterialLotPolicy.Any;
    public MaterialRequirementStatus Status { get; set; } = MaterialRequirementStatus.Active;
    public string? Notes { get; set; }
    public string? CancelReason { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? CancelledAtUtc { get; set; }
    public Guid? CancelledByMembershipId { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
