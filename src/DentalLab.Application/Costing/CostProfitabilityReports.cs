// Module 09: profitability, WIP, variance, trend, rework, estimation-accuracy
// and pricing-intelligence reports. All definitions are returned with results.

using DentalLab.Application.Costing.Ports;
using DentalLab.Application.Identity;
using DentalLab.Domain.Common;
using DentalLab.Domain.Costing;

namespace DentalLab.Application.Costing;

public sealed partial class CostProfitabilityService
{
    private static string MarginCategoryFor(decimal? revenue, decimal? profit, decimal? margin, CostingSettings settings)
    {
        if (revenue is null or <= 0m || margin is null)
            return MarginCategories.Unavailable;
        if (profit is < 0m) return MarginCategories.Negative;
        if (profit == 0m) return MarginCategories.Zero;
        return margin < settings.TargetGrossMarginPercent ? MarginCategories.BelowTarget : MarginCategories.Healthy;
    }

    private static decimal ReworkOf(JobComputation c) =>
        CostingMath.Round4(c.CaseEntries.Where(e => e.EntryState is CostEntryStates.Verified or CostEntryStates.Finalized
            && e.ReversalOfEntryId is null && e.ConvertedAmount.HasValue && (e.IsRework || e.CostKind == CostCategoryKinds.Rework))
            .Sum(e => e.ConvertedAmount ?? 0m));

    private async Task<(OrgCostingData Data, List<JobComputation> Jobs)> LoadVisibleJobsAsync(
        MembershipContext ctx, bool loadDetails, CancellationToken ct)
    {
        var data = await LoadOrgDataAsync(ctx, ct);
        var jobs = new List<JobComputation>();
        foreach (var fact in data.Cases)
        {
            if (ctx.BranchId.HasValue && fact.BranchId.HasValue && ctx.BranchId != fact.BranchId) continue;
            jobs.Add(await ComputeJobAsync(ctx, fact, data, loadDetails, ct));
        }
        return (data, jobs);
    }

    public async Task<Result<WipOverviewView>> GetWipAsync(MembershipContext ctx, CancellationToken ct = default)
    {
        EnsureCanReadCosts(ctx, out var denied);
        if (denied is not null) return Result<WipOverviewView>.Fail(denied);
        var data = await LoadOrgDataAsync(ctx, ct);
        if (!data.Settings.WipEnabled) return Result<WipOverviewView>.Fail(Errors.Conflict("WIP costing is disabled for this organization."));
        var items = new List<WipCaseRowView>();
        var allJobs = new List<JobComputation>();
        foreach (var fact in data.Cases)
        {
            if (ctx.BranchId.HasValue && fact.BranchId.HasValue && ctx.BranchId != fact.BranchId) continue;
            if (fact.Status is "Rejected" or "Cancelled") continue;
            var c = await ComputeJobAsync(ctx, fact, data, false, ct);
            allJobs.Add(c);
            if (c.CostingStatus == CostingJobStatuses.Finalized) continue;
            if (c.CaseEntries.Count == 0 && c.Fact.TotalTasks == 0 && c.Fact.Status != "Accepted" && c.Fact.Status != "Completed") continue;
            var primary = PrimaryLine(c.Fact);
            var estimated = c.ApprovedEstimateVersion is not null
                && string.Equals(c.ApprovedEstimateVersion.CostingCurrency, data.Settings.ReportingCurrency, StringComparison.OrdinalIgnoreCase)
                ? c.ApprovedEstimateVersion.TotalCost : (decimal?)null;
            items.Add(new WipCaseRowView(
                c.Fact.CaseId, c.Fact.CaseNumber, c.Fact.ClinicName, primary?.ItemName ?? "Unassigned",
                c.Fact.Status, c.WipState, c.VerifiedActualCost, c.ProvisionalAmount, estimated,
                null, estimated.HasValue ? Math.Max(0m, CostingMath.Round4(estimated.Value - c.VerifiedActualCost)) : null,
                data.Settings.ReportingCurrency, c.CaseEntries.Count,
                c.CaseEntries.Count > 0 ? c.CaseEntries.Max(e => e.RecordedAtUtc) : c.Fact.CreatedAtUtc,
                "Management WIP costing view; not an accounting inventory valuation; provisional/reserved amounts are separated."));
        }
        var totalWip = CostingMath.Round4(items.Sum(i => i.AccumulatedActualCost));
        var totalProv = CostingMath.Round4(items.Sum(i => i.ProvisionalCost));
        var definitions = new List<string>
        {
            "Accumulated actual cost = converted verified/finalized non-reversed cost entries on unfinalized jobs; finalized jobs are excluded from WIP (reopened jobs may re-enter WIP with their preserved entries).",
            "Provisional cost = converted amounts of provisional entries (entries without conversion are not valued here and are counted in data issues).",
            "Planned future cost = remaining approved-estimate budget (max(0, approved estimate total − accumulated actual cost)); it is an estimate-based projection, not a committed future cost.",
            "Reserved inventory quantity/value is not reported as cost: material reservations are not consumption and Inventory owns valuation; no reservation value is fabricated here.",
            "WIP figures are operational management-costing figures, not statutory inventory or accounting valuations."
        };
        return Result<WipOverviewView>.Ok(new WipOverviewView(
            data.Settings.ReportingCurrency, items.Count, totalWip, totalProv,
            items.OrderByDescending(i => i.AccumulatedActualCost).ToList(), definitions, clock.UtcNow));
    }

    public async Task<Result<ProfitabilityOverviewView>> GetProfitabilityOverviewAsync(MembershipContext ctx, CancellationToken ct = default)
    {
        if (IsClinicPortal(ctx) || !ctx.Has("costing.profitability.read") || !ctx.Has("costing.read"))
            return Result<ProfitabilityOverviewView>.Fail(Errors.Forbidden());
        var (data, jobs) = await LoadVisibleJobsAsync(ctx, false, ct);
        var costable = jobs.Where(c => c.Fact.Status is not ("Rejected" or "Cancelled")).ToList();
        var available = costable.Where(c => c.ProfitabilityView.Basis != ProfitabilityBases.Unavailable).ToList();
        var revenue = CostingMath.Round4(available.Sum(c => c.Profitability.Revenue ?? 0m));
        var gross = CostingMath.Round4(available.Sum(c => c.Profitability.GrossProfit ?? 0m));
        decimal? margin = revenue > 0m ? CostingMath.RoundPercent(gross / revenue * 100m) : null;
        var finalizedJobs = costable.Where(c => c.CostingStatus == CostingJobStatuses.Finalized).ToList();
        var estimated = CostingMath.Round4(costable.Where(c => c.ApprovedEstimateVersion is not null
            && string.Equals(c.ApprovedEstimateVersion.CostingCurrency, data.Settings.ReportingCurrency, StringComparison.OrdinalIgnoreCase)).Sum(c => c.ApprovedEstimateVersion!.TotalCost));
        var verified = CostingMath.Round4(costable.Sum(c => c.VerifiedActualCost));
        var finalized = CostingMath.Round4(finalizedJobs.Sum(c => c.ActiveFinalization?.TotalCost ?? 0m));
        var wip = CostingMath.Round4(costable.Where(c => c.CostingStatus != CostingJobStatuses.Finalized).Sum(c => c.VerifiedActualCost));
        var invoiced = costable.Select(c => c.ProfitabilityView.InvoicedAmount).ToList();
        var paid = costable.Select(c => c.ProfitabilityView.PaidAmount).ToList();
        var outstanding = costable.Select(c => c.ProfitabilityView.OutstandingAmount).ToList();
        var definitions = new List<string>
        {
            $"Revenue basis: {data.Settings.RevenueBasis}. Revenue amounts are reporting-currency converted and only included where the basis could be computed.",
            "Gross profit = applicable revenue basis − comparable cost. Gross margin % = gross profit / applicable revenue; zero or missing revenue yields no margin percentage.",
            "Finalized jobs use their immutable finalized cost/revenue snapshot; preliminary jobs use verified actual cost to date with explicit preliminary label.",
            "Invoiced, paid and outstanding totals are shown separately; paid cash is not revenue and is never substituted for the revenue basis.",
            "Job cost is operational management costing, not an accounting general ledger, tax calculation or statutory net profit.",
            "Jobs with unavailable margin are excluded from margin totals and counted separately."
        };
        return Result<ProfitabilityOverviewView>.Ok(new ProfitabilityOverviewView(
            data.Settings.ReportingCurrency, data.Settings.RevenueBasis, data.Settings.TargetGrossMarginPercent,
            data.Settings.LowMarginThresholdPercent, estimated, verified, finalized, wip, revenue,
            available.Count > 0 ? gross : null, margin, finalizedJobs.Count,
            costable.Count(c => c.ProfitabilityView.Basis == ProfitabilityBases.PreliminaryActual),
            costable.Count(c => c.ProfitabilityView.MarginCategory == MarginCategories.Unavailable),
            costable.Count(c => c.ProfitabilityView.MarginCategory == MarginCategories.Negative),
            costable.Count(c => c.ProfitabilityView.MarginCategory == MarginCategories.BelowTarget),
            CostingMath.Round4(invoiced.Where(v => v.HasValue).Sum(v => v!.Value)),
            CostingMath.Round4(paid.Where(v => v.HasValue).Sum(v => v!.Value)),
            CostingMath.Round4(outstanding.Where(v => v.HasValue).Sum(v => v!.Value)),
            CostingMath.Round4(costable.Sum(ReworkOf)), definitions, clock.UtcNow));
    }

    public async Task<Result<ProfitabilityReportView<ClinicProfitabilityRowView>>> GetClinicProfitabilityAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (IsClinicPortal(ctx) || !ctx.Has("costing.profitability.read") || !ctx.Has("costing.read"))
            return Result<ProfitabilityReportView<ClinicProfitabilityRowView>>.Fail(Errors.Forbidden());
        var (data, jobs) = await LoadVisibleJobsAsync(ctx, false, ct);
        var rows = new List<ClinicProfitabilityRowView>();
        foreach (var group in jobs.Where(c => c.Fact.Status is not ("Rejected" or "Cancelled")).GroupBy(c => c.Fact.ClinicId))
        {
            var list = group.ToList();
            var available = list.Where(c => c.ProfitabilityView.Basis != ProfitabilityBases.Unavailable).ToList();
            var revenue = CostingMath.Round4(available.Sum(c => c.ProfitabilityView.RevenueAmount ?? 0m));
            var cost = CostingMath.Round4(available.Sum(c => c.ProfitabilityView.ComparableCost ?? 0m));
            var profit = available.Count > 0 ? CostingMath.Round4(revenue - cost) : (decimal?)null;
            var margin = revenue > 0m && profit.HasValue ? CostingMath.RoundPercent(profit.Value / revenue * 100m) : (decimal?)null;
            rows.Add(new ClinicProfitabilityRowView(
                group.Key, group.First().Fact.ClinicName, list.Count,
                list.Count(c => c.CostingStatus == CostingJobStatuses.Finalized), revenue, cost, profit, margin,
                CostingMath.Round4(list.Sum(ReworkOf)),
                CostingMath.Round4(available.Sum(c => c.ProfitabilityView.PaidAmount ?? 0m)),
                CostingMath.Round4(available.Sum(c => c.ProfitabilityView.OutstandingAmount ?? 0m)),
                available.Count > 0 ? CostingMath.Round4(revenue / available.Count) : null,
                MarginCategoryFor(available.Count > 0 ? revenue : null, profit, margin, data.Settings),
                list.Count(c => c.ProfitabilityView.MarginCategory == MarginCategories.Unavailable)));
        }
        var definitions = new List<string>
        {
            $"Clinic profitability groups cases by clinic for authorized internal users only; clinic portal users cannot access it. Revenue basis: {data.Settings.RevenueBasis}.",
            "Totals include only jobs where both revenue basis and complete comparable cost are available; unavailable cases are counted separately.",
            "Average order value = applicable revenue / jobs with available revenue basis (not invoice count).",
            "Paid and outstanding amounts are cash collection facts shown separately and are not substituted for revenue or profit.",
            "Rework cost includes converted verified/finalized rework entries."
        };
        return Result<ProfitabilityReportView<ClinicProfitabilityRowView>>.Ok(new ProfitabilityReportView<ClinicProfitabilityRowView>(
            data.Settings.ReportingCurrency, data.Settings.RevenueBasis, data.Settings.TargetGrossMarginPercent,
            rows.OrderByDescending(r => r.Revenue).ToList(), definitions, clock.UtcNow));
    }

    public async Task<Result<ProfitabilityReportView<ProductProfitabilityRowView>>> GetProductProfitabilityAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (IsClinicPortal(ctx) || !ctx.Has("costing.profitability.read") || !ctx.Has("costing.read"))
            return Result<ProfitabilityReportView<ProductProfitabilityRowView>>.Fail(Errors.Forbidden());
        var (data, jobs) = await LoadVisibleJobsAsync(ctx, false, ct);
        var rows = new List<ProductProfitabilityRowView>();
        foreach (var group in jobs.Where(c => c.Fact.Status is not ("Rejected" or "Cancelled")).GroupBy(c =>
        {
            var line = PrimaryLine(c.Fact);
            return (Code: line?.ItemCode ?? "UNASSIGNED", Name: line?.ItemName ?? "Unassigned", Category: line?.Category ?? "Unassigned");
        }))
        {
            var list = group.ToList();
            var available = list.Where(c => c.ProfitabilityView.Basis != ProfitabilityBases.Unavailable).ToList();
            var revenue = CostingMath.Round4(available.Sum(c => c.ProfitabilityView.RevenueAmount ?? 0m));
            var cost = CostingMath.Round4(available.Sum(c => c.ProfitabilityView.ComparableCost ?? 0m));
            var profit = available.Count > 0 ? CostingMath.Round4(revenue - cost) : (decimal?)null;
            var margin = revenue > 0m && profit.HasValue ? CostingMath.RoundPercent(profit.Value / revenue * 100m) : (decimal?)null;
            var estimated = CostingMath.Round4(list.Where(c => c.ApprovedEstimateVersion is not null
                && string.Equals(c.ApprovedEstimateVersion.CostingCurrency, data.Settings.ReportingCurrency, StringComparison.OrdinalIgnoreCase))
                .Sum(c => c.ApprovedEstimateVersion!.TotalCost));
            var actualAll = CostingMath.Round4(list.Sum(c => c.ActiveFinalization?.Status == FinalizationStatuses.Finalized
                ? c.ActiveFinalization.TotalCost : c.VerifiedActualCost));
            var comparable = list.Where(c => c.ApprovedEstimateVersion is not null && (c.ActiveFinalization?.Status == FinalizationStatuses.Finalized || c.VerifiedActualCost > 0)).ToList();
            var estComparable = comparable.Sum(c => c.ApprovedEstimateVersion!.TotalCost);
            var actualComparable = comparable.Sum(c => c.ActiveFinalization?.Status == FinalizationStatuses.Finalized ? c.ActiveFinalization.TotalCost : c.VerifiedActualCost);
            decimal? variancePct = estComparable > 0m ? CostingMath.RoundPercent((actualComparable - estComparable) / estComparable * 100m) : null;
            rows.Add(new ProductProfitabilityRowView(
                group.Key.Code, group.Key.Name, group.Key.Category, list.Count,
                list.Sum(c => PrimaryLine(c.Fact)?.Quantity ?? 0), revenue, cost, profit, margin,
                estimated, actualAll, variancePct, CostingMath.Round4(list.Sum(ReworkOf)),
                MarginCategoryFor(available.Count > 0 ? revenue : null, profit, margin, data.Settings),
                list.Count(c => c.ProfitabilityView.MarginCategory == MarginCategories.Unavailable)));
        }
        var definitions = new List<string>
        {
            $"Each case is counted once under its primary active restoration/product line so case-level cost and revenue are never double-counted across products. Revenue basis: {data.Settings.RevenueBasis}.",
            "Revenue, comparable cost and margin include only cases with available revenue and complete cost; unavailable cases are counted separately.",
            "Actual cost uses finalized snapshot cost for finalized jobs and verified actual cost to date for preliminary jobs; estimate totals include approved versions only.",
            "Cost variance % is computed only across cases having both an approved estimate and actual cost; zero estimate yields no percentage."
        };
        return Result<ProfitabilityReportView<ProductProfitabilityRowView>>.Ok(new ProfitabilityReportView<ProductProfitabilityRowView>(
            data.Settings.ReportingCurrency, data.Settings.RevenueBasis, data.Settings.TargetGrossMarginPercent,
            rows.OrderByDescending(r => r.Revenue).ThenBy(r => r.ProductCode, StringComparer.Ordinal).ToList(), definitions, clock.UtcNow));
    }

    public async Task<Result<ProfitabilityReportView<WorkcenterProfitabilityRowView>>> GetWorkcenterProfitabilityAsync(
        MembershipContext ctx, CancellationToken ct = default)
    {
        if (IsClinicPortal(ctx) || !ctx.Has("costing.profitability.read") || !ctx.Has("costing.read"))
            return Result<ProfitabilityReportView<WorkcenterProfitabilityRowView>>.Fail(Errors.Forbidden());
        var (data, jobs) = await LoadVisibleJobsAsync(ctx, false, ct);
        var visibleCaseIds = jobs.Select(j => j.Fact.CaseId).ToHashSet();
        var entries = data.Entries.Where(e => e.WorkcenterId.HasValue
            && e.EntryState is CostEntryStates.Verified or CostEntryStates.Finalized
            && e.ReversalOfEntryId is null && e.ConvertedAmount.HasValue && e.CaseId.HasValue && visibleCaseIds.Contains(e.CaseId.Value)).ToList();
        var workcenterIds = entries.Select(e => e.WorkcenterId!.Value).Distinct().ToList();
        var workcenters = await reader.GetWorkcenterNamesAsync(ctx.OrgId, workcenterIds, ct);
        var labor = data.Labor.Where(l => l.Status == LaborEntryStatuses.Approved && l.WorkcenterId.HasValue && visibleCaseIds.Contains(l.CaseId)).ToList();
        var usages = data.Usages.Where(u => u.Status == EquipmentUsageStatuses.Approved && u.WorkcenterId.HasValue && visibleCaseIds.Contains(u.CaseId)).ToList();
        var rows = new List<WorkcenterProfitabilityRowView>();
        foreach (var group in entries.GroupBy(e => e.WorkcenterId!.Value))
        {
            var list = group.ToList();
            var laborCost = CostingMath.Round4(list.Where(e => e.SourceModule == CostSourceModules.Labor).Sum(e => e.ConvertedAmount ?? 0m));
            var equipmentCost = CostingMath.Round4(list.Where(e => e.SourceModule == CostSourceModules.Equipment).Sum(e => e.ConvertedAmount ?? 0m));
            var material = CostingMath.Round4(list.Where(e => e.SourceModule is not (CostSourceModules.Labor or CostSourceModules.Equipment)).Sum(e => e.ConvertedAmount ?? 0m));
            decimal? laborHours = CostingMath.Round6(labor.Where(l => l.WorkcenterId == group.Key).Sum(l => l.DurationMinutes) / 60m);
            decimal? machineHours = CostingMath.Round6(usages.Where(u => u.WorkcenterId == group.Key).Sum(u => u.SetupMinutes + u.RuntimeMinutes) / 60m);
            rows.Add(new WorkcenterProfitabilityRowView(
                group.Key, workcenters.TryGetValue(group.Key, out var n) ? n : group.Key.ToString("N")[..8],
                list.Where(e => e.CaseId.HasValue).Select(e => e.CaseId!.Value).Distinct().Count(), list.Count,
                laborCost, equipmentCost, material,
                CostingMath.Round4(list.Where(e => e.Classification == CostClassifications.Direct).Sum(e => e.ConvertedAmount ?? 0m)),
                laborHours, machineHours,
                CostingMath.Round4(list.Where(e => e.IsRework || e.CostKind == CostCategoryKinds.Rework).Sum(e => e.ConvertedAmount ?? 0m)),
                list.Where(e => e.ProductionOperationId.HasValue).Select(e => e.ProductionOperationId!.Value).Distinct().Count(),
                "Grouped by explicit workcenter references on costing/labor/equipment records; records without workcenter are excluded. Totals alone do not prove inefficiency."));
        }
        var ordered = rows.OrderByDescending(r => r.DirectCost).ToList();
        var definitions = new List<string>
        {
            "Workcenter figures aggregate converted verified/finalized non-reversed cost entries that carry an explicit workcenter reference; unbounded/unreferenced costs are excluded and not allocated arbitrarily.",
            "Labor hours come from approved labor entries with a workcenter; machine hours come from approved direct equipment usage entries with a workcenter (shared batch allocations are included in job cost entries but not re-estimated into machine hours here).",
            "Operations recorded = distinct production operation references on cost entries; absence of a reference is shown as zero rather than inferred.",
            "Higher total cost does not by itself mean inefficiency: compare product mix, complexity, output volume and resource use before drawing conclusions."
        };
        return Result<ProfitabilityReportView<WorkcenterProfitabilityRowView>>.Ok(new ProfitabilityReportView<WorkcenterProfitabilityRowView>(
            data.Settings.ReportingCurrency, data.Settings.RevenueBasis, data.Settings.TargetGrossMarginPercent,
            ordered, definitions, clock.UtcNow));
    }

    public async Task<Result<VarianceAnalyticsView>> GetVarianceAnalyticsAsync(MembershipContext ctx, CancellationToken ct = default)
    {
        if (IsClinicPortal(ctx) || !ctx.Has("costing.analytics") || !ctx.Has("costing.read")) return Result<VarianceAnalyticsView>.Fail(Errors.Forbidden());
        var (data, jobs) = await LoadVisibleJobsAsync(ctx, true, ct);
        var costable = jobs.Where(c => c.Fact.Status is not ("Rejected" or "Cancelled")).ToList();
        var withBoth = costable.Where(c => c.ApprovedEstimateVersion is not null && (c.ActiveFinalization?.Status == FinalizationStatuses.Finalized || c.VerifiedActualCost > 0)).ToList();
        var totalEst = CostingMath.Round4(withBoth.Sum(c => c.ApprovedEstimateVersion!.TotalCost));
        var totalAct = CostingMath.Round4(withBoth.Sum(c => c.ActiveFinalization?.Status == FinalizationStatuses.Finalized ? c.ActiveFinalization.TotalCost : c.VerifiedActualCost));
        var totalVar = CostingMath.Round4(totalAct - totalEst);
        decimal? totalPct = totalEst > 0m ? CostingMath.RoundPercent(totalVar / totalEst * 100m) : null;
        var byOutcome = costable.GroupBy(c => c.Variance.Outcome).ToDictionary(g => g.Key, g => g.Count());
        var categories = new Dictionary<string, CategoryVarianceRowView>(StringComparer.OrdinalIgnoreCase);
        var estimateCategory = withBoth.SelectMany(c => c.EstimateByCategory).GroupBy(kv => kv.Key)
            .ToDictionary(g => g.Key, g => CostingMath.Round4(g.Sum(x => x.Value)), StringComparer.OrdinalIgnoreCase);
        var actualCategory = withBoth.SelectMany(c => c.ActualByCategory).GroupBy(kv => kv.Key)
            .ToDictionary(g => g.Key, g => CostingMath.Round4(g.Sum(x => x.Value)), StringComparer.OrdinalIgnoreCase);
        var names = data.Categories.GroupBy(c => c.Code, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First().Name, StringComparer.OrdinalIgnoreCase);
        foreach (var key in estimateCategory.Keys.Union(actualCategory.Keys).OrderBy(k => k, StringComparer.Ordinal))
        {
            estimateCategory.TryGetValue(key, out var e); actualCategory.TryGetValue(key, out var a);
            var v = CostingMath.Round4(a - e);
            decimal? pct = e > 0m ? CostingMath.RoundPercent(v / e * 100m) : null;
            categories[key] = new CategoryVarianceRowView(key, names.TryGetValue(key, out var n) ? n : key, e, a, v, pct);
        }
        var rows = costable.Select(c => new VarianceJobRowView(
            c.Fact.CaseId, c.Fact.CaseNumber, c.Variance.Outcome, c.ApprovedEstimateVersion?.TotalCost,
            c.ActiveFinalization?.Status == FinalizationStatuses.Finalized ? c.ActiveFinalization.TotalCost : (c.VerifiedActualCost > 0 ? c.VerifiedActualCost : null),
            c.Variance.AbsoluteVariance, c.Variance.PercentageVariance, data.Settings.ReportingCurrency, c.VarianceDrivers)).ToList();
        var worst = rows.Where(r => r.PercentageVariance is > 0m).OrderByDescending(r => r.PercentageVariance).Take(10).ToList();
        var definitions = new List<string>
        {
            "Variance compares the approved estimate version total with the finalized snapshot total (finalized jobs) or verified actual cost (unfinalized jobs), in the same reporting currency.",
            "Totals use jobs that have both an approved estimate and actual cost; jobs missing either are classified as MissingEstimate or MissingActualData and excluded from aggregate variance.",
            "Category drivers compare estimate components and verified actual entries grouped by cost category; they report recorded differences only and do not infer causality.",
            "Zero estimate yields absolute variance only; percentage variance is null. Provisional/unconverted actual costs classify variance as Provisional."
        };
        return Result<VarianceAnalyticsView>.Ok(new VarianceAnalyticsView(
            data.Settings.ReportingCurrency, totalEst, totalAct, totalVar, totalPct, byOutcome,
            categories.Values.OrderByDescending(c => Math.Abs(c.Variance)).ToList(), worst, definitions, clock.UtcNow));
    }

    public async Task<Result<CostTrendsView>> GetCostTrendsAsync(MembershipContext ctx, CancellationToken ct = default)
    {
        if (IsClinicPortal(ctx) || !ctx.Has("costing.analytics") || !ctx.Has("costing.read")) return Result<CostTrendsView>.Fail(Errors.Forbidden());
        var (data, jobs) = await LoadVisibleJobsAsync(ctx, false, ct);
        var points = new List<CostTrendPointView>();
        foreach (var group in jobs.Where(c => c.Fact.Status is not ("Rejected" or "Cancelled")).GroupBy(c =>
        {
            var latestEntry = c.CaseEntries.Count > 0 ? c.CaseEntries.Max(e => e.RecordedAtUtc) : c.Fact.CreatedAtUtc;
            var dt = c.ActiveFinalization?.DecidedAtUtc ?? latestEntry;
            return dt.ToString("yyyy-MM");
        }))
        {
            var list = group.ToList();
            var available = list.Where(c => c.ProfitabilityView.Basis != ProfitabilityBases.Unavailable).ToList();
            var rev = CostingMath.Round4(available.Sum(c => c.ProfitabilityView.RevenueAmount ?? 0m));
            var gross = CostingMath.Round4(available.Sum(c => c.ProfitabilityView.GrossProfit ?? 0m));
            points.Add(new CostTrendPointView(group.Key, list.Count,
                CostingMath.Round4(list.Where(c => c.ApprovedEstimateVersion is not null
                    && string.Equals(c.ApprovedEstimateVersion.CostingCurrency, data.Settings.ReportingCurrency, StringComparison.OrdinalIgnoreCase))
                    .Sum(c => c.ApprovedEstimateVersion!.TotalCost)),
                CostingMath.Round4(list.Sum(c => c.ActiveFinalization?.Status == FinalizationStatuses.Finalized ? c.ActiveFinalization.TotalCost : c.VerifiedActualCost)),
                CostingMath.Round4(list.Where(c => c.ActiveFinalization?.Status == FinalizationStatuses.Finalized).Sum(c => c.ActiveFinalization!.TotalCost)),
                rev, rev > 0m && available.Count > 0 ? CostingMath.RoundPercent(gross / rev * 100m) : null,
                CostingMath.Round4(list.Sum(ReworkOf))));
        }
        var definitions = new List<string>
        {
            "Each job appears once in the month of its latest finalization decision, or latest cost entry activity, or estimate/case creation when no cost activity exists.",
            "Periods are UTC calendar months; amounts are reporting-currency converted and are not comparable across a reporting-currency change (reporting currency is locked once entries exist).",
            "Estimated cost includes approved estimate versions only; actual cost uses finalized snapshot totals for finalized jobs and verified actual cost for unfinalized jobs.",
            "Gross margin trend includes only jobs with available revenue basis and complete cost; rework cost shows converted rework entries."
        };
        return Result<CostTrendsView>.Ok(new CostTrendsView(
            data.Settings.ReportingCurrency, data.Settings.RevenueBasis,
            points.OrderBy(p => p.Period, StringComparer.Ordinal).ToList(), definitions, clock.UtcNow));
    }

    public async Task<Result<ReworkCostAnalyticsView>> GetReworkCostAnalyticsAsync(MembershipContext ctx, CancellationToken ct = default)
    {
        if (IsClinicPortal(ctx) || !ctx.Has("costing.analytics") || !ctx.Has("costing.read")) return Result<ReworkCostAnalyticsView>.Fail(Errors.Forbidden());
        var (data, jobs) = await LoadVisibleJobsAsync(ctx, false, ct);
        var visibleCases = jobs.Select(j => j.Fact.CaseId).ToHashSet();
        var caseNumbers = jobs.ToDictionary(j => j.Fact.CaseId, j => j.Fact.CaseNumber);
        var rows = data.Entries.Where(e => e.EntryState is CostEntryStates.Verified or CostEntryStates.Finalized
                && e.ReversalOfEntryId is null && e.ConvertedAmount.HasValue
                && (e.IsRework || e.CostKind is CostCategoryKinds.Rework or CostCategoryKinds.Scrap)
                && (!e.CaseId.HasValue || visibleCases.Contains(e.CaseId.Value)))
            .OrderByDescending(e => e.RecordedAtUtc)
            .Select(e => new ReworkCostRowView(
                e.CaseId, e.CaseId.HasValue && caseNumbers.TryGetValue(e.CaseId.Value, out var cn) ? cn : null,
                e.RelatedNonconformanceId, e.RelatedCapaActionId, e.SourceModule, e.CategoryCode,
                e.Description, e.ConvertedAmount ?? 0m, data.Settings.ReportingCurrency,
                e.CostKind == CostCategoryKinds.Scrap, e.RecordedAtUtc)).ToList();
        var reworkEntries = data.Entries.Where(e => e.EntryState is CostEntryStates.Verified or CostEntryStates.Finalized
            && e.ReversalOfEntryId is null && e.ConvertedAmount.HasValue
            && (e.IsRework || e.CostKind == CostCategoryKinds.Rework)
            && (!e.CaseId.HasValue || visibleCases.Contains(e.CaseId.Value))).ToList();
        var scrapEntries = data.Entries.Where(e => e.EntryState is CostEntryStates.Verified or CostEntryStates.Finalized
            && e.ReversalOfEntryId is null && e.ConvertedAmount.HasValue && e.CostKind == CostCategoryKinds.Scrap
            && (!e.CaseId.HasValue || visibleCases.Contains(e.CaseId.Value))).ToList();
        var totalRework = CostingMath.Round4(reworkEntries.Sum(e => e.ConvertedAmount ?? 0m));
        var totalScrap = CostingMath.Round4(scrapEntries.Sum(e => e.ConvertedAmount ?? 0m));
        var totalVerified = CostingMath.Round4(jobs.Sum(j => j.VerifiedActualCost));
        decimal? share = totalVerified > 0m ? CostingMath.RoundPercent(totalRework / totalVerified * 100m) : null;
        var byCategory = rows.GroupBy(r => r.CategoryCode).ToDictionary(g => g.Key, g => CostingMath.Round4(g.Sum(r => r.Amount)), StringComparer.OrdinalIgnoreCase);
        var definitions = new List<string>
        {
            "Rework cost includes converted verified/finalized non-reversed entries marked rework or assigned a Rework category; scrap cost includes Scrap-category entries and is reported separately to avoid double counting.",
            "Only recorded additional material/labor/equipment/external costs are included; a failed inspection alone is not converted into a fabricated financial loss.",
            "Links to nonconformance, CAPA action, source module and category are preserved for traceability.",
            "Share % = rework cost / total verified actual cost across visible jobs (excluding scrap); unavailable conversion is excluded and counted in data issues."
        };
        return Result<ReworkCostAnalyticsView>.Ok(new ReworkCostAnalyticsView(
            data.Settings.ReportingCurrency, totalRework, totalScrap, totalVerified, share, rows, byCategory, definitions, clock.UtcNow));
    }

    public async Task<Result<EstimationAccuracyView>> GetEstimationAccuracyAsync(MembershipContext ctx, CancellationToken ct = default)
    {
        if (IsClinicPortal(ctx) || !ctx.Has("costing.analytics") || !ctx.Has("costing.read")) return Result<EstimationAccuracyView>.Fail(Errors.Forbidden());
        var (data, jobs) = await LoadVisibleJobsAsync(ctx, false, ct);
        var costable = jobs.Where(c => c.Fact.Status is not ("Rejected" or "Cancelled")).ToList();
        var withEstimate = costable.Count(c => c.ApprovedEstimateVersion is not null);
        var withActual = costable.Count(c => c.ActiveFinalization?.Status == FinalizationStatuses.Finalized || c.VerifiedActualCost > 0);
        var comparable = costable.Where(c => c.ApprovedEstimateVersion is not null
            && (c.ActiveFinalization?.Status == FinalizationStatuses.Finalized || (c.VerifiedActualCost > 0 && !c.HasProvisionalCosts && !c.HasUnconvertedCosts))
            && c.Variance.PercentageVariance.HasValue).ToList();
        decimal? avgVariance = comparable.Count > 0 ? CostingMath.RoundPercent(comparable.Average(c => c.Variance.PercentageVariance!.Value)) : null;
        decimal? avgAbs = comparable.Count > 0 ? CostingMath.RoundPercent(comparable.Average(c => Math.Abs(c.Variance.PercentageVariance!.Value))) : null;
        var within = comparable.Count(c => Math.Abs(c.Variance.PercentageVariance!.Value) <= data.Settings.VarianceTolerancePercent);
        var byProduct = comparable.GroupBy(c =>
        {
            var line = PrimaryLine(c.Fact);
            return (Code: line?.ItemCode ?? "UNASSIGNED", Name: line?.ItemName ?? "Unassigned");
        }).Select(g => new EstimationAccuracyRowView(g.Key.Code, g.Key.Name, g.Count(),
            CostingMath.RoundPercent(g.Average(c => c.Variance.PercentageVariance!.Value)),
            CostingMath.RoundPercent(g.Average(c => Math.Abs(c.Variance.PercentageVariance!.Value))),
            g.Count(c => Math.Abs(c.Variance.PercentageVariance!.Value) <= data.Settings.VarianceTolerancePercent))).ToList();
        var definitions = new List<string>
        {
            "Estimate accuracy compares the latest approved estimate version total with finalized snapshot cost or verified actual cost using the same reporting currency.",
            "Comparable jobs require an approved estimate, available actual cost, no provisional/unconverted actual costs, and a positive estimate baseline; zero estimates are excluded from percentage averages.",
            $"Tolerance = configured variance tolerance {data.Settings.VarianceTolerancePercent:0.####}% (absolute percentage difference).",
            "Average variance is the arithmetic mean of job percentage variances (not weighted); product rows group each case under its primary product line."
        };
        return Result<EstimationAccuracyView>.Ok(new EstimationAccuracyView(
            withEstimate, withActual, comparable.Count, avgVariance, avgAbs, data.Settings.VarianceTolerancePercent,
            within, comparable.Count - within, byProduct, definitions, clock.UtcNow));
    }

    public async Task<Result<PricingIntelligenceView>> GetPricingIntelligenceAsync(MembershipContext ctx, CancellationToken ct = default)
    {
        if (IsClinicPortal(ctx) || !ctx.Has("costing.profitability.read") || !ctx.Has("costing.read"))
            return Result<PricingIntelligenceView>.Fail(Errors.Forbidden());
        var (data, jobs) = await LoadVisibleJobsAsync(ctx, false, ct);
        var reporting = data.Settings.ReportingCurrency;
        var target = data.Settings.TargetGrossMarginPercent;
        var rows = new List<PricingIntelligenceRowView>();
        foreach (var group in jobs.Where(c => c.Fact.Status is not ("Rejected" or "Cancelled")).GroupBy(c =>
        {
            var line = PrimaryLine(c.Fact);
            return (Code: line?.ItemCode ?? "UNASSIGNED", Name: line?.ItemName ?? "Unassigned", Category: line?.Category ?? "Unassigned");
        }))
        {
            var list = group.ToList();
            var approved = list.Where(c => c.ApprovedEstimateVersion is not null
                && string.Equals(c.ApprovedEstimateVersion.CostingCurrency, reporting, StringComparison.OrdinalIgnoreCase)).ToList();
            var avgEstimate = approved.Count > 0 ? CostingMath.Round4(approved.Average(c => c.ApprovedEstimateVersion!.TotalCost)) : (decimal?)null;
            var actualJobs = list.Where(c => c.ActiveFinalization?.Status == FinalizationStatuses.Finalized || c.VerifiedActualCost > 0).ToList();
            var avgActual = actualJobs.Count > 0 ? CostingMath.Round4(actualJobs.Average(c => c.ActiveFinalization?.Status == FinalizationStatuses.Finalized ? c.ActiveFinalization.TotalCost : c.VerifiedActualCost)) : (decimal?)null;
            decimal? variation = avgEstimate is > 0m && avgActual.HasValue ? CostingMath.RoundPercent((avgActual.Value - avgEstimate.Value) / avgEstimate.Value * 100m) : null;
            var priceCandidates = list.Select(c => PrimaryLine(c.Fact)).Where(l => l is not null && l.SnapshotUnitPrice.HasValue
                && string.Equals(l.SnapshotCurrency, reporting, StringComparison.OrdinalIgnoreCase)).Select(l => l!.SnapshotUnitPrice!.Value).ToList();
            decimal? currentPrice = priceCandidates.Count > 0 ? CostingMath.Round4(priceCandidates.Average()) : null;
            decimal? marginAtPrice = currentPrice is > 0m && avgEstimate.HasValue
                ? CostingMath.RoundPercent((currentPrice.Value - avgEstimate.Value) / currentPrice.Value * 100m) : null;
            var allEstimatesComplete = approved.Count > 0 && approved.All(c => c.ApprovedEstimateVersion!.Completeness is EstimateCompleteness.Complete or EstimateCompleteness.EstimatedWithAssumptions);
            decimal? indicativePrice = allEstimatesComplete && avgEstimate.HasValue && target < 100m
                ? CostingMath.Round4(avgEstimate.Value / (1m - target / 100m)) : null;
            var historicalMargins = list.Where(c => c.ProfitabilityView.Basis != ProfitabilityBases.Unavailable && c.ProfitabilityView.GrossMarginPercent.HasValue)
                .Select(c => c.ProfitabilityView.GrossMarginPercent!.Value).ToList();
            decimal? actualHistoricalMargin = historicalMargins.Count > 0 ? CostingMath.RoundPercent(historicalMargins.Average()) : null;
            var alerts = new List<string>();
            if (currentPrice is > 0m && avgEstimate.HasValue && currentPrice < avgEstimate) alerts.Add("price_below_estimated_cost");
            if (marginAtPrice.HasValue && marginAtPrice < target) alerts.Add("margin_below_target");
            if (variation.HasValue && Math.Abs(variation.Value) > data.Settings.VarianceTolerancePercent) alerts.Add("high_cost_variance");
            if (approved.Count > 0 && approved.Any(c => c.ApprovedEstimateVersion!.Completeness is EstimateCompleteness.PartiallyEstimated or EstimateCompleteness.NotCalculable)) alerts.Add("missing_cost_components");
            if (approved.Count == 0) alerts.Add("missing_cost_components");
            if (avgActual is null) alerts.Add("no_actual_cost_history");
            if (currentPrice is null) alerts.Add("missing_selling_price");
            if (list.Count(c => c.Variance.Outcome == CostVarianceOutcomes.OverEstimate) >= 2) alerts.Add("repeated_cost_overruns");
            rows.Add(new PricingIntelligenceRowView(
                group.Key.Code, group.Key.Name, group.Key.Category, approved.Count, avgEstimate, avgActual,
                variation, currentPrice, reporting, marginAtPrice, indicativePrice, actualHistoricalMargin, alerts));
        }
        var definitions = new List<string>
        {
            $"Estimates and actuals are averaged per product (each case counted once under its primary product) in reporting currency {reporting}; revenue basis for historical margin: {data.Settings.RevenueBasis}.",
            "Average actual cost uses finalized snapshot cost or verified actual cost to date; average estimated cost uses approved estimate versions only.",
            "Current selling price = average accepted unit-price snapshot of primary case lines in reporting currency; it is an observed operational price, not a maintained price list, and missing/foreign-currency snapshots are excluded.",
            $"Indicative selling price at target gross margin ({target:0.####}%) = average estimated total cost / (1 − target margin). It is an indicative projection using estimates, never an automatic price update, and is omitted when target margin ≥ 100% or estimate basis is incomplete.",
            "Alerts are explainable codes derived from recorded values: below-estimated-cost price, below-target projected margin, high cost variance, missing/incomplete cost components, missing actual history, missing selling price, or repeated recorded overruns."
        };
        return Result<PricingIntelligenceView>.Ok(new PricingIntelligenceView(
            reporting, data.Settings.RevenueBasis, target,
            rows.OrderByDescending(r => r.AverageEstimatedCost ?? -1m).ThenBy(r => r.ProductCode, StringComparer.Ordinal).ToList(),
            definitions, clock.UtcNow));
    }

    public async Task<Result<string>> ExportJobsCsvAsync(
        MembershipContext ctx, string? query, Guid? clinicId, string? productCategory,
        string? productionStatus, string? costingStatus, string? varianceOutcome, string? marginCategory,
        DateOnly? createdFrom, DateOnly? createdTo, string? currency, CancellationToken ct = default)
    {
        if (IsClinicPortal(ctx) || !ctx.Has("costing.export") || !ctx.Has("costing.read"))
            return Result<string>.Fail(Errors.Forbidden());
        var (data, jobs) = await LoadVisibleJobsAsync(ctx, false, ct);
        var canProfit = ctx.Has("costing.profitability.read");
        IEnumerable<JobComputation> filtered = jobs;
        if (!string.IsNullOrWhiteSpace(query))
        {
            var needle = query.Trim();
            filtered = filtered.Where(c =>
            {
                var p = PrimaryLine(c.Fact);
                return c.Fact.CaseNumber.Contains(needle, StringComparison.OrdinalIgnoreCase)
                    || c.Fact.ClinicName.Contains(needle, StringComparison.OrdinalIgnoreCase)
                    || (p?.ItemName?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false);
            });
        }
        if (clinicId.HasValue) filtered = filtered.Where(c => c.Fact.ClinicId == clinicId.Value);
        if (!string.IsNullOrWhiteSpace(productCategory)) filtered = filtered.Where(c => string.Equals(PrimaryLine(c.Fact)?.Category, productCategory.Trim(), StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(productionStatus)) filtered = filtered.Where(c => string.Equals(c.Fact.Status, productionStatus.Trim(), StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(costingStatus)) filtered = filtered.Where(c => string.Equals(c.CostingStatus, costingStatus.Trim(), StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(varianceOutcome)) filtered = filtered.Where(c => string.Equals(c.Variance.Outcome, varianceOutcome.Trim(), StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(marginCategory)) filtered = canProfit ? filtered.Where(c => string.Equals(c.Profitability.MarginCategory, marginCategory.Trim(), StringComparison.OrdinalIgnoreCase)) : [];
        if (createdFrom.HasValue) filtered = filtered.Where(c => DateOnly.FromDateTime(c.Fact.CreatedAtUtc.UtcDateTime) >= createdFrom.Value);
        if (createdTo.HasValue) filtered = filtered.Where(c => DateOnly.FromDateTime(c.Fact.CreatedAtUtc.UtcDateTime) <= createdTo.Value);
        if (!string.IsNullOrWhiteSpace(currency)) filtered = filtered.Where(c => string.Equals(c.Data.Settings.ReportingCurrency, currency.Trim(), StringComparison.OrdinalIgnoreCase));
        var sb = new System.Text.StringBuilder();
        string Q(string? s) => $"\"{(s ?? string.Empty).Replace("\"", "\"\"")}\"";
        sb.AppendLine(string.Join(",", new[] { "CaseNumber", "Clinic", "Product", "ProductCategory", "CaseStatus", "CostingStatus", "Currency", "EstimatedCost", "VerifiedActualCost", "FinalizedCost", "VarianceAmount", "VariancePercent", "VarianceOutcome", "RevenueBasis", "RevenueAmount", "PaidAmount", "OutstandingAmount", "GrossProfit", "GrossMarginPercent", "MarginCategory", "Provisional", "OpenIssues" }));
        foreach (var c in filtered.OrderBy(c => c.Fact.CaseNumber, StringComparer.Ordinal))
        {
            var p = PrimaryLine(c.Fact);
            var item = ToListItem(c, canProfit);
            sb.AppendLine(string.Join(",", new[]
            {
                Q(c.Fact.CaseNumber), Q(c.Fact.ClinicName), Q(p?.ItemName ?? "Unassigned"), Q(p?.Category ?? ""),
                Q(c.Fact.Status), Q(c.CostingStatus), Q(data.Settings.ReportingCurrency),
                item.EstimatedCost?.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture) ?? "",
                item.VerifiedActualCost.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture),
                item.FinalizedCost?.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture) ?? "",
                item.CostVarianceAmount?.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture) ?? "",
                item.CostVariancePercent?.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture) ?? "",
                Q(item.VarianceOutcome), Q(data.Settings.RevenueBasis),
                item.RevenueAmount?.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture) ?? "",
                item.PaidAmount?.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture) ?? "",
                item.OutstandingAmount?.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture) ?? "",
                item.GrossProfit?.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture) ?? "",
                item.GrossMarginPercent?.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture) ?? "",
                Q(item.MarginCategory), Q(item.Provisional ? "true" : "false"),
                item.OpenIssues.ToString(System.Globalization.CultureInfo.InvariantCulture)
            }));
        }
        return Result<string>.Ok(sb.ToString());
    }
}
