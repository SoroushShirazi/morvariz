// Phase 33: inventory traceability additions. These records extend the existing
// single stock ledger; they never store a second balance or aggregate on-hand
// quantity. Lot and issue quantities are derived from StockMovement rows.

namespace DentalLab.Domain.Inventory;

/// <summary>Explicit, approved conversion. At least one side must be the item's
/// authoritative base unit; arbitrary conversion graphs are not supported.</summary>
public sealed class InventoryUnitConversion
{
    public Guid ConversionId { get; set; }
    public Guid OrgId { get; set; }
    public Guid ItemId { get; set; }
    public string FromUnit { get; set; } = string.Empty;
    public string ToUnit { get; set; } = string.Empty;
    /// <summary>1 FromUnit = Factor ToUnit.</summary>
    public decimal Factor { get; set; }
    /// <summary>Module 10: monotonically increasing conversion rule version.</summary>
    public int Version { get; set; } = 1;
    public bool Approved { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public string? Note { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>Lot master. The ledger remains the quantity source of truth; this row
/// carries provenance, quality state, expiry and evidence references.</summary>
public sealed class InventoryLot
{
    public Guid LotId { get; set; }
    public Guid OrgId { get; set; }
    public Guid ItemId { get; set; }
    /// <summary>Internal lot identity, unique per item. Never invented supplier data.</summary>
    public string LotNumber { get; set; } = string.Empty;
    public string? SupplierLot { get; set; }
    public string? ManufacturerLot { get; set; }
    public Guid? SupplierId { get; set; }
    public Guid? PurchaseOrderId { get; set; }
    /// <summary>Module 10: optional material variant selected for this batch.</summary>
    public Guid? VariantId { get; set; }
    /// <summary>Module 10: parent lot for split/repackaged/merged batches (genealogy).</summary>
    public Guid? ParentLotId { get; set; }
    /// <summary>Module 10: goods-receipt line that first introduced this lot.</summary>
    public Guid? SourceReceiptLineId { get; set; }
    public DateTimeOffset? OpenedAtUtc { get; set; }
    public Guid? OpenedByMembershipId { get; set; }
    public int? PostOpeningExpiryDays { get; set; }
    /// <summary>Module 10: effective usable-until date after package opening. Never
    /// later than the original ExpiryDate; both dates are preserved.</summary>
    public DateOnly? UsableUntilDate { get; set; }
    public string? OpenedPolicyNote { get; set; }
    /// <summary>First authoritative receipt movement that created this lot.</summary>
    public Guid? ReceiptMovementId { get; set; }
    public Guid? InitialLocationId { get; set; }
    public InventoryLotStatus Status { get; set; } = InventoryLotStatus.Accepted;
    public bool InspectionRequired { get; set; }
    public DateOnly? ManufactureDate { get; set; }
    public DateOnly? ExpiryDate { get; set; }
    public DateTimeOffset ReceivedAtUtc { get; set; }
    public string? Notes { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>Physical issue of material to a production/custody reference. The
/// stock ledger posts an Issue movement; consumption/return/waste are disposition
/// transactions against this issue and do not deduct warehouse stock twice.</summary>
public sealed class MaterialIssue
{
    public Guid IssueId { get; set; }
    public Guid OrgId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid ItemId { get; set; }
    public Guid? LotId { get; set; }
    public Guid LocationId { get; set; }
    public Guid? ReservationId { get; set; }
    public Guid? CaseId { get; set; }
    public Guid? TaskId { get; set; }
    public string? Reference { get; set; }
    public decimal Quantity { get; set; }
    public string Unit { get; set; } = "pc";
    public MaterialIssueStatus Status { get; set; } = MaterialIssueStatus.Issued;
    public string? Notes { get; set; }
    /// <summary>Idempotency key for the issue command.</summary>
    public string? OpKey { get; set; }
    public Guid IssuedByMembershipId { get; set; }
    public DateTimeOffset IssuedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>Append-style disposition transaction for issued material. Consumption
/// is recorded manually/from an authorized production workflow, never inferred
/// from a reservation. ReturnToStock creates a Return movement; Quarantine also
/// requires an active quality hold. Waste has no additional ledger effect because
/// the material already left stock at issue.</summary>
public sealed class MaterialIssueTransaction
{
    public Guid TransactionId { get; set; }
    public Guid OrgId { get; set; }
    public Guid IssueId { get; set; }
    public MaterialIssueTransactionKind Kind { get; set; }
    public decimal Quantity { get; set; }
    public string Unit { get; set; } = "pc";
    public Guid? DestinationLocationId { get; set; }
    public Guid? MovementId { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string? Note { get; set; }
    /// <summary>Manual is the only implemented actual-consumption source until a
    /// Digital Manufacturing Traveler operation attempt exists.</summary>
    public string Source { get; set; } = "Manual";
    /// <summary>Idempotency key for consumption/return/waste commands.</summary>
    public string? OpKey { get; set; }
    public Guid ActorMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}
