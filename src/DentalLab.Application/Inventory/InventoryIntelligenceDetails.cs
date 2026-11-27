// Phase 33 read contracts. Quantities are always derived from StockMovements;
// no response exposes a stored balance projection.

namespace DentalLab.Application.Inventory;

public sealed record UnitConversionDetails(
    Guid ConversionId, Guid ItemId, string FromUnit, string ToUnit, decimal Factor,
    bool Approved, DateOnly EffectiveFrom, DateOnly? EffectiveTo, string? Note);

public sealed record LotStockPosition(
    Guid LocationId, string LocationName, decimal OnHand, decimal Reserved,
    decimal Available, bool IsQuarantineLocation);

public sealed record InventoryLotDetails(
    Guid LotId, Guid ItemId, string ItemSku, string ItemName, string LotNumber,
    string? SupplierLot, string? ManufacturerLot, Guid? SupplierId, Guid? PurchaseOrderId,
    Guid? ReceiptMovementId, Guid? InitialLocationId, string Status, bool InspectionRequired,
    DateOnly? ManufactureDate, DateOnly? ExpiryDate, DateTimeOffset ReceivedAtUtc,
    string? Notes, decimal OnHand, decimal Reserved, decimal Available,
    bool IsExpired, bool ExpiryUnknown, bool HasActiveQualityHold,
    IReadOnlyList<LotStockPosition> Locations);

public sealed record LotTraceMovement(
    Guid MovementId, string Type, decimal Quantity, string Unit, Guid? LocationId,
    string? LocationName, Guid? CaseId, string? CaseNumber, Guid? TaskId,
    Guid? ReservationId, string? Lot, DateTimeOffset CreatedAtUtc, Guid? RelatedIssueId);

public sealed record LotForwardTrace(
    InventoryLotDetails Lot,
    IReadOnlyList<LotTraceMovement> Movements,
    IReadOnlyList<MaterialIssueDetails> Issues,
    IReadOnlyList<Guid> CaseIds,
    IReadOnlyList<string> CaseNumbers,
    IReadOnlyList<Guid> TaskIds,
    IReadOnlyList<string> CompletenessNotes,
    // Stable keys, one per CompletenessNotes entry (client-side localization).
    IReadOnlyList<string>? CompletenessNoteCodes = null);

public sealed record LotBackwardTrace(
    InventoryLotDetails Lot,
    IReadOnlyList<LotTraceMovement> Receipts,
    IReadOnlyList<string> CompletenessNotes,
    // Stable keys, one per CompletenessNotes entry (client-side localization).
    IReadOnlyList<string>? CompletenessNoteCodes = null);

public sealed record MaterialIssueTransactionDetails(
    Guid TransactionId, string Kind, decimal Quantity, string Unit, Guid? DestinationLocationId,
    string? DestinationLocationName, Guid? MovementId, string Reason, string? Note,
    string Source, Guid ActorMembershipId, DateTimeOffset CreatedAtUtc);

public sealed record MaterialIssueDetails(
    Guid IssueId, Guid ItemId, string ItemSku, string ItemName, Guid? LotId, string? LotNumber,
    Guid LocationId, string LocationName, Guid? ReservationId, Guid? CaseId, string? CaseNumber,
    Guid? TaskId, string? Reference, decimal Quantity, string Unit, string Status,
    decimal ConsumedQuantity, decimal ReturnedQuantity, decimal WastedQuantity,
    decimal RemainingQuantity, string? Notes, Guid IssuedByMembershipId,
    DateTimeOffset IssuedAtUtc, IReadOnlyList<MaterialIssueTransactionDetails> Transactions);

public sealed record InventoryCenterOverview(
    int ActiveItems, int TrackedItems, int ActiveLots, int ExpiringLots, int ExpiredLots,
    int QuarantinedLots, int AwaitingInspectionLots, int LowStockItems,
    int ActiveReservations, int OpenIssues,
    int ActiveQualityHolds, DateTimeOffset CalculatedAtUtc, IReadOnlyList<string> DataNotes,
    // Stable keys, one per DataNotes entry, so the client renders each sentence
    // from its own locale dictionary. DataNotes stays only as a fallback.
    IReadOnlyList<string>? DataNoteCodes = null);

public sealed record InventoryShortageRow(
    Guid ItemId, string Sku, string Name, string Unit, decimal OnHand, decimal Reserved,
    decimal Available, decimal? ReorderThreshold, bool BelowReorder, int ActiveLots);

public sealed record LotRecallImpact(
    Guid LotId, string LotNumber, Guid ItemId, string ItemSku, string ItemName,
    decimal CurrentOnHand, decimal Reserved, decimal Issued, decimal Consumed,
    decimal Returned, decimal Wasted, decimal Disposed,
    IReadOnlyList<LotStockPosition> Locations,
    IReadOnlyList<MaterialIssueDetails> Issues,
    IReadOnlyList<Guid> CaseIds, IReadOnlyList<string> CaseNumbers,
    IReadOnlyList<Guid> TaskIds, IReadOnlyList<Guid> QualityHoldIds,
    IReadOnlyList<string> CompletenessNotes,
    // Stable keys, one per CompletenessNotes entry (client-side localization).
    IReadOnlyList<string>? CompletenessNoteCodes = null);
