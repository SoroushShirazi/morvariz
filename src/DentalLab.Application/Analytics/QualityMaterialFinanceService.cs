// Batch94: quality, material, and finance analytics. Bounded scans with
// disclosed caps; currencies never converted; units never mixed.

using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Finance.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Inventory;
using DentalLab.Application.Inventory.Ports;
using DentalLab.Application.Procurement.Ports;
using DentalLab.Application.Quality.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Analytics;

public sealed record CategoryCount(string Category, int Count);
public sealed record QualityBreakdown(
    int OpenTotal, IReadOnlyList<CategoryCount> ByCategory, IReadOnlyList<CategoryCount> ByEquipment,
    int WithRework, bool Truncated);

public sealed class QualityAnalyticsService(
    IQualityInspectionStore inspections,
    IInspectionObservationStore observations,
    INonconformanceStore ncrs,
    IProductionTaskStore tasks,
    IOrganizationStore orgs,
    IClock clock)
{
    private const int Cap = 200;

    public async Task<Result<QualityBreakdown>> OpenNonconformancesAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.read")) return Result<QualityBreakdown>.Fail(Errors.Forbidden());
        var open = await ncrs.ListOpenAsync(ctx.OrgId, Cap, ct);
        var byCat = open.GroupBy(n => string.IsNullOrWhiteSpace(n.Category) ? "Unknown" : n.Category)
            .Select(g => new CategoryCount(g.Key, g.Count())).OrderByDescending(c => c.Count).ToList();
        var byEq = open.Where(n => n.EquipmentId.HasValue)
            .GroupBy(n => n.EquipmentId!.Value.ToString("N")[..8])
            .Select(g => new CategoryCount(g.Key, g.Count())).OrderByDescending(c => c.Count).ToList();
        var withRework = open.Count(n => n.ReworkTaskId.HasValue);
        return Result<QualityBreakdown>.Ok(new QualityBreakdown(open.Count, byCat, byEq, withRework, open.Count >= Cap));
    }

    public async Task<Result<InspectionObservationCoverage>> ObservationCoverageAsync(
        MembershipContext ctx, int windowDays, CancellationToken ct = default)
    {
        if (!ctx.Has("quality.read")) return Result<InspectionObservationCoverage>.Fail(Errors.Forbidden());
        if (windowDays is < 1 or > 365)
            return Result<InspectionObservationCoverage>.Fail(Errors.Validation("Window must be 1-365 days."));
        var since = clock.UtcNow.AddDays(-windowDays);
        var recent = (await inspections.ListRecentAsync(ctx.OrgId, Cap, ct))
            .Where(i => i.CreatedAtUtc >= since).ToList();
        // Observations live on the inspection aggregate; coverage = share of
        // inspections carrying at least one recorded observation row.
        var withObservations = 0;
        foreach (var inspection in recent)
        {
            if ((await observations.ListForInspectionAsync(ctx.OrgId, inspection.InspectionId, ct)).Count > 0)
                withObservations++;
        }
        return Result<InspectionObservationCoverage>.Ok(new InspectionObservationCoverage(
            recent.Count, withObservations, recent.Count >= Cap));
    }
}

public sealed record InspectionObservationCoverage(int Inspections, int WithObservations, bool Truncated);

public sealed record WarehouseStock(string LocationId, string Name, string? BranchName, int Items, int Batches, int ExpiringBatches, string Note,
    // Stable note key; clients render it from their locale dictionary.
    string? NoteCode = null);
public sealed record UnitConsumption(string Unit, decimal Consumed, decimal Wasted);
public sealed record ConsumptionSummary(IReadOnlyList<UnitConsumption> ByUnit, int MovementRows, bool Truncated, string Note,
    string? NoteCode = null);
public sealed record TraceabilityCoverage(int Receipts, int ReceiptsWithLot, string Note);

public sealed class MaterialAnalyticsService(
    IInventoryItemStore items,
    IStockLocationStore locations,
    IStockMovementStore movements,
    IReservationStore reservations,
    IPurchaseRequestStore requests,
    IPurchaseOrderStore orders,
    IPurchaseOrderLineStore lines,
    IOrganizationStore orgs,
    InventoryService inventory,
    IClock clock)
{
    private const int Cap = 50;

    public async Task<Result<IReadOnlyList<WarehouseStock>>> StockByWarehouseAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.read")) return Result<IReadOnlyList<WarehouseStock>>.Fail(Errors.Forbidden());
        var locs = (await locations.ListAsync(ctx.OrgId, null, ct)).Take(Cap).ToList();
        var out_ = new List<WarehouseStock>();
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        foreach (var l in locs)
        {
            var balances = await inventory.BalancesAsync(ctx, null, l.LocationId, ct);
            var itemCount = balances.IsSuccess ? balances.Value!.Count : 0;
            var recent = await movements.ListAsync(ctx.OrgId, null, l.LocationId, null, null, null, 1, 200, ct);
            var lots = recent.Where(m => m.Type == Domain.Inventory.StockMovementType.Receipt && !string.IsNullOrWhiteSpace(m.Lot)).ToList();
            out_.Add(new WarehouseStock(l.LocationId.ToString("N"), l.Name, null, itemCount,
                lots.Select(m => m.Lot).Distinct(StringComparer.Ordinal).Count(),
                lots.Count(m => m.ExpiryDate.HasValue && m.ExpiryDate.Value <= today.AddDays(90)),
                "On-hand quantities are per item and never summed across units; counts only.",
                "analytics.note.warehouses"));
        }
        return Result<IReadOnlyList<WarehouseStock>>.Ok(out_);
    }

    public async Task<Result<ConsumptionSummary>> ConsumptionAsync(
        MembershipContext ctx, int windowDays, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.read")) return Result<ConsumptionSummary>.Fail(Errors.Forbidden());
        if (windowDays is < 1 or > 365)
            return Result<ConsumptionSummary>.Fail(Errors.Validation("Window must be 1-365 days."));
        var since = clock.UtcNow.AddDays(-windowDays);
        var rows = await movements.ListSinceAsync(ctx.OrgId, null, since, 5000, ct);
        var byUnit = rows
            .Where(m => m.Type is Domain.Inventory.StockMovementType.Consume or Domain.Inventory.StockMovementType.Waste)
            .GroupBy(m => m.Unit ?? "?")
            .Select(g => new UnitConsumption(g.Key,
                g.Where(m => m.Type == Domain.Inventory.StockMovementType.Consume).Sum(m => -m.Quantity),
                g.Where(m => m.Type == Domain.Inventory.StockMovementType.Waste).Sum(m => -m.Quantity)))
            .OrderBy(u => u.Unit).ToList();
        return Result<ConsumptionSummary>.Ok(new ConsumptionSummary(byUnit, rows.Count, rows.Count >= 5000,
            "Consume+Waste rows only, grouped by unit — never summed across units.",
            "analytics.note.consumption"));
    }

    public async Task<Result<TraceabilityCoverage>> TraceabilityAsync(
        MembershipContext ctx, int windowDays, CancellationToken ct = default)
    {
        if (!ctx.Has("inventory.read")) return Result<TraceabilityCoverage>.Fail(Errors.Forbidden());
        if (windowDays is < 1 or > 365)
            return Result<TraceabilityCoverage>.Fail(Errors.Validation("Window must be 1-365 days."));
        var since = clock.UtcNow.AddDays(-windowDays);
        var rows = await movements.ListSinceAsync(ctx.OrgId, null, since, 5000, ct);
        var receipts = rows.Where(m => m.Type == Domain.Inventory.StockMovementType.Receipt).ToList();
        return Result<TraceabilityCoverage>.Ok(new TraceabilityCoverage(receipts.Count,
            receipts.Count(m => !string.IsNullOrWhiteSpace(m.Lot)),
            "Share of receipt rows carrying a lot identity in the window (cap 5000, stated)."));
    }
}

public sealed record InvoiceBucket(string Status, int Count);
public sealed record CurrencyOutstanding(string Currency, decimal Outstanding, decimal Overdue);
public sealed record FinanceSummary(
    IReadOnlyList<InvoiceBucket> ByStatus, IReadOnlyList<CurrencyOutstanding> Outstanding,
    bool Truncated, string Note, string? NoteCode = null);

public sealed class FinanceAnalyticsService(
    IInvoiceStore invoices,
    IPaymentStore payments,
    ICaseStore cases,
    IOrganizationStore orgs,
    IClock clock)
{
    private const int Cap = 500;

    public async Task<Result<FinanceSummary>> SummaryAsync(
        MembershipContext ctx, Guid? branchId, CancellationToken ct = default)
    {
        if (!ctx.Has("finance.read")) return Result<FinanceSummary>.Fail(Errors.Forbidden());
        var branchError = Enterprise.BranchScope.ResolveBranchFilter(ctx, branchId, out var effectiveBranch);
        if (branchError is not null) return Result<FinanceSummary>.Fail(branchError);
        branchId = effectiveBranch;
        var byStatus = new List<InvoiceBucket>();
        foreach (var st in new[] { "Draft", "Issued", "PartiallyPaid", "Paid", "Cancelled" })
            byStatus.Add(new InvoiceBucket(st, (await invoices.SearchAsync(ctx.OrgId, null, null, st, 1, 1, ct, branchId: branchId)).Total));
        var page = await invoices.SearchAsync(ctx.OrgId, null, null, null, 1, Cap, ct, branchId: branchId);
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var outstanding = new Dictionary<string, (decimal Out, decimal Over)>(StringComparer.Ordinal);
        foreach (var inv in page.Items)
        {
            if (branchId.HasValue)
            {
                var kase = await cases.GetAsync(inv.CaseId, ct);
                if (kase is null || kase.OrgId != ctx.OrgId || kase.BranchId != branchId.Value) continue;
            }
            if (inv.Status is not (Domain.Finance.InvoiceStatus.Issued or Domain.Finance.InvoiceStatus.PartiallyPaid))
                continue;
            var paid = (await payments.ListByInvoiceAsync(ctx.OrgId, inv.InvoiceId, ct)).Sum(p => p.Amount);
            var balance = inv.Total - paid;
            if (balance <= 0) continue;
            outstanding.TryGetValue(inv.Currency, out var acc);
            acc.Out += balance;
            if (inv.DueDate.HasValue && inv.DueDate.Value < today) acc.Over += balance;
            outstanding[inv.Currency] = acc;
        }
        return Result<FinanceSummary>.Ok(new FinanceSummary(byStatus,
            outstanding.OrderBy(kv => kv.Key).Select(kv => new CurrencyOutstanding(kv.Key, kv.Value.Out, kv.Value.Over)).ToList(),
            page.Total > page.Items.Count,
            "Issued invoice amounts are receivables, never revenue or profit; per-currency buckets, never converted.",
            "analytics.note.financeSummary"));
    }
}
