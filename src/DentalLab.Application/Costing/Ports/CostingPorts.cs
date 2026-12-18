// Module 09: persistence and owning-module source ports. Application owns
// these seams; Infrastructure implements EF queries and read-only validation
// against owning modules. No direct cross-module writes.

using DentalLab.Domain.Costing;

namespace DentalLab.Application.Costing.Ports;

public sealed record CostingCaseLineFact(
    Guid CaseLineId, Guid CatalogItemId, string? ItemCode, string? ItemName, string Category,
    string Tooth, string Shade, string? Material, int Quantity, decimal? SnapshotUnitPrice,
    string? SnapshotCurrency, string Status, DateTimeOffset CreatedAtUtc);

public sealed record CostingCaseFact(
    Guid CaseId, Guid OrgId, string CaseNumber, Guid ClinicId, string ClinicName,
    Guid? BranchId, string Status, DateOnly? DueDate, DateTimeOffset? AcceptedAtUtc,
    DateTimeOffset CreatedAtUtc, IReadOnlyList<CostingCaseLineFact> Lines,
    int TotalTasks, int OpenTasks, int InProgressTasks, int BlockedTasks, int CompletedTasks,
    int ReworkTasks, int OpenNonconformanceCount);

public sealed record CostingTaskFact(
    Guid TaskId, Guid CaseId, string Title, string Status, bool IsRework,
    Guid? SourceInspectionId, Guid? ParentTaskId);

public sealed record CostingOperationFact(
    Guid OperationId, Guid TaskId, Guid CaseId, string Type, string Status,
    Guid? EquipmentId, Guid? OperatorMembershipId, DateTimeOffset? StartedAtUtc,
    DateTimeOffset? CompletedAtUtc, DateTimeOffset CreatedAtUtc);

public sealed record CostingMaterialConsumptionFact(
    Guid TransactionId, Guid IssueId, Guid OrgId, Guid? BranchId, Guid? CaseId, Guid? TaskId,
    Guid? ItemId, string ItemSku, string ItemName, string ItemCategory, string? ItemUnit,
    decimal Quantity, string Unit, string Kind, DateTimeOffset OccurredAtUtc,
    DateOnly EffectiveDate, bool IsRework, Guid? RelatedInspectionId,
    Guid? RelatedNonconformanceId, string? LotNumber, Guid? LotId, Guid? LocationId,
    string? IssueReference, string? TaskTitle, string ValuationMethod,
    Guid? ValuationMovementId, decimal? UnitCost, string? CostCurrency,
    string CalculationBasis);

public sealed record CostingInvoiceFact(
    Guid InvoiceId, string InvoiceNumber, Guid CaseId, string CaseNumber, Guid ClinicId,
    string Currency, decimal Subtotal, decimal DiscountAmount, decimal Total, string Status,
    DateTimeOffset? IssuedAtUtc, DateTimeOffset CreatedAtUtc, decimal PaidAmount);

public sealed record CostingCapaActionFact(
    Guid ActionId, Guid CapaId, string? CapaReference, string Title, Guid? CaseId,
    string Status);

public sealed record CostingNonconformanceFact(
    Guid NcrId, Guid CaseId, Guid? BranchId, string Title, string Status);

public sealed record CostingShipmentFact(
    Guid ShipmentId, string ShipmentNumber, Guid CaseId, string Status,
    DateTimeOffset? DeliveredAtUtc);

public sealed record CostingEquipmentFact(
    Guid EquipmentId, string Name, string? Category, string Status);

public sealed record CostingWorkcenterFact(Guid WorkcellId, string Name, Guid? BranchId);

public interface ICostingSourceReader
{
    Task<List<CostingCaseFact>> ListCasesAsync(
        Guid orgId, string? query, Guid? clinicId, string? caseStatus, string? productCategory,
        DateOnly? createdFrom, DateOnly? createdTo, CancellationToken ct = default);
    Task<CostingCaseFact?> GetCaseAsync(Guid orgId, Guid caseId, CancellationToken ct = default);
    Task<CostingTaskFact?> GetTaskAsync(Guid orgId, Guid taskId, CancellationToken ct = default);
    Task<CostingOperationFact?> GetOperationAsync(Guid orgId, Guid operationId, CancellationToken ct = default);
    Task<List<CostingOperationFact>> ListOperationsAsync(
        Guid orgId, DateOnly fromDate, DateOnly toDate, CancellationToken ct = default);
    Task<CostingEquipmentFact?> GetEquipmentAsync(Guid orgId, Guid equipmentId, CancellationToken ct = default);
    Task<List<CostingEquipmentFact>> ListEquipmentAsync(Guid orgId, CancellationToken ct = default);
    Task<CostingWorkcenterFact?> GetWorkcenterAsync(Guid orgId, Guid workcellId, CancellationToken ct = default);
    Task<List<CostingWorkcenterFact>> ListWorkcentersAsync(Guid orgId, CancellationToken ct = default);
    Task<List<CostingMaterialConsumptionFact>> ListMaterialConsumptionAsync(
        Guid orgId, Guid? caseId, CancellationToken ct = default);
    Task<List<CostingInvoiceFact>> ListInvoicesAsync(
        Guid orgId, Guid? caseId, Guid? clinicId, CancellationToken ct = default);
    Task<CostingCapaActionFact?> GetCapaActionAsync(Guid orgId, Guid actionId, CancellationToken ct = default);
    Task<CostingNonconformanceFact?> GetNonconformanceAsync(Guid orgId, Guid ncrId, CancellationToken ct = default);
    Task<CostingShipmentFact?> GetShipmentAsync(Guid orgId, Guid shipmentId, CancellationToken ct = default);
    Task<bool> IsActiveMemberAsync(Guid orgId, Guid membershipId, CancellationToken ct = default);
    Task<List<Guid>> ListMemberIdsByPermissionAsync(Guid orgId, string permission, CancellationToken ct = default);
    Task<Guid?> GetUserIdForMembershipAsync(Guid orgId, Guid membershipId, CancellationToken ct = default);
    Task<Dictionary<Guid, string>> GetCaseNumbersAsync(
        Guid orgId, IReadOnlyCollection<Guid> caseIds, CancellationToken ct = default);
    Task<Dictionary<Guid, string>> GetMemberNamesAsync(
        Guid orgId, IReadOnlyCollection<Guid> membershipIds, CancellationToken ct = default);
    Task<Dictionary<Guid, string>> GetWorkcenterNamesAsync(
        Guid orgId, IReadOnlyCollection<Guid> workcenterIds, CancellationToken ct = default);
    Task<Dictionary<Guid, string>> GetEquipmentNamesAsync(
        Guid orgId, IReadOnlyCollection<Guid> equipmentIds, CancellationToken ct = default);
}

public interface ICostingStore
{
    // Settings
    Task<CostingSettings?> GetSettingsAsync(Guid orgId, CancellationToken ct = default);
    Task AddSettingsAsync(CostingSettings row, CancellationToken ct = default);
    Task UpdateSettingsAsync(CostingSettings row, CancellationToken ct = default);

    // Categories
    Task<List<CostCategory>> ListCategoriesAsync(Guid orgId, CancellationToken ct = default);
    Task<CostCategory?> GetCategoryAsync(Guid orgId, Guid categoryId, CancellationToken ct = default);
    Task<CostCategory?> GetCategoryByCodeAsync(Guid orgId, string code, CancellationToken ct = default);
    Task AddCategoryAsync(CostCategory row, CancellationToken ct = default);
    Task UpdateCategoryAsync(CostCategory row, CancellationToken ct = default);

    // Policies
    Task<List<CostPolicy>> ListPoliciesAsync(Guid orgId, string? code = null, CancellationToken ct = default);
    Task<CostPolicy?> GetPolicyAsync(Guid orgId, Guid policyId, CancellationToken ct = default);
    Task<CostPolicy?> GetActivePublishedPolicyAsync(Guid orgId, CancellationToken ct = default);
    Task<CostPolicy?> GetLatestPolicyByCodeAsync(Guid orgId, string code, CancellationToken ct = default);
    Task AddPolicyAsync(CostPolicy row, CancellationToken ct = default);
    Task UpdatePolicyAsync(CostPolicy row, CancellationToken ct = default);

    // Rates
    Task<List<CostRate>> ListRatesAsync(Guid orgId, CancellationToken ct = default);
    Task<CostRate?> GetRateAsync(Guid orgId, Guid rateId, CancellationToken ct = default);
    Task<CostRate?> FindEffectiveRateAsync(
        Guid orgId, string rateType, string scopeType, Guid? resourceId, DateOnly effectiveDate,
        CancellationToken ct = default);
    Task<List<CostRate>> FindOverlappingRatesAsync(
        Guid orgId, string rateType, string scopeType, Guid? resourceId,
        DateOnly effectiveFrom, DateOnly? effectiveTo, Guid? excludeRateId, CancellationToken ct = default);
    Task<int> MaxRateVersionAsync(
        Guid orgId, string rateType, string scopeType, Guid? resourceId, CancellationToken ct = default);
    Task AddRateAsync(CostRate row, CancellationToken ct = default);
    Task UpdateRateAsync(CostRate row, CancellationToken ct = default);

    // Exchange rates
    Task<List<ExchangeRate>> ListExchangeRatesAsync(Guid orgId, CancellationToken ct = default);
    Task<ExchangeRate?> GetExchangeRateAsync(Guid orgId, Guid exchangeRateId, CancellationToken ct = default);
    Task<ExchangeRate?> FindEffectiveExchangeRateAsync(
        Guid orgId, string fromCurrency, string toCurrency, DateOnly effectiveDate, CancellationToken ct = default);
    Task<int> NextExchangeRateVersionAsync(
        Guid orgId, string fromCurrency, string toCurrency, DateOnly effectiveDate, CancellationToken ct = default);
    Task AddExchangeRateAsync(ExchangeRate row, CancellationToken ct = default);
    Task UpdateExchangeRateAsync(ExchangeRate row, CancellationToken ct = default);

    // Estimates
    Task<List<CostEstimate>> ListEstimatesAsync(Guid orgId, Guid? caseId = null, CancellationToken ct = default);
    Task<CostEstimate?> GetEstimateAsync(Guid orgId, Guid estimateId, CancellationToken ct = default);
    Task<CostEstimate?> FindEstimateByOpKeyAsync(Guid orgId, string opKey, CancellationToken ct = default);
    Task AddEstimateAsync(CostEstimate row, CancellationToken ct = default);
    Task UpdateEstimateAsync(CostEstimate row, CancellationToken ct = default);
    Task<List<CostEstimateVersion>> ListEstimateVersionsAsync(Guid orgId, Guid estimateId, CancellationToken ct = default);
    Task<CostEstimateVersion?> GetEstimateVersionAsync(Guid orgId, Guid estimateVersionId, CancellationToken ct = default);
    Task AddEstimateVersionAsync(CostEstimateVersion row, CancellationToken ct = default);
    Task UpdateEstimateVersionAsync(CostEstimateVersion row, CancellationToken ct = default);
    Task<List<CostEstimateLine>> ListEstimateLinesAsync(Guid orgId, Guid estimateVersionId, CancellationToken ct = default);
    Task AddEstimateLinesAsync(IEnumerable<CostEstimateLine> rows, CancellationToken ct = default);
    Task RemoveEstimateLinesAsync(Guid orgId, Guid estimateVersionId, CancellationToken ct = default);

    // Cost entries
    Task<List<CostEntry>> ListCostEntriesAsync(Guid orgId, Guid? caseId = null, CancellationToken ct = default);
    Task<CostEntry?> GetCostEntryAsync(Guid orgId, Guid entryId, CancellationToken ct = default);
    Task<CostEntry?> FindCostEntryByIdempotencyKeyAsync(Guid orgId, string key, CancellationToken ct = default);
    Task AddCostEntryAsync(CostEntry row, CancellationToken ct = default);
    Task UpdateCostEntryAsync(CostEntry row, CancellationToken ct = default);
    Task<List<CostEntryHistory>> ListEntryHistoryAsync(Guid orgId, Guid entryId, CancellationToken ct = default);
    Task AddEntryHistoryAsync(CostEntryHistory row, CancellationToken ct = default);

    // Labor entries
    Task<List<LaborEntry>> ListLaborEntriesAsync(Guid orgId, Guid? caseId = null, CancellationToken ct = default);
    Task<LaborEntry?> GetLaborEntryAsync(Guid orgId, Guid laborEntryId, CancellationToken ct = default);
    Task<LaborEntry?> FindLaborEntryByOpKeyAsync(Guid orgId, string opKey, CancellationToken ct = default);
    Task<List<LaborEntry>> ListOverlappingLaborAsync(
        Guid orgId, Guid technicianMembershipId, DateTimeOffset startUtc, DateTimeOffset endUtc,
        Guid? excludeEntryId, CancellationToken ct = default);
    Task AddLaborEntryAsync(LaborEntry row, CancellationToken ct = default);
    Task UpdateLaborEntryAsync(LaborEntry row, CancellationToken ct = default);

    // Equipment usage + shared batches
    Task<List<EquipmentUsageEntry>> ListEquipmentUsageAsync(Guid orgId, Guid? caseId = null, CancellationToken ct = default);
    Task<EquipmentUsageEntry?> GetEquipmentUsageAsync(Guid orgId, Guid usageId, CancellationToken ct = default);
    Task<EquipmentUsageEntry?> FindEquipmentUsageByOpKeyAsync(Guid orgId, string opKey, CancellationToken ct = default);
    Task<List<EquipmentUsageEntry>> ListOverlappingEquipmentUsageAsync(
        Guid orgId, Guid equipmentId, DateTimeOffset startUtc, DateTimeOffset endUtc,
        Guid? excludeUsageId, CancellationToken ct = default);
    Task AddEquipmentUsageAsync(EquipmentUsageEntry row, CancellationToken ct = default);
    Task UpdateEquipmentUsageAsync(EquipmentUsageEntry row, CancellationToken ct = default);
    Task<List<SharedEquipmentBatch>> ListSharedBatchesAsync(Guid orgId, CancellationToken ct = default);
    Task<SharedEquipmentBatch?> GetSharedBatchAsync(Guid orgId, Guid batchId, CancellationToken ct = default);
    Task<SharedEquipmentBatch?> FindSharedBatchByOpKeyAsync(Guid orgId, string opKey, CancellationToken ct = default);
    Task AddSharedBatchAsync(SharedEquipmentBatch row, CancellationToken ct = default);
    Task UpdateSharedBatchAsync(SharedEquipmentBatch row, CancellationToken ct = default);
    Task<List<SharedEquipmentBatchAllocation>> ListSharedBatchAllocationsAsync(
        Guid orgId, Guid? batchId = null, CancellationToken ct = default);
    Task AddSharedBatchAllocationsAsync(IEnumerable<SharedEquipmentBatchAllocation> rows, CancellationToken ct = default);
    Task UpdateSharedBatchAllocationAsync(SharedEquipmentBatchAllocation row, CancellationToken ct = default);

    // Overhead
    Task<List<OverheadPolicy>> ListOverheadPoliciesAsync(Guid orgId, string? code = null, CancellationToken ct = default);
    Task<OverheadPolicy?> GetOverheadPolicyAsync(Guid orgId, Guid policyId, CancellationToken ct = default);
    Task<OverheadPolicy?> GetPublishedOverheadPolicyAsync(Guid orgId, Guid policyId, CancellationToken ct = default);
    Task<OverheadPolicy?> GetLatestOverheadPolicyByCodeAsync(Guid orgId, string code, CancellationToken ct = default);
    Task AddOverheadPolicyAsync(OverheadPolicy row, CancellationToken ct = default);
    Task UpdateOverheadPolicyAsync(OverheadPolicy row, CancellationToken ct = default);
    Task<List<OverheadAllocation>> ListOverheadAllocationsAsync(
        Guid orgId, Guid? policyId = null, Guid? caseId = null, CancellationToken ct = default);
    Task<OverheadAllocation?> GetOverheadAllocationAsync(Guid orgId, Guid allocationId, CancellationToken ct = default);
    Task<List<OverheadAllocation>> FindOverheadAllocationsByRunKeyAsync(Guid orgId, string runKey, CancellationToken ct = default);
    Task<List<OverheadAllocation>> FindActiveOverheadAllocationsForPeriodAsync(
        Guid orgId, string categoryCode, DateOnly periodStart, DateOnly periodEnd, CancellationToken ct = default);
    Task AddOverheadAllocationsAsync(IEnumerable<OverheadAllocation> rows, CancellationToken ct = default);
    Task UpdateOverheadAllocationAsync(OverheadAllocation row, CancellationToken ct = default);

    // Adjustments
    Task<List<CostAdjustment>> ListAdjustmentsAsync(Guid orgId, Guid? caseId = null, string? status = null, CancellationToken ct = default);
    Task<CostAdjustment?> GetAdjustmentAsync(Guid orgId, Guid adjustmentId, CancellationToken ct = default);
    Task<CostAdjustment?> FindAdjustmentByOpKeyAsync(Guid orgId, string opKey, CancellationToken ct = default);
    Task AddAdjustmentAsync(CostAdjustment row, CancellationToken ct = default);
    Task UpdateAdjustmentAsync(CostAdjustment row, CancellationToken ct = default);

    // Finalization
    Task<List<JobCostFinalization>> ListFinalizationsAsync(Guid orgId, Guid? caseId = null, CancellationToken ct = default);
    Task<JobCostFinalization?> GetFinalizationAsync(Guid orgId, Guid finalizationId, CancellationToken ct = default);
    Task<JobCostFinalization?> GetActiveFinalizationAsync(Guid orgId, Guid caseId, CancellationToken ct = default);
    Task<JobCostFinalization?> GetPendingFinalizationAsync(Guid orgId, Guid caseId, CancellationToken ct = default);
    Task AddFinalizationAsync(JobCostFinalization row, CancellationToken ct = default);
    Task UpdateFinalizationAsync(JobCostFinalization row, CancellationToken ct = default);
    Task<List<CostReopening>> ListReopeningsAsync(Guid orgId, Guid? caseId = null, CancellationToken ct = default);
    Task AddReopeningAsync(CostReopening row, CancellationToken ct = default);

    // Data issues / reconciliation
    Task<List<CostDataIssue>> ListDataIssuesAsync(Guid orgId, string? status = null, Guid? caseId = null, CancellationToken ct = default);
    Task<CostDataIssue?> GetDataIssueAsync(Guid orgId, Guid issueId, CancellationToken ct = default);
    Task<CostDataIssue?> FindOpenDataIssueAsync(
        Guid orgId, Guid? caseId, string sourceModule, string sourceRecordType, Guid? sourceRecordId,
        string category, CancellationToken ct = default);
    Task AddDataIssueAsync(CostDataIssue row, CancellationToken ct = default);
    Task UpdateDataIssueAsync(CostDataIssue row, CancellationToken ct = default);
    Task<List<CostReconciliation>> ListReconciliationsAsync(Guid orgId, Guid? caseId = null, CancellationToken ct = default);
    Task AddReconciliationAsync(CostReconciliation row, CancellationToken ct = default);
}
