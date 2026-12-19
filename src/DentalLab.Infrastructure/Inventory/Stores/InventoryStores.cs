// INV-1: inventory store implementations (thin EF wrappers; guards live in InventoryService).
// Reads use IgnoreQueryFilters + explicit org checks (defense in depth, M04 convention).

using DentalLab.Application.Inventory.Ports;
using DentalLab.Domain.Inventory;
using DentalLab.Domain.Quality;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Inventory.Stores;

public sealed class InventoryItemStore(OperationsDbContext db) : IInventoryItemStore
{
    public Task<InventoryItem?> GetAsync(Guid itemId, CancellationToken ct = default) =>
        db.InventoryItems.IgnoreQueryFilters().FirstOrDefaultAsync(i => i.ItemId == itemId, ct);

    public async Task<ItemPage> SearchAsync(Guid orgId, string? query, string? category, bool? isActive,
        int page, int pageSize, CancellationToken ct = default, string? sort = null)
    {
        var q = db.InventoryItems.IgnoreQueryFilters().AsNoTracking().Where(i => i.OrgId == orgId);
        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim();
            q = q.Where(i => i.Sku.Contains(term) || i.Name.Contains(term));
        }
        if (!string.IsNullOrWhiteSpace(category)) q = q.Where(i => i.Category == category.Trim());
        if (isActive.HasValue) q = q.Where(i => i.IsActive == isActive.Value);
        var total = await q.CountAsync(ct);
        var ordered = (sort ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "name" => (IOrderedQueryable<InventoryItem>)q.OrderBy(i => i.Name),
            // No UpdatedAt column exists: "newest" is creation order, labeled honestly.
            "newest" => (IOrderedQueryable<InventoryItem>)q.OrderByDescending(i => i.CreatedAtUtc),
            _ => (IOrderedQueryable<InventoryItem>)q.OrderBy(i => i.Sku),
        };
        var items = await ordered.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new ItemPage(items, total);
    }

    public Task<bool> SkuExistsAsync(Guid orgId, string sku, Guid? exceptItemId = null, CancellationToken ct = default) =>
        db.InventoryItems.IgnoreQueryFilters().AsNoTracking()
            .AnyAsync(i => i.OrgId == orgId && i.Sku == sku && (!exceptItemId.HasValue || i.ItemId != exceptItemId.Value), ct);

    public Task<bool> BarcodeExistsAsync(Guid orgId, string barcode, Guid? exceptItemId = null, CancellationToken ct = default) =>
        db.InventoryItems.IgnoreQueryFilters().AsNoTracking()
            .AnyAsync(i => i.OrgId == orgId && i.Barcode == barcode
                && (!exceptItemId.HasValue || i.ItemId != exceptItemId.Value), ct);

    public Task<bool> HasMovementsAsync(Guid orgId, Guid itemId, CancellationToken ct = default) =>
        db.StockMovements.IgnoreQueryFilters().AsNoTracking()
            .AnyAsync(m => m.OrgId == orgId && m.ItemId == itemId, ct);

    public async Task AddAsync(InventoryItem item, CancellationToken ct = default) =>
        await db.InventoryItems.AddAsync(item, ct);

    public Task UpdateAsync(InventoryItem item, CancellationToken ct = default)
    {
        db.InventoryItems.Update(item);
        return Task.CompletedTask;
    }
}

public sealed class StockLocationStore(OperationsDbContext db) : IStockLocationStore
{
    public Task<StockLocation?> GetAsync(Guid locationId, CancellationToken ct = default) =>
        db.StockLocations.IgnoreQueryFilters().FirstOrDefaultAsync(l => l.LocationId == locationId, ct);

    public Task<List<StockLocation>> ListAsync(Guid orgId, bool? isActive, CancellationToken ct = default)
    {
        var q = db.StockLocations.IgnoreQueryFilters().AsNoTracking().Where(l => l.OrgId == orgId);
        if (isActive.HasValue) q = q.Where(l => l.IsActive == isActive.Value);
        // Master data (dozens of rows): hard cap instead of open-ended growth.
        return q.OrderBy(l => l.Name).Take(1000).ToListAsync(ct);
    }

    public Task<bool> NameExistsAsync(Guid orgId, string name, CancellationToken ct = default) =>
        db.StockLocations.IgnoreQueryFilters().AsNoTracking()
            .AnyAsync(l => l.OrgId == orgId && l.Name == name, ct);

    public Task<bool> CodeExistsAsync(Guid orgId, string code, Guid? exceptLocationId = null,
        CancellationToken ct = default) =>
        db.StockLocations.IgnoreQueryFilters().AsNoTracking()
            .AnyAsync(l => l.OrgId == orgId && l.Code == code
                && (!exceptLocationId.HasValue || l.LocationId != exceptLocationId.Value), ct);

    public async Task AddAsync(StockLocation location, CancellationToken ct = default) =>
        await db.StockLocations.AddAsync(location, ct);

    public Task UpdateAsync(StockLocation location, CancellationToken ct = default)
    {
        db.StockLocations.Update(location);
        return Task.CompletedTask;
    }
}

public sealed class StockMovementStore(OperationsDbContext db) : IStockMovementStore
{
    // On-hand-affecting types only (Reserve/Release rows are trace-only by design).
    private static readonly StockMovementType[] OnHandTypes =
    [
        StockMovementType.Opening, StockMovementType.Receipt, StockMovementType.Consume,
        StockMovementType.Waste, StockMovementType.Adjust, StockMovementType.TransferOut,
        StockMovementType.TransferIn, StockMovementType.Issue, StockMovementType.Return,
        StockMovementType.LotSplitOut, StockMovementType.LotSplitIn
    ];

    public Task<StockMovement?> GetAsync(Guid movementId, CancellationToken ct = default) =>
        db.StockMovements.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(m => m.MovementId == movementId, ct);

    public Task<bool> LotReceivedAsync(Guid orgId, Guid itemId, string lot, CancellationToken ct = default) =>
        db.StockMovements.IgnoreQueryFilters().AsNoTracking().AnyAsync(
            m => m.OrgId == orgId && m.ItemId == itemId && m.Type == StockMovementType.Receipt && m.Lot == lot, ct);

    public Task<StockMovement?> FindByOpKeyAsync(Guid orgId, string opKey, CancellationToken ct = default) =>
        db.StockMovements.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(m => m.OrgId == orgId && m.OpKey == opKey, ct);

    public async Task<List<StockMovement>> ListAsync(Guid orgId, Guid? itemId, Guid? locationId,
        Guid? caseId, Guid? taskId, string? type, int page, int pageSize, CancellationToken ct = default,
        Guid? reservationId = null)
    {
        var q = Filtered(orgId, itemId, locationId, caseId, taskId, type, reservationId);
        return await q.OrderByDescending(m => m.CreatedAtUtc)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
    }

    public Task<List<StockMovement>> ListSinceAsync(Guid orgId, Guid? itemId, DateTimeOffset since,
        int cap, CancellationToken ct = default) =>
        db.StockMovements.IgnoreQueryFilters().AsNoTracking()
            .Where(m => m.OrgId == orgId && m.CreatedAtUtc >= since
                && (!itemId.HasValue || m.ItemId == itemId.Value))
            .OrderByDescending(m => m.CreatedAtUtc).Take(cap).ToListAsync(ct);

    public Task<int> CountAsync(Guid orgId, Guid? itemId, Guid? locationId,
        Guid? caseId, Guid? taskId, string? type, CancellationToken ct = default,
        Guid? reservationId = null) =>
        Filtered(orgId, itemId, locationId, caseId, taskId, type, reservationId).CountAsync(ct);

    private IQueryable<StockMovement> Filtered(Guid orgId, Guid? itemId, Guid? locationId,
        Guid? caseId, Guid? taskId, string? type, Guid? reservationId = null)
    {
        var q = db.StockMovements.IgnoreQueryFilters().AsNoTracking().Where(m => m.OrgId == orgId);
        if (itemId.HasValue) q = q.Where(m => m.ItemId == itemId.Value);
        if (locationId.HasValue) q = q.Where(m => m.LocationId == locationId.Value);
        if (caseId.HasValue) q = q.Where(m => m.CaseId == caseId.Value);
        if (taskId.HasValue) q = q.Where(m => m.TaskId == taskId.Value);
        if (reservationId.HasValue) q = q.Where(m => m.ReservationId == reservationId.Value);
        if (!string.IsNullOrWhiteSpace(type) && Enum.TryParse<StockMovementType>(type, true, out var parsed))
            q = q.Where(m => m.Type == parsed);
        return q;
    }

    public Task<decimal> OnHandAsync(Guid orgId, Guid itemId, Guid locationId, CancellationToken ct = default) =>
        db.StockMovements.IgnoreQueryFilters().AsNoTracking()
            .Where(m => m.OrgId == orgId && m.ItemId == itemId && m.LocationId == locationId
                && OnHandTypes.Contains(m.Type))
            .SumAsync(m => (decimal?)m.Quantity, ct)
            .ContinueWith(t => t.Result ?? 0m, ct);

    public async Task<Dictionary<(Guid ItemId, Guid LocationId), decimal>> OnHandByCellAsync(
        Guid orgId, IReadOnlyCollection<Guid> itemIds, IReadOnlyCollection<Guid> locationIds,
        CancellationToken ct = default)
    {
        var cells = new Dictionary<(Guid ItemId, Guid LocationId), decimal>();
        if (itemIds.Count == 0 || locationIds.Count == 0) return cells;
        var ids = itemIds.ToArray();
        var locs = locationIds.ToArray();
        var rows = await db.StockMovements.IgnoreQueryFilters().AsNoTracking()
            .Where(m => m.OrgId == orgId && ids.Contains(m.ItemId) && m.LocationId != null
                && locs.Contains(m.LocationId.Value) && OnHandTypes.Contains(m.Type))
            .GroupBy(m => new { m.ItemId, m.LocationId })
            .Select(g => new { g.Key.ItemId, LocationId = g.Key.LocationId!.Value, Quantity = g.Sum(x => x.Quantity) })
            .ToListAsync(ct);
        foreach (var row in rows) cells[(row.ItemId, row.LocationId)] = row.Quantity;
        return cells;
    }

    public Task<decimal> OnHandByLotAsync(Guid orgId, Guid lotId, Guid? locationId = null,
        CancellationToken ct = default) =>
        db.StockMovements.IgnoreQueryFilters().AsNoTracking()
            .Where(m => m.OrgId == orgId && m.LotId == lotId
                && (!locationId.HasValue || m.LocationId == locationId)
                && OnHandTypes.Contains(m.Type))
            .SumAsync(m => (decimal?)m.Quantity, ct)
            .ContinueWith(t => t.Result ?? 0m, ct);

    public async Task<decimal> IneligibleOnHandAsync(Guid orgId, Guid itemId, Guid locationId,
        DateOnly today, bool requiresExpiry, CancellationToken ct = default)
    {
        var lotTotals = (await db.StockMovements.IgnoreQueryFilters().AsNoTracking()
            .Where(m => m.OrgId == orgId && m.ItemId == itemId && m.LocationId == locationId
                && m.LotId != null && OnHandTypes.Contains(m.Type))
            .GroupBy(m => m.LotId)
            .Select(g => new { LotId = g.Key, Quantity = g.Sum(x => x.Quantity) })
            .ToListAsync(ct))
            .Where(r => r.LotId.HasValue && r.Quantity > 0)
            .ToList();
        if (lotTotals.Count == 0) return 0m;

        var lotIds = lotTotals.Select(r => r.LotId!.Value).ToList();
        var lots = await db.InventoryLots.IgnoreQueryFilters().AsNoTracking()
            .Where(l => l.OrgId == orgId && lotIds.Contains(l.LotId))
            .Select(l => new { l.LotId, l.Status, l.ExpiryDate, l.UsableUntilDate })
            .ToDictionaryAsync(l => l.LotId, ct);
        var held = await db.QualityHolds.IgnoreQueryFilters().AsNoTracking()
            .Where(h => h.OrgId == orgId && h.ScopeKind == HoldScopeKind.InventoryLot
                && h.Status == QualityHoldStatus.Active && lotIds.Contains(h.ScopeId))
            .Select(h => h.ScopeId)
            .Distinct()
            .ToListAsync(ct);
        var heldSet = held.ToHashSet();
        var quarantines = await db.StockQuarantines.IgnoreQueryFilters().AsNoTracking()
            .Where(q => q.OrgId == orgId && q.ItemId == itemId && q.LocationId == locationId
                && q.Status == QuarantineStatus.Open)
            .Select(q => new { q.LotId, q.BaseQuantity })
            .ToListAsync(ct);

        decimal blocked = 0m;
        foreach (var row in lotTotals)
        {
            var lotId = row.LotId!.Value;
            if (!lots.TryGetValue(lotId, out var lot)) continue;
            var effectiveExpiry = lot.UsableUntilDate ?? lot.ExpiryDate;
            var ineligible = lot.Status != InventoryLotStatus.Accepted
                || (effectiveExpiry.HasValue && effectiveExpiry.Value < today)
                || (requiresExpiry && !effectiveExpiry.HasValue)
                || heldSet.Contains(lotId);
            if (ineligible) blocked += row.Quantity;
            else blocked += quarantines.Where(q => q.LotId == lotId).Sum(q => q.BaseQuantity);
        }
        // Item-level quarantines (no lot) block that quantity from the location pool.
        blocked += quarantines.Where(q => q.LotId == null).Sum(q => q.BaseQuantity);
        return blocked;
    }

    public async Task<Dictionary<(Guid ItemId, Guid LocationId), decimal>> IneligibleOnHandByCellAsync(
        Guid orgId, IReadOnlyCollection<Guid> itemIds, IReadOnlyCollection<Guid> locationIds,
        IReadOnlyDictionary<Guid, bool> requiresExpiryByItem, DateOnly today,
        CancellationToken ct = default)
    {
        var result = new Dictionary<(Guid ItemId, Guid LocationId), decimal>();
        if (itemIds.Count == 0 || locationIds.Count == 0) return result;
        var ids = itemIds.ToArray();
        var locs = locationIds.ToArray();
        var rows = (await db.StockMovements.IgnoreQueryFilters().AsNoTracking()
            .Where(m => m.OrgId == orgId && ids.Contains(m.ItemId) && m.LocationId != null
                && locs.Contains(m.LocationId.Value) && m.LotId != null && OnHandTypes.Contains(m.Type))
            .GroupBy(m => new { m.ItemId, m.LocationId, m.LotId })
            .Select(g => new
            {
                g.Key.ItemId,
                LocationId = g.Key.LocationId!.Value,
                LotId = g.Key.LotId!.Value,
                Quantity = g.Sum(x => x.Quantity)
            })
            .ToListAsync(ct))
            .Where(r => r.Quantity > 0)
            .ToList();
        if (rows.Count == 0) return result;

        var lotIds = rows.Select(r => r.LotId).Distinct().ToList();
        var lots = await db.InventoryLots.IgnoreQueryFilters().AsNoTracking()
            .Where(l => l.OrgId == orgId && lotIds.Contains(l.LotId))
            .Select(l => new { l.LotId, l.Status, l.ExpiryDate, l.UsableUntilDate })
            .ToDictionaryAsync(l => l.LotId, ct);
        var heldSet = (await db.QualityHolds.IgnoreQueryFilters().AsNoTracking()
                .Where(h => h.OrgId == orgId && h.ScopeKind == HoldScopeKind.InventoryLot
                    && h.Status == QualityHoldStatus.Active && lotIds.Contains(h.ScopeId))
                .Select(h => h.ScopeId)
                .Distinct()
                .ToListAsync(ct))
            .ToHashSet();
        var quarantines = await db.StockQuarantines.IgnoreQueryFilters().AsNoTracking()
            .Where(q => q.OrgId == orgId && ids.Contains(q.ItemId) && locs.Contains(q.LocationId)
                && q.Status == QuarantineStatus.Open)
            .Select(q => new { q.ItemId, q.LocationId, q.LotId, q.BaseQuantity })
            .ToListAsync(ct);
        var lotQuarantine = quarantines.Where(q => q.LotId.HasValue)
            .GroupBy(q => (q.ItemId, q.LocationId, LotId: q.LotId!.Value))
            .ToDictionary(g => g.Key, g => g.Sum(x => x.BaseQuantity));
        var itemQuarantine = quarantines.Where(q => !q.LotId.HasValue)
            .GroupBy(q => (q.ItemId, q.LocationId))
            .ToDictionary(g => g.Key, g => g.Sum(x => x.BaseQuantity));

        foreach (var row in rows)
        {
            if (!lots.TryGetValue(row.LotId, out var lot)) continue;
            var requiresExpiry = requiresExpiryByItem.TryGetValue(row.ItemId, out var re) && re;
            var effectiveExpiry = lot.UsableUntilDate ?? lot.ExpiryDate;
            var ineligible = lot.Status != InventoryLotStatus.Accepted
                || (effectiveExpiry.HasValue && effectiveExpiry.Value < today)
                || (requiresExpiry && !effectiveExpiry.HasValue)
                || heldSet.Contains(row.LotId);
            var key = (row.ItemId, row.LocationId);
            if (ineligible)
            {
                result[key] = result.GetValueOrDefault(key) + row.Quantity;
            }
            else if (lotQuarantine.TryGetValue((row.ItemId, row.LocationId, row.LotId), out var blocked))
            {
                result[key] = result.GetValueOrDefault(key) + blocked;
            }
        }
        // Item-level quarantines (no lot) block that quantity from the location pool.
        foreach (var pair in itemQuarantine)
            result[pair.Key] = result.GetValueOrDefault(pair.Key) + pair.Value;
        return result;
    }

    public Task<decimal> QuarantinedQuantityAsync(Guid orgId, Guid itemId, Guid locationId, Guid? lotId,
        CancellationToken ct = default) =>
        db.StockQuarantines.IgnoreQueryFilters().AsNoTracking()
            .Where(q => q.OrgId == orgId && q.ItemId == itemId && q.LocationId == locationId
                && q.Status == QuarantineStatus.Open && (lotId.HasValue ? q.LotId == lotId.Value : q.LotId == null))
            .SumAsync(q => (decimal?)q.BaseQuantity, ct).ContinueWith(t => t.Result ?? 0m, ct);

    public async Task<List<LotLocationQuantity>> LotQuantitiesAsync(Guid orgId, Guid? itemId,
        Guid? lotId, CancellationToken ct = default)
    {
        var rows = await db.StockMovements.IgnoreQueryFilters().AsNoTracking()
            .Where(m => m.OrgId == orgId && m.LotId != null && m.LocationId != null
                && (!itemId.HasValue || m.ItemId == itemId.Value)
                && (!lotId.HasValue || m.LotId == lotId.Value)
                && OnHandTypes.Contains(m.Type))
            .GroupBy(m => new { m.LotId, m.LocationId })
            .Select(g => new { g.Key.LotId, g.Key.LocationId, Quantity = g.Sum(x => x.Quantity) })
            .ToListAsync(ct);
        return rows.Where(r => r.Quantity != 0)
            .Select(r => new LotLocationQuantity(r.LotId!.Value, r.LocationId!.Value, r.Quantity))
            .ToList();
    }

    public async Task<List<PhysicalQuantityRow>> PhysicalQuantitiesAsync(Guid orgId,
        Guid locationId, Guid? itemId, Guid? lotId, CancellationToken ct = default)
    {
        var rows = await db.StockMovements.IgnoreQueryFilters().AsNoTracking()
            .Where(m => m.OrgId == orgId && m.LocationId == locationId
                && (!itemId.HasValue || m.ItemId == itemId.Value)
                && (!lotId.HasValue || m.LotId == lotId.Value)
                && OnHandTypes.Contains(m.Type))
            .GroupBy(m => new { m.ItemId, m.LotId })
            .Select(g => new { g.Key.ItemId, g.Key.LotId, Quantity = g.Sum(x => x.Quantity) })
            .ToListAsync(ct);
        return rows.Where(r => r.Quantity != 0)
            .Select(r => new PhysicalQuantityRow(r.ItemId, r.LotId, r.Quantity))
            .ToList();
    }

    public Task<List<StockMovement>> ListByLotAsync(Guid orgId, Guid lotId, int cap,
        CancellationToken ct = default) =>
        db.StockMovements.IgnoreQueryFilters().AsNoTracking()
            .Where(m => m.OrgId == orgId && m.LotId == lotId)
            .OrderBy(m => m.CreatedAtUtc).Take(cap).ToListAsync(ct);

    public Task<bool> HasOpeningAsync(Guid orgId, Guid itemId, Guid locationId, CancellationToken ct = default) =>
        db.StockMovements.IgnoreQueryFilters().AsNoTracking()
            .AnyAsync(m => m.OrgId == orgId && m.ItemId == itemId && m.LocationId == locationId
                && m.Type == StockMovementType.Opening, ct);

    public async Task AddAsync(StockMovement movement, CancellationToken ct = default) =>
        await db.StockMovements.AddAsync(movement, ct);
}

public sealed class ReservationStore(OperationsDbContext db) : IReservationStore
{
    public Task<Reservation?> GetAsync(Guid reservationId, CancellationToken ct = default) =>
        db.Reservations.IgnoreQueryFilters().FirstOrDefaultAsync(r => r.ReservationId == reservationId, ct);

    public Task<Reservation?> FindByOpKeyAsync(Guid orgId, string opKey, CancellationToken ct = default) =>
        db.Reservations.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(r => r.OrgId == orgId && r.OpKey == opKey, ct);

    public async Task<ReservationPage> SearchAsync(Guid orgId, Guid? itemId, Guid? caseId, Guid? taskId,
        string? status, int page, int pageSize, CancellationToken ct = default)
    {
        var q = db.Reservations.IgnoreQueryFilters().AsNoTracking().Where(r => r.OrgId == orgId);
        if (itemId.HasValue) q = q.Where(r => r.ItemId == itemId.Value);
        if (caseId.HasValue) q = q.Where(r => r.CaseId == caseId.Value);
        if (taskId.HasValue) q = q.Where(r => r.TaskId == taskId.Value);
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<ReservationStatus>(status, true, out var parsed))
            q = q.Where(r => r.Status == parsed);
        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(r => r.CreatedAtUtc)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new ReservationPage(items, total);
    }

    public Task<decimal> ReservedTotalAsync(Guid orgId, Guid itemId, Guid locationId, CancellationToken ct = default) =>
        db.Reservations.IgnoreQueryFilters().AsNoTracking()
            .Where(r => r.OrgId == orgId && r.ItemId == itemId && r.LocationId == locationId
                && r.Status == ReservationStatus.Active)
            .SumAsync(r => (decimal?)r.RemainingQty, ct)
            .ContinueWith(t => t.Result ?? 0m, ct);

    public async Task<Dictionary<(Guid ItemId, Guid LocationId), decimal>> ReservedTotalByCellAsync(
        Guid orgId, IReadOnlyCollection<Guid> itemIds, IReadOnlyCollection<Guid> locationIds,
        CancellationToken ct = default)
    {
        var cells = new Dictionary<(Guid ItemId, Guid LocationId), decimal>();
        if (itemIds.Count == 0 || locationIds.Count == 0) return cells;
        var ids = itemIds.ToArray();
        var locs = locationIds.ToArray();
        var rows = await db.Reservations.IgnoreQueryFilters().AsNoTracking()
            .Where(r => r.OrgId == orgId && ids.Contains(r.ItemId) && locs.Contains(r.LocationId)
                && r.Status == ReservationStatus.Active)
            .GroupBy(r => new { r.ItemId, r.LocationId })
            .Select(g => new { g.Key.ItemId, g.Key.LocationId, Quantity = g.Sum(x => x.RemainingQty) })
            .ToListAsync(ct);
        foreach (var row in rows) cells[(row.ItemId, row.LocationId)] = row.Quantity;
        return cells;
    }

    public Task<decimal> ReservedTotalForLotAsync(Guid orgId, Guid itemId, Guid locationId, Guid lotId,
        CancellationToken ct = default) =>
        db.Reservations.IgnoreQueryFilters().AsNoTracking()
            .Where(r => r.OrgId == orgId && r.ItemId == itemId && r.LocationId == locationId
                && r.LotId == lotId && r.Status == ReservationStatus.Active)
            .SumAsync(r => (decimal?)r.RemainingQty, ct)
            .ContinueWith(t => t.Result ?? 0m, ct);

    public Task<List<Reservation>> ListActiveForLotAsync(Guid orgId, Guid lotId, int cap,
        CancellationToken ct = default) =>
        db.Reservations.IgnoreQueryFilters().AsNoTracking()
            .Where(r => r.OrgId == orgId && r.LotId == lotId && r.Status == ReservationStatus.Active)
            .OrderBy(r => r.CreatedAtUtc).Take(cap).ToListAsync(ct);

    public async Task AddAsync(Reservation reservation, CancellationToken ct = default) =>
        await db.Reservations.AddAsync(reservation, ct);

    public Task UpdateAsync(Reservation reservation, CancellationToken ct = default)
    {
        var tracked = db.Reservations.Local.FirstOrDefault(x => x.ReservationId == reservation.ReservationId);
        if (tracked is not null && !ReferenceEquals(tracked, reservation))
            db.Entry(tracked).CurrentValues.SetValues(reservation);
        else if (db.Entry(reservation).State == EntityState.Detached)
            db.Reservations.Update(reservation);
        return Task.CompletedTask;
    }
}

// Phase 33: lot master, approved conversions and material issue persistence.
// These stores never write a stock balance; lot/issue quantities are derived from
// the StockMovements ledger by the application services.
public sealed class InventoryUnitConversionStore(OperationsDbContext db) : IInventoryUnitConversionStore
{
    public Task<InventoryUnitConversion?> GetAsync(Guid conversionId, CancellationToken ct = default) =>
        db.InventoryUnitConversions.IgnoreQueryFilters()
            .FirstOrDefaultAsync(c => c.ConversionId == conversionId, ct);

    public Task<List<InventoryUnitConversion>> ListForItemAsync(Guid orgId, Guid itemId,
        CancellationToken ct = default) =>
        db.InventoryUnitConversions.IgnoreQueryFilters().AsNoTracking()
            .Where(c => c.OrgId == orgId && c.ItemId == itemId)
            .OrderBy(c => c.FromUnit).ThenBy(c => c.ToUnit).ThenByDescending(c => c.EffectiveFrom)
            .ToListAsync(ct);

    public async Task<UnitConversionPage> SearchAsync(Guid orgId, bool? approved, int page,
        int pageSize, CancellationToken ct = default)
    {
        var query = db.InventoryUnitConversions.IgnoreQueryFilters().AsNoTracking()
            .Where(c => c.OrgId == orgId);
        if (approved.HasValue) query = query.Where(c => c.Approved == approved.Value);
        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(c => c.CreatedAtUtc).ThenBy(c => c.ConversionId)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new UnitConversionPage(items, total);
    }

    public Task<InventoryUnitConversion?> FindApprovedAsync(Guid orgId, Guid itemId,
        string fromUnit, string toUnit, DateOnly onDate, CancellationToken ct = default) =>
        db.InventoryUnitConversions.IgnoreQueryFilters().AsNoTracking()
            .Where(c => c.OrgId == orgId && c.ItemId == itemId && c.Approved
                && c.FromUnit == fromUnit && c.ToUnit == toUnit
                && c.EffectiveFrom <= onDate
                && (!c.EffectiveTo.HasValue || c.EffectiveTo.Value >= onDate))
            .OrderByDescending(c => c.EffectiveFrom)
            .FirstOrDefaultAsync(ct);

    public Task<bool> ExistsAsync(Guid orgId, Guid itemId, string fromUnit, string toUnit,
        DateOnly effectiveFrom, CancellationToken ct = default) =>
        db.InventoryUnitConversions.IgnoreQueryFilters().AnyAsync(
            c => c.OrgId == orgId && c.ItemId == itemId
                && c.FromUnit == fromUnit && c.ToUnit == toUnit
                && c.EffectiveFrom == effectiveFrom, ct);

    public Task AddAsync(InventoryUnitConversion conversion, CancellationToken ct = default)
    {
        db.InventoryUnitConversions.Add(conversion);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(InventoryUnitConversion conversion, CancellationToken ct = default)
    {
        var tracked = db.InventoryUnitConversions.Local.FirstOrDefault(x => x.ConversionId == conversion.ConversionId);
        if (tracked is not null && !ReferenceEquals(tracked, conversion))
            db.Entry(tracked).CurrentValues.SetValues(conversion);
        else if (db.Entry(conversion).State == EntityState.Detached)
            db.InventoryUnitConversions.Update(conversion);
        return Task.CompletedTask;
    }

    public Task DeleteAsync(InventoryUnitConversion conversion, CancellationToken ct = default)
    {
        var tracked = db.InventoryUnitConversions.Local.FirstOrDefault(x => x.ConversionId == conversion.ConversionId);
        db.InventoryUnitConversions.Remove(tracked ?? conversion);
        return Task.CompletedTask;
    }
}

public sealed class InventoryLotStore(OperationsDbContext db) : IInventoryLotStore
{
    public Task<InventoryLot?> GetAsync(Guid lotId, CancellationToken ct = default) =>
        db.InventoryLots.IgnoreQueryFilters().FirstOrDefaultAsync(l => l.LotId == lotId, ct);

    public Task<InventoryLot?> GetByNumberAsync(Guid orgId, Guid itemId, string lotNumber,
        CancellationToken ct = default) =>
        db.InventoryLots.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(l => l.OrgId == orgId && l.ItemId == itemId && l.LotNumber == lotNumber, ct);

    public async Task<LotPage> SearchAsync(Guid orgId, Guid? itemId, string? status, string? query,
        bool? expiringOnly, int page, int pageSize, CancellationToken ct = default)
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
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        if (expiringOnly == true) q = q.Where(l => l.ExpiryDate != null && l.ExpiryDate <= today.AddDays(30));
        var total = await q.CountAsync(ct);
        var rows = await q.OrderBy(l => l.ExpiryDate ?? DateOnly.MaxValue)
            .ThenBy(l => l.ReceivedAtUtc)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new LotPage(rows, total);
    }

    public Task<List<InventoryLot>> ListByItemAsync(Guid orgId, Guid itemId, int cap,
        CancellationToken ct = default) =>
        db.InventoryLots.IgnoreQueryFilters().AsNoTracking()
            .Where(l => l.OrgId == orgId && l.ItemId == itemId)
            .OrderBy(l => l.ExpiryDate ?? DateOnly.MaxValue).Take(cap).ToListAsync(ct);

    public Task<List<InventoryLot>> ListExpiringAsync(Guid orgId, DateOnly before, int cap,
        CancellationToken ct = default) =>
        db.InventoryLots.IgnoreQueryFilters().AsNoTracking()
            .Where(l => l.OrgId == orgId && l.ExpiryDate != null && l.ExpiryDate <= before
                && l.Status != InventoryLotStatus.Disposed && l.Status != InventoryLotStatus.Depleted)
            .OrderBy(l => l.ExpiryDate).Take(cap).ToListAsync(ct);

    public Task AddAsync(InventoryLot lot, CancellationToken ct = default)
    {
        db.InventoryLots.Add(lot);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(InventoryLot lot, CancellationToken ct = default)
    {
        var tracked = db.InventoryLots.Local.FirstOrDefault(x => x.LotId == lot.LotId);
        if (tracked is not null && !ReferenceEquals(tracked, lot))
            db.Entry(tracked).CurrentValues.SetValues(lot);
        else if (db.Entry(lot).State == EntityState.Detached)
            db.InventoryLots.Update(lot);
        return Task.CompletedTask;
    }
}

public sealed class MaterialIssueStore(OperationsDbContext db) : IMaterialIssueStore
{
    public Task<MaterialIssue?> GetAsync(Guid issueId, CancellationToken ct = default) =>
        db.MaterialIssues.IgnoreQueryFilters().FirstOrDefaultAsync(i => i.IssueId == issueId, ct);

    public Task<MaterialIssue?> FindByOpKeyAsync(Guid orgId, string opKey, CancellationToken ct = default) =>
        db.MaterialIssues.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(i => i.OrgId == orgId && i.OpKey == opKey, ct);

    public async Task<MaterialIssuePage> SearchAsync(Guid orgId, Guid? itemId, Guid? lotId,
        Guid? caseId, Guid? taskId, string? status, int page, int pageSize,
        CancellationToken ct = default)
    {
        var q = db.MaterialIssues.IgnoreQueryFilters().AsNoTracking().Where(i => i.OrgId == orgId);
        if (itemId.HasValue) q = q.Where(i => i.ItemId == itemId.Value);
        if (lotId.HasValue) q = q.Where(i => i.LotId == lotId.Value);
        if (caseId.HasValue) q = q.Where(i => i.CaseId == caseId.Value);
        if (taskId.HasValue) q = q.Where(i => i.TaskId == taskId.Value);
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<MaterialIssueStatus>(status, true, out var parsed))
            q = q.Where(i => i.Status == parsed);
        var total = await q.CountAsync(ct);
        var rows = await q.OrderByDescending(i => i.IssuedAtUtc)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new MaterialIssuePage(rows, total);
    }

    public Task AddAsync(MaterialIssue issue, CancellationToken ct = default)
    {
        db.MaterialIssues.Add(issue);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(MaterialIssue issue, CancellationToken ct = default)
    {
        var tracked = db.MaterialIssues.Local.FirstOrDefault(x => x.IssueId == issue.IssueId);
        if (tracked is not null && !ReferenceEquals(tracked, issue))
            db.Entry(tracked).CurrentValues.SetValues(issue);
        else if (db.Entry(issue).State == EntityState.Detached)
            db.MaterialIssues.Update(issue);
        return Task.CompletedTask;
    }

    public Task<List<MaterialIssueTransaction>> ListTransactionsAsync(Guid orgId, Guid issueId,
        int cap, CancellationToken ct = default) =>
        db.MaterialIssueTransactions.IgnoreQueryFilters().AsNoTracking()
            .Where(t => t.OrgId == orgId && t.IssueId == issueId)
            .OrderBy(t => t.CreatedAtUtc).Take(cap).ToListAsync(ct);

    public Task AddTransactionAsync(MaterialIssueTransaction transaction, CancellationToken ct = default)
    {
        db.MaterialIssueTransactions.Add(transaction);
        return Task.CompletedTask;
    }

    public Task<MaterialIssueTransaction?> FindTransactionByOpKeyAsync(Guid orgId, string opKey,
        CancellationToken ct = default) =>
        db.MaterialIssueTransactions.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(t => t.OrgId == orgId && t.OpKey == opKey, ct);
}

// Phase 33 Stage 6: cycle count sessions and lines. No stock balance is stored;
// approved variances post Adjust movements through InventoryCountService.
public sealed class InventoryCountStore(OperationsDbContext db) : IInventoryCountStore
{
    public Task<InventoryCountSession?> GetAsync(Guid countId, CancellationToken ct = default) =>
        db.InventoryCounts.IgnoreQueryFilters().FirstOrDefaultAsync(c => c.CountId == countId, ct);

    public async Task<CountPage> SearchAsync(Guid orgId, string? status, Guid? locationId,
        int page, int pageSize, CancellationToken ct = default)
    {
        var q = db.InventoryCounts.IgnoreQueryFilters().AsNoTracking().Where(c => c.OrgId == orgId);
        if (!string.IsNullOrWhiteSpace(status)
            && Enum.TryParse<InventoryCountStatus>(status, true, out var parsed))
            q = q.Where(c => c.Status == parsed);
        if (locationId.HasValue) q = q.Where(c => c.LocationId == locationId.Value);
        var total = await q.CountAsync(ct);
        var rows = await q.OrderByDescending(c => c.CreatedAtUtc)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new CountPage(rows, total);
    }

    public Task AddAsync(InventoryCountSession session, CancellationToken ct = default)
    {
        db.InventoryCounts.Add(session);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(InventoryCountSession session, CancellationToken ct = default)
    {
        var tracked = db.InventoryCounts.Local.FirstOrDefault(x => x.CountId == session.CountId);
        if (tracked is not null && !ReferenceEquals(tracked, session))
            db.Entry(tracked).CurrentValues.SetValues(session);
        else if (db.Entry(session).State == EntityState.Detached) db.InventoryCounts.Update(session);
        return Task.CompletedTask;
    }

    public Task<List<InventoryCountLine>> ListLinesAsync(Guid orgId, Guid countId,
        CancellationToken ct = default) =>
        db.InventoryCountLines.IgnoreQueryFilters().AsNoTracking()
            .Where(l => l.OrgId == orgId && l.CountId == countId)
            .OrderBy(l => l.LineId).ToListAsync(ct);

    public Task<InventoryCountLine?> GetLineAsync(Guid orgId, Guid countId, Guid lineId,
        CancellationToken ct = default) =>
        db.InventoryCountLines.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(l => l.OrgId == orgId && l.CountId == countId
                && l.LineId == lineId, ct);

    public Task AddLineAsync(InventoryCountLine line, CancellationToken ct = default)
    {
        db.InventoryCountLines.Add(line);
        return Task.CompletedTask;
    }

    public Task UpdateLineAsync(InventoryCountLine line, CancellationToken ct = default)
    {
        var tracked = db.InventoryCountLines.Local.FirstOrDefault(x => x.LineId == line.LineId);
        if (tracked is not null && !ReferenceEquals(tracked, line))
            db.Entry(tracked).CurrentValues.SetValues(line);
        else if (db.Entry(line).State == EntityState.Detached) db.InventoryCountLines.Update(line);
        return Task.CompletedTask;
    }
}

// Phase 33: authorized disposal records linked to the existing Waste movement.
public sealed class InventoryDisposalStore(OperationsDbContext db) : IInventoryDisposalStore
{
    public Task<InventoryDisposal?> FindByOpKeyAsync(Guid orgId, string opKey,
        CancellationToken ct = default) =>
        db.InventoryDisposals.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(d => d.OrgId == orgId && d.OpKey == opKey, ct);

    public Task<List<InventoryDisposal>> ListByLotAsync(Guid orgId, Guid lotId, int cap,
        CancellationToken ct = default) =>
        db.InventoryDisposals.IgnoreQueryFilters().AsNoTracking()
            .Where(d => d.OrgId == orgId && d.LotId == lotId)
            .OrderByDescending(d => d.CreatedAtUtc).Take(cap).ToListAsync(ct);

    public Task AddAsync(InventoryDisposal disposal, CancellationToken ct = default)
    {
        db.InventoryDisposals.Add(disposal);
        return Task.CompletedTask;
    }
}
