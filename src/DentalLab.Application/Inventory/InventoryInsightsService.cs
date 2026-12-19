// Module 10: inventory overview, replenishment, valuation, analytics, ledger
// reconciliation and maintenance scan. All quantities are derived from posted
// StockMovements; no stored balance projection is trusted or silently rebuilt.

using DentalLab.Application.Audit;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Inventory.Ports;
using DentalLab.Application.Quality.Ports;
using DentalLab.Application.Notifications;
using DentalLab.Application.Outbox;
using DentalLab.Domain.Common;
using DentalLab.Domain.Inventory;
using DentalLab.Domain.Organization;
using DentalLab.Domain.Quality;
using static DentalLab.Application.Inventory.AdvancedInventorySupport;

namespace DentalLab.Application.Inventory;

public static class InventoryJobTypes
{
    public const string MaintenanceScan = "inventory.maintenance-scan";
}

public sealed class InventoryInsightsService(
    IAdvancedInventoryStore store,
    IInventoryItemStore items,
    IStockLocationStore locations,
    IInventoryUnitConversionStore conversions,
    IInventoryLotStore lots,
    IStockMovementStore movements,
    IReservationStore reservations,
    IInventoryCountStore counts,
    IQualityHoldStore holds,
    IOrganizationStore orgs,
    NotificationService notifications,
    IAuditWriter audit,
    IOutboxWriter outbox,
    IUnitOfWork uow,
    IClock clock)
{
    private sealed record StockSummary(
        Guid ItemId, string Sku, string Name, string Unit, bool StockItem, bool Tracked,
        decimal OnHand, decimal Reserved, decimal Quarantined, decimal Available, decimal AwaitingInspection,
        decimal ExpiredQuantity, int ExpiredLots, decimal ExpiringQuantity, int ExpiringLots,
        int QuarantinedLots, int LotCount);

    private async Task<(List<StockLocation> Locations, Dictionary<Guid, bool> WarehouseAccess)> AccessibleLocationsAsync(
        MembershipContext ctx, CancellationToken ct)
    {
        var rows = await locations.ListAsync(ctx.OrgId, true, ct);
        var warehouses = (await store.ListWarehousesAsync(ctx.OrgId, ct)).ToDictionary(w => w.WarehouseId, w => w.Status == InventoryWarehouseStatus.Active);
        var cache = new Dictionary<Guid, bool>();
        var output = new List<StockLocation>();
        foreach (var loc in rows)
        {
            if (ctx.BranchId.HasValue && loc.BranchId.HasValue && ctx.BranchId != loc.BranchId) continue;
            if (loc.WarehouseId.HasValue)
            {
                if (!cache.TryGetValue(loc.WarehouseId.Value, out var accessible))
                {
                    accessible = true;
                    if (!warehouses.TryGetValue(loc.WarehouseId.Value, out var active) || !active) accessible = false;
                    else if (!ctx.IsOwner)
                    {
                        var wh = await store.GetWarehouseAsync(loc.WarehouseId.Value, ct);
                        if (wh?.BranchId is { } bid && ctx.BranchId.HasValue && bid != ctx.BranchId) accessible = false;
                        if (accessible && await store.WarehouseHasExplicitMembersAsync(ctx.OrgId, loc.WarehouseId.Value, ct)
                            && !await store.IsWarehouseMemberAsync(ctx.OrgId, loc.WarehouseId.Value, ctx.MembershipId, ct)) accessible = false;
                    }
                    cache[loc.WarehouseId.Value] = accessible;
                }
                if (!accessible) continue;
            }
            output.Add(loc);
        }
        return (output, cache);
    }

    private async Task<StockSummary> SummarizeItemAsync(MembershipContext ctx, InventoryItem item,
        InventorySettings settings, List<StockLocation> accessibleLocations, CancellationToken ct)
    {
        var profile = await store.GetItemProfileAsync(ctx.OrgId, item.ItemId, ct);
        var classification = profile?.Classification ?? InventoryClassification.StockItem;
        var stockItem = classification == InventoryClassification.StockItem;
        var today = Today(clock);
        var warningDate = today.AddDays(Math.Max(0, settings.ExpiryWarningDays));
        var lotRows = await lots.ListByItemAsync(ctx.OrgId, item.ItemId, 500, ct);
        var tracked = item.TrackingMode == InventoryTrackingMode.Lot || item.RequiresExpiry
            || settings.RequireBatchTracking || lotRows.Count > 0;
        if (!stockItem)
            return new StockSummary(item.ItemId, item.Sku, item.Name, item.Unit, false, tracked, 0m, 0m, 0m, 0m, 0m, 0m, 0, 0m, 0, 0, lotRows.Count);
        decimal onHand = 0m, reserved = 0m, quarantined = 0m, available = 0m, awaiting = 0m, expiredQty = 0m;
        decimal expiringQty = 0m;
        int expiredLots = 0, expiringLots = 0, quarantinedLots = 0, lotsWithStock = 0;
        var accessibleIds = accessibleLocations.Select(l => l.LocationId).ToHashSet();
        if (tracked)
        {
            foreach (var lot in lotRows)
            {
                var positions = (await movements.LotQuantitiesAsync(ctx.OrgId, item.ItemId, lot.LotId, ct))
                    .Where(p => p.Quantity > 0 && accessibleIds.Contains(p.LocationId)).ToList();
                if (positions.Count == 0) continue;
                lotsWithStock++;
                var effective = EffectiveExpiry(lot);
                var expired = effective.HasValue && effective.Value < today || lot.Status == InventoryLotStatus.Expired;
                var expiring = effective.HasValue && effective.Value >= today && effective.Value <= warningDate;
                var activeHolds = await holds.ListActiveForScopeAsync(ctx.OrgId, HoldScopeKind.InventoryLot, lot.LotId, ct);
                var locCompatible = true;
                foreach (var pos in positions)
                {
                    var loc = accessibleLocations.First(l => l.LocationId == pos.LocationId);
                    var locReserved = await reservations.ReservedTotalForLotAsync(ctx.OrgId, item.ItemId, pos.LocationId, lot.LotId, ct);
                    var locQuarantineRecords = await store.QuarantinedQuantityAsync(ctx.OrgId, item.ItemId, pos.LocationId, lot.LotId, ct);
                    var locQuarantined = locQuarantineRecords;
                    if (locQuarantined == 0m && lot.Status == InventoryLotStatus.Quarantined)
                        locQuarantined = pos.Quantity;
                    locQuarantined = Math.Min(pos.Quantity, locQuarantined);
                    onHand += pos.Quantity; reserved += locReserved; quarantined += locQuarantined;
                    if (lot.Status == InventoryLotStatus.AwaitingInspection) awaiting += pos.Quantity;
                    if (expired) expiredQty += pos.Quantity;
                    if (expiring) expiringQty += pos.Quantity;
                    var expiryUnknown = item.RequiresExpiry && !effective.HasValue;
                    var eligible = lot.Status == InventoryLotStatus.Accepted && !expired && !expiryUnknown
                        && activeHolds.Count == 0 && !loc.IsQuarantine;
                    if (eligible) available += Math.Max(0m, pos.Quantity - locReserved - locQuarantined);
                    if (locCompatible) locCompatible = true;
                }
                if (expired) expiredLots++;
                if (expiring) expiringLots++;
                if (positions.Any(p => p.Quantity > 0) && (lot.Status == InventoryLotStatus.Quarantined
                    || (lot.Status == InventoryLotStatus.Accepted && false))) quarantinedLots++;
                else if (lot.Status == InventoryLotStatus.Quarantined) quarantinedLots++;
            }
            // Count partial-quarantine lots even when lot status remains Accepted.
            foreach (var lot in lotRows)
            {
                var pos = (await movements.LotQuantitiesAsync(ctx.OrgId, item.ItemId, lot.LotId, ct)).Where(p => p.Quantity > 0 && accessibleIds.Contains(p.LocationId)).ToList();
                if (pos.Count == 0) continue;
                if (await store.QuarantinedQuantityAsync(ctx.OrgId, item.ItemId, pos[0].LocationId, lot.LotId, ct) > 0)
                {
                    var hasAny = false;
                    foreach (var p in pos) if (await store.QuarantinedQuantityAsync(ctx.OrgId, item.ItemId, p.LocationId, lot.LotId, ct) > 0) { hasAny = true; break; }
                    if (hasAny && lot.Status == InventoryLotStatus.Accepted) quarantinedLots++;
                }
            }
        }
        else
        {
            foreach (var loc in accessibleLocations)
            {
                var locOnHand = await movements.OnHandAsync(ctx.OrgId, item.ItemId, loc.LocationId, ct);
                var locReserved = await reservations.ReservedTotalAsync(ctx.OrgId, item.ItemId, loc.LocationId, ct);
                var locQuarantined = Math.Min(locOnHand, await store.QuarantinedQuantityAsync(ctx.OrgId, item.ItemId, loc.LocationId, null, ct));
                onHand += locOnHand; reserved += locReserved; quarantined += locQuarantined;
                if (!loc.IsQuarantine) available += Math.Max(0m, locOnHand - locReserved - locQuarantined);
            }
            lotsWithStock = 0;
        }
        return new StockSummary(item.ItemId, item.Sku, item.Name, item.Unit, true, tracked,
            onHand, reserved, quarantined, Math.Max(0m, available), awaiting, expiredQty, expiredLots,
            expiringQty, expiringLots, quarantinedLots, lotsWithStock);
    }

    // ---- overview ----
    public async Task<Result<InventoryOverviewAdvancedView>> GetOverviewAsync(MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.read")) return Result<InventoryOverviewAdvancedView>.Fail(Errors.Forbidden());
        var settings = await EnsureFoundationAsync(store, locations, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        var itemPage = await items.SearchAsync(ctx.OrgId, null, null, true, 1, 2000, ct);
        var (accessibleLocations, _) = await AccessibleLocationsAsync(ctx, ct);
        var profiles = (await store.ListItemProfilesAsync(ctx.OrgId, ct)).ToDictionary(p => p.ItemId);
        int activeMaterials = itemPage.Total, stockItems = 0, lotTracked = 0, awaitingLots = 0, quarantinedLots = 0, expiredLots = 0, expiringLots = 0;
        decimal onHand = 0m, reserved = 0m, available = 0m, awaitingQty = 0m, quarantinedQty = 0m, expiredQty = 0m;
        int lowStock = 0;
        foreach (var item in itemPage.Items)
        {
            var summary = await SummarizeItemAsync(ctx, item, settings, accessibleLocations, ct);
            if (summary.Tracked) lotTracked++;
            if (!summary.StockItem) continue;
            stockItems++;
            onHand += summary.OnHand; reserved += summary.Reserved; available += summary.Available;
            awaitingQty += summary.AwaitingInspection; quarantinedQty += summary.Quarantined; expiredQty += summary.ExpiredQuantity;
            awaitingLots += summary.AwaitingInspection > 0 ? 1 : 0; quarantinedLots += summary.QuarantinedLots;
            expiredLots += summary.ExpiredLots; expiringLots += summary.ExpiringLots;
            var profile = profiles.GetValueOrDefault(item.ItemId);
            var threshold = profile?.ReorderPoint ?? item.ReorderThreshold ?? profile?.MinStock;
            if (threshold.HasValue && summary.Available < threshold.Value && (summary.OnHand > 0 || summary.Reserved > 0 || summary.Quarantined > 0))
                lowStock++;
        }
        var warehouses = await store.ListWarehousesAsync(ctx.OrgId, ct);
        var openReceipts = 0;
        foreach (var st in new[] { "Draft", "Receiving", "PartiallyReceived", "AwaitingInspection", "PartiallyAccepted" })
            openReceipts += (await store.ListReceiptsAsync(ctx.OrgId, st, 1, 1, ct)).Total;
        var activeTransfers = 0;
        foreach (var st in new[] { "Requested", "Approved", "InTransit", "PartiallyReceived", "Discrepancy" })
            activeTransfers += (await store.ListTransfersAsync(ctx.OrgId, st, 1, 1, ct)).Total;
        var pendingCounts = (await counts.SearchAsync(ctx.OrgId, "Draft", null, 1, 1, ct)).Total
            + (await counts.SearchAsync(ctx.OrgId, "Counting", null, 1, 1, ct)).Total
            + (await counts.SearchAsync(ctx.OrgId, "Review", null, 1, 1, ct)).Total;
        var activeReservations = (await reservations.SearchAsync(ctx.OrgId, null, null, null, "Active", 1, 1, ct)).Total;
        var openQuarantines = (await store.ListQuarantinesAsync(ctx.OrgId, null, null, "Open", 1, 1, ct)).Total;
        var openRecalls = (await store.ListRecallsAsync(ctx.OrgId, "Open", 1, 1, ct)).Total
            + (await store.ListRecallsAsync(ctx.OrgId, "Contained", 1, 1, ct)).Total
            + (await store.ListRecallsAsync(ctx.OrgId, "Reviewed", 1, 1, ct)).Total;
        var openDeviations = (await store.ListDeviationsAsync(ctx.OrgId, "Open", 1, 1, ct)).Total
            + (await store.ListDeviationsAsync(ctx.OrgId, "UnderReview", 1, 1, ct)).Total;
        var valuation = await ComputeValuationAsync(ctx, settings, accessibleLocations, ct, canReadValuation: ctx.Has("inventory.valuation.read"));
        var recent = await movements.ListAsync(ctx.OrgId, null, null, null, null, null, 1, 15, ct);
        var locNames = (await locations.ListAsync(ctx.OrgId, null, ct)).ToDictionary(l => l.LocationId, l => l.Name);
        var recentViews = recent.Select(m => new TraceMovementView(m.MovementId, m.Type.ToString(), m.Quantity,
            m.Unit, m.LocationId, m.LocationId.HasValue ? locNames.GetValueOrDefault(m.LocationId.Value) : null,
            m.LotId, m.Lot, m.CaseId, null, m.TaskId, m.ReservationId, m.UnitCost, m.Currency, m.Reference,
            m.Reason, m.CreatedAtUtc)).ToList();
        var notes = new List<string>
        {
            "On-hand, reserved, quarantined and available quantities are derived from posted ledger movements, active reservations and open quarantine records.",
            "Available stock excludes quarantined locations, expired/usable-until-passed stock, lots awaiting inspection, rejected/recalled lots and active quality holds.",
            "Inventory value is shown only when every on-hand quantity has a recorded cost in the configured valuation currency; otherwise total value is withheld as Partial/Unavailable.",
            "In-transit stock has left the source ledger location and is not yet at the destination; it is tracked separately by active transfer records."
        };
        if (valuation is null) notes.Add("Valuation requires the inventory.valuation.read permission.");
        return Result<InventoryOverviewAdvancedView>.Ok(new InventoryOverviewAdvancedView(
            settings.ValuationCurrency, activeMaterials, stockItems, lotTracked, warehouses.Count,
            accessibleLocations.Count, onHand, reserved, available, awaitingQty, quarantinedQty, expiredQty,
            expiringLots, expiredLots, quarantinedLots, openReceipts, activeTransfers, pendingCounts,
            activeReservations, openQuarantines, openRecalls, openDeviations, lowStock,
            valuation?.UnvaluedItems ?? 0, valuation?.Summary.TotalValue, valuation?.Summary.Status ?? "Forbidden",
            settings.ValuationPolicy.ToString(), recentViews, notes, clock.UtcNow));
    }

    // ---- valuation ----
    private sealed record ValuationComputation(ValuationSummaryView Summary, int UnvaluedItems);

    private async Task<ValuationComputation?> ComputeValuationAsync(MembershipContext ctx, InventorySettings settings,
        List<StockLocation> accessibleLocations, CancellationToken ct, bool canReadValuation)
    {
        if (!canReadValuation) return null;
        var currency = settings.ValuationCurrency;
        var lines = new List<ValuationLineView>();
        var unvaluedItems = new HashSet<Guid>();
        var accessibleIds = accessibleLocations.Select(l => l.LocationId).ToHashSet();
        var itemPage = await items.SearchAsync(ctx.OrgId, null, null, true, 1, 2000, ct);
        foreach (var item in itemPage.Items)
        {
            var profile = await store.GetItemProfileAsync(ctx.OrgId, item.ItemId, ct);
            if ((profile?.Classification ?? InventoryClassification.StockItem) != InventoryClassification.StockItem) continue;
            var receipts = await store.ListReceiptMovementsAsync(ctx.OrgId, item.ItemId, null, ct);
            var layers = receipts.Where(m => m.UnitCost is > 0m && !string.IsNullOrWhiteSpace(m.Currency))
                .Select(m => new { m.MovementId, m.CreatedAtUtc, Qty = Math.Abs(m.Quantity), Cost = m.UnitCost!.Value, Currency = m.Currency!.Trim().ToUpperInvariant() })
                .OrderBy(x => x.CreatedAtUtc).ToList();
            var sameCurrencyLayers = layers.Where(l => l.Currency == currency).ToList();
            decimal? weightedAverage = sameCurrencyLayers.Count > 0 && sameCurrencyLayers.Sum(l => l.Qty) > 0
                ? CostingRound6(sameCurrencyLayers.Sum(l => l.Qty * l.Cost) / sameCurrencyLayers.Sum(l => l.Qty)) : null;
            var lotRows = await lots.ListByItemAsync(ctx.OrgId, item.ItemId, 500, ct);
            var tracked = item.TrackingMode == InventoryTrackingMode.Lot || item.RequiresExpiry || settings.RequireBatchTracking || lotRows.Count > 0;
            var positions = new List<(Guid? LotId, string? LotNumber, Guid LocationId, decimal Quantity, Guid? ReceiptMovementId, DateTimeOffset? ReceivedAt)>();
            if (tracked)
            {
                foreach (var lot in lotRows)
                {
                    foreach (var p in await movements.LotQuantitiesAsync(ctx.OrgId, item.ItemId, lot.LotId, ct))
                    {
                        if (p.Quantity <= 0 || !accessibleIds.Contains(p.LocationId)) continue;
                        positions.Add((lot.LotId, lot.LotNumber, p.LocationId, p.Quantity, lot.ReceiptMovementId, lot.ReceivedAtUtc));
                    }
                }
            }
            else
            {
                foreach (var loc in accessibleLocations)
                {
                    var q = await movements.OnHandAsync(ctx.OrgId, item.ItemId, loc.LocationId, ct);
                    if (q > 0) positions.Add((null, null, loc.LocationId, q, null, null));
                }
            }
            if (positions.Count == 0) continue;
            // FIFO effective unit cost (aggregate layers consumed against remaining on-hand).
            decimal? fifoUnit = null;
            if (settings.ValuationPolicy == InventoryValuationPolicy.Fifo && sameCurrencyLayers.Count > 0)
            {
                var remaining = positions.Sum(p => p.Quantity);
                decimal value = 0m; decimal covered = 0m;
                foreach (var layer in sameCurrencyLayers)
                {
                    if (remaining <= 0) break;
                    var take = Math.Min(remaining, layer.Qty);
                    value += take * layer.Cost; covered += take; remaining -= take;
                }
                if (remaining > 0)
                {
                    // No recorded cost layer covers the remaining quantity; fall back to unvalued (null) rather than inventing cost.
                    fifoUnit = null;
                }
                else if (covered > 0) fifoUnit = CostingRound6(value / covered);
            }
            foreach (var pos in positions)
            {
                var loc = accessibleLocations.First(l => l.LocationId == pos.LocationId);
                decimal? unitCost = null; string? costSource = null; string? limitation = null; Guid? sourceMovementId = null;
                if (settings.ValuationPolicy == InventoryValuationPolicy.SpecificLotReceiptCost)
                {
                    if (pos.LotId.HasValue)
                    {
                        var lotReceipts = receipts.Where(m => m.LotId == pos.LotId).ToList();
                        var source = lotReceipts.FirstOrDefault(m => m.MovementId == pos.ReceiptMovementId && m.UnitCost is > 0m && !string.IsNullOrWhiteSpace(m.Currency))
                            ?? lotReceipts.FirstOrDefault(m => m.UnitCost is > 0m && !string.IsNullOrWhiteSpace(m.Currency));
                        if (source is not null)
                        {
                            var cur = source.Currency!.Trim().ToUpperInvariant();
                            if (cur == currency) { unitCost = source.UnitCost; costSource = $"SpecificLotReceiptCost movement {source.MovementId:N}"; sourceMovementId = source.MovementId; }
                            else limitation = $"Recorded cost currency {cur} differs from valuation currency {currency}; no FX conversion is applied in inventory valuation.";
                        }
                        else limitation = "No recorded receipt cost with currency exists for this lot.";
                    }
                    else
                    {
                        var source = layers.LastOrDefault(l => l.Currency == currency);
                        if (source is not null) { unitCost = source.Cost; costSource = $"Latest recorded acquisition cost movement {source.MovementId:N}"; sourceMovementId = source.MovementId; }
                        else limitation = layers.Count > 0 ? $"Recorded cost currency differs from valuation currency {currency}; no FX conversion is applied." : "No recorded acquisition cost exists for this item.";
                    }
                }
                else if (settings.ValuationPolicy == InventoryValuationPolicy.WeightedAverage)
                {
                    if (weightedAverage.HasValue) { unitCost = weightedAverage; costSource = "WeightedAverage of recorded receipt costs in valuation currency"; }
                    else limitation = sameCurrencyLayers.Count == 0 ? "No receipt costs recorded in valuation currency." : "Recorded receipt costs have zero total quantity.";
                }
                else
                {
                    if (fifoUnit.HasValue) { unitCost = fifoUnit; costSource = "FIFO receipt cost layers applied to remaining on-hand quantity"; }
                    else limitation = sameCurrencyLayers.Count == 0 ? "No receipt costs recorded in valuation currency." : "FIFO layers do not cover remaining on-hand quantity.";
                }
                var valued = unitCost.HasValue;
                var value = valued ? Math.Round(pos.Quantity * unitCost!.Value, 4, MidpointRounding.AwayFromZero) : (decimal?)null;
                if (!valued) unvaluedItems.Add(item.ItemId);
                lines.Add(new ValuationLineView(item.ItemId, item.Sku, item.Name, pos.LotId, pos.LotNumber, pos.LocationId,
                    loc.Name, pos.Quantity, unitCost, value, valued ? currency : null, costSource, sourceMovementId,
                    pos.ReceivedAt.HasValue ? DateOnly.FromDateTime(pos.ReceivedAt.Value.UtcDateTime) : null, valued, limitation));
            }
        }
        var totalQty = lines.Sum(l => l.Quantity);
        var valuedQty = lines.Where(l => l.Valued).Sum(l => l.Quantity);
        var unvaluedQty = Math.Max(0m, totalQty - valuedQty);
        var totalValue = unvaluedQty == 0 && lines.Count > 0 && lines.All(l => l.Valued)
            ? lines.Sum(l => l.Value ?? 0m) : (decimal?)null;
        var status = totalQty <= 0 ? "NoStock" : unvaluedQty == 0 ? "Complete" : valuedQty > 0 ? "Partial" : "Unavailable";
        var definitions = new List<string>
        {
            $"Valuation policy: {settings.ValuationPolicy}; valuation currency: {currency}.",
            "SpecificLotReceiptCost values each batch from its recorded receipt movement unit cost; no cost is invented when the receipt lacks cost/currency.",
            "WeightedAverage uses quantity-weighted recorded receipt costs in the valuation currency for the item.",
            "FIFO consumes recorded receipt cost layers chronologically against remaining on-hand quantity; if layers do not cover on-hand quantity, remaining stock is left unvalued.",
            "No FX conversion is performed inside inventory valuation; foreign-currency costs are reported as unavailable until converted by the owning finance/costing process.",
            "Total inventory value is withheld when any on-hand quantity is unvalued; per-line valued amounts remain visible with limitations.",
            "Inventory valuation is operational costing information, not a statutory accounting valuation; Module 09 owns case-level job costing."
        };
        var summary = new ValuationSummaryView(currency, settings.ValuationPolicy.ToString(), totalQty, valuedQty,
            unvaluedQty, totalValue, status, lines.Take(1000).ToList(), definitions, clock.UtcNow);
        return new ValuationComputation(summary, unvaluedItems.Count);
    }

    private static decimal CostingRound6(decimal v) => Math.Round(v, 6, MidpointRounding.AwayFromZero);

    public async Task<Result<ValuationSummaryView>> GetValuationAsync(MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.valuation.read")) return Result<ValuationSummaryView>.Fail(Errors.Forbidden());
        if (!ctx.Has("inventory.read")) return Result<ValuationSummaryView>.Fail(Errors.Forbidden());
        var settings = await EnsureFoundationAsync(store, locations, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        var (accessibleLocations, _) = await AccessibleLocationsAsync(ctx, ct);
        var result = await ComputeValuationAsync(ctx, settings, accessibleLocations, ct, true);
        return Result<ValuationSummaryView>.Ok(result!.Summary);
    }

    // ---- replenishment ----
    private async Task<ReplenishmentView> ComputeReplenishmentAsync(MembershipContext ctx, InventorySettings settings,
        List<StockLocation> accessibleLocations, CancellationToken ct)
    {
        var itemPage = await items.SearchAsync(ctx.OrgId, null, null, true, 1, 2000, ct);
        var profiles = (await store.ListItemProfilesAsync(ctx.OrgId, ct)).ToDictionary(p => p.ItemId);
        var horizonStart = clock.UtcNow.AddDays(-30);
        var allRows = new List<ReplenishmentSuggestionView>();
        var suggestions = new List<ReplenishmentSuggestionView>();
        foreach (var item in itemPage.Items)
        {
            var profile = profiles.GetValueOrDefault(item.ItemId);
            var classification = profile?.Classification ?? InventoryClassification.StockItem;
            if (classification != InventoryClassification.StockItem) continue;
            var summary = await SummarizeItemAsync(ctx, item, settings, accessibleLocations, ct);
            var demandRows = await store.ListOpenMaterialDemandAsync(ctx.OrgId, item.ItemId, ct);
            decimal forecastDemand = 0m;
            var demandConvertErrors = 0;
            foreach (var dr in demandRows)
            {
                var conv = await ToBaseAsync(conversions, item, dr.Quantity, dr.Unit, Today(clock), ct);
                if (conv.IsSuccess) forecastDemand += conv.Value.BaseQuantity; else demandConvertErrors++;
            }
            var expectedIncoming = await store.PendingInboundBaseAsync(ctx.OrgId, item.ItemId, ct);
            var history = await store.ConsumedBaseSinceAsync(ctx.OrgId, item.ItemId, horizonStart, ct);
            var threshold = profile?.ReorderPoint ?? item.ReorderThreshold ?? profile?.MinStock;
            var safety = profile?.SafetyStock ?? 0m;
            var max = profile?.MaxStock;
            var reasons = new List<string>();
            var position = summary.Available + expectedIncoming - forecastDemand;
            var belowThreshold = threshold.HasValue && summary.Available < threshold.Value;
            var projectedShortage = threshold.HasValue && position < threshold.Value;
            var belowSafety = safety > 0m && summary.Available < safety;
            var needsReplenish = belowThreshold || projectedShortage || belowSafety;
            if (belowThreshold) reasons.Add($"Available {summary.Available:0.####} below reorder point {threshold:0.####} {item.Unit}.");
            if (projectedShortage && !belowThreshold) reasons.Add($"Projected stock {position:0.####} after open demand/expected receipts is below reorder point {threshold:0.####} {item.Unit}.");
            if (belowSafety) reasons.Add($"Available {summary.Available:0.####} below safety stock {safety:0.####} {item.Unit}.");
            if (summary.ExpiringQuantity > 0m) reasons.Add($"{summary.ExpiringQuantity:0.####} {item.Unit} expires within {settings.ExpiryWarningDays} day(s).");
            if (max.HasValue && summary.Available > max.Value) reasons.Add($"Available {summary.Available:0.####} exceeds maximum stock {max.Value:0.####} {item.Unit}.");
            if (history == 0m && summary.OnHand > 0m) reasons.Add("No consumption recorded in the last 30 days (slow-moving observation).");
            if (demandConvertErrors > 0) reasons.Add($"{demandConvertErrors} open demand line(s) could not be converted to {item.Unit} and were excluded from forecast.");
            var status = needsReplenish ? "Replenish" : summary.ExpiringQuantity > 0m ? "Expiring" : max.HasValue && summary.Available > max.Value ? "Overstock"
                : history == 0m && summary.OnHand > 0m ? "SlowMoving" : "Ok";
            decimal suggested = 0m;
            if (needsReplenish)
            {
                var target = max ?? ((threshold ?? 0m) + safety);
                suggested = Math.Max(0m, target + forecastDemand - (summary.Available + expectedIncoming));
                suggested = Math.Round(suggested, 4, MidpointRounding.AwayFromZero);
            }
            var row = new ReplenishmentSuggestionView(item.ItemId, item.Sku, item.Name, item.Unit,
                profile?.PreferredWarehouseId, profile?.PreferredLocationId, summary.OnHand, summary.Reserved,
                summary.Quarantined, summary.Available, profile?.ReorderPoint ?? item.ReorderThreshold,
                profile?.MinStock, profile?.MaxStock, profile?.SafetyStock, profile?.LeadTimeDays,
                forecastDemand, expectedIncoming, suggested, summary.ExpiringQuantity > 0m ? summary.ExpiringQuantity : null,
                history, reasons.Count, status, reasons,
                demandConvertErrors > 0 ? ["Some demand lines could not be converted to the item base unit."] : []);
            allRows.Add(row);
            if (reasons.Count > 0) suggestions.Add(row);
        }
        var definitions = new List<string>
        {
            "Available = eligible on-hand − active reservations − open quarantines (expired/hold/rejected/recalled stock excluded).",
            "Forecast demand = active ProductionMaterialRequirement quantities on open tasks converted to the item base unit; no speculative forecast is generated.",
            "Expected incoming = outstanding quantities on goods receipts in Receiving or PartiallyReceived state (reliable in-system receipts only).",
            "Suggested replenishment = target level (maximum stock, else reorder point + safety stock) + open demand − (available + expected incoming); it is a planning recommendation, not a purchase order or supplier commitment.",
            "Slow-moving observation flags no consumption in the last 30 days only when on-hand stock exists; it does not assert obsolescence.",
            "Reorder thresholds and lead times come only from configured item/profile values; missing thresholds produce no threshold alert."
        };
        return new ReplenishmentView(settings.ValuationCurrency, suggestions, allRows, definitions, clock.UtcNow);
    }

    public async Task<Result<ReplenishmentView>> GetReplenishmentAsync(MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.read")) return Result<ReplenishmentView>.Fail(Errors.Forbidden());
        var settings = await EnsureFoundationAsync(store, locations, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        if (!settings.ReplenishmentEnabled) return Result<ReplenishmentView>.Fail(Errors.Conflict("Replenishment analysis is disabled for this organization."));
        var (accessibleLocations, _) = await AccessibleLocationsAsync(ctx, ct);
        return Result<ReplenishmentView>.Ok(await ComputeReplenishmentAsync(ctx, settings, accessibleLocations, ct));
    }

    // ---- analytics ----
    public async Task<Result<InventoryAnalyticsView>> GetAnalyticsAsync(MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.read")) return Result<InventoryAnalyticsView>.Fail(Errors.Forbidden());
        var settings = await EnsureFoundationAsync(store, locations, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        var countsByType = await store.MovementTypeAggregatesAsync(ctx.OrgId, null, ct);
        var since30 = clock.UtcNow.AddDays(-30);
        var consumption = await store.ItemConsumptionAggregatesAsync(ctx.OrgId, since30, ct);
        var monthStart = new DateTimeOffset(clock.UtcNow.Year, clock.UtcNow.Month, 1, 0, 0, 0, TimeSpan.Zero).AddMonths(-5);
        var periods = await store.MovementPeriodAggregatesAsync(ctx.OrgId, monthStart, ct);
        var today = Today(clock);
        var allOnHandTypes = new HashSet<string> { "Opening", "Receipt", "Consume", "Waste", "Adjust", "TransferOut", "TransferIn", "Issue", "Return", "LotSplitOut", "LotSplitIn" };
        var closingOnHand = countsByType.Where(x => allOnHandTypes.Contains(x.Type)).Sum(x => x.SignedQuantity);
        var turnover = new List<InventoryTurnoverRow>();
        for (var i = 0; i < 6; i++)
        {
            var month = monthStart.AddMonths(i);
            var label = $"{month:yyyy-MM}";
            var slice = periods.Where(p => p.Year == month.Year && p.Month == month.Month).ToList();
            var receiptRows = slice.Where(p => p.Type is "Receipt" or "Opening").ToList();
            var issueRows = slice.Where(p => p.Type is "Issue" or "Consume" or "Waste").ToList();
            turnover.Add(new InventoryTurnoverRow(label, receiptRows.Sum(p => p.Count), issueRows.Sum(p => p.Count),
                receiptRows.Sum(p => p.Quantity > 0 ? p.Quantity : 0m), issueRows.Sum(p => Math.Abs(p.Quantity)),
                0m, slice.Where(p => p.Type == "Waste").Sum(p => Math.Abs(p.Quantity)),
                i == 5 ? closingOnHand : 0m));
        }
        var warningDate = today.AddDays(Math.Max(0, settings.ExpiryWarningDays));
        var (riskLots, _) = await store.ListLotsAdvancedAsync(ctx.OrgId, null, null, null, "expiring_or_expired", true, 1, 200, today, settings.ExpiryWarningDays, ct);
        var expiryRisk = new List<ExpiryRiskRow>();
        foreach (var lot in riskLots)
        {
            var item = await items.GetAsync(lot.ItemId, ct);
            var onHand = await movements.OnHandByLotAsync(ctx.OrgId, lot.LotId, null, ct);
            if (onHand <= 0) continue;
            var effective = EffectiveExpiry(lot);
            expiryRisk.Add(new ExpiryRiskRow(lot.LotId, lot.LotNumber, item?.Sku ?? "?", item?.Name ?? "?",
                onHand, effective, effective.HasValue ? effective.Value.DayNumber - today.DayNumber : null,
                effective.HasValue && effective.Value < today ? "Expired" : lot.Status.ToString()));
        }
        var traceSample = await store.ListLotsAdvancedAsync(ctx.OrgId, null, null, null, null, true, 1, 200, today, settings.ExpiryWarningDays, ct);
        var completenessGroups = new Dictionary<string, (int Count, decimal Qty)>();
        foreach (var lot in traceSample.Items)
        {
            var status = lot.ReceiptMovementId is null ? "MissingSourceReference"
                : string.IsNullOrWhiteSpace(lot.ManufacturerLot) && string.IsNullOrWhiteSpace(lot.SupplierLot) ? "PartiallyTraceable" : "Complete";
            var qty = await movements.OnHandByLotAsync(ctx.OrgId, lot.LotId, null, ct);
            completenessGroups.TryGetValue(status, out var cur);
            completenessGroups[status] = (cur.Count + 1, cur.Qty + Math.Max(0m, qty));
        }
        var completeness = completenessGroups.Select(kv => new TraceabilityCompletenessRow(kv.Key, kv.Value.Count, kv.Value.Qty,
            kv.Key == "Complete" ? [] : ["Lots in this group lack receipt movement, manufacturer lot or supplier lot provenance."])).ToList();
        var definitions = new List<string>
        {
            "Movement counts include all posted inventory ledger rows; reverse/compensating rows are counted separately.",
            "Consumption and waste analytics use actual MaterialIssueTransaction records from the last 30 days; legacy direct consumption movements are not included in by-item consumption totals.",
            "Turnover periods are calendar months based on stock movement timestamps; issue quantity includes Issue, Consume and Waste ledger types (actual consumption dispositions live on material issues).",
            "Expiry risk uses effective expiry (opened-package usable-until overrides original expiry where earlier) within the configured warning window.",
            "Traceability completeness is evaluated over up to 200 lots ordered by nearest expiry; status classifications are explicit and never assumed Complete when provenance fields are missing.",
            "Consumption value is not calculated here; inventory valuation snapshot is available through the valuation endpoint and case-level cost belongs to Module 09 Job Costing."
        };
        var mv = countsByType.Select(x => new KeyCountView(x.Type, x.Type, x.SignedQuantity, x.Count, null)).ToList();
        var consumptionRows = consumption.Select(x => new KeyCountView(x.ItemId.ToString(), $"{x.Sku} · {x.Name}", x.ConsumedQuantity, x.EventCount, null)).ToList();
        var wasteRows = consumption.Where(x => x.WastedQuantity > 0).Select(x => new KeyCountView(x.ItemId.ToString(), $"{x.Sku} · {x.Name}", x.WastedQuantity, x.EventCount, null)).ToList();
        return Result<InventoryAnalyticsView>.Ok(new InventoryAnalyticsView(settings.ValuationCurrency, countsByType.Sum(x => x.Count),
            mv, consumptionRows, wasteRows, consumption.Sum(x => x.ConsumedQuantity), consumption.Sum(x => x.WastedQuantity), null,
            turnover, expiryRisk, completeness, definitions, clock.UtcNow));
    }

    // ---- reconciliation ----
    private async Task<InventoryReconciliationResultView> ComputeReconciliationAsync(MembershipContext ctx, CancellationToken ct)
    {
        var findings = new List<ReconciliationFindingView>();
        var checks = new List<ReconciliationCheckView>();
        var note = new List<string>
        {
            "Balances are derived directly from the append-only StockMovements ledger (no stored balance projection exists to drift).",
            "Reconciliation validates quantity invariants, transfer chains, adjustment postings, quarantine bounds and lot/genealogy references; it never silently rewrites history."
        };
        // 1. negative on-hand
        var allLocations = await locations.ListAsync(ctx.OrgId, null, ct);
        var negFindings = new List<ReconciliationFindingView>();
        foreach (var loc in allLocations)
        {
            foreach (var row in await movements.PhysicalQuantitiesAsync(ctx.OrgId, loc.LocationId, null, null, ct))
            {
                if (row.Quantity < -0.0001m)
                    negFindings.Add(new ReconciliationFindingView("negative_on_hand", "Critical",
                        $"Negative on-hand quantity {row.Quantity:0.####} at {loc.Name}.", row.ItemId, loc.LocationId, row.LotId, null, null));
            }
        }
        findings.AddRange(negFindings);
        checks.Add(new ReconciliationCheckView("negative_on_hand", "No negative on-hand stock", negFindings.Count == 0 ? "Passed" : "Failed", negFindings.Count,
            negFindings.Count == 0 ? "All item/location/lot physical quantities are non-negative." : $"{negFindings.Count} negative physical quantity row(s) detected."));

        // 2. transfer chain integrity
        var transferFindings = new List<ReconciliationFindingView>();
        var transferRows = (await store.ListTransfersAsync(ctx.OrgId, null, 1, 1000, ct)).Items;
        foreach (var tr in transferRows)
        {
            var mv = await store.ListMovementsByTransferAsync(ctx.OrgId, tr.TransferId, ct);
            var outQty = -mv.Where(m => m.Type == StockMovementType.TransferOut).Sum(m => m.Quantity);
            var inQty = mv.Where(m => m.Type == StockMovementType.TransferIn).Sum(m => m.Quantity);
            if (tr.Status is StockTransferStatus.Requested or StockTransferStatus.Approved or StockTransferStatus.Cancelled or StockTransferStatus.Rejected)
            {
                if (Math.Abs(outQty) > 0.0001m || Math.Abs(inQty) > 0.0001m)
                    transferFindings.Add(new ReconciliationFindingView("transfer_invalid_state", "Error",
                        $"Transfer {tr.Reference} is {tr.Status} but has posted ledger movements.", tr.ItemId, tr.SourceLocationId, tr.LotId, null, tr.Reference));
            }
            else if (tr.Status == StockTransferStatus.InTransit)
            {
                if (Math.Abs(outQty - tr.Quantity) > 0.0001m || Math.Abs(inQty) > 0.0001m)
                    transferFindings.Add(new ReconciliationFindingView("transfer_chain_mismatch", "Error",
                        $"In-transit transfer {tr.Reference} expected dispatch {tr.Quantity:0.####} and no receipt; ledger has out {outQty:0.####}, in {inQty:0.####}.",
                        tr.ItemId, tr.SourceLocationId, tr.LotId, null, tr.Reference));
            }
            else
            {
                if (Math.Abs(outQty - tr.Quantity) > 0.0001m || Math.Abs(inQty - tr.ReceivedQuantity) > 0.0001m
                    || (tr.Status is StockTransferStatus.PartiallyReceived or StockTransferStatus.Discrepancy && tr.ReceivedQuantity >= tr.Quantity - 0.0001m)
                    || (tr.Status == StockTransferStatus.Received && tr.ReceivedQuantity < tr.Quantity - 0.0001m))
                    transferFindings.Add(new ReconciliationFindingView("transfer_chain_mismatch", "Error",
                        $"Transfer {tr.Reference} status {tr.Status} disagrees with ledger dispatch/receipt quantities (out {outQty:0.####}/{tr.Quantity:0.####}, in {inQty:0.####}/{tr.ReceivedQuantity:0.####}).",
                        tr.ItemId, tr.SourceLocationId, tr.LotId, null, tr.Reference));
            }
        }
        findings.AddRange(transferFindings);
        checks.Add(new ReconciliationCheckView("transfer_chain", "Transfer ledger chains reconcile", transferFindings.Count == 0 ? "Passed" : "Failed",
            transferFindings.Count, transferFindings.Count == 0 ? $"Checked {transferRows.Count} transfer request(s)." : $"{transferFindings.Count} transfer chain discrepancy(ies)."));

        // 3. adjustment posting integrity
        var adjFindings = new List<ReconciliationFindingView>();
        var adjRows = (await store.ListAdjustmentsAsync(ctx.OrgId, null, 1, 1000, ct)).Items;
        var postedAdj = 0;
        foreach (var adj in adjRows.Where(a => a.Status == StockAdjustmentStatus.Posted))
        {
            postedAdj++;
            StockMovement? m = adj.MovementId.HasValue ? await movements.GetAsync(adj.MovementId.Value, ct) : null;
            if (m is null)
                adjFindings.Add(new ReconciliationFindingView("adjustment_missing_movement", "Error",
                    $"Posted adjustment {adj.Reference} has no ledger movement.", adj.ItemId, adj.LocationId, adj.LotId, adj.MovementId, adj.Reference));
            else if (m.Type != StockMovementType.Adjust || Math.Abs(m.Quantity - adj.QuantityDifference) > 0.0001m
                || m.ItemId != adj.ItemId || m.LocationId != adj.LocationId || m.LotId != adj.LotId)
                adjFindings.Add(new ReconciliationFindingView("adjustment_mismatch", "Error",
                    $"Posted adjustment {adj.Reference} movement {m.MovementId:N} does not match recorded difference/location/lot.", adj.ItemId, adj.LocationId, adj.LotId, m.MovementId, adj.Reference));
        }
        findings.AddRange(adjFindings);
        checks.Add(new ReconciliationCheckView("adjustment_posting", "Posted adjustments match ledger", adjFindings.Count == 0 ? "Passed" : "Failed",
            adjFindings.Count, adjFindings.Count == 0 ? $"Checked {postedAdj} posted adjustment(s)." : $"{adjFindings.Count} adjustment posting mismatch(es)."));

        // 4. quarantine bounds
        var qFindings = new List<ReconciliationFindingView>();
        var openQ = (await store.ListQuarantinesAsync(ctx.OrgId, null, null, "Open", 1, 1000, ct)).Items;
        foreach (var group in openQ.GroupBy(q => new { q.ItemId, q.LotId, q.LocationId }))
        {
            var total = group.Sum(q => q.BaseQuantity);
            var onHand = group.Key.LotId.HasValue
                ? await movements.OnHandByLotAsync(ctx.OrgId, group.Key.LotId.Value, group.Key.LocationId, ct)
                : await movements.OnHandAsync(ctx.OrgId, group.Key.ItemId, group.Key.LocationId, ct);
            if (total > onHand + 0.0001m)
                qFindings.Add(new ReconciliationFindingView("quarantine_exceeds_on_hand", "Error",
                    $"Open quarantine {total:0.####} exceeds physical on-hand {onHand:0.####} at location.", group.Key.ItemId, group.Key.LocationId, group.Key.LotId, null, null));
        }
        findings.AddRange(qFindings);
        checks.Add(new ReconciliationCheckView("quarantine_bounds", "Quarantined quantity does not exceed on-hand", qFindings.Count == 0 ? "Passed" : "Failed",
            qFindings.Count, qFindings.Count == 0 ? $"Checked {openQ.Count} open quarantine record(s)." : $"{qFindings.Count} quarantine bound violation(s)."));

        // 5. lot genealogy references
        var geneFindings = new List<ReconciliationFindingView>();
        var sampleLots = (await store.ListLotsAdvancedAsync(ctx.OrgId, null, null, null, null, true, 1, 500, Today(clock), 30, ct)).Items;
        var lotIdSet = sampleLots.Select(l => l.LotId).ToHashSet();
        foreach (var lot in sampleLots.Where(l => l.ParentLotId.HasValue))
            if (!lotIdSet.Contains(lot.ParentLotId!.Value))
                geneFindings.Add(new ReconciliationFindingView("genealogy_parent_missing", "Warning",
                    $"Lot {lot.LotNumber} references parent lot {lot.ParentLotId:N} not present in the active lot list.", lot.ItemId, null, lot.LotId, null, lot.LotNumber));
        checks.Add(new ReconciliationCheckView("genealogy_links", "Lot genealogy parent references resolve", geneFindings.Count == 0 ? "Passed" : "Warning",
            geneFindings.Count, geneFindings.Count == 0 ? "Parent lot references resolve within the checked lot window." : $"{geneFindings.Count} genealogy warning(s)."));
        findings.AddRange(geneFindings);

        // 6. legacy untracked issues disclosure
        var legacyFindings = new List<ReconciliationFindingView>();
        foreach (var issue in await store.ListLegacyUntrackedIssuesAsync(ctx.OrgId, 1000, ct))
        {
            legacyFindings.Add(new ReconciliationFindingView("legacy_untracked_issue", "Warning",
                $"Material issue {issue.IssueId:N} has no lot/batch reference; legacy traceability limitation.", issue.ItemId, issue.LocationId, null, null, issue.Reference));
        }
        checks.Add(new ReconciliationCheckView("legacy_traceability", "All material issues carry lot references", legacyFindings.Count == 0 ? "Passed" : "Warning",
            legacyFindings.Count, legacyFindings.Count == 0 ? "No untracked material issues found in the checked window." : $"{legacyFindings.Count} legacy untracked issue(s) require disclosure."));
        findings.AddRange(legacyFindings);

        var failed = findings.Any(f => f.Severity is "Error" or "Critical");
        return new InventoryReconciliationResultView(failed ? "Failed" : "Passed", clock.UtcNow, checks, findings, note);
    }

    public async Task<Result<InventoryReconciliationResultView>> GetReconciliationAsync(MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.read")) return Result<InventoryReconciliationResultView>.Fail(Errors.Forbidden());
        await EnsureFoundationAsync(store, locations, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        return Result<InventoryReconciliationResultView>.Ok(await ComputeReconciliationAsync(ctx, ct));
    }

    public async Task<Result<InventoryReconciliationResultView>> RunReconciliationAsync(MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.read")) return Result<InventoryReconciliationResultView>.Fail(Errors.Forbidden());
        await EnsureFoundationAsync(store, locations, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        var result = await ComputeReconciliationAsync(ctx, ct);
        var now = clock.UtcNow;
        await AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "inventory.reconciliation.run", "inventory-reconciliation", ctx.OrgId,
            $"{result.OverallStatus};findings={result.Findings.Count}", null, ct);
        await PublishEventAsync(outbox, ctx.OrgId, "inventory.reconciliation.checked", null, "inventory-reconciliation", ctx.OrgId,
            $"{result.OverallStatus};{result.Findings.Count}", ct);
        if (result.OverallStatus == "Failed")
        {
            await NotifyPermissionAsync(notifications, store, ctx.OrgId, "inventory.warehouse.manage",
                NotificationEvents.InventoryReconciliationFailed, "inventory-reconciliation", ctx.OrgId, null,
                ctx.MembershipId, $"{now:yyyyMMddHH}", ct);
        }
        return Result<InventoryReconciliationResultView>.Ok(result);
    }

    // ---- maintenance scan ----
    public async Task<Result<InventoryMaintenanceResultView>> RunMaintenanceScanAsync(MembershipContext ctx, Guid? actorMembershipId, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.warehouse.manage")) return Result<InventoryMaintenanceResultView>.Fail(Errors.Forbidden());
        return await RunMaintenanceScanCoreAsync(ctx, ct);
    }

    public Task<Result<InventoryMaintenanceResultView>> ScanInternalAsync(Guid orgId, Guid actorMembershipId,
        CancellationToken ct = default)
    {
        var ctx = new MembershipContext(Guid.Empty, actorMembershipId, orgId, null, true,
            [], 0);
        return RunMaintenanceScanCoreAsync(ctx, ct);
    }

    private async Task<Result<InventoryMaintenanceResultView>> RunMaintenanceScanCoreAsync(MembershipContext ctx, CancellationToken ct)
    {
        var writable = await RequireWritableAsync(orgs, ctx.OrgId, ct);
        if (writable.IsFailure) return Result<InventoryMaintenanceResultView>.Fail(writable.Error);
        var settings = await EnsureFoundationAsync(store, locations, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        var today = Today(clock);
        var warningDate = today.AddDays(Math.Max(0, settings.ExpiryWarningDays));
        var messages = new List<string>();
        var expiringNotified = 0; var expiredMarked = 0;
        var (lotsForScan, _) = await store.ListLotsAdvancedAsync(ctx.OrgId, null, null, null, "expiring_or_expired", true, 1, 500, today, settings.ExpiryWarningDays, ct);
        foreach (var lot in lotsForScan)
        {
            var effective = EffectiveExpiry(lot);
            if (!effective.HasValue) continue;
            if (effective.Value < today)
            {
                if (lot.Status is InventoryLotStatus.Accepted or InventoryLotStatus.AwaitingInspection or InventoryLotStatus.Quarantined)
                {
                    lot.Status = InventoryLotStatus.Expired;
                    lot.Notes = AppendNote(lot.Notes, $"Marked Expired by maintenance scan on {today:yyyy-MM-dd} (effective expiry {effective:yyyy-MM-dd}).");
                    await lots.UpdateAsync(lot, ct);
                    expiredMarked++;
                }
                await PublishEventAsync(outbox, ctx.OrgId, "inventory.batch.expired", null, "inventory-lot", lot.LotId, $"{lot.LotNumber};{effective:yyyy-MM-dd}", ct);
                await NotifyPermissionAsync(notifications, store, ctx.OrgId, "inventory.batch.manage",
                    NotificationEvents.InventoryBatchExpired, "inventory-lot", lot.LotId, null, ctx.MembershipId,
                    $"{lot.LotId:N}:{today:yyyyMMdd}", ct);
            }
            else if (effective.Value <= warningDate)
            {
                expiringNotified++;
                await PublishEventAsync(outbox, ctx.OrgId, "inventory.batch.expiring", null, "inventory-lot", lot.LotId, $"{lot.LotNumber};{effective:yyyy-MM-dd}", ct);
                await NotifyPermissionAsync(notifications, store, ctx.OrgId, "inventory.batch.manage",
                    NotificationEvents.InventoryBatchExpiring, "inventory-lot", lot.LotId, null, ctx.MembershipId,
                    $"{lot.LotId:N}:{today:yyyyMMdd}", ct);
            }
        }
        var replenishmentAlerts = 0;
        if (settings.ReplenishmentEnabled)
        {
            var (accessibleLocations, _) = await AccessibleLocationsAsync(ctx, ct);
            var repl = await ComputeReplenishmentAsync(ctx, settings, accessibleLocations, ct);
            foreach (var row in repl.Suggestions.Where(r => r.Status is "Replenish" or "Expiring" && r.AlertCount > 0).Take(100))
            {
                replenishmentAlerts++;
                await NotifyPermissionAsync(notifications, store, ctx.OrgId, "inventory.replenishment.manage",
                    NotificationEvents.InventoryReplenishmentAlert, "inventory-item", row.ItemId, null, ctx.MembershipId,
                    $"{row.ItemId:N}:{today:yyyyMMdd}", ct);
                await PublishEventAsync(outbox, ctx.OrgId, "inventory.replenishment.alert", null, "inventory-item", row.ItemId, row.Status, ct);
            }
        }
        var recon = await ComputeReconciliationAsync(ctx, ct);
        if (recon.OverallStatus == "Failed")
        {
            await NotifyPermissionAsync(notifications, store, ctx.OrgId, "inventory.warehouse.manage",
                NotificationEvents.InventoryReconciliationFailed, "inventory-reconciliation", ctx.OrgId, null, ctx.MembershipId,
                $"{clock.UtcNow:yyyyMMddHH}", ct);
            messages.Add($"Reconciliation failed with {recon.Findings.Count(f => f.Severity is "Error" or "Critical")} critical/error finding(s).");
        }
        await uow.SaveChangesAsync(ct);
        await AuditAsync(audit, ctx.OrgId, ctx.MembershipId, "inventory.maintenance.scanned", "inventory-maintenance", ctx.OrgId,
            $"expiring={expiringNotified};expiredMarked={expiredMarked};replenishmentAlerts={replenishmentAlerts};recon={recon.OverallStatus}", null, ct);
        messages.Add($"Expiring notices: {expiringNotified}; expired lots marked: {expiredMarked}; replenishment alerts: {replenishmentAlerts}.");
        return Result<InventoryMaintenanceResultView>.Ok(new InventoryMaintenanceResultView(expiringNotified, expiredMarked,
            replenishmentAlerts, recon.OverallStatus, recon.Findings.Count, clock.UtcNow, messages));
    }
}
