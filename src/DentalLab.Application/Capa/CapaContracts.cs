// Module 08: CAPA API/application contracts. Stable machine codes cross the
// API; localized presentation is owned by the frontend. No Domain entities
// are exposed directly.

using System.Text.Json;

namespace DentalLab.Application.Capa;

public static class CapaActionRoles
{
    public const string QualityManager = "QualityManager";
    public const string ProductionManager = "ProductionManager";
    public const string Technician = "Technician";
    public const string EquipmentSpecialist = "EquipmentSpecialist";
    public const string InventorySpecialist = "InventorySpecialist";
    public const string Supervisor = "Supervisor";
    public const string Other = "Other";
    public static readonly string[] All =
        [QualityManager, ProductionManager, Technician, EquipmentSpecialist, InventorySpecialist, Supervisor, Other];
}

public static class CapaActivityKinds
{
    public const string RecordReview = "RecordReview";
    public const string InspectionEvidenceReview = "InspectionEvidenceReview";
    public const string ProductionHistoryReview = "ProductionHistoryReview";
    public const string MeasurementComparison = "MeasurementComparison";
    public const string EquipmentHistoryReview = "EquipmentHistoryReview";
    public const string MaterialBatchReview = "MaterialBatchReview";
    public const string ProcessComparison = "ProcessComparison";
    public const string QualificationReview = "QualificationReview";
    public const string WorkflowAnalysis = "WorkflowAnalysis";
    public const string InterviewAssessment = "InterviewAssessment";
    public const string ReproductionTesting = "ReproductionTesting";
    public const string Other = "Other";
    public static readonly string[] All =
    [
        RecordReview, InspectionEvidenceReview, ProductionHistoryReview, MeasurementComparison,
        EquipmentHistoryReview, MaterialBatchReview, ProcessComparison, QualificationReview,
        WorkflowAnalysis, InterviewAssessment, ReproductionTesting, Other
    ];
}

// ---- Settings / classifications ----
public sealed record CapaSettingsView(
    bool Enabled, bool AdvancedRcaEnabled, bool MandatoryRootCauseReview,
    bool RequireActionApproval, bool RequireEffectivenessVerification, bool RecurrenceMonitoringEnabled,
    bool AnalyticsEnabled, bool RequireIndependentRootCauseReview,
    bool RequireIndependentEffectivenessVerification, int ContainmentReviewIntervalDays,
    DateTimeOffset UpdatedAtUtc, string RowVersion);

public sealed record CapaSettingsInput(
    bool? Enabled, bool? AdvancedRcaEnabled, bool? MandatoryRootCauseReview,
    bool? RequireActionApproval, bool? RequireEffectivenessVerification, bool? RecurrenceMonitoringEnabled,
    bool? AnalyticsEnabled, bool? RequireIndependentRootCauseReview,
    bool? RequireIndependentEffectivenessVerification, int? ContainmentReviewIntervalDays,
    string? ExpectedRowVersion);

public sealed record CapaClassificationView(
    Guid ClassificationId, string Code, string Name, string? Description,
    string? DefaultPriority, bool IsActive, int SortOrder, DateTimeOffset UpdatedAtUtc, string RowVersion);

public sealed record CapaClassificationInput(
    string Code, string Name, string? Description, string? DefaultPriority, bool? IsActive,
    int? SortOrder, string? ExpectedRowVersion);

// ---- Risk models ----
public sealed record RiskScaleOptionView(string Code, string Label, int Ordinal);
public sealed record RiskDimensionView(string Code, string Label, IReadOnlyList<RiskScaleOptionView> Scale);
public sealed record RiskThresholdView(string Category, decimal MinScore, decimal MaxScore);
public sealed record CapaRiskModelConfigurationView(
    IReadOnlyList<RiskDimensionView> Dimensions, IReadOnlyList<RiskThresholdView> Thresholds);
public sealed record CapaRiskModelView(
    Guid RiskModelId, string Code, string Name, string? Description, string Method,
    CapaRiskModelConfigurationView Configuration, string? Limitations, int Version,
    bool IsActive, Guid? ApprovedByMembershipId, string? ApprovedByName,
    DateTimeOffset? ApprovedAtUtc, Guid CreatedByMembershipId, DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc, string RowVersion);
public sealed record CapaRiskModelInput(
    string Code, string Name, string? Description, string Method,
    CapaRiskModelConfigurationView Configuration, string? Limitations);

// ---- CAPA root ----
public sealed record CapaStatusHistoryView(
    Guid HistoryId, string? FromStatus, string ToStatus, Guid ActorMembershipId, string? ActorName,
    DateTimeOffset OccurredAtUtc, string Reason, string? LinkedRecordType, Guid? LinkedRecordId,
    string? MetadataJson);

public sealed record CapaSourceReferenceView(
    Guid SourceRefId, string SourceType, Guid? SourceId, string SourceReference, string SourceTitle,
    string Relationship, string Rationale, string SourceSnapshotJson, Guid LinkedByMembershipId,
    string? LinkedByName, DateTimeOffset LinkedAtUtc);

public sealed record CapaRelatedIncidentView(
    Guid RelationId, Guid CapaId, string SourceType, Guid SourceId, string SourceReference,
    string SourceTitle, string State, IReadOnlyList<string> MatchedDimensions, string? Rationale,
    Guid? ReviewedByMembershipId, string? ReviewedByName, DateTimeOffset? ReviewedAtUtc,
    DateTimeOffset CreatedAtUtc);

public sealed record CapaProblemStatementView(
    Guid StatementId, Guid CapaId, int Version, string WhatHappened, string ExpectedOutcome,
    string ActualOutcome, string DetectedWhere, DateTimeOffset? DetectedAtUtc, string DetectionMethod,
    string ProductProcessInvolved, string SupportingRecords, bool IsConfirmed, string? ConfirmationNotes,
    string ImmediateImpact, Guid RecordedByMembershipId, string? RecordedByName, DateTimeOffset RecordedAtUtc);

public sealed record CapaProblemStatementInput(
    string WhatHappened, string ExpectedOutcome, string ActualOutcome, string DetectedWhere,
    DateTimeOffset? DetectedAtUtc, string DetectionMethod, string ProductProcessInvolved,
    string SupportingRecords, bool? IsConfirmed, string? ConfirmationNotes, string ImmediateImpact);

public sealed record CapaSourceInput(
    string? SourceType, Guid? SourceId, string? Relationship, string? Rationale,
    string? ManualReference, string? ManualTitle, string? ManualSummary, string? CaseId,
    string? Category, string? Severity);

public sealed record CapaCaseOptionView(Guid CaseId, string CaseNumber, string Status);
public sealed record CapaMemberOptionView(Guid MembershipId, string DisplayName);
public sealed record CapaSourceCandidateView(
    string SourceType, Guid? SourceId, string Reference, string Title, string Summary,
    Guid? CaseId, string? CaseNumber, Guid? BranchId, string? Category, string? Severity,
    DateTimeOffset? OccurredAtUtc, IReadOnlyDictionary<string, string> Dimensions, string SnapshotJson);

public sealed record CapaDetailView(
    Guid CapaId, string Reference, string Title, Guid? CaseId, string? CaseNumber, Guid? BranchId,
    Guid ClassificationId, string ClassificationCode, string ClassificationName, string Status,
    string Priority, string PriorityReason, string? Severity, string Visibility,
    Guid? DepartmentOrgUnitId, Guid? WorkCenterId, string? OwnerName, string? ResponsibleManagerName,
    Guid? OwnerMembershipId, Guid? ResponsibleManagerMembershipId, DateOnly? TargetCompletionDate,
    string? InitialRiskCategory, string? CurrentRiskCategory, string? ResidualRiskCategory,
    bool ProblemStatementSubmitted, bool ProblemStatementApproved, DateTimeOffset? ProblemStatementApprovedAtUtc,
    DateTimeOffset? ClosedAtUtc, DateTimeOffset? LastReopenedAtUtc, int ReopenedCount,
    int SourceCount, int ContainmentCount, int EvidenceCount, int FindingCount, int RootCauseCount,
    int ActionCount, int OpenActionCount, int EffectivenessPlanCount, int EffectivenessCheckCount,
    int RelatedIncidentCount, int StatusHistoryCount, Guid CreatedByMembershipId, string? CreatedByName,
    DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc, string RowVersion);

public sealed record CapaListItemView(
    Guid CapaId, string Reference, string Title, Guid? CaseId, string? CaseNumber,
    string ClassificationCode, string ClassificationName, string Status, string Priority,
    string? Severity, string? CurrentRiskCategory, string? ResidualRiskCategory,
    Guid? OwnerMembershipId, string? OwnerName, string? SourceReference, string? SourceType,
    DateOnly? TargetCompletionDate, bool IsOverdue, DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc,
    int OpenActions, int OverdueActions, string RowVersion);

public sealed record CapaPageView(IReadOnlyList<CapaListItemView> Items, int Total, int Page, int PageSize, DateTimeOffset GeneratedAtUtc);

public sealed record CreateCapaRequest(
    string Title, string? ClassificationCode = null,
    Guid? ClassificationId = null, Guid? CaseId = null, Guid? OwnerMembershipId = null,
    Guid? ResponsibleManagerMembershipId = null, string? Priority = null, string? PriorityReason = null,
    string? Severity = null, string? Visibility = null, Guid? DepartmentOrgUnitId = null,
    Guid? WorkCenterId = null, DateOnly? TargetCompletionDate = null,
    Guid? PrimarySourceId = null, string? PrimarySourceType = null,
    string? WhatHappened = null, string? ExpectedOutcome = null, string? ActualOutcome = null,
    string? DetectedWhere = null, string? DetectionMethod = null, string? ImmediateImpact = null,
    string? OpKey = null);

public sealed record CreateCapaFromSourceRequest(
    string? SourceType, Guid? SourceId, Guid? ManualSourceId, string Title,
    string? ClassificationCode, string? Priority, Guid? OwnerMembershipId,
    Guid? ResponsibleManagerMembershipId, string? Rationale, DateOnly? TargetCompletionDate,
    string? ProblemSummary, string? OpKey);

public sealed record UpdateCapaRequest(
    string? Title, Guid? ClassificationId, string? ClassificationCode, string? Priority,
    string? PriorityReason, string? Severity, string? Visibility, Guid? CaseId,
    Guid? OwnerMembershipId, Guid? ResponsibleManagerMembershipId, Guid? DepartmentOrgUnitId,
    Guid? WorkCenterId, DateOnly? TargetCompletionDate, string? ExpectedRowVersion);

public sealed record AssignCapaRequest(
    Guid? OwnerMembershipId, Guid? ResponsibleManagerMembershipId, string? Priority,
    string? Reason, string? ExpectedRowVersion);

public sealed record CapaDecisionRequest(string? Reason, string? Note, string? ExpectedRowVersion);

public sealed record CapaScopeView(
    Guid ScopeId, Guid CapaId, int Version, string ScopeType, string ScopeDescription,
    IReadOnlyList<string> KnownAffected, IReadOnlyList<string> PotentiallyAffected,
    IReadOnlyList<string> Inspected, IReadOnlyList<string> Excluded, string ExclusionReasons,
    string RemainingUncertainties, string Status, Guid RecordedByMembershipId, string? RecordedByName,
    DateTimeOffset RecordedAtUtc);

public sealed record CapaScopeInput(
    string ScopeType, string ScopeDescription, IReadOnlyList<string>? KnownAffected,
    IReadOnlyList<string>? PotentiallyAffected, IReadOnlyList<string>? Inspected,
    IReadOnlyList<string>? Excluded, string? ExclusionReasons, string? RemainingUncertainties,
    bool? Complete);

public sealed record CapaImpactView(
    Guid ImpactId, Guid CapaId, int Version, string AffectedProducts, string ProductionDelays,
    string Rework, string Scrap, string AdditionalInspection, string DeliveryDelays,
    string MaterialWaste, string EquipmentDowntime, string CustomerDissatisfaction,
    string OperationalDisruption, decimal? AdditionalCostAmount, string? AdditionalCostCurrency,
    string OtherImpacts, string Notes, Guid RecordedByMembershipId, string? RecordedByName,
    DateTimeOffset RecordedAtUtc);

public sealed record CapaImpactInput(
    string? AffectedProducts, string? ProductionDelays, string? Rework, string? Scrap,
    string? AdditionalInspection, string? DeliveryDelays, string? MaterialWaste,
    string? EquipmentDowntime, string? CustomerDissatisfaction, string? OperationalDisruption,
    decimal? AdditionalCostAmount, string? AdditionalCostCurrency, string? OtherImpacts, string? Notes);

// ---- Containment ----
public sealed record CapaContainmentView(
    Guid ContainmentId, Guid CapaId, string Reference, string Description, string TargetScope,
    IReadOnlyList<string> AffectedRecordIds, Guid OwnerMembershipId, string? OwnerName, string Priority,
    string Status, bool RequiredApproval, string IntegrationType, Guid? CaseId, Guid? IntegrationTargetId,
    Guid? LinkedQualityHoldId, string? LinkedQualityHoldStatus, IReadOnlyList<Guid> EvidenceIds,
    DateOnly? TargetCompletionDate, DateTimeOffset? CompletedAtUtc, Guid? CompletedByMembershipId,
    string? CompletionNote, DateOnly? ReviewDate, DateOnly? NextReviewDate,
    DateTimeOffset? LastReviewedAtUtc, string? LastReviewNote, string? ReleaseReason,
    Guid? ReleasedByMembershipId, DateTimeOffset? ReleasedAtUtc, Guid CreatedByMembershipId,
    DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc, string RowVersion);

public sealed record CapaContainmentInput(
    string Description, string TargetScope, IReadOnlyList<string>? AffectedRecordIds,
    Guid OwnerMembershipId, string? Priority, bool? RequiredApproval, string? IntegrationType,
    Guid? CaseId, Guid? IntegrationTargetId, IReadOnlyList<Guid>? EvidenceIds,
    DateOnly? TargetCompletionDate, DateOnly? ReviewDate, string? ExpectedRowVersion = null);

public sealed record CapaContainmentDecisionRequest(string? Note, string? ExpectedRowVersion);
public sealed record CapaContainmentReviewRequest(string? Note, bool? Continue, DateOnly? NextReviewDate, string? ExpectedRowVersion);
public sealed record CapaContainmentReleaseRequest(string Reason, string? ExpectedRowVersion);

// ---- Risk assessments ----
public sealed record CapaRiskAssessmentView(
    Guid AssessmentId, Guid CapaId, Guid RiskModelId, int ModelVersion, string Kind,
    JsonElement Inputs, decimal? Score, string Category, string Rationale,
    IReadOnlyList<Guid> EvidenceIds, Guid AssessorMembershipId, string? AssessorName,
    DateTimeOffset AssessedAtUtc, string Status, DateTimeOffset? SubmittedAtUtc,
    Guid? ReviewerMembershipId, string? ReviewerName, DateTimeOffset? ReviewedAtUtc,
    string? ReviewNote, string RowVersion);

public sealed record CapaRiskAssessmentInput(
    Guid? RiskModelId, string Kind, IReadOnlyDictionary<string, string> Inputs,
    string Rationale, IReadOnlyList<Guid>? EvidenceIds);
public sealed record CapaRiskReviewRequest(string Decision, string? Note, string? ExpectedRowVersion);

// ---- Investigation / evidence / findings ----
public sealed record CapaInvestigationView(
    Guid InvestigationId, Guid CapaId, string Status, string Objective,
    IReadOnlyList<string> MainQuestions, string ScopeSummary, string RequiredEvidence,
    DateOnly? StartDate, DateOnly? TargetCompletionDate, Guid LeadInvestigatorMembershipId,
    string? LeadInvestigatorName, Guid? ReviewerMembershipId, string? ReviewerName,
    string? ConclusionOutcome, string? ConfirmedProblem, string? ScopeConclusion,
    string? ImpactConclusion, string? VerifiedRootCauseSummary, string? ContributingFactorsSummary,
    string? UnresolvedUncertainties, IReadOnlyList<Guid> SupportingEvidenceIds,
    IReadOnlyList<Guid> ContradictoryEvidenceIds, string? RecommendedActionAreas,
    Guid? SubmittedByMembershipId, DateTimeOffset? SubmittedAtUtc, Guid? ApprovedByMembershipId,
    DateTimeOffset? ApprovedAtUtc, string? ReviewNote, Guid CreatedByMembershipId,
    DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc, string RowVersion);

public sealed record CapaInvestigationInput(
    string Objective, IReadOnlyList<string>? MainQuestions, string? ScopeSummary,
    string? RequiredEvidence, DateOnly? StartDate, DateOnly? TargetCompletionDate,
    Guid? LeadInvestigatorMembershipId, Guid? ReviewerMembershipId);
public sealed record CapaInvestigationUpdateRequest(
    string? Objective, IReadOnlyList<string>? MainQuestions, string? ScopeSummary,
    string? RequiredEvidence, DateOnly? StartDate, DateOnly? TargetCompletionDate,
    Guid? LeadInvestigatorMembershipId, Guid? ReviewerMembershipId, string? ExpectedRowVersion);
public sealed record CapaInvestigationSubmitRequest(
    string ConclusionOutcome, string ConfirmedProblem, string ScopeConclusion, string ImpactConclusion,
    string? VerifiedRootCauseSummary, string? ContributingFactorsSummary, string? UnresolvedUncertainties,
    IReadOnlyList<Guid>? SupportingEvidenceIds, IReadOnlyList<Guid>? ContradictoryEvidenceIds,
    string? RecommendedActionAreas, string? ExpectedRowVersion);
public sealed record CapaInvestigationReviewRequest(string Decision, string? Note, string? ExpectedRowVersion);

public sealed record CapaParticipantView(
    Guid ParticipantId, Guid InvestigationId, Guid MembershipId, string? MemberName,
    string Role, string Responsibility, Guid AddedByMembershipId, DateTimeOffset AddedAtUtc);
public sealed record CapaParticipantInput(Guid MembershipId, string Role, string Responsibility);

public sealed record CapaActivityView(
    Guid ActivityId, Guid InvestigationId, Guid CapaId, string Kind, string Description,
    IReadOnlyList<string> Records, string? Outcome, Guid PerformedByMembershipId,
    string? PerformedByName, DateTimeOffset PerformedAtUtc);
public sealed record CapaActivityInput(string Kind, string Description, IReadOnlyList<string>? Records, string? Outcome);

public sealed record CapaFindingView(
    Guid FindingId, Guid CapaId, Guid InvestigationId, string Reference, string Description,
    string Category, string? Confidence, IReadOnlyList<Guid> EvidenceIds,
    IReadOnlyList<string> SourceRecords, string Status, Guid? SubmittedByMembershipId,
    DateTimeOffset? SubmittedAtUtc, Guid? ReviewedByMembershipId, string? ReviewedByName,
    DateTimeOffset? ReviewedAtUtc, string? ReviewNote, Guid CreatedByMembershipId,
    DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc, string RowVersion);
public sealed record CapaFindingInput(
    string? Reference, string Description, string Category, string? Confidence,
    IReadOnlyList<Guid>? EvidenceIds, IReadOnlyList<string>? SourceRecords, string? ExpectedRowVersion);
public sealed record CapaFindingReviewRequest(string Decision, string? Note, string? ExpectedRowVersion);

public sealed record CapaEvidenceView(
    Guid EvidenceId, Guid CapaId, Guid? InvestigationId, Guid? ActivityId, Guid? ActionId,
    Guid? FindingId, Guid? RootCauseId, Guid? CheckId, string Category, string Title,
    string? Description, string? SourceReference, string FileName, string ContentType,
    long SizeBytes, string Sha256, Guid UploadedByMembershipId, string? UploadedByName,
    DateTimeOffset UploadedAtUtc, int Version);
public sealed record CapaEvidenceFile(
    Guid EvidenceId, string FileName, string ContentType, long SizeBytes, Stream Content) : IDisposable
{
    public void Dispose() => Content.Dispose();
}

// ---- RCA ----
public sealed record CapaRcaAnalysisView(
    Guid AnalysisId, Guid CapaId, Guid InvestigationId, string Method, int MethodVersion,
    string Title, JsonElement Data, string Status, Guid CreatedByMembershipId,
    DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc, string RowVersion);
public sealed record CapaRcaAnalysisInput(string Title, JsonElement Data, string? Status, string? ExpectedRowVersion);

public sealed record CapaRootCauseView(
    Guid RootCauseId, Guid CapaId, Guid InvestigationId, string Reference, string Description,
    string Category, string? ProcessReference, Guid? EquipmentId, string? MaterialReference,
    string? ProductionOperation, string? CompetencyReference, string HowItExplains,
    IReadOnlyList<Guid> SupportingEvidenceIds, IReadOnlyList<Guid> ContradictoryEvidenceIds,
    string AlternativeExplanations, string ReproductionTestingNotes,
    string NecessaryContributingFactors, string SufficientJustification, string Status,
    Guid ProposedByMembershipId, string? ProposedByName, DateTimeOffset ProposedAtUtc,
    DateTimeOffset? SubmittedAtUtc, Guid? ReviewerMembershipId, string? ReviewerName,
    DateTimeOffset? ValidatedAtUtc, string? ValidationNote, Guid? SupersededByRootCauseId,
    string RowVersion);
public sealed record CapaRootCauseInput(
    Guid? InvestigationId, string? Reference, string Description, string Category,
    string? ProcessReference, Guid? EquipmentId, string? MaterialReference,
    string? ProductionOperation, string? CompetencyReference, string HowItExplains,
    IReadOnlyList<Guid>? SupportingEvidenceIds, IReadOnlyList<Guid>? ContradictoryEvidenceIds,
    string AlternativeExplanations, string? ReproductionTestingNotes,
    string? NecessaryContributingFactors, string SufficientJustification, string? ExpectedRowVersion);
public sealed record CapaRootCauseReviewRequest(string Decision, string? Note, string? ExpectedRowVersion);
public sealed record CapaSupersedeRootCauseRequest(
    Guid SupersededByRootCauseId, string Note, string? ExpectedRowVersion);

public sealed record CapaContributingFactorView(
    Guid FactorId, Guid CapaId, Guid? RootCauseId, Guid InvestigationId, string Category,
    string Description, IReadOnlyList<Guid> EvidenceIds, bool Necessary, string Status,
    Guid CreatedByMembershipId, DateTimeOffset CreatedAtUtc, Guid? ReviewedByMembershipId,
    DateTimeOffset? ReviewedAtUtc, string RowVersion);
public sealed record CapaContributingFactorInput(
    Guid? RootCauseId, Guid? InvestigationId, string Category, string Description,
    IReadOnlyList<Guid>? EvidenceIds, bool Necessary);
public sealed record CapaFactorReviewRequest(string Decision, string? ExpectedRowVersion);

// ---- Actions ----
public sealed record CapaActionView(
    Guid ActionId, Guid CapaId, Guid? RootCauseId, string Type, string Category, string Title,
    string Description, string ExpectedOutcome, string Rationale, Guid OwnerMembershipId,
    string? OwnerName, Guid? DepartmentOrgUnitId, Guid? WorkcellId, string TargetScope,
    IReadOnlyList<string> AffectedRecordIds, string Priority, DateOnly? TargetStartDate,
    DateOnly? OriginalDueDate, DateOnly? DueDate, DateTimeOffset? ActualStartAtUtc,
    DateTimeOffset? CompletedAtUtc, Guid? CompletedByMembershipId, string? CompletionNote,
    bool RequiresEvidence, string Status, string? BlockedReason, DateTimeOffset? BlockedAtUtc,
    string ChangeType, Guid? ChangeTargetId, string? ChangeTargetReference,
    JsonElement? ChangePlan, string ChangeStatus, DateTimeOffset? ChangeVerifiedAtUtc,
    string? ChangeFailureReason, JsonElement? PreventiveCoverage,
    IReadOnlyList<Guid> ImplementationEvidenceIds, IReadOnlyList<CapaActionApprovalView> Approvals,
    IReadOnlyList<CapaActionDependencyView> DependsOn, bool IsOverdue, bool IsBlockedByDependency,
    bool IsBlockedByChange, Guid CreatedByMembershipId, DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc, string RowVersion);

public sealed record CapaActionApprovalView(
    Guid ApprovalId, Guid ActionId, string Decision, Guid ReviewerMembershipId,
    string? ReviewerName, DateTimeOffset DecidedAtUtc, string Reason, string ActionStatusSnapshot);
public sealed record CapaActionDependencyView(
    Guid DependencyId, Guid ActionId, Guid DependsOnActionId, string? DependsOnTitle,
    string? DependsOnStatus, Guid CreatedByMembershipId, DateTimeOffset CreatedAtUtc);
public sealed record CapaActionHistoryView(
    Guid HistoryId, Guid ActionId, string Action, Guid ActorMembershipId, string? ActorName,
    DateTimeOffset OccurredAtUtc, string? Reason, string? DetailsJson);

public sealed record CapaActionInput(
    Guid? RootCauseId, string Type, string Category, string Title, string Description,
    string ExpectedOutcome, string Rationale, Guid OwnerMembershipId, Guid? DepartmentOrgUnitId,
    Guid? WorkcellId, string TargetScope, IReadOnlyList<string>? AffectedRecordIds,
    string? Priority, DateOnly? TargetStartDate, DateOnly? DueDate, bool? RequiresEvidence,
    string? ChangeType, Guid? ChangeTargetId, string? ChangeTargetReference,
    JsonElement? ChangePlan, JsonElement? PreventiveCoverage, string? ExpectedRowVersion);
public sealed record CapaActionUpdateRequest(
    string? Category, string? Title, string? Description, string? ExpectedOutcome,
    string Rationale, string? TargetScope, IReadOnlyList<string>? AffectedRecordIds,
    string? Priority, Guid? OwnerMembershipId, Guid? DepartmentOrgUnitId, Guid? WorkcellId,
    DateOnly? TargetStartDate, DateOnly? DueDate, bool? RequiresEvidence,
    string? ChangeType, Guid? ChangeTargetId, string? ChangeTargetReference,
    JsonElement? ChangePlan, JsonElement? PreventiveCoverage, string? ExpectedRowVersion);
public sealed record CapaActionDecisionRequest(string? Reason, string? Note, string? ExpectedRowVersion);
public sealed record CapaActionAssignRequest(Guid OwnerMembershipId, string Reason, string? ExpectedRowVersion);
public sealed record CapaActionEvidenceRequest(Guid EvidenceId, string? Note, string? ExpectedRowVersion);
public sealed record CapaDeadlineExtensionRequest(DateOnly RequestedDueDate, string Reason, string? ExpectedRowVersion);
public sealed record CapaDeadlineExtensionDecisionRequest(string Decision, string? Note, string? ExpectedRowVersion);
public sealed record CapaDeadlineExtensionView(
    Guid ExtensionId, Guid ActionId, DateOnly PreviousDueDate, DateOnly RequestedDueDate,
    string Reason, Guid RequestedByMembershipId, DateTimeOffset RequestedAtUtc, string Status,
    Guid? DecidedByMembershipId, DateTimeOffset? DecidedAtUtc, string? DecisionNote, string RowVersion);
public sealed record CapaActionDependencyRequest(Guid DependsOnActionId, string? Note);
public sealed record CapaActionChangeVerifyRequest(string? Note, string? ExpectedRowVersion);
public sealed record CapaPreventiveCoverageTarget(string TargetKey, string TargetLabel, string Status, string? Note);
public sealed record CapaActionCoverageRequest(IReadOnlyList<CapaPreventiveCoverageTarget> Targets, string? ExpectedRowVersion);

// ---- Effectiveness ----
public sealed record CapaCriterionView(
    string Code, string Metric, decimal? BaselineValue, decimal? TargetValue,
    string Comparison, string? Unit, string DataSource, int? MinimumSampleSize);
public sealed record CapaEffectivenessPlanView(
    Guid PlanId, Guid CapaId, string ExpectedOutcome, IReadOnlyList<CapaCriterionView> Criteria,
    JsonElement Baseline, DateOnly ObservationStartDate, DateOnly ObservationEndDate,
    string ReviewFrequency, bool RequiredEvidence, Guid? VerifierMembershipId, string? VerifierName,
    string Status, DateTimeOffset? SubmittedAtUtc, DateTimeOffset? ApprovedAtUtc,
    Guid? ApprovedByMembershipId, string? ApprovalNote, Guid CreatedByMembershipId,
    DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc, string RowVersion);
public sealed record CapaCriterionInput(
    string Code, string Metric, decimal? BaselineValue, decimal? TargetValue,
    string Comparison, string? Unit, string DataSource, int? MinimumSampleSize);
public sealed record CapaEffectivenessPlanInput(
    string ExpectedOutcome, IReadOnlyList<CapaCriterionInput> Criteria, string? BaselineNotes,
    DateOnly ObservationStartDate, DateOnly ObservationEndDate, string ReviewFrequency,
    bool? RequiredEvidence, Guid? VerifierMembershipId);
public sealed record CapaEffectivenessPlanReviewRequest(string Decision, string? Note, string? ExpectedRowVersion);
public sealed record CapaMeasurementInput(string CriterionCode, decimal? ActualValue, int? SampleSize, string? DataSource, string? Note);
public sealed record CapaEffectivenessEvaluationRow(
    string CriterionCode, string Metric, bool? Met, decimal? ActualValue, decimal? TargetValue,
    int? SampleSize, int? MinimumSampleSize, string Explanation);
public sealed record CapaEffectivenessCheckView(
    Guid CheckId, Guid CapaId, Guid PlanId, DateOnly PeriodStart, DateOnly PeriodEnd,
    IReadOnlyList<CapaMeasurementInput> Measurements, string DataSources, int? SampleSize,
    IReadOnlyList<Guid> EvidenceIds, string EvaluationJson, string ComputedResult, string Result,
    string Status, Guid? SubmittedByMembershipId, DateTimeOffset? SubmittedAtUtc,
    Guid? ReviewerMembershipId, string? ReviewerName, DateTimeOffset? ReviewedAtUtc,
    string? ReviewNote, Guid CreatedByMembershipId, DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc, string RowVersion);
public sealed record CapaEffectivenessCheckInput(
    DateOnly PeriodStart, DateOnly PeriodEnd, IReadOnlyList<CapaMeasurementInput> Measurements,
    string DataSources, int? SampleSize, IReadOnlyList<Guid>? EvidenceIds, string? ExpectedRowVersion);
public sealed record CapaEffectivenessCheckReviewRequest(
    string Decision, string? OverrideResult, string? Note, string? ExpectedRowVersion);

// ---- Recurrence ----
public sealed record CapaRecurrenceMonitorView(
    Guid MonitorId, Guid CapaId, string Scope, IReadOnlyList<string> Indicators,
    int ObservationPeriodDays, DateOnly StartDate, DateOnly EndDate, Guid OwnerMembershipId,
    string? OwnerName, string Status, DateTimeOffset? LastCheckedAtUtc, string? LastCheckSummary,
    Guid CreatedByMembershipId, DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc, string RowVersion);
public sealed record CapaRecurrenceMonitorInput(
    string Scope, IReadOnlyList<string> Indicators, int ObservationPeriodDays,
    DateOnly StartDate, DateOnly EndDate, Guid OwnerMembershipId);
public sealed record CapaRelatedIncidentReviewRequest(string State, string? Rationale, string? ExpectedRowVersion);

// ---- Closure ----
public sealed record CapaClosureRequirementView(string Code, bool Satisfied, string Summary, string? TargetType, Guid? TargetId);
public sealed record CapaClosureReadinessView(
    Guid CapaId, bool Eligible, string Summary, IReadOnlyList<CapaClosureRequirementView> Requirements,
    Guid? PendingDecisionId, DateTimeOffset GeneratedAtUtc);
public sealed record CapaClosureRequestInput(
    string Summary, Guid? FinalRiskAssessmentId, string EffectivenessSummary,
    string? UnresolvedLimitations, string? PostClosureMonitoring);
public sealed record CapaClosureDecisionRequest(string Decision, string? Note, string? ExpectedRowVersion);
public sealed record CapaClosureDecisionView(
    Guid DecisionId, Guid CapaId, string Decision, string PreviousStatus,
    Guid? RequestedByMembershipId, string? RequestedByName, DateTimeOffset RequestedAtUtc,
    string RequestSummary, Guid? FinalRiskAssessmentId, string EffectivenessSummary,
    string UnresolvedLimitations, string PostClosureMonitoring, Guid? ReviewerMembershipId,
    string? ReviewerName, DateTimeOffset? ReviewedAtUtc, string? ReviewNote, string RowVersion);
public sealed record CapaReopenRequest(
    string Reason, string? NewScope, string? UpdatedActionRequirements);
public sealed record CapaReopeningRecordView(
    Guid ReopenId, Guid CapaId, Guid? PriorClosureDecisionId, string Reason,
    Guid ActorMembershipId, string? ActorName, DateTimeOffset ReopenedAtUtc,
    string? NewScope, string? UpdatedActionRequirements);

public sealed record CapaCollaborationLinkView(
    Guid LinkId, Guid CapaId, Guid CaseId, Guid ConversationId, Guid CreatedByMembershipId,
    DateTimeOffset CreatedAtUtc);
public sealed record CapaCreateCollaborationRequest(string Title, IReadOnlyList<Guid>? ParticipantMembershipIds);
public sealed record CapaCollaborationMessageRequest(string Body, Guid? ParentMessageId, string? ClientMessageId);

public sealed record CapaMaintenanceScanResult(
    DateTimeOffset ScannedAtUtc, int OverdueActionsMarked, int ActionEscalations,
    int ContainmentReviewsNotified, int EffectivenessReminders, int RecurrenceReviewsDue,
    int ReopenedEffectivenessNotices);

// ---- Analytics ----
public sealed record CapaMetricView(
    string Code, string LabelCode, decimal Value, string UnitCode, string Definition, string Window);
public sealed record CapaCountRowView(string Key, string? Label, int Count, IReadOnlyList<Guid> DrilldownIds);
public sealed record CapaCommandCenterOverviewView(
    DateTimeOffset GeneratedAtUtc, int OpenCapas, int UnderInvestigation, int ContainmentPending,
    int RootCausesAwaitingReview, int ActionPlansAwaitingApproval, int ActionsInProgress,
    int OverdueActions, int EffectivenessChecksPending, int AwaitingClosure, int Reopened,
    int HighRiskCapas, int CriticalRiskCapas,
    IReadOnlyList<CapaListItemView> CriticalAndHighRisk,
    IReadOnlyList<CapaActionView> OverdueActionItems,
    IReadOnlyList<CapaListItemView> AwaitingClosureItems,
    IReadOnlyList<string> Definitions);

public sealed record CapaAnalyticsOverviewView(
    DateTimeOffset FromUtc, DateTimeOffset ToUtc, DateTimeOffset GeneratedAtUtc,
    IReadOnlyList<CapaMetricView> Metrics,
    IReadOnlyList<CapaCountRowView> ByStatus,
    IReadOnlyList<CapaCountRowView> ByRisk,
    IReadOnlyList<CapaCountRowView> ByClassification,
    IReadOnlyList<string> Definitions);
public sealed record CapaRootCauseAnalyticsView(
    DateTimeOffset GeneratedAtUtc,
    IReadOnlyList<CapaCountRowView> VerifiedByCategory,
    IReadOnlyList<CapaCountRowView> ProposedByCategory,
    IReadOnlyList<CapaCountRowView> ContributingFactorsByCategory,
    IReadOnlyList<CapaCountRowView> InconclusiveInvestigations,
    IReadOnlyList<string> Definitions);
public sealed record CapaActionAnalyticsView(
    DateTimeOffset GeneratedAtUtc,
    IReadOnlyList<CapaCountRowView> ByTypeAndCategory,
    IReadOnlyList<CapaCountRowView> ByStatus,
    IReadOnlyList<CapaCountRowView> EffectiveActions,
    IReadOnlyList<CapaCountRowView> FailedEffectivenessActions,
    IReadOnlyList<CapaCountRowView> RepeatedlyExtendedActions,
    IReadOnlyList<CapaCountRowView> ReopenedActions,
    IReadOnlyList<string> Definitions);
public sealed record CapaEffectivenessAnalyticsView(
    DateTimeOffset GeneratedAtUtc,
    IReadOnlyList<CapaMetricView> Metrics,
    IReadOnlyList<CapaCountRowView> ByResult,
    IReadOnlyList<CapaCountRowView> ByResultAndActionType,
    IReadOnlyList<string> Definitions);
public sealed record CapaRecurrenceAnalyticsView(
    DateTimeOffset GeneratedAtUtc,
    IReadOnlyList<CapaCountRowView> ByState,
    IReadOnlyList<CapaCountRowView> BySourceType,
    int ConfirmedRecurrences, int ConfirmedSharedRootCauses, int ActiveMonitors,
    IReadOnlyList<CapaRelatedIncidentView> ConfirmedRows,
    IReadOnlyList<string> Definitions);
public sealed record CapaDurationRowView(string Status, double AverageHours, int Samples, IReadOnlyList<Guid> CapaIds);
public sealed record CapaDurationAnalyticsView(
    DateTimeOffset GeneratedAtUtc,
    IReadOnlyList<CapaMetricView> Metrics,
    IReadOnlyList<CapaDurationRowView> TimeInStatusHours,
    IReadOnlyList<CapaCountRowView> ExtensionReasons,
    IReadOnlyList<string> Definitions);
public sealed record CapaOverdueAnalyticsView(
    DateTimeOffset GeneratedAtUtc,
    IReadOnlyList<CapaActionView> OverdueActions,
    IReadOnlyList<CapaContainmentView> OverdueContainments,
    IReadOnlyList<CapaListItemView> OverdueCapas,
    IReadOnlyList<CapaEffectivenessCheckView> PendingChecks,
    IReadOnlyList<string> Definitions);
