// Module 10: Advanced Inventory & Traceability domain. This extends the existing
// `inventory` schema and the existing StockMovements ledger (the sole quantity
// authority). New records carry provenance, governance, workflow and traceability
// facts only; balances remain derived from ledger movements minus active holds.

namespace DentalLab.Domain.Inventory;

public enum InventoryClassification
{
    StockItem = 0,
    NonStockConsumable = 1,
    Service = 2,
    Virtual = 3,
    Discontinued = 4
}

public enum StockSelectionPolicy
{
    Fefo = 0,
    Fifo = 1,
    SpecificBatch = 2
}

public enum InventoryValuationPolicy
{
    SpecificLotReceiptCost = 0,
    Fifo = 1,
    WeightedAverage = 2
}

public enum InventoryWarehouseStatus
{
    Active = 0,
    Inactive = 1
}

public enum GoodsReceiptStatus
{
    Draft = 0,
    Receiving = 1,
    PartiallyReceived = 2,
    AwaitingInspection = 3,
    PartiallyAccepted = 4,
    Accepted = 5,
    PartiallyRejected = 6,
    Rejected = 7,
    Cancelled = 8
}

public enum ReceiptLineInspectionState
{
    NotRequired = 0,
    AwaitingInspection = 1,
    Accepted = 2,
    Rejected = 3
}

public enum StockTransferStatus
{
    Draft = 0,
    Requested = 1,
    Approved = 2,
    InTransit = 3,
    PartiallyReceived = 4,
    Received = 5,
    Discrepancy = 6,
    Cancelled = 7,
    Rejected = 8
}

public enum StockAdjustmentStatus
{
    Requested = 0,
    Approved = 1,
    Rejected = 2,
    Posted = 3,
    Cancelled = 4
}

public enum QuarantineStatus
{
    Open = 0,
    Released = 1,
    Rejected = 2,
    Disposed = 3
}

public enum RecallStatus
{
    Open = 0,
    Contained = 1,
    Reviewed = 2,
    Closed = 3,
    Cancelled = 4
}

public enum StorageDeviationStatus
{
    Open = 0,
    UnderReview = 1,
    Resolved = 2,
    Dismissed = 3
}

public enum StorageMeasurementType
{
    Temperature = 0,
    Humidity = 1,
    Other = 2
}

public enum StorageAlertState
{
    Normal = 0,
    OutOfRange = 1
}

public enum MaterialReturnPolicy
{
    ReturnToStock = 0,
    InspectBeforeReturn = 1,
    NonReturnable = 2
}

public enum ReservationRequestStatus
{
    Requested = 0,
    PendingAllocation = 1,
    Allocated = 2,
    PartiallyAllocated = 3,
    Confirmed = 4,
    Released = 5,
    Consumed = 6,
    Cancelled = 7,
    Expired = 8
}

public enum WarehouseMembershipScope
{
    ExplicitMembersOnly = 0
}

public sealed class InventorySettings
{
    public Guid OrgId { get; set; }
    public bool AdvancedInventoryEnabled { get; set; } = true;
    public bool RequireBatchTracking { get; set; }
    public bool RequireExpiryTracking { get; set; }
    public StockSelectionPolicy DefaultSelectionPolicy { get; set; } = StockSelectionPolicy.Fefo;
    public int ExpiryWarningDays { get; set; } = 30;
    public int ExpirySafetyBufferDays { get; set; }
    public bool RequireIncomingInspection { get; set; }
    public bool AutoQuarantineOnStorageDeviation { get; set; }
    public bool AllowPartialReservations { get; set; } = true;
    public bool RequireAdjustmentApproval { get; set; } = true;
    public InventoryValuationPolicy ValuationPolicy { get; set; } = InventoryValuationPolicy.SpecificLotReceiptCost;
    public string ValuationCurrency { get; set; } = "USD";
    public bool RecallEnabled { get; set; } = true;
    public bool ReplenishmentEnabled { get; set; } = true;
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public Guid UpdatedByMembershipId { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class InventoryWarehouse
{
    public Guid WarehouseId { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? LocationReference { get; set; }
    public InventoryWarehouseStatus Status { get; set; } = InventoryWarehouseStatus.Active;
    public string? TimeZone { get; set; }
    public string? DefaultStoragePolicy { get; set; }
    public Guid? ManagerMembershipId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>Optional explicit warehouse access list. When one or more rows exist
/// for a warehouse, non-owner users must be listed (or hold matching branch scope).</summary>
public sealed class InventoryWarehouseMembership
{
    public Guid WarehouseMembershipId { get; set; }
    public Guid OrgId { get; set; }
    public Guid WarehouseId { get; set; }
    public Guid MembershipId { get; set; }
    public DateTimeOffset AssignedAtUtc { get; set; }
    public Guid AssignedByMembershipId { get; set; }
}

public sealed class StorageLocationProfile
{
    public Guid LocationId { get; set; }
    public Guid OrgId { get; set; }
    public string? AllowedCategoriesJson { get; set; }
    public decimal? TempMinC { get; set; }
    public decimal? TempMaxC { get; set; }
    public decimal? HumidityMinPct { get; set; }
    public decimal? HumidityMaxPct { get; set; }
    public bool LightRestricted { get; set; }
    public bool MoistureProtected { get; set; }
    public decimal? CapacityQuantity { get; set; }
    public string? CapacityUnit { get; set; }
    public string? Notes { get; set; }
    public Guid UpdatedByMembershipId { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class MaterialInventoryProfile
{
    public Guid ProfileId { get; set; }
    public Guid OrgId { get; set; }
    public Guid ItemId { get; set; }
    public InventoryClassification Classification { get; set; } = InventoryClassification.StockItem;
    public string? PurchaseUnit { get; set; }
    public string? IssueUnit { get; set; }
    public decimal? MinStock { get; set; }
    public decimal? MaxStock { get; set; }
    public decimal? ReorderPoint { get; set; }
    public decimal? SafetyStock { get; set; }
    public int? LeadTimeDays { get; set; }
    public Guid? PreferredWarehouseId { get; set; }
    public Guid? PreferredLocationId { get; set; }
    public decimal? TempMinC { get; set; }
    public decimal? TempMaxC { get; set; }
    public decimal? HumidityMinPct { get; set; }
    public decimal? HumidityMaxPct { get; set; }
    public bool LightSensitive { get; set; }
    public bool MoistureProtected { get; set; }
    public string? ContainerRequirement { get; set; }
    public string? SpecialHandling { get; set; }
    public string? ManufacturerStorageInstructions { get; set; }
    public string? StorageSourceDocument { get; set; }
    public MaterialReturnPolicy ReturnPolicy { get; set; } = MaterialReturnPolicy.ReturnToStock;
    public StockSelectionPolicy? ReservationPolicy { get; set; }
    public int? OpenedShelfLifeDays { get; set; }
    public bool RequiresOpenedExpiry { get; set; }
    public int PolicyVersion { get; set; } = 1;
    public bool IsActive { get; set; } = true;
    public string? Notes { get; set; }
    public Guid UpdatedByMembershipId { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class InventoryItemVariant
{
    public Guid VariantId { get; set; }
    public Guid OrgId { get; set; }
    public Guid ItemId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Manufacturer { get; set; }
    public string? Model { get; set; }
    public string? Shade { get; set; }
    public string? Diameter { get; set; }
    public string? Thickness { get; set; }
    public string? AttributesJson { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class InventoryUnitDefinition
{
    public Guid UnitId { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Dimension { get; set; } = string.Empty;
    public int Precision { get; set; } = 4;
    public string Symbol { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public bool IsSystemDefault { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class GoodsReceipt
{
    public Guid ReceiptId { get; set; }
    public Guid OrgId { get; set; }
    public Guid? BranchId { get; set; }
    public string Reference { get; set; } = string.Empty;
    public string SourceType { get; set; } = "Manual";
    public string? SourceReference { get; set; }
    public Guid? SupplierId { get; set; }
    public string? SupplierReference { get; set; }
    public string? DeliveryReference { get; set; }
    public Guid? WarehouseId { get; set; }
    public Guid LocationId { get; set; }
    public DateOnly ReceiptDate { get; set; }
    public GoodsReceiptStatus Status { get; set; } = GoodsReceiptStatus.Draft;
    public Guid? SubmittedByMembershipId { get; set; }
    public DateTimeOffset? SubmittedAtUtc { get; set; }
    public Guid? ReceivedByMembershipId { get; set; }
    public DateTimeOffset? ReceivedAtUtc { get; set; }
    public Guid? ApprovedByMembershipId { get; set; }
    public DateTimeOffset? ApprovedAtUtc { get; set; }
    public string? Notes { get; set; }
    public string? OpKey { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class GoodsReceiptLine
{
    public Guid LineId { get; set; }
    public Guid OrgId { get; set; }
    public Guid ReceiptId { get; set; }
    public int LineNumber { get; set; }
    public Guid ItemId { get; set; }
    public Guid? VariantId { get; set; }
    public decimal Quantity { get; set; }
    public string Unit { get; set; } = "pc";
    public decimal BaseQuantity { get; set; }
    public Guid? ConversionId { get; set; }
    public string? LotNumber { get; set; }
    public string? SupplierLot { get; set; }
    public string? ManufacturerLot { get; set; }
    public DateOnly? ManufactureDate { get; set; }
    public DateOnly? ExpiryDate { get; set; }
    public decimal? UnitCost { get; set; }
    public string? Currency { get; set; }
    public Guid? DestinationLocationId { get; set; }
    public bool IncomingInspectionRequired { get; set; }
    public ReceiptLineInspectionState InspectionState { get; set; } = ReceiptLineInspectionState.NotRequired;
    public decimal ReceivedQuantity { get; set; }
    public decimal AcceptedQuantity { get; set; }
    public decimal RejectedQuantity { get; set; }
    public Guid? LotId { get; set; }
    public string? InspectionReference { get; set; }
    public string? Notes { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class LotGenealogy
{
    public Guid GenealogyId { get; set; }
    public Guid OrgId { get; set; }
    public Guid ParentLotId { get; set; }
    public Guid ChildLotId { get; set; }
    public string RelationType { get; set; } = "Split";
    public decimal Quantity { get; set; }
    public string Unit { get; set; } = "pc";
    public Guid? SourceMovementId { get; set; }
    public Guid? ChildMovementId { get; set; }
    public string? Note { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class StockQuarantine
{
    public Guid QuarantineId { get; set; }
    public Guid OrgId { get; set; }
    public Guid ItemId { get; set; }
    public Guid? LotId { get; set; }
    public Guid LocationId { get; set; }
    public decimal Quantity { get; set; }
    public decimal BaseQuantity { get; set; }
    public string Unit { get; set; } = "pc";
    public string ReasonCategory { get; set; } = "Other";
    public string Reason { get; set; } = string.Empty;
    public string SourceEventType { get; set; } = "Manual";
    public string? SourceReference { get; set; }
    public QuarantineStatus Status { get; set; } = QuarantineStatus.Open;
    public Guid? QualityHoldId { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public Guid? ReviewedByMembershipId { get; set; }
    public DateTimeOffset? ReviewedAtUtc { get; set; }
    public string? DecisionNote { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class BatchRecall
{
    public Guid RecallId { get; set; }
    public Guid OrgId { get; set; }
    public string Reference { get; set; } = string.Empty;
    public string ActionType { get; set; } = "Recall";
    public Guid LotId { get; set; }
    public Guid ItemId { get; set; }
    public string? ManufacturerLotLabel { get; set; }
    public string SourceType { get; set; } = "Manual";
    public string? SourceReference { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string Severity { get; set; } = "High";
    public RecallStatus Status { get; set; } = RecallStatus.Open;
    public string? RequiredContainment { get; set; }
    public Guid? LinkedCapaActionId { get; set; }
    public Guid? LinkedNonconformanceId { get; set; }
    public string? ImpactJson { get; set; }
    public DateTimeOffset? ImpactGeneratedAtUtc { get; set; }
    public Guid InitiatedByMembershipId { get; set; }
    public DateTimeOffset InitiatedAtUtc { get; set; }
    public Guid? ReviewedByMembershipId { get; set; }
    public DateTimeOffset? ReviewedAtUtc { get; set; }
    public string? ReviewedNote { get; set; }
    public Guid? ClosedByMembershipId { get; set; }
    public DateTimeOffset? ClosedAtUtc { get; set; }
    public string? ClosureNote { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class BatchRecallAction
{
    public Guid ActionId { get; set; }
    public Guid OrgId { get; set; }
    public Guid RecallId { get; set; }
    public string ActionType { get; set; } = string.Empty;
    public string Status { get; set; } = "Performed";
    public string? TargetReference { get; set; }
    public string? DetailsJson { get; set; }
    public Guid PerformedByMembershipId { get; set; }
    public DateTimeOffset PerformedAtUtc { get; set; }
}

public sealed class StockTransferRecord
{
    public Guid TransferId { get; set; }
    public Guid OrgId { get; set; }
    public string Reference { get; set; } = string.Empty;
    public Guid? SourceWarehouseId { get; set; }
    public Guid SourceLocationId { get; set; }
    public Guid? DestinationWarehouseId { get; set; }
    public Guid DestinationLocationId { get; set; }
    public Guid ItemId { get; set; }
    public Guid? LotId { get; set; }
    public decimal Quantity { get; set; }
    public decimal ReceivedQuantity { get; set; }
    public string Unit { get; set; } = "pc";
    public StockTransferStatus Status { get; set; } = StockTransferStatus.Draft;
    public Guid RequestedByMembershipId { get; set; }
    public DateTimeOffset RequestedAtUtc { get; set; }
    public Guid? ApprovedByMembershipId { get; set; }
    public DateTimeOffset? ApprovedAtUtc { get; set; }
    public Guid? DispatchedByMembershipId { get; set; }
    public DateTimeOffset? DispatchedAtUtc { get; set; }
    public Guid? ReceivedByMembershipId { get; set; }
    public DateTimeOffset? ReceivedAtUtc { get; set; }
    public string? DiscrepancyNote { get; set; }
    public string? Notes { get; set; }
    public string? OpKey { get; set; }
    public Guid? DispatchMovementId { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class StockAdjustmentRecord
{
    public Guid AdjustmentId { get; set; }
    public Guid OrgId { get; set; }
    public string Reference { get; set; } = string.Empty;
    public Guid ItemId { get; set; }
    public Guid? LotId { get; set; }
    public Guid LocationId { get; set; }
    public decimal PreviousQuantity { get; set; }
    public decimal NewQuantity { get; set; }
    public decimal QuantityDifference { get; set; }
    public string Unit { get; set; } = "pc";
    public string ReasonCategory { get; set; } = "Other";
    public string Reason { get; set; } = string.Empty;
    public string? EvidenceReference { get; set; }
    public StockAdjustmentStatus Status { get; set; } = StockAdjustmentStatus.Requested;
    public Guid RequestedByMembershipId { get; set; }
    public DateTimeOffset RequestedAtUtc { get; set; }
    public Guid? ApprovedByMembershipId { get; set; }
    public DateTimeOffset? ApprovedAtUtc { get; set; }
    public string? DecisionNote { get; set; }
    public Guid? PostedByMembershipId { get; set; }
    public DateTimeOffset? PostedAtUtc { get; set; }
    public Guid? MovementId { get; set; }
    public string? OpKey { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class StorageReading
{
    public Guid ReadingId { get; set; }
    public Guid OrgId { get; set; }
    public Guid LocationId { get; set; }
    public StorageMeasurementType MeasurementType { get; set; }
    public decimal Value { get; set; }
    public string Unit { get; set; } = "C";
    public DateTimeOffset RecordedAtUtc { get; set; }
    public Guid RecordedByMembershipId { get; set; }
    public string Source { get; set; } = "Manual";
    public string? Notes { get; set; }
    public StorageAlertState AlertState { get; set; } = StorageAlertState.Normal;
    public Guid? DeviationId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class StorageDeviationRecord
{
    public Guid DeviationId { get; set; }
    public Guid OrgId { get; set; }
    public Guid LocationId { get; set; }
    public Guid? ReadingId { get; set; }
    public StorageMeasurementType MeasurementType { get; set; }
    public decimal ObservedValue { get; set; }
    public string Unit { get; set; } = "C";
    public decimal? AllowedMin { get; set; }
    public decimal? AllowedMax { get; set; }
    public DateTimeOffset DetectedAtUtc { get; set; }
    public StorageDeviationStatus Status { get; set; } = StorageDeviationStatus.Open;
    public string? AffectedLotsJson { get; set; }
    public Guid? EvaluatedByMembershipId { get; set; }
    public DateTimeOffset? EvaluatedAtUtc { get; set; }
    public string? ResolutionNote { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>Header for an advanced material reservation request. Individual
/// allocations remain the existing Reservation rows (one per batch/location) so
/// production execution and issue workflows see the same reservations.</summary>
public sealed class MaterialReservationRequest
{
    public Guid ReservationRequestId { get; set; }
    public Guid OrgId { get; set; }
    public string Reference { get; set; } = string.Empty;
    public Guid ItemId { get; set; }
    public decimal RequiredQuantity { get; set; }
    public string Unit { get; set; } = "pc";
    public decimal BaseQuantity { get; set; }
    public decimal AllocatedQuantity { get; set; }
    public decimal ShortageQuantity { get; set; }
    public Guid? CaseId { get; set; }
    public Guid? TaskId { get; set; }
    public Guid? WarehouseId { get; set; }
    public DateTimeOffset? RequiredAtUtc { get; set; }
    public StockSelectionPolicy SelectionPolicy { get; set; } = StockSelectionPolicy.Fefo;
    public ReservationRequestStatus Status { get; set; } = ReservationRequestStatus.PendingAllocation;
    public string? Note { get; set; }
    public string? OpKey { get; set; }
    public Guid RequestedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? ClosedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class MaterialReservationAllocation
{
    public Guid AllocationId { get; set; }
    public Guid OrgId { get; set; }
    public Guid ReservationRequestId { get; set; }
    public Guid ReservationId { get; set; }
    public Guid? LotId { get; set; }
    public string? LotNumber { get; set; }
    public Guid LocationId { get; set; }
    public decimal Quantity { get; set; }
    public string Unit { get; set; } = "pc";
    public StockSelectionPolicy AppliedPolicy { get; set; }
    public string SelectionReason { get; set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; set; }
}
