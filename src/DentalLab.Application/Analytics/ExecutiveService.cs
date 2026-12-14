// Batch94: executive overview (composition over verified summaries) and
// production analytics (bounded breakdowns, explicit units, calendar elapsed).

using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Dispatch.Ports;
using DentalLab.Application.Enterprise;
using DentalLab.Application.Finance;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Inventory;
using DentalLab.Application.Procurement.Ports;
using DentalLab.Application.Quality;
using DentalLab.Domain.Common;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Analytics;

public sealed record ExecutiveSection(string Key, string Label, string State, string Note);

public sealed record ExecutiveOverview(
    IReadOnlyList<ExecutiveSection> Sections,
    DateTimeOffset GeneratedAtUtc, string MetricVersion, string Note);

public sealed class ExecutiveService(
    EnterpriseService enterprise,
    QualityMetricsService quality,
    DemandOutlookService demand,
    FinanceService finance,
    IOrganizationStore orgs,
    IClock clock)
{
    public async Task<Result<ExecutiveOverview>> GetAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        var sections = new List<ExecutiveSection>();
        string State(bool ok, bool empty) => !ok ? "Unavailable" : empty ? "NoData" : "Available";

        if (ctx.Has("cases.read") && ctx.Has("tasks.read"))
        {
            var overview = await enterprise.GetOverviewAsync(ctx, ct);
            if (overview.IsSuccess)
            {
                var o = overview.Value!;
                sections.Add(new ExecutiveSection("cases", "Active cases",
                    o.Branches.Count == 0 && (o.Tasks?.Total ?? 0) == 0 ? "NoData" : "Available",
                    $"Branches tracked: {o.Branches.Count}; open tasks: {o.Tasks?.Total ?? 0} (unit: tasks, snapshot)."));
                if (o.Quality is not null)
                    sections.Add(new ExecutiveSection("quality", "Recent inspections (30d)",
                        o.Quality.RecentInspections == 0 ? "NoData" : "Available",
                        $"Inspections: {o.Quality.RecentInspections}; failed: {o.Quality.Failed}; open NCRs: {o.Quality.OpenNonconformances} (unit: inspections)."));
                if (o.Shipments is not null)
                    sections.Add(new ExecutiveSection("shipments", "Shipments in transit",
                        "Available", $"In transit: {o.Shipments.InTransit} (unit: shipments, snapshot)."));
                sections.Add(new ExecutiveSection("finance", "Finance by branch and currency",
                    o.Finance.Count == 0 ? "NoData" : "Available",
                    $"Slices: {o.Finance.Count} (unit: currency amounts, never converted)."));
                sections.Add(new ExecutiveSection("network", "Network directory",
                    "Available", $"Suppliers: {o.Suppliers.Count}; clinics: {o.Clinics.Count} (recorded rows only)."));
            }
            else sections.Add(new ExecutiveSection("enterprise", "Enterprise overview", "Unavailable", "Permission or scope gate."));
        }
        else sections.Add(new ExecutiveSection("enterprise", "Enterprise overview", "Unavailable", "Requires cases.read + tasks.read."));

        if (ctx.Has("quality.read"))
        {
            var qm = await quality.GetAsync(ctx, 30, ct);
            sections.Add(new ExecutiveSection("quality-metrics", "Quality metrics (30d)",
                State(qm.IsSuccess, qm.IsSuccess && qm.Value!.Count == 0),
                qm.IsSuccess ? "Denominators shown; capped scans disclosed." : "Permission or scope gate."));
        }
        if (ctx.Has("inventory.read"))
        {
            var outlook = await demand.OutlookAsync(ctx, 30, 7, null, ct);
            sections.Add(new ExecutiveSection("material", "Material outlook (30d window, 7d lead)",
                State(outlook.IsSuccess, outlook.IsSuccess && outlook.Value!.Lines.Count == 0),
                outlook.IsSuccess ? "Deterministic projection from trailing consumption; estimate, never commitment." : "Permission or scope gate."));
        }
        if (ctx.Has("finance.read"))
        {
            var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
            var forecast = await finance.ForecastAsync(ctx, today, today.AddDays(30), null, ct);
            sections.Add(new ExecutiveSection("cash", "Cash forecast (30d)",
                State(forecast.IsSuccess, false),
                forecast.IsSuccess ? "Per-currency buckets; overdue vs undated vs in-window split; never a guaranteed balance." : "Permission or scope gate."));
        }
        return Result<ExecutiveOverview>.Ok(new ExecutiveOverview(sections, clock.UtcNow,
            $"metric-catalog v{MetricCatalog.Version}",
            "Every figure traces to a metric definition; units never mixed; currencies never converted."));
    }
}

public sealed record StateCount(string State, int Count);
public sealed record Throughput(int CompletedUnits, int WindowDays, int CasesCompleted, bool Truncated, int NullStampsExcluded);
public sealed record CycleStat(string From, string To, double MedianDays, double P90Days, int Samples, int MissingStampsExcluded, string Clock);

public sealed class ProductionAnalyticsService(
    ICaseStore cases,
    ICaseLineStore lines,
    IProductionTaskStore tasks,
    IProductionOperationStore operations,
    IShipmentStore shipments,
    IOrganizationStore orgs,
    IClock clock)
{
    private const int Cap = 200;

    private static DateOnly Today(IClock clock) => DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);

    public async Task<Result<IReadOnlyList<StateCount>>> TasksByStateAsync(
        MembershipContext ctx, Guid? branchId, CancellationToken ct = default)
    {
        if (!ctx.Has("tasks.read")) return Result<IReadOnlyList<StateCount>>.Fail(Errors.Forbidden());
        var branchError = Enterprise.BranchScope.ResolveBranchFilter(ctx, branchId, out var effectiveBranch);
        if (branchError is not null) return Result<IReadOnlyList<StateCount>>.Fail(branchError);
        branchId = effectiveBranch;
        var out_ = new List<StateCount>();
        foreach (var st in new[] { "Open", "InProgress", "Blocked", "Completed", "Cancelled" })
        {
            var page = await tasks.SearchAsync(ctx.OrgId, null, null, false, st, null,
                false, default, null, null, 1, 1, ct, branchId: branchId);
            out_.Add(new StateCount(st, page.Total));
        }
        var rework = await tasks.SearchAsync(ctx.OrgId, null, null, false, null, "Rework",
            false, default, null, null, 1, 1, ct, branchId: branchId);
        out_.Add(new StateCount("Rework", rework.Total));
        return Result<IReadOnlyList<StateCount>>.Ok(out_);
    }

    public async Task<Result<Throughput>> ThroughputAsync(
        MembershipContext ctx, int windowDays, CancellationToken ct = default)
    {
        if (!ctx.Has("cases.read")) return Result<Throughput>.Fail(Errors.Forbidden());
        if (windowDays is < 1 or > 365)
            return Result<Throughput>.Fail(Errors.Validation("Window must be 1-365 days."));
        var since = clock.UtcNow.AddDays(-windowDays);
        var page = await cases.SearchAsync(ctx.OrgId, null, "Completed", null, null,
            includeClosed: true, sort: "newest", page: 1, pageSize: Cap, ct: ct);
        var units = 0;
        var counted = 0;
        var nullStamps = 0;
        foreach (var kase in page.Items)
        {
            if (kase.DecidedAtUtc is null) { nullStamps++; continue; }
            if (kase.DecidedAtUtc < since) continue;
            counted++;
            units += (await lines.ListByCaseAsync(ctx.OrgId, kase.CaseId, ct)).Sum(l => l.Quantity);
        }
        return Result<Throughput>.Ok(new Throughput(units, windowDays, counted,
            page.Total > page.Items.Count, nullStamps));
    }

    public async Task<Result<IReadOnlyList<CycleStat>>> CycleTimesAsync(
        MembershipContext ctx, int windowDays, CancellationToken ct = default)
    {
        if (!ctx.Has("cases.read") || !ctx.Has("shipping.read"))
            return Result<IReadOnlyList<CycleStat>>.Fail(Errors.Forbidden());
        if (windowDays is < 1 or > 365)
            return Result<IReadOnlyList<CycleStat>>.Fail(Errors.Validation("Window must be 1-365 days."));
        var since = clock.UtcNow.AddDays(-windowDays);
        var page = await cases.SearchAsync(ctx.OrgId, null, "Completed", null, null,
            includeClosed: true, sort: "newest", page: 1, pageSize: Cap, ct: ct);
        var samples = new List<double>();
        var missing = 0;
        foreach (var kase in page.Items)
        {
            if (kase.DecidedAtUtc is null || kase.DecidedAtUtc < since) continue;
            var ships = await shipments.ListByCaseAsync(ctx.OrgId, kase.CaseId, ct);
            var delivered = ships
                .Where(s => s.Status == Domain.Dispatch.ShipmentStatus.Delivered && s.DeliveredAtUtc.HasValue)
                .OrderBy(s => s.DeliveredAtUtc).FirstOrDefault();
            if (delivered?.DeliveredAtUtc is null) { missing++; continue; }
            samples.Add((delivered.DeliveredAtUtc.Value - kase.CreatedAtUtc).TotalDays);
        }
        samples.Sort();
        double At(double p) => samples.Count == 0 ? 0 :
            samples[Math.Min(samples.Count - 1, (int)Math.Floor(p * samples.Count))];
        return Result<IReadOnlyList<CycleStat>>.Ok(new List<CycleStat>
        {
            new("intake", "delivery", samples.Count == 0 ? 0 : At(0.5), samples.Count == 0 ? 0 : At(0.9),
                samples.Count, missing, "elapsed calendar days; no working-hours invention")
        });
    }
}
