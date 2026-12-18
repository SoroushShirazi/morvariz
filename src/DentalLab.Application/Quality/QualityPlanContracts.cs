// Module 07: Advanced Quality Plans API/application contracts. DTOs use stable
// machine codes; English prose lives in explanations for audit reconstruction
// while frontend copy is localized separately.

using System.Text.Json;

namespace DentalLab.Application.Quality;

// ---- Settings ----
public sealed record QualityProgramSettingsView(
    bool RequirePublishedPlanForAcceptedCases, bool AllowConditionalAcceptance,
    DateTimeOffset UpdatedAtUtc, string RowVersion);

public sealed record QualityProgramSettingsInput(
    bool? RequirePublishedPlanForAcceptedCases, bool? AllowConditionalAcceptance, string? ExpectedRowVersion);

// ---- Stages ----
public sealed record QualityStageView(
    Guid StageId, string Code, string Name, string? Description, int Sequence,
    string? ProductCategory, string? ProcessKey, bool IsMandatory, bool RequiresApproval,
    string GateBehavior, Guid? RequiredSkillId, int? MinProficiencyOrdinal,
    Guid? RequiredCertificationTypeId, string? RequiredPermission, bool IsActive,
    IReadOnlyList<Guid> PrerequisiteStageIds, DateTimeOffset UpdatedAtUtc, string RowVersion);

public sealed record QualityStageInput(
    string Code, string Name, string? Description, int? Sequence,
    string? ProductCategory, string? ProcessKey, bool? IsMandatory, bool? RequiresApproval,
    string? GateBehavior, Guid? RequiredSkillId, int? MinProficiencyOrdinal,
    Guid? RequiredCertificationTypeId, string? RequiredPermission, bool? IsActive,
    IReadOnlyList<Guid>? PrerequisiteStageIds, string? ExpectedRowVersion);

// ---- Typed inspection template schema ----
public static class QualityFieldTypes
{
    public const string ShortText = "ShortText";
    public const string LongText = "LongText";
    public const string Integer = "Integer";
    public const string Decimal = "Decimal";
    public const string Boolean = "Boolean";
    public const string SingleSelect = "SingleSelect";
    public const string MultiSelect = "MultiSelect";
    public const string Radio = "Radio";
    public const string Checkbox = "Checkbox";
    public const string Date = "Date";
    public const string Time = "Time";
    public const string DateTime = "DateTime";
    public const string File = "File";
    public const string Image = "Image";
    public const string NumericMeasurement = "NumericMeasurement";
    public const string PassFail = "PassFail";
    public const string PassFailNA = "PassFailNA";
    public const string Rating = "Rating";
    public static readonly string[] All =
    [
        ShortText, LongText, Integer, Decimal, Boolean, SingleSelect, MultiSelect, Radio, Checkbox,
        Date, Time, DateTime, File, Image, NumericMeasurement, PassFail, PassFailNA, Rating
    ];
}

public static class QualityRuleOperators
{
    public const string Equals = "Equals";
    public const string NotEquals = "NotEquals";
    public const string GreaterThan = "GreaterThan";
    public const string GreaterThanOrEqual = "GreaterThanOrEqual";
    public const string LessThan = "LessThan";
    public const string LessThanOrEqual = "LessThanOrEqual";
    public const string In = "In";
    public const string NotIn = "NotIn";
    public const string IsEmpty = "IsEmpty";
    public const string IsNotEmpty = "IsNotEmpty";
    public static readonly string[] All =
    [
        Equals, NotEquals, GreaterThan, GreaterThanOrEqual, LessThan, LessThanOrEqual,
        In, NotIn, IsEmpty, IsNotEmpty
    ];
}

public static class QualityCriticalities
{
    public const string Critical = "Critical";
    public const string Major = "Major";
    public const string Minor = "Minor";
    public static readonly string[] All = [Critical, Major, Minor];
}

public static class QualityFailureCategories
{
    public const string DimensionalDeviation = "DimensionalDeviation";
    public const string SurfaceDefect = "SurfaceDefect";
    public const string MaterialDefect = "MaterialDefect";
    public const string DesignIssue = "DesignIssue";
    public const string ManufacturingIssue = "ManufacturingIssue";
    public const string ProcessDeviation = "ProcessDeviation";
    public const string MissingEvidence = "MissingEvidence";
    public const string IncompleteInspection = "IncompleteInspection";
    public const string EquipmentIssue = "EquipmentIssue";
    public const string Other = "Other";
    public static readonly string[] All =
    [
        DimensionalDeviation, SurfaceDefect, MaterialDefect, DesignIssue, ManufacturingIssue,
        ProcessDeviation, MissingEvidence, IncompleteInspection, EquipmentIssue, Other
    ];
}

public static class QualityEvidenceRules
{
    public const string Never = "Never";
    public const string Always = "Always";
    public const string OnFailure = "OnFailure";
    public const string OnSelectedResult = "OnSelectedResult";
    public static readonly string[] All = [Never, Always, OnFailure, OnSelectedResult];
}

public sealed record QualityConditionRule(
    string Field, string Operator, string? Value = null, IReadOnlyList<string>? Values = null);

public sealed record QualityConditionGroup(
    string Mode, IReadOnlyList<QualityConditionRule>? Rules = null,
    IReadOnlyList<QualityConditionGroup>? Groups = null);

public sealed record QualityInspectorRequirementSpec(
    Guid? SkillId = null, int? MinLevelOrdinal = null, Guid? CertificationTypeId = null,
    Guid? WorkcenterRequirementId = null, string? RequiredPermission = null);

public sealed record QualityTemplateField(
    string Id, string Code, string Label, string Type, bool Required = true,
    string? Description = null, string? Instructions = null, IReadOnlyList<string>? Options = null,
    string? Unit = null, decimal? Min = null, decimal? Max = null, decimal? Target = null,
    decimal? Tolerance = null, bool? MinInclusive = null, bool? MaxInclusive = null,
    int? Precision = null, string? Category = null, string? Criticality = null,
    string? FailureCategory = null, string? EvidenceRule = null,
    IReadOnlyList<string>? EvidenceOnResults = null, bool AllowNa = false,
    bool AllowConditional = false, string? InstrumentRequired = null, int? Order = null,
    QualityConditionGroup? Condition = null);

public sealed record QualityTemplateSection(
    string Id, string Title, string? Description, int Order, IReadOnlyList<QualityTemplateField> Fields);

public sealed record QualityTemplateSchema(
    IReadOnlyList<QualityTemplateSection> Sections,
    bool ReviewRequired = false,
    string? Instructions = null,
    QualityInspectorRequirementSpec? InspectorRequirements = null);

public sealed record ValidateTemplateSchemaRequest(QualityTemplateSchema? Schema);
public sealed record ValidateTemplateSchemaResponse(bool Valid, IReadOnlyList<string> Errors, QualityTemplateSchema? Normalized);

// ---- Template lifecycle DTOs ----
public sealed record CreateInspectionTemplateRequest(string Code, string Name, string? Description, string? Category, QualityTemplateSchema Schema, string? ChangeReason);
public sealed record AddInspectionTemplateVersionRequest(QualityTemplateSchema Schema, string? ChangeReason);
public sealed record UpdateInspectionTemplateDraftRequest(
    string Name, string? Description, string? Category, QualityTemplateSchema Schema,
    string? ChangeReason, string? ExpectedRowVersion);
public sealed record InspectionTemplateVersionView(
    Guid TemplateVersionId, Guid TemplateId, int VersionNumber, string Status, string? ChangeReason,
    QualityTemplateSchema Schema, Guid CreatedByMembershipId, DateTimeOffset CreatedAtUtc,
    DateTimeOffset? SubmittedAtUtc, Guid? SubmittedByMembershipId,
    DateTimeOffset? ApprovedAtUtc, Guid? ApprovedByMembershipId,
    DateTimeOffset? PublishedAtUtc, Guid? PublishedByMembershipId,
    DateTimeOffset? SupersededAtUtc, Guid? SupersededByVersionId, DateTimeOffset UpdatedAtUtc, string RowVersion);
public sealed record InspectionTemplateView(
    Guid TemplateId, string Code, string Name, string? Description, string? Category, string Status,
    Guid? CurrentVersionId, int CurrentVersionNumber, int VersionCount,
    Guid CreatedByMembershipId, DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc, string RowVersion,
    InspectionTemplateVersionView? CurrentVersion = null);

// ---- Quality plans ----
public sealed record QualityPlanRuleInput(string RuleKind, string? MatchValue, Guid? MatchId);
public sealed record QualityPlanRuleView(Guid RuleId, string RuleKind, string? MatchValue, Guid? MatchId);
public sealed record QualityPlanStageBindingInput(
    string StageCode, Guid TemplateVersionId, bool? Mandatory, bool? RequiresReview, string? GateBehavior);
public sealed record QualityPlanStageBindingView(
    string StageCode, string StageName, Guid StageId, Guid TemplateId, string TemplateCode, string TemplateName,
    Guid TemplateVersionId, int TemplateVersionNumber, bool Mandatory, bool RequiresReview,
    string GateBehavior, bool AllowConditionalAcceptance, QualityInspectorRequirementSpec? InspectorRequirements);
public sealed record QualityPlanDefinitionInput(
    int Priority, bool IsMandatory, bool AllowConditionalAcceptance,
    DateTimeOffset? EffectiveFromUtc, DateTimeOffset? EffectiveToUtc, string? ChangeReason,
    IReadOnlyList<QualityPlanStageBindingInput> Stages, IReadOnlyList<QualityPlanRuleInput> Rules);
public sealed record CreateQualityPlanRequest(
    string Code, string Name, string? Description, Guid? OwnerMembershipId, QualityPlanDefinitionInput Definition);
public sealed record UpdateQualityPlanDraftRequest(QualityPlanDefinitionInput Definition, string? ExpectedRowVersion);
public sealed record CreateQualityPlanVersionRequest(QualityPlanDefinitionInput? Definition);
public sealed record QualityPlanVersionView(
    Guid PlanVersionId, Guid PlanId, int VersionNumber, string Status, int Priority, bool IsMandatory,
    bool AllowConditionalAcceptance, string? ChangeReason,
    DateTimeOffset? EffectiveFromUtc, DateTimeOffset? EffectiveToUtc,
    IReadOnlyList<QualityPlanStageBindingView> Stages, IReadOnlyList<QualityPlanRuleView> Rules,
    DateTimeOffset? SubmittedAtUtc, Guid? SubmittedByMembershipId,
    DateTimeOffset? ApprovedAtUtc, Guid? ApprovedByMembershipId,
    DateTimeOffset? PublishedAtUtc, Guid? PublishedByMembershipId,
    DateTimeOffset? SupersededAtUtc, Guid? SupersededByVersionId,
    Guid CreatedByMembershipId, DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc, string RowVersion);
public sealed record QualityPlanView(
    Guid PlanId, string Code, string Name, string? Description, Guid OwnerMembershipId, string? OwnerName,
    string Status, Guid? CurrentVersionId, int CurrentVersionNumber, int VersionCount,
    Guid CreatedByMembershipId, DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc, string RowVersion,
    QualityPlanVersionView? CurrentVersion = null);

// ---- Applicability ----
public sealed record QualityCaseContextView(
    Guid CaseId, string CaseNumber, string CaseStatus, Guid? BranchId,
    IReadOnlyList<string> ProductCategories, IReadOnlyList<string> RestorationTypes,
    IReadOnlyList<string> Materials, IReadOnlyList<string> ImplantSystems,
    IReadOnlyList<string> ProcessKeys, IReadOnlyList<Guid> WorkcellIds,
    IReadOnlyList<string> EquipmentCategories, DateTimeOffset EvaluatedAtUtc);

public static class ApplicabilityDecisions
{
    public const string Applicable = "Applicable";
    public const string None = "None";
    public const string MissingPlan = "MissingPlan";
    public const string Conflict = "Conflict";
}

public sealed record ApplicablePlanView(
    Guid PlanId, string Code, string Name, Guid PlanVersionId, int VersionNumber, int Priority,
    bool IsMandatory, bool AllowConditionalAcceptance,
    IReadOnlyList<QualityPlanStageBindingView> Stages, IReadOnlyList<QualityPlanRuleView> MatchedRules,
    IReadOnlyList<string> Reasons);
public sealed record ApplicabilityConflictView(string Code, string Message, IReadOnlyList<string> PlanCodes);
public sealed record QualityApplicabilityResultView(
    Guid CaseId, string Decision, string Summary, QualityCaseContextView Context,
    IReadOnlyList<ApplicablePlanView> Plans, IReadOnlyList<ApplicabilityConflictView> Conflicts,
    DateTimeOffset EvaluatedAtUtc);

public sealed record EvaluateApplicabilityRequest(Guid CaseId, Guid? BranchId = null);
public sealed record GeneratePlanInspectionsRequest(Guid CaseId, string? OpKey = null, Guid? TaskId = null, string? OperationKey = null, Guid? WorkcellId = null, DateTimeOffset? DueDateUtc = null);
public sealed record PlanInspectionBatchView(
    Guid CaseId, QualityApplicabilityResultView Applicability,
    IReadOnlyList<PlanInspectionListItemView> Inspections, int CreatedCount, int ExistingCount);

// ---- Inspections ----
public sealed record QualityInspectionValueView(
    string FieldCode, string FieldLabel, string FieldType, string? ValueText, decimal? NumericValue,
    string? EnteredUnit, string? NormalizedUnit, decimal? NormalizedValue, decimal? Min, decimal? Max,
    bool MinInclusive, bool MaxInclusive, string? Status, string? Message, string? Criticality,
    JsonElement? Evaluation, Guid RecordedByMembershipId, DateTimeOffset RecordedAtUtc, string RowVersion);
public sealed record QualityInspectionEvidenceView(
    Guid EvidenceId, Guid InspectionId, string? FieldCode, string? Description, string FileName,
    string ContentType, long SizeBytes, string Sha256, Guid UploadedByMembershipId, DateTimeOffset CreatedAtUtc);
public sealed record QualityInspectionAssignmentView(
    Guid AssignmentId, Guid InspectionId, Guid MembershipId, string? MemberName, string Role,
    string Action, string? Reason, Guid ActorMembershipId, DateTimeOffset OccurredAtUtc);
public sealed record QualityDecisionExplanationView(
    string Outcome, string Summary, IReadOnlyList<string> PassedFields, IReadOnlyList<string> FailedFields,
    IReadOnlyList<string> MissingFields, IReadOnlyList<string> InvalidFields,
    IReadOnlyList<string> MissingEvidenceFields, IReadOnlyList<string> Warnings,
    IReadOnlyList<string> AppliedPolicyCodes, bool ReviewRequired, bool ConditionalAccepted,
    DateTimeOffset? ConditionalValidUntilUtc, string? ConditionalRestrictions,
    IReadOnlyList<QualityFieldExplanationView> Fields);
public sealed record QualityFieldExplanationView(
    string FieldCode, string FieldLabel, string FieldType, string Status, bool Active, bool Required,
    string Criticality, string? Message, string? RawValue, decimal? NormalizedValue,
    string? NormalizedUnit, decimal? Min, decimal? Max, bool MinInclusive, bool MaxInclusive,
    string? EvidenceRule, int EvidenceCount, bool EvidenceSatisfied);
public sealed record PlanInspectionListItemView(
    Guid InspectionId, Guid CaseId, string? CaseNumber, Guid? TaskId,
    Guid PlanId, string? PlanCode, string? PlanName, Guid PlanVersionId, int PlanVersionNumber,
    Guid TemplateId, string? TemplateCode, string? TemplateName, Guid TemplateVersionId, int TemplateVersionNumber,
    string StageCode, string StageName, int StageSequence, string Status, string DecisionOutcome,
    string? DecisionSummary, string? Priority, DateTimeOffset? DueDateUtc,
    Guid? AssignedInspectorMembershipId, string? AssignedInspectorName,
    Guid? InspectorMembershipId, string? InspectorName,
    Guid? ReviewerMembershipId, string? ReviewerName,
    string? ReviewNote, string? OperationKey, Guid? WorkcellId,
    Guid? OriginalInspectionId, Guid? ReworkTaskId, Guid? HoldId, Guid? NonconformanceId,
    DateTimeOffset? StartedAtUtc, DateTimeOffset? SubmittedAtUtc, DateTimeOffset? DecidedAtUtc,
    DateTimeOffset? CompletedAtUtc, DateTimeOffset? ConditionalValidUntilUtc,
    string? ConditionalRestrictions, string? ConditionalReason,
    Guid CreatedByMembershipId, DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc, string RowVersion);
public sealed record PlanInspectionDetailView(
    PlanInspectionListItemView Summary, QualityTemplateSchema SnapshotSchema,
    IReadOnlyDictionary<string, JsonElement> DraftValues,
    IReadOnlyList<QualityInspectionValueView> Results,
    IReadOnlyList<QualityInspectionEvidenceView> Evidence,
    IReadOnlyList<QualityInspectionAssignmentView> Assignments,
    QualityDecisionExplanationView? Decision, string? EvidenceNote,
    IReadOnlyList<QualityPlanNonconformanceView> Nonconformances,
    QualityPlanHoldView? ActiveHold);
public sealed record CreatePlanInspectionRequest(
    Guid CaseId, Guid PlanVersionId, string StageCode, Guid? AssignedInspectorMembershipId = null,
    Guid? TaskId = null, string? OperationKey = null, Guid? WorkcellId = null,
    string? Priority = null, DateTimeOffset? DueDateUtc = null,
    Guid? OriginalInspectionId = null, string? OpKey = null);
public sealed record AssignPlanInspectionRequest(Guid MembershipId, string? Reason, DateTimeOffset? DueDateUtc, string? ExpectedRowVersion);
public sealed record SaveInspectionValuesRequest(Dictionary<string, JsonElement>? Values, string? Note, string? ExpectedRowVersion);
public sealed record SubmitPlanInspectionRequest(Dictionary<string, JsonElement>? Values, string? Note, string? ExpectedRowVersion, string? OpKey = null);
public sealed record ReviewPlanInspectionRequest(string Decision, string? Note, string? ExpectedRowVersion);
public sealed record ConditionalAcceptRequest(string Reason, string Restrictions, DateTimeOffset ValidUntilUtc, string? ExpectedRowVersion);
public sealed record ReinspectRequest(Guid? AssignedInspectorMembershipId, string? Priority, DateTimeOffset? DueDateUtc, string? OpKey, string? ExpectedRowVersion);
public sealed record CancelPlanInspectionRequest(string Reason, string? ExpectedRowVersion);
public static class QualityInspectionReviewDecisions
{
    public const string Approve = "Approve";
    public const string Reject = "Reject";
    public const string RequestEvidence = "RequestEvidence";
    public const string RequestReinspection = "RequestReinspection";
}
public sealed record QualityPlanInspectionSnapshot(
    QualityPlanStageBindingView Binding, QualityTemplateSchema Schema);
public sealed record OrderResponse(Guid OrderId);
public sealed record PlanInspectionPageView(IReadOnlyList<PlanInspectionListItemView> Items, int Total, int Page, int PageSize);
public sealed record InspectionHistoryView(IReadOnlyList<QualityInspectionAssignmentView> Assignments, IReadOnlyList<QualityPlanNonconformanceView> Nonconformances, IReadOnlyList<QualityPlanHoldView> Holds);
public sealed record QualityEvidenceFile(Guid EvidenceId, string FileName, string ContentType, long SizeBytes, Stream Content) : IDisposable
{
    public void Dispose() => Content.Dispose();
}

// ---- Nonconformances ----
public sealed record QualityPlanNonconformanceView(
    Guid NcrId, Guid CaseId, string? CaseNumber, Guid? InspectionId, Guid? PlanVersionId, Guid? TemplateVersionId,
    IReadOnlyList<string> FailedCriteria, string Category, string Severity, string Title, string Description,
    Guid? EvidenceId, string Status, string Disposition, string? DispositionNote,
    Guid? AssignedToMembershipId, string? AssignedToName, Guid? ReworkTaskId, Guid? ReinspectionId,
    string? ResolutionNote, Guid CreatedByMembershipId, DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc, DateTimeOffset? ClosedAtUtc, string RowVersion);
public sealed record CreatePlanNonconformanceRequest(
    Guid CaseId, Guid? InspectionId, string Category, string Severity, string Title, string Description,
    Guid? EvidenceId, Guid? AssignedToMembershipId, string? OpKey);
public sealed record DispositionPlanNonconformanceRequest(string Disposition, string Note, Guid? AssignedToMembershipId, string? ExpectedRowVersion);
public sealed record RequestPlanReworkRequest(
    string Title, string? Notes, Guid? AssignedMembershipId, DateOnly? DueDate,
    Guid? RequiredSkillId, string? Priority, string? ExpectedRowVersion);
public sealed record ClosePlanNonconformanceRequest(string ResolutionNote, string? ExpectedRowVersion);
public sealed record UpdatePlanNonconformanceRequest(string? Severity, string? Category, Guid? AssignedToMembershipId, string? ExpectedRowVersion);
public sealed record QualityPlanNonconformancePageView(IReadOnlyList<QualityPlanNonconformanceView> Items, int Total, int Page, int PageSize);

// ---- Holds ----
public sealed record QualityPlanHoldView(
    Guid HoldId, Guid CaseId, string? CaseNumber, Guid? InspectionId, Guid? NcrId,
    string ScopeKind, Guid ScopeId, string Reason, string Trigger, string RequiredAction,
    string Status, Guid? AssignedToMembershipId, string? AssignedToName,
    Guid? LegacyHoldId, Guid CreatedByMembershipId, DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc, Guid? ReleasedByMembershipId, DateTimeOffset? ReleasedAtUtc,
    string? ReleaseNote, string RowVersion);
public sealed record CreatePlanHoldRequest(
    Guid CaseId, Guid? InspectionId, Guid? NcrId, string ScopeKind, Guid? ScopeId,
    string Reason, string RequiredAction, Guid? AssignedToMembershipId);
public sealed record AssignPlanHoldRequest(Guid MembershipId, string? Note, string? ExpectedRowVersion);
public sealed record PlanHoldDecisionRequest(string? Note, string? ExpectedRowVersion);
public sealed record QualityPlanHoldPageView(IReadOnlyList<QualityPlanHoldView> Items, int Total, int Page, int PageSize);

// ---- Releases (extended views over existing QualityRelease) ----
public sealed record QualityReleaseQueueItemView(
    Guid ReleaseId, Guid CaseId, string CaseNumber, Guid? BranchId, string Status,
    Guid? FinalInspectionId, string? RequestNote, Guid RequestedByMembershipId, string? RequestedByName,
    DateTimeOffset RequestedAtUtc, Guid? DecidedByMembershipId, string? DecidedByName,
    DateTimeOffset? DecidedAtUtc, string? DecisionNote, Guid? RestrictedByMembershipId,
    DateTimeOffset? RestrictedAtUtc, string? RestrictionReason,
    IReadOnlyList<ReleaseCheckView> RequestChecks, IReadOnlyList<ReleaseCheckView> DecisionChecks);
public sealed record QualityReleaseQueuePageView(IReadOnlyList<QualityReleaseQueueItemView> Items, int Total, int Page, int PageSize);

// ---- Analytics ----
public sealed record AnalyticsMetricView(
    string Code, string LabelCode, decimal Value, string UnitCode, string Source,
    string CalculationRule, string Window);
public sealed record StageAnalyticsRowView(
    string StageCode, string StageName, int Total, int Passed, int Failed, int UnderReview,
    int Incomplete, int ConditionallyAccepted, int Cancelled, double? PassRate);
public sealed record PlanAnalyticsRowView(
    Guid PlanId, string PlanCode, string PlanName, int Total, int Passed, int Failed,
    int UnderReview, int Incomplete, int ConditionallyAccepted);
public sealed record NcrAnalyticsRowView(
    string Key, int Total, int Open, int ReworkRequired, int Closed);
public sealed record SeverityAnalyticsRowView(string Severity, int Total);
public sealed record MeasurementStatsView(
    string FieldCode, string FieldLabel, string Unit, int SampleCount, int OutOfToleranceCount,
    decimal? Minimum, decimal? Maximum, decimal? Average, decimal? Median,
    IReadOnlyList<string> ExcludedReasons);
public sealed record PlanCoverageRowView(
    Guid PlanId, string PlanCode, string PlanName, int PublishedVersions, int AssignedInspections,
    int PassedInspections, int PendingInspections, int ActiveHolds, int OpenNonconformances);
public sealed record QualityAnalyticsOverviewView(
    DateTimeOffset FromUtc, DateTimeOffset ToUtc, DateTimeOffset GeneratedAtUtc,
    IReadOnlyList<AnalyticsMetricView> Metrics,
    IReadOnlyList<StageAnalyticsRowView> InspectionsByStage,
    IReadOnlyList<PlanAnalyticsRowView> InspectionsByPlan,
    IReadOnlyList<NcrAnalyticsRowView> NonconformancesByCategory,
    IReadOnlyList<SeverityAnalyticsRowView> NonconformancesBySeverity,
    IReadOnlyList<MeasurementStatsView> MeasurementStatistics,
    IReadOnlyList<PlanCoverageRowView> PlanCoverage,
    IReadOnlyList<string> Definitions);
public sealed record QualityCommandCenterOverviewView(
    DateTimeOffset GeneratedAtUtc, int TotalPlans, int PublishedPlans, int PublishedTemplates,
    int DraftPlans, int TotalInspections, int DraftInspections, int AwaitingReview,
    int FailedInspections, int PassedInspections, int ActiveHolds, int OpenNonconformances,
    int ReworkAwaitingExecution, int ReinspectionRequired, int PendingReleases,
    IReadOnlyList<PlanInspectionListItemView> UpcomingInspections,
    IReadOnlyList<PlanInspectionListItemView> ReviewQueue,
    IReadOnlyList<QualityPlanHoldView> ActivePlanHolds,
    IReadOnlyList<QualityPlanNonconformanceView> OpenPlanNonconformances,
    IReadOnlyList<string> Definitions);
