// Module 10: EF store for advanced inventory & traceability. Uses the shared
// OperationsDbContext and the existing `inventory` schema; queries use
// IgnoreQueryFilters + explicit OrgId checks (defense in depth).

using DentalLab.Application.Inventory.Ports;
using DentalLab.Domain.Dispatch;
using DentalLab.Domain.Identity;
using DentalLab.Domain.Inventory;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Inventory.Stores;

public sealed class EfAdvancedInventoryStore(OperationsDbContext db) : IAdvancedInventoryStore
{
    private static void UpdateTracked<T>(OperationsDbContext db, DbSet<T> set, T entity,
        Func<T, object> key, DbSet<T> _) where T : class
    {
        var keyValue = key(entity);
        var tracked = db.ChangeTracker.Entries<T>().FirstOrDefault(e =>
            key(e.Entity).Equals(keyValue));
        if (tracked is not null && !ReferenceEquals(tracked.Entity, entity))
            db.Entry(tracked.Entity).CurrentValues.SetValues(entity);
        else if (tracked is null) set.Update(entity);
    }

    private static void UpdateEntity<T>(OperationsDbContext db, T entity, Func<T, object> key) where T : class
    {
        var keyValue = key(entity);
        var tracked = db.ChangeTracker.Entries<T>().FirstOrDefault(e => key(e.Entity).Equals(keyValue));
        if (tracked is not null && !ReferenceEquals(tracked.Entity, entity))
            db.Entry(tracked.Entity).CurrentValues.SetValues(entity);
        else if (tracked is null) db.Update(entity);
    }

    public Task<InventorySettings?> GetSettingsAsync(Guid orgId, CancellationToken ct = default) =>
        db.InventorySettings.IgnoreQueryFilters().FirstOrDefaultAsync(s => s.OrgId == orgId, ct);

    public async Task AddSettingsAsync(InventorySettings settings, CancellationToken ct = default) =>
        await db.InventorySettings.AddAsync(settings, ct);

    public Task<List<InventoryWarehouse>> ListWarehousesAsync(Guid orgId, CancellationToken ct = default) =>
        db.InventoryWarehouses.IgnoreQueryFilters().AsNoTracking()
            .Where(w => w.OrgId == orgId).OrderBy(w => w.Code).ToListAsync(ct);

    public Task<InventoryWarehouse?> GetWarehouseAsync(Guid warehouseId, CancellationToken ct = default) =>
        db.InventoryWarehouses.IgnoreQueryFilters().FirstOrDefaultAsync(w => w.WarehouseId == warehouseId, ct);

    public Task<bool> WarehouseCodeExistsAsync(Guid orgId, string code, Guid? exceptId, CancellationToken ct = default) =>
        db.InventoryWarehouses.IgnoreQueryFilters().AsNoTracking().AnyAsync(w => w.OrgId == orgId
            && w.Code == code && (!exceptId.HasValue || w.WarehouseId != exceptId.Value), ct);

    public async Task AddWarehouseAsync(InventoryWarehouse warehouse, CancellationToken ct = default) =>
        await db.InventoryWarehouses.AddAsync(warehouse, ct);

    public Task UpdateWarehouseAsync(InventoryWarehouse warehouse, CancellationToken ct = default)
    {
        UpdateEntity(db, warehouse, w => w.WarehouseId);
        return Task.CompletedTask;
    }

    public Task<List<InventoryWarehouseMembership>> ListWarehouseMembershipsAsync(Guid orgId, Guid warehouseId,
        CancellationToken ct = default) =>
        db.InventoryWarehouseMemberships.IgnoreQueryFilters().AsNoTracking()
            .Where(m => m.OrgId == orgId && m.WarehouseId == warehouseId)
            .OrderBy(m => m.AssignedAtUtc).ToListAsync(ct);

    public Task<bool> WarehouseHasExplicitMembersAsync(Guid orgId, Guid warehouseId, CancellationToken ct = default) =>
        db.InventoryWarehouseMemberships.IgnoreQueryFilters().AsNoTracking()
            .AnyAsync(m => m.OrgId == orgId && m.WarehouseId == warehouseId, ct);

    public Task<bool> IsWarehouseMemberAsync(Guid orgId, Guid warehouseId, Guid membershipId,
        CancellationToken ct = default) =>
        db.InventoryWarehouseMemberships.IgnoreQueryFilters().AsNoTracking()
            .AnyAsync(m => m.OrgId == orgId && m.WarehouseId == warehouseId && m.MembershipId == membershipId, ct);

    public async Task AddWarehouseMembershipAsync(InventoryWarehouseMembership membership, CancellationToken ct = default) =>
        await db.InventoryWarehouseMemberships.AddAsync(membership, ct);

    public Task RemoveWarehouseMembershipAsync(InventoryWarehouseMembership membership, CancellationToken ct = default)
    {
        db.InventoryWarehouseMemberships.Remove(membership);
        return Task.CompletedTask;
    }

    public Task<StorageLocationProfile?> GetLocationProfileAsync(Guid orgId, Guid locationId,
        CancellationToken ct = default) =>
        db.StorageLocationProfiles.IgnoreQueryFilters().FirstOrDefaultAsync(p => p.OrgId == orgId && p.LocationId == locationId, ct);

    public Task<List<StorageLocationProfile>> ListLocationProfilesAsync(Guid orgId, CancellationToken ct = default) =>
        db.StorageLocationProfiles.IgnoreQueryFilters().AsNoTracking().Where(p => p.OrgId == orgId).ToListAsync(ct);

    public async Task AddLocationProfileAsync(StorageLocationProfile profile, CancellationToken ct = default) =>
        await db.StorageLocationProfiles.AddAsync(profile, ct);

    public Task UpdateLocationProfileAsync(StorageLocationProfile profile, CancellationToken ct = default)
    {
        UpdateEntity(db, profile, p => p.LocationId);
        return Task.CompletedTask;
    }

    public Task<MaterialInventoryProfile?> GetItemProfileAsync(Guid orgId, Guid itemId,
        CancellationToken ct = default) =>
        db.MaterialInventoryProfiles.IgnoreQueryFilters().FirstOrDefaultAsync(p => p.OrgId == orgId && p.ItemId == itemId, ct);

    public Task<List<MaterialInventoryProfile>> ListItemProfilesAsync(Guid orgId, CancellationToken ct = default) =>
        db.MaterialInventoryProfiles.IgnoreQueryFilters().AsNoTracking().Where(p => p.OrgId == orgId).ToListAsync(ct);

    public async Task AddItemProfileAsync(MaterialInventoryProfile profile, CancellationToken ct = default) =>
        await db.MaterialInventoryProfiles.AddAsync(profile, ct);

    public Task UpdateItemProfileAsync(MaterialInventoryProfile profile, CancellationToken ct = default)
    {
        UpdateEntity(db, profile, p => p.ProfileId);
        return Task.CompletedTask;
    }

    public Task<List<InventoryItemVariant>> ListVariantsAsync(Guid orgId, Guid itemId, CancellationToken ct = default) =>
        db.InventoryItemVariants.IgnoreQueryFilters().AsNoTracking()
            .Where(v => v.OrgId == orgId && v.ItemId == itemId).OrderBy(v => v.Code).ToListAsync(ct);

    public Task<InventoryItemVariant?> GetVariantAsync(Guid variantId, CancellationToken ct = default) =>
        db.InventoryItemVariants.IgnoreQueryFilters().FirstOrDefaultAsync(v => v.VariantId == variantId, ct);

    public Task<bool> VariantCodeExistsAsync(Guid orgId, Guid itemId, string code, Guid? exceptId, CancellationToken ct = default) =>
        db.InventoryItemVariants.IgnoreQueryFilters().AsNoTracking().AnyAsync(v => v.OrgId == orgId
            && v.ItemId == itemId && v.Code == code && (!exceptId.HasValue || v.VariantId != exceptId.Value), ct);

    public async Task AddVariantAsync(InventoryItemVariant variant, CancellationToken ct = default) =>
        await db.InventoryItemVariants.AddAsync(variant, ct);

    public Task UpdateVariantAsync(InventoryItemVariant variant, CancellationToken ct = default)
    {
        UpdateEntity(db, variant, v => v.VariantId);
        return Task.CompletedTask;
    }

    public Task<List<InventoryUnitDefinition>> ListUnitsAsync(Guid orgId, CancellationToken ct = default) =>
        db.InventoryUnitDefinitions.IgnoreQueryFilters().AsNoTracking()
            .Where(u => u.OrgId == orgId).OrderBy(u => u.Dimension).ThenBy(u => u.Code).ToListAsync(ct);

    public Task<InventoryUnitDefinition?> GetUnitAsync(Guid orgId, string code, CancellationToken ct = default) =>
        db.InventoryUnitDefinitions.IgnoreQueryFilters().FirstOrDefaultAsync(u => u.OrgId == orgId && u.Code == code, ct);

    public Task<InventoryUnitDefinition?> GetUnitByIdAsync(Guid unitId, CancellationToken ct = default) =>
        db.InventoryUnitDefinitions.IgnoreQueryFilters().FirstOrDefaultAsync(u => u.UnitId == unitId, ct);

    public Task<bool> UnitCodeExistsAsync(Guid orgId, string code, CancellationToken ct = default) =>
        db.InventoryUnitDefinitions.IgnoreQueryFilters().AsNoTracking().AnyAsync(u => u.OrgId == orgId && u.Code == code, ct);

    public async Task AddUnitAsync(InventoryUnitDefinition unit, CancellationToken ct = default) =>
        await db.InventoryUnitDefinitions.AddAsync(unit, ct);

    public Task UpdateUnitAsync(InventoryUnitDefinition unit, CancellationToken ct = default)
    {
        UpdateEntity(db, unit, u => u.UnitId);
        return Task.CompletedTask;
    }

    public async Task<GoodsReceiptPage> ListReceiptsAsync(Guid orgId, string? status, int page, int pageSize,
        CancellationToken ct = default)
    {
        var q = db.GoodsReceipts.IgnoreQueryFilters().AsNoTracking().Where(r => r.OrgId == orgId);
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<GoodsReceiptStatus>(status, true, out var parsed))
            q = q.Where(r => r.Status == parsed);
        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(r => r.CreatedAtUtc).ThenByDescending(r => r.ReceiptId)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new GoodsReceiptPage(items, total);
    }

    public Task<GoodsReceipt?> GetReceiptAsync(Guid receiptId, CancellationToken ct = default) =>
        db.GoodsReceipts.IgnoreQueryFilters().FirstOrDefaultAsync(r => r.ReceiptId == receiptId, ct);

    public Task<GoodsReceipt?> FindReceiptByOpKeyAsync(Guid orgId, string opKey, CancellationToken ct = default) =>
        db.GoodsReceipts.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(r => r.OrgId == orgId && r.OpKey == opKey, ct);

    public Task<bool> ReceiptReferenceExistsAsync(Guid orgId, string reference, CancellationToken ct = default) =>
        db.GoodsReceipts.IgnoreQueryFilters().AsNoTracking().AnyAsync(r => r.OrgId == orgId && r.Reference == reference, ct);

    public async Task AddReceiptAsync(GoodsReceipt receipt, CancellationToken ct = default) =>
        await db.GoodsReceipts.AddAsync(receipt, ct);

    public Task UpdateReceiptAsync(GoodsReceipt receipt, CancellationToken ct = default)
    {
        UpdateEntity(db, receipt, r => r.ReceiptId);
        return Task.CompletedTask;
    }

    public Task<List<GoodsReceiptLine>> ListReceiptLinesAsync(Guid orgId, Guid receiptId, CancellationToken ct = default) =>
        db.GoodsReceiptLines.IgnoreQueryFilters().AsNoTracking()
            .Where(l => l.OrgId == orgId && l.ReceiptId == receiptId).OrderBy(l => l.LineNumber).ToListAsync(ct);

    public Task<GoodsReceiptLine?> GetReceiptLineAsync(Guid orgId, Guid lineId, CancellationToken ct = default) =>
        db.GoodsReceiptLines.IgnoreQueryFilters().FirstOrDefaultAsync(l => l.OrgId == orgId && l.LineId == lineId, ct);

    public async Task AddReceiptLineAsync(GoodsReceiptLine line, CancellationToken ct = default) =>
        await db.GoodsReceiptLines.AddAsync(line, ct);

    public Task UpdateReceiptLineAsync(GoodsReceiptLine line, CancellationToken ct = default)
    {
        UpdateEntity(db, line, l => l.LineId);
        return Task.CompletedTask;
    }

    public async Task<(IReadOnlyList<InventoryLot> Items, int Total)> ListLotsAdvancedAsync(Guid orgId, Guid? itemId,
        string? status, string? query, string? expiryFilter, bool includeExpired, int page, int pageSize,
        DateOnly today, int warningDays, CancellationToken ct = default)
    {
        var q = db.InventoryLots.IgnoreQueryFilters().AsNoTracking().Where(l => l.OrgId == orgId);
        if (itemId.HasValue) q = q.Where(l => l.ItemId == itemId.Value);
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<InventoryLotStatus>(status, true, out var parsed))
            q = q.Where(l => l.Status == parsed);
        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim();
            q = q.Where(l => l.LotNumber.Contains(term)
                || (l.SupplierLot != null && l.SupplierLot.Contains(term))
                || (l.ManufacturerLot != null && l.ManufacturerLot.Contains(term)));
        }
        var soon = today.AddDays(Math.Max(0, warningDays));
        var filter = (expiryFilter ?? string.Empty).Trim().ToLowerInvariant();
        if (filter == "expired")
            q = q.Where(l => (l.UsableUntilDate ?? l.ExpiryDate) != null && (l.UsableUntilDate ?? l.ExpiryDate) < today);
        else if (filter == "expiring")
            q = q.Where(l => (l.UsableUntilDate ?? l.ExpiryDate) != null
                && (l.UsableUntilDate ?? l.ExpiryDate) >= today && (l.UsableUntilDate ?? l.ExpiryDate) <= soon);
        else if (filter == "expiring_or_expired")
            q = q.Where(l => (l.UsableUntilDate ?? l.ExpiryDate) != null && (l.UsableUntilDate ?? l.ExpiryDate) <= soon);
        else if (filter == "opened")
            q = q.Where(l => l.OpenedAtUtc != null);
        if (!includeExpired && filter != "expired")
            q = q.Where(l => (l.UsableUntilDate ?? l.ExpiryDate) == null || (l.UsableUntilDate ?? l.ExpiryDate) >= today);
        var total = await q.CountAsync(ct);
        var items = await q.OrderBy(l => (l.UsableUntilDate ?? l.ExpiryDate) ?? DateOnly.MaxValue)
            .ThenBy(l => l.ReceivedAtUtc).ThenBy(l => l.LotNumber)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return (items, total);
    }

    public Task<List<InventoryLot>> ListLotsAtLocationAsync(Guid orgId, Guid locationId, CancellationToken ct = default)
    {
        var lotIds = db.StockMovements.IgnoreQueryFilters().AsNoTracking()
            .Where(m => m.OrgId == orgId && m.LocationId == locationId && m.LotId != null
                && (m.Type == StockMovementType.Receipt || m.Type == StockMovementType.Opening
                    || m.Type == StockMovementType.TransferIn || m.Type == StockMovementType.Return
                    || m.Type == StockMovementType.LotSplitIn || m.Type == StockMovementType.Issue
                    || m.Type == StockMovementType.Consume || m.Type == StockMovementType.Waste
                    || m.Type == StockMovementType.TransferOut || m.Type == StockMovementType.Adjust
                    || m.Type == StockMovementType.LotSplitOut))
            .Select(m => m.LotId!.Value).Distinct();
        return db.InventoryLots.IgnoreQueryFilters().AsNoTracking()
            .Where(l => l.OrgId == orgId && lotIds.Contains(l.LotId)).ToListAsync(ct);
    }

    public Task<List<InventoryLot>> ListLotsByManufacturerLotAsync(Guid orgId, string manufacturerLot,
        CancellationToken ct = default) =>
        db.InventoryLots.IgnoreQueryFilters().AsNoTracking()
            .Where(l => l.OrgId == orgId && l.ManufacturerLot != null && l.ManufacturerLot == manufacturerLot)
            .OrderBy(l => l.ReceivedAtUtc).ToListAsync(ct);

    public Task<List<LotGenealogy>> ListGenealogyAsync(Guid orgId, Guid? parentLotId, Guid? childLotId,
        CancellationToken ct = default)
    {
        var q = db.LotGenealogy.IgnoreQueryFilters().AsNoTracking().Where(g => g.OrgId == orgId);
        if (parentLotId.HasValue) q = q.Where(g => g.ParentLotId == parentLotId.Value);
        if (childLotId.HasValue) q = q.Where(g => g.ChildLotId == childLotId.Value);
        return q.OrderBy(g => g.CreatedAtUtc).ToListAsync(ct);
    }

    public async Task AddGenealogyAsync(LotGenealogy genealogy, CancellationToken ct = default) =>
        await db.LotGenealogy.AddAsync(genealogy, ct);

    public async Task<StockQuarantinePage> ListQuarantinesAsync(Guid orgId, Guid? itemId, Guid? lotId,
        string? status, int page, int pageSize, CancellationToken ct = default)
    {
        var q = db.StockQuarantines.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId);
        if (itemId.HasValue) q = q.Where(x => x.ItemId == itemId.Value);
        if (lotId.HasValue) q = q.Where(x => x.LotId == lotId.Value);
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<QuarantineStatus>(status, true, out var parsed))
            q = q.Where(x => x.Status == parsed);
        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(x => x.CreatedAtUtc).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new StockQuarantinePage(items, total);
    }

    public Task<StockQuarantine?> GetQuarantineAsync(Guid quarantineId, CancellationToken ct = default) =>
        db.StockQuarantines.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.QuarantineId == quarantineId, ct);

    public async Task AddQuarantineAsync(StockQuarantine quarantine, CancellationToken ct = default) =>
        await db.StockQuarantines.AddAsync(quarantine, ct);

    public Task UpdateQuarantineAsync(StockQuarantine quarantine, CancellationToken ct = default)
    {
        UpdateEntity(db, quarantine, q => q.QuarantineId);
        return Task.CompletedTask;
    }

    public Task<decimal> QuarantinedQuantityAsync(Guid orgId, Guid itemId, Guid locationId, Guid? lotId,
        CancellationToken ct = default) =>
        db.StockQuarantines.IgnoreQueryFilters().AsNoTracking()
            .Where(q => q.OrgId == orgId && q.ItemId == itemId && q.LocationId == locationId
                && q.Status == QuarantineStatus.Open
                && (lotId.HasValue ? q.LotId == lotId.Value : q.LotId == null))
            .SumAsync(q => (decimal?)q.BaseQuantity, ct).ContinueWith(t => t.Result ?? 0m, ct);

    public async Task<BatchRecallPage> ListRecallsAsync(Guid orgId, string? status, int page, int pageSize,
        CancellationToken ct = default)
    {
        var q = db.BatchRecalls.IgnoreQueryFilters().AsNoTracking().Where(r => r.OrgId == orgId);
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<RecallStatus>(status, true, out var parsed))
            q = q.Where(r => r.Status == parsed);
        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(r => r.InitiatedAtUtc).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new BatchRecallPage(items, total);
    }

    public Task<BatchRecall?> GetRecallAsync(Guid recallId, CancellationToken ct = default) =>
        db.BatchRecalls.IgnoreQueryFilters().FirstOrDefaultAsync(r => r.RecallId == recallId, ct);

    public Task<bool> RecallReferenceExistsAsync(Guid orgId, string reference, CancellationToken ct = default) =>
        db.BatchRecalls.IgnoreQueryFilters().AsNoTracking().AnyAsync(r => r.OrgId == orgId && r.Reference == reference, ct);

    public async Task AddRecallAsync(BatchRecall recall, CancellationToken ct = default) =>
        await db.BatchRecalls.AddAsync(recall, ct);

    public Task UpdateRecallAsync(BatchRecall recall, CancellationToken ct = default)
    {
        UpdateEntity(db, recall, r => r.RecallId);
        return Task.CompletedTask;
    }

    public Task<List<BatchRecallAction>> ListRecallActionsAsync(Guid orgId, Guid recallId, CancellationToken ct = default) =>
        db.BatchRecallActions.IgnoreQueryFilters().AsNoTracking()
            .Where(a => a.OrgId == orgId && a.RecallId == recallId).OrderBy(a => a.PerformedAtUtc).ToListAsync(ct);

    public async Task AddRecallActionAsync(BatchRecallAction action, CancellationToken ct = default) =>
        await db.BatchRecallActions.AddAsync(action, ct);

    public async Task<StockTransferPage> ListTransfersAsync(Guid orgId, string? status, int page, int pageSize,
        CancellationToken ct = default)
    {
        var q = db.StockTransfers.IgnoreQueryFilters().AsNoTracking().Where(t => t.OrgId == orgId);
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<StockTransferStatus>(status, true, out var parsed))
            q = q.Where(t => t.Status == parsed);
        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(t => t.RequestedAtUtc).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new StockTransferPage(items, total);
    }

    public Task<StockTransferRecord?> GetTransferAsync(Guid transferId, CancellationToken ct = default) =>
        db.StockTransfers.IgnoreQueryFilters().FirstOrDefaultAsync(t => t.TransferId == transferId, ct);

    public Task<StockTransferRecord?> FindTransferByOpKeyAsync(Guid orgId, string opKey, CancellationToken ct = default) =>
        db.StockTransfers.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(t => t.OrgId == orgId && t.OpKey == opKey, ct);

    public Task<bool> TransferReferenceExistsAsync(Guid orgId, string reference, CancellationToken ct = default) =>
        db.StockTransfers.IgnoreQueryFilters().AsNoTracking().AnyAsync(t => t.OrgId == orgId && t.Reference == reference, ct);

    public async Task AddTransferAsync(StockTransferRecord transfer, CancellationToken ct = default) =>
        await db.StockTransfers.AddAsync(transfer, ct);

    public Task UpdateTransferAsync(StockTransferRecord transfer, CancellationToken ct = default)
    {
        UpdateEntity(db, transfer, t => t.TransferId);
        return Task.CompletedTask;
    }

    public async Task<StockAdjustmentPage> ListAdjustmentsAsync(Guid orgId, string? status, int page, int pageSize,
        CancellationToken ct = default)
    {
        var q = db.StockAdjustments.IgnoreQueryFilters().AsNoTracking().Where(a => a.OrgId == orgId);
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<StockAdjustmentStatus>(status, true, out var parsed))
            q = q.Where(a => a.Status == parsed);
        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(a => a.RequestedAtUtc).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new StockAdjustmentPage(items, total);
    }

    public Task<StockAdjustmentRecord?> GetAdjustmentAsync(Guid adjustmentId, CancellationToken ct = default) =>
        db.StockAdjustments.IgnoreQueryFilters().FirstOrDefaultAsync(a => a.AdjustmentId == adjustmentId, ct);

    public Task<StockAdjustmentRecord?> FindAdjustmentByOpKeyAsync(Guid orgId, string opKey, CancellationToken ct = default) =>
        db.StockAdjustments.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(a => a.OrgId == orgId && a.OpKey == opKey, ct);

    public Task<bool> AdjustmentReferenceExistsAsync(Guid orgId, string reference, CancellationToken ct = default) =>
        db.StockAdjustments.IgnoreQueryFilters().AsNoTracking().AnyAsync(a => a.OrgId == orgId && a.Reference == reference, ct);

    public async Task AddAdjustmentAsync(StockAdjustmentRecord adjustment, CancellationToken ct = default) =>
        await db.StockAdjustments.AddAsync(adjustment, ct);

    public Task UpdateAdjustmentAsync(StockAdjustmentRecord adjustment, CancellationToken ct = default)
    {
        UpdateEntity(db, adjustment, a => a.AdjustmentId);
        return Task.CompletedTask;
    }

    public Task<List<StorageReading>> ListReadingsAsync(Guid orgId, Guid? locationId, int limit,
        CancellationToken ct = default)
    {
        var q = db.StorageReadings.IgnoreQueryFilters().AsNoTracking().Where(r => r.OrgId == orgId);
        if (locationId.HasValue) q = q.Where(r => r.LocationId == locationId.Value);
        return q.OrderByDescending(r => r.RecordedAtUtc).Take(Math.Clamp(limit, 1, 500)).ToListAsync(ct);
    }

    public async Task AddReadingAsync(StorageReading reading, CancellationToken ct = default) =>
        await db.StorageReadings.AddAsync(reading, ct);

    public async Task<StorageDeviationPage> ListDeviationsAsync(Guid orgId, string? status, int page, int pageSize,
        CancellationToken ct = default)
    {
        var q = db.StorageDeviations.IgnoreQueryFilters().AsNoTracking().Where(d => d.OrgId == orgId);
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<StorageDeviationStatus>(status, true, out var parsed))
            q = q.Where(d => d.Status == parsed);
        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(d => d.DetectedAtUtc).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new StorageDeviationPage(items, total);
    }

    public Task<StorageDeviationRecord?> GetDeviationAsync(Guid deviationId, CancellationToken ct = default) =>
        db.StorageDeviations.IgnoreQueryFilters().FirstOrDefaultAsync(d => d.DeviationId == deviationId, ct);

    public async Task AddDeviationAsync(StorageDeviationRecord deviation, CancellationToken ct = default) =>
        await db.StorageDeviations.AddAsync(deviation, ct);

    public Task UpdateDeviationAsync(StorageDeviationRecord deviation, CancellationToken ct = default)
    {
        UpdateEntity(db, deviation, d => d.DeviationId);
        return Task.CompletedTask;
    }

    public async Task<MaterialReservationRequestPage> ListReservationRequestsAsync(Guid orgId, string? status,
        int page, int pageSize, CancellationToken ct = default)
    {
        var q = db.MaterialReservationRequests.IgnoreQueryFilters().AsNoTracking().Where(r => r.OrgId == orgId);
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<ReservationRequestStatus>(status, true, out var parsed))
            q = q.Where(r => r.Status == parsed);
        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(r => r.CreatedAtUtc).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new MaterialReservationRequestPage(items, total);
    }

    public Task<MaterialReservationRequest?> GetReservationRequestAsync(Guid requestId, CancellationToken ct = default) =>
        db.MaterialReservationRequests.IgnoreQueryFilters().FirstOrDefaultAsync(r => r.ReservationRequestId == requestId, ct);

    public Task<MaterialReservationRequest?> FindReservationRequestByOpKeyAsync(Guid orgId, string opKey, CancellationToken ct = default) =>
        db.MaterialReservationRequests.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(r => r.OrgId == orgId && r.OpKey == opKey, ct);

    public Task<bool> ReservationReferenceExistsAsync(Guid orgId, string reference, CancellationToken ct = default) =>
        db.MaterialReservationRequests.IgnoreQueryFilters().AsNoTracking().AnyAsync(r => r.OrgId == orgId && r.Reference == reference, ct);

    public async Task AddReservationRequestAsync(MaterialReservationRequest request, CancellationToken ct = default) =>
        await db.MaterialReservationRequests.AddAsync(request, ct);

    public Task UpdateReservationRequestAsync(MaterialReservationRequest request, CancellationToken ct = default)
    {
        UpdateEntity(db, request, r => r.ReservationRequestId);
        return Task.CompletedTask;
    }

    public Task<List<MaterialReservationAllocation>> ListReservationAllocationsAsync(Guid orgId, Guid requestId,
        CancellationToken ct = default) =>
        db.MaterialReservationAllocations.IgnoreQueryFilters().AsNoTracking()
            .Where(a => a.OrgId == orgId && a.ReservationRequestId == requestId).OrderBy(a => a.CreatedAtUtc).ToListAsync(ct);

    public async Task AddReservationAllocationAsync(MaterialReservationAllocation allocation, CancellationToken ct = default) =>
        await db.MaterialReservationAllocations.AddAsync(allocation, ct);

    public Task<List<StockMovement>> ListReceiptMovementsAsync(Guid orgId, Guid? itemId, Guid? lotId,
        CancellationToken ct = default)
    {
        var q = db.StockMovements.IgnoreQueryFilters().AsNoTracking().Where(m => m.OrgId == orgId
            && (m.Type == StockMovementType.Receipt || m.Type == StockMovementType.Opening));
        if (itemId.HasValue) q = q.Where(m => m.ItemId == itemId.Value);
        if (lotId.HasValue) q = q.Where(m => m.LotId == lotId.Value);
        return q.OrderBy(m => m.CreatedAtUtc).Take(5000).ToListAsync(ct);
    }

    public Task<List<StockMovement>> ListTraceMovementsAsync(Guid orgId, Guid? lotId, Guid? itemId, Guid? caseId,
        Guid? taskId, int cap, CancellationToken ct = default)
    {
        var q = db.StockMovements.IgnoreQueryFilters().AsNoTracking().Where(m => m.OrgId == orgId);
        if (lotId.HasValue) q = q.Where(m => m.LotId == lotId.Value);
        if (itemId.HasValue) q = q.Where(m => m.ItemId == itemId.Value);
        if (caseId.HasValue) q = q.Where(m => m.CaseId == caseId.Value);
        if (taskId.HasValue) q = q.Where(m => m.TaskId == taskId.Value);
        if (!lotId.HasValue && !itemId.HasValue && !caseId.HasValue && !taskId.HasValue) return Task.FromResult(new List<StockMovement>());
        return q.OrderBy(m => m.CreatedAtUtc).Take(Math.Clamp(cap, 1, 2000)).ToListAsync(ct);
    }

    public Task<List<MaterialIssue>> ListTraceIssuesAsync(Guid orgId, Guid? lotId, Guid? itemId, Guid? caseId,
        Guid? taskId, int cap, CancellationToken ct = default)
    {
        var q = db.MaterialIssues.IgnoreQueryFilters().AsNoTracking().Where(i => i.OrgId == orgId);
        if (lotId.HasValue) q = q.Where(i => i.LotId == lotId.Value);
        if (itemId.HasValue) q = q.Where(i => i.ItemId == itemId.Value);
        if (caseId.HasValue) q = q.Where(i => i.CaseId == caseId.Value);
        if (taskId.HasValue) q = q.Where(i => i.TaskId == taskId.Value);
        if (!lotId.HasValue && !itemId.HasValue && !caseId.HasValue && !taskId.HasValue) return Task.FromResult(new List<MaterialIssue>());
        return q.OrderBy(i => i.IssuedAtUtc).Take(Math.Clamp(cap, 1, 1000)).ToListAsync(ct);
    }

    public Task<List<MaterialIssueTransaction>> ListIssueTransactionsAsync(Guid orgId,
        IReadOnlyCollection<Guid> issueIds, CancellationToken ct = default)
    {
        var ids = issueIds.Distinct().ToList();
        if (ids.Count == 0) return Task.FromResult(new List<MaterialIssueTransaction>());
        return db.MaterialIssueTransactions.IgnoreQueryFilters().AsNoTracking()
            .Where(t => t.OrgId == orgId && ids.Contains(t.IssueId)).OrderBy(t => t.CreatedAtUtc).ToListAsync(ct);
    }

    public async Task<List<DispatchTraceRow>> ListDispatchTraceAsync(Guid orgId,
        IReadOnlyCollection<Guid> caseIds, CancellationToken ct = default)
    {
        var ids = caseIds.Where(id => id != Guid.Empty).Distinct().ToList();
        if (ids.Count == 0) return [];
        var rows = await db.Shipments.IgnoreQueryFilters().AsNoTracking()
            .Where(s => s.OrgId == orgId && ids.Contains(s.CaseId))
            .OrderBy(s => s.CreatedAtUtc).ToListAsync(ct);
        return rows.Select(s => new DispatchTraceRow(s.CaseId, s.ShipmentId, s.ShipmentNumber,
            s.Status.ToString(), s.TrackingRef, s.HandedOverAtUtc, s.DeliveredAtUtc)).ToList();
    }

    public async Task<List<MemberDirectoryRow>> ListMembersByPermissionAsync(Guid orgId, string permission,
        CancellationToken ct = default)
    {
        var org = await db.Organizations.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(o => o.OrgId == orgId, ct);
        var activeMembers = await db.Memberships.IgnoreQueryFilters().AsNoTracking()
            .Where(m => m.OrgId == orgId && m.Status == MembershipStatus.Active).ToListAsync(ct);
        var result = new HashSet<Guid>();
        if (org is not null && activeMembers.Any(m => m.MembershipId == org.OwnerMembershipId))
            result.Add(org.OwnerMembershipId);
        var roleIds = await (from rp in db.RolePermissions.IgnoreQueryFilters().AsNoTracking()
                             join r in db.OrgRoles.IgnoreQueryFilters().AsNoTracking() on rp.RoleId equals r.RoleId
                             where r.OrgId == orgId && rp.Permission == permission
                             select rp.RoleId).Distinct().ToListAsync(ct);
        if (roleIds.Count > 0)
        {
            var grants = await (from g in db.MembershipRoleGrants.IgnoreQueryFilters().AsNoTracking()
                                join m in db.Memberships.IgnoreQueryFilters().AsNoTracking() on g.MembershipId equals m.MembershipId
                                where m.OrgId == orgId && m.Status == MembershipStatus.Active && roleIds.Contains(g.RoleId)
                                select g.MembershipId).Distinct().ToListAsync(ct);
            foreach (var id in grants) result.Add(id);
        }
        var userIds = activeMembers.Select(m => m.UserId).Distinct().ToList();
        var users = await db.Users.IgnoreQueryFilters().AsNoTracking().Where(u => userIds.Contains(u.Id)).ToListAsync(ct);
        var byUser = users.ToDictionary(u => u.Id);
        return result.Select(id =>
        {
            var m = activeMembers.FirstOrDefault(x => x.MembershipId == id);
            byUser.TryGetValue(m?.UserId ?? Guid.Empty, out var u);
            var name = !string.IsNullOrWhiteSpace(u?.DisplayName) ? u!.DisplayName
                : !string.IsNullOrWhiteSpace(u?.UserName) ? u!.UserName
                : !string.IsNullOrWhiteSpace(u?.Email) ? u!.Email : id.ToString("N")[..8];
            return new MemberDirectoryRow(id, m?.UserId ?? Guid.Empty, name);
        }).ToList();
    }

    public Task<Guid?> GetUserIdForMembershipAsync(Guid orgId, Guid membershipId, CancellationToken ct = default) =>
        db.Memberships.IgnoreQueryFilters().AsNoTracking()
            .Where(m => m.OrgId == orgId && m.MembershipId == membershipId && m.Status == MembershipStatus.Active)
            .Select(m => (Guid?)m.UserId).FirstOrDefaultAsync(ct);

    public async Task<string?> GetMemberNameAsync(Guid orgId, Guid membershipId, CancellationToken ct = default)
    {
        var rows = await ListMembersByPermissionAsync(orgId, "__none__", ct);
        var named = rows.FirstOrDefault(r => r.MembershipId == membershipId);
        if (named is not null) return named.DisplayName;
        var m = await db.Memberships.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(x => x.OrgId == orgId && x.MembershipId == membershipId, ct);
        if (m is null) return null;
        var u = await db.Users.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(x => x.Id == m.UserId, ct);
        return !string.IsNullOrWhiteSpace(u?.DisplayName) ? u!.DisplayName
            : !string.IsNullOrWhiteSpace(u?.UserName) ? u!.UserName : u?.Email;
    }

    public Task<List<OpenMaterialDemandRow>> ListOpenMaterialDemandAsync(Guid orgId, Guid itemId,
        CancellationToken ct = default) =>
        (from r in db.ProductionMaterialRequirements.IgnoreQueryFilters().AsNoTracking()
         join t in db.ProductionTasks.IgnoreQueryFilters().AsNoTracking() on r.TaskId equals t.TaskId
         where r.OrgId == orgId && r.ItemId == itemId && r.Status == DentalLab.Domain.Cases.MaterialRequirementStatus.Active
            && t.Status != DentalLab.Domain.Cases.ProductionTaskStatus.Completed
            && t.Status != DentalLab.Domain.Cases.ProductionTaskStatus.Cancelled
         select new OpenMaterialDemandRow(r.RequirementId, r.TaskId, r.Quantity, r.Unit)).Take(500).ToListAsync(ct);

    public async Task<decimal> PendingInboundBaseAsync(Guid orgId, Guid itemId, CancellationToken ct = default)
    {
        var rows = await (from l in db.GoodsReceiptLines.IgnoreQueryFilters().AsNoTracking()
                          join r in db.GoodsReceipts.IgnoreQueryFilters().AsNoTracking() on l.ReceiptId equals r.ReceiptId
                          where l.OrgId == orgId && l.ItemId == itemId
                             && (r.Status == GoodsReceiptStatus.Receiving || r.Status == GoodsReceiptStatus.PartiallyReceived)
                          select new { l.BaseQuantity, l.ReceivedQuantity }).ToListAsync(ct);
        return rows.Sum(x => Math.Max(0m, x.BaseQuantity - x.ReceivedQuantity));
    }

    public async Task<decimal> ConsumedBaseSinceAsync(Guid orgId, Guid itemId, DateTimeOffset since,
        CancellationToken ct = default)
    {
        var rows = await (from tx in db.MaterialIssueTransactions.IgnoreQueryFilters().AsNoTracking()
                          join i in db.MaterialIssues.IgnoreQueryFilters().AsNoTracking() on tx.IssueId equals i.IssueId
                          where tx.OrgId == orgId && i.ItemId == itemId && tx.CreatedAtUtc >= since
                             && tx.Kind == MaterialIssueTransactionKind.Consumption
                          select tx.Quantity).ToListAsync(ct);
        return rows.Sum();
    }

    public async Task<List<MovementTypeAggregate>> MovementTypeAggregatesAsync(Guid orgId, DateTimeOffset? since,
        CancellationToken ct = default)
    {
        var q = db.StockMovements.IgnoreQueryFilters().AsNoTracking().Where(m => m.OrgId == orgId);
        if (since.HasValue) q = q.Where(m => m.CreatedAtUtc >= since.Value);
        var rows = await q.GroupBy(m => m.Type).Select(g => new
        {
            Type = g.Key, Count = g.Count(), Signed = g.Sum(x => x.Quantity),
            Absolute = g.Sum(x => x.Quantity < 0 ? -x.Quantity : x.Quantity)
        }).ToListAsync(ct);
        return rows.Select(r => new MovementTypeAggregate(r.Type.ToString(), r.Count, r.Signed, r.Absolute)).ToList();
    }

    public async Task<List<ItemConsumptionAggregate>> ItemConsumptionAggregatesAsync(Guid orgId,
        DateTimeOffset since, CancellationToken ct = default)
    {
        var rows = await (from tx in db.MaterialIssueTransactions.IgnoreQueryFilters().AsNoTracking()
                          join i in db.MaterialIssues.IgnoreQueryFilters().AsNoTracking() on tx.IssueId equals i.IssueId
                          where tx.OrgId == orgId && tx.CreatedAtUtc >= since
                             && (tx.Kind == MaterialIssueTransactionKind.Consumption || tx.Kind == MaterialIssueTransactionKind.Waste)
                          group tx by new { i.ItemId, tx.Kind } into g
                          select new { g.Key.ItemId, g.Key.Kind, Quantity = g.Sum(x => x.Quantity), Count = g.Count() }).ToListAsync(ct);
        var itemIds = rows.Select(r => r.ItemId).Distinct().ToList();
        var items = await db.InventoryItems.IgnoreQueryFilters().AsNoTracking()
            .Where(i => i.OrgId == orgId && itemIds.Contains(i.ItemId)).ToListAsync(ct);
        var output = new List<ItemConsumptionAggregate>();
        foreach (var group in rows.GroupBy(r => r.ItemId))
        {
            var item = items.FirstOrDefault(i => i.ItemId == group.Key);
            output.Add(new ItemConsumptionAggregate(group.Key, item?.Sku ?? "?", item?.Name ?? "?",
                group.Where(x => x.Kind == MaterialIssueTransactionKind.Consumption).Sum(x => x.Quantity),
                group.Where(x => x.Kind == MaterialIssueTransactionKind.Waste).Sum(x => x.Quantity),
                group.Sum(x => x.Count)));
        }
        return output;
    }

    public async Task<List<MovementPeriodAggregate>> MovementPeriodAggregatesAsync(Guid orgId, DateTimeOffset since,
        CancellationToken ct = default)
    {
        var rows = await db.StockMovements.IgnoreQueryFilters().AsNoTracking()
            .Where(m => m.OrgId == orgId && m.CreatedAtUtc >= since)
            .Select(m => new { m.CreatedAtUtc, m.Type, m.Quantity }).ToListAsync(ct);
        return rows.GroupBy(r => new { r.CreatedAtUtc.Year, r.CreatedAtUtc.Month, r.Type })
            .Select(g => new MovementPeriodAggregate(g.Key.Year, g.Key.Month, g.Key.Type.ToString(), g.Count(), g.Sum(x => x.Quantity)))
            .ToList();
    }

    public Task<List<StockMovement>> ListMovementsByTransferAsync(Guid orgId, Guid transferId,
        CancellationToken ct = default) =>
        db.StockMovements.IgnoreQueryFilters().AsNoTracking()
            .Where(m => m.OrgId == orgId && m.TransferId == transferId)
            .OrderBy(m => m.CreatedAtUtc).ToListAsync(ct);

    public Task<List<MaterialIssue>> ListLegacyUntrackedIssuesAsync(Guid orgId, int cap,
        CancellationToken ct = default) =>
        db.MaterialIssues.IgnoreQueryFilters().AsNoTracking()
            .Where(i => i.OrgId == orgId && i.LotId == null)
            .OrderByDescending(i => i.IssuedAtUtc).Take(Math.Clamp(cap, 1, 1000)).ToListAsync(ct);
}
