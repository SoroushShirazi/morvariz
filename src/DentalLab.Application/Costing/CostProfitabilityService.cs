// Module 09: job costing/profitability read model and reporting. Every metric
// is derived from persisted estimates, verified/finalized entries, approved
// exchange-rate snapshots and a disclosed revenue basis. Missing cost/revenue
// data yields an explicit unavailable/provisional state, never a guessed margin.

using DentalLab.Application.Audit;
using DentalLab.Application.Common;
using DentalLab.Application.Costing.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Notifications;
using DentalLab.Application.Outbox;
using DentalLab.Domain.Common;
using DentalLab.Domain.Costing;
using DentalLab.Domain.Organization;

namespace DentalLab.Application.Costing;

public sealed partial class CostProfitabilityService(
    ICostingStore store,
    ICostingSourceReader reader,
    IOrganizationStore orgs,
    CostingCatalogService catalog,
    CostEntryViewService entryViews,
    CostEstimateService estimateService,
    NotificationService notifications,
    IOutboxWriter outbox,
    IUnitOfWork uow,
    IClock clock)
{
    internal sealed class OrgCostingData
    {
        public required CostingSettings Settings { get; set; }
        public required IReadOnlyList<CostCategory> Categories { get; set; }
        public required List<CostingCaseFact> Cases { get; set; }
        public required List<CostEntry> Entries { get; set; }
        public required List<CostEstimate> Estimates { get; set; }
        public required List<CostEstimateVersion> EstimateVersions { get; set; }
        public required List<JobCostFinalization> Finalizations { get; set; }
        public required List<CostingInvoiceFact> Invoices { get; set; }
        public required List<CostAdjustment> Adjustments { get; set; }
        public required List<LaborEntry> Labor { get; set; }
        public required List<EquipmentUsageEntry> Usages { get; set; }
        public required List<SharedEquipmentBatch> Batches { get; set; }
        public required List<SharedEquipmentBatchAllocation> BatchAllocations { get; set; }
        public required List<OverheadAllocation> OverheadAllocations { get; set; }
        public required List<CostDataIssue> OpenIssues { get; set; }
        public required List<CostingMaterialConsumptionFact> MaterialFacts { get; set; }
    }

    internal sealed record RevenueSnapshot(
        bool Available, decimal? Amount, decimal? Invoiced, decimal? ApprovedSelling,
        decimal? Paid, decimal? Outstanding, decimal? Discounts, string? UnavailableReason,
        IReadOnlyList<string> Warnings);

    internal sealed class JobComputation
    {
        public required CostingCaseFact Fact { get; init; }
        public required OrgCostingData Data { get; init; }
        public CostEstimate? ApprovedEstimate { get; init; }
        public CostEstimateVersion? ApprovedEstimateVersion { get; init; }
        public CostEstimate? LatestEstimate { get; init; }
        public CostEstimateVersion? LatestEstimateVersion { get; init; }
        public required List<CostEntry> CaseEntries { get; init; }
        public required List<CostEntry> IncludedEntries { get; init; }
        public required List<CostEntry> ProvisionalEntries { get; init; }
        public required List<CostEntry> UnconvertedEntries { get; init; }
        public required List<CostEntry> ExcludedUnsyncedEntries { get; init; }
        public JobCostFinalization? ActiveFinalization { get; init; }
        public required List<JobCostFinalization> Finalizations { get; init; }
        public required RevenueSnapshot Revenue { get; init; }
        public required CostVarianceResult Variance { get; init; }
        public required List<string> VarianceDrivers { get; init; }
        public required ProfitabilityResult Profitability { get; init; }
        public required ProfitabilityView ProfitabilityView { get; init; }
        public required JobFinalizationReadinessView Readiness { get; init; }
        public required string CostingStatus { get; init; }
        public required string WipState { get; init; }
        public decimal VerifiedActualCost { get; init; }
        public decimal DirectCost { get; init; }
        public decimal IndirectCost { get; init; }
        public decimal ProvisionalAmount { get; init; }
        public int UnconvertedEntryCount { get; init; }
        public decimal? VariableCost { get; init; }
        public bool VariableClassificationComplete { get; init; }
        public required Dictionary<string, decimal> ComponentBreakdown { get; init; }
        public required Dictionary<string, decimal> EstimateByCategory { get; init; }
        public required Dictionary<string, decimal> ActualByCategory { get; init; }
        public required List<CostComponentBreakdownView> BreakdownViews { get; init; }
        public required List<CostDataIssue> CaseOpenIssues { get; init; }
        public required List<string> Warnings { get; init; }
        public bool HasUnresolvedCostData { get; init; }
        public bool HasProvisionalCosts { get; init; }
        public bool HasUnconvertedCosts { get; init; }
        public bool CostCompleteForProfitability { get; init; }
    }

    private static bool IsClinicPortal(MembershipContext ctx) => ctx.PortalClinicId.HasValue;

    internal async Task<OrgCostingData> LoadOrgDataAsync(MembershipContext ctx, CancellationToken ct)
    {
        var settings = await CostingSupport.EnsureFoundationAsync(store, uow, clock, ctx.OrgId, ctx.MembershipId, ct);
        var categories = await store.ListCategoriesAsync(ctx.OrgId, ct);
        var cases = await reader.ListCasesAsync(ctx.OrgId, null, null, null, null, null, null, ct);
        var entries = await store.ListCostEntriesAsync(ctx.OrgId, null, ct);
        var estimates = await store.ListEstimatesAsync(ctx.OrgId, null, ct);
        var versions = new List<CostEstimateVersion>();
        foreach (var estimate in estimates)
            versions.AddRange(await store.ListEstimateVersionsAsync(ctx.OrgId, estimate.EstimateId, ct));
        var finalizations = await store.ListFinalizationsAsync(ctx.OrgId, null, ct);
        var invoices = await reader.ListInvoicesAsync(ctx.OrgId, null, null, ct);
        var adjustments = await store.ListAdjustmentsAsync(ctx.OrgId, null, null, ct);
        var labor = await store.ListLaborEntriesAsync(ctx.OrgId, null, ct);
        var usages = await store.ListEquipmentUsageAsync(ctx.OrgId, null, ct);
        var batches = await store.ListSharedBatchesAsync(ctx.OrgId, ct);
        var batchAllocations = await store.ListSharedBatchAllocationsAsync(ctx.OrgId, null, ct);
        var overhead = await store.ListOverheadAllocationsAsync(ctx.OrgId, null, null, ct);
        var issues = await store.ListDataIssuesAsync(ctx.OrgId, CostIssueStatuses.Open, null, ct);
        var material = await reader.ListMaterialConsumptionAsync(ctx.OrgId, null, ct);
        return new OrgCostingData
        {
            Settings = settings, Categories = categories, Cases = cases, Entries = entries,
            Estimates = estimates, EstimateVersions = versions, Finalizations = finalizations,
            Invoices = invoices, Adjustments = adjustments, Labor = labor, Usages = usages,
            Batches = batches, BatchAllocations = batchAllocations, OverheadAllocations = overhead,
            OpenIssues = issues, MaterialFacts = material
        };
    }

    internal async Task<OrgCostingData> LoadCaseDataAsync(MembershipContext ctx, Guid caseId, CancellationToken ct)
    {
        var all = await LoadOrgDataAsync(ctx, ct);
        all.Cases = all.Cases.Where(c => c.CaseId == caseId).ToList();
        all.Entries = all.Entries.Where(e => e.CaseId == caseId).ToList();
        all.Estimates = all.Estimates.Where(e => e.CaseId == caseId).ToList();
        var estimateIds = all.Estimates.Select(e => e.EstimateId).ToHashSet();
        all.EstimateVersions = all.EstimateVersions.Where(v => estimateIds.Contains(v.EstimateId)).ToList();
        all.Finalizations = all.Finalizations.Where(f => f.CaseId == caseId).ToList();
        all.Invoices = all.Invoices.Where(i => i.CaseId == caseId).ToList();
        all.Adjustments = all.Adjustments.Where(a => a.CaseId == caseId).ToList();
        all.Labor = all.Labor.Where(l => l.CaseId == caseId).ToList();
        all.Usages = all.Usages.Where(u => u.CaseId == caseId).ToList();
        all.OverheadAllocations = all.OverheadAllocations.Where(o => o.CaseId == caseId).ToList();
        all.MaterialFacts = all.MaterialFacts.Where(m => m.CaseId == caseId).ToList();
        all.Batches = all.Batches.Where(b => all.BatchAllocations.Any(a => a.BatchId == b.BatchId && a.CaseId == caseId)).ToList();
        var batchIds = all.Batches.Select(b => b.BatchId).ToHashSet();
        all.BatchAllocations = all.BatchAllocations.Where(a => batchIds.Contains(a.BatchId)).ToList();
        return all;
    }

    private async Task<decimal?> ResolveRateToReportingAsync(
        Guid orgId, string fromCurrency, string toCurrency, DateOnly date, CancellationToken ct)
    {
        if (string.Equals(fromCurrency, toCurrency, StringComparison.OrdinalIgnoreCase)) return 1m;
        var fx = await store.FindEffectiveExchangeRateAsync(orgId, fromCurrency, toCurrency, date, ct);
        return fx?.Rate;
    }

    internal async Task<RevenueSnapshot> ComputeRevenueAsync(
        Guid orgId, CostingCaseFact fact, CostingSettings settings, IReadOnlyList<CostingInvoiceFact> invoices, CancellationToken ct)
    {
        var warnings = new List<string>();
        var reporting = settings.ReportingCurrency;
        var caseInvoices = invoices.Where(i => i.CaseId == fact.CaseId).ToList();
        var issued = caseInvoices.Where(i => i.Status is "Issued" or "PartiallyPaid" or "Paid").ToList();
        decimal invoiced = 0m, paid = 0m, discounts = 0m;
        var invoiceConversionOk = true;
        foreach (var inv in issued)
        {
            var date = DateOnly.FromDateTime((inv.IssuedAtUtc ?? inv.CreatedAtUtc).UtcDateTime);
            var rate = await ResolveRateToReportingAsync(orgId, inv.Currency, reporting, date, ct);
            if (rate is null) { invoiceConversionOk = false; warnings.Add($"Invoice {inv.InvoiceNumber} in {inv.Currency} has no approved exchange rate to {reporting}."); continue; }
            invoiced += CostingMath.Round4(inv.Total * rate.Value);
            paid += CostingMath.Round4(inv.PaidAmount * rate.Value);
            discounts += CostingMath.Round4(inv.DiscountAmount * rate.Value);
        }
        invoiced = CostingMath.Round4(invoiced); paid = CostingMath.Round4(paid); discounts = CostingMath.Round4(discounts);
        decimal? invoicedValue = invoiceConversionOk ? invoiced : null;
        decimal? paidValue = invoiceConversionOk ? paid : null;
        decimal? outstandingValue = invoiceConversionOk ? CostingMath.Round4(invoiced - paid) : null;

        var activeLines = fact.Lines.Where(l => l.Status == "Active").ToList();
        decimal approvedSelling = 0m;
        var sellingOk = activeLines.Count > 0;
        var acceptDate = DateOnly.FromDateTime((fact.AcceptedAtUtc ?? fact.CreatedAtUtc).UtcDateTime);
        if (activeLines.Count == 0)
            warnings.Add("No active case lines exist to value the ApprovedSellingPrice revenue basis.");
        foreach (var line in activeLines)
        {
            if (line.SnapshotUnitPrice is null || string.IsNullOrWhiteSpace(line.SnapshotCurrency))
            {
                sellingOk = false;
                warnings.Add("One or more active case lines lack an accepted selling-price snapshot.");
                continue;
            }
            var lineCurrency = CostingSupport.NormalizeCurrency(line.SnapshotCurrency);
            var rate = await ResolveRateToReportingAsync(orgId, lineCurrency, reporting, acceptDate, ct);
            if (rate is null)
            {
                sellingOk = false;
                warnings.Add($"Accepted price currency {lineCurrency} has no approved exchange rate to {reporting} on {acceptDate:yyyy-MM-dd}.");
                continue;
            }
            approvedSelling += CostingMath.Round4(line.SnapshotUnitPrice.Value * line.Quantity * rate.Value);
        }
        approvedSelling = CostingMath.Round4(approvedSelling);
        decimal? approvedSellingValue = sellingOk ? approvedSelling : null;

        bool available; decimal? amount; string? reason = null;
        if (settings.RevenueBasis == RevenueBases.IssuedInvoiceNet)
        {
            if (issued.Count == 0) { available = false; amount = null; reason = "No issued, partially paid or paid invoice exists for this case under the IssuedInvoiceNet revenue basis."; }
            else if (!invoiceConversionOk) { available = false; amount = null; reason = "One or more issued invoice currencies could not be converted to the reporting currency."; }
            else { available = true; amount = invoiced; }
        }
        else
        {
            if (!sellingOk) { available = false; amount = null; reason = warnings.LastOrDefault() ?? "The ApprovedSellingPrice revenue basis is not available."; }
            else { available = true; amount = approvedSelling; }
        }
        return new RevenueSnapshot(available, amount, invoicedValue, approvedSellingValue, paidValue, outstandingValue, invoiceConvertibleOrNull(invoiceConversionOk, discounts), reason, warnings);

        static decimal? invoiceConvertibleOrNull(bool ok, decimal value) => ok ? value : null;
    }

    private static CostingCaseLineFact? PrimaryLine(CostingCaseFact fact) =>
        fact.Lines.Where(l => l.Status == "Active").OrderBy(l => l.CreatedAtUtc).ThenBy(l => l.CaseLineId).FirstOrDefault()
        ?? fact.Lines.OrderBy(l => l.CreatedAtUtc).ThenBy(l => l.CaseLineId).FirstOrDefault();

    internal async Task<JobComputation> ComputeJobAsync(
        MembershipContext ctx, CostingCaseFact fact, OrgCostingData data, bool loadDetails, CancellationToken ct,
        bool ignoreActiveFinalization = false)
    {
        var settings = data.Settings;
        var categoriesByCode = data.Categories.GroupBy(c => c.Code, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        var categoryNames = data.Categories.ToDictionary(c => c.CategoryId, c => c.Name);
        var caseEntries = data.Entries.Where(e => e.CaseId == fact.CaseId).ToList();
        var caseEstimates = data.Estimates.Where(e => e.CaseId == fact.CaseId).ToList();
        var estimateIds = caseEstimates.Select(e => e.EstimateId).ToHashSet();
        var caseVersions = data.EstimateVersions.Where(v => estimateIds.Contains(v.EstimateId)).ToList();
        var approvedVersion = caseVersions.Where(v => v.Status == EstimateStatuses.Approved)
            .OrderByDescending(v => v.ApprovedAtUtc ?? v.UpdatedAtUtc).ThenByDescending(v => v.VersionNumber).FirstOrDefault();
        var approvedEstimate = approvedVersion is null ? null : caseEstimates.FirstOrDefault(e => e.EstimateId == approvedVersion.EstimateId);
        var latestEstimate = caseEstimates.OrderByDescending(e => e.UpdatedAtUtc).ThenByDescending(e => e.CreatedAtUtc).FirstOrDefault();
        var latestVersion = latestEstimate?.CurrentVersionId is { } cvid
            ? caseVersions.FirstOrDefault(v => v.EstimateVersionId == cvid) ?? caseVersions.Where(v => v.EstimateId == latestEstimate.EstimateId).OrderByDescending(v => v.VersionNumber).FirstOrDefault()
            : null;
        var caseFinalizations = data.Finalizations.Where(f => f.CaseId == fact.CaseId).OrderByDescending(f => f.Version).ToList();
        var activeFinalization = caseFinalizations.FirstOrDefault(f => f.Status is FinalizationStatuses.PendingApproval or FinalizationStatuses.Finalized or FinalizationStatuses.Reopened);
        var activeIsFinalized = !ignoreActiveFinalization && activeFinalization?.Status == FinalizationStatuses.Finalized;

        var includedEntries = caseEntries.Where(e => e.EntryState is CostEntryStates.Verified or CostEntryStates.Finalized
            && e.ReversalOfEntryId is null && e.ConvertedAmount.HasValue).ToList();
        var provisionalEntries = caseEntries.Where(e => e.EntryState == CostEntryStates.Provisional && e.ReversalOfEntryId is null).ToList();
        var unconvertedEntries = caseEntries.Where(e => e.EntryState != CostEntryStates.Reversed && e.ReversalOfEntryId is null && !e.ConvertedAmount.HasValue).ToList();
        var verifiedActual = CostingMath.Round4(includedEntries.Sum(e => e.ConvertedAmount ?? 0m));
        var provisionalAmount = CostingMath.Round4(provisionalEntries.Sum(e => e.ConvertedAmount ?? 0m));
        var direct = CostingMath.Round4(includedEntries.Where(e => e.Classification == CostClassifications.Direct).Sum(e => e.ConvertedAmount ?? 0m));
        var indirect = CostingMath.Round4(includedEntries.Where(e => e.Classification == CostClassifications.Indirect).Sum(e => e.ConvertedAmount ?? 0m));

        // Unresolved operational cost data for completeness/readiness.
        var caseMaterial = data.MaterialFacts.Where(m => m.CaseId == fact.CaseId).ToList();
        var entryKeys = caseEntries.Where(e => e.ReversalOfEntryId is null).Select(e => e.IdempotencyKey).ToHashSet(StringComparer.Ordinal);
        var unsyncedMaterial = caseMaterial.Where(m => !entryKeys.Contains($"inventory:material-issue-transaction:{m.TransactionId:N}")).ToList();
        var caseLabor = data.Labor.Where(l => l.CaseId == fact.CaseId).ToList();
        var pendingLabor = caseLabor.Count(l => l.Status == LaborEntryStatuses.PendingApproval);
        var uncostedLabor = caseLabor.Count(l => l.Status == LaborEntryStatuses.Approved && (l.CostEntryId is null || l.MissingRate));
        var caseUsages = data.Usages.Where(u => u.CaseId == fact.CaseId).ToList();
        var pendingUsages = caseUsages.Count(u => u.Status == EquipmentUsageStatuses.PendingApproval);
        var uncostedUsages = caseUsages.Count(u => u.Status == EquipmentUsageStatuses.Approved && (u.CostEntryId is null || u.MissingRate));
        var caseBatchAllocs = data.BatchAllocations.Where(a => a.CaseId == fact.CaseId).ToList();
        var caseBatchIds = caseBatchAllocs.Select(a => a.BatchId).ToHashSet();
        var caseBatches = data.Batches.Where(b => caseBatchIds.Contains(b.BatchId)).ToList();
        var pendingBatches = caseBatches.Count(b => b.Status == EquipmentUsageStatuses.PendingApproval);
        var uncostedBatches = caseBatches.Count(b => b.Status == EquipmentUsageStatuses.Approved
            && (b.MissingRate || caseBatchAllocs.Any(a => a.BatchId == b.BatchId && a.CostEntryId is null)));
        var caseAdjustments = data.Adjustments.Where(a => a.CaseId == fact.CaseId).ToList();
        var pendingAdjustments = caseAdjustments.Count(a => a.Status == AdjustmentStatuses.PendingApproval);
        var caseIssues = data.OpenIssues.Where(i => i.CaseId == fact.CaseId).ToList();
        var hasUnresolvedCostData = unsyncedMaterial.Count > 0 || pendingLabor > 0 || uncostedLabor > 0
            || pendingUsages > 0 || uncostedUsages > 0 || pendingBatches > 0 || uncostedBatches > 0
            || caseIssues.Count > 0;
        var hasProvisional = provisionalEntries.Count > 0;
        var hasUnconverted = unconvertedEntries.Count > 0;
        var costComplete = includedEntries.Count > 0 && !hasProvisional && !hasUnconverted && !hasUnresolvedCostData;

        var revenue = await ComputeRevenueAsync(ctx.OrgId, fact, settings, data.Invoices, ct);
        var computedCost = activeIsFinalized ? activeFinalization!.TotalCost : verifiedActual;
        var computedDirect = activeIsFinalized ? activeFinalization!.DirectCost : direct;
        var computedIndirect = activeIsFinalized ? activeFinalization!.IndirectCost : indirect;

        var variableClassificationComplete = false;
        decimal? variableCost = null;
        if (activeIsFinalized)
        {
            variableClassificationComplete = activeFinalization!.VariableCost.HasValue;
            variableCost = activeFinalization.VariableCost;
        }
        else if (includedEntries.Count > 0)
        {
            variableClassificationComplete = includedEntries.All(e => categoriesByCode.ContainsKey(e.CategoryCode));
            if (variableClassificationComplete)
            {
                var behaviors = includedEntries.Select(e => categoriesByCode[e.CategoryCode].CostBehavior).ToList();
                variableClassificationComplete = behaviors.All(b => b != CostBehaviors.SemiVariable);
                if (variableClassificationComplete)
                    variableCost = CostingMath.Round4(includedEntries.Where(e => categoriesByCode[e.CategoryCode].CostBehavior == CostBehaviors.Variable)
                        .Sum(e => e.ConvertedAmount ?? 0m));
            }
        }

        string? profitabilityUnavailableReason = null;
        if (!activeIsFinalized)
        {
            if (!costComplete)
            {
                var reasons = new List<string>();
                if (includedEntries.Count == 0) reasons.Add("no verified actual cost entries");
                if (hasProvisional) reasons.Add($"{provisionalEntries.Count} provisional cost entries");
                if (hasUnconverted) reasons.Add($"{unconvertedEntries.Count} unconverted cost entries");
                if (unsyncedMaterial.Count > 0) reasons.Add($"{unsyncedMaterial.Count} unsynchronized material consumption records");
                if (pendingLabor + uncostedLabor > 0) reasons.Add($"{pendingLabor + uncostedLabor} labor entries pending approval or costing");
                if (pendingUsages + uncostedUsages + pendingBatches + uncostedBatches > 0) reasons.Add("equipment usage pending approval or costing");
                if (caseIssues.Count > 0) reasons.Add($"{caseIssues.Count} open costing data issues");
                profitabilityUnavailableReason = "Job cost is incomplete: " + string.Join("; ", reasons) + ".";
                if (!revenue.Available && !string.IsNullOrWhiteSpace(revenue.UnavailableReason))
                    profitabilityUnavailableReason += " " + revenue.UnavailableReason;
            }
            else if (!revenue.Available) profitabilityUnavailableReason = revenue.UnavailableReason;
        }
        else if (!activeFinalization!.GrossProfit.HasValue)
        {
            var snap = CostingSupport.Deserialize<Dictionary<string, System.Text.Json.JsonElement>>(activeFinalization.SnapshotJson);
            profitabilityUnavailableReason = snap is not null && snap.TryGetValue("profitabilityUnavailableReason", out var r)
                ? r.GetString() : "Revenue basis was unavailable when the job was finalized.";
        }
        var profitability = CostProfitabilityEngine.Compute(new ProfitabilityInput(
            activeIsFinalized || costComplete, computedCost, settings.ReportingCurrency, activeIsFinalized,
            revenue.Available, revenue.Amount, settings.ReportingCurrency, variableCost, variableClassificationComplete,
            settings.TargetGrossMarginPercent, profitabilityUnavailableReason));
        var warnings = new List<string>();
        warnings.AddRange(revenue.Warnings);
        warnings.AddRange(profitability.Warnings);
        if (hasProvisional) warnings.Add($"{provisionalEntries.Count} provisional cost entries exist for this job.");
        if (hasUnconverted) warnings.Add($"{unconvertedEntries.Count} cost entries lack reporting-currency conversion.");
        if (unsyncedMaterial.Count > 0) warnings.Add($"{unsyncedMaterial.Count} actual material consumption transaction(s) are not yet synchronized.");
        if (pendingLabor + uncostedLabor > 0) warnings.Add("Labor entries require approval or an effective published rate.");
        if (pendingUsages + uncostedUsages + pendingBatches + uncostedBatches > 0) warnings.Add("Equipment usage requires approval or an effective published rate.");
        if (caseIssues.Count > 0) warnings.Add($"{caseIssues.Count} open costing data issue(s) affect this job.");

        var estimateAvailable = approvedVersion is not null;
        var actualAvailable = activeIsFinalized || includedEntries.Count > 0;
        var tolerance = approvedVersion is not null
            ? (data.Estimates.Any() ? settings.VarianceTolerancePercent : settings.VarianceTolerancePercent)
            : settings.VarianceTolerancePercent;
        var variance = CostVarianceEngine.Compare(new CostVarianceInput(
            estimateAvailable, approvedVersion?.TotalCost, approvedVersion?.CostingCurrency ?? settings.ReportingCurrency,
            actualAvailable, actualAvailable ? computedCost : null, settings.ReportingCurrency,
            hasProvisional || (activeFinalization?.Status == FinalizationStatuses.Reopened),
            hasUnconverted, activeFinalization?.Status == FinalizationStatuses.PendingApproval, tolerance));

        var estimateByCategory = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        var actualByCategory = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        var drivers = new List<string>();
        if (approvedVersion is not null && loadDetails)
        {
            var lines = await store.ListEstimateLinesAsync(ctx.OrgId, approvedVersion.EstimateVersionId, ct);
            foreach (var group in lines.GroupBy(l => l.CategoryCode, StringComparer.OrdinalIgnoreCase))
                estimateByCategory[group.Key] = CostingMath.Round4(group.Sum(l => l.Amount));
        }
        foreach (var group in includedEntries.GroupBy(e => e.CategoryCode, StringComparer.OrdinalIgnoreCase))
            actualByCategory[group.Key] = CostingMath.Round4(group.Sum(e => e.ConvertedAmount ?? 0m));
        if (loadDetails && estimateAvailable)
            drivers.AddRange(CostingVarianceDrivers.FromComponents(estimateByCategory, actualByCategory));

        var breakdownViews = BuildBreakdown(caseEntries, categoryNames, settings.ReportingCurrency);
        var componentBreakdown = includedEntries.GroupBy(e => e.CostKind)
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => CostingMath.Round4(g.Sum(e => e.ConvertedAmount ?? 0m)), StringComparer.Ordinal);

        // Readiness.
        var requirements = new List<FinalizationRequirementView>();
        var caseReady = fact.Status is "Accepted" or "Completed";
        requirements.Add(new("case_accepted_or_completed", caseReady,
            caseReady ? $"Case status is {fact.Status}." : $"Case must be Accepted or Completed (current: {fact.Status})."));
        var hasApprovedEstimate = approvedVersion is not null && approvedVersion.Completeness != EstimateCompleteness.NotCalculable;
        requirements.Add(new("approved_estimate", !settings.RequireApprovedEstimateForFinalization || hasApprovedEstimate,
            !settings.RequireApprovedEstimateForFinalization ? "Not required by organization settings."
            : hasApprovedEstimate ? $"Approved estimate version {approvedVersion!.VersionNumber} is available." : "No approved, calculable cost estimate is available."));
        var productionComplete = fact.OpenTasks == 0 && fact.TotalTasks > 0;
        requirements.Add(new("production_completion", !settings.RequireProductionCompletionForFinalization || productionComplete,
            !settings.RequireProductionCompletionForFinalization ? "Not required by organization settings."
            : productionComplete ? "All production tasks are completed." : fact.TotalTasks == 0
                ? "No production tasks are recorded; production completion cannot be verified."
                : $"{fact.OpenTasks} production task(s) are not completed."));
        requirements.Add(new("verified_actual_costs", activeIsFinalized || includedEntries.Count > 0,
            activeIsFinalized ? "Finalized cost snapshot exists." : includedEntries.Count > 0 ? $"{includedEntries.Count} verified cost entries exist." : "No verified actual cost entries exist for this job."));
        foreach (var requiredCode in CostingSupport.ParseStringList(settings.RequiredCostCategoriesJson))
        {
            var code = requiredCode.Trim().ToUpperInvariant();
            var found = includedEntries.Any(e => string.Equals(e.CategoryCode, code, StringComparison.OrdinalIgnoreCase));
            requirements.Add(new($"required_cost_category:{code}", found,
                found ? $"Verified cost present for required category {code}." : $"Required cost category {code} has no verified cost entry."));
        }
        requirements.Add(new("no_provisional_entries", provisionalEntries.Count == 0,
            provisionalEntries.Count == 0 ? "No provisional cost entries remain." : $"{provisionalEntries.Count} provisional cost entry(ies) must be verified or reversed."));
        requirements.Add(new("no_unconverted_currency", unconvertedEntries.Count == 0,
            unconvertedEntries.Count == 0 ? "All cost entries are converted to the reporting currency." : $"{unconvertedEntries.Count} cost entry(ies) lack reporting-currency conversion."));
        requirements.Add(new("material_consumption_synced", unsyncedMaterial.Count == 0,
            unsyncedMaterial.Count == 0 ? "All actual material consumption is costed." : $"{unsyncedMaterial.Count} material consumption transaction(s) are not costed (run source sync or resolve missing valuation)."));
        requirements.Add(new("labor_complete", pendingLabor == 0 && uncostedLabor == 0,
            pendingLabor == 0 && uncostedLabor == 0 ? "Labor entries are approved and costed."
            : $"{pendingLabor} labor entry(ies) awaiting approval; {uncostedLabor} approved labor entry(ies) awaiting rate/cost."));
        requirements.Add(new("equipment_complete", pendingUsages == 0 && uncostedUsages == 0 && pendingBatches == 0 && uncostedBatches == 0,
            pendingUsages == 0 && uncostedUsages == 0 && pendingBatches == 0 && uncostedBatches == 0 ? "Equipment usage is approved and costed."
            : $"{pendingUsages + pendingBatches} equipment record(s) awaiting approval; {uncostedUsages + uncostedBatches} approved record(s) awaiting rate/cost."));
        requirements.Add(new("adjustments_resolved", pendingAdjustments == 0,
            pendingAdjustments == 0 ? "No cost adjustments are awaiting approval." : $"{pendingAdjustments} cost adjustment(s) are pending approval."));
        requirements.Add(new("no_open_cost_issues", caseIssues.Count == 0,
            caseIssues.Count == 0 ? "No open costing data issues affect this job." : $"{caseIssues.Count} open costing data issue(s) must be resolved first."));
        var caseOverhead = data.OverheadAllocations.Where(o => o.CaseId == fact.CaseId && o.Status == "Allocated").ToList();
        requirements.Add(new("overhead_allocated", !settings.RequireOverheadAllocationForFinalization || caseOverhead.Count > 0,
            !settings.RequireOverheadAllocationForFinalization ? "Not required by organization settings."
            : caseOverhead.Count > 0 ? $"Active overhead allocation(s): {caseOverhead.Count}." : "No active overhead allocation exists for this job."));
        var ready = requirements.All(r => r.Passed);

        string costingStatus;
        if (pendingAdjustments > 0) costingStatus = CostingJobStatuses.AdjustmentPending;
        else if (activeFinalization?.Status == FinalizationStatuses.Finalized) costingStatus = CostingJobStatuses.Finalized;
        else if (activeFinalization?.Status == FinalizationStatuses.PendingApproval) costingStatus = CostingJobStatuses.AwaitingReview;
        else if (activeFinalization?.Status == FinalizationStatuses.Reopened) costingStatus = CostingJobStatuses.Reopened;
        else if (ready) costingStatus = CostingJobStatuses.ReadyForFinalization;
        else if (includedEntries.Count > 0 && requirements.Where(r => !r.Passed).All(r => r.Code == "production_completion"))
            costingStatus = CostingJobStatuses.Open;
        else costingStatus = CostingJobStatuses.AwaitingData;

        string wipState;
        if (activeFinalization?.Status == FinalizationStatuses.Finalized) wipState = "Finalized";
        else if (activeFinalization?.Status == FinalizationStatuses.Reopened) wipState = "Reopened";
        else if (fact.OpenTasks == 0 && fact.TotalTasks > 0 && fact.OpenNonconformanceCount == 0) wipState = "AwaitingCostFinalization";
        else if (fact.OpenNonconformanceCount > 0 && fact.ReworkTasks > 0) wipState = "ReworkInProgress";
        else if (fact.OpenNonconformanceCount > 0) wipState = "AwaitingQuality";
        else if (fact.BlockedTasks > 0) wipState = "OnHold";
        else if (fact.InProgressTasks > 0 || caseEntries.Count > 0 || fact.CompletedTasks > 0) wipState = "InProduction";
        else wipState = "NotStarted";

        var readiness = new JobFinalizationReadinessView(
            fact.CaseId, fact.CaseNumber, costingStatus, ready, requirements, warnings,
            verifiedActual, settings.ReportingCurrency, includedEntries.Count, provisionalEntries.Count,
            unconvertedEntries.Count, activeFinalization?.Status, activeFinalization?.Version,
            activeIsFinalized ? activeFinalization!.TotalCost : null, approvedVersion?.TotalCost);

        var profitabilityView = new ProfitabilityView(
            fact.CaseId, fact.CaseNumber, settings.RevenueBasis, profitability.Basis, settings.ReportingCurrency,
            revenue.Available, revenue.Amount, revenue.Invoiced, revenue.ApprovedSelling, revenue.Paid,
            revenue.Outstanding, profitability.ComparableCost, profitability.GrossProfit,
            profitability.GrossMarginPercent, profitability.VariableCost, profitability.ContributionMargin,
            settings.TargetGrossMarginPercent, settings.LowMarginThresholdPercent, profitability.MarginCategory,
            profitability.UnavailableReason, profitability.Warnings, activeIsFinalized ? "Finalized cost snapshot" : costComplete ? "Preliminary verified actual cost" : "Incomplete cost basis", activeIsFinalized);

        return new JobComputation
        {
            Fact = fact, Data = data, ApprovedEstimate = approvedEstimate, ApprovedEstimateVersion = approvedVersion,
            LatestEstimate = latestEstimate, LatestEstimateVersion = latestVersion,
            CaseEntries = caseEntries, IncludedEntries = includedEntries, ProvisionalEntries = provisionalEntries,
            UnconvertedEntries = unconvertedEntries, ExcludedUnsyncedEntries = [],
            ActiveFinalization = activeFinalization, Finalizations = caseFinalizations, Revenue = revenue,
            Variance = variance, VarianceDrivers = drivers, Profitability = profitability,
            ProfitabilityView = profitabilityView, Readiness = readiness, CostingStatus = costingStatus,
            WipState = wipState, VerifiedActualCost = verifiedActual, DirectCost = direct, IndirectCost = indirect,
            ProvisionalAmount = provisionalAmount, UnconvertedEntryCount = unconvertedEntries.Count,
            VariableCost = variableCost, VariableClassificationComplete = variableClassificationComplete,
            ComponentBreakdown = componentBreakdown, EstimateByCategory = estimateByCategory,
            ActualByCategory = actualByCategory, BreakdownViews = breakdownViews, CaseOpenIssues = caseIssues,
            Warnings = warnings, HasUnresolvedCostData = hasUnresolvedCostData,
            HasProvisionalCosts = hasProvisional, HasUnconvertedCosts = hasUnconverted,
            CostCompleteForProfitability = costComplete
        };
    }

    private static List<CostComponentBreakdownView> BuildBreakdown(
        List<CostEntry> entries, IReadOnlyDictionary<Guid, string> categoryNames, string reportingCurrency)
    {
        var included = entries.Where(e => e.EntryState is CostEntryStates.Verified or CostEntryStates.Finalized
            && e.ReversalOfEntryId is null && e.ConvertedAmount.HasValue).ToList();
        var provisional = entries.Where(e => e.EntryState == CostEntryStates.Provisional && e.ReversalOfEntryId is null
            && e.ConvertedAmount.HasValue).ToList();
        var total = included.Sum(e => e.ConvertedAmount ?? 0m);
        var result = new List<CostComponentBreakdownView>();
        foreach (var group in included.GroupBy(e => new { e.Classification, e.CostKind, e.CategoryCode }))
        {
            var cost = CostingMath.Round4(group.Sum(e => e.ConvertedAmount ?? 0m));
            var prov = CostingMath.Round4(provisional.Where(p => p.CategoryCode == group.Key.CategoryCode
                && p.Classification == group.Key.Classification && p.CostKind == group.Key.CostKind).Sum(p => p.ConvertedAmount ?? 0m));
            var name = group.First().CostCategoryId != Guid.Empty && categoryNames.TryGetValue(group.First().CostCategoryId, out var n)
                ? n : group.Key.CategoryCode;
            result.Add(new CostComponentBreakdownView(group.Key.Classification, group.Key.CostKind, group.Key.CategoryCode,
                name, cost, prov, group.Count(), total > 0m ? CostingMath.RoundPercent(cost / total * 100m) : 0m));
        }
        // Include provisional-only categories so incomplete components remain visible.
        foreach (var group in provisional.Where(p => !included.Any(i => i.CategoryCode == p.CategoryCode && i.Classification == p.Classification && i.CostKind == p.CostKind))
                     .GroupBy(p => new { p.Classification, p.CostKind, p.CategoryCode }))
        {
            var name = categoryNames.TryGetValue(group.First().CostCategoryId, out var n) ? n : group.Key.CategoryCode;
            result.Add(new CostComponentBreakdownView(group.Key.Classification, group.Key.CostKind, group.Key.CategoryCode,
                name, 0m, CostingMath.Round4(group.Sum(p => p.ConvertedAmount ?? 0m)), 0, 0m));
        }
        return result.OrderBy(b => b.Classification).ThenBy(b => b.Kind).ThenByDescending(b => b.VerifiedCost).ToList();
    }

    private CostingJobListItemView ToListItem(JobComputation c, bool canProfit)
    {
        var primary = PrimaryLine(c.Fact);
        var revenue = canProfit ? c.Revenue : null;
        var profit = canProfit ? c.Profitability : null;
        var activeFinalized = c.ActiveFinalization?.Status == FinalizationStatuses.Finalized;
        var finalizationId = c.ActiveFinalization?.Status is FinalizationStatuses.Finalized or FinalizationStatuses.PendingApproval or FinalizationStatuses.Reopened
            ? c.ActiveFinalization.FinalizationId : (Guid?)null;
        var rework = CostingMath.Round4(c.CaseEntries.Where(e => e.EntryState is CostEntryStates.Verified or CostEntryStates.Finalized
            && e.ReversalOfEntryId is null && e.ConvertedAmount.HasValue
            && (e.IsRework || e.CostKind is CostCategoryKinds.Rework or CostCategoryKinds.Scrap)).Sum(e => e.ConvertedAmount ?? 0m));
        return new CostingJobListItemView(
            c.Fact.CaseId, c.Fact.CaseNumber, c.Fact.ClinicId, c.Fact.ClinicName, c.Fact.BranchId,
            c.Fact.Status, primary?.ItemName ?? "Unassigned", primary?.Category,
            primary?.Quantity ?? c.Fact.Lines.Where(l => l.Status == "Active").Sum(l => l.Quantity),
            c.CostingStatus, c.Data.Settings.ReportingCurrency, c.ApprovedEstimateVersion is not null,
            c.ApprovedEstimateVersion?.TotalCost, c.VerifiedActualCost, activeFinalized ? c.ActiveFinalization!.TotalCost : null,
            c.Variance.AbsoluteVariance, c.Variance.PercentageVariance, c.Variance.Outcome,
            c.Data.Settings.RevenueBasis, revenue?.Amount, revenue?.Paid, revenue?.Outstanding,
            profit?.GrossProfit, profit?.GrossMarginPercent, profit?.MarginCategory ?? MarginCategories.Unavailable,
            profit?.Basis ?? ProfitabilityBases.Unavailable,
            c.HasProvisionalCosts || c.HasUnconvertedCosts || c.HasUnresolvedCostData || c.ActiveFinalization?.Status == FinalizationStatuses.Reopened,
            c.CaseOpenIssues.Count, c.CaseEntries.Count, c.ActiveFinalization?.Version, c.ActiveFinalization?.Status,
            c.CaseEntries.Count > 0 ? c.CaseEntries.Max(e => e.RecordedAtUtc) : c.Fact.CreatedAtUtc,
            rework, null, finalizationId);
    }

    private static CostVarianceView ToVarianceView(JobComputation c)
    {
        var est = c.ApprovedEstimateVersion;
        return new CostVarianceView(
            c.Variance.Outcome, est?.TotalCost, c.ActiveFinalization?.Status == FinalizationStatuses.Finalized ? c.ActiveFinalization.TotalCost : (c.VerifiedActualCost > 0m ? c.VerifiedActualCost : null),
            c.Variance.AbsoluteVariance, c.Variance.PercentageVariance, c.Data.Settings.VarianceTolerancePercent,
            c.Data.Settings.ReportingCurrency, c.Variance.Explanation, c.VarianceDrivers,
            c.ApprovedEstimateVersion is not null, c.VerifiedActualCost > 0 || c.ActiveFinalization?.Status == FinalizationStatuses.Finalized,
            est?.Completeness ?? EstimateCompleteness.NotCalculable, c.HasProvisionalCosts, c.HasUnconvertedCosts);
    }

    private ProfitabilityView RedactProfitability(ProfitabilityView view) => view with
    {
        RevenueAvailable = false, RevenueAmount = null, InvoicedAmount = null, ApprovedSellingAmount = null,
        PaidAmount = null, OutstandingAmount = null, ComparableCost = null, GrossProfit = null,
        GrossMarginPercent = null, VariableCost = null, ContributionMargin = null,
        MarginCategory = MarginCategories.Unavailable, UnavailableReason = "Profitability permission (costing.profitability.read) is required.",
        Warnings = ["Profitability figures are restricted."], Basis = ProfitabilityBases.Unavailable, Finalized = false
    };

    private void EnsureCanReadCosts(MembershipContext ctx, out Error? error)
    {
        error = IsClinicPortal(ctx) || !ctx.Has("costing.read") ? Errors.Forbidden() : null;
    }

    // ---- Job directory / detail / individual workspaces ----
    public async Task<Result<CostingJobPageView>> ListJobsAsync(
        MembershipContext ctx, string? query, Guid? clinicId, string? productCategory,
        string? productionStatus, string? costingStatus, string? varianceOutcome, string? marginCategory,
        DateOnly? createdFrom, DateOnly? createdTo, string? currency, int page, int pageSize,
        CancellationToken ct = default)
    {
        EnsureCanReadCosts(ctx, out var denied);
        if (denied is not null) return Result<CostingJobPageView>.Fail(denied);
        page = page < 1 ? 1 : page;
        pageSize = pageSize is < 1 or > 200 ? 25 : pageSize;
        var data = await LoadOrgDataAsync(ctx, ct);
        var canProfit = ctx.Has("costing.profitability.read");
        var computations = new List<JobComputation>();
        foreach (var fact in data.Cases)
        {
            if (ctx.BranchId.HasValue && fact.BranchId.HasValue && ctx.BranchId != fact.BranchId) continue;
            computations.Add(await ComputeJobAsync(ctx, fact, data, false, ct));
        }
        var filtered = computations.AsEnumerable();
        if (!string.IsNullOrWhiteSpace(query))
        {
            var needle = query.Trim();
            filtered = filtered.Where(c =>
            {
                var p = PrimaryLine(c.Fact);
                return c.Fact.CaseNumber.Contains(needle, StringComparison.OrdinalIgnoreCase)
                    || c.Fact.ClinicName.Contains(needle, StringComparison.OrdinalIgnoreCase)
                    || (p?.ItemName?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (p?.ItemCode?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (p?.Category.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false);
            });
        }
        if (clinicId.HasValue) filtered = filtered.Where(c => c.Fact.ClinicId == clinicId.Value);
        if (!string.IsNullOrWhiteSpace(productCategory))
            filtered = filtered.Where(c => string.Equals(PrimaryLine(c.Fact)?.Category, productCategory.Trim(), StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(productionStatus))
            filtered = filtered.Where(c => string.Equals(c.Fact.Status, productionStatus.Trim(), StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(costingStatus))
        {
            var norm = CostingJobStatuses.All.FirstOrDefault(s => string.Equals(s, costingStatus.Trim(), StringComparison.OrdinalIgnoreCase));
            filtered = norm is null ? [] : filtered.Where(c => c.CostingStatus == norm);
        }
        if (!string.IsNullOrWhiteSpace(varianceOutcome))
        {
            var norm = CostVarianceOutcomes.All.FirstOrDefault(s => string.Equals(s, varianceOutcome.Trim(), StringComparison.OrdinalIgnoreCase));
            filtered = norm is null ? [] : filtered.Where(c => c.Variance.Outcome == norm);
        }
        if (!string.IsNullOrWhiteSpace(marginCategory))
        {
            var norm = MarginCategories.All.FirstOrDefault(s => string.Equals(s, marginCategory.Trim(), StringComparison.OrdinalIgnoreCase));
            filtered = norm is null || !canProfit ? [] : filtered.Where(c => c.Profitability.MarginCategory == norm);
        }
        if (createdFrom.HasValue) filtered = filtered.Where(c => DateOnly.FromDateTime(c.Fact.CreatedAtUtc.UtcDateTime) >= createdFrom.Value);
        if (createdTo.HasValue) filtered = filtered.Where(c => DateOnly.FromDateTime(c.Fact.CreatedAtUtc.UtcDateTime) <= createdTo.Value);
        if (!string.IsNullOrWhiteSpace(currency))
            filtered = filtered.Where(c => string.Equals(c.Data.Settings.ReportingCurrency, currency.Trim(), StringComparison.OrdinalIgnoreCase));
        var list = filtered.ToList();
        var total = list.Count;
        var pageRows = list.OrderByDescending(c => c.CaseEntries.Count > 0 ? c.CaseEntries.Max(e => e.RecordedAtUtc) : c.Fact.CreatedAtUtc)
            .ThenBy(c => c.Fact.CaseNumber, StringComparer.Ordinal)
            .Skip((page - 1) * pageSize).Take(pageSize).Select(c => ToListItem(c, canProfit)).ToList();
        return Result<CostingJobPageView>.Ok(new CostingJobPageView(
            pageRows, total, page, pageSize, data.Settings.ReportingCurrency, data.Settings.RevenueBasis, clock.UtcNow));
    }

    internal async Task<JobComputation?> FindJobAsync(MembershipContext ctx, Guid caseId, bool loadDetails, CancellationToken ct)
    {
        var data = await LoadCaseDataAsync(ctx, caseId, ct);
        var fact = data.Cases.FirstOrDefault();
        if (fact is null) return null;
        if (ctx.BranchId.HasValue && fact.BranchId.HasValue && ctx.BranchId != fact.BranchId) return null;
        return await ComputeJobAsync(ctx, fact, data, loadDetails, ct);
    }

    public async Task<Result<JobCostingDetailView>> GetJobDetailAsync(MembershipContext ctx, Guid caseId, CancellationToken ct = default)
    {
        EnsureCanReadCosts(ctx, out var denied);
        if (denied is not null) return Result<JobCostingDetailView>.Fail(denied);
        var c = await FindJobAsync(ctx, caseId, true, ct);
        if (c is null)
        {
            var exists = await reader.GetCaseAsync(ctx.OrgId, caseId, ct);
            return Result<JobCostingDetailView>.Fail(exists is null ? Errors.NotFound("case", caseId.ToString()) : Errors.Forbidden());
        }
        var canProfit = ctx.Has("costing.profitability.read");
        var profitabilityView = canProfit ? c.ProfitabilityView : RedactProfitability(c.ProfitabilityView);
        var varianceView = ToVarianceView(c);
        if (!canProfit)
            varianceView = varianceView with
            {
                Outcome = CostVarianceOutcomes.NotComparable,
                PercentageVariance = null,
                Explanation = "Profitability permission is required to interpret margin-related variance context."
            };
        var entryViewRows = await entryViews.BuildAsync(ctx.OrgId, c.CaseEntries.OrderByDescending(e => e.RecordedAtUtc).ToList(), ct);
        CostEstimateView? approvedEstimateView = null;
        if (c.ApprovedEstimate is not null)
        {
            var er = await estimateService.GetEstimateAsync(ctx, c.ApprovedEstimate.EstimateId, ct);
            if (er.IsSuccess) approvedEstimateView = er.Value;
        }
        CostEstimateView? latestEstimateView = null;
        if (c.LatestEstimate is not null)
        {
            var er = await estimateService.GetEstimateAsync(ctx, c.LatestEstimate.EstimateId, ct);
            if (er.IsSuccess) latestEstimateView = er.Value;
        }
        var finalizations = new List<JobCostFinalizationView>();
        var memberIds = c.Finalizations.SelectMany(f => new[]
        {
            f.RequestedByMembershipId, f.DecidedByMembershipId ?? Guid.Empty,
            f.ReopenedByMembershipId ?? Guid.Empty
        }).Distinct().ToList();
        var names = await reader.GetMemberNamesAsync(ctx.OrgId, memberIds, ct);
        foreach (var f in c.Finalizations.OrderByDescending(f => f.Version))
            finalizations.Add(CostingViewMaps.ToFinalizationView(f, c.Fact.CaseNumber, names));
        JobCostFinalizationView? activeView = c.ActiveFinalization is { } active
            ? CostingViewMaps.ToFinalizationView(active, c.Fact.CaseNumber, names) : null;
        var issues = c.CaseOpenIssues.Select(i => new CostIssueView(i.IssueId, i.CaseId, c.Fact.CaseNumber,
            i.SourceModule, i.SourceRecordType, i.SourceRecordId, i.Category, i.Description, i.Status,
            i.DetectedAtUtc, i.ResolvedAtUtc, i.SnapshotJson)).ToList();
        var lines = c.Fact.Lines.Select(l => new CaseLineFactView(
            l.CaseLineId, l.CatalogItemId, l.ItemCode, l.ItemName, l.Category, l.Tooth, l.Shade,
            l.Material, l.Quantity, l.SnapshotUnitPrice, l.SnapshotCurrency, l.Status)).ToList();
        return Result<JobCostingDetailView>.Ok(new JobCostingDetailView(
            c.Fact.CaseId, c.Fact.CaseNumber, c.Fact.ClinicId, c.Fact.ClinicName, c.Fact.BranchId,
            c.Fact.Status, c.Fact.DueDate, c.Fact.AcceptedAtUtc, c.CostingStatus,
            c.Data.Settings.ReportingCurrency, c.Data.Settings.RevenueBasis, lines, approvedEstimateView,
            latestEstimateView, entryViewRows, c.BreakdownViews, c.VerifiedActualCost, c.ProvisionalAmount,
            c.UnconvertedEntryCount, varianceView, profitabilityView, c.Readiness, activeView, finalizations,
            issues, c.Warnings, clock.UtcNow));
    }

    public async Task<Result<CostVarianceView>> GetVarianceAsync(MembershipContext ctx, Guid caseId, CancellationToken ct = default)
    {
        EnsureCanReadCosts(ctx, out var denied);
        if (denied is not null) return Result<CostVarianceView>.Fail(denied);
        var c = await FindJobAsync(ctx, caseId, true, ct);
        if (c is null) return Result<CostVarianceView>.Fail(Errors.NotFound("case", caseId.ToString()));
        var view = ToVarianceView(c);
        if (!ctx.Has("costing.profitability.read"))
            view = view with { Outcome = CostVarianceOutcomes.NotComparable, PercentageVariance = null, Explanation = "Profitability permission is required for margin-related variance context." };
        return Result<CostVarianceView>.Ok(view);
    }

    public async Task<Result<IReadOnlyList<CostComponentBreakdownView>>> GetBreakdownAsync(
        MembershipContext ctx, Guid caseId, CancellationToken ct = default)
    {
        EnsureCanReadCosts(ctx, out var denied);
        if (denied is not null) return Result<IReadOnlyList<CostComponentBreakdownView>>.Fail(denied);
        var c = await FindJobAsync(ctx, caseId, true, ct);
        return c is null ? Result<IReadOnlyList<CostComponentBreakdownView>>.Fail(Errors.NotFound("case", caseId.ToString()))
            : Result<IReadOnlyList<CostComponentBreakdownView>>.Ok(c.BreakdownViews);
    }

    public async Task<Result<ProfitabilityView>> GetProfitabilityAsync(MembershipContext ctx, Guid caseId, CancellationToken ct = default)
    {
        EnsureCanReadCosts(ctx, out var denied);
        if (denied is not null) return Result<ProfitabilityView>.Fail(denied);
        if (!ctx.Has("costing.profitability.read"))
            return Result<ProfitabilityView>.Fail(Errors.Forbidden());
        var c = await FindJobAsync(ctx, caseId, true, ct);
        if (c is null) return Result<ProfitabilityView>.Fail(Errors.NotFound("case", caseId.ToString()));
        return Result<ProfitabilityView>.Ok(c.ProfitabilityView);
    }

    // ---- Command center overview ----
    public async Task<Result<CostingOverviewView>> GetOverviewAsync(MembershipContext ctx, CancellationToken ct = default)
    {
        if (IsClinicPortal(ctx) || !ctx.Has("costing.read")) return Result<CostingOverviewView>.Fail(Errors.Forbidden());
        if (!ctx.Has("costing.profitability.read")) return Result<CostingOverviewView>.Fail(Errors.Forbidden());
        var data = await LoadOrgDataAsync(ctx, ct);
        var computations = new List<JobComputation>();
        foreach (var fact in data.Cases)
        {
            if (ctx.BranchId.HasValue && fact.BranchId.HasValue && ctx.BranchId != fact.BranchId) continue;
            computations.Add(await ComputeJobAsync(ctx, fact, data, false, ct));
        }
        var items = computations.Select(c => ToListItem(c, true)).ToList();
        var activeJobs = computations.Count(c => c.CostingStatus != CostingJobStatuses.Finalized && c.Fact.Status is not ("Rejected" or "Cancelled"));
        var estimated = CostingMath.Round4(computations.Where(c => c.ApprovedEstimateVersion is not null
            && string.Equals(c.ApprovedEstimateVersion.CostingCurrency, data.Settings.ReportingCurrency, StringComparison.OrdinalIgnoreCase))
            .Sum(c => c.ApprovedEstimateVersion!.TotalCost));
        var verified = CostingMath.Round4(computations.Where(c => c.Fact.Status is not ("Rejected" or "Cancelled")).Sum(c => c.VerifiedActualCost));
        var finalized = CostingMath.Round4(computations.Where(c => c.ActiveFinalization?.Status == FinalizationStatuses.Finalized).Sum(c => c.ActiveFinalization!.TotalCost));
        var wip = CostingMath.Round4(computations.Where(c => c.CostingStatus != CostingJobStatuses.Finalized && c.Fact.Status is not ("Rejected" or "Cancelled"))
            .Sum(c => c.CostingStatus == CostingJobStatuses.Reopened || c.ActiveFinalization?.Status == FinalizationStatuses.Reopened ? c.VerifiedActualCost : c.VerifiedActualCost));
        var profitJobs = computations.Where(c => c.Profitability.Basis != ProfitabilityBases.Unavailable).ToList();
        var totalRevenue = CostingMath.Round4(profitJobs.Sum(c => c.Profitability.Revenue ?? 0m));
        var totalProfit = CostingMath.Round4(profitJobs.Sum(c => c.Profitability.GrossProfit ?? 0m));
        decimal? margin = totalRevenue > 0m ? CostingMath.RoundPercent(totalProfit / totalRevenue * 100m) : null;
        var varianceJobs = computations.Where(c => c.Variance.Outcome is CostVarianceOutcomes.UnderBudget or CostVarianceOutcomes.OnEstimate or CostVarianceOutcomes.OverEstimate
            && c.ApprovedEstimateVersion is not null && c.Variance.AbsoluteVariance.HasValue).ToList();
        var totalVarBase = varianceJobs.Sum(c => c.ApprovedEstimateVersion!.TotalCost);
        var totalVar = CostingMath.Round4(varianceJobs.Sum(c => c.Variance.AbsoluteVariance ?? 0m));
        decimal? totalVarPct = totalVarBase > 0m ? CostingMath.RoundPercent(totalVar / totalVarBase * 100m) : null;
        var reworkCost = CostingMath.Round4(data.Entries.Where(e => e.EntryState is CostEntryStates.Verified or CostEntryStates.Finalized
            && e.ReversalOfEntryId is null && e.ConvertedAmount.HasValue && (e.IsRework || e.CostKind == CostCategoryKinds.Rework)).Sum(e => e.ConvertedAmount ?? 0m));
        var scrapCost = CostingMath.Round4(data.Entries.Where(e => e.EntryState is CostEntryStates.Verified or CostEntryStates.Finalized
            && e.ReversalOfEntryId is null && e.ConvertedAmount.HasValue && e.CostKind == CostCategoryKinds.Scrap).Sum(e => e.ConvertedAmount ?? 0m));
        var caseNames = data.Cases.ToDictionary(c => c.CaseId, c => c.CaseNumber);
        var categoryNames = data.Categories.ToDictionary(c => c.CategoryId, c => c.Name);
        var orgBreakdown = BuildBreakdown(data.Entries, categoryNames, data.Settings.ReportingCurrency);
        var awaiting = items.Where(i => i.CostingStatus is CostingJobStatuses.ReadyForFinalization or CostingJobStatuses.AwaitingReview or CostingJobStatuses.Reopened)
            .OrderByDescending(i => i.LastCostUpdateUtc).Take(10).ToList();
        var loss = items.Where(i => i.MarginCategory == MarginCategories.Negative).OrderBy(i => i.GrossProfit ?? 0m).Take(10).ToList();
        var highVar = items.Where(i => i.VarianceOutcome == CostVarianceOutcomes.OverEstimate).OrderByDescending(i => i.CostVariancePercent ?? 0m).Take(10).ToList();
        var definitions = new List<string>
        {
            $"Reporting currency: {data.Settings.ReportingCurrency}; all aggregated amounts are reporting-currency converted values; unconverted entries are excluded and counted separately.",
            "Total estimated cost = approved estimate version totals in reporting currency; revised drafts and superseded versions are excluded.",
            "Total verified actual cost = converted verified/finalized non-reversed cost entries; finalized jobs use their frozen finalization cost for finalized totals.",
            $"WIP cost = verified actual cost accumulated on jobs that are not finalized; finalized jobs are excluded.",
            $"Revenue basis: {data.Settings.RevenueBasis}. Gross margin is revenue-basis profit / revenue for jobs where both revenue and complete cost are available; not a cash or net-profit measure.",
            "Loss-making jobs have negative gross margin; below-target jobs are profitable but below the configured target gross margin; unavailable margin jobs are excluded from margin totals.",
            "Cost drivers are converted verified/finalized entries grouped by classification, kind and category; percentages share total included converted cost.",
            "Rework/scrap costs include entries marked rework or with rework/scrap categories; only converted amounts are counted."
        };
        return Result<CostingOverviewView>.Ok(new CostingOverviewView(
            data.Settings.ReportingCurrency, data.Settings.RevenueBasis, data.Settings.TargetGrossMarginPercent,
            data.Settings.LowMarginThresholdPercent, activeJobs, computations.Count(c => c.ApprovedEstimateVersion is not null),
            computations.Count(c => c.CostingStatus is CostingJobStatuses.ReadyForFinalization or CostingJobStatuses.AwaitingReview),
            computations.Count(c => c.ActiveFinalization?.Status == FinalizationStatuses.Finalized),
            estimated, verified, finalized, wip, totalRevenue, margin,
            computations.Count(c => c.Profitability.MarginCategory == MarginCategories.Negative),
            computations.Count(c => c.Profitability.MarginCategory == MarginCategories.BelowTarget),
            computations.Count(c => c.Profitability.MarginCategory == MarginCategories.Unavailable),
            data.Entries.Count(e => e.EntryState == CostEntryStates.Provisional && e.ReversalOfEntryId is null),
            data.Entries.Count(e => e.EntryState != CostEntryStates.Reversed && e.ReversalOfEntryId is null && !e.ConvertedAmount.HasValue),
            data.OpenIssues.Count, reworkCost, scrapCost,
            varianceJobs.Count > 0 ? totalVar : null, varianceJobs.Count > 0 ? totalVarPct : null,
            awaiting, loss, highVar, orgBreakdown.Take(12).ToList(), definitions, clock.UtcNow));
    }
}
