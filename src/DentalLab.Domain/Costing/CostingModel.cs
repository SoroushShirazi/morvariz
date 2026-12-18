// Module 09: Job Costing & Profitability domain model.
// Costing owns policies, rates, estimates, cost entries, labor/equipment usage
// capture, overhead allocations, adjustments, finalization snapshots and
// costing data-quality issues. All cross-module links are opaque Guid
// references checked by application services (ADR-0008: no cross-schema FKs).
// Estimated cost, actual cost, invoiced amount, paid amount and profit remain
// separate facts. Append-only cost history: corrections are reversal or
// adjustment entries, never silent edits of original amounts.

namespace DentalLab.Domain.Costing;

public static class CostingStatuses
{
    public const string Draft = "Draft";
    public const string Submitted = "Submitted";
    public const string Approved = "Approved";
    public const string Published = "Published";
    public const string Rejected = "Rejected";
    public const string Superseded = "Superseded";
    public const string Archived = "Archived";
    public static readonly string[] Lifecycle = [Draft, Submitted, Approved, Published, Rejected, Superseded, Archived];
}

public static class CostClassifications
{
    public const string Direct = "Direct";
    public const string Indirect = "Indirect";
    public static readonly string[] All = [Direct, Indirect];
}

public static class CostCategoryKinds
{
    public const string Material = "Material";
    public const string Consumables = "Consumables";
    public const string DirectLabor = "DirectLabor";
    public const string EquipmentUsage = "EquipmentUsage";
    public const string ExternalServices = "ExternalServices";
    public const string Rework = "Rework";
    public const string Scrap = "Scrap";
    public const string PackagingDelivery = "PackagingDelivery";
    public const string Overhead = "Overhead";
    public static readonly string[] All =
        [Material, Consumables, DirectLabor, EquipmentUsage, ExternalServices, Rework, Scrap, PackagingDelivery, Overhead];
}

public static class CostBehaviors
{
    public const string Variable = "Variable";
    public const string Fixed = "Fixed";
    public const string SemiVariable = "SemiVariable";
    public static readonly string[] All = [Variable, Fixed, SemiVariable];
}

public static class CostAllocationMethods
{
    public const string Direct = "Direct";
    public const string LaborHours = "LaborHours";
    public const string MachineHours = "MachineHours";
    public const string DirectCost = "DirectCost";
    public const string FixedPerJob = "FixedPerJob";
    public const string ProductionVolume = "ProductionVolume";
    public const string ProductionOperations = "ProductionOperations";
    public const string DeclarativeFormula = "DeclarativeFormula";
    public static readonly string[] All =
        [Direct, LaborHours, MachineHours, DirectCost, FixedPerJob, ProductionVolume, ProductionOperations, DeclarativeFormula];
    public static readonly string[] OverheadMethods =
        [LaborHours, MachineHours, DirectCost, FixedPerJob, ProductionVolume, ProductionOperations, DeclarativeFormula];
}

public static class CostRateTypes
{
    public const string Labor = "Labor";
    public const string Equipment = "Equipment";
    public static readonly string[] All = [Labor, Equipment];
}

public static class CostRateScopes
{
    public const string Organization = "Organization";
    public const string Technician = "Technician";
    public const string Equipment = "Equipment";
    public const string Workcenter = "Workcenter";
    public static readonly string[] All = [Organization, Technician, Equipment, Workcenter];
}

public static class CostRateUnits
{
    public const string Hour = "hour";
    public const string Minute = "minute";
    public static readonly string[] All = [Hour, Minute];
}

public static class RevenueBases
{
    public const string ApprovedSellingPrice = "ApprovedSellingPrice";
    public const string IssuedInvoiceNet = "IssuedInvoiceNet";
    public static readonly string[] All = [ApprovedSellingPrice, IssuedInvoiceNet];
}

public static class EstimateStatuses
{
    public const string Draft = "Draft";
    public const string Submitted = "Submitted";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
    public const string Superseded = "Superseded";
    public static readonly string[] All = [Draft, Submitted, Approved, Rejected, Superseded];
}

public static class EstimateCompleteness
{
    public const string Complete = "Complete";
    public const string EstimatedWithAssumptions = "EstimatedWithAssumptions";
    public const string PartiallyEstimated = "PartiallyEstimated";
    public const string NotCalculable = "NotCalculable";
    public static readonly string[] All = [Complete, EstimatedWithAssumptions, PartiallyEstimated, NotCalculable];
}

public static class EstimateRateSources
{
    public const string ConfiguredRate = "ConfiguredRate";
    public const string RecordedCost = "RecordedCost";
    public const string ManualAssumption = "ManualAssumption";
    public const string Missing = "Missing";
    public static readonly string[] All = [ConfiguredRate, RecordedCost, ManualAssumption, Missing];
}

public static class CostEntryStates
{
    public const string Provisional = "Provisional";
    public const string Verified = "Verified";
    public const string Finalized = "Finalized";
    public const string Reversed = "Reversed";
    public static readonly string[] All = [Provisional, Verified, Finalized, Reversed];
}

public static class CostSourceModules
{
    public const string Inventory = "Inventory";
    public const string Labor = "Labor";
    public const string Equipment = "Equipment";
    public const string Overhead = "Overhead";
    public const string Quality = "Quality";
    public const string Capa = "Capa";
    public const string Dispatch = "Dispatch";
    public const string External = "External";
    public const string Packaging = "Packaging";
    public const string Manual = "Manual";
    public const string Adjustment = "Adjustment";
    public static readonly string[] All =
        [Inventory, Labor, Equipment, Overhead, Quality, Capa, Dispatch, External, Packaging, Manual, Adjustment];
    public static readonly string[] ManualAllowed = [External, Packaging, Dispatch, Quality, Capa, Manual];
}

public static class LaborCategories
{
    public const string Setup = "Setup";
    public const string Production = "Production";
    public const string Inspection = "Inspection";
    public const string Rework = "Rework";
    public const string Packaging = "Packaging";
    public const string Other = "Other";
    public static readonly string[] All = [Setup, Production, Inspection, Rework, Packaging, Other];
}

public static class LaborEntryStatuses
{
    public const string PendingApproval = "PendingApproval";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
    public const string Adjusted = "Adjusted";
    public static readonly string[] All = [PendingApproval, Approved, Rejected, Adjusted];
}

public static class EquipmentUsageStatuses
{
    public const string PendingApproval = "PendingApproval";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
    public const string Adjusted = "Adjusted";
    public static readonly string[] All = [PendingApproval, Approved, Rejected, Adjusted];
}

public static class SharedBatchAllocationMethods
{
    public const string ProRataQuantity = "ProRataQuantity";
    public const string ProRataRuntime = "ProRataRuntime";
    public const string Equal = "Equal";
    public static readonly string[] All = [ProRataQuantity, ProRataRuntime, Equal];
}

public static class AdjustmentStatuses
{
    public const string PendingApproval = "PendingApproval";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
    public const string Cancelled = "Cancelled";
    public static readonly string[] All = [PendingApproval, Approved, Rejected, Cancelled];
}

public static class FinalizationStatuses
{
    public const string PendingApproval = "PendingApproval";
    public const string Finalized = "Finalized";
    public const string Rejected = "Rejected";
    public const string Superseded = "Superseded";
    public const string Reopened = "Reopened";
    public static readonly string[] All = [PendingApproval, Finalized, Rejected, Superseded, Reopened];
}

public static class CostingJobStatuses
{
    public const string Open = "Open";
    public const string AwaitingData = "AwaitingData";
    public const string AwaitingReview = "AwaitingReview";
    public const string ReadyForFinalization = "ReadyForFinalization";
    public const string Finalized = "Finalized";
    public const string AdjustmentPending = "AdjustmentPending";
    public const string Reopened = "Reopened";
    public static readonly string[] All = [Open, AwaitingData, AwaitingReview, ReadyForFinalization, Finalized, AdjustmentPending, Reopened];
}

public static class CostVarianceOutcomes
{
    public const string UnderBudget = "UnderBudget";
    public const string OnEstimate = "OnEstimate";
    public const string OverEstimate = "OverEstimate";
    public const string NotComparable = "NotComparable";
    public const string MissingActualData = "MissingActualData";
    public const string MissingEstimate = "MissingEstimate";
    public const string Provisional = "Provisional";
    public const string PendingFinalization = "PendingFinalization";
    public static readonly string[] All =
        [UnderBudget, OnEstimate, OverEstimate, NotComparable, MissingActualData, MissingEstimate, Provisional, PendingFinalization];
}

public static class MarginCategories
{
    public const string Negative = "Negative";
    public const string Zero = "Zero";
    public const string BelowTarget = "BelowTarget";
    public const string Healthy = "Healthy";
    public const string Unavailable = "Unavailable";
    public static readonly string[] All = [Negative, Zero, BelowTarget, Healthy, Unavailable];
}

public static class ProfitabilityBases
{
    public const string Finalized = "Finalized";
    public const string PreliminaryActual = "PreliminaryActual";
    public const string Unavailable = "Unavailable";
    public static readonly string[] All = [Finalized, PreliminaryActual, Unavailable];
}

public static class CostIssueCategories
{
    public const string MissingValuation = "MissingValuation";
    public const string MissingRate = "MissingRate";
    public const string MissingExchangeRate = "MissingExchangeRate";
    public const string MissingRevenue = "MissingRevenue";
    public const string MissingEstimate = "MissingEstimate";
    public const string MissingCostData = "MissingCostData";
    public static readonly string[] All =
        [MissingValuation, MissingRate, MissingExchangeRate, MissingRevenue, MissingEstimate, MissingCostData];
}

public static class CostIssueStatuses
{
    public const string Open = "Open";
    public const string Resolved = "Resolved";
}

public static class CostReconciliationStatuses
{
    public const string Passed = "Passed";
    public const string Failed = "Failed";
}

public sealed class CostingSettings
{
    public Guid OrgId { get; set; }
    public string ReportingCurrency { get; set; } = "USD";
    public string RevenueBasis { get; set; } = RevenueBases.ApprovedSellingPrice;
    public decimal TargetGrossMarginPercent { get; set; } = 30m;
    public decimal LowMarginThresholdPercent { get; set; } = 15m;
    public decimal VarianceTolerancePercent { get; set; } = 5m;
    public bool CostingEnabled { get; set; } = true;
    public bool EstimatesEnabled { get; set; } = true;
    public bool LaborCostingEnabled { get; set; } = true;
    public bool EquipmentCostingEnabled { get; set; } = true;
    public bool OverheadEnabled { get; set; } = true;
    public bool AnalyticsEnabled { get; set; } = true;
    public bool WipEnabled { get; set; } = true;
    public bool RequireApprovedEstimateForFinalization { get; set; } = true;
    public bool RequireProductionCompletionForFinalization { get; set; } = true;
    public bool RequireFinalizationApproval { get; set; }
    public bool RequireOverheadAllocationForFinalization { get; set; }
    public string RequiredCostCategoriesJson { get; set; } = "[]";
    public string MaterialCategoryRulesJson { get; set; } = "{}";
    public Guid UpdatedByMembershipId { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class CostCategory
{
    public Guid CategoryId { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Classification { get; set; } = CostClassifications.Direct;
    public string Kind { get; set; } = CostCategoryKinds.Material;
    public string CostBehavior { get; set; } = CostBehaviors.Variable;
    public string DefaultAllocationMethod { get; set; } = CostAllocationMethods.Direct;
    public bool IsActive { get; set; } = true;
    public bool IsSystemDefault { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public int SortOrder { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class CostPolicy
{
    public Guid PolicyId { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int Version { get; set; } = 1;
    public string Status { get; set; } = CostingStatuses.Draft;
    public string CostingMethod { get; set; } = "Actual";
    public string RoundingPolicy { get; set; } = "AwayFromZero4";
    public decimal VarianceThresholdPercent { get; set; } = 5m;
    public string RequiredSourceDataJson { get; set; } = "[]";
    public string? ChangeReason { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public Guid? ApprovedByMembershipId { get; set; }
    public DateTimeOffset? ApprovedAtUtc { get; set; }
    public DateTimeOffset? SubmittedAtUtc { get; set; }
    public DateTimeOffset? PublishedAtUtc { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class CostRate
{
    public Guid RateId { get; set; }
    public Guid OrgId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string RateType { get; set; } = CostRateTypes.Labor;
    public string ScopeType { get; set; } = CostRateScopes.Organization;
    public Guid? ResourceId { get; set; }
    public Guid? WorkcellId { get; set; }
    public string? CostCategoryCode { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "USD";
    public string RateUnit { get; set; } = CostRateUnits.Hour;
    public int Version { get; set; } = 1;
    public string Status { get; set; } = CostingStatuses.Draft;
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public string SourceDocument { get; set; } = string.Empty;
    public string? Notes { get; set; }
    public Guid? ApprovedByMembershipId { get; set; }
    public DateTimeOffset? ApprovedAtUtc { get; set; }
    public DateTimeOffset? SubmittedAtUtc { get; set; }
    public DateTimeOffset? PublishedAtUtc { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class ExchangeRate
{
    public Guid ExchangeRateId { get; set; }
    public Guid OrgId { get; set; }
    public string FromCurrency { get; set; } = "USD";
    public string ToCurrency { get; set; } = "USD";
    public decimal Rate { get; set; }
    public DateOnly EffectiveDate { get; set; }
    public string Source { get; set; } = string.Empty;
    public string? Notes { get; set; }
    public int Version { get; set; } = 1;
    public string Status { get; set; } = CostingStatuses.Approved;
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class CostEstimate
{
    public Guid EstimateId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CaseId { get; set; }
    public Guid? BranchId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Currency { get; set; } = "USD";
    public Guid PolicyId { get; set; }
    public int PolicyVersion { get; set; }
    public string Status { get; set; } = EstimateStatuses.Draft;
    public int CurrentVersionNumber { get; set; } = 1;
    public Guid? CurrentVersionId { get; set; }
    public string? IdempotencyKey { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class CostEstimateVersion
{
    public Guid EstimateVersionId { get; set; }
    public Guid OrgId { get; set; }
    public Guid EstimateId { get; set; }
    public int VersionNumber { get; set; }
    public string Status { get; set; } = EstimateStatuses.Draft;
    public string CostingCurrency { get; set; } = "USD";
    public string Completeness { get; set; } = EstimateCompleteness.NotCalculable;
    public decimal TotalDirect { get; set; }
    public decimal TotalIndirect { get; set; }
    public decimal TotalCost { get; set; }
    public decimal TotalMaterial { get; set; }
    public decimal TotalConsumables { get; set; }
    public decimal TotalLabor { get; set; }
    public decimal TotalEquipment { get; set; }
    public decimal TotalExternalServices { get; set; }
    public decimal TotalRework { get; set; }
    public decimal TotalScrap { get; set; }
    public decimal TotalPackagingDelivery { get; set; }
    public decimal TotalOverhead { get; set; }
    public string MissingInputsJson { get; set; } = "[]";
    public string CalculationSnapshotJson { get; set; } = "{}";
    public string? ChangeReason { get; set; }
    public Guid? SupersededByVersionId { get; set; }
    public Guid? SubmittedByMembershipId { get; set; }
    public DateTimeOffset? SubmittedAtUtc { get; set; }
    public Guid? ApprovedByMembershipId { get; set; }
    public DateTimeOffset? ApprovedAtUtc { get; set; }
    public Guid? RejectedByMembershipId { get; set; }
    public DateTimeOffset? RejectedAtUtc { get; set; }
    public string? RejectionReason { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class CostEstimateLine
{
    public Guid EstimateLineId { get; set; }
    public Guid OrgId { get; set; }
    public Guid EstimateVersionId { get; set; }
    public Guid CostCategoryId { get; set; }
    public string CategoryCode { get; set; } = string.Empty;
    public string Classification { get; set; } = CostClassifications.Direct;
    public string Kind { get; set; } = CostCategoryKinds.Material;
    public string Description { get; set; } = string.Empty;
    public string SourceType { get; set; } = "ManualAssumption";
    public Guid? SourceRecordId { get; set; }
    public Guid? ItemId { get; set; }
    public Guid? CaseLineId { get; set; }
    public decimal Quantity { get; set; }
    public string Unit { get; set; } = "unit";
    public decimal? UnitRate { get; set; }
    public string RateSource { get; set; } = EstimateRateSources.Missing;
    public string? AssumptionNote { get; set; }
    public decimal Amount { get; set; }
    public bool MissingRate { get; set; }
    public int SortOrder { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class CostEntry
{
    public Guid EntryId { get; set; }
    public Guid OrgId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid? CaseId { get; set; }
    public Guid? CaseLineId { get; set; }
    public Guid? ProductionTaskId { get; set; }
    public Guid? ProductionOperationId { get; set; }
    public Guid? WorkcenterId { get; set; }
    public Guid? EquipmentId { get; set; }
    public Guid? TechnicianMembershipId { get; set; }
    public Guid CostCategoryId { get; set; }
    public string CategoryCode { get; set; } = string.Empty;
    public string Classification { get; set; } = CostClassifications.Direct;
    public string CostKind { get; set; } = CostCategoryKinds.Material;
    public string SourceModule { get; set; } = CostSourceModules.Manual;
    public string SourceRecordType { get; set; } = string.Empty;
    public Guid? SourceRecordId { get; set; }
    public string SourceReference { get; set; } = string.Empty;
    public string IdempotencyKey { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public string Unit { get; set; } = "unit";
    public decimal? UnitRate { get; set; }
    public decimal OriginalAmount { get; set; }
    public string OriginalCurrency { get; set; } = "USD";
    public decimal? ExchangeRate { get; set; }
    public Guid? ExchangeRateId { get; set; }
    public DateOnly? ExchangeRateDate { get; set; }
    public decimal? ConvertedAmount { get; set; }
    public string ReportingCurrency { get; set; } = "USD";
    public Guid? RateId { get; set; }
    public int? RateVersion { get; set; }
    public Guid? CostPolicyId { get; set; }
    public int? CostPolicyVersion { get; set; }
    public string EntryState { get; set; } = CostEntryStates.Provisional;
    public bool IsAllocation { get; set; }
    public bool IsAdjustment { get; set; }
    public bool IsRework { get; set; }
    public bool IsManual { get; set; }
    public Guid? ReversalOfEntryId { get; set; }
    public Guid? ReversedByEntryId { get; set; }
    public Guid? RelatedNonconformanceId { get; set; }
    public Guid? RelatedCapaActionId { get; set; }
    public Guid? RelatedInspectionId { get; set; }
    public DateOnly EffectiveDate { get; set; }
    public DateTimeOffset RecordedAtUtc { get; set; }
    public Guid? RecordedByMembershipId { get; set; }
    public string CalculationSnapshotJson { get; set; } = "{}";
    public string? Notes { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class CostEntryHistory
{
    public Guid HistoryId { get; set; }
    public Guid OrgId { get; set; }
    public Guid EntryId { get; set; }
    public string Action { get; set; } = string.Empty;
    public Guid? ActorMembershipId { get; set; }
    public DateTimeOffset OccurredAtUtc { get; set; }
    public string? Reason { get; set; }
    public string? DetailsJson { get; set; }
}

public sealed class LaborEntry
{
    public Guid LaborEntryId { get; set; }
    public Guid OrgId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid CaseId { get; set; }
    public Guid? TaskId { get; set; }
    public Guid? OperationId { get; set; }
    public Guid? WorkcenterId { get; set; }
    public Guid TechnicianMembershipId { get; set; }
    public DateOnly WorkDate { get; set; }
    public DateTimeOffset StartAtUtc { get; set; }
    public DateTimeOffset EndAtUtc { get; set; }
    public int BreakMinutes { get; set; }
    public int DurationMinutes { get; set; }
    public string LaborCategory { get; set; } = LaborCategories.Production;
    public bool IsRework { get; set; }
    public string? Note { get; set; }
    public string Status { get; set; } = LaborEntryStatuses.PendingApproval;
    public Guid? AdjustmentOfLaborEntryId { get; set; }
    public string? AdjustmentReason { get; set; }
    public Guid? CostEntryId { get; set; }
    public bool MissingRate { get; set; }
    public string? RejectionReason { get; set; }
    public Guid? ApprovedByMembershipId { get; set; }
    public DateTimeOffset? ApprovedAtUtc { get; set; }
    public Guid? RejectedByMembershipId { get; set; }
    public DateTimeOffset? RejectedAtUtc { get; set; }
    public string? OpKey { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class EquipmentUsageEntry
{
    public Guid UsageId { get; set; }
    public Guid OrgId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid CaseId { get; set; }
    public Guid? TaskId { get; set; }
    public Guid? OperationId { get; set; }
    public Guid? WorkcenterId { get; set; }
    public Guid EquipmentId { get; set; }
    public DateOnly WorkDate { get; set; }
    public DateTimeOffset StartedAtUtc { get; set; }
    public DateTimeOffset EndedAtUtc { get; set; }
    public int SetupMinutes { get; set; }
    public int RuntimeMinutes { get; set; }
    public string? Note { get; set; }
    public string Status { get; set; } = EquipmentUsageStatuses.PendingApproval;
    public Guid? AdjustmentOfUsageId { get; set; }
    public string? AdjustmentReason { get; set; }
    public Guid? CostEntryId { get; set; }
    public bool MissingRate { get; set; }
    public string? RejectionReason { get; set; }
    public Guid? ApprovedByMembershipId { get; set; }
    public DateTimeOffset? ApprovedAtUtc { get; set; }
    public Guid? RejectedByMembershipId { get; set; }
    public DateTimeOffset? RejectedAtUtc { get; set; }
    public string? OpKey { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class SharedEquipmentBatch
{
    public Guid BatchId { get; set; }
    public Guid OrgId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid? WorkcenterId { get; set; }
    public Guid EquipmentId { get; set; }
    public DateOnly WorkDate { get; set; }
    public DateTimeOffset StartedAtUtc { get; set; }
    public DateTimeOffset EndedAtUtc { get; set; }
    public int SetupMinutes { get; set; }
    public int RuntimeMinutes { get; set; }
    public decimal TotalQuantity { get; set; }
    public string AllocationMethod { get; set; } = SharedBatchAllocationMethods.ProRataQuantity;
    public string? Note { get; set; }
    public string Status { get; set; } = EquipmentUsageStatuses.PendingApproval;
    public bool MissingRate { get; set; }
    public string? RejectionReason { get; set; }
    public Guid? ApprovedByMembershipId { get; set; }
    public DateTimeOffset? ApprovedAtUtc { get; set; }
    public Guid? RejectedByMembershipId { get; set; }
    public DateTimeOffset? RejectedAtUtc { get; set; }
    public string? ResultSnapshotJson { get; set; }
    public string? OpKey { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class SharedEquipmentBatchAllocation
{
    public Guid AllocationId { get; set; }
    public Guid OrgId { get; set; }
    public Guid BatchId { get; set; }
    public Guid CaseId { get; set; }
    public Guid? TaskId { get; set; }
    public decimal Quantity { get; set; }
    public decimal? RuntimeMinutes { get; set; }
    public decimal? ShareFactor { get; set; }
    public decimal? AllocatedCost { get; set; }
    public Guid? CostEntryId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class OverheadPolicy
{
    public Guid PolicyId { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public Guid CategoryId { get; set; }
    public string CategoryCode { get; set; } = string.Empty;
    public string Classification { get; set; } = CostClassifications.Indirect;
    public string AllocationMethod { get; set; } = CostAllocationMethods.LaborHours;
    public decimal? Rate { get; set; }
    public string? FormulaJson { get; set; }
    public string Currency { get; set; } = "USD";
    public string SourceDocument { get; set; } = string.Empty;
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public int Version { get; set; } = 1;
    public string Status { get; set; } = CostingStatuses.Draft;
    public string? ChangeReason { get; set; }
    public Guid? ApprovedByMembershipId { get; set; }
    public DateTimeOffset? ApprovedAtUtc { get; set; }
    public DateTimeOffset? SubmittedAtUtc { get; set; }
    public DateTimeOffset? PublishedAtUtc { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class OverheadAllocation
{
    public Guid AllocationId { get; set; }
    public Guid OrgId { get; set; }
    public Guid PolicyId { get; set; }
    public int PolicyVersion { get; set; }
    public string RunKey { get; set; } = string.Empty;
    public Guid? CaseId { get; set; }
    public Guid? TaskId { get; set; }
    public DateOnly PeriodStart { get; set; }
    public DateOnly PeriodEnd { get; set; }
    public string CategoryCode { get; set; } = string.Empty;
    public string AllocationMethod { get; set; } = string.Empty;
    public decimal SourceExpenseAmount { get; set; }
    public string SourceReference { get; set; } = string.Empty;
    public decimal BasisTotal { get; set; }
    public decimal BasisValue { get; set; }
    public decimal TotalPool { get; set; }
    public decimal AllocatedAmount { get; set; }
    public string Currency { get; set; } = "USD";
    public string Status { get; set; } = "Allocated";
    public Guid? CostEntryId { get; set; }
    public string CalculationSnapshotJson { get; set; } = "{}";
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class CostAdjustment
{
    public Guid AdjustmentId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CaseId { get; set; }
    public Guid? OriginalEntryId { get; set; }
    public string Description { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "USD";
    public decimal? ConvertedAmount { get; set; }
    public decimal? ExchangeRate { get; set; }
    public Guid? ExchangeRateId { get; set; }
    public string ReportingCurrency { get; set; } = "USD";
    public Guid CostCategoryId { get; set; }
    public string CategoryCode { get; set; } = string.Empty;
    public string Classification { get; set; } = CostClassifications.Direct;
    public string CostKind { get; set; } = CostCategoryKinds.Material;
    public DateOnly EffectiveDate { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string EvidenceReference { get; set; } = string.Empty;
    public string Status { get; set; } = AdjustmentStatuses.PendingApproval;
    public Guid RequestedByMembershipId { get; set; }
    public DateTimeOffset RequestedAtUtc { get; set; }
    public Guid? DecidedByMembershipId { get; set; }
    public DateTimeOffset? DecidedAtUtc { get; set; }
    public string? DecisionNote { get; set; }
    public Guid? ResultingEntryId { get; set; }
    public Guid? ResultingFinalizationId { get; set; }
    public string? IdempotencyKey { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class JobCostFinalization
{
    public Guid FinalizationId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CaseId { get; set; }
    public int Version { get; set; }
    public string Status { get; set; } = FinalizationStatuses.Finalized;
    public string ReportingCurrency { get; set; } = "USD";
    public string RevenueBasis { get; set; } = RevenueBases.ApprovedSellingPrice;
    public decimal TotalCost { get; set; }
    public decimal DirectCost { get; set; }
    public decimal IndirectCost { get; set; }
    public decimal RevenueAmount { get; set; }
    public decimal? GrossProfit { get; set; }
    public decimal? GrossMarginPercent { get; set; }
    public decimal? VariableCost { get; set; }
    public decimal? ContributionMargin { get; set; }
    public string Completeness { get; set; } = "Complete";
    public string? OutstandingExclusions { get; set; }
    public string CostEntryIdsJson { get; set; } = "[]";
    public string ComponentBreakdownJson { get; set; } = "{}";
    public string SnapshotJson { get; set; } = "{}";
    public Guid? SupersedesFinalizationId { get; set; }
    public Guid RequestedByMembershipId { get; set; }
    public DateTimeOffset RequestedAtUtc { get; set; }
    public Guid? DecidedByMembershipId { get; set; }
    public DateTimeOffset? DecidedAtUtc { get; set; }
    public string? DecisionNote { get; set; }
    public Guid? ReopenedByMembershipId { get; set; }
    public DateTimeOffset? ReopenedAtUtc { get; set; }
    public string? ReopenReason { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class CostReopening
{
    public Guid ReopenId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CaseId { get; set; }
    public Guid FinalizationId { get; set; }
    public string Reason { get; set; } = string.Empty;
    public Guid ReopenedByMembershipId { get; set; }
    public DateTimeOffset ReopenedAtUtc { get; set; }
}

public sealed class CostDataIssue
{
    public Guid IssueId { get; set; }
    public Guid OrgId { get; set; }
    public Guid? CaseId { get; set; }
    public string SourceModule { get; set; } = string.Empty;
    public string SourceRecordType { get; set; } = string.Empty;
    public Guid? SourceRecordId { get; set; }
    public string Category { get; set; } = CostIssueCategories.MissingCostData;
    public string Description { get; set; } = string.Empty;
    public string Status { get; set; } = CostIssueStatuses.Open;
    public DateTimeOffset DetectedAtUtc { get; set; }
    public DateTimeOffset? ResolvedAtUtc { get; set; }
    public string SnapshotJson { get; set; } = "{}";
    public byte[] RowVersion { get; set; } = [];
}

public sealed class CostReconciliation
{
    public Guid ReconciliationId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CaseId { get; set; }
    public Guid? FinalizationId { get; set; }
    public string OverallStatus { get; set; } = CostReconciliationStatuses.Passed;
    public string FindingsJson { get; set; } = "[]";
    public Guid CheckedByMembershipId { get; set; }
    public DateTimeOffset CheckedAtUtc { get; set; }
}
