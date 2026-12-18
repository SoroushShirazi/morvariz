// Module 09: application contracts for Job Costing & Profitability. Stable
// camelCase DTOs cross the API; domain entities never do. Every amount carries
// an explicit currency; unavailable metrics are nullable with a reason.

namespace DentalLab.Application.Costing;

public sealed record CostingSettingsView(
    string ReportingCurrency, string RevenueBasis, decimal TargetGrossMarginPercent,
    decimal LowMarginThresholdPercent, decimal VarianceTolerancePercent,
    bool CostingEnabled, bool EstimatesEnabled, bool LaborCostingEnabled,
    bool EquipmentCostingEnabled, bool OverheadEnabled, bool AnalyticsEnabled, bool WipEnabled,
    bool RequireApprovedEstimateForFinalization, bool RequireProductionCompletionForFinalization,
    bool RequireFinalizationApproval, bool RequireOverheadAllocationForFinalization,
    IReadOnlyList<string> RequiredCostCategories,
    IReadOnlyDictionary<string, string> MaterialCategoryRules,
    DateTimeOffset UpdatedAtUtc, string? RowVersion);

public sealed record CostingSettingsInput(
    string? ReportingCurrency, string? RevenueBasis, decimal? TargetGrossMarginPercent,
    decimal? LowMarginThresholdPercent, decimal? VarianceTolerancePercent,
    bool? CostingEnabled, bool? EstimatesEnabled, bool? LaborCostingEnabled,
    bool? EquipmentCostingEnabled, bool? OverheadEnabled, bool? AnalyticsEnabled, bool? WipEnabled,
    bool? RequireApprovedEstimateForFinalization, bool? RequireProductionCompletionForFinalization,
    bool? RequireFinalizationApproval, bool? RequireOverheadAllocationForFinalization,
    IReadOnlyList<string>? RequiredCostCategories,
    IReadOnlyDictionary<string, string>? MaterialCategoryRules,
    string? ExpectedRowVersion);

public sealed record CostCategoryView(
    Guid CategoryId, string Code, string Name, string? Description, string Classification,
    string Kind, string CostBehavior, string DefaultAllocationMethod, bool IsActive,
    bool IsSystemDefault, DateOnly EffectiveFrom, DateOnly? EffectiveTo, int SortOrder,
    DateTimeOffset UpdatedAtUtc, string? RowVersion);

public sealed record CostCategoryInput(
    string Code, string Name, string? Description, string Classification, string Kind,
    string CostBehavior, string? DefaultAllocationMethod, bool? IsActive,
    DateOnly? EffectiveFrom, DateOnly? EffectiveTo, int? SortOrder, string? ExpectedRowVersion);

public sealed record CostPolicyView(
    Guid PolicyId, string Code, string Name, string? Description, int Version, string Status,
    string CostingMethod, string RoundingPolicy, decimal VarianceThresholdPercent,
    IReadOnlyList<string> RequiredSourceData, string? ChangeReason, DateOnly EffectiveFrom,
    DateOnly? EffectiveTo, Guid? ApprovedByMembershipId, string? ApprovedByName,
    DateTimeOffset? ApprovedAtUtc, DateTimeOffset? SubmittedAtUtc, DateTimeOffset? PublishedAtUtc,
    Guid CreatedByMembershipId, string? CreatedByName, DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc, string? RowVersion);

public sealed record CostPolicyInput(
    string Code, string Name, string? Description, decimal? VarianceThresholdPercent,
    IReadOnlyList<string>? RequiredSourceData, string? ChangeReason, DateOnly? EffectiveFrom,
    DateOnly? EffectiveTo, string? ExpectedRowVersion);

public sealed record CostRateView(
    Guid RateId, string Name, string? Description, string RateType, string ScopeType,
    Guid? ResourceId, string? ResourceName, Guid? WorkcellId, string? CostCategoryCode,
    decimal Amount, string Currency, string RateUnit, int Version, string Status,
    DateOnly EffectiveFrom, DateOnly? EffectiveTo, string SourceDocument, string? Notes,
    Guid? ApprovedByMembershipId, string? ApprovedByName, DateTimeOffset? ApprovedAtUtc,
    DateTimeOffset? PublishedAtUtc, Guid CreatedByMembershipId, string? CreatedByName,
    DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc, string? RowVersion);

public sealed record CostRateInput(
    string Name, string? Description, string RateType, string ScopeType, Guid? ResourceId,
    Guid? WorkcellId, string? CostCategoryCode, decimal Amount, string Currency, string RateUnit,
    DateOnly EffectiveFrom, DateOnly? EffectiveTo, string SourceDocument, string? Notes,
    string? ExpectedRowVersion);

public sealed record ExchangeRateView(
    Guid ExchangeRateId, string FromCurrency, string ToCurrency, decimal Rate,
    DateOnly EffectiveDate, string Source, string? Notes, int Version, string Status,
    Guid CreatedByMembershipId, string? CreatedByName, DateTimeOffset CreatedAtUtc, string? RowVersion);

public sealed record ExchangeRateInput(
    string FromCurrency, string ToCurrency, decimal Rate, DateOnly EffectiveDate,
    string Source, string? Notes);

public sealed record CostDecisionRequest(string? Note, string? ExpectedRowVersion);
public sealed record ExpectedVersionRequest(string? ExpectedRowVersion);

// ---- Estimates ----
public sealed record CostEstimateLineInput(
    string CostCategoryCode, string Description, string? SourceType, Guid? SourceRecordId,
    Guid? ItemId, Guid? CaseLineId, decimal Quantity, string Unit, decimal? UnitRate,
    string? RateSource, string? AssumptionNote);

public sealed record CreateCostEstimateRequest(
    Guid? PolicyId, string Title, IReadOnlyList<CostEstimateLineInput> Lines,
    string? ChangeReason, string? OpKey);

public sealed record UpdateCostEstimateDraftRequest(
    string? Title, IReadOnlyList<CostEstimateLineInput> Lines, string? ChangeReason,
    string? ExpectedRowVersion);

public sealed record ReviseCostEstimateRequest(
    string? ChangeReason, IReadOnlyList<CostEstimateLineInput>? Lines, string? ExpectedRowVersion);

public sealed record CostEstimateLineView(
    Guid EstimateLineId, Guid CostCategoryId, string CategoryCode, string CategoryName,
    string Classification, string Kind, string Description, string SourceType,
    Guid? SourceRecordId, Guid? ItemId, Guid? CaseLineId, decimal Quantity, string Unit,
    decimal? UnitRate, string RateSource, string? AssumptionNote, decimal Amount,
    bool MissingRate, int SortOrder);

public sealed record CostEstimateVersionView(
    Guid EstimateVersionId, int VersionNumber, string Status, string Completeness,
    string CostingCurrency, decimal TotalDirect, decimal TotalIndirect, decimal TotalCost,
    decimal TotalMaterial, decimal TotalConsumables, decimal TotalLabor, decimal TotalEquipment,
    decimal TotalExternalServices, decimal TotalRework, decimal TotalScrap,
    decimal TotalPackagingDelivery, decimal TotalOverhead, IReadOnlyList<string> MissingInputs,
    string CalculationSnapshotJson, string? ChangeReason, Guid? SupersededByVersionId,
    Guid? SubmittedByMembershipId, string? SubmittedByName, DateTimeOffset? SubmittedAtUtc,
    Guid? ApprovedByMembershipId, string? ApprovedByName, DateTimeOffset? ApprovedAtUtc,
    Guid? RejectedByMembershipId, string? RejectedByName, DateTimeOffset? RejectedAtUtc,
    string? RejectionReason, Guid CreatedByMembershipId, string? CreatedByName,
    DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc, string? RowVersion,
    IReadOnlyList<CostEstimateLineView> Lines);

public sealed record CostEstimateView(
    Guid EstimateId, Guid CaseId, string CaseNumber, string Title, string Currency,
    Guid PolicyId, string PolicyCode, int PolicyVersion, string Status, int CurrentVersionNumber,
    Guid? CurrentVersionId, CostEstimateVersionView? CurrentVersion, Guid CreatedByMembershipId,
    string? CreatedByName, DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc, string? RowVersion);

// ---- Cost entries / adjustments ----
public sealed record CostEntryView(
    Guid EntryId, Guid? BranchId, Guid? CaseId, string? CaseNumber, Guid? CaseLineId,
    Guid? ProductionTaskId, Guid? ProductionOperationId, Guid? WorkcenterId,
    Guid? EquipmentId, string? EquipmentName, Guid? TechnicianMembershipId,
    Guid CostCategoryId, string CategoryCode, string CategoryName, string Classification,
    string CostKind, string SourceModule, string SourceRecordType, Guid? SourceRecordId,
    string SourceReference, string IdempotencyKey, string Description, decimal Quantity,
    string Unit, decimal? UnitRate, decimal OriginalAmount, string OriginalCurrency,
    decimal? ExchangeRate, Guid? ExchangeRateId, DateOnly? ExchangeRateDate,
    decimal? ConvertedAmount, string ReportingCurrency, Guid? RateId, int? RateVersion,
    Guid? CostPolicyId, int? CostPolicyVersion, string EntryState, bool IsAllocation,
    bool IsAdjustment, bool IsRework, bool IsManual, Guid? ReversalOfEntryId,
    Guid? ReversedByEntryId, Guid? RelatedNonconformanceId, Guid? RelatedCapaActionId,
    Guid? RelatedInspectionId, DateOnly EffectiveDate, DateTimeOffset RecordedAtUtc,
    Guid? RecordedByMembershipId, string? RecordedByName, string CalculationSnapshotJson,
    string? Notes, string? RowVersion);

public sealed record CostEntryPageView(
    IReadOnlyList<CostEntryView> Items, int Total, int Page, int PageSize,
    string ReportingCurrency, DateTimeOffset GeneratedAtUtc);

public sealed record CostEntryHistoryView(
    Guid HistoryId, Guid EntryId, string Action, Guid? ActorMembershipId, string? ActorName,
    DateTimeOffset OccurredAtUtc, string? Reason, string? DetailsJson);

public sealed record CreateManualCostEntryRequest(
    Guid? CaseId, Guid? ProductionTaskId, Guid? ProductionOperationId, Guid? WorkcenterId,
    Guid? EquipmentId, Guid? TechnicianMembershipId, string CostCategoryCode,
    string SourceModule, string SourceRecordType, Guid? SourceRecordId, string SourceReference,
    string Description, decimal Quantity, string Unit, decimal Amount, string Currency,
    DateOnly? EffectiveDate, string? Notes, Guid? RelatedNonconformanceId,
    Guid? RelatedCapaActionId, Guid? RelatedInspectionId, string? OpKey);

public sealed record ReverseCostEntryRequest(
    string Reason, DateOnly? EffectiveDate, string? OpKey);

public sealed record CreateCostAdjustmentRequest(
    Guid? OriginalEntryId, string Description, decimal Amount, string Currency,
    string CostCategoryCode, DateOnly? EffectiveDate, string Reason,
    string EvidenceReference, string? OpKey);

public sealed record CostAdjustmentView(
    Guid AdjustmentId, Guid CaseId, string CaseNumber, Guid? OriginalEntryId,
    string Description, decimal Amount, string Currency, decimal? ConvertedAmount,
    decimal? ExchangeRate, string ReportingCurrency, Guid CostCategoryId,
    string CategoryCode, string CategoryName, string Classification, string CostKind,
    DateOnly EffectiveDate, string Reason, string EvidenceReference, string Status,
    Guid RequestedByMembershipId, string? RequestedByName, DateTimeOffset RequestedAtUtc,
    Guid? DecidedByMembershipId, string? DecidedByName, DateTimeOffset? DecidedAtUtc,
    string? DecisionNote, Guid? ResultingEntryId, Guid? ResultingFinalizationId, string? RowVersion);

public sealed record CostSourceSyncView(
    Guid? CaseId, int MaterialTransactionsConsidered, int CostEntriesCreated,
    int LaborEntriesProcessed, int EquipmentUsageProcessed, int BatchesProcessed,
    int IssuesRecorded, int IssuesResolved, IReadOnlyList<string> Messages);

// ---- Labor / equipment capture ----
public sealed record CreateLaborEntryRequest(
    Guid CaseId, Guid? TaskId, Guid? OperationId, Guid? WorkcenterId,
    Guid TechnicianMembershipId, DateOnly WorkDate, DateTimeOffset StartAtUtc,
    DateTimeOffset EndAtUtc, int BreakMinutes, string LaborCategory, bool IsRework,
    string? Note, string? OpKey);

public sealed record AdjustLaborEntryRequest(
    DateTimeOffset StartAtUtc, DateTimeOffset EndAtUtc, int BreakMinutes,
    string LaborCategory, bool IsRework, string? Note, string Reason);

public sealed record LaborEntryView(
    Guid LaborEntryId, Guid CaseId, string CaseNumber, Guid? TaskId, Guid? OperationId,
    Guid? WorkcenterId, Guid TechnicianMembershipId, string? TechnicianName, DateOnly WorkDate,
    DateTimeOffset StartAtUtc, DateTimeOffset EndAtUtc, int BreakMinutes, int DurationMinutes,
    decimal DurationHours, string LaborCategory, bool IsRework, string? Note, string Status,
    Guid? AdjustmentOfLaborEntryId, string? AdjustmentReason, Guid? CostEntryId,
    bool MissingRate, string? RejectionReason, Guid? ApprovedByMembershipId,
    string? ApprovedByName, DateTimeOffset? ApprovedAtUtc, Guid? RejectedByMembershipId,
    DateTimeOffset? RejectedAtUtc, Guid CreatedByMembershipId, string? CreatedByName,
    DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc, string? RowVersion);

public sealed record CreateEquipmentUsageRequest(
    Guid CaseId, Guid? TaskId, Guid? OperationId, Guid? WorkcenterId, Guid EquipmentId,
    DateOnly WorkDate, DateTimeOffset StartedAtUtc, DateTimeOffset EndedAtUtc,
    int SetupMinutes, int RuntimeMinutes, string? Note, string? OpKey);

public sealed record AdjustEquipmentUsageRequest(
    DateTimeOffset StartedAtUtc, DateTimeOffset EndedAtUtc, int SetupMinutes,
    int RuntimeMinutes, string? Note, string Reason);

public sealed record EquipmentUsageView(
    Guid UsageId, Guid CaseId, string CaseNumber, Guid? TaskId, Guid? OperationId,
    Guid? WorkcenterId, Guid EquipmentId, string? EquipmentName, DateOnly WorkDate,
    DateTimeOffset StartedAtUtc, DateTimeOffset EndedAtUtc, int SetupMinutes,
    int RuntimeMinutes, int BillableMinutes, string? Note, string Status,
    Guid? AdjustmentOfUsageId, string? AdjustmentReason, Guid? CostEntryId,
    bool MissingRate, string? RejectionReason, Guid? ApprovedByMembershipId,
    string? ApprovedByName, DateTimeOffset? ApprovedAtUtc, Guid? RejectedByMembershipId,
    DateTimeOffset? RejectedAtUtc, Guid CreatedByMembershipId, string? CreatedByName,
    DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc, string? RowVersion);

public sealed record SharedBatchAllocationInput(
    Guid CaseId, Guid? TaskId, decimal Quantity, decimal? RuntimeMinutes);

public sealed record SharedEquipmentBatchAllocationInput(
    Guid CaseId, Guid? TaskId, decimal Quantity, decimal? RuntimeMinutes);

public sealed record CreateSharedEquipmentBatchRequest(
    Guid EquipmentId, Guid? WorkcenterId, DateOnly WorkDate, DateTimeOffset StartedAtUtc,
    DateTimeOffset EndedAtUtc, int SetupMinutes, int RuntimeMinutes, string AllocationMethod,
    string? Note, IReadOnlyList<SharedBatchAllocationInput> Allocations, string? OpKey);

public sealed record SharedEquipmentBatchAllocationView(
    Guid AllocationId, Guid CaseId, string CaseNumber, Guid? TaskId, decimal Quantity,
    decimal? RuntimeMinutes, decimal? ShareFactor, decimal? AllocatedCost, Guid? CostEntryId);

public sealed record SharedEquipmentBatchView(
    Guid BatchId, Guid EquipmentId, string? EquipmentName, Guid? WorkcenterId,
    DateOnly WorkDate, DateTimeOffset StartedAtUtc, DateTimeOffset EndedAtUtc,
    int SetupMinutes, int RuntimeMinutes, int BillableMinutes, decimal TotalQuantity,
    string AllocationMethod, string? Note, string Status, bool MissingRate,
    string? RejectionReason, Guid? ApprovedByMembershipId, string? ApprovedByName,
    DateTimeOffset? ApprovedAtUtc, Guid? RejectedByMembershipId, DateTimeOffset? RejectedAtUtc,
    IReadOnlyList<SharedEquipmentBatchAllocationView> Allocations,
    Guid CreatedByMembershipId, string? CreatedByName, DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc, string? RowVersion);

// ---- Overhead ----
public sealed record OverheadPolicyInput(
    string Code, string Name, string? Description, string CategoryCode, string AllocationMethod,
    decimal? Rate, string? FormulaJson, string Currency, string SourceDocument,
    DateOnly? EffectiveFrom, DateOnly? EffectiveTo, string? ChangeReason, string? ExpectedRowVersion);

public sealed record OverheadPolicyView(
    Guid PolicyId, string Code, string Name, string? Description, Guid CategoryId,
    string CategoryCode, string CategoryName, string Classification, string AllocationMethod,
    decimal? Rate, string? FormulaJson, string Currency, string SourceDocument,
    DateOnly EffectiveFrom, DateOnly? EffectiveTo, int Version, string Status,
    string? ChangeReason, Guid? ApprovedByMembershipId, string? ApprovedByName,
    DateTimeOffset? ApprovedAtUtc, DateTimeOffset? SubmittedAtUtc, DateTimeOffset? PublishedAtUtc,
    Guid CreatedByMembershipId, string? CreatedByName, DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc, string? RowVersion);

public sealed record CalculateOverheadRequest(
    Guid PolicyId, DateOnly PeriodStart, DateOnly PeriodEnd, decimal? SourceExpenseAmount,
    string SourceReference, string? IdempotencyKey);

public sealed record ReverseOverheadAllocationRequest(
    string Reason, DateOnly? EffectiveDate, string? OpKey);

public sealed record OverheadAllocationView(
    Guid AllocationId, Guid PolicyId, int PolicyVersion, string RunKey, Guid? CaseId,
    string? CaseNumber, Guid? TaskId, DateOnly PeriodStart, DateOnly PeriodEnd,
    string CategoryCode, string AllocationMethod, decimal SourceExpenseAmount,
    string SourceReference, decimal BasisTotal, decimal BasisValue, decimal TotalPool,
    decimal AllocatedAmount, string Currency, string Status, Guid? CostEntryId,
    string CalculationSnapshotJson, DateTimeOffset CreatedAtUtc, string? RowVersion);

public sealed record OverheadAllocationRunView(
    Guid PolicyId, string PolicyCode, int PolicyVersion, DateOnly PeriodStart, DateOnly PeriodEnd,
    string RunKey, string CategoryCode, string AllocationMethod, decimal TotalPool,
    decimal BasisTotal, string Currency, string SourceReference, string BasisDescription,
    IReadOnlyList<OverheadAllocationView> Allocations, DateTimeOffset CreatedAtUtc);

// ---- Finalization / reconciliation ----
public sealed record FinalizationRequirementView(string Code, bool Passed, string Message);

public sealed record JobFinalizationReadinessView(
    Guid CaseId, string CaseNumber, string CostingStatus, bool Ready,
    IReadOnlyList<FinalizationRequirementView> Requirements, IReadOnlyList<string> Warnings,
    decimal VerifiedActualCost, string ReportingCurrency, int VerifiedEntryCount,
    int ProvisionalEntryCount, int UnconvertedEntryCount, string? ActiveFinalizationStatus,
    int? ActiveFinalizationVersion, decimal? FinalizedCost, decimal? EstimatedCost);

public sealed record FinalizationSnapshotView(
    decimal TotalCost, decimal DirectCost, decimal IndirectCost, string ReportingCurrency,
    string RevenueBasis, decimal RevenueAmount, decimal? GrossProfit, decimal? GrossMarginPercent,
    decimal? VariableCost, decimal? ContributionMargin, string Completeness,
    string? OutstandingExclusions, IReadOnlyList<Guid> CostEntryIds,
    IReadOnlyDictionary<string, decimal> ComponentBreakdown,
    IReadOnlyDictionary<string, decimal> EstimateByCategory,
    IReadOnlyDictionary<string, decimal> ActualByCategory,
    IReadOnlyDictionary<string, object?> Snapshot);

public sealed record JobCostFinalizationView(
    Guid FinalizationId, Guid CaseId, string CaseNumber, int Version, string Status,
    string ReportingCurrency, string RevenueBasis, decimal TotalCost, decimal DirectCost,
    decimal IndirectCost, decimal RevenueAmount, decimal? GrossProfit,
    decimal? GrossMarginPercent, decimal? VariableCost, decimal? ContributionMargin,
    string Completeness, string? OutstandingExclusions, IReadOnlyList<Guid> CostEntryIds,
    IReadOnlyDictionary<string, decimal> ComponentBreakdown, string SnapshotJson,
    Guid? SupersedesFinalizationId, Guid RequestedByMembershipId, string? RequestedByName,
    DateTimeOffset RequestedAtUtc, Guid? DecidedByMembershipId, string? DecidedByName,
    DateTimeOffset? DecidedAtUtc, string? DecisionNote, Guid? ReopenedByMembershipId,
    string? ReopenedByName, DateTimeOffset? ReopenedAtUtc, string? ReopenReason, string? RowVersion);

public sealed record ReopenJobRequest(string Reason, string? ExpectedRowVersion);

public sealed record ReconciliationFindingView(
    string Code, string Severity, string Message, Guid? EntryId, string? SourceReference);

public sealed record CostReconciliationView(
    Guid ReconciliationId, Guid CaseId, string CaseNumber, Guid? FinalizationId,
    string OverallStatus, IReadOnlyList<ReconciliationFindingView> Findings,
    Guid CheckedByMembershipId, string? CheckedByName, DateTimeOffset CheckedAtUtc);

// ---- Outcomes / analytics ----
public sealed record CostVarianceView(
    string Outcome, decimal? EstimatedCost, decimal? ActualCost, decimal? AbsoluteVariance,
    decimal? PercentageVariance, decimal? TolerancePercent, string ReportingCurrency,
    string Explanation, IReadOnlyList<string> Drivers, bool EstimateAvailable,
    bool ActualAvailable, string EstimateCompleteness, bool ActualIncludesProvisional,
    bool ActualIncludesUnconverted);

public sealed record ProfitabilityView(
    Guid CaseId, string CaseNumber, string RevenueBasis, string Basis, string ReportingCurrency,
    bool RevenueAvailable, decimal? RevenueAmount, decimal? InvoicedAmount,
    decimal? ApprovedSellingAmount, decimal? PaidAmount, decimal? OutstandingAmount,
    decimal? ComparableCost, decimal? GrossProfit, decimal? GrossMarginPercent,
    decimal? VariableCost, decimal? ContributionMargin, decimal TargetGrossMarginPercent,
    decimal LowMarginThresholdPercent, string MarginCategory, string? UnavailableReason,
    IReadOnlyList<string> Warnings, string? CostBasisLabel, bool Finalized);

public sealed record CaseLineFactView(
    Guid CaseLineId, Guid CatalogItemId, string? ItemCode, string? ItemName,
    string Category, string Tooth, string Shade, string? Material, int Quantity,
    decimal? SnapshotUnitPrice, string? SnapshotCurrency, string Status);

public sealed record CostComponentBreakdownView(
    string Classification, string Kind, string CategoryCode, string CategoryName,
    decimal VerifiedCost, decimal ProvisionalOriginalAmount, int EntryCount,
    decimal SharePercent);

public sealed record CostIssueView(
    Guid IssueId, Guid? CaseId, string? CaseNumber, string SourceModule,
    string SourceRecordType, Guid? SourceRecordId, string Category, string Description,
    string Status, DateTimeOffset DetectedAtUtc, DateTimeOffset? ResolvedAtUtc,
    string SnapshotJson);

public sealed record JobCostingDetailView(
    Guid CaseId, string CaseNumber, Guid ClinicId, string ClinicName, Guid? BranchId,
    string CaseStatus, DateOnly? DueDate, DateTimeOffset? AcceptedAtUtc,
    string CostingStatus, string ReportingCurrency, string RevenueBasis,
    IReadOnlyList<CaseLineFactView> Lines,
    CostEstimateView? ApprovedEstimate, CostEstimateView? LatestEstimate,
    IReadOnlyList<CostEntryView> Entries,
    IReadOnlyList<CostComponentBreakdownView> Breakdown,
    decimal VerifiedActualCost, decimal ProvisionalAmount, int UnconvertedEntryCount,
    CostVarianceView Variance, ProfitabilityView Profitability,
    JobFinalizationReadinessView Readiness,
    JobCostFinalizationView? ActiveFinalization,
    IReadOnlyList<JobCostFinalizationView> Finalizations,
    IReadOnlyList<CostIssueView> OpenIssues,
    IReadOnlyList<string> Warnings, DateTimeOffset GeneratedAtUtc);

public sealed record CostingJobListItemView(
    Guid CaseId, string CaseNumber, Guid ClinicId, string ClinicName, Guid? BranchId,
    string CaseStatus, string ProductName, string? ProductCategory, int Quantity,
    string CostingStatus, string ReportingCurrency, bool HasApprovedEstimate,
    decimal? EstimatedCost, decimal VerifiedActualCost, decimal? FinalizedCost,
    decimal? CostVarianceAmount, decimal? CostVariancePercent, string VarianceOutcome,
    string RevenueBasis, decimal? RevenueAmount, decimal? PaidAmount, decimal? OutstandingAmount,
    decimal? GrossProfit, decimal? GrossMarginPercent, string MarginCategory,
    string ProfitabilityBasis, bool Provisional, int OpenIssues, int EntryCount,
    int? ActiveFinalizationVersion, string? ActiveFinalizationStatus,
    DateTimeOffset LastCostUpdateUtc, decimal? ReworkCost, int? RowVersionHolder,
    Guid? ActiveFinalizationId);

public sealed record CostingJobPageView(
    IReadOnlyList<CostingJobListItemView> Items, int Total, int Page, int PageSize,
    string ReportingCurrency, string RevenueBasis, DateTimeOffset GeneratedAtUtc);

public sealed record CostingOverviewView(
    string ReportingCurrency, string RevenueBasis, decimal TargetGrossMarginPercent,
    decimal LowMarginThresholdPercent, int ActiveJobs, int JobsWithApprovedEstimate,
    int JobsAwaitingFinalization, int FinalizedJobs, decimal TotalEstimatedCost,
    decimal TotalVerifiedActualCost, decimal TotalFinalizedCost, decimal WipCost,
    decimal TotalRevenue, decimal? GrossMarginPercent, int LossMakingJobs,
    int BelowTargetJobs, int JobsWithUnavailableMargin, int ProvisionalEntryCount,
    int UnconvertedEntryCount, int OpenDataIssues, decimal ReworkCost, decimal ScrapCost,
    decimal? TotalCostVarianceAmount, decimal? TotalCostVariancePercent,
    IReadOnlyList<CostingJobListItemView> FinalizationQueue,
    IReadOnlyList<CostingJobListItemView> LossMakingJobsList,
    IReadOnlyList<CostingJobListItemView> HighVarianceJobs,
    IReadOnlyList<CostComponentBreakdownView> CostDrivers,
    IReadOnlyList<string> Definitions, DateTimeOffset GeneratedAtUtc);

public sealed record WipCaseRowView(
    Guid CaseId, string CaseNumber, string ClinicName, string ProductName, string Status,
    string WipState, decimal AccumulatedActualCost, decimal ProvisionalCost,
    decimal? EstimatedCost, decimal? ReservedInventoryValue,
    decimal? PlannedFutureCost, string ReportingCurrency, int EntryCount,
    DateTimeOffset LastCostUpdateUtc, string Classification);

public sealed record WipOverviewView(
    string ReportingCurrency, int IncludedJobs, decimal TotalWipCost,
    decimal TotalProvisionalCost, IReadOnlyList<WipCaseRowView> Items,
    IReadOnlyList<string> Definitions, DateTimeOffset GeneratedAtUtc);

public sealed record ProfitabilityOverviewView(
    string ReportingCurrency, string RevenueBasis, decimal TargetGrossMarginPercent,
    decimal LowMarginThresholdPercent, decimal TotalEstimatedCost,
    decimal TotalVerifiedActualCost, decimal TotalFinalizedCost, decimal WipCost,
    decimal TotalRevenue, decimal? GrossProfit, decimal? GrossMarginPercent,
    int FinalizedJobs, int PreliminaryJobs, int JobsWithUnavailableMargin,
    int LossMakingJobs, int BelowTargetJobs, decimal TotalInvoiced,
    decimal TotalPaid, decimal TotalOutstanding, decimal ReworkCost,
    IReadOnlyList<string> Definitions, DateTimeOffset GeneratedAtUtc);

public sealed record ClinicProfitabilityRowView(
    Guid ClinicId, string ClinicName, int CasesCount, int FinalizedCases,
    decimal Revenue, decimal ComparableCost, decimal? GrossProfit, decimal? GrossMarginPercent,
    decimal ReworkCost, decimal PaidAmount, decimal OutstandingAmount,
    decimal? AverageOrderValue, string MarginCategory, int UnavailableCases);

public sealed record ProductProfitabilityRowView(
    string ProductCode, string ProductName, string ProductCategory, int CasesCount,
    int Units, decimal Revenue, decimal ComparableCost, decimal? GrossProfit,
    decimal? GrossMarginPercent, decimal EstimatedCost, decimal ActualCost,
    decimal? CostVariancePercent, decimal ReworkCost, string MarginCategory,
    int UnavailableCases);

public sealed record WorkcenterProfitabilityRowView(
    Guid? WorkcenterId, string WorkcenterName, int CasesCount, int RecordedCostEntries,
    decimal LaborCost, decimal EquipmentCost, decimal MaterialAndReworkCost,
    decimal DirectCost, decimal? LaborHours, decimal? MachineHours,
    decimal ReworkCost, int OperationsRecorded, string Notes);

public sealed record ProfitabilityReportView<T>(
    string ReportingCurrency, string RevenueBasis, decimal TargetGrossMarginPercent,
    IReadOnlyList<T> Rows, IReadOnlyList<string> Definitions, DateTimeOffset GeneratedAtUtc);

public sealed record VarianceJobRowView(
    Guid CaseId, string CaseNumber, string Outcome, decimal? EstimatedCost,
    decimal? ActualCost, decimal? AbsoluteVariance, decimal? PercentageVariance,
    string ReportingCurrency, IReadOnlyList<string> Drivers);

public sealed record CategoryVarianceRowView(
    string CategoryCode, string CategoryName, decimal EstimatedCost, decimal ActualCost,
    decimal Variance, decimal? VariancePercent);

public sealed record VarianceAnalyticsView(
    string ReportingCurrency, decimal TotalEstimatedCost, decimal TotalActualCost,
    decimal TotalVariance, decimal? TotalVariancePercent,
    IReadOnlyDictionary<string, int> ByOutcome,
    IReadOnlyList<CategoryVarianceRowView> ByCategory,
    IReadOnlyList<VarianceJobRowView> WorstOverruns,
    IReadOnlyList<string> Definitions, DateTimeOffset GeneratedAtUtc);

public sealed record CostTrendPointView(
    string Period, int JobsCount, decimal EstimatedCost, decimal ActualCost,
    decimal FinalizedCost, decimal Revenue, decimal? GrossMarginPercent, decimal ReworkCost);

public sealed record CostTrendsView(
    string ReportingCurrency, string RevenueBasis, IReadOnlyList<CostTrendPointView> Points,
    IReadOnlyList<string> Definitions, DateTimeOffset GeneratedAtUtc);

public sealed record ReworkCostRowView(
    Guid? CaseId, string? CaseNumber, Guid? NonconformanceId, Guid? CapaActionId,
    string SourceModule, string CategoryCode, string Description, decimal Amount,
    string Currency, bool IsScrap, DateTimeOffset RecordedAtUtc);

public sealed record ReworkCostAnalyticsView(
    string ReportingCurrency, decimal TotalReworkCost, decimal TotalScrapCost,
    decimal TotalVerifiedActualCost, decimal? ReworkSharePercent,
    IReadOnlyList<ReworkCostRowView> Rows, IReadOnlyDictionary<string, decimal> ByCategory,
    IReadOnlyList<string> Definitions, DateTimeOffset GeneratedAtUtc);

public sealed record EstimationAccuracyRowView(
    string ProductCode, string ProductName, int ComparableJobs, decimal? AverageVariancePercent,
    decimal? AverageAbsoluteVariancePercent, int WithinTolerance);

public sealed record EstimationAccuracyView(
    int JobsWithApprovedEstimate, int JobsWithVerifiedActual,
    int ComparableJobs, decimal? AverageVariancePercent,
    decimal? AverageAbsoluteVariancePercent, decimal TolerancePercent,
    int WithinToleranceCount, int OutsideToleranceCount,
    IReadOnlyList<EstimationAccuracyRowView> ByProduct,
    IReadOnlyList<string> Definitions, DateTimeOffset GeneratedAtUtc);

public sealed record PricingIntelligenceRowView(
    string ProductCode, string ProductName, string ProductCategory, int CasesWithEstimate,
    decimal? AverageEstimatedCost, decimal? AverageActualCost, decimal? CostVariationPercent,
    decimal? CurrentSellingPrice, string Currency, decimal? MarginAtCurrentPricePercent,
    decimal? IndicativePriceAtTargetMargin, decimal? ActualHistoricalMarginPercent,
    IReadOnlyList<string> Alerts);

public sealed record PricingIntelligenceView(
    string ReportingCurrency, string RevenueBasis, decimal TargetGrossMarginPercent,
    IReadOnlyList<PricingIntelligenceRowView> Products,
    IReadOnlyList<string> Definitions, DateTimeOffset GeneratedAtUtc);

public sealed record CostMaintenanceScanView(
    int CasesScanned, int MaterialTransactionsScanned, int IssuesRecorded,
    int IssuesResolved, int OpenIssues, int ProvisionalEntries,
    int UnconvertedEntries, DateTimeOffset ScannedAtUtc);
