// Phase 33 Stage 6: physical cycle count and authorized reconciliation.
// A count session snapshots expected quantities from the existing movement
// ledger. It never writes a stock balance directly; approved variances post
// Adjust movements and remain fully traceable.

namespace DentalLab.Domain.Inventory;

public enum InventoryCountStatus
{
    Draft = 0,
    Counting = 1,
    Review = 2,
    Completed = 3,
    Cancelled = 4
}

public enum InventoryCountScope
{
    Location = 0,
    Item = 1,
    Lot = 2
}

public sealed class InventoryCountSession
{
    public Guid CountId { get; set; }
    public Guid OrgId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid LocationId { get; set; }
    public Guid? ItemId { get; set; }
    public Guid? LotId { get; set; }
    public InventoryCountScope Scope { get; set; } = InventoryCountScope.Location;
    public bool BlindCount { get; set; }
    public InventoryCountStatus Status { get; set; } = InventoryCountStatus.Draft;
    public string? Notes { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? StartedAtUtc { get; set; }
    public DateTimeOffset? SubmittedAtUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public Guid? CompletedByMembershipId { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class InventoryCountLine
{
    public Guid LineId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CountId { get; set; }
    public Guid ItemId { get; set; }
    public Guid? LotId { get; set; }
    public Guid LocationId { get; set; }
    /// <summary>Ledger snapshot at session creation. Never used to overwrite stock.</summary>
    public decimal ExpectedQuantity { get; set; }
    public decimal? CountedQuantity { get; set; }
    public decimal? Variance { get; set; }
    public string Unit { get; set; } = "pc";
    public string? Reason { get; set; }
    public Guid? CountedByMembershipId { get; set; }
    public DateTimeOffset? CountedAtUtc { get; set; }
    /// <summary>Posted Adjust movement for a non-zero approved variance.</summary>
    public Guid? AdjustmentMovementId { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
