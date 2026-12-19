// INV-1: inventory roots. Tenant == OrgId; case/task links are Guid references checked by
// InventoryService (ADR-0008: no cross-schema FKs, no navigations). Money/cost (if captured)
// is decimal(19,4) + ISO-4217, same as billing. The ledger is append-only: corrections are
// compensating movements, never edits. Balances are always derived (see InventoryService).

namespace DentalLab.Domain.Inventory;

/// <summary>Movement types. On-hand effect: Opening/Receipt/TransferIn (+), Consume/Waste/
/// TransferOut (−), Adjust (±signed). Reserve/Release rows are trace-only (zero on-hand effect);
/// the reserved total derives from active reservations.</summary>
public enum StockMovementType
{
    Opening = 0,
    Receipt = 1,
    Reserve = 2,
    Release = 3,
    Consume = 4,
    Waste = 5,
    Adjust = 6,
    TransferOut = 7,
    TransferIn = 8,
    /// <summary>Phase 33: physical custody leaves the warehouse for a production
    /// reference. It is not actual consumption; consumption is recorded on the
    /// material issue.</summary>
    Issue = 9,
    /// <summary>Phase 33: unused issued material is physically returned.</summary>
    Return = 10,
    LotSplitOut = 11,
    LotSplitIn = 12,
    /// <summary>Module 10: trace-only quarantine/release markers (zero on-hand effect;
    /// quarantined quantity is blocked separately from physical stock).</summary>
    Quarantine = 13,
    QuarantineRelease = 14
}

public enum ReservationStatus
{
    Active = 0,
    Consumed = 1,
    Released = 2,
    /// <summary>Phase 33: the reservation was fulfilled by a material issue;
    /// actual consumption is a separate issue transaction.</summary>
    Fulfilled = 3
}

/// <summary>Phase 33: item-level tracking policy. Serial tracking is deliberately
/// not declared until an authoritative serial workflow exists.</summary>
public enum InventoryTrackingMode
{
    None = 0,
    Lot = 1
}

public enum InventoryItemStatus
{
    Active = 0,
    Restricted = 1,
    Inactive = 2,
    Discontinued = 3,
    Archived = 4
}

public enum InventoryLocationType
{
    General = 0,
    Warehouse = 1,
    Zone = 2,
    Shelf = 3,
    Bin = 4,
    Receiving = 5,
    Quarantine = 6,
    Production = 7,
    Dispatch = 8
}

public enum InventoryLotStatus
{
    AwaitingInspection = 0,
    Accepted = 1,
    Quarantined = 2,
    Rejected = 3,
    Expired = 4,
    Depleted = 5,
    Recalled = 6,
    Disposed = 7
}

public enum MaterialIssueStatus
{
    Issued = 0,
    Closed = 1,
    Cancelled = 2
}

public enum MaterialIssueTransactionKind
{
    Consumption = 0,
    ReturnToStock = 1,
    ReturnToQuarantine = 2,
    Waste = 3
}

public sealed class InventoryItem
{
    public Guid ItemId { get; set; }
    public Guid OrgId { get; set; }
    /// <summary>Organization-scoped stock code. Immutable once created (labels move, codes don't).</summary>
    public string Sku { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Category { get; set; } = "General";
    /// <summary>Unit code from UnitsOfMeasure.All. Immutable: quantities are never converted (INV-1).</summary>
    public string Unit { get; set; } = "pc";
    public string? Supplier { get; set; }
    /// <summary>Batch84: manufacturer identity as declared by the supplier or
    /// product documentation. Informational only; no certification implied.</summary>
    public string? Manufacturer { get; set; }
    /// <summary>Batch84: manufacturer product/catalog code, verbatim. Never
    /// validated against an external catalog.</summary>
    public string? ManufacturerProductCode { get; set; }
    /// <summary>Phase 33: lot tracking policy. None remains the legacy default.</summary>
    public InventoryTrackingMode TrackingMode { get; set; } = InventoryTrackingMode.None;
    public InventoryItemStatus ItemStatus { get; set; } = InventoryItemStatus.Active;
    public string? Barcode { get; set; }
    /// <summary>When true, lots without an expiry date are not treated as
    /// unlimited-life stock; availability reports unknown expiry.</summary>
    public bool RequiresExpiry { get; set; }
    /// <summary>When true, a new lot starts AwaitingInspection and is not eligible
    /// for issue until an authorized quality decision.</summary>
    public bool RequiresInspection { get; set; }
    /// <summary>Low-stock threshold in item units (advisory flag only; no automation in INV-1).</summary>
    public decimal? ReorderThreshold { get; set; }
    public bool IsActive { get; set; } = true;
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>Closed unit vocabulary (INV-1): no conversions, no silent gram↔milliliter equivalence.
/// Cross-unit operations are rejected; new units arrive only by extending this set.</summary>
public static class UnitsOfMeasure
{
    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "g", "kg", "mg", "ml", "l", "pc", "pack", "box", "set", "pair", "disc", "block",
        "bottle", "tube", "cartridge", "roll", "m", "cm", "mm"
    };

    public static string Normalize(string? unit) => (unit ?? string.Empty).Trim().ToLowerInvariant();
    public static bool IsSupported(string? unit) => All.Contains(Normalize(unit));

    /// <summary>Dimension families used only to reject obviously incompatible
    /// conversions. Count units are convertible only through explicit approved
    /// factors (e.g. box→pc); they are not treated as equal.</summary>
    public static string Dimension(string? unit) => Normalize(unit) switch
    {
        "g" or "kg" or "mg" => "mass",
        "ml" or "l" => "volume",
        "m" or "cm" or "mm" => "length",
        "pc" or "pack" or "box" or "set" or "pair" or "disc" or "block"
            or "bottle" or "tube" or "cartridge" or "roll" => "count",
        _ => "unknown"
    };

    public static bool Compatible(string? fromUnit, string? toUnit) =>
        Dimension(fromUnit) == Dimension(toUnit) && Dimension(fromUnit) != "unknown";
}

public sealed class StockLocation
{
    public Guid LocationId { get; set; }
    public Guid OrgId { get; set; }
    public string Name { get; set; } = string.Empty;
    /// <summary>Batch88: short location code (optional, org-unique when set).</summary>
    public string? Code { get; set; }
    /// <summary>Module 10: optional owning warehouse; null legacy locations are
    /// treated as the organization's implicit default warehouse.</summary>
    public Guid? WarehouseId { get; set; }
    /// <summary>Batch88: owning branch (warehouse attribution). Null =
    /// organization-level legacy scope, never auto-assigned.</summary>
    public Guid? BranchId { get; set; }
    public Guid? ParentLocationId { get; set; }
    public InventoryLocationType LocationType { get; set; } = InventoryLocationType.General;
    /// <summary>Quarantine locations are visible but excluded from normal
    /// issuance/restock selection.</summary>
    public bool IsQuarantine { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class StockMovement
{
    public Guid MovementId { get; set; }
    public Guid OrgId { get; set; }
    public Guid ItemId { get; set; }
    public Guid? LocationId { get; set; }
    public StockMovementType Type { get; set; }
    /// <summary>Signed quantity in <see cref="Unit"/>. Positive except Adjust (may be negative).</summary>
    public decimal Quantity { get; set; }
    public string Unit { get; set; } = "pc";
    public Guid? CaseId { get; set; }
    public Guid? TaskId { get; set; }
    public Guid? ReservationId { get; set; }
    /// <summary>Shared id for the two rows of one transfer (null otherwise).</summary>
    public Guid? TransferId { get; set; }
    public string? Lot { get; set; }
    /// <summary>Phase 33: explicit lot master reference (null for legacy rows).</summary>
    public Guid? LotId { get; set; }
    /// <summary>Phase 33: quantity in the unit entered by the actor, before
    /// conversion to the item base unit. Quantity/Unit remain the authoritative
    /// base representation used by the ledger.</summary>
    public decimal? EnteredQuantity { get; set; }
    public string? EnteredUnit { get; set; }
    public Guid? ConversionId { get; set; }
    /// <summary>Module 10: links a receipt ledger row to its goods-receipt line.</summary>
    public Guid? GoodsReceiptLineId { get; set; }
    /// <summary>Batch84: supplier/manufacturer-declared expiry, stored verbatim.
    /// Never inferred from the received date; absence means unknown.</summary>
    public DateOnly? ExpiryDate { get; set; }
    /// <summary>Recorded acquisition cost (currency + amount); valuation explicitly out of scope.</summary>
    public decimal? UnitCost { get; set; }
    public string? Currency { get; set; }
    public string? Reason { get; set; }
    public string? Reference { get; set; }
    /// <summary>Client-supplied idempotency key (replays return the original row).</summary>
    public string? OpKey { get; set; }
    public Guid ActorMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class Reservation
{
    public Guid ReservationId { get; set; }
    public Guid OrgId { get; set; }
    public Guid ItemId { get; set; }
    public Guid LocationId { get; set; }
    public decimal Quantity { get; set; }
    public decimal RemainingQty { get; set; }
    public Guid? CaseId { get; set; }
    public Guid? TaskId { get; set; }
    public Guid? LotId { get; set; }
    public ReservationStatus Status { get; set; } = ReservationStatus.Active;
    public string? OpKey { get; set; }
    public string? Note { get; set; }
    /// <summary>Declared batch at reserve time (validated: must have been received
    /// for this item). Propagated to consume/waste movements for lot traceability.</summary>
    public string? Lot { get; set; }
    /// <summary>Batch84: declared expiry carried with the lot, verbatim.
    /// Informational only; holds never expire automatically.</summary>
    public DateOnly? ExpiryDate { get; set; }
    public string? ReleaseReason { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? ClosedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
