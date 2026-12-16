// Batch94: clinic, supply, and branch analytics — cohort-defined, perm-gated,
// no satisfaction/churn/ranking inferences.

using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Crm.Ports;
using DentalLab.Application.Dispatch.Ports;
using DentalLab.Application.Finance.Ports;
using DentalLab.Application.Feedback.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Inventory.Ports;
using DentalLab.Application.Procurement.Ports;
using DentalLab.Application.Quality.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Analytics;

public sealed record ClinicCohort(
    Guid ClinicId, string Name, int ActiveCases, int CasesInWindow, bool RepeatOrdering,
    int OpenTickets, int FeedbackCount, string Note, string? NoteCode = null);

public sealed class ClinicAnalyticsService(
    IClinicStore clinics,
    ICaseStore cases,
    ISupportTicketStore tickets,
    ICaseFeedbackStore feedback,
    IShipmentStore shipments,
    IOrganizationStore orgs,
    IClock clock)
{
    private const int Cap = 100;

    public async Task<Result<IReadOnlyList<ClinicCohort>>> CohortsAsync(
        MembershipContext ctx, int windowDays, Guid? branchId = null, CancellationToken ct = default)
    {
        if (!ctx.Has("crm.read") || !ctx.Has("cases.read"))
            return Result<IReadOnlyList<ClinicCohort>>.Fail(Errors.Forbidden());
        var branchError = Enterprise.BranchScope.ResolveBranchFilter(ctx, branchId, out var effectiveBranch);
        if (branchError is not null) return Result<IReadOnlyList<ClinicCohort>>.Fail(branchError);
        branchId = effectiveBranch;
        if (windowDays is < 1 or > 365)
            return Result<IReadOnlyList<ClinicCohort>>.Fail(Errors.Validation("Window must be 1-365 days."));
        var since = clock.UtcNow.AddDays(-windowDays);
        var page = await clinics.SearchAsync(ctx.OrgId, null, true, 1, Cap, ct);
        var out_ = new List<ClinicCohort>();
        foreach (var c in page.Items)
        {
            var active = await cases.SearchAsync(ctx.OrgId, null, null, null, c.ClinicId,
                includeClosed: false, sort: "newest", page: 1, pageSize: 1, ct: ct, branchId: branchId);
            var window = await cases.SearchAsync(ctx.OrgId, null, null, null, c.ClinicId,
                includeClosed: true, sort: "newest", page: 1, pageSize: Cap, ct: ct, branchId: branchId);
            var inWindow = window.Items.Count(k => k.CreatedAtUtc >= since);
            var ticketCount = 0;
            if (ctx.Has("support.manage"))
            {
                var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
                foreach (var st in new[] { "Open", "InProgress", "WaitingOnClinic" })
                    ticketCount += (await tickets.SearchAsync(ctx.OrgId, null, c.ClinicId, null,
                        false, st, null, null, false, today, 1, 1, ct)).Total;
            }
            var fb = 0;
            foreach (var k in window.Items.Take(5))
                fb += (await feedback.ListByCaseAsync(ctx.OrgId, k.CaseId, ct)).Count;
            out_.Add(new ClinicCohort(c.ClinicId, c.Name, active.Total, inWindow, inWindow > 1,
                ticketCount, fb,
                "Repeat ordering = >1 case in window. Volume is not satisfaction; no churn inference; per-clinic data never crosses clinics.",
                "analytics.note.clinics"));
        }
        return Result<IReadOnlyList<ClinicCohort>>.Ok(out_);
    }
}

public sealed record SupplierVolume(
    Guid SupplierId, string Name, decimal Ordered, decimal Received, int Discrepancies, int PartialOrders, string Note,
    string? NoteCode = null);

public sealed class SupplyAnalyticsService(
    ISupplierStore suppliers,
    IPurchaseOrderStore orders,
    IPurchaseOrderLineStore lines,
    IPurchaseRequestStore requests,
    IReceivingDiscrepancyStore discrepancies,
    IOrganizationStore orgs)
{
    private const int Cap = 50;

    public async Task<Result<IReadOnlyList<SupplierVolume>>> VolumesAsync(
        MembershipContext ctx, Guid? branchId, CancellationToken ct = default)
    {
        if (!ctx.Has("procurement.request"))
            return Result<IReadOnlyList<SupplierVolume>>.Fail(Errors.Forbidden());
        var branchError = Enterprise.BranchScope.ResolveBranchFilter(ctx, branchId, out var effectiveBranch);
        if (branchError is not null) return Result<IReadOnlyList<SupplierVolume>>.Fail(branchError);
        branchId = effectiveBranch;
        var page = await suppliers.SearchAsync(ctx.OrgId, null, false, 1, Cap, ct);
        var branchRequests = branchId.HasValue
            ? (await requests.SearchAsync(ctx.OrgId, null, null, 1, 100, ct)).Items
                .Where(r => r.BranchId == branchId.Value).Select(r => r.RequestId).ToHashSet()
            : null;
        var out_ = new List<SupplierVolume>();
        foreach (var s in page.Items)
        {
            var orderPage = await orders.SearchAsync(ctx.OrgId, null, s.SupplierId, 1, Cap, ct);
            var scopedOrders = branchRequests is null
                ? orderPage.Items
                : orderPage.Items.Where(o => o.RequestId.HasValue && branchRequests.Contains(o.RequestId.Value)).ToList();
            decimal ordered = 0, received = 0;
            var partial = 0;
            foreach (var o in scopedOrders)
            {
                foreach (var l in await lines.ListByOrderAsync(ctx.OrgId, o.OrderId, ct))
                {
                    ordered += l.QuantityOrdered;
                    received += l.QuantityReceived;
                    if (l.QuantityReceived > 0 && l.QuantityReceived < l.QuantityOrdered) partial++;
                }
            }
            var disc = (await discrepancies.ListForSupplierAsync(ctx.OrgId, s.SupplierId, 200, ct)).Count;
            out_.Add(new SupplierVolume(s.SupplierId, s.Name, ordered, received, disc, partial,
                "Quantities only; no performance ratings; no on-time claims (no promised dates)."
                + (branchId.HasValue ? " Branch-scoped via request linkage." : ""),
                branchId.HasValue ? "analytics.note.suppliersBranch" : "analytics.note.suppliers"));
        }
        return Result<IReadOnlyList<SupplierVolume>>.Ok(out_);
    }
}

public sealed record BranchComparison(
    Guid BranchId, string Name, int ActiveCases, int OpenTasks, int CompletedTasks30d,
    int OpenNcr, int MovementRows, string Completeness);

public sealed class BranchAnalyticsService(
    IOrganizationStore orgs,
    ICaseStore cases,
    IProductionTaskStore tasks,
    INonconformanceStore ncrs,
    IStockMovementStore movements,
    IStockLocationStore locations,
    IClock clock)
{
    private const int Cap = 10;

    public async Task<Result<IReadOnlyList<BranchComparison>>> CompareAsync(
        MembershipContext ctx, Guid? branchId = null, CancellationToken ct = default)
    {
        if (!ctx.Has("cases.read") || !ctx.Has("tasks.read"))
            return Result<IReadOnlyList<BranchComparison>>.Fail(Errors.Forbidden());
        var branchError = Enterprise.BranchScope.ResolveBranchFilter(ctx, branchId, out var effectiveBranch);
        if (branchError is not null) return Result<IReadOnlyList<BranchComparison>>.Fail(branchError);
        branchId = effectiveBranch;
        var branches = (await orgs.ListBranchesAsync(ctx.OrgId, ct)).Take(Cap).ToList();
        // Feature 44b: a branch-scoped member sees a single row for their own
        // branch; an explicit filter narrows an org-wide caller the same way.
        if (branchId.HasValue)
            branches = branches.Where(b => b.BranchId == branchId.Value).ToList();
        var since = clock.UtcNow.AddDays(-30);
        var openNcrs = ctx.Has("quality.read") ? await ncrs.ListOpenAsync(ctx.OrgId, 200, ct) : [];
        var openNcrBranch = new Dictionary<Guid, Guid?>();
        foreach (var n in openNcrs)
        {
            if (!openNcrBranch.ContainsKey(n.CaseId))
                openNcrBranch[n.CaseId] = (await cases.GetAsync(n.CaseId, ct))?.BranchId;
        }
        var allLocations = ctx.Has("inventory.read") ? await locations.ListAsync(ctx.OrgId, null, ct) : [];
        var out_ = new List<BranchComparison>();
        foreach (var b in branches)
        {
            var activeCases = await cases.SearchAsync(ctx.OrgId, null, null, null, null,
                false, "created", 1, 1, ct: ct, branchId: b.BranchId);
            var openTasks = await tasks.SearchAsync(ctx.OrgId, null, null, false, "Open", null,
                false, default, null, null, 1, 1, ct, branchId: b.BranchId);
            var doneTasks = await tasks.SearchAsync(ctx.OrgId, null, null, false, "Completed", null,
                false, default, null, null, 1, 200, ct, branchId: b.BranchId);
            var done30 = doneTasks.Items.Count(t => t.CompletedAtUtc.HasValue && t.CompletedAtUtc.Value >= since);
            var branchNcr = openNcrs.Count(n => openNcrBranch.GetValueOrDefault(n.CaseId) == b.BranchId);
            var branchLocations = allLocations.Where(l => l.BranchId == b.BranchId).ToList();
            var moves = 0;
            if (ctx.Has("inventory.read"))
            {
                foreach (var loc in branchLocations)
                    moves += await movements.CountAsync(ctx.OrgId, null, loc.LocationId, null, null, null, ct);
            }
            out_.Add(new BranchComparison(b.BranchId, b.Name, activeCases.Total, openTasks.Total,
                done30, branchNcr, moves,
                "Raw counts; not comparable across differently-sized branches — no rankings."));
        }
        return Result<IReadOnlyList<BranchComparison>>.Ok(out_);
    }
}
