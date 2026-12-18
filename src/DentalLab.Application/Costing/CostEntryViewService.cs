// Module 09: shared cost-entry read projection (traceable source/currency/state).

using DentalLab.Application.Common;
using DentalLab.Application.Costing.Ports;
using DentalLab.Domain.Costing;

namespace DentalLab.Application.Costing;

public static class CostingViewMaps
{
    public static JobCostFinalizationView ToFinalizationView(
        JobCostFinalization f, string caseNumber, IReadOnlyDictionary<Guid, string> memberNames)
    {
        var entryIds = System.Text.Json.JsonSerializer.Deserialize<List<Guid>>(f.CostEntryIdsJson ?? "[]",
            new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web)) ?? [];
        var breakdown = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, decimal>>(f.ComponentBreakdownJson ?? "{}",
            new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web)) ?? new();
        return new JobCostFinalizationView(
            f.FinalizationId, f.CaseId, caseNumber, f.Version, f.Status, f.ReportingCurrency,
            f.RevenueBasis, f.TotalCost, f.DirectCost, f.IndirectCost, f.RevenueAmount, f.GrossProfit,
            f.GrossMarginPercent, f.VariableCost, f.ContributionMargin, f.Completeness,
            f.OutstandingExclusions, entryIds, breakdown, f.SnapshotJson, f.SupersedesFinalizationId,
            f.RequestedByMembershipId, memberNames.TryGetValue(f.RequestedByMembershipId, out var rn) ? rn : null,
            f.RequestedAtUtc, f.DecidedByMembershipId,
            f.DecidedByMembershipId is { } db && memberNames.TryGetValue(db, out var dn) ? dn : null,
            f.DecidedAtUtc, f.DecisionNote, f.ReopenedByMembershipId,
            f.ReopenedByMembershipId is { } rb && memberNames.TryGetValue(rb, out var rbn) ? rbn : null,
            f.ReopenedAtUtc, f.ReopenReason,
            Convert.ToBase64String(f.RowVersion ?? []));
    }
}

public sealed class CostEntryViewService(ICostingStore store, ICostingSourceReader reader)
{
    public async Task<IReadOnlyList<CostEntryView>> BuildAsync(
        Guid orgId, IReadOnlyList<CostEntry> entries, CancellationToken ct = default)
    {
        if (entries.Count == 0) return [];
        var categories = await store.ListCategoriesAsync(orgId, ct);
        var categoryNames = categories.ToDictionary(c => c.CategoryId, c => c.Name);
        var memberIds = entries.Where(e => e.RecordedByMembershipId.HasValue).Select(e => e.RecordedByMembershipId!.Value).Distinct().ToList();
        var names = await reader.GetMemberNamesAsync(orgId, memberIds, ct);
        var caseIds = entries.Where(e => e.CaseId.HasValue).Select(e => e.CaseId!.Value).Distinct().ToList();
        var caseNumbers = await reader.GetCaseNumbersAsync(orgId, caseIds, ct);
        var equipmentIds = entries.Where(e => e.EquipmentId.HasValue).Select(e => e.EquipmentId!.Value).Distinct().ToList();
        var equipmentNames = await reader.GetEquipmentNamesAsync(orgId, equipmentIds, ct);
        return entries.Select(e => new CostEntryView(
            e.EntryId, e.BranchId, e.CaseId,
            e.CaseId.HasValue && caseNumbers.TryGetValue(e.CaseId.Value, out var cn) ? cn : null,
            e.CaseLineId, e.ProductionTaskId, e.ProductionOperationId, e.WorkcenterId,
            e.EquipmentId,
            e.EquipmentId.HasValue && equipmentNames.TryGetValue(e.EquipmentId.Value, out var en) ? en : null,
            e.TechnicianMembershipId, e.CostCategoryId, e.CategoryCode,
            categoryNames.TryGetValue(e.CostCategoryId, out var catName) ? catName : e.CategoryCode,
            e.Classification, e.CostKind, e.SourceModule, e.SourceRecordType, e.SourceRecordId,
            e.SourceReference, e.IdempotencyKey, e.Description, e.Quantity, e.Unit, e.UnitRate,
            e.OriginalAmount, e.OriginalCurrency, e.ExchangeRate, e.ExchangeRateId, e.ExchangeRateDate,
            e.ConvertedAmount, e.ReportingCurrency, e.RateId, e.RateVersion, e.CostPolicyId,
            e.CostPolicyVersion, e.EntryState, e.IsAllocation, e.IsAdjustment, e.IsRework, e.IsManual,
            e.ReversalOfEntryId, e.ReversedByEntryId, e.RelatedNonconformanceId, e.RelatedCapaActionId,
            e.RelatedInspectionId, e.EffectiveDate, e.RecordedAtUtc, e.RecordedByMembershipId,
            e.RecordedByMembershipId is { } mid && names.TryGetValue(mid, out var mn) ? mn : null,
            e.CalculationSnapshotJson, e.Notes, RowVersionCodec.ToToken(e.RowVersion))).ToList();
    }
}
