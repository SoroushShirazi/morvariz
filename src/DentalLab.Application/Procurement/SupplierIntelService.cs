// G30 (fazes 291-300): supplier intelligence (REQ-SUP-INTEL).
// Read-only aggregation over persisted purchase rows. Every figure traces to
// real records; warnings fire only on counted records. No scores, ratings,
// ETAs, rankings, or predictions — the plan's "no fabricated scores" rule.
// Reads need procurement.request (established convention); cross-org/unknown
// ids are blind 404s.

using DentalLab.Application.Identity;
using DentalLab.Application.Procurement.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Procurement;

namespace DentalLab.Application.Procurement;

public sealed class SupplierIntelService(
    ISupplierStore suppliers,
    IPurchaseOrderStore orders,
    IPurchaseOrderLineStore lines,
    IPurchaseOrderReceiptStore receipts,
    IClock clock)
{
    private const int OrderCap = 50;
    private const int RecentCap = 5;

    public async Task<Result<SupplierIntel>> IntelAsync(
        MembershipContext ctx, Guid supplierId, CancellationToken ct = default)
    {
        if (!ctx.Has("procurement.request")) return Result<SupplierIntel>.Fail(Errors.Forbidden());
        var supplier = await suppliers.GetAsync(supplierId, ct);
        if (supplier is null || supplier.OrgId != ctx.OrgId)
            return Result<SupplierIntel>.Fail(Errors.NotFound("supplier", supplierId.ToString()));

        async Task<int> CountByStatusAsync(string status)
        {
            var page = await orders.SearchAsync(ctx.OrgId, status, supplierId, 1, 1, ct);
            return page.Total;
        }
        var draft = await CountByStatusAsync("Draft");
        var sent = await CountByStatusAsync("Sent");
        var partial = await CountByStatusAsync("PartiallyReceived");
        var received = await CountByStatusAsync("Received");
        var closed = await CountByStatusAsync("Closed");
        var cancelled = await CountByStatusAsync("Cancelled");

        var orderPage = await orders.SearchAsync(ctx.OrgId, null, supplierId, 1, OrderCap, ct);
        var truncated = orderPage.Total > orderPage.Items.Count;

        decimal qtyOrdered = 0m;
        decimal qtyReceived = 0m;
        var spend = new Dictionary<string, (decimal Ordered, decimal Received)>(StringComparer.Ordinal);
        var receiptCount = 0;
        var discrepancyCount = 0;
        var shortClosed = 0;
        foreach (var order in orderPage.Items)
        {
            ct.ThrowIfCancellationRequested();
            var orderLines = await lines.ListByOrderAsync(ctx.OrgId, order.OrderId, ct);
            decimal orderOrdered = 0m;
            decimal orderReceived = 0m;
            foreach (var line in orderLines)
            {
                qtyOrdered += line.QuantityOrdered;
                qtyReceived += line.QuantityReceived;
                orderOrdered += line.QuantityOrdered;
                orderReceived += line.QuantityReceived;
                if (line is { UnitPrice: not null, Currency: not null })
                {
                    var cur = spend.GetValueOrDefault(line.Currency!);
                    cur.Ordered += line.QuantityOrdered * line.UnitPrice!.Value;
                    cur.Received += line.QuantityReceived * line.UnitPrice!.Value;
                    spend[line.Currency!] = cur;
                }
                var lineReceipts = await receipts.ListByLineAsync(ctx.OrgId, line.LineId, ct);
                receiptCount += lineReceipts.Count;
                discrepancyCount += lineReceipts.Count(r => !string.IsNullOrWhiteSpace(r.Note));
            }
            if (order.Status == PurchaseOrderStatus.Closed && orderReceived < orderOrdered)
                shortClosed++;
        }

        var warnings = new List<SupplierWarning>();
        if (discrepancyCount > 0) warnings.Add(new SupplierWarning("receipt-discrepancies", discrepancyCount));
        if (shortClosed > 0) warnings.Add(new SupplierWarning("closed-short", shortClosed));

        var recent = orderPage.Items
            .OrderByDescending(o => o.CreatedAtUtc).Take(RecentCap)
            .Select(o => new SupplierRecentOrder(o.OrderId, o.OrderNumber, o.Status.ToString(), o.CreatedAtUtc))
            .ToList();

        return Result<SupplierIntel>.Ok(new SupplierIntel(
            supplier.SupplierId, supplier.Name, clock.UtcNow,
            new SupplierOrderCounts(draft + sent + partial + received + closed + cancelled,
                draft, sent, partial, received, closed, cancelled),
            qtyOrdered, qtyReceived,
            spend.OrderBy(kv => kv.Key)
                .Select(kv => new SupplierMoney(kv.Key, kv.Value.Ordered, kv.Value.Received))
                .ToList(),
            receiptCount, discrepancyCount, recent, warnings, truncated));
    }
}
