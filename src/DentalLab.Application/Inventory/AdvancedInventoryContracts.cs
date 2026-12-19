// Module 10: application contracts for Advanced Inventory & Traceability.
// Stable camelCase JSON DTOs; domain entities never cross the API boundary.

using DentalLab.Application.Inventory.Ports;

namespace DentalLab.Application.Inventory;

public sealed record InventorySettingsView(
    bool AdvancedInventoryEnabled, bool RequireBatchTracking, bool RequireExpiryTracking,
    string DefaultSelectionPolicy, int ExpiryWarningDays, int ExpirySafetyBufferDays,
    bool RequireIncomingInspection, bool AutoQuarantineOnStorageDeviation, bool AllowPartialReservations,
    bool RequireAdjustmentApproval, string ValuationPolicy, string ValuationCurrency, bool RecallEnabled,
    bool ReplenishmentEnabled, DateTimeOffset UpdatedAtUtc, string? RowVersion);

public sealed record InventorySettingsInput(
    bool? AdvancedInventoryEnabled, bool? RequireBatchTracking, bool? RequireExpiryTracking,
    string? DefaultSelectionPolicy, int? ExpiryWarningDays, int? ExpirySafetyBufferDays,
    bool? RequireIncomingInspection, bool? AutoQuarantineOnStorageDeviation, bool? AllowPartialReservations,
    bool? RequireAdjustmentApproval, string? ValuationPolicy, string? ValuationCurrency, bool? RecallEnabled,
    bool? ReplenishmentEnabled, string? ExpectedRowVersion);

public sealed record WarehouseView(
    Guid WarehouseId, string Code, string Name, string? Description, string? LocationReference,
    string Status, string? TimeZone, string? DefaultStoragePolicy, Guid? ManagerMembershipId,
    string? ManagerName, Guid? BranchId, int LocationCount, bool ExplicitMembershipOnly,
    DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc, string? RowVersion);

public sealed record WarehouseInput(
    string Code, string Name, string? Description, string? LocationReference, string? Status,
    string? TimeZone, string? DefaultStoragePolicy, Guid? ManagerMembershipId, Guid? BranchId,
    string? ExpectedRowVersion);

public sealed record WarehouseMembershipView(Guid WarehouseId, Guid MembershipId, string? MemberName, DateTimeOffset AssignedAtUtc);

public sealed record LocationProfileView(
    Guid LocationId, Guid? WarehouseId, string LocationName, string? LocationCode, string LocationType,
    bool IsQuarantine, bool IsActive, string? AllowedCategoriesJson, decimal? TempMinC, decimal? TempMaxC,
    decimal? HumidityMinPct, decimal? HumidityMaxPct, bool LightRestricted, bool MoistureProtected,
    decimal? CapacityQuantity, string? CapacityUnit, string? Notes, string? RowVersion);

public sealed record LocationProfileInput(
    Guid? WarehouseId, IReadOnlyList<string>? AllowedCategories, decimal? TempMinC, decimal? TempMaxC,
    decimal? HumidityMinPct, decimal? HumidityMaxPct, bool? LightRestricted, bool? MoistureProtected,
    decimal? CapacityQuantity, string? CapacityUnit, string? Notes, string? ExpectedRowVersion);

public sealed record ItemProfileView(
    Guid ItemId, string Sku, string Name, string Category, string Unit, string TrackingMode,
    string ItemStatus, bool RequiresExpiry, bool RequiresInspection, decimal? ReorderThreshold,
    string Classification, string? PurchaseUnit, string? IssueUnit, decimal? MinStock, decimal? MaxStock,
    decimal? ReorderPoint, decimal? SafetyStock, int? LeadTimeDays, Guid? PreferredWarehouseId,
    Guid? PreferredLocationId, decimal? TempMinC, decimal? TempMaxC, decimal? HumidityMinPct,
    decimal? HumidityMaxPct, bool LightSensitive, bool MoistureProtected, string? ContainerRequirement,
    string? SpecialHandling, string? ManufacturerStorageInstructions, string? StorageSourceDocument,
    string ReturnPolicy, string? ReservationPolicy, int? OpenedShelfLifeDays, bool RequiresOpenedExpiry,
    int PolicyVersion, bool IsActive, string? Notes, DateTimeOffset UpdatedAtUtc, string? RowVersion);

public sealed record ItemProfileInput(
    string? Classification, string? PurchaseUnit, string? IssueUnit, decimal? MinStock, decimal? MaxStock,
    decimal? ReorderPoint, decimal? SafetyStock, int? LeadTimeDays, Guid? PreferredWarehouseId,
    Guid? PreferredLocationId, decimal? TempMinC, decimal? TempMaxC, decimal? HumidityMinPct,
    decimal? HumidityMaxPct, bool? LightSensitive, bool? MoistureProtected, string? ContainerRequirement,
    string? SpecialHandling, string? ManufacturerStorageInstructions, string? StorageSourceDocument,
    string? ReturnPolicy, string? ReservationPolicy, int? OpenedShelfLifeDays, bool? RequiresOpenedExpiry,
    bool? IsActive, string? Notes, string? ExpectedRowVersion);

public sealed record ItemVariantView(
    Guid VariantId, Guid ItemId, string Code, string Name, string? Manufacturer, string? Model,
    string? Shade, string? Diameter, string? Thickness, string? AttributesJson, bool IsActive,
    DateTimeOffset CreatedAtUtc, string? RowVersion);

public sealed record ItemVariantInput(
    string Code, string Name, string? Manufacturer, string? Model, string? Shade, string? Diameter,
    string? Thickness, string? AttributesJson, bool? IsActive, string? ExpectedRowVersion);

public sealed record UnitDefinitionView(
    Guid UnitId, string Code, string Name, string Dimension, int Precision, string Symbol,
    bool IsActive, bool IsSystemDefault);

public sealed record UnitDefinitionInput(string Code, string Name, string Dimension, int Precision, string Symbol, bool? IsActive);

// ---- Goods receipts ----
public sealed record GoodsReceiptLineInput(
    Guid ItemId, Guid? VariantId, decimal Quantity, string? Unit, string? LotNumber, string? SupplierLot,
    string? ManufacturerLot, DateOnly? ManufactureDate, DateOnly? ExpiryDate, decimal? UnitCost,
    string? Currency, Guid? DestinationLocationId, bool? IncomingInspectionRequired, string? Notes);

public sealed record CreateGoodsReceiptInput(
    string? Reference, string SourceType, string? SourceReference, Guid? SupplierId,
    string? SupplierReference, string? DeliveryReference, Guid? WarehouseId, Guid LocationId,
    DateOnly? ReceiptDate, string? Notes, string? OpKey, IReadOnlyList<GoodsReceiptLineInput> Lines);

public sealed record ReceiveReceiptLineInput(Guid LineId, decimal Quantity, string? Unit, string? Note);

public sealed record ReceiveGoodsReceiptInput(IReadOnlyList<ReceiveReceiptLineInput>? Lines);

public sealed record ReceiptLineDecisionInput(Guid LineId, string? Note, string? InspectionReference);

public sealed record GoodsReceiptLineView(
    Guid LineId, int LineNumber, Guid ItemId, string ItemSku, string ItemName, string Unit,
    Guid? VariantId, decimal Quantity, decimal ReceivedQuantity, decimal AcceptedQuantity,
    decimal RejectedQuantity, decimal BaseQuantity, string? LotNumber, string? SupplierLot,
    string? ManufacturerLot, DateOnly? ManufactureDate, DateOnly? ExpiryDate, decimal? UnitCost,
    string? Currency, Guid? DestinationLocationId, bool IncomingInspectionRequired,
    string InspectionState, Guid? LotId, string? LotStatus, string? InspectionReference, string? Notes);

public sealed record GoodsReceiptView(
    Guid ReceiptId, string Reference, string SourceType, string? SourceReference, Guid? SupplierId,
    string? SupplierReference, string? DeliveryReference, Guid? WarehouseId, Guid LocationId,
    string LocationName, DateOnly ReceiptDate, string Status, string? Notes,
    DateTimeOffset CreatedAtUtc, string? CreatedByName, DateTimeOffset? SubmittedAtUtc,
    DateTimeOffset? ReceivedAtUtc, DateTimeOffset? ApprovedAtUtc,
    IReadOnlyList<GoodsReceiptLineView> Lines, string? RowVersion);

// ---- Batch / genealogy / expiry ----
public sealed record LotLocationAvailabilityView(
    Guid LocationId, string LocationName, Guid? WarehouseId, decimal OnHand, decimal Reserved,
    decimal Quarantined, decimal Available, bool IsQuarantineLocation);

public sealed record GenealogyLinkView(
    Guid GenealogyId, string RelationType, Guid ParentLotId, Guid ChildLotId, decimal Quantity,
    string Unit, string? Note, DateTimeOffset CreatedAtUtc);

public sealed record AdvancedLotView(
    Guid LotId, Guid ItemId, string ItemSku, string ItemName, string ItemUnit,
    string LotNumber, string? SupplierLot, string? ManufacturerLot, Guid? SupplierId,
    Guid? PurchaseOrderId, Guid? VariantId, Guid? ParentLotId, Guid? SourceReceiptLineId,
    string Status, bool InspectionRequired, DateOnly? ManufactureDate, DateOnly? ExpiryDate,
    DateOnly? UsableUntilDate, DateOnly? EffectiveExpiryDate, bool IsExpired, bool ExpiringSoon,
    bool ExpiryUnknown, DateTimeOffset ReceivedAtUtc, DateTimeOffset? OpenedAtUtc,
    Guid? OpenedByMembershipId, int? PostOpeningExpiryDays, string? OpenedPolicyNote,
    decimal OnHand, decimal Reserved, decimal Quarantined, decimal Available,
    bool HasActiveQualityHold, string TraceabilityStatus, IReadOnlyList<LotLocationAvailabilityView> Locations,
    IReadOnlyList<GenealogyLinkView> Genealogy, string? Notes, string? RowVersion);

public sealed record OpenBatchInput(DateTimeOffset? OpenedAtUtc, int? PostOpeningExpiryDays, string? PolicyNote);

public sealed record BatchSplitLineInput(Guid SourceLocationId, decimal Quantity, string? Unit,
    Guid DestinationLocationId, string? NewLotNumber, string? Note);

public sealed record SplitBatchInput(IReadOnlyList<BatchSplitLineInput> Lines, string? Note, string? OpKey);

public sealed record RepackageBatchInput(
    Guid? SourceLocationId, decimal Quantity, string? Unit, Guid DestinationLocationId, string NewLotNumber,
    string? PackageNote, Guid? ChildVariantId, string? Note, string? OpKey);

public sealed record MergeBatchInput(
    IReadOnlyList<Guid> SourceLotIds, Guid DestinationLocationId, string NewLotNumber,
    decimal Quantity, string? Unit, string? Note, string? OpKey);

// ---- Quarantine ----
public sealed record CreateQuarantineInput(
    Guid ItemId, Guid? LotId, Guid LocationId, decimal Quantity, string? Unit, string ReasonCategory,
    string Reason, string SourceEventType, string? SourceReference, bool? WholeLot);

public sealed record QuarantineDecisionInput(string Decision, string? Note, string? ExpectedRowVersion);

public sealed record QuarantineView(
    Guid QuarantineId, Guid ItemId, string ItemSku, string ItemName, Guid? LotId, string? LotNumber,
    Guid LocationId, string LocationName, decimal Quantity, decimal BaseQuantity, string Unit,
    string ReasonCategory, string Reason, string SourceEventType, string? SourceReference,
    string Status, Guid? QualityHoldId, DateTimeOffset CreatedAtUtc, string? CreatedByName,
    DateTimeOffset? ReviewedAtUtc, string? ReviewedByName, string? DecisionNote, string? RowVersion);

// ---- Reservations / availability ----
public sealed record BatchSelectionCandidateView(
    Guid LotId, string LotNumber, Guid LocationId, string LocationName, Guid? WarehouseId,
    decimal OnHand, decimal Reserved, decimal Quarantined, decimal Available, decimal Allocatable,
    decimal? Allocated, string? SelectionReason, DateOnly? ExpiryDate, DateOnly? UsableUntilDate);

public sealed record ExcludedBatchView(Guid? LotId, string? LotNumber, Guid LocationId, string? LocationName, string Reason);

public sealed record AvailabilityEvaluateInput(
    Guid ItemId, decimal Quantity, string? Unit, string Policy, Guid? WarehouseId, Guid? SpecificLotId,
    string? SpecificReason);

public sealed record AvailabilityEvaluationView(
    Guid ItemId, string ItemSku, string ItemName, string Unit, decimal RequiredBaseQuantity,
    decimal OnHand, decimal Reserved, decimal Quarantined, decimal EligibleAvailable,
    decimal Shortage, string Policy, bool CanFulfil, IReadOnlyList<BatchSelectionCandidateView> Eligible,
    IReadOnlyList<ExcludedBatchView> Excluded, IReadOnlyList<string> Notes, DateTimeOffset GeneratedAtUtc);

public sealed record CreateReservationRequestInput(
    string? Reference, Guid ItemId, decimal Quantity, string? Unit, Guid? CaseId, Guid? TaskId,
    Guid? WarehouseId, DateTimeOffset? RequiredAtUtc, string? Policy, Guid? SpecificLotId,
    string? SpecificReason, string? Note, string? OpKey, bool? AllocateNow);

public sealed record ReservationAllocateInput(string? Policy, Guid? SpecificLotId, string? SpecificReason, string? Note);

public sealed record ReservationDecisionInput(string? Reason, string? ExpectedRowVersion);

public sealed record ReservationAllocationView(
    Guid AllocationId, Guid ReservationId, Guid? LotId, string? LotNumber, Guid LocationId,
    string LocationName, decimal Quantity, string Unit, string AppliedPolicy, string SelectionReason,
    string ReservationStatus, decimal RemainingQuantity, DateTimeOffset CreatedAtUtc);

public sealed record MaterialReservationView(
    Guid ReservationRequestId, string Reference, Guid ItemId, string ItemSku, string ItemName,
    decimal RequiredQuantity, string Unit, decimal BaseQuantity, decimal AllocatedQuantity,
    decimal ShortageQuantity, Guid? CaseId, string? CaseNumber, Guid? TaskId, Guid? WarehouseId,
    DateTimeOffset? RequiredAtUtc, string SelectionPolicy, string Status, string EffectiveStatus,
    string? Note, DateTimeOffset CreatedAtUtc, DateTimeOffset? ClosedAtUtc,
    IReadOnlyList<ReservationAllocationView> Allocations, string? RowVersion);

// ---- Transfers ----
public sealed record CreateTransferInput(
    string? Reference, Guid SourceLocationId, Guid DestinationLocationId, Guid ItemId, Guid? LotId,
    decimal Quantity, string? Unit, string? Notes, string? OpKey);

public sealed record TransferReceiveInput(decimal? Quantity, string? Unit, string? Note);

public sealed record TransferDiscrepancyInput(decimal ReceivedQuantity, string? Unit, string Reason);

public sealed record TransferDecisionInput(string? Note, string? ExpectedRowVersion);

public sealed record StockTransferView(
    Guid TransferId, string Reference, Guid? SourceWarehouseId, Guid SourceLocationId, string SourceLocationName,
    Guid? DestinationWarehouseId, Guid DestinationLocationId, string DestinationLocationName,
    Guid ItemId, string ItemSku, string ItemName, Guid? LotId, string? LotNumber,
    decimal Quantity, decimal ReceivedQuantity, string Unit, string Status, string? DiscrepancyNote,
    string? Notes, DateTimeOffset RequestedAtUtc, string? RequestedByName, DateTimeOffset? ApprovedAtUtc,
    string? ApprovedByName, DateTimeOffset? DispatchedAtUtc, string? DispatchedByName,
    DateTimeOffset? ReceivedAtUtc, string? ReceivedByName, string? RowVersion);

// ---- Adjustments ----
public sealed record CreateAdjustmentInput(
    string? Reference, Guid ItemId, Guid? LotId, Guid LocationId, decimal NewQuantity, string? Unit,
    string ReasonCategory, string Reason, string? EvidenceReference, string? OpKey);

public sealed record AdjustmentDecisionInput(string? Note, string? ExpectedRowVersion);

public sealed record StockAdjustmentView(
    Guid AdjustmentId, string Reference, Guid ItemId, string ItemSku, string ItemName, Guid? LotId,
    string? LotNumber, Guid LocationId, string LocationName, decimal PreviousQuantity, decimal NewQuantity,
    decimal QuantityDifference, string Unit, string ReasonCategory, string Reason, string? EvidenceReference,
    string Status, DateTimeOffset RequestedAtUtc, string? RequestedByName, DateTimeOffset? ApprovedAtUtc,
    string? ApprovedByName, string? DecisionNote, DateTimeOffset? PostedAtUtc, string? PostedByName,
    Guid? MovementId, string? RowVersion);

// ---- Storage ----
public sealed record StorageReadingInput(
    Guid LocationId, string MeasurementType, decimal Value, string? Unit, DateTimeOffset? RecordedAtUtc,
    string? Source, string? Notes);

public sealed record StorageReadingView(
    Guid ReadingId, Guid LocationId, string LocationName, string MeasurementType, decimal Value,
    string Unit, DateTimeOffset RecordedAtUtc, string Source, string AlertState, Guid? DeviationId,
    string? Notes, string? RecordedByName);

public sealed record StorageDeviationDecisionInput(string Decision, string? Note, string? ExpectedRowVersion);

public sealed record StorageDeviationView(
    Guid DeviationId, Guid LocationId, string LocationName, Guid? ReadingId, string MeasurementType,
    decimal ObservedValue, string Unit, decimal? AllowedMin, decimal? AllowedMax, DateTimeOffset DetectedAtUtc,
    string Status, string? AffectedLotsJson, DateTimeOffset? EvaluatedAtUtc, string? EvaluatedByName,
    string? ResolutionNote, string? RowVersion);

// ---- Recall / traceability ----
public sealed record CreateRecallInput(
    string? Reference, Guid LotId, string? ActionType, string SourceType, string? SourceReference,
    string Reason, string? Severity, string? RequiredContainment, Guid? LinkedCapaActionId,
    Guid? LinkedNonconformanceId, bool? ContainImmediately);

public sealed record RecallDecisionInput(string? Note, string? ExpectedRowVersion);

public sealed record RecallImpactLotView(Guid LotId, string LotNumber, string ItemSku, string ItemName, string Unit,
    decimal OnHand, decimal Reserved, decimal Quarantined, decimal Available, string Status, DateOnly? ExpiryDate);

public sealed record RecallImpactStockRow(Guid LocationId, string LocationName, decimal Quantity, decimal Reserved,
    decimal Available);

public sealed record RecallImpactIssueRow(
    Guid IssueId, Guid CaseId, string? CaseNumber, Guid? TaskId, string? LotNumber, decimal IssuedQuantity,
    decimal ConsumedQuantity, decimal ReturnedQuantity, decimal WastedQuantity, decimal RemainingQuantity,
    string Status, DateTimeOffset IssuedAtUtc, string? Reference);

public sealed record RecallTraceCaseView(Guid CaseId, string CaseNumber, string CaseStatus, string Confidence,
    string Evidence, IReadOnlyList<DispatchTraceRow>? Dispatches = null);

public sealed record RecallImpactView(
    Guid RecallId, string Reference, Guid LotId, string LotNumber, string? ManufacturerLot,
    Guid ItemId, string ItemSku, string ItemName, string Unit, string TraceabilityStatus,
    decimal OnHand, decimal Reserved, decimal Quarantined, decimal Available, decimal IssuedOutstanding,
    decimal Consumed, decimal Returned, decimal Wasted, decimal Disposed,
    IReadOnlyList<RecallImpactStockRow> Stock, IReadOnlyList<RecallImpactIssueRow> Issues,
    IReadOnlyList<RecallTraceCaseView> ConfirmedCases, IReadOnlyList<RecallTraceCaseView> PotentialCases,
    IReadOnlyList<Guid> ActiveReservationIds, IReadOnlyList<string> UnresolvedGaps,
    IReadOnlyList<string> Notes, DateTimeOffset GeneratedAtUtc);

public sealed record RecallActionView(Guid ActionId, string ActionType, string Status, string? TargetReference,
    string? DetailsJson, DateTimeOffset PerformedAtUtc, string? PerformedByName);

public sealed record BatchRecallView(
    Guid RecallId, string Reference, string ActionType, Guid LotId, string LotNumber, string? ManufacturerLot,
    Guid ItemId, string ItemSku, string ItemName, string SourceType, string? SourceReference,
    string Reason, string Severity, string Status, string? RequiredContainment, Guid? LinkedCapaActionId,
    Guid? LinkedNonconformanceId, string? ImpactJson, DateTimeOffset? ImpactGeneratedAtUtc,
    DateTimeOffset InitiatedAtUtc, string? InitiatedByName, DateTimeOffset? ReviewedAtUtc,
    string? ReviewedByName, string? ReviewedNote, DateTimeOffset? ClosedAtUtc, string? ClosedByName,
    string? ClosureNote, IReadOnlyList<RecallActionView> Actions, string? RowVersion);

public sealed record TraceMovementView(
    Guid MovementId, string Type, decimal Quantity, string Unit, Guid? LocationId, string? LocationName,
    Guid? LotId, string? LotNumber, Guid? CaseId, string? CaseNumber, Guid? TaskId, Guid? ReservationId,
    decimal? UnitCost, string? Currency, string? Reference, string? Reason, DateTimeOffset CreatedAtUtc);

public sealed record TraceIssueView(
    Guid IssueId, Guid ItemId, string ItemSku, string ItemName, Guid? LotId, string? LotNumber,
    Guid LocationId, string LocationName, Guid? CaseId, string? CaseNumber, Guid? TaskId,
    decimal Quantity, string Unit, decimal ConsumedQuantity, decimal ReturnedQuantity,
    decimal WastedQuantity, decimal RemainingQuantity, string Status, DateTimeOffset IssuedAtUtc,
    string? Reference, string? Notes);

public sealed record TraceConsumptionView(
    Guid TransactionId, Guid IssueId, string Kind, decimal Quantity, string Unit, string Reason,
    Guid? MovementId, Guid? DestinationLocationId, string? DestinationLocationName, DateTimeOffset CreatedAtUtc);

public sealed record BatchTraceView(
    AdvancedLotView Lot, string TraceabilityStatus, IReadOnlyList<TraceMovementView> Movements,
    IReadOnlyList<TraceIssueView> Issues, IReadOnlyList<TraceConsumptionView> Dispositions,
    IReadOnlyList<RecallTraceCaseView> Cases, IReadOnlyList<Guid> TaskIds,
    IReadOnlyList<GenealogyLinkView> Genealogy, IReadOnlyList<string> Gaps,
    IReadOnlyList<string> Notes, DateTimeOffset GeneratedAtUtc);

public sealed record CaseTraceMaterialView(
    Guid ItemId, string ItemSku, string ItemName, Guid? LotId, string? LotNumber, string? ManufacturerLot,
    string? SupplierLot, Guid? ReceiptLineId, Guid? ReceiptId, string? ReceiptReference,
    DateOnly? ExpiryDate, DateOnly? UsableUntilDate, string? LotStatus, decimal IssuedQuantity,
    decimal ConsumedQuantity, decimal ReturnedQuantity, decimal WastedQuantity, decimal RemainingQuantity,
    string? MovementReference, string? QualityState, string TraceabilityStatus, bool LegacyUntracked,
    IReadOnlyList<string> Gaps);

public sealed record CaseTraceView(
    Guid CaseId, string CaseNumber, string CaseStatus, Guid? ClinicId, IReadOnlyList<TraceIssueView> Issues,
    IReadOnlyList<CaseTraceMaterialView> Materials, IReadOnlyList<TraceMovementView> Movements,
    IReadOnlyList<DispatchTraceRow> Dispatches, string TraceabilityStatus, IReadOnlyList<string> Gaps,
    IReadOnlyList<string> Notes, DateTimeOffset GeneratedAtUtc);

public sealed record ManufacturerLotTraceView(
    string ManufacturerLot, IReadOnlyList<AdvancedLotView> Lots, IReadOnlyList<RecallTraceCaseView> Cases,
    IReadOnlyList<TraceIssueView> Issues, string TraceabilityStatus, IReadOnlyList<string> Gaps,
    IReadOnlyList<string> Notes, DateTimeOffset GeneratedAtUtc);

public sealed record ReceiptTraceView(
    Guid ReceiptId, string Reference, string Status, string SourceType, string? SourceReference,
    string? SupplierReference, DateTimeOffset? ReceivedAtUtc, IReadOnlyList<BatchTraceView> Batches,
    string TraceabilityStatus, IReadOnlyList<string> Gaps, IReadOnlyList<string> Notes,
    DateTimeOffset GeneratedAtUtc);

// ---- Overview / replenishment / valuation / analytics ----
public sealed record InventoryOverviewAdvancedView(
    string ReportingCurrency, int ActiveMaterials, int StockItems, int LotTrackedItems,
    int WarehouseCount, int LocationCount, decimal OnHandUnits, decimal ReservedUnits,
    decimal AvailableUnits, decimal AwaitingInspectionUnits, decimal QuarantinedUnits,
    decimal ExpiredUnits, int ExpiringSoonLots, int ExpiredLots, int QuarantinedLots,
    int OpenReceipts, int ActiveTransfers, int PendingCounts, int ActiveReservations,
    int OpenQuarantines, int OpenRecalls, int OpenStorageDeviations, int LowStockItems,
    int UnvaluedStockItems, decimal? TotalInventoryValue, string ValuationStatus,
    string ValuationPolicy, IReadOnlyList<TraceMovementView> RecentMovements,
    IReadOnlyList<string> Notes, DateTimeOffset GeneratedAtUtc);

public sealed record ReplenishmentSuggestionView(
    Guid ItemId, string ItemSku, string ItemName, string Unit, Guid? PreferredWarehouseId,
    Guid? PreferredLocationId, decimal OnHand, decimal Reserved, decimal Quarantined, decimal Available,
    decimal? ReorderPoint, decimal? MinStock, decimal? MaxStock, decimal? SafetyStock,
    int? LeadTimeDays, decimal ForecastDemand, decimal ExpectedIncoming, decimal SuggestedReplenishment,
    decimal? ExpiringQuantity, decimal HistoricalConsumption, int AlertCount, string Status,
    IReadOnlyList<string> Reasons, IReadOnlyList<string> Notes);

public sealed record ReplenishmentView(
    string ReportingCurrency, IReadOnlyList<ReplenishmentSuggestionView> Suggestions,
    IReadOnlyList<ReplenishmentSuggestionView> AllItems, IReadOnlyList<string> Definitions,
    DateTimeOffset GeneratedAtUtc);

public sealed record ValuationLineView(
    Guid ItemId, string ItemSku, string ItemName, Guid? LotId, string? LotNumber, Guid LocationId,
    string LocationName, decimal Quantity, decimal? UnitCost, decimal? Value, string? Currency,
    string? CostSource, Guid? MovementId, DateOnly? EffectiveDate, bool Valued, string? Limitation);

public sealed record ValuationSummaryView(
    string ReportingCurrency, string ValuationPolicy, decimal TotalOnHandQuantity,
    decimal ValuedQuantity, decimal UnvaluedQuantity, decimal? TotalValue, string Status,
    IReadOnlyList<ValuationLineView> Lines, IReadOnlyList<string> Definitions, DateTimeOffset GeneratedAtUtc);

public sealed record InventoryAnalyticsView(
    string ReportingCurrency, int TotalMovements, IReadOnlyList<KeyCountView> MovementsByType,
    IReadOnlyList<KeyCountView> ConsumptionByItem, IReadOnlyList<KeyCountView> WasteByItem,
    decimal TotalConsumedQuantity, decimal TotalWastedQuantity, decimal? ConsumptionValue,
    IReadOnlyList<InventoryTurnoverRow> Turnover, IReadOnlyList<ExpiryRiskRow> ExpiryRisk,
    IReadOnlyList<TraceabilityCompletenessRow> TraceabilityCompleteness,
    IReadOnlyList<string> Definitions, DateTimeOffset GeneratedAtUtc);

public sealed record KeyCountView(string Key, string Label, decimal Quantity, int Count, decimal? Value);
public sealed record InventoryTurnoverRow(string Period, int ReceiptCount, int IssueCount, decimal ReceiptQuantity,
    decimal IssueQuantity, decimal ConsumedQuantity, decimal WastedQuantity, decimal ClosingOnHand);
public sealed record ExpiryRiskRow(Guid LotId, string LotNumber, string ItemSku, string ItemName, decimal OnHand,
    DateOnly? EffectiveExpiryDate, int? DaysToExpiry, string Status);
public sealed record TraceabilityCompletenessRow(string Status, int LotCount, decimal OnHandQuantity, IReadOnlyList<string> Notes);

public sealed record InventoryReconciliationResultView(
    string OverallStatus, DateTimeOffset CheckedAtUtc, IReadOnlyList<ReconciliationCheckView> Checks,
    IReadOnlyList<ReconciliationFindingView> Findings, IReadOnlyList<string> Notes);

public sealed record ReconciliationCheckView(string Code, string Title, string Status, int IssueCount, string Detail);
public sealed record ReconciliationFindingView(string Code, string Severity, string Message, Guid? ItemId,
    Guid? LocationId, Guid? LotId, Guid? MovementId, string? Reference);

public sealed record InventoryMaintenanceResultView(
    int ExpiringNotified, int ExpiredMarked, int ReplenishmentAlerts,
    string ReconciliationStatus, int ReconciliationFindings, DateTimeOffset ScannedAtUtc,
    IReadOnlyList<string> Messages);
