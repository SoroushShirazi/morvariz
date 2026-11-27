// G19 (fazes 181-190): honest-statistics demand outlook (REQ-DEMAND-OUTLOOK).
// Trailing-window average daily consumption (consume + waste movements only)
// × an explicit lead-time assumption = projected need during lead time, set
// against live on-hand plus open purchase-order inflow. Every figure traces to
// persisted rows; the assumption (window + lead days) is echoed in the payload
// and the UI labels it. No auto-purchase, no ETAs, no scores — a shortfall is
// a rule-fired flag (projected coverage below zero), never a prediction.
// Quantities are never converted across units (INV-1): rates stay in item units.
// Reads need inventory.read; cross-org/unknown callers get blind 404s via the
// endpoint's org check + store scoping.

using DentalLab.Application.Identity;
using DentalLab.Application.Inventory.Ports;
using DentalLab.Application.Procurement.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Inventory;
using DentalLab.Domain.Procurement;

namespace DentalLab.Application.Inventory;

public sealed record DemandLine(
    Guid ItemId, string Sku, string Name, string Unit,
    decimal ConsumedInWindow, decimal DailyRate, decimal ProjectedNeed,
    decimal OnHand, decimal Incoming, decimal Coverage, bool Shortfall);

public sealed record DemandOutlook(
    DateTimeOffset AsOfUtc, int WindowDays, int LeadTimeDays,
    IReadOnlyList<DemandLine> Lines, int ItemCount, bool Truncated, bool IncomingCapped);

public sealed class DemandOutlookService(
    IInventoryItemStore items,
    IStockLocationStore locations,
    IStockMovementStore movements,
    IPurchaseOrderStore orders,
    IPurchaseOrderLineStore lines,
    IClock clock)
{
    public const int DefaultWindowDays = 30;
    public const int DefaultLeadTimeDays = 7;
    public const int MaxWindowDays = 90;
    public const int MaxLeadTimeDays = 90;
    public const int MaxItems = 50;
    private const int MovementCap = 5000;
    private const int OpenOrderCap = 50;

    public async Task<Result<DemandOutlook>> OutlookAsync(
        MembershipContext ctx, int windowDays, int leadTimeDays, Guid? itemId,
        CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.read")) return Result<DemandOutlook>.Fail(Errors.Forbidden());
        if (windowDays is < 1 or > MaxWindowDays || leadTimeDays is < 1 or > MaxLeadTimeDays)
            return Result<DemandOutlook>.Fail(Errors.Validation(
                $"Window and lead time must each be 1-{Math.Max(MaxWindowDays, MaxLeadTimeDays)} days."));

        List<InventoryItem> scope;
        if (itemId.HasValue)
        {
            var single = await items.GetAsync(itemId.Value, ct);
            if (single is null || single.OrgId != ctx.OrgId || !single.IsActive)
                return Result<DemandOutlook>.Fail(Errors.NotFound("item", itemId.Value.ToString()));
            scope = [single];
        }
        else
        {
            var page = await items.SearchAsync(ctx.OrgId, null, null, true, 1, MaxItems + 1, ct);
            scope = page.Items.Take(MaxItems).ToList();
        }
        var truncated = !itemId.HasValue && scope.Count >= MaxItems &&
            (await items.SearchAsync(ctx.OrgId, null, null, true, 1, MaxItems + 1, ct)).Total > MaxItems;

        var since = clock.UtcNow.AddDays(-windowDays);
        var locs = await locations.ListAsync(ctx.OrgId, true, ct);

        // Open purchase-order inflow, bounded and disclosed.
        var openOrders = new List<PurchaseOrder>();
        foreach (var status in new[] { "Sent", "PartiallyReceived" })
        {
            ct.ThrowIfCancellationRequested();
            var page = await orders.SearchAsync(ctx.OrgId, status, null, 1, OpenOrderCap, ct);
            openOrders.AddRange(page.Items);
        }
        var incomingCapped = openOrders.Count >= OpenOrderCap * 2;
        var inflow = new Dictionary<Guid, decimal>();
        foreach (var order in openOrders.Take(OpenOrderCap * 2))
        {
            ct.ThrowIfCancellationRequested();
            foreach (var line in await lines.ListByOrderAsync(ctx.OrgId, order.OrderId, ct))
            {
                if (line.QuantityOrdered > line.QuantityReceived)
                    inflow[line.ItemId] = inflow.GetValueOrDefault(line.ItemId)
                        + (line.QuantityOrdered - line.QuantityReceived);
            }
        }

        var result = new List<DemandLine>();
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        foreach (var item in scope)
        {
            ct.ThrowIfCancellationRequested();
            var moves = await movements.ListSinceAsync(ctx.OrgId, item.ItemId, since, MovementCap, ct);
            decimal consumed = 0m;
            foreach (var m in moves)
            {
                if (m.Type is StockMovementType.Consume or StockMovementType.Waste)
                    consumed -= m.Quantity; // stored negative; waste counts as usage
            }
            var rate = consumed / windowDays;
            var projected = rate * leadTimeDays;
            decimal onHand = 0m, blocked = 0m;
            foreach (var loc in locs)
            {
                ct.ThrowIfCancellationRequested();
                var locOnHand = await movements.OnHandAsync(ctx.OrgId, item.ItemId, loc.LocationId, ct);
                onHand += locOnHand;
                blocked += loc.IsQuarantine ? locOnHand : await movements.IneligibleOnHandAsync(
                    ctx.OrgId, item.ItemId, loc.LocationId, today, item.RequiresExpiry, ct);
            }
            // Project coverage against issuable stock only: quarantined/held lots are
            // on hand physically but cannot cover demand.
            var usableOnHand = Math.Max(0m, onHand - blocked);
            var incoming = inflow.GetValueOrDefault(item.ItemId);
            var coverage = usableOnHand + incoming - projected;
            result.Add(new DemandLine(item.ItemId, item.Sku, item.Name, item.Unit,
                consumed, rate, projected, usableOnHand, incoming, coverage, coverage < 0));
        }

        return Result<DemandOutlook>.Ok(new DemandOutlook(
            clock.UtcNow, windowDays, leadTimeDays,
            result.OrderByDescending(l => l.Shortfall).ThenBy(l => l.Sku).ToList(),
            result.Count, truncated, incomingCapped));
    }
}
