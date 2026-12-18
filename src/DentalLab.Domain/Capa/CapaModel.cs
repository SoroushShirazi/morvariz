// Module 08: CAPA & Root Cause Analysis domain model.
// CAPA owns investigations, evidence, root-cause validation, corrective/preventive
// actions and effectiveness verification. It references Quality nonconformances,
// holds, cases, production tasks, workforce and equipment by opaque ids only
// (ADR-0008: no cross-schema foreign keys, no duplicated source-of-truth tables).
// Every decision is an explicit stored fact with actor/timestamp/rationale.

namespace DentalLab.Domain.Capa;

public static class CapaStatuses
{
    public const string Draft = "Draft";
    public const string Submitted = "Submitted";
    public const string UnderInitialReview = "UnderInitialReview";
    public const string ContainmentRequired = "ContainmentRequired";
    public const string ContainmentInProgress = "ContainmentInProgress";
    public const string UnderInvestigation = "UnderInvestigation";
    public const string RootCauseReview = "RootCauseReview";
    public const string RootCauseApproved = "RootCauseApproved";
    public const string ActionPlanning = "ActionPlanning";
    public const string ActionPlanReview = "ActionPlanReview";
    public const string ActionPlanApproved = "ActionPlanApproved";
    public const string ActionsInProgress = "ActionsInProgress";
    public const string ActionsCompleted = "ActionsCompleted";
    public const string EffectivenessPending = "EffectivenessPending";
    public const string EffectivenessMonitoring = "EffectivenessMonitoring";
    public const string EffectivenessReview = "EffectivenessReview";
    public const string Closed = "Closed";
    public const string Rejected = "Rejected";
    public const string Cancelled = "Cancelled";
    public const string Reopened = "Reopened";

    public static readonly string[] All =
    [
        Draft, Submitted, UnderInitialReview, ContainmentRequired, ContainmentInProgress,
        UnderInvestigation, RootCauseReview, RootCauseApproved, ActionPlanning, ActionPlanReview,
        ActionPlanApproved, ActionsInProgress, ActionsCompleted, EffectivenessPending,
        EffectivenessMonitoring, EffectivenessReview, Closed, Rejected, Cancelled, Reopened
    ];

    public static readonly string[] OpenStatuses =
        All.Where(s => s is not (Closed or Rejected or Cancelled)).ToArray();

    public static bool IsOpen(string status) => OpenStatuses.Contains(status, StringComparer.Ordinal);
}

public static class CapaPriorities
{
    public const string Low = "Low";
    public const string Medium = "Medium";
    public const string High = "High";
    public const string Urgent = "Urgent";
    public static readonly string[] All = [Low, Medium, High, Urgent];
}

public static class CapaVisibilities
{
    public const string Internal = "Internal";
    public const string Restricted = "Restricted";
    public static readonly string[] All = [Internal, Restricted];
}

public static class CapaSourceTypes
{
    public const string QualityPlanInspection = "QualityPlanInspection";
    public const string QualityPlanNonconformance = "QualityPlanNonconformance";
    public const string LegacyNonconformance = "LegacyNonconformance";
    public const string EquipmentIncident = "EquipmentIncident";
    public const string ProductionTask = "ProductionTask";
    public const string CaseFeedback = "CaseFeedback";
    public const string InternalReview = "InternalReview";
    public const string Management = "Management";

    public static readonly string[] All =
    [
        QualityPlanInspection, QualityPlanNonconformance, LegacyNonconformance, EquipmentIncident,
        ProductionTask, CaseFeedback, InternalReview, Management
    ];

    public static bool IsKnown(string? value) =>
        value is not null && All.Contains(value, StringComparer.Ordinal);
}

public static class CapaSourceRelationships
{
    public const string Primary = "Primary";
    public const string Related = "Related";
    public static readonly string[] All = [Primary, Related];
}

public static class CapaRelatedIncidentStates
{
    public const string Suggested = "Suggested";
    public const string ConfirmedRelated = "ConfirmedRelated";
    public const string ConfirmedRecurrence = "ConfirmedRecurrence";
    public const string ConfirmedSharedRootCause = "ConfirmedSharedRootCause";
    public const string Rejected = "Rejected";
    public static readonly string[] All =
        [Suggested, ConfirmedRelated, ConfirmedRecurrence, ConfirmedSharedRootCause, Rejected];
    public static readonly string[] Confirmed = [ConfirmedRelated, ConfirmedRecurrence, ConfirmedSharedRootCause];
}

public static class CapaContainmentStatuses
{
    public const string Proposed = "Proposed";
    public const string PendingApproval = "PendingApproval";
    public const string Approved = "Approved";
    public const string InProgress = "InProgress";
    public const string Completed = "Completed";
    public const string Rejected = "Rejected";
    public const string Superseded = "Superseded";
    public const string Released = "Released";
    public static readonly string[] All =
        [Proposed, PendingApproval, Approved, InProgress, Completed, Rejected, Superseded, Released];
    public static bool IsOpen(string status) => status is not (Completed or Rejected or Superseded or Released);
}

public static class CapaContainmentIntegrationTypes
{
    public const string QualityHold = "QualityHold";
    public const string ProductionPause = "ProductionPause";
    public const string InventoryQuarantine = "InventoryQuarantine";
    public const string EquipmentRestriction = "EquipmentRestriction";
    public const string DispatchPrevention = "DispatchPrevention";
    public const string AdditionalInspection = "AdditionalInspection";
    public const string EvidencePreservation = "EvidencePreservation";
    public const string Manual = "Manual";
    public static readonly string[] All =
    [
        QualityHold, ProductionPause, InventoryQuarantine, EquipmentRestriction, DispatchPrevention,
        AdditionalInspection, EvidencePreservation, Manual
    ];
}

public static class CapaRiskMethods
{
    public const string Qualitative = "Qualitative";
    public const string RiskMatrix = "RiskMatrix";
    public const string ThreeFactor = "ThreeFactor";
    public static readonly string[] All = [Qualitative, RiskMatrix, ThreeFactor];
}

public static class CapaRiskCategories
{
    public const string Low = "Low";
    public const string Moderate = "Moderate";
    public const string High = "High";
    public const string Critical = "Critical";
    public static readonly string[] All = [Low, Moderate, High, Critical];
    public static int Rank(string category) => Array.IndexOf(All, category);
}

public static class CapaRiskAssessmentKinds
{
    public const string Initial = "Initial";
    public const string AfterContainment = "AfterContainment";
    public const string Residual = "Residual";
    public const string Final = "Final";
    public static readonly string[] All = [Initial, AfterContainment, Residual, Final];
}

public static class CapaRiskAssessmentStatuses
{
    public const string Draft = "Draft";
    public const string Submitted = "Submitted";
    public const string Approved = "Approved";
    public static readonly string[] All = [Draft, Submitted, Approved];
}

public static class CapaInvestigationStatuses
{
    public const string Planned = "Planned";
    public const string Active = "Active";
    public const string Submitted = "Submitted";
    public const string Concluded = "Concluded";
    public const string Inconclusive = "Inconclusive";
    public const string Cancelled = "Cancelled";
    public static readonly string[] All = [Planned, Active, Submitted, Concluded, Inconclusive, Cancelled];
}

public static class CapaFindingStatuses
{
    public const string Draft = "Draft";
    public const string Submitted = "Submitted";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
    public const string NeedsRevision = "NeedsRevision";
    public static readonly string[] All = [Draft, Submitted, Approved, Rejected, NeedsRevision];
}

public static class CapaEvidenceCategories
{
    public const string Direct = "Direct";
    public const string Supporting = "Supporting";
    public const string Observation = "Observation";
    public const string Assumption = "Assumption";
    public const string Hypothesis = "Hypothesis";
    public const string Contradictory = "Contradictory";
    public const string Other = "Other";
    public static readonly string[] All =
        [Direct, Supporting, Observation, Assumption, Hypothesis, Contradictory, Other];
}

public static class CapaRootCauseStatuses
{
    public const string Proposed = "Proposed";
    public const string UnderReview = "UnderReview";
    public const string Supported = "Supported";
    public const string Verified = "Verified";
    public const string Rejected = "Rejected";
    public const string Inconclusive = "Inconclusive";
    public const string Superseded = "Superseded";
    public static readonly string[] All =
        [Proposed, UnderReview, Supported, Verified, Rejected, Inconclusive, Superseded];
}

public static class CapaRootCauseCategories
{
    public const string Process = "Process";
    public const string Equipment = "Equipment";
    public const string Material = "Material";
    public const string HumanFactors = "HumanFactors";
    public const string Design = "Design";
    public const string Documentation = "Documentation";
    public const string System = "System";
    public const string Measurement = "Measurement";
    public const string Environment = "Environment";
    public const string Other = "Other";
    public static readonly string[] All =
        [Process, Equipment, Material, HumanFactors, Design, Documentation, System, Measurement, Environment, Other];
}

public static class CapaRcaMethods
{
    public const string FiveWhys = "FiveWhys";
    public const string Fishbone = "Fishbone";
    public const string FaultTree = "FaultTree";
    public const string CauseEffectMapping = "CauseEffectMapping";
    public static readonly string[] All = [FiveWhys, Fishbone, FaultTree, CauseEffectMapping];
}

public static class CapaActionTypes
{
    public const string Corrective = "Corrective";
    public const string Preventive = "Preventive";
    public static readonly string[] All = [Corrective, Preventive];
}

public static class CapaActionStatuses
{
    public const string Draft = "Draft";
    public const string Submitted = "Submitted";
    public const string UnderReview = "UnderReview";
    public const string Approved = "Approved";
    public const string InProgress = "InProgress";
    public const string Blocked = "Blocked";
    public const string Completed = "Completed";
    public const string Rejected = "Rejected";
    public const string Cancelled = "Cancelled";
    public const string Overdue = "Overdue";
    public const string EffectivenessPending = "EffectivenessPending";
    public const string Reopened = "Reopened";
    public static readonly string[] All =
        [Draft, Submitted, UnderReview, Approved, InProgress, Blocked, Completed, Rejected, Cancelled,
            Overdue, EffectivenessPending, Reopened];
    public static readonly string[] OpenStatuses =
        [Draft, Submitted, UnderReview, Approved, InProgress, Blocked, Overdue, Reopened, EffectivenessPending];
}

public static class CapaActionCategories
{
    public const string ProcessModification = "ProcessModification";
    public const string WorkInstructionRevision = "WorkInstructionRevision";
    public const string RoutingModification = "RoutingModification";
    public const string EquipmentConfiguration = "EquipmentConfiguration";
    public const string EquipmentMaintenance = "EquipmentMaintenance";
    public const string MaterialHandling = "MaterialHandling";
    public const string InspectionRuleUpdate = "InspectionRuleUpdate";
    public const string QualificationDevelopment = "QualificationDevelopment";
    public const string SoftwareWorkflowChange = "SoftwareWorkflowChange";
    public const string AccessAdjustment = "AccessAdjustment";
    public const string DocumentationChange = "DocumentationChange";
    public const string SupplierAction = "SupplierAction";
    public const string Other = "Other";
    public static readonly string[] All =
    [
        ProcessModification, WorkInstructionRevision, RoutingModification, EquipmentConfiguration,
        EquipmentMaintenance, MaterialHandling, InspectionRuleUpdate, QualificationDevelopment,
        SoftwareWorkflowChange, AccessAdjustment, DocumentationChange, SupplierAction, Other
    ];
}

public static class CapaChangeTypes
{
    public const string None = "None";
    public const string QualityPlan = "QualityPlan";
    public const string InspectionTemplate = "InspectionTemplate";
    public const string ProductionRouting = "ProductionRouting";
    public const string WorkforceQualification = "WorkforceQualification";
    public const string EquipmentConfiguration = "EquipmentConfiguration";
    public const string Documentation = "Documentation";
    public const string Workflow = "Workflow";
    public const string Other = "Other";
    public static readonly string[] All =
    [
        None, QualityPlan, InspectionTemplate, ProductionRouting, WorkforceQualification,
        EquipmentConfiguration, Documentation, Workflow, Other
    ];
}

public static class CapaChangeStatuses
{
    public const string NotRequired = "NotRequired";
    public const string Pending = "Pending";
    public const string AppliedVerified = "AppliedVerified";
    public const string Failed = "Failed";
    public static readonly string[] All = [NotRequired, Pending, AppliedVerified, Failed];
}

public static class CapaEffectivenessPlanStatuses
{
    public const string Draft = "Draft";
    public const string Submitted = "Submitted";
    public const string Approved = "Approved";
    public const string Active = "Active";
    public const string Superseded = "Superseded";
    public const string Cancelled = "Cancelled";
    public static readonly string[] All = [Draft, Submitted, Approved, Active, Superseded, Cancelled];
}

public static class CapaEffectivenessResults
{
    public const string Effective = "Effective";
    public const string PartiallyEffective = "PartiallyEffective";
    public const string NotEffective = "NotEffective";
    public const string InsufficientEvidence = "InsufficientEvidence";
    public const string MonitoringIncomplete = "MonitoringIncomplete";
    public const string RequiresAdditionalReview = "RequiresAdditionalReview";
    public static readonly string[] All =
        [Effective, PartiallyEffective, NotEffective, InsufficientEvidence, MonitoringIncomplete, RequiresAdditionalReview];
    public static bool IsFailure(string result) => result != Effective;
}

public static class CapaRecurrenceMonitorStatuses
{
    public const string Active = "Active";
    public const string Completed = "Completed";
    public const string Escalated = "Escalated";
    public const string Cancelled = "Cancelled";
    public static readonly string[] All = [Active, Completed, Escalated, Cancelled];
}

public static class CapaClosureDecisionTypes
{
    public const string Requested = "Requested";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
}

public static class CapaDeadlineExtensionStatuses
{
    public const string Pending = "Pending";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
    public const string Cancelled = "Cancelled";
    public static readonly string[] All = [Pending, Approved, Rejected, Cancelled];
}

public static class CapaDefaults
{
    public static readonly (string Code, string Name, string Description, string? DefaultPriority, int SortOrder)[] Classifications =
    [
        ("ProductQuality", "Product quality", "Restoration or product defect affecting form, fit or finish.", CapaPriorities.High, 10),
        ("ProductionProcess", "Production process", "Deviation in a production process or work instruction.", CapaPriorities.High, 20),
        ("MaterialQuality", "Material quality", "Material, batch or handling quality concern.", CapaPriorities.High, 30),
        ("EquipmentReliability", "Equipment reliability", "Equipment condition, calibration or downtime issue.", CapaPriorities.High, 40),
        ("DigitalWorkflow", "Digital workflow", "CAD/CAM, file or digital workflow failure.", CapaPriorities.Medium, 50),
        ("PrescriptionDesign", "Prescription or design process", "Prescription, design or approval process concern.", CapaPriorities.Medium, 60),
        ("WorkforceCompetency", "Workforce competency", "Verified competency or training process concern.", CapaPriorities.Medium, 70),
        ("Documentation", "Documentation", "Controlled document or record completeness concern.", CapaPriorities.Medium, 80),
        ("MeasurementInspection", "Measurement and inspection", "Inspection method, measurement or evidence concern.", CapaPriorities.High, 90),
        ("DeliveryPackaging", "Delivery and packaging", "Packaging, shipment or delivery quality issue.", CapaPriorities.Medium, 100),
        ("Other", "Other laboratory-defined", "Other quality or operational problem.", CapaPriorities.Medium, 200),
    ];
}

// ---- Catalog and settings ----

public sealed class CapaSettings
{
    public Guid OrgId { get; set; }
    public bool Enabled { get; set; } = true;
    public bool AdvancedRcaEnabled { get; set; } = true;
    public bool MandatoryRootCauseReview { get; set; } = true;
    public bool RequireActionApproval { get; set; } = true;
    public bool RequireEffectivenessVerification { get; set; } = true;
    public bool RecurrenceMonitoringEnabled { get; set; } = true;
    public bool AnalyticsEnabled { get; set; } = true;
    public bool RequireIndependentRootCauseReview { get; set; } = true;
    public bool RequireIndependentEffectivenessVerification { get; set; } = true;
    public int ContainmentReviewIntervalDays { get; set; } = 30;
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public Guid UpdatedByMembershipId { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class CapaClassification
{
    public Guid ClassificationId { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? DefaultPriority { get; set; }
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class CapaRiskModel
{
    public Guid RiskModelId { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Method { get; set; } = CapaRiskMethods.RiskMatrix;
    public string ConfigurationJson { get; set; } = "{}";
    public string? Limitations { get; set; }
    public int Version { get; set; } = 1;
    public bool IsActive { get; set; } = true;
    public Guid? ApprovedByMembershipId { get; set; }
    public DateTimeOffset? ApprovedAtUtc { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

// ---- CAPA root ----

public sealed class CapaRecord
{
    public Guid CapaId { get; set; }
    public Guid OrgId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid? CaseId { get; set; }
    public string Reference { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public Guid ClassificationId { get; set; }
    public string ClassificationCode { get; set; } = string.Empty;
    public string Status { get; set; } = CapaStatuses.Draft;
    public string Priority { get; set; } = CapaPriorities.Medium;
    public string PriorityReason { get; set; } = string.Empty;
    public string? Severity { get; set; }
    public string Visibility { get; set; } = CapaVisibilities.Internal;
    public Guid? DepartmentOrgUnitId { get; set; }
    public Guid? WorkCenterId { get; set; }
    public Guid? OwnerMembershipId { get; set; }
    public Guid? ResponsibleManagerMembershipId { get; set; }
    public DateOnly? TargetCompletionDate { get; set; }
    public DateTimeOffset? ProblemStatementSubmittedAtUtc { get; set; }
    public DateTimeOffset? ProblemStatementApprovedAtUtc { get; set; }
    public Guid? ProblemStatementApprovedByMembershipId { get; set; }
    public string? InitialRiskCategory { get; set; }
    public string? CurrentRiskCategory { get; set; }
    public string? ResidualRiskCategory { get; set; }
    public DateTimeOffset? ClosedAtUtc { get; set; }
    public Guid? ClosedByMembershipId { get; set; }
    public DateTimeOffset? LastReopenedAtUtc { get; set; }
    public int ReopenedCount { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class CapaProblemStatement
{
    public Guid StatementId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CapaId { get; set; }
    public int Version { get; set; } = 1;
    public string WhatHappened { get; set; } = string.Empty;
    public string ExpectedOutcome { get; set; } = string.Empty;
    public string ActualOutcome { get; set; } = string.Empty;
    public string DetectedWhere { get; set; } = string.Empty;
    public DateTimeOffset? DetectedAtUtc { get; set; }
    public string DetectionMethod { get; set; } = string.Empty;
    public string ProductProcessInvolved { get; set; } = string.Empty;
    public string SupportingRecords { get; set; } = string.Empty;
    public bool IsConfirmed { get; set; }
    public string? ConfirmationNotes { get; set; }
    public string ImmediateImpact { get; set; } = string.Empty;
    public Guid RecordedByMembershipId { get; set; }
    public DateTimeOffset RecordedAtUtc { get; set; }
}

public sealed class CapaSourceReference
{
    public Guid SourceRefId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CapaId { get; set; }
    public string SourceType { get; set; } = string.Empty;
    public Guid? SourceId { get; set; }
    public string SourceReference { get; set; } = string.Empty;
    public string SourceTitle { get; set; } = string.Empty;
    public string SourceSnapshotJson { get; set; } = "{}";
    public string Relationship { get; set; } = CapaSourceRelationships.Primary;
    public string Rationale { get; set; } = string.Empty;
    public Guid LinkedByMembershipId { get; set; }
    public DateTimeOffset LinkedAtUtc { get; set; }
}

public sealed class CapaRelatedIncident
{
    public Guid RelationId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CapaId { get; set; }
    public string SourceType { get; set; } = string.Empty;
    public Guid SourceId { get; set; }
    public string SourceReference { get; set; } = string.Empty;
    public string SourceTitle { get; set; } = string.Empty;
    public string State { get; set; } = CapaRelatedIncidentStates.Suggested;
    public string MatchedDimensionsJson { get; set; } = "[]";
    public string? Rationale { get; set; }
    public Guid? ReviewedByMembershipId { get; set; }
    public DateTimeOffset? ReviewedAtUtc { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class CapaStatusHistory
{
    public Guid HistoryId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CapaId { get; set; }
    public string? FromStatus { get; set; }
    public string ToStatus { get; set; } = string.Empty;
    public Guid ActorMembershipId { get; set; }
    public DateTimeOffset OccurredAtUtc { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string? LinkedRecordType { get; set; }
    public Guid? LinkedRecordId { get; set; }
    public string? MetadataJson { get; set; }
}

public sealed class CapaScopeAssessment
{
    public Guid ScopeId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CapaId { get; set; }
    public int Version { get; set; } = 1;
    public string ScopeType { get; set; } = "Other";
    public string ScopeDescription { get; set; } = string.Empty;
    public string KnownAffectedJson { get; set; } = "[]";
    public string PotentiallyAffectedJson { get; set; } = "[]";
    public string InspectedJson { get; set; } = "[]";
    public string ExcludedJson { get; set; } = "[]";
    public string ExclusionReasons { get; set; } = string.Empty;
    public string RemainingUncertainties { get; set; } = string.Empty;
    public string Status { get; set; } = "Draft";
    public Guid RecordedByMembershipId { get; set; }
    public DateTimeOffset RecordedAtUtc { get; set; }
}

public sealed class CapaImpactAssessment
{
    public Guid ImpactId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CapaId { get; set; }
    public int Version { get; set; } = 1;
    public string AffectedProducts { get; set; } = string.Empty;
    public string ProductionDelays { get; set; } = string.Empty;
    public string Rework { get; set; } = string.Empty;
    public string Scrap { get; set; } = string.Empty;
    public string AdditionalInspection { get; set; } = string.Empty;
    public string DeliveryDelays { get; set; } = string.Empty;
    public string MaterialWaste { get; set; } = string.Empty;
    public string EquipmentDowntime { get; set; } = string.Empty;
    public string CustomerDissatisfaction { get; set; } = string.Empty;
    public string OperationalDisruption { get; set; } = string.Empty;
    public decimal? AdditionalCostAmount { get; set; }
    public string? AdditionalCostCurrency { get; set; }
    public string OtherImpacts { get; set; } = string.Empty;
    public string Notes { get; set; } = string.Empty;
    public Guid RecordedByMembershipId { get; set; }
    public DateTimeOffset RecordedAtUtc { get; set; }
}

// ---- Containment ----

public sealed class CapaContainmentAction
{
    public Guid ContainmentId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CapaId { get; set; }
    public string Reference { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string TargetScope { get; set; } = string.Empty;
    public string AffectedRecordIdsJson { get; set; } = "[]";
    public Guid OwnerMembershipId { get; set; }
    public string Priority { get; set; } = CapaPriorities.High;
    public string Status { get; set; } = CapaContainmentStatuses.Proposed;
    public bool RequiredApproval { get; set; } = true;
    public string IntegrationType { get; set; } = CapaContainmentIntegrationTypes.Manual;
    public Guid? CaseId { get; set; }
    public Guid? IntegrationTargetId { get; set; }
    public Guid? LinkedQualityHoldId { get; set; }
    public string EvidenceIdsJson { get; set; } = "[]";
    public DateOnly? TargetCompletionDate { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public Guid? CompletedByMembershipId { get; set; }
    public string? CompletionNote { get; set; }
    public DateOnly? ReviewDate { get; set; }
    public DateOnly? NextReviewDate { get; set; }
    public DateTimeOffset? LastReviewedAtUtc { get; set; }
    public Guid? LastReviewedByMembershipId { get; set; }
    public string? LastReviewNote { get; set; }
    public string? ReleaseReason { get; set; }
    public Guid? ReleasedByMembershipId { get; set; }
    public DateTimeOffset? ReleasedAtUtc { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

// ---- Risk assessment ----

public sealed class CapaRiskAssessment
{
    public Guid AssessmentId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CapaId { get; set; }
    public Guid RiskModelId { get; set; }
    public int ModelVersion { get; set; }
    public string Kind { get; set; } = CapaRiskAssessmentKinds.Initial;
    public string InputsJson { get; set; } = "{}";
    public decimal? Score { get; set; }
    public string Category { get; set; } = CapaRiskCategories.Moderate;
    public string Rationale { get; set; } = string.Empty;
    public string EvidenceIdsJson { get; set; } = "[]";
    public Guid AssessorMembershipId { get; set; }
    public DateTimeOffset AssessedAtUtc { get; set; }
    public string Status { get; set; } = CapaRiskAssessmentStatuses.Draft;
    public DateTimeOffset? SubmittedAtUtc { get; set; }
    public Guid? ReviewerMembershipId { get; set; }
    public DateTimeOffset? ReviewedAtUtc { get; set; }
    public string? ReviewNote { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

// ---- Investigation, evidence, findings ----

public sealed class CapaInvestigation
{
    public Guid InvestigationId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CapaId { get; set; }
    public string Status { get; set; } = CapaInvestigationStatuses.Planned;
    public string Objective { get; set; } = string.Empty;
    public string MainQuestionsJson { get; set; } = "[]";
    public string ScopeSummary { get; set; } = string.Empty;
    public string RequiredEvidence { get; set; } = string.Empty;
    public DateOnly? StartDate { get; set; }
    public DateOnly? TargetCompletionDate { get; set; }
    public Guid LeadInvestigatorMembershipId { get; set; }
    public Guid? ReviewerMembershipId { get; set; }
    public string? ConclusionOutcome { get; set; }
    public string? ConfirmedProblem { get; set; }
    public string? ScopeConclusion { get; set; }
    public string? ImpactConclusion { get; set; }
    public string? VerifiedRootCauseSummary { get; set; }
    public string? ContributingFactorsSummary { get; set; }
    public string? UnresolvedUncertainties { get; set; }
    public string SupportingEvidenceIdsJson { get; set; } = "[]";
    public string ContradictoryEvidenceIdsJson { get; set; } = "[]";
    public string? RecommendedActionAreas { get; set; }
    public Guid? SubmittedByMembershipId { get; set; }
    public DateTimeOffset? SubmittedAtUtc { get; set; }
    public Guid? ApprovedByMembershipId { get; set; }
    public DateTimeOffset? ApprovedAtUtc { get; set; }
    public string? ReviewNote { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class CapaInvestigationParticipant
{
    public Guid ParticipantId { get; set; }
    public Guid OrgId { get; set; }
    public Guid InvestigationId { get; set; }
    public Guid MembershipId { get; set; }
    public string Role { get; set; } = "Other";
    public string Responsibility { get; set; } = string.Empty;
    public Guid AddedByMembershipId { get; set; }
    public DateTimeOffset AddedAtUtc { get; set; }
}

public sealed class CapaInvestigationActivity
{
    public Guid ActivityId { get; set; }
    public Guid OrgId { get; set; }
    public Guid InvestigationId { get; set; }
    public Guid CapaId { get; set; }
    public string Kind { get; set; } = "RecordReview";
    public string Description { get; set; } = string.Empty;
    public string RecordsJson { get; set; } = "[]";
    public string? Outcome { get; set; }
    public Guid PerformedByMembershipId { get; set; }
    public DateTimeOffset PerformedAtUtc { get; set; }
}

public sealed class CapaEvidence
{
    public Guid EvidenceId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CapaId { get; set; }
    public Guid? InvestigationId { get; set; }
    public Guid? ActivityId { get; set; }
    public Guid? ActionId { get; set; }
    public Guid? FindingId { get; set; }
    public Guid? RootCauseId { get; set; }
    public Guid? CheckId { get; set; }
    public string Category { get; set; } = CapaEvidenceCategories.Supporting;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? SourceReference { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public string Sha256 { get; set; } = string.Empty;
    public string StorageKey { get; set; } = string.Empty;
    public Guid UploadedByMembershipId { get; set; }
    public DateTimeOffset UploadedAtUtc { get; set; }
    public int Version { get; set; } = 1;
}

public sealed class CapaFinding
{
    public Guid FindingId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CapaId { get; set; }
    public Guid InvestigationId { get; set; }
    public string Reference { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Category { get; set; } = "Observation";
    public string? Confidence { get; set; }
    public string EvidenceIdsJson { get; set; } = "[]";
    public string SourceRecordsJson { get; set; } = "[]";
    public string Status { get; set; } = CapaFindingStatuses.Draft;
    public Guid? SubmittedByMembershipId { get; set; }
    public DateTimeOffset? SubmittedAtUtc { get; set; }
    public Guid? ReviewedByMembershipId { get; set; }
    public DateTimeOffset? ReviewedAtUtc { get; set; }
    public string? ReviewNote { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

// ---- RCA tools, causes, contributing factors ----

public sealed class CapaRcaAnalysis
{
    public Guid AnalysisId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CapaId { get; set; }
    public Guid InvestigationId { get; set; }
    public string Method { get; set; } = CapaRcaMethods.FiveWhys;
    public int MethodVersion { get; set; } = 1;
    public string Title { get; set; } = string.Empty;
    public string DataJson { get; set; } = "{}";
    public string Status { get; set; } = "Draft";
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class CapaRootCause
{
    public Guid RootCauseId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CapaId { get; set; }
    public Guid InvestigationId { get; set; }
    public string Reference { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Category { get; set; } = CapaRootCauseCategories.Process;
    public string? ProcessReference { get; set; }
    public Guid? EquipmentId { get; set; }
    public string? MaterialReference { get; set; }
    public string? ProductionOperation { get; set; }
    public string? CompetencyReference { get; set; }
    public string HowItExplains { get; set; } = string.Empty;
    public string SupportingEvidenceIdsJson { get; set; } = "[]";
    public string ContradictoryEvidenceIdsJson { get; set; } = "[]";
    public string AlternativeExplanations { get; set; } = string.Empty;
    public string ReproductionTestingNotes { get; set; } = string.Empty;
    public string NecessaryContributingFactors { get; set; } = string.Empty;
    public string SufficientJustification { get; set; } = string.Empty;
    public string Status { get; set; } = CapaRootCauseStatuses.Proposed;
    public Guid ProposedByMembershipId { get; set; }
    public DateTimeOffset ProposedAtUtc { get; set; }
    public DateTimeOffset? SubmittedAtUtc { get; set; }
    public Guid? ReviewerMembershipId { get; set; }
    public DateTimeOffset? ValidatedAtUtc { get; set; }
    public string? ValidationNote { get; set; }
    public Guid? SupersededByRootCauseId { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class CapaContributingFactor
{
    public Guid FactorId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CapaId { get; set; }
    public Guid? RootCauseId { get; set; }
    public Guid InvestigationId { get; set; }
    public string Category { get; set; } = "Other";
    public string Description { get; set; } = string.Empty;
    public string EvidenceIdsJson { get; set; } = "[]";
    public bool Necessary { get; set; }
    public string Status { get; set; } = "Proposed";
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public Guid? ReviewedByMembershipId { get; set; }
    public DateTimeOffset? ReviewedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

// ---- Corrective / preventive actions ----

public sealed class CapaAction
{
    public Guid ActionId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CapaId { get; set; }
    public Guid? RootCauseId { get; set; }
    public string Type { get; set; } = CapaActionTypes.Corrective;
    public string Category { get; set; } = CapaActionCategories.ProcessModification;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string ExpectedOutcome { get; set; } = string.Empty;
    public string Rationale { get; set; } = string.Empty;
    public Guid OwnerMembershipId { get; set; }
    public Guid? DepartmentOrgUnitId { get; set; }
    public Guid? WorkcellId { get; set; }
    public string TargetScope { get; set; } = string.Empty;
    public string AffectedRecordIdsJson { get; set; } = "[]";
    public string Priority { get; set; } = CapaPriorities.Medium;
    public DateOnly? TargetStartDate { get; set; }
    public DateOnly? OriginalDueDate { get; set; }
    public DateOnly? DueDate { get; set; }
    public DateTimeOffset? ActualStartAtUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public Guid? CompletedByMembershipId { get; set; }
    public string? CompletionNote { get; set; }
    public bool RequiresEvidence { get; set; } = true;
    public string Status { get; set; } = CapaActionStatuses.Draft;
    public string? BlockedReason { get; set; }
    public DateTimeOffset? BlockedAtUtc { get; set; }
    public Guid? BlockedByMembershipId { get; set; }
    public string ChangeType { get; set; } = CapaChangeTypes.None;
    public Guid? ChangeTargetId { get; set; }
    public string? ChangeTargetReference { get; set; }
    public string? ChangePlanJson { get; set; }
    public string ChangeStatus { get; set; } = CapaChangeStatuses.NotRequired;
    public DateTimeOffset? ChangeVerifiedAtUtc { get; set; }
    public Guid? ChangeVerifiedByMembershipId { get; set; }
    public string? ChangeFailureReason { get; set; }
    public string? PreventiveCoverageJson { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class CapaActionApproval
{
    public Guid ApprovalId { get; set; }
    public Guid OrgId { get; set; }
    public Guid ActionId { get; set; }
    public string Decision { get; set; } = "Approved";
    public Guid ReviewerMembershipId { get; set; }
    public DateTimeOffset DecidedAtUtc { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string ActionStatusSnapshot { get; set; } = string.Empty;
}

public sealed class CapaActionDependency
{
    public Guid DependencyId { get; set; }
    public Guid OrgId { get; set; }
    public Guid ActionId { get; set; }
    public Guid DependsOnActionId { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class CapaActionHistory
{
    public Guid HistoryId { get; set; }
    public Guid OrgId { get; set; }
    public Guid ActionId { get; set; }
    public string Action { get; set; } = string.Empty;
    public Guid ActorMembershipId { get; set; }
    public DateTimeOffset OccurredAtUtc { get; set; }
    public string? Reason { get; set; }
    public string? DetailsJson { get; set; }
}

public sealed class CapaDeadlineExtension
{
    public Guid ExtensionId { get; set; }
    public Guid OrgId { get; set; }
    public Guid ActionId { get; set; }
    public DateOnly PreviousDueDate { get; set; }
    public DateOnly RequestedDueDate { get; set; }
    public string Reason { get; set; } = string.Empty;
    public Guid RequestedByMembershipId { get; set; }
    public DateTimeOffset RequestedAtUtc { get; set; }
    public string Status { get; set; } = CapaDeadlineExtensionStatuses.Pending;
    public Guid? DecidedByMembershipId { get; set; }
    public DateTimeOffset? DecidedAtUtc { get; set; }
    public string? DecisionNote { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

// ---- Effectiveness and recurrence ----

public sealed class CapaEffectivenessPlan
{
    public Guid PlanId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CapaId { get; set; }
    public string ExpectedOutcome { get; set; } = string.Empty;
    public string CriteriaJson { get; set; } = "[]";
    public string BaselineJson { get; set; } = "{}";
    public DateOnly ObservationStartDate { get; set; }
    public DateOnly ObservationEndDate { get; set; }
    public string ReviewFrequency { get; set; } = "Monthly";
    public bool RequiredEvidence { get; set; } = true;
    public Guid? VerifierMembershipId { get; set; }
    public string Status { get; set; } = CapaEffectivenessPlanStatuses.Draft;
    public Guid? SubmittedByMembershipId { get; set; }
    public DateTimeOffset? SubmittedAtUtc { get; set; }
    public Guid? ApprovedByMembershipId { get; set; }
    public DateTimeOffset? ApprovedAtUtc { get; set; }
    public string? ApprovalNote { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class CapaEffectivenessCheck
{
    public Guid CheckId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CapaId { get; set; }
    public Guid PlanId { get; set; }
    public DateOnly PeriodStart { get; set; }
    public DateOnly PeriodEnd { get; set; }
    public string MeasurementsJson { get; set; } = "[]";
    public string DataSources { get; set; } = string.Empty;
    public int? SampleSize { get; set; }
    public string EvidenceIdsJson { get; set; } = "[]";
    public string EvaluationJson { get; set; } = "{}";
    public string ComputedResult { get; set; } = CapaEffectivenessResults.InsufficientEvidence;
    public string Result { get; set; } = CapaEffectivenessResults.InsufficientEvidence;
    public string Status { get; set; } = "Draft";
    public Guid SubmittedByMembershipId { get; set; }
    public DateTimeOffset? SubmittedAtUtc { get; set; }
    public Guid? ReviewerMembershipId { get; set; }
    public DateTimeOffset? ReviewedAtUtc { get; set; }
    public string? ReviewNote { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class CapaRecurrenceMonitor
{
    public Guid MonitorId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CapaId { get; set; }
    public string Scope { get; set; } = string.Empty;
    public string IndicatorsJson { get; set; } = "[]";
    public int ObservationPeriodDays { get; set; } = 90;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public Guid OwnerMembershipId { get; set; }
    public string Status { get; set; } = CapaRecurrenceMonitorStatuses.Active;
    public DateTimeOffset? LastCheckedAtUtc { get; set; }
    public string? LastCheckSummary { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

// ---- Closure, reopening, collaboration link ----

public sealed class CapaClosureDecision
{
    public Guid DecisionId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CapaId { get; set; }
    public string Decision { get; set; } = CapaClosureDecisionTypes.Requested;
    public string PreviousStatus { get; set; } = string.Empty;
    public Guid? RequestedByMembershipId { get; set; }
    public DateTimeOffset RequestedAtUtc { get; set; }
    public string RequestSummary { get; set; } = string.Empty;
    public Guid? FinalRiskAssessmentId { get; set; }
    public string EffectivenessSummary { get; set; } = string.Empty;
    public string UnresolvedLimitations { get; set; } = string.Empty;
    public string PostClosureMonitoring { get; set; } = string.Empty;
    public Guid? ReviewerMembershipId { get; set; }
    public DateTimeOffset? ReviewedAtUtc { get; set; }
    public string? ReviewNote { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class CapaReopeningRecord
{
    public Guid ReopenId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CapaId { get; set; }
    public Guid? PriorClosureDecisionId { get; set; }
    public string Reason { get; set; } = string.Empty;
    public Guid ActorMembershipId { get; set; }
    public DateTimeOffset ReopenedAtUtc { get; set; }
    public string? NewScope { get; set; }
    public string? UpdatedActionRequirements { get; set; }
}

public sealed class CapaCollaborationLink
{
    public Guid LinkId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CapaId { get; set; }
    public Guid CaseId { get; set; }
    public Guid ConversationId { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}
