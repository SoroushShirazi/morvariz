// INV-1: inventory read shapes. Balances derive from ledger + reservations at read time.

namespace DentalLab.Application.Inventory;

public sealed record InventoryItemDetails(
    Guid ItemId, string Sku, string Name, string? Description, string Category, string Unit,
    string? Supplier, decimal? ReorderThreshold, bool IsActive, DateTimeOffset CreatedAtUtc,
    string? Manufacturer = null, string? ManufacturerProductCode = null,
    string TrackingMode = "None", string ItemStatus = "Active", string? Barcode = null,
    bool RequiresExpiry = false, bool RequiresInspection = false);

public sealed record StockLocationDetails(Guid LocationId, string Name, bool IsActive,
    string? Code = null, Guid? BranchId = null, Guid? ParentLocationId = null,
    string LocationType = "General", bool IsQuarantine = false);

// Module 05: read-only production planning availability snapshot (no reservation).
public sealed record PlanningItemAvailability(
    Guid ItemId, string Sku, string Name, string Unit, bool IsActive,
    decimal OnHand, decimal Reserved, decimal Available);

public sealed record StockBalanceDetails(
    Guid ItemId, string Sku, string ItemName, string Unit, Guid LocationId, string LocationName,
    decimal OnHand, decimal Reserved, decimal Available, bool BelowReorder);

public sealed record StockMovementDetails(
    Guid MovementId, Guid ItemId, string ItemSku, Guid? LocationId, string? LocationName,
    string Type, decimal Quantity, string Unit, Guid? CaseId, string? CaseNumber,
    Guid? TaskId, Guid? ReservationId, string? Lot, decimal? UnitCost, string? Currency,
    string? Reason, string? Reference, Guid ActorMembershipId, DateTimeOffset CreatedAtUtc,
    DateOnly? ExpiryDate = null, Guid? LotId = null, decimal? EnteredQuantity = null,
    string? EnteredUnit = null, Guid? ConversionId = null, bool Replay = false);

public sealed record ReservationDetails(
    Guid ReservationId, Guid ItemId, string ItemSku, Guid LocationId, string LocationName,
    decimal Quantity, decimal RemainingQty, Guid? CaseId, string? CaseNumber, Guid? TaskId,
    string Status, string? Note, string? Lot, DateTimeOffset CreatedAtUtc,
    DateOnly? ExpiryDate = null, Guid? LotId = null);

// G26: lot recall — receipts of a batch plus every consumption carrying it.
public sealed record LotTraceEntry(
    Guid MovementId, string Type, decimal Quantity, string Unit, Guid? CaseId,
    string? CaseNumber, DateTimeOffset CreatedAtUtc);

public sealed record LotTrace(
    Guid ItemId, string ItemSku, string Lot,
    IReadOnlyList<LotTraceEntry> Receipts, IReadOnlyList<LotTraceEntry> Consumptions);
