// Module 09: EF Core implementation of the costing persistence port. Every
// query binds OrgId explicitly (fail-closed tenant scope); updates use the
// tracked-or-attach pattern and rowversion concurrency tokens.

using DentalLab.Application.Costing.Ports;
using DentalLab.Domain.Costing;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Costing.Stores;

public sealed class EfCostingStore(OperationsDbContext db) : ICostingStore
{
    private void ApplyUpdate<T>(DbSet<T> set, T incoming, Func<T, object> keySelector) where T : class
    {
        var key = keySelector(incoming);
        var tracked = set.Local.FirstOrDefault(e => Equals(keySelector(e), key));
        if (tracked is not null && !ReferenceEquals(tracked, incoming))
        {
            db.Entry(tracked).CurrentValues.SetValues(incoming);
            if (db.Entry(tracked).State == EntityState.Unchanged) db.Entry(tracked).State = EntityState.Modified;
        }
        else if (db.Entry(incoming).State == EntityState.Detached) set.Update(incoming);
    }

    // Settings
    public Task<CostingSettings?> GetSettingsAsync(Guid orgId, CancellationToken ct = default) =>
        db.CostingSettings.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrgId == orgId, ct);
    public Task AddSettingsAsync(CostingSettings row, CancellationToken ct = default) { db.CostingSettings.Add(row); return Task.CompletedTask; }
    public Task UpdateSettingsAsync(CostingSettings row, CancellationToken ct = default) { ApplyUpdate(db.CostingSettings, row, x => x.OrgId); return Task.CompletedTask; }

    // Categories
    public Task<List<CostCategory>> ListCategoriesAsync(Guid orgId, CancellationToken ct = default) =>
        db.CostCategories.IgnoreQueryFilters().Where(x => x.OrgId == orgId).OrderBy(x => x.SortOrder).ThenBy(x => x.Code).ToListAsync(ct);
    public Task<CostCategory?> GetCategoryAsync(Guid orgId, Guid categoryId, CancellationToken ct = default) =>
        db.CostCategories.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrgId == orgId && x.CategoryId == categoryId, ct);
    public Task<CostCategory?> GetCategoryByCodeAsync(Guid orgId, string code, CancellationToken ct = default) =>
        db.CostCategories.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrgId == orgId && x.Code == code, ct);
    public Task AddCategoryAsync(CostCategory row, CancellationToken ct = default) { db.CostCategories.Add(row); return Task.CompletedTask; }
    public Task UpdateCategoryAsync(CostCategory row, CancellationToken ct = default) { ApplyUpdate(db.CostCategories, row, x => x.CategoryId); return Task.CompletedTask; }

    // Policies
    public Task<List<CostPolicy>> ListPoliciesAsync(Guid orgId, string? code = null, CancellationToken ct = default)
    {
        var q = db.CostPolicies.IgnoreQueryFilters().Where(x => x.OrgId == orgId);
        if (!string.IsNullOrWhiteSpace(code)) q = q.Where(x => x.Code == code);
        return q.OrderBy(x => x.Code).ThenByDescending(x => x.Version).ToListAsync(ct);
    }
    public Task<CostPolicy?> GetPolicyAsync(Guid orgId, Guid policyId, CancellationToken ct = default) =>
        db.CostPolicies.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrgId == orgId && x.PolicyId == policyId, ct);
    public Task<CostPolicy?> GetActivePublishedPolicyAsync(Guid orgId, CancellationToken ct = default) =>
        db.CostPolicies.IgnoreQueryFilters().Where(x => x.OrgId == orgId && x.Status == CostingStatuses.Published)
            .OrderByDescending(x => x.EffectiveFrom).ThenByDescending(x => x.Version).FirstOrDefaultAsync(ct);
    public Task<CostPolicy?> GetLatestPolicyByCodeAsync(Guid orgId, string code, CancellationToken ct = default) =>
        db.CostPolicies.IgnoreQueryFilters().Where(x => x.OrgId == orgId && x.Code == code)
            .OrderByDescending(x => x.Version).FirstOrDefaultAsync(ct);
    public Task AddPolicyAsync(CostPolicy row, CancellationToken ct = default) { db.CostPolicies.Add(row); return Task.CompletedTask; }
    public Task UpdatePolicyAsync(CostPolicy row, CancellationToken ct = default) { ApplyUpdate(db.CostPolicies, row, x => x.PolicyId); return Task.CompletedTask; }

    // Rates
    public Task<List<CostRate>> ListRatesAsync(Guid orgId, CancellationToken ct = default) =>
        db.CostRates.IgnoreQueryFilters().Where(x => x.OrgId == orgId).OrderBy(x => x.RateType).ThenBy(x => x.Name).ThenBy(x => x.Version).ToListAsync(ct);
    public Task<CostRate?> GetRateAsync(Guid orgId, Guid rateId, CancellationToken ct = default) =>
        db.CostRates.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrgId == orgId && x.RateId == rateId, ct);
    public Task<CostRate?> FindEffectiveRateAsync(Guid orgId, string rateType, string scopeType, Guid? resourceId, DateOnly effectiveDate, CancellationToken ct = default) =>
        db.CostRates.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId && x.RateType == rateType
            && x.ScopeType == scopeType && x.ResourceId == resourceId && x.Status == CostingStatuses.Published
            && x.EffectiveFrom <= effectiveDate && (x.EffectiveTo == null || x.EffectiveTo >= effectiveDate))
            .OrderByDescending(x => x.Version).ThenByDescending(x => x.EffectiveFrom).FirstOrDefaultAsync(ct);
    public Task<List<CostRate>> FindOverlappingRatesAsync(Guid orgId, string rateType, string scopeType, Guid? resourceId,
        DateOnly effectiveFrom, DateOnly? effectiveTo, Guid? excludeRateId, CancellationToken ct = default)
    {
        var end = effectiveTo ?? DateOnly.MaxValue;
        return db.CostRates.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId && x.RateType == rateType
            && x.ScopeType == scopeType && x.ResourceId == resourceId && x.Status == CostingStatuses.Published
            && (excludeRateId == null || x.RateId != excludeRateId)
            && x.EffectiveFrom <= end && (x.EffectiveTo == null || x.EffectiveTo >= effectiveFrom)).ToListAsync(ct);
    }
    public async Task<int> MaxRateVersionAsync(Guid orgId, string rateType, string scopeType, Guid? resourceId, CancellationToken ct = default) =>
        (await db.CostRates.IgnoreQueryFilters().Where(x => x.OrgId == orgId && x.RateType == rateType
            && x.ScopeType == scopeType && x.ResourceId == resourceId).MaxAsync(x => (int?)x.Version, ct)) ?? 0;
    public Task AddRateAsync(CostRate row, CancellationToken ct = default) { db.CostRates.Add(row); return Task.CompletedTask; }
    public Task UpdateRateAsync(CostRate row, CancellationToken ct = default) { ApplyUpdate(db.CostRates, row, x => x.RateId); return Task.CompletedTask; }

    // Exchange rates
    public Task<List<ExchangeRate>> ListExchangeRatesAsync(Guid orgId, CancellationToken ct = default) =>
        db.ExchangeRates.IgnoreQueryFilters().Where(x => x.OrgId == orgId).OrderBy(x => x.FromCurrency).ThenBy(x => x.ToCurrency).ThenByDescending(x => x.EffectiveDate).ToListAsync(ct);
    public Task<ExchangeRate?> GetExchangeRateAsync(Guid orgId, Guid exchangeRateId, CancellationToken ct = default) =>
        db.ExchangeRates.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrgId == orgId && x.ExchangeRateId == exchangeRateId, ct);
    public Task<ExchangeRate?> FindEffectiveExchangeRateAsync(Guid orgId, string fromCurrency, string toCurrency, DateOnly effectiveDate, CancellationToken ct = default) =>
        db.ExchangeRates.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId && x.FromCurrency == fromCurrency
            && x.ToCurrency == toCurrency && x.Status == CostingStatuses.Approved && x.EffectiveDate <= effectiveDate)
            .OrderByDescending(x => x.EffectiveDate).ThenByDescending(x => x.Version).FirstOrDefaultAsync(ct);
    public async Task<int> NextExchangeRateVersionAsync(Guid orgId, string fromCurrency, string toCurrency, DateOnly effectiveDate, CancellationToken ct = default) =>
        ((await db.ExchangeRates.IgnoreQueryFilters().Where(x => x.OrgId == orgId && x.FromCurrency == fromCurrency
            && x.ToCurrency == toCurrency && x.EffectiveDate == effectiveDate).MaxAsync(x => (int?)x.Version, ct)) ?? 0) + 1;
    public Task AddExchangeRateAsync(ExchangeRate row, CancellationToken ct = default) { db.ExchangeRates.Add(row); return Task.CompletedTask; }
    public Task UpdateExchangeRateAsync(ExchangeRate row, CancellationToken ct = default) { ApplyUpdate(db.ExchangeRates, row, x => x.ExchangeRateId); return Task.CompletedTask; }

    // Estimates
    public Task<List<CostEstimate>> ListEstimatesAsync(Guid orgId, Guid? caseId = null, CancellationToken ct = default)
    {
        var q = db.CostEstimates.IgnoreQueryFilters().Where(x => x.OrgId == orgId);
        if (caseId.HasValue) q = q.Where(x => x.CaseId == caseId);
        return q.OrderByDescending(x => x.UpdatedAtUtc).ToListAsync(ct);
    }
    public Task<CostEstimate?> GetEstimateAsync(Guid orgId, Guid estimateId, CancellationToken ct = default) =>
        db.CostEstimates.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrgId == orgId && x.EstimateId == estimateId, ct);
    public Task<CostEstimate?> FindEstimateByOpKeyAsync(Guid orgId, string opKey, CancellationToken ct = default) =>
        db.CostEstimates.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == orgId && x.IdempotencyKey == opKey, ct);
    public Task AddEstimateAsync(CostEstimate row, CancellationToken ct = default) { db.CostEstimates.Add(row); return Task.CompletedTask; }
    public Task UpdateEstimateAsync(CostEstimate row, CancellationToken ct = default) { ApplyUpdate(db.CostEstimates, row, x => x.EstimateId); return Task.CompletedTask; }
    public Task<List<CostEstimateVersion>> ListEstimateVersionsAsync(Guid orgId, Guid estimateId, CancellationToken ct = default) =>
        db.CostEstimateVersions.IgnoreQueryFilters().Where(x => x.OrgId == orgId && x.EstimateId == estimateId).OrderByDescending(x => x.VersionNumber).ToListAsync(ct);
    public Task<CostEstimateVersion?> GetEstimateVersionAsync(Guid orgId, Guid estimateVersionId, CancellationToken ct = default) =>
        db.CostEstimateVersions.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrgId == orgId && x.EstimateVersionId == estimateVersionId, ct);
    public Task AddEstimateVersionAsync(CostEstimateVersion row, CancellationToken ct = default) { db.CostEstimateVersions.Add(row); return Task.CompletedTask; }
    public Task UpdateEstimateVersionAsync(CostEstimateVersion row, CancellationToken ct = default) { ApplyUpdate(db.CostEstimateVersions, row, x => x.EstimateVersionId); return Task.CompletedTask; }
    public Task<List<CostEstimateLine>> ListEstimateLinesAsync(Guid orgId, Guid estimateVersionId, CancellationToken ct = default) =>
        db.CostEstimateLines.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId && x.EstimateVersionId == estimateVersionId).OrderBy(x => x.SortOrder).ToListAsync(ct);
    public Task AddEstimateLinesAsync(IEnumerable<CostEstimateLine> rows, CancellationToken ct = default) { db.CostEstimateLines.AddRange(rows); return Task.CompletedTask; }
    public async Task RemoveEstimateLinesAsync(Guid orgId, Guid estimateVersionId, CancellationToken ct = default)
    {
        var rows = await db.CostEstimateLines.IgnoreQueryFilters().Where(x => x.OrgId == orgId && x.EstimateVersionId == estimateVersionId).ToListAsync(ct);
        if (rows.Count > 0) db.CostEstimateLines.RemoveRange(rows);
    }

    // Cost entries
    public Task<List<CostEntry>> ListCostEntriesAsync(Guid orgId, Guid? caseId = null, CancellationToken ct = default)
    {
        var q = db.CostEntries.IgnoreQueryFilters().Where(x => x.OrgId == orgId);
        if (caseId.HasValue) q = q.Where(x => x.CaseId == caseId);
        return q.OrderByDescending(x => x.RecordedAtUtc).ToListAsync(ct);
    }
    public Task<CostEntry?> GetCostEntryAsync(Guid orgId, Guid entryId, CancellationToken ct = default) =>
        db.CostEntries.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrgId == orgId && x.EntryId == entryId, ct);
    public Task<CostEntry?> FindCostEntryByIdempotencyKeyAsync(Guid orgId, string key, CancellationToken ct = default) =>
        db.CostEntries.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == orgId && x.IdempotencyKey == key, ct);
    public Task AddCostEntryAsync(CostEntry row, CancellationToken ct = default) { db.CostEntries.Add(row); return Task.CompletedTask; }
    public Task UpdateCostEntryAsync(CostEntry row, CancellationToken ct = default) { ApplyUpdate(db.CostEntries, row, x => x.EntryId); return Task.CompletedTask; }
    public Task<List<CostEntryHistory>> ListEntryHistoryAsync(Guid orgId, Guid entryId, CancellationToken ct = default) =>
        db.CostEntryHistories.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId && x.EntryId == entryId).OrderBy(x => x.OccurredAtUtc).ToListAsync(ct);
    public Task AddEntryHistoryAsync(CostEntryHistory row, CancellationToken ct = default) { db.CostEntryHistories.Add(row); return Task.CompletedTask; }

    // Labor
    public Task<List<LaborEntry>> ListLaborEntriesAsync(Guid orgId, Guid? caseId = null, CancellationToken ct = default)
    {
        var q = db.LaborEntries.IgnoreQueryFilters().Where(x => x.OrgId == orgId);
        if (caseId.HasValue) q = q.Where(x => x.CaseId == caseId);
        return q.OrderByDescending(x => x.CreatedAtUtc).ToListAsync(ct);
    }
    public Task<LaborEntry?> GetLaborEntryAsync(Guid orgId, Guid laborEntryId, CancellationToken ct = default) =>
        db.LaborEntries.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrgId == orgId && x.LaborEntryId == laborEntryId, ct);
    public Task<LaborEntry?> FindLaborEntryByOpKeyAsync(Guid orgId, string opKey, CancellationToken ct = default) =>
        db.LaborEntries.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == orgId && x.OpKey == opKey, ct);
    public Task<List<LaborEntry>> ListOverlappingLaborAsync(Guid orgId, Guid technicianMembershipId, DateTimeOffset startUtc, DateTimeOffset endUtc, Guid? excludeEntryId, CancellationToken ct = default) =>
        db.LaborEntries.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId && x.TechnicianMembershipId == technicianMembershipId
            && (x.Status == LaborEntryStatuses.PendingApproval || x.Status == LaborEntryStatuses.Approved || x.Status == LaborEntryStatuses.Adjusted)
            && (excludeEntryId == null || x.LaborEntryId != excludeEntryId)
            && x.StartAtUtc < endUtc && x.EndAtUtc > startUtc).ToListAsync(ct);
    public Task AddLaborEntryAsync(LaborEntry row, CancellationToken ct = default) { db.LaborEntries.Add(row); return Task.CompletedTask; }
    public Task UpdateLaborEntryAsync(LaborEntry row, CancellationToken ct = default) { ApplyUpdate(db.LaborEntries, row, x => x.LaborEntryId); return Task.CompletedTask; }

    // Equipment usage / batches
    public Task<List<EquipmentUsageEntry>> ListEquipmentUsageAsync(Guid orgId, Guid? caseId = null, CancellationToken ct = default)
    {
        var q = db.EquipmentUsageEntries.IgnoreQueryFilters().Where(x => x.OrgId == orgId);
        if (caseId.HasValue) q = q.Where(x => x.CaseId == caseId);
        return q.OrderByDescending(x => x.CreatedAtUtc).ToListAsync(ct);
    }
    public Task<EquipmentUsageEntry?> GetEquipmentUsageAsync(Guid orgId, Guid usageId, CancellationToken ct = default) =>
        db.EquipmentUsageEntries.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrgId == orgId && x.UsageId == usageId, ct);
    public Task<EquipmentUsageEntry?> FindEquipmentUsageByOpKeyAsync(Guid orgId, string opKey, CancellationToken ct = default) =>
        db.EquipmentUsageEntries.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == orgId && x.OpKey == opKey, ct);
    public Task<List<EquipmentUsageEntry>> ListOverlappingEquipmentUsageAsync(Guid orgId, Guid equipmentId, DateTimeOffset startUtc, DateTimeOffset endUtc, Guid? excludeUsageId, CancellationToken ct = default) =>
        db.EquipmentUsageEntries.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId && x.EquipmentId == equipmentId
            && (x.Status == EquipmentUsageStatuses.PendingApproval || x.Status == EquipmentUsageStatuses.Approved || x.Status == EquipmentUsageStatuses.Adjusted)
            && (excludeUsageId == null || x.UsageId != excludeUsageId)
            && x.StartedAtUtc < endUtc && x.EndedAtUtc > startUtc).ToListAsync(ct);
    public Task AddEquipmentUsageAsync(EquipmentUsageEntry row, CancellationToken ct = default) { db.EquipmentUsageEntries.Add(row); return Task.CompletedTask; }
    public Task UpdateEquipmentUsageAsync(EquipmentUsageEntry row, CancellationToken ct = default) { ApplyUpdate(db.EquipmentUsageEntries, row, x => x.UsageId); return Task.CompletedTask; }
    public Task<List<SharedEquipmentBatch>> ListSharedBatchesAsync(Guid orgId, CancellationToken ct = default) =>
        db.SharedEquipmentBatches.IgnoreQueryFilters().Where(x => x.OrgId == orgId).OrderByDescending(x => x.CreatedAtUtc).ToListAsync(ct);
    public Task<SharedEquipmentBatch?> GetSharedBatchAsync(Guid orgId, Guid batchId, CancellationToken ct = default) =>
        db.SharedEquipmentBatches.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrgId == orgId && x.BatchId == batchId, ct);
    public Task<SharedEquipmentBatch?> FindSharedBatchByOpKeyAsync(Guid orgId, string opKey, CancellationToken ct = default) =>
        db.SharedEquipmentBatches.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == orgId && x.OpKey == opKey, ct);
    public Task AddSharedBatchAsync(SharedEquipmentBatch row, CancellationToken ct = default) { db.SharedEquipmentBatches.Add(row); return Task.CompletedTask; }
    public Task UpdateSharedBatchAsync(SharedEquipmentBatch row, CancellationToken ct = default) { ApplyUpdate(db.SharedEquipmentBatches, row, x => x.BatchId); return Task.CompletedTask; }
    public Task<List<SharedEquipmentBatchAllocation>> ListSharedBatchAllocationsAsync(Guid orgId, Guid? batchId = null, CancellationToken ct = default)
    {
        var q = db.SharedEquipmentBatchAllocations.IgnoreQueryFilters().Where(x => x.OrgId == orgId);
        if (batchId.HasValue) q = q.Where(x => x.BatchId == batchId);
        return q.OrderBy(x => x.CreatedAtUtc).ThenBy(x => x.AllocationId).ToListAsync(ct);
    }
    public Task AddSharedBatchAllocationsAsync(IEnumerable<SharedEquipmentBatchAllocation> rows, CancellationToken ct = default) { db.SharedEquipmentBatchAllocations.AddRange(rows); return Task.CompletedTask; }
    public Task UpdateSharedBatchAllocationAsync(SharedEquipmentBatchAllocation row, CancellationToken ct = default) { ApplyUpdate(db.SharedEquipmentBatchAllocations, row, x => x.AllocationId); return Task.CompletedTask; }

    // Overhead
    public Task<List<OverheadPolicy>> ListOverheadPoliciesAsync(Guid orgId, string? code = null, CancellationToken ct = default)
    {
        var q = db.OverheadPolicies.IgnoreQueryFilters().Where(x => x.OrgId == orgId);
        if (!string.IsNullOrWhiteSpace(code)) q = q.Where(x => x.Code == code);
        return q.OrderBy(x => x.Code).ThenByDescending(x => x.Version).ToListAsync(ct);
    }
    public Task<OverheadPolicy?> GetOverheadPolicyAsync(Guid orgId, Guid policyId, CancellationToken ct = default) =>
        db.OverheadPolicies.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrgId == orgId && x.PolicyId == policyId, ct);
    public Task<OverheadPolicy?> GetPublishedOverheadPolicyAsync(Guid orgId, Guid policyId, CancellationToken ct = default) =>
        db.OverheadPolicies.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == orgId && x.PolicyId == policyId && x.Status == CostingStatuses.Published, ct);
    public Task<OverheadPolicy?> GetLatestOverheadPolicyByCodeAsync(Guid orgId, string code, CancellationToken ct = default) =>
        db.OverheadPolicies.IgnoreQueryFilters().Where(x => x.OrgId == orgId && x.Code == code).OrderByDescending(x => x.Version).FirstOrDefaultAsync(ct);
    public Task AddOverheadPolicyAsync(OverheadPolicy row, CancellationToken ct = default) { db.OverheadPolicies.Add(row); return Task.CompletedTask; }
    public Task UpdateOverheadPolicyAsync(OverheadPolicy row, CancellationToken ct = default) { ApplyUpdate(db.OverheadPolicies, row, x => x.PolicyId); return Task.CompletedTask; }
    public Task<List<OverheadAllocation>> ListOverheadAllocationsAsync(Guid orgId, Guid? policyId = null, Guid? caseId = null, CancellationToken ct = default)
    {
        var q = db.OverheadAllocations.IgnoreQueryFilters().Where(x => x.OrgId == orgId);
        if (policyId.HasValue) q = q.Where(x => x.PolicyId == policyId);
        if (caseId.HasValue) q = q.Where(x => x.CaseId == caseId);
        return q.OrderByDescending(x => x.CreatedAtUtc).ToListAsync(ct);
    }
    public Task<OverheadAllocation?> GetOverheadAllocationAsync(Guid orgId, Guid allocationId, CancellationToken ct = default) =>
        db.OverheadAllocations.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrgId == orgId && x.AllocationId == allocationId, ct);
    public Task<List<OverheadAllocation>> FindOverheadAllocationsByRunKeyAsync(Guid orgId, string runKey, CancellationToken ct = default) =>
        db.OverheadAllocations.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId && x.RunKey == runKey).OrderBy(x => x.CreatedAtUtc).ToListAsync(ct);
    public Task<List<OverheadAllocation>> FindActiveOverheadAllocationsForPeriodAsync(Guid orgId, string categoryCode, DateOnly periodStart, DateOnly periodEnd, CancellationToken ct = default) =>
        db.OverheadAllocations.IgnoreQueryFilters().AsNoTracking().Where(x => x.OrgId == orgId && x.CategoryCode == categoryCode
            && x.Status == "Allocated" && x.PeriodStart <= periodEnd && x.PeriodEnd >= periodStart).ToListAsync(ct);
    public Task AddOverheadAllocationsAsync(IEnumerable<OverheadAllocation> rows, CancellationToken ct = default) { db.OverheadAllocations.AddRange(rows); return Task.CompletedTask; }
    public Task UpdateOverheadAllocationAsync(OverheadAllocation row, CancellationToken ct = default) { ApplyUpdate(db.OverheadAllocations, row, x => x.AllocationId); return Task.CompletedTask; }

    // Adjustments
    public Task<List<CostAdjustment>> ListAdjustmentsAsync(Guid orgId, Guid? caseId = null, string? status = null, CancellationToken ct = default)
    {
        var q = db.CostAdjustments.IgnoreQueryFilters().Where(x => x.OrgId == orgId);
        if (caseId.HasValue) q = q.Where(x => x.CaseId == caseId);
        if (!string.IsNullOrWhiteSpace(status)) q = q.Where(x => x.Status == status);
        return q.OrderByDescending(x => x.RequestedAtUtc).ToListAsync(ct);
    }
    public Task<CostAdjustment?> GetAdjustmentAsync(Guid orgId, Guid adjustmentId, CancellationToken ct = default) =>
        db.CostAdjustments.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrgId == orgId && x.AdjustmentId == adjustmentId, ct);
    public Task<CostAdjustment?> FindAdjustmentByOpKeyAsync(Guid orgId, string opKey, CancellationToken ct = default) =>
        db.CostAdjustments.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(x => x.OrgId == orgId && x.IdempotencyKey == opKey, ct);
    public Task AddAdjustmentAsync(CostAdjustment row, CancellationToken ct = default) { db.CostAdjustments.Add(row); return Task.CompletedTask; }
    public Task UpdateAdjustmentAsync(CostAdjustment row, CancellationToken ct = default) { ApplyUpdate(db.CostAdjustments, row, x => x.AdjustmentId); return Task.CompletedTask; }

    // Finalization
    public Task<List<JobCostFinalization>> ListFinalizationsAsync(Guid orgId, Guid? caseId = null, CancellationToken ct = default)
    {
        var q = db.JobCostFinalizations.IgnoreQueryFilters().Where(x => x.OrgId == orgId);
        if (caseId.HasValue) q = q.Where(x => x.CaseId == caseId);
        return q.OrderByDescending(x => x.Version).ToListAsync(ct);
    }
    public Task<JobCostFinalization?> GetFinalizationAsync(Guid orgId, Guid finalizationId, CancellationToken ct = default) =>
        db.JobCostFinalizations.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrgId == orgId && x.FinalizationId == finalizationId, ct);
    public Task<JobCostFinalization?> GetActiveFinalizationAsync(Guid orgId, Guid caseId, CancellationToken ct = default) =>
        db.JobCostFinalizations.IgnoreQueryFilters().Where(x => x.OrgId == orgId && x.CaseId == caseId
                && (x.Status == FinalizationStatuses.PendingApproval || x.Status == FinalizationStatuses.Finalized || x.Status == FinalizationStatuses.Reopened))
            .OrderByDescending(x => x.Version).FirstOrDefaultAsync(ct);
    public Task<JobCostFinalization?> GetPendingFinalizationAsync(Guid orgId, Guid caseId, CancellationToken ct = default) =>
        db.JobCostFinalizations.IgnoreQueryFilters().Where(x => x.OrgId == orgId && x.CaseId == caseId && x.Status == FinalizationStatuses.PendingApproval)
            .OrderByDescending(x => x.Version).FirstOrDefaultAsync(ct);
    public Task AddFinalizationAsync(JobCostFinalization row, CancellationToken ct = default) { db.JobCostFinalizations.Add(row); return Task.CompletedTask; }
    public Task UpdateFinalizationAsync(JobCostFinalization row, CancellationToken ct = default) { ApplyUpdate(db.JobCostFinalizations, row, x => x.FinalizationId); return Task.CompletedTask; }
    public Task<List<CostReopening>> ListReopeningsAsync(Guid orgId, Guid? caseId = null, CancellationToken ct = default)
    {
        var q = db.CostReopenings.IgnoreQueryFilters().Where(x => x.OrgId == orgId);
        if (caseId.HasValue) q = q.Where(x => x.CaseId == caseId);
        return q.OrderByDescending(x => x.ReopenedAtUtc).ToListAsync(ct);
    }
    public Task AddReopeningAsync(CostReopening row, CancellationToken ct = default) { db.CostReopenings.Add(row); return Task.CompletedTask; }

    // Issues / reconciliation
    public Task<List<CostDataIssue>> ListDataIssuesAsync(Guid orgId, string? status = null, Guid? caseId = null, CancellationToken ct = default)
    {
        var q = db.CostDataIssues.IgnoreQueryFilters().Where(x => x.OrgId == orgId);
        if (!string.IsNullOrWhiteSpace(status)) q = q.Where(x => x.Status == status);
        if (caseId.HasValue) q = q.Where(x => x.CaseId == caseId);
        return q.OrderByDescending(x => x.DetectedAtUtc).ToListAsync(ct);
    }
    public Task<CostDataIssue?> GetDataIssueAsync(Guid orgId, Guid issueId, CancellationToken ct = default) =>
        db.CostDataIssues.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrgId == orgId && x.IssueId == issueId, ct);
    public Task<CostDataIssue?> FindOpenDataIssueAsync(Guid orgId, Guid? caseId, string sourceModule, string sourceRecordType, Guid? sourceRecordId, string category, CancellationToken ct = default) =>
        db.CostDataIssues.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrgId == orgId && x.CaseId == caseId
            && x.SourceModule == sourceModule && x.SourceRecordType == sourceRecordType
            && x.SourceRecordId == sourceRecordId && x.Category == category && x.Status == CostIssueStatuses.Open, ct);
    public Task AddDataIssueAsync(CostDataIssue row, CancellationToken ct = default) { db.CostDataIssues.Add(row); return Task.CompletedTask; }
    public Task UpdateDataIssueAsync(CostDataIssue row, CancellationToken ct = default) { ApplyUpdate(db.CostDataIssues, row, x => x.IssueId); return Task.CompletedTask; }
    public Task<List<CostReconciliation>> ListReconciliationsAsync(Guid orgId, Guid? caseId = null, CancellationToken ct = default)
    {
        var q = db.CostReconciliations.IgnoreQueryFilters().Where(x => x.OrgId == orgId);
        if (caseId.HasValue) q = q.Where(x => x.CaseId == caseId);
        return q.OrderByDescending(x => x.CheckedAtUtc).ToListAsync(ct);
    }
    public Task AddReconciliationAsync(CostReconciliation row, CancellationToken ct = default) { db.CostReconciliations.Add(row); return Task.CompletedTask; }
}
