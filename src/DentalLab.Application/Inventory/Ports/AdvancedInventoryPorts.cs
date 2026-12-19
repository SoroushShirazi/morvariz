// Module 10: persistence seams for advanced inventory & traceability.
// All writes participate in the caller's unit of work (single DbContext, ADR-0008).

using DentalLab.Domain.Inventory;

namespace DentalLab.Application.Inventory.Ports;

public sealed record GoodsReceiptPage(IReadOnlyList<GoodsReceipt> Items, int Total);
public sealed record StockQuarantinePage(IReadOnlyList<StockQuarantine> Items, int Total);
public sealed record BatchRecallPage(IReadOnlyList<BatchRecall> Items, int Total);
public sealed record StockTransferPage(IReadOnlyList<StockTransferRecord> Items, int Total);
public sealed record StockAdjustmentPage(IReadOnlyList<StockAdjustmentRecord> Items, int Total);
public sealed record StorageDeviationPage(IReadOnlyList<StorageDeviationRecord> Items, int Total);
public sealed record MaterialReservationRequestPage(IReadOnlyList<MaterialReservationRequest> Items, int Total);
public sealed record DispatchTraceRow(Guid CaseId, Guid ShipmentId, string ShipmentNumber, string Status,
    string? TrackingRef, DateTimeOffset? HandedOverAtUtc, DateTimeOffset? DeliveredAtUtc);
public sealed record MemberDirectoryRow(Guid MembershipId, Guid UserId, string DisplayName);
public sealed record OpenMaterialDemandRow(Guid RequirementId, Guid TaskId, decimal Quantity, string Unit);
public sealed record MovementTypeAggregate(string Type, int Count, decimal SignedQuantity, decimal AbsoluteQuantity);
public sealed record ItemConsumptionAggregate(Guid ItemId, string Sku, string Name, decimal ConsumedQuantity,
    decimal WastedQuantity, int EventCount);
public sealed record MovementPeriodAggregate(int Year, int Month, string Type, int Count, decimal Quantity);

public interface IAdvancedInventoryStore
{
    // settings
    Task<InventorySettings?> GetSettingsAsync(Guid orgId, CancellationToken ct = default);
    Task AddSettingsAsync(InventorySettings settings, CancellationToken ct = default);

    // warehouses & access
    Task<List<InventoryWarehouse>> ListWarehousesAsync(Guid orgId, CancellationToken ct = default);
    Task<InventoryWarehouse?> GetWarehouseAsync(Guid warehouseId, CancellationToken ct = default);
    Task<bool> WarehouseCodeExistsAsync(Guid orgId, string code, Guid? exceptId, CancellationToken ct = default);
    Task AddWarehouseAsync(InventoryWarehouse warehouse, CancellationToken ct = default);
    Task UpdateWarehouseAsync(InventoryWarehouse warehouse, CancellationToken ct = default);
    Task<List<InventoryWarehouseMembership>> ListWarehouseMembershipsAsync(Guid orgId, Guid warehouseId, CancellationToken ct = default);
    Task<bool> WarehouseHasExplicitMembersAsync(Guid orgId, Guid warehouseId, CancellationToken ct = default);
    Task<bool> IsWarehouseMemberAsync(Guid orgId, Guid warehouseId, Guid membershipId, CancellationToken ct = default);
    Task AddWarehouseMembershipAsync(InventoryWarehouseMembership membership, CancellationToken ct = default);
    Task RemoveWarehouseMembershipAsync(InventoryWarehouseMembership membership, CancellationToken ct = default);

    // location profiles
    Task<StorageLocationProfile?> GetLocationProfileAsync(Guid orgId, Guid locationId, CancellationToken ct = default);
    Task<List<StorageLocationProfile>> ListLocationProfilesAsync(Guid orgId, CancellationToken ct = default);
    Task AddLocationProfileAsync(StorageLocationProfile profile, CancellationToken ct = default);
    Task UpdateLocationProfileAsync(StorageLocationProfile profile, CancellationToken ct = default);

    // material profiles & variants
    Task<MaterialInventoryProfile?> GetItemProfileAsync(Guid orgId, Guid itemId, CancellationToken ct = default);
    Task<List<MaterialInventoryProfile>> ListItemProfilesAsync(Guid orgId, CancellationToken ct = default);
    Task AddItemProfileAsync(MaterialInventoryProfile profile, CancellationToken ct = default);
    Task UpdateItemProfileAsync(MaterialInventoryProfile profile, CancellationToken ct = default);
    Task<List<InventoryItemVariant>> ListVariantsAsync(Guid orgId, Guid itemId, CancellationToken ct = default);
    Task<InventoryItemVariant?> GetVariantAsync(Guid variantId, CancellationToken ct = default);
    Task<bool> VariantCodeExistsAsync(Guid orgId, Guid itemId, string code, Guid? exceptId, CancellationToken ct = default);
    Task AddVariantAsync(InventoryItemVariant variant, CancellationToken ct = default);
    Task UpdateVariantAsync(InventoryItemVariant variant, CancellationToken ct = default);

    // units
    Task<List<InventoryUnitDefinition>> ListUnitsAsync(Guid orgId, CancellationToken ct = default);
    Task<InventoryUnitDefinition?> GetUnitAsync(Guid orgId, string code, CancellationToken ct = default);
    Task<InventoryUnitDefinition?> GetUnitByIdAsync(Guid unitId, CancellationToken ct = default);
    Task<bool> UnitCodeExistsAsync(Guid orgId, string code, CancellationToken ct = default);
    Task AddUnitAsync(InventoryUnitDefinition unit, CancellationToken ct = default);
    Task UpdateUnitAsync(InventoryUnitDefinition unit, CancellationToken ct = default);

    // goods receipts
    Task<GoodsReceiptPage> ListReceiptsAsync(Guid orgId, string? status, int page, int pageSize, CancellationToken ct = default);
    Task<GoodsReceipt?> GetReceiptAsync(Guid receiptId, CancellationToken ct = default);
    Task<GoodsReceipt?> FindReceiptByOpKeyAsync(Guid orgId, string opKey, CancellationToken ct = default);
    Task<bool> ReceiptReferenceExistsAsync(Guid orgId, string reference, CancellationToken ct = default);
    Task AddReceiptAsync(GoodsReceipt receipt, CancellationToken ct = default);
    Task UpdateReceiptAsync(GoodsReceipt receipt, CancellationToken ct = default);
    Task<List<GoodsReceiptLine>> ListReceiptLinesAsync(Guid orgId, Guid receiptId, CancellationToken ct = default);
    Task<GoodsReceiptLine?> GetReceiptLineAsync(Guid orgId, Guid lineId, CancellationToken ct = default);
    Task AddReceiptLineAsync(GoodsReceiptLine line, CancellationToken ct = default);
    Task UpdateReceiptLineAsync(GoodsReceiptLine line, CancellationToken ct = default);

    // advanced lot queries & genealogy
    Task<(IReadOnlyList<InventoryLot> Items, int Total)> ListLotsAdvancedAsync(Guid orgId, Guid? itemId,
        string? status, string? query, string? expiryFilter, bool includeExpired, int page, int pageSize,
        DateOnly today, int warningDays, CancellationToken ct = default);
    Task<List<InventoryLot>> ListLotsAtLocationAsync(Guid orgId, Guid locationId, CancellationToken ct = default);
    Task<List<InventoryLot>> ListLotsByManufacturerLotAsync(Guid orgId, string manufacturerLot, CancellationToken ct = default);
    Task<List<LotGenealogy>> ListGenealogyAsync(Guid orgId, Guid? parentLotId, Guid? childLotId, CancellationToken ct = default);
    Task AddGenealogyAsync(LotGenealogy genealogy, CancellationToken ct = default);

    // quarantines
    Task<StockQuarantinePage> ListQuarantinesAsync(Guid orgId, Guid? itemId, Guid? lotId, string? status,
        int page, int pageSize, CancellationToken ct = default);
    Task<StockQuarantine?> GetQuarantineAsync(Guid quarantineId, CancellationToken ct = default);
    Task AddQuarantineAsync(StockQuarantine quarantine, CancellationToken ct = default);
    Task UpdateQuarantineAsync(StockQuarantine quarantine, CancellationToken ct = default);
    Task<decimal> QuarantinedQuantityAsync(Guid orgId, Guid itemId, Guid locationId, Guid? lotId, CancellationToken ct = default);

    // recalls
    Task<BatchRecallPage> ListRecallsAsync(Guid orgId, string? status, int page, int pageSize, CancellationToken ct = default);
    Task<BatchRecall?> GetRecallAsync(Guid recallId, CancellationToken ct = default);
    Task<bool> RecallReferenceExistsAsync(Guid orgId, string reference, CancellationToken ct = default);
    Task AddRecallAsync(BatchRecall recall, CancellationToken ct = default);
    Task UpdateRecallAsync(BatchRecall recall, CancellationToken ct = default);
    Task<List<BatchRecallAction>> ListRecallActionsAsync(Guid orgId, Guid recallId, CancellationToken ct = default);
    Task AddRecallActionAsync(BatchRecallAction action, CancellationToken ct = default);

    // transfers
    Task<StockTransferPage> ListTransfersAsync(Guid orgId, string? status, int page, int pageSize, CancellationToken ct = default);
    Task<StockTransferRecord?> GetTransferAsync(Guid transferId, CancellationToken ct = default);
    Task<StockTransferRecord?> FindTransferByOpKeyAsync(Guid orgId, string opKey, CancellationToken ct = default);
    Task<bool> TransferReferenceExistsAsync(Guid orgId, string reference, CancellationToken ct = default);
    Task AddTransferAsync(StockTransferRecord transfer, CancellationToken ct = default);
    Task UpdateTransferAsync(StockTransferRecord transfer, CancellationToken ct = default);

    // adjustments
    Task<StockAdjustmentPage> ListAdjustmentsAsync(Guid orgId, string? status, int page, int pageSize, CancellationToken ct = default);
    Task<StockAdjustmentRecord?> GetAdjustmentAsync(Guid adjustmentId, CancellationToken ct = default);
    Task<StockAdjustmentRecord?> FindAdjustmentByOpKeyAsync(Guid orgId, string opKey, CancellationToken ct = default);
    Task<bool> AdjustmentReferenceExistsAsync(Guid orgId, string reference, CancellationToken ct = default);
    Task AddAdjustmentAsync(StockAdjustmentRecord adjustment, CancellationToken ct = default);
    Task UpdateAdjustmentAsync(StockAdjustmentRecord adjustment, CancellationToken ct = default);

    // storage readings & deviations
    Task<List<StorageReading>> ListReadingsAsync(Guid orgId, Guid? locationId, int limit, CancellationToken ct = default);
    Task AddReadingAsync(StorageReading reading, CancellationToken ct = default);
    Task<StorageDeviationPage> ListDeviationsAsync(Guid orgId, string? status, int page, int pageSize, CancellationToken ct = default);
    Task<StorageDeviationRecord?> GetDeviationAsync(Guid deviationId, CancellationToken ct = default);
    Task AddDeviationAsync(StorageDeviationRecord deviation, CancellationToken ct = default);
    Task UpdateDeviationAsync(StorageDeviationRecord deviation, CancellationToken ct = default);

    // advanced reservations
    Task<MaterialReservationRequestPage> ListReservationRequestsAsync(Guid orgId, string? status, int page, int pageSize, CancellationToken ct = default);
    Task<MaterialReservationRequest?> GetReservationRequestAsync(Guid requestId, CancellationToken ct = default);
    Task<MaterialReservationRequest?> FindReservationRequestByOpKeyAsync(Guid orgId, string opKey, CancellationToken ct = default);
    Task<bool> ReservationReferenceExistsAsync(Guid orgId, string reference, CancellationToken ct = default);
    Task AddReservationRequestAsync(MaterialReservationRequest request, CancellationToken ct = default);
    Task UpdateReservationRequestAsync(MaterialReservationRequest request, CancellationToken ct = default);
    Task<List<MaterialReservationAllocation>> ListReservationAllocationsAsync(Guid orgId, Guid requestId, CancellationToken ct = default);
    Task AddReservationAllocationAsync(MaterialReservationAllocation allocation, CancellationToken ct = default);

    // traceability / valuation support
    Task<List<StockMovement>> ListReceiptMovementsAsync(Guid orgId, Guid? itemId, Guid? lotId, CancellationToken ct = default);
    Task<List<StockMovement>> ListTraceMovementsAsync(Guid orgId, Guid? lotId, Guid? itemId, Guid? caseId,
        Guid? taskId, int cap, CancellationToken ct = default);
    Task<List<MaterialIssue>> ListTraceIssuesAsync(Guid orgId, Guid? lotId, Guid? itemId, Guid? caseId,
        Guid? taskId, int cap, CancellationToken ct = default);
    Task<List<MaterialIssueTransaction>> ListIssueTransactionsAsync(Guid orgId, IReadOnlyCollection<Guid> issueIds, CancellationToken ct = default);
    Task<List<DispatchTraceRow>> ListDispatchTraceAsync(Guid orgId, IReadOnlyCollection<Guid> caseIds, CancellationToken ct = default);
    Task<List<MemberDirectoryRow>> ListMembersByPermissionAsync(Guid orgId, string permission, CancellationToken ct = default);
    Task<Guid?> GetUserIdForMembershipAsync(Guid orgId, Guid membershipId, CancellationToken ct = default);
    Task<string?> GetMemberNameAsync(Guid orgId, Guid membershipId, CancellationToken ct = default);

    // analytics / replenishment aggregates (bounded SQL aggregates, no full-org graph loads)
    Task<List<OpenMaterialDemandRow>> ListOpenMaterialDemandAsync(Guid orgId, Guid itemId, CancellationToken ct = default);
    Task<decimal> PendingInboundBaseAsync(Guid orgId, Guid itemId, CancellationToken ct = default);
    Task<decimal> ConsumedBaseSinceAsync(Guid orgId, Guid itemId, DateTimeOffset since, CancellationToken ct = default);
    Task<List<MovementTypeAggregate>> MovementTypeAggregatesAsync(Guid orgId, DateTimeOffset? since, CancellationToken ct = default);
    Task<List<ItemConsumptionAggregate>> ItemConsumptionAggregatesAsync(Guid orgId, DateTimeOffset since, CancellationToken ct = default);
    Task<List<MovementPeriodAggregate>> MovementPeriodAggregatesAsync(Guid orgId, DateTimeOffset since, CancellationToken ct = default);
    Task<List<StockMovement>> ListMovementsByTransferAsync(Guid orgId, Guid transferId, CancellationToken ct = default);
    Task<List<MaterialIssue>> ListLegacyUntrackedIssuesAsync(Guid orgId, int cap, CancellationToken ct = default);
}
