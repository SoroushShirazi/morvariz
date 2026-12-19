// INV-1: inventory ports (Application owns the seams, Infrastructure implements).
// Mutations participate in the caller's unit of work (single DbContext, ADR-0008 M04 amendment).

using DentalLab.Domain.Inventory;

namespace DentalLab.Application.Inventory.Ports;

public sealed record ItemPage(IReadOnlyList<InventoryItem> Items, int Total);
public sealed record MovementPage(IReadOnlyList<StockMovement> Items, int Total);
public sealed record ReservationPage(IReadOnlyList<Reservation> Items, int Total);
public sealed record LotLocationQuantity(Guid LotId, Guid LocationId, decimal Quantity);
public sealed record PhysicalQuantityRow(Guid ItemId, Guid? LotId, decimal Quantity);

public interface IInventoryItemStore
{
    Task<InventoryItem?> GetAsync(Guid itemId, CancellationToken ct = default);
    Task<ItemPage> SearchAsync(Guid orgId, string? query, string? category, bool? isActive,
        int page, int pageSize, CancellationToken ct = default, string? sort = null);
    Task<bool> SkuExistsAsync(Guid orgId, string sku, Guid? exceptItemId = null, CancellationToken ct = default);
    Task<bool> BarcodeExistsAsync(Guid orgId, string barcode, Guid? exceptItemId = null, CancellationToken ct = default);
    Task<bool> HasMovementsAsync(Guid orgId, Guid itemId, CancellationToken ct = default);
    Task AddAsync(InventoryItem item, CancellationToken ct = default);
    Task UpdateAsync(InventoryItem item, CancellationToken ct = default);
}

public interface IStockLocationStore
{
    Task<StockLocation?> GetAsync(Guid locationId, CancellationToken ct = default);
    Task<List<StockLocation>> ListAsync(Guid orgId, bool? isActive, CancellationToken ct = default);
    Task<bool> NameExistsAsync(Guid orgId, string name, CancellationToken ct = default);
    Task<bool> CodeExistsAsync(Guid orgId, string code, Guid? exceptLocationId = null, CancellationToken ct = default);
    Task AddAsync(StockLocation location, CancellationToken ct = default);
    Task UpdateAsync(StockLocation location, CancellationToken ct = default);
}

public interface IStockMovementStore
{
    Task<StockMovement?> GetAsync(Guid movementId, CancellationToken ct = default);
    Task<bool> LotReceivedAsync(Guid orgId, Guid itemId, string lot, CancellationToken ct = default);
    Task<StockMovement?> FindByOpKeyAsync(Guid orgId, string opKey, CancellationToken ct = default);
    Task<List<StockMovement>> ListAsync(Guid orgId, Guid? itemId, Guid? locationId,
        Guid? caseId, Guid? taskId, string? type, int page, int pageSize, CancellationToken ct = default,
        Guid? reservationId = null);
    /// <summary>G19: bounded movement window for demand outlook (newest first, hard-capped).</summary>
    Task<List<StockMovement>> ListSinceAsync(Guid orgId, Guid? itemId, DateTimeOffset since,
        int cap, CancellationToken ct = default);
    Task<int> CountAsync(Guid orgId, Guid? itemId, Guid? locationId,
        Guid? caseId, Guid? taskId, string? type, CancellationToken ct = default,
        Guid? reservationId = null);
    Task<decimal> OnHandAsync(Guid orgId, Guid itemId, Guid locationId, CancellationToken ct = default);
    /// <summary>Batched on-hand per (item, location) for list screens: one grouped
    /// query instead of one per cell.</summary>
    Task<Dictionary<(Guid ItemId, Guid LocationId), decimal>> OnHandByCellAsync(
        Guid orgId, IReadOnlyCollection<Guid> itemIds, IReadOnlyCollection<Guid> locationIds,
        CancellationToken ct = default);
    Task<decimal> OnHandByLotAsync(Guid orgId, Guid lotId, Guid? locationId = null,
        CancellationToken ct = default);
    /// <summary>On-hand quantity parked in lots that cannot be issued: not Accepted,
    /// expired (including post-opening usable-until), expiry-required-but-unknown,
    /// under an active quality hold, or blocked by active quarantine records.</summary>
    Task<decimal> IneligibleOnHandAsync(Guid orgId, Guid itemId, Guid locationId, DateOnly today,
        bool requiresExpiry, CancellationToken ct = default);
    /// <summary>Batched ineligible on-hand per (item, location) with the same lot and
    /// quality-hold rules as IneligibleOnHandAsync, in a fixed number of queries.</summary>
    Task<Dictionary<(Guid ItemId, Guid LocationId), decimal>> IneligibleOnHandByCellAsync(
        Guid orgId, IReadOnlyCollection<Guid> itemIds, IReadOnlyCollection<Guid> locationIds,
        IReadOnlyDictionary<Guid, bool> requiresExpiryByItem, DateOnly today,
        CancellationToken ct = default);
    Task<decimal> QuarantinedQuantityAsync(Guid orgId, Guid itemId, Guid locationId, Guid? lotId,
        CancellationToken ct = default);
    Task<List<LotLocationQuantity>> LotQuantitiesAsync(Guid orgId, Guid? itemId, Guid? lotId,
        CancellationToken ct = default);
    /// <summary>Physical ledger quantities at one location, grouped by item/lot.
    /// Used to snapshot a cycle count without storing a balance.</summary>
    Task<List<PhysicalQuantityRow>> PhysicalQuantitiesAsync(Guid orgId, Guid locationId,
        Guid? itemId, Guid? lotId, CancellationToken ct = default);
    Task<List<StockMovement>> ListByLotAsync(Guid orgId, Guid lotId, int cap,
        CancellationToken ct = default);
    Task<bool> HasOpeningAsync(Guid orgId, Guid itemId, Guid locationId, CancellationToken ct = default);
    Task AddAsync(StockMovement movement, CancellationToken ct = default);
}

public interface IReservationStore
{
    Task<Reservation?> GetAsync(Guid reservationId, CancellationToken ct = default);
    Task<Reservation?> FindByOpKeyAsync(Guid orgId, string opKey, CancellationToken ct = default);
    Task<ReservationPage> SearchAsync(Guid orgId, Guid? itemId, Guid? caseId, Guid? taskId,
        string? status, int page, int pageSize, CancellationToken ct = default);
    Task<decimal> ReservedTotalAsync(Guid orgId, Guid itemId, Guid locationId, CancellationToken ct = default);
    /// <summary>Batched active reservation totals per (item, location).</summary>
    Task<Dictionary<(Guid ItemId, Guid LocationId), decimal>> ReservedTotalByCellAsync(
        Guid orgId, IReadOnlyCollection<Guid> itemIds, IReadOnlyCollection<Guid> locationIds,
        CancellationToken ct = default);
    Task<decimal> ReservedTotalForLotAsync(Guid orgId, Guid itemId, Guid locationId, Guid lotId,
        CancellationToken ct = default);
    Task<List<Reservation>> ListActiveForLotAsync(Guid orgId, Guid lotId, int cap,
        CancellationToken ct = default);
    Task AddAsync(Reservation reservation, CancellationToken ct = default);
    Task UpdateAsync(Reservation reservation, CancellationToken ct = default);
}
