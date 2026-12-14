// Batch90: availability (defined quantities only), supply risk (sourced
// signals, no scores), reconciliation (PO→receipts→costs; no supplier AP),
// performance (measured facts only).

using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Inventory;
using DentalLab.Application.Inventory.Ports;
using DentalLab.Application.Procurement.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Procurement;

namespace DentalLab.Application.Procurement;

public sealed record AvailabilitySlice(
    Guid ItemId, string Sku, decimal OnHand, decimal Reserved, decimal AvailableNet,
    decimal OpenRequestQty, decimal OutstandingOrderQty, int BatchCount, int ExpiringBatches,
    string Note);

public sealed class AvailabilityService(
    IInventoryItemStore items,
    IStockMovementStore movements,
    IReservationStore reservations,
    IPurchaseRequestStore requests,
    IPurchaseOrderStore orders,
    IPurchaseOrderLineStore lines,
    InventoryService inventory)
{
    public async Task<Result<IReadOnlyList<AvailabilitySlice>>> GetAsync(
        MembershipContext ctx, string? query, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.read")) return Result<IReadOnlyList<AvailabilitySlice>>.Fail(Errors.Forbidden());
        query = string.IsNullOrWhiteSpace(query) ? null : query.Trim();
        if (query is not null && query.Length > 100)
            return Result<IReadOnlyList<AvailabilitySlice>>.Fail(Errors.Validation("Search is limited to 100 characters."));
        var found = await items.SearchAsync(ctx.OrgId, query, null, null, 1, 25, ct);
        var out_ = new List<AvailabilitySlice>();
        foreach (var item in found.Items)
        {
            var balances = await inventory.BalancesAsync(ctx, item.ItemId, null, ct);
            if (balances.IsFailure) continue;
            var onHand = balances.Value!.Sum(b => b.OnHand);
            var resPage = await reservations.SearchAsync(ctx.OrgId, item.ItemId, null, null, null, 1, 100, ct);
            var reserved = resPage.Items.Where(r => r.Status == Domain.Inventory.ReservationStatus.Active).Sum(r => r.RemainingQty);
            var reqPage = await requests.SearchAsync(ctx.OrgId, null, item.ItemId, 1, 100, ct);
            var openReq = reqPage.Items.Where(r => r.Status is PurchaseRequestStatus.Draft or PurchaseRequestStatus.Submitted or PurchaseRequestStatus.Approved).Sum(r => r.Quantity);
            var outstanding = 0m;
            var allOrders = await orders.SearchAsync(ctx.OrgId, null, null, 1, 50, ct);
            foreach (var o in allOrders.Items.Where(o => o.Status is PurchaseOrderStatus.Sent or PurchaseOrderStatus.PartiallyReceived))
            {
                foreach (var l in (await lines.ListByOrderAsync(ctx.OrgId, o.OrderId, ct)).Where(l => l.ItemId == item.ItemId))
                    outstanding += l.QuantityOrdered - l.QuantityReceived;
            }
            var batches = 0; var expiring = 0;
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            foreach (var m in await movements.ListAsync(ctx.OrgId, item.ItemId, null, null, null, null, 1, 200, ct))
            {
                if (m.Type != Domain.Inventory.StockMovementType.Receipt || string.IsNullOrWhiteSpace(m.Lot)) continue;
                batches++;
                if (m.ExpiryDate.HasValue && m.ExpiryDate.Value <= today.AddDays(90)) expiring++;
            }
            out_.Add(new AvailabilitySlice(item.ItemId, item.Sku, onHand, reserved, onHand - reserved,
                openReq, outstanding, batches, expiring,
                "OnHand=ledger sum; Reserved=active reservations; AvailableNet=OnHand−Reserved (in-transit transfers post immediately, no in-transit state); batches receipt lots only."));
        }
        return Result<IReadOnlyList<AvailabilitySlice>>.Ok(out_);
    }
}

public sealed record RiskSignal(string Key, string Label, string Basis, int Count);

public sealed class SupplyRiskService(
    ISupplierStore suppliers,
    IPurchaseOrderStore orders,
    IPurchaseOrderLineStore lines,
    IReceivingDiscrepancyStore discrepancies,
    IInventoryItemStore items,
    IStockMovementStore movements,
    InventoryService inventory)
{
    public async Task<Result<IReadOnlyList<RiskSignal>>> GetAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("procurement.request")) return Result<IReadOnlyList<RiskSignal>>.Fail(Errors.Forbidden());
        var out_ = new List<RiskSignal>();
        var supPage = await suppliers.SearchAsync(ctx.OrgId, null, false, 1, 100, ct);
        var inactiveSup = 0;
        foreach (var s in supPage.Items)
        {
            var cnt = await orders.SearchAsync(ctx.OrgId, null, s.SupplierId, 1, 1, ct);
            if (cnt.Total > 0 && !s.IsActive) inactiveSup++;
        }
        if (inactiveSup > 0) out_.Add(new RiskSignal("supplier-inactive", "Orders with inactive supplier",
            "purchase orders whose supplier IsActive=false", inactiveSup));
        var discTotal = 0;
        foreach (var s in supPage.Items.Take(20))
            discTotal += (await discrepancies.ListForSupplierAsync(ctx.OrgId, s.SupplierId, 100, ct)).Count;
        if (discTotal > 0) out_.Add(new RiskSignal("delivery-discrepancies", "Recorded delivery discrepancies",
            "rows in procurement.ReceivingDiscrepancies", discTotal));
        var itemsPage = await items.SearchAsync(ctx.OrgId, null, null, null, 1, 50, ct);
        var noRef = 0; var noBatch = 0;
        foreach (var item in itemsPage.Items)
        {
            var od = await orders.SearchAsync(ctx.OrgId, null, null, 1, 1, ct, item.ItemId);
            if (od.Total == 0)
            {
                var bal = await inventory.BalancesAsync(ctx, item.ItemId, null, ct);
                if (bal.IsSuccess && bal.Value!.Sum(b => b.OnHand) <= 0) noRef++;
            }
            var hasBatch = (await movements.ListAsync(ctx.OrgId, item.ItemId, null, null, null, null, 1, 5, ct))
                .Any(m => m.Type == Domain.Inventory.StockMovementType.Receipt && !string.IsNullOrWhiteSpace(m.Lot));
            if (!hasBatch) noBatch++;
        }
        if (noRef > 0) out_.Add(new RiskSignal("no-supplier-reference", "Stocked items with no purchase history and no stock",
            "inventory items with zero balance and no purchase orders", noRef));
        if (noBatch > 0) out_.Add(new RiskSignal("missing-batch-data", "Items with no recorded batch",
            "inventory items with no receipt lot in the last 5 movements", noBatch));
        return Result<IReadOnlyList<RiskSignal>>.Ok(out_);
    }
}

public sealed record ReconciliationLine(
    Guid OrderId, string OrderNumber, Guid LineId, decimal Ordered, decimal Received,
    decimal? UnitPrice, string? Currency, int ReceiptCount, int DiscrepancyCount);

public sealed class SupplyReconciliationService(
    ISupplierStore suppliers,
    IPurchaseOrderStore orders,
    IPurchaseOrderLineStore lines,
    IPurchaseOrderReceiptStore receipts,
    IReceivingDiscrepancyStore discrepancies)
{
    public async Task<Result<IReadOnlyList<ReconciliationLine>>> GetForSupplierAsync(
        MembershipContext ctx, Guid supplierId, CancellationToken ct = default)
    {
        if (!ctx.Has("procurement.request")) return Result<IReadOnlyList<ReconciliationLine>>.Fail(Errors.Forbidden());
        if (!ctx.Has("finance.read")) return Result<IReadOnlyList<ReconciliationLine>>.Fail(Errors.Forbidden());
        var s = await suppliers.GetAsync(supplierId, ct);
        if (s is null || s.OrgId != ctx.OrgId)
            return Result<IReadOnlyList<ReconciliationLine>>.Fail(Errors.NotFound("supplier", supplierId.ToString()));
        var page = await orders.SearchAsync(ctx.OrgId, null, supplierId, 1, 50, ct);
        var out_ = new List<ReconciliationLine>();
        foreach (var o in page.Items)
        {
            foreach (var l in await lines.ListByOrderAsync(ctx.OrgId, o.OrderId, ct))
            {
                var recs = await receipts.ListByLineAsync(ctx.OrgId, l.LineId, ct);
                var disc = (await discrepancies.ListForOrderAsync(ctx.OrgId, o.OrderId, ct)).Count(d => d.LineId == l.LineId);
                out_.Add(new ReconciliationLine(o.OrderId, o.OrderNumber, l.LineId,
                    l.QuantityOrdered, l.QuantityReceived, l.UnitPrice, l.Currency, recs.Count, disc));
            }
        }
        return Result<IReadOnlyList<ReconciliationLine>>.Ok(out_);
    }
}

public sealed record PerformanceMetric(string Key, string Label, string Value, string Unit, string Basis, string Window, string Exclusions);

public sealed class SupplierPerformanceService(
    SupplierIntelService intel,
    IReceivingDiscrepancyStore discrepancies)
{
    public async Task<Result<IReadOnlyList<PerformanceMetric>>> GetAsync(
        MembershipContext ctx, Guid supplierId, CancellationToken ct = default)
    {
        var base_ = await intel.IntelAsync(ctx, supplierId, ct);
        if (base_.IsFailure) return Result<IReadOnlyList<PerformanceMetric>>.Fail(base_.Error!);
        var v = base_.Value!;
        var disc = await discrepancies.ListForSupplierAsync(ctx.OrgId, supplierId, 200, ct);
        return Result<IReadOnlyList<PerformanceMetric>>.Ok([
            new PerformanceMetric("volume.ordered", "Quantity ordered", v.QuantityOrdered.ToString("0.####"), "units",
                "sum of PO line QuantityOrdered", "first 50 orders", "unit-mixed totals are informational"),
            new PerformanceMetric("volume.received", "Quantity received", v.QuantityReceived.ToString("0.####"), "units",
                "sum of PO line QuantityReceived", "first 50 orders", "unit-mixed totals are informational"),
            new PerformanceMetric("receipts.matched", "Matched receipts", v.ReceiptCount.ToString(), "receipts",
                "rows in procurement.PurchaseOrderReceipts", "first 50 orders", "match-only links, stock posts via inventory"),
            new PerformanceMetric("discrepancies.recorded", "Recorded discrepancies", disc.Count.ToString(), "observations",
                "rows in procurement.ReceivingDiscrepancies + receipt notes", "cap 200", "observations, never accusations"),
            new PerformanceMetric("orders.short-closed", "Short-closed orders",
                v.Warnings.FirstOrDefault(w => w.Key == "closed-short")?.Count.ToString() ?? "0", "orders",
                "Closed orders with received < ordered", "first 50 orders", "partial fulfillment, not a score"),
        ]);
    }
}
