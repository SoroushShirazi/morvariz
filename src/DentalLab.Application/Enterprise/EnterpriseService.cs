// Batch88: enterprise overview — read-only composition over persisted rows
// with per-section permission gates (denied sections are listed as
// unavailable, never bypassed). Every metric states unit, source, and
// exclusions. No targets, no rankings, no currency conversion.

using DentalLab.Application.Audit;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Crm.Ports;
using DentalLab.Application.Dispatch.Ports;
using DentalLab.Application.Dispatch.Ports;
using DentalLab.Application.Equipment.Ports;
using DentalLab.Application.Procurement.Ports;
using DentalLab.Application.Quality.Ports;
using DentalLab.Application.Finance.Ports;
using DentalLab.Application.Scheduling.Ports;
using DentalLab.Application.Files.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Integration.Ports;
using DentalLab.Application.Inventory.Ports;
using DentalLab.Application.Enterprise.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Enterprise;

public sealed record BranchWorkload(
    Guid BranchId, string Name, string? Code, bool IsActive,
    int ActiveCases, int OpenTasks, int UnassignedTasks, int BlockedTasks,
    int Locations, int EquipmentLinked);

public sealed record TaskWorkload(int Total, int Unassigned, int Blocked, int Rework, int Completed);

public sealed record WorkcellCapacity(
    Guid WorkcellId, string Name, string? BranchName, int EquipmentCount,
    int OperationsLast30d, string Note,
    // Stable note key; clients render it from their locale dictionary.
    string? NoteCode = null);

public sealed record LocationStock(
    Guid LocationId, string Name, string? Code, string? BranchName,
    int MovementRows, string Note, string? NoteCode = null);

public sealed record QcWorkload(int RecentInspections, int Failed, int OpenNonconformances, int ActiveHolds);

public sealed record ShipmentActivity(int InTransit, IReadOnlyList<string> RecentNumbers);

public sealed record ProcurementActivity(int OpenRequests, int OpenOrders, int Suppliers);

// Feature 43: consolidated multi-branch statements + cross-branch capacity.
public sealed record BranchFinanceRow(
    Guid BranchId, string BranchName, string? Code, bool IsActive,
    string Currency, decimal Invoiced, decimal Paid, decimal Outstanding, int InvoiceCount);

public sealed record CurrencyTotal(
    string Currency, decimal Invoiced, decimal Paid, decimal Outstanding);

public sealed record BranchFinanceSummary(
    IReadOnlyList<BranchFinanceRow> Branches, IReadOnlyList<CurrencyTotal> OrgTotals,
    bool Truncated, DateTimeOffset AsOfUtc, string Note, string? NoteCode = null);

public sealed record BranchCapacityRow(
    Guid BranchId, string BranchName, string? Code,
    int ActiveCases, int WorkcellCount, int ScheduledAllocations, bool NoCapacity,
    DateOnly From, DateOnly To);

public sealed record BranchCapacitySummary(
    IReadOnlyList<BranchCapacityRow> Branches, DateTimeOffset AsOfUtc, string Note,
    string? NoteCode = null);

public sealed record EquipmentStatusCounts(int Active, int OutOfService, int Retired, int OverdueMaintenance);

public sealed record FinanceSlice(Guid? BranchId, string BranchName, string Currency,
    decimal Invoiced, decimal Paid, decimal Outstanding, int InvoiceCount);

public sealed record NetworkSupplier(string Name, int OrderCount);
public sealed record NetworkClinic(string Name, int DentistCount, int ActiveCaseCount);
public sealed record NetworkManufacturer(string Name, int ProductCount);
public sealed record NetworkBranch(string Name, int MemberCount);

public sealed record UnavailableSection(string Section, string RequiredPermission);

public sealed record EnterpriseOverview(
    IReadOnlyList<BranchWorkload> Branches,
    TaskWorkload? Tasks,
    IReadOnlyList<WorkcellCapacity> Workcells,
    IReadOnlyList<LocationStock> Locations,
    QcWorkload? Quality,
    ShipmentActivity? Shipments,
    ProcurementActivity? Procurement,
    EquipmentStatusCounts? Equipment,
    IReadOnlyList<FinanceSlice> Finance,
    string FinanceNote,
    IReadOnlyList<NetworkSupplier> Suppliers,
    IReadOnlyList<NetworkClinic> Clinics,
    IReadOnlyList<NetworkManufacturer> Manufacturers,
    IReadOnlyList<NetworkBranch> NetworkBranches,
    IReadOnlyList<UnavailableSection> Unavailable,
    DateTimeOffset GeneratedAtUtc,
    string CapsNote,
    // Stable keys for the two overview notes.
    string? FinanceNoteCode = null,
    string? CapsNoteCode = null);

public sealed class EnterpriseService(
    IOrganizationStore orgs,
    IMembershipStore memberships,
    ICaseStore cases,
    IProductionTaskStore tasks,
    IProductionOperationStore operations,
    IWorkcellStore workcells,
    IWorkcellEquipmentLinkStore workcellLinks,
    IEquipmentStore equipment,
    IMaintenanceOrderStore maintenance,
    IStockLocationStore locations,
    IStockMovementStore movements,
    IQualityInspectionStore inspections,
    INonconformanceStore ncrs,
    IQualityHoldStore holds,
    IShipmentStore shipments,
    IInvoiceStore invoices,
    IPaymentStore payments,
    ISchedulingStore scheduling,
    ISupplierStore suppliers,
    IPurchaseRequestStore requests,
    IPurchaseOrderStore orders,
    IClinicStore clinics,
    IDentistStore dentists,
    DentalLab.Application.Knowledge.Ports.IManufacturerStore manufacturers,
    IClock clock)
{
    private const int BranchCap = 10;
    private const int ListCap = 50;

    public async Task<Result<EnterpriseOverview>> GetOverviewAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        var unavailable = new List<UnavailableSection>();
        void Need(string section, string perm)
        {
            if (!ctx.Has(perm)) unavailable.Add(new UnavailableSection(section, perm));
        }

        var branches = (await orgs.ListBranchesAsync(ctx.OrgId, ct)).Take(BranchCap).ToList();
        // Feature 43: branch-scoped members see only their own branch's workload.
        Guid? scopedBranch = BranchScope.IsScoped(ctx) ? ctx.BranchId : null;
        if (BranchScope.IsScoped(ctx))
            branches = branches.Where(b => b.BranchId == ctx.BranchId).ToList();
        var branchWorkloads = new List<BranchWorkload>();
        if (ctx.Has("cases.read") && ctx.Has("tasks.read"))
        {
            foreach (var b in branches)
            {
                var activeCases = await cases.SearchAsync(ctx.OrgId, null, null, null, null,
                    false, "created", 1, 1, ct: ct, branchId: b.BranchId);
                var openTasks = await tasks.SearchAsync(ctx.OrgId, null, null, false, "Open", null,
                    false, default, null, null, 1, 1, ct, branchId: b.BranchId);
                var unassigned = await tasks.SearchAsync(ctx.OrgId, null, null, true, null, null,
                    false, default, null, null, 1, 1, ct, branchId: b.BranchId);
                var blocked = await tasks.SearchAsync(ctx.OrgId, null, null, false, "Blocked", null,
                    false, default, null, null, 1, 1, ct, branchId: b.BranchId);
                var locCount = (await locations.ListAsync(ctx.OrgId, null, ct))
                    .Count(l => l.BranchId == b.BranchId);
                var eqCount = 0;
                foreach (var w in await workcells.SearchAsync(ctx.OrgId, null, b.BranchId, true, 50, ct))
                    eqCount += (await workcellLinks.ListForWorkcellAsync(ctx.OrgId, w.WorkcellId, ct)).Count;
                branchWorkloads.Add(new BranchWorkload(b.BranchId, b.Name, b.Code, b.IsActive,
                    activeCases.Total, openTasks.Total, unassigned.Total, blocked.Total, locCount, eqCount));
            }
        }
        else unavailable.Add(new UnavailableSection("branches", "cases.read + tasks.read"));

        TaskWorkload? taskSummary = null;
        if (ctx.Has("tasks.read"))
        {
            var all = await tasks.SearchAsync(ctx.OrgId, null, null, false, null, null, false, default, null, null, 1, 1, ct, branchId: scopedBranch);
            var un = await tasks.SearchAsync(ctx.OrgId, null, null, true, null, null, false, default, null, null, 1, 1, ct, branchId: scopedBranch);
            var bl = await tasks.SearchAsync(ctx.OrgId, null, null, false, "Blocked", null, false, default, null, null, 1, 1, ct, branchId: scopedBranch);
            var rw = await tasks.SearchAsync(ctx.OrgId, null, null, false, null, "Rework", false, default, null, null, 1, 1, ct, branchId: scopedBranch);
            var done = await tasks.SearchAsync(ctx.OrgId, null, null, false, "Completed", null, false, default, null, null, 1, 1, ct, branchId: scopedBranch);
            taskSummary = new TaskWorkload(all.Total, un.Total, bl.Total, rw.Total, done.Total);
        }
        else Need("tasks", "tasks.read");

        var workcellCaps = new List<WorkcellCapacity>();
        if (ctx.Has("equipment.read") && ctx.Has("tasks.read"))
        {
            var since = clock.UtcNow.AddDays(-30);
            var branchNames = branches.ToDictionary(b => b.BranchId, b => b.Name);
            foreach (var w in (await workcells.SearchAsync(ctx.OrgId, null, scopedBranch, true, 20, ct)))
            {
                var linked = await workcellLinks.ListForWorkcellAsync(ctx.OrgId, w.WorkcellId, ct);
                var opCount = 0;
                foreach (var l in linked.Take(20))
                    opCount += (await operations.ListForEquipmentAsync(ctx.OrgId, l.EquipmentId, since, 100, ct)).Count;
                workcellCaps.Add(new WorkcellCapacity(w.WorkcellId, w.Name,
                    w.BranchId.HasValue && branchNames.TryGetValue(w.BranchId.Value, out var bn) ? bn : null,
                    linked.Count, opCount,
                    "Recorded operations in the last 30 days on linked equipment (max 20 links scanned). Not availability, not a promise.",
                    "enterprise.note.workcellOperations"));
            }
        }
        else unavailable.Add(new UnavailableSection("workcells", "equipment.read + tasks.read"));

        var locationStocks = new List<LocationStock>();
        if (ctx.Has("inventory.read"))
        {
            var branchNames = branches.ToDictionary(b => b.BranchId, b => b.Name);
            var locationRows = (await locations.ListAsync(ctx.OrgId, null, ct))
                .Where(l => BranchScope.CanAccess(ctx, l.BranchId));
            foreach (var l in locationRows.Take(50))
            {
                var moves = await movements.CountAsync(ctx.OrgId, null, l.LocationId, null, null, null, ct);
                locationStocks.Add(new LocationStock(l.LocationId, l.Name, null,
                    l.BranchId.HasValue && branchNames.TryGetValue(l.BranchId.Value, out var bn) ? bn : null,
                    moves, "All-time movement rows touching this location (any type).",
                    "enterprise.note.locationMovements"));
            }
        }
        else Need("inventory", "inventory.read");

        QcWorkload? qc = null;
        if (ctx.Has("quality.read"))
        {
            var since = clock.UtcNow.AddDays(-30);
            var recent = (await inspections.ListRecentAsync(ctx.OrgId, 200, ct)).Where(i => i.CreatedAtUtc >= since).ToList();
            var openNcr = await ncrs.ListOpenAsync(ctx.OrgId, 200, ct);
            var activeHolds = (await holds.ListRecentAsync(ctx.OrgId, 200, ct)).Count(h => h.Status == Domain.Quality.QualityHoldStatus.Active);
            qc = new QcWorkload(recent.Count, recent.Count(i => i.Verdict == Domain.Cases.InspectionVerdict.Fail),
                openNcr.Count, activeHolds);
        }
        else Need("quality", "quality.read");

        ShipmentActivity? shipAct = null;
        if (ctx.Has("shipping.read"))
        {
            var transit = await shipments.SearchAsync(ctx.OrgId, "HandedOver", null, null, 1, 1, ct);
            var recent = await shipments.SearchAsync(ctx.OrgId, null, null, null, 1, 10, ct);
            shipAct = new ShipmentActivity(transit.Total, recent.Items.Select(s => s.ShipmentNumber).ToList());
        }
        else Need("shipments", "shipping.read");

        ProcurementActivity? procAct = null;
        if (ctx.Has("procurement.request"))
        {
            var draft = await requests.SearchAsync(ctx.OrgId, "Draft", null, 1, 1, ct);
            var submitted = await requests.SearchAsync(ctx.OrgId, "Submitted", null, 1, 1, ct);
            var sent = await orders.SearchAsync(ctx.OrgId, "Sent", null, 1, 1, ct);
            var partial = await orders.SearchAsync(ctx.OrgId, "PartiallyReceived", null, 1, 1, ct);
            var sups = await suppliers.SearchAsync(ctx.OrgId, null, false, 1, 1, ct);
            procAct = new ProcurementActivity(draft.Total + submitted.Total, sent.Total + partial.Total, sups.Total);
        }
        else Need("procurement", "procurement.request");

        EquipmentStatusCounts? eqStat = null;
        if (ctx.Has("equipment.read"))
        {
            var active = await equipment.SearchAsync(ctx.OrgId, null, Domain.Equipment.EquipmentStatus.Active, null, ct);
            var oos = await equipment.SearchAsync(ctx.OrgId, null, Domain.Equipment.EquipmentStatus.OutOfService, null, ct);
            var retired = await equipment.SearchAsync(ctx.OrgId, null, Domain.Equipment.EquipmentStatus.Retired, null, ct);
            var overdue = await maintenance.ListOverdueAsync(ctx.OrgId, DateOnly.FromDateTime(clock.UtcNow.UtcDateTime), 200, ct);
            eqStat = new EquipmentStatusCounts(active.Count, oos.Count, retired.Count, overdue.Count);
        }
        else Need("equipment", "equipment.read");

        var finance = new List<FinanceSlice>();
        var financeNote = "Grouped by the case's processing branch and invoice currency; amounts are never converted or mixed across currencies. First page only (100 invoices).";
        if (ctx.Has("finance.read") && ctx.Has("cases.read"))
        {
            var page = await invoices.SearchAsync(ctx.OrgId, null, null, null, 1, 100, ct, branchId: scopedBranch);
            var byKey = new Dictionary<(Guid?, string), (decimal Invoiced, decimal Paid, int Count)>();
            foreach (var inv in page.Items)
            {
                if (inv.Status == Domain.Finance.InvoiceStatus.Cancelled) continue;
                Guid? branchId = null;
                var kase = await cases.GetAsync(inv.CaseId, ct);
                if (kase is not null && kase.OrgId == ctx.OrgId) branchId = kase.BranchId;
                if (!BranchScope.CanAccess(ctx, branchId)) continue;
                var paid = (await payments.ListByInvoiceAsync(ctx.OrgId, inv.InvoiceId, ct)).Sum(p => p.Amount);
                var key = (branchId, inv.Currency);
                byKey.TryGetValue(key, out var acc);
                byKey[key] = (acc.Invoiced + inv.Total, acc.Paid + paid, acc.Count + 1);
            }
            var branchNames = branches.ToDictionary(b => (Guid?)b.BranchId, b => b.Name);
            foreach (var kv in byKey.OrderBy(k => k.Key.Item2).ThenBy(k => k.Key.Item1?.ToString()))
            {
                var bid = kv.Key.Item1;
                var cur = kv.Key.Item2;
                finance.Add(new FinanceSlice(bid,
                    bid.HasValue && branchNames.TryGetValue(bid, out var bn) ? bn : "Unassigned (legacy scope)",
                    cur, kv.Value.Invoiced, kv.Value.Paid, kv.Value.Invoiced - kv.Value.Paid, kv.Value.Count));
            }
        }
        else unavailable.Add(new UnavailableSection("finance", "finance.read + cases.read"));

        var netSuppliers = new List<NetworkSupplier>();
        var netClinics = new List<NetworkClinic>();
        var netManufacturers = new List<NetworkManufacturer>();
        var netBranches = new List<NetworkBranch>();
        if (ctx.Has("procurement.request"))
        {
            var sups = await suppliers.SearchAsync(ctx.OrgId, null, false, 1, 10, ct);
            foreach (var s in sups.Items)
            {
                var cnt = await orders.SearchAsync(ctx.OrgId, null, s.SupplierId, 1, 1, ct);
                netSuppliers.Add(new NetworkSupplier(s.Name, cnt.Total));
            }
        }
        else Need("network.suppliers", "procurement.request");
        if (ctx.Has("crm.read"))
        {
            var cl = await clinics.SearchAsync(ctx.OrgId, null, true, 1, 10, ct);
            var counts = await dentists.CountByClinicAsync(ctx.OrgId, ct);
            foreach (var c in cl.Items)
            {
                var active = await cases.SearchAsync(ctx.OrgId, null, null, null, c.ClinicId, false, "created", 1, 1, ct: ct);
                netClinics.Add(new NetworkClinic(c.Name,
                    counts.TryGetValue(c.ClinicId, out var dc) ? dc : 0, active.Total));
            }
        }
        else Need("network.clinics", "crm.read");
        if (ctx.Has("knowledge.read"))
        {
            foreach (var m in await manufacturers.SearchAsync(ctx.OrgId, null, true, 10, ct))
                netManufacturers.Add(new NetworkManufacturer(m.Name, 0));
        }
        else Need("network.manufacturers", "knowledge.read");
        if (ctx.Has("users.read"))
        {
            var members = await memberships.ListByOrgAsync(ctx.OrgId, ct);
            netBranches = branches.Select(b => new NetworkBranch(b.Name,
                members.Count(m => m.BranchId == b.BranchId && m.Status == Domain.Identity.MembershipStatus.Active))).ToList();
        }
        else Need("network.branches", "users.read");

        return Result<EnterpriseOverview>.Ok(new EnterpriseOverview(
            branchWorkloads, taskSummary, workcellCaps, locationStocks, qc, shipAct, procAct, eqStat,
            finance, financeNote, netSuppliers, netClinics, netManufacturers, netBranches,
            unavailable, clock.UtcNow,
            "Branches capped at 10; lists capped at 50/200 as labeled. No targets, no rankings.",
            "enterprise.note.financeGrouping", "enterprise.note.caps"));
    }
    // ── Feature 43: consolidated multi-branch statements + cross-branch capacity ──

    /// <summary>Consolidated financial rollup per branch (derived from the
    /// existing billing rows via Invoice → Case → BranchId; no new ledger).
    /// Branch-scoped members receive their branch only; org-wide members get
    /// every branch plus the org total. Bounded read (500 invoices) disclosed.</summary>
    public async Task<Result<BranchFinanceSummary>> GetBranchFinanceAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("finance.read")) return Result<BranchFinanceSummary>.Fail(Errors.Forbidden());
        var branches = (await orgs.ListBranchesAsync(ctx.OrgId, ct)).ToList();
        Guid? scopedBranch = BranchScope.IsScoped(ctx) ? ctx.BranchId : null;
        var result = await invoices.SearchAsync(ctx.OrgId, null, null, null, 1, 500, ct, branchId: scopedBranch);
        var rows = new List<BranchFinanceRow>();
        var totals = new Dictionary<string, (decimal Invoiced, decimal Paid)>(StringComparer.Ordinal);
        foreach (var invoice in result.Items)
        {
            if (invoice.Status == Domain.Finance.InvoiceStatus.Cancelled) continue;
            var kase = await cases.GetAsync(invoice.CaseId, ct);
            if (kase is null || kase.OrgId != ctx.OrgId) continue;
            if (!BranchScope.CanAccess(ctx, kase.BranchId)) continue;
            var paid = 0m;
            foreach (var payment in await payments.ListByInvoiceAsync(ctx.OrgId, invoice.InvoiceId, ct))
                paid += payment.Amount;
            if (!totals.TryGetValue(invoice.Currency, out var t))
                totals[invoice.Currency] = (invoice.Total, paid);
            else
                totals[invoice.Currency] = (t.Invoiced + invoice.Total, t.Paid + paid);
            var branch = branches.FirstOrDefault(b => b.BranchId == kase.BranchId);
            if (branch is null) continue;
            var row = rows.FirstOrDefault(r => r.BranchId == branch.BranchId);
            if (row is null)
            {
                rows.Add(new BranchFinanceRow(branch.BranchId, branch.Name, branch.Code, branch.IsActive,
                    invoice.Currency, invoice.Total, paid, invoice.Total - paid, 1));
            }
            else
            {
                rows[rows.IndexOf(row)] = row with
                {
                    Invoiced = row.Invoiced + invoice.Total,
                    Paid = row.Paid + paid,
                    Outstanding = row.Outstanding + invoice.Total - paid,
                    InvoiceCount = row.InvoiceCount + 1
                };
            }
        }
        if (BranchScope.IsScoped(ctx))
            rows = rows.Where(r => r.BranchId == ctx.BranchId).ToList();
        var orgTotals = totals.Select(kv => new CurrencyTotal(kv.Key, kv.Value.Invoiced, kv.Value.Paid,
            kv.Value.Invoiced - kv.Value.Paid)).ToList();
        return Result<BranchFinanceSummary>.Ok(new BranchFinanceSummary(
            rows.OrderBy(r => r.BranchName).ToList(), orgTotals, result.Total > result.Items.Count,
            clock.UtcNow, "Derived from issued invoice rows; payments recorded per invoice. No targets.",
            "enterprise.note.branchFinance"));
    }

    /// <summary>Cross-branch capacity: for every branch, active cases + workcells
    /// + schedule allocations over a date window. Computed from real rows only.</summary>
    public async Task<Result<BranchCapacitySummary>> GetBranchCapacityAsync(
        MembershipContext ctx, DateOnly? from, DateOnly? to, CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.read") && !ctx.Has("cases.read"))
            return Result<BranchCapacitySummary>.Fail(Errors.Forbidden());
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var start = from ?? today;
        var end = to ?? today.AddDays(30);
        if (start > end) return Result<BranchCapacitySummary>.Fail(Errors.Validation("From must not be after to."));
        if (end.DayNumber - start.DayNumber > 366)
            return Result<BranchCapacitySummary>.Fail(Errors.Validation("Window is at most 366 days."));
        var branches = (await orgs.ListBranchesAsync(ctx.OrgId, ct))
            .Where(b => b.IsActive).ToList();
        if (BranchScope.IsScoped(ctx))
            branches = branches.Where(b => b.BranchId == ctx.BranchId).ToList();
        var rows = new List<BranchCapacityRow>();
        foreach (var b in branches)
        {
            var activeCases = await cases.SearchAsync(ctx.OrgId, null, null, null, null,
                false, "created", 1, 1, ct: ct, branchId: b.BranchId);
            var cells = await workcells.SearchAsync(ctx.OrgId, null, b.BranchId, true, 100, ct);
            var allocations = 0;
            foreach (var plan in (await scheduling.ListPlansAsync(ctx.OrgId, ct))
                .Where(p => p.BranchId == b.BranchId && (p.Status == "Published" || p.Status == "Active")))
            {
                var version = await scheduling.GetCurrentVersionAsync(plan, ct);
                if (version is null) continue;
                var allocationRows = await scheduling.ListAllocationsAsync(ctx.OrgId, version.VersionId, ct);
                allocations += allocationRows.Count(a =>
                    DateOnly.FromDateTime(a.StartUtc.UtcDateTime) >= start &&
                    DateOnly.FromDateTime(a.StartUtc.UtcDateTime) <= end);
            }
            rows.Add(new BranchCapacityRow(b.BranchId, b.Name, b.Code,
                activeCases.Total, cells.Count, allocations, cells.Count == 0 && allocations == 0,
                start, end));
        }
        return Result<BranchCapacitySummary>.Ok(new BranchCapacitySummary(
            rows.OrderBy(r => r.BranchName).ToList(), clock.UtcNow,
            "Allocated work from published schedule versions; workcells active only. No capacity targets.",
            "enterprise.note.branchCapacity"));
    }
}
