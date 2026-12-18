// Module 07: Advanced Quality Plans. Quality plans own what must be inspected
// (versioned plan + typed inspection template + stages + applicability);
// inspections store what was actually inspected (immutable submitted snapshot
// + server-evaluated decision); nonconformances own failure control; holds and
// releases own controlled gates. Execution/task/worker/file/dispatch facts stay
// in their owning modules (reference ids only, ADR-0008: no cross-schema FKs).

namespace DentalLab.Domain.Quality;

public static class QualityPlanStatuses
{
    public const string Draft = "Draft";
    public const string InReview = "InReview";
    public const string Approved = "Approved";
    public const string Published = "Published";
    public const string Superseded = "Superseded";
    public const string Archived = "Archived";
    public const string Withdrawn = "Withdrawn";
    public static readonly string[] All = [Draft, InReview, Approved, Published, Superseded, Archived, Withdrawn];
}

public enum QualityPlanStatus
{
    Draft = 0,
    InReview = 1,
    Approved = 2,
    Published = 3,
    Superseded = 4,
    Archived = 5,
    Withdrawn = 6
}

public static class QualityInspectionTemplateStatuses
{
    public const string Draft = "Draft";
    public const string InReview = "InReview";
    public const string Approved = "Approved";
    public const string Published = "Published";
    public const string Superseded = "Superseded";
    public const string Archived = "Archived";
    public const string Withdrawn = "Withdrawn";
    public static readonly string[] All = [Draft, InReview, Approved, Published, Superseded, Archived, Withdrawn];
}

public enum QualityInspectionTemplateStatus
{
    Draft = 0,
    InReview = 1,
    Approved = 2,
    Published = 3,
    Superseded = 4,
    Archived = 5,
    Withdrawn = 6
}

public static class QualityInspectionStatuses
{
    public const string Draft = "Draft";
    public const string Assigned = "Assigned";
    public const string InProgress = "InProgress";
    public const string Submitted = "Submitted";
    public const string UnderReview = "UnderReview";
    public const string Passed = "Passed";
    public const string Failed = "Failed";
    public const string ConditionallyAccepted = "ConditionallyAccepted";
    public const string OnHold = "OnHold";
    public const string Cancelled = "Cancelled";
    public const string Superseded = "Superseded";
    public static readonly string[] All =
        [Draft, Assigned, InProgress, Submitted, UnderReview, Passed, Failed, ConditionallyAccepted, OnHold, Cancelled, Superseded];
}

public enum QualityInspectionStatus
{
    Draft = 0,
    Assigned = 1,
    InProgress = 2,
    Submitted = 3,
    UnderReview = 4,
    Passed = 5,
    Failed = 6,
    ConditionallyAccepted = 7,
    OnHold = 8,
    Cancelled = 9,
    Superseded = 10
}

public static class QualityInspectionDecisions
{
    public const string Pass = "Pass";
    public const string Fail = "Fail";
    public const string Incomplete = "Incomplete";
    public const string RequiresReview = "RequiresReview";
    public const string ConditionallyAccepted = "ConditionallyAccepted";
    public const string OnHold = "OnHold";
    public const string NotApplicable = "NotApplicable";
}

public static class QualityPlanNonconformanceStatuses
{
    public const string Open = "Open";
    public const string UnderReview = "UnderReview";
    public const string DispositionPending = "DispositionPending";
    public const string ReworkRequired = "ReworkRequired";
    public const string RetestRequired = "RetestRequired";
    public const string Rejected = "Rejected";
    public const string Closed = "Closed";
    public const string Cancelled = "Cancelled";
    public static readonly string[] All =
        [Open, UnderReview, DispositionPending, ReworkRequired, RetestRequired, Rejected, Closed, Cancelled];
}

public enum QualityPlanNonconformanceStatus
{
    Open = 0,
    UnderReview = 1,
    DispositionPending = 2,
    ReworkRequired = 3,
    RetestRequired = 4,
    Rejected = 5,
    Closed = 6,
    Cancelled = 7
}

public static class QualityPlanDispositions
{
    public const string None = "None";
    public const string Rework = "Rework";
    public const string Repair = "Repair";
    public const string Reinspect = "Reinspect";
    public const string Reject = "Reject";
    public const string Scrap = "Scrap";
    public const string ReturnForClarification = "ReturnForClarification";
    public const string Other = "Other";
    public static readonly string[] All =
        [None, Rework, Repair, Reinspect, Reject, Scrap, ReturnForClarification, Other];
}

public enum QualityPlanDisposition
{
    None = 0,
    Rework = 1,
    Repair = 2,
    Reinspect = 3,
    Reject = 4,
    Scrap = 5,
    ReturnForClarification = 6,
    Other = 7
}

public static class QualityPlanHoldStatuses
{
    public const string Active = "Active";
    public const string AwaitingReview = "AwaitingReview";
    public const string AwaitingRework = "AwaitingRework";
    public const string AwaitingReinspection = "AwaitingReinspection";
    public const string ReleaseRequested = "ReleaseRequested";
    public const string Released = "Released";
    public const string Cancelled = "Cancelled";
    public static readonly string[] All =
        [Active, AwaitingReview, AwaitingRework, AwaitingReinspection, ReleaseRequested, Released, Cancelled];
    public static bool IsBlocking(string status) => status is not (Released or Cancelled);
}

public enum QualityPlanHoldStatus
{
    Active = 0,
    AwaitingReview = 1,
    AwaitingRework = 2,
    AwaitingReinspection = 3,
    ReleaseRequested = 4,
    Released = 5,
    Cancelled = 6
}

public static class QualityStageGateBehaviors
{
    public const string None = "None";
    public const string BeforeNextStage = "BeforeNextStage";
    public const string BeforeRelease = "BeforeRelease";
    public const string BeforeDispatch = "BeforeDispatch";
    public static readonly string[] All = [None, BeforeNextStage, BeforeRelease, BeforeDispatch];
}

public static class QualityInspectorRoles
{
    public const string Inspector = "Inspector";
    public const string Reviewer = "Reviewer";
}

public static class QualityAssignmentActions
{
    public const string Assigned = "Assigned";
    public const string Reassigned = "Reassigned";
    public const string Unassigned = "Unassigned";
}

public static class QualityPlanRuleKinds
{
    public const string ProductCategory = "ProductCategory";
    public const string RestorationType = "RestorationType";
    public const string Material = "Material";
    public const string Process = "Process";
    public const string WorkCenter = "WorkCenter";
    public const string EquipmentCategory = "EquipmentCategory";
    public const string CaseOverride = "CaseOverride";
    public const string Default = "Default";
    public static readonly string[] All =
        [ProductCategory, RestorationType, Material, Process, WorkCenter, EquipmentCategory, CaseOverride, Default];
}

public sealed class QualityProgramSettings
{
    public Guid OrgId { get; set; }
    /// <summary>When true, an accepted case must have at least one published applicable plan.</summary>
    public bool RequirePublishedPlanForAcceptedCases { get; set; }
    /// <summary>Allows a configured plan stage to use conditional acceptance for non-critical failures.</summary>
    public bool AllowConditionalAcceptance { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public Guid UpdatedByMembershipId { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class QualityStage
{
    public Guid StageId { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int Sequence { get; set; }
    public string? ProductCategory { get; set; }
    public string? ProcessKey { get; set; }
    public bool IsMandatory { get; set; } = true;
    public bool RequiresApproval { get; set; }
    public string GateBehavior { get; set; } = QualityStageGateBehaviors.BeforeRelease;
    public Guid? RequiredSkillId { get; set; }
    public int? MinProficiencyOrdinal { get; set; }
    public Guid? RequiredCertificationTypeId { get; set; }
    public string? RequiredPermission { get; set; }
    public bool IsActive { get; set; } = true;
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class QualityStageDependency
{
    public Guid DependencyId { get; set; }
    public Guid OrgId { get; set; }
    public Guid StageId { get; set; }
    public Guid PrerequisiteStageId { get; set; }
}

public sealed class QualityPlan
{
    public Guid PlanId { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public Guid OwnerMembershipId { get; set; }
    public QualityPlanStatus Status { get; set; } = QualityPlanStatus.Draft;
    public Guid? CurrentVersionId { get; set; }
    public int CurrentVersionNumber { get; set; } = 1;
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class QualityPlanVersion
{
    public Guid PlanVersionId { get; set; }
    public Guid OrgId { get; set; }
    public Guid PlanId { get; set; }
    public int VersionNumber { get; set; }
    public QualityPlanStatus Status { get; set; } = QualityPlanStatus.Draft;
    public string? ChangeReason { get; set; }
    public int Priority { get; set; }
    /// <summary>Canonical immutable definition snapshot: stage bindings, review/conditional policy,
    /// documentation reference. Never edited after publication.</summary>
    public string DefinitionJson { get; set; } = "{}";
    public DateTimeOffset? EffectiveFromUtc { get; set; }
    public DateTimeOffset? EffectiveToUtc { get; set; }
    public DateTimeOffset? SubmittedAtUtc { get; set; }
    public Guid? SubmittedByMembershipId { get; set; }
    public DateTimeOffset? ApprovedAtUtc { get; set; }
    public Guid? ApprovedByMembershipId { get; set; }
    public DateTimeOffset? PublishedAtUtc { get; set; }
    public Guid? PublishedByMembershipId { get; set; }
    public DateTimeOffset? SupersededAtUtc { get; set; }
    public Guid? SupersededByVersionId { get; set; }
    public Guid? SupersededByMembershipId { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class QualityPlanApplicabilityRule
{
    public Guid RuleId { get; set; }
    public Guid OrgId { get; set; }
    public Guid PlanVersionId { get; set; }
    public string RuleKind { get; set; } = QualityPlanRuleKinds.Default;
    public string? MatchValue { get; set; }
    public Guid? MatchId { get; set; }
}

public sealed class QualityInspectionTemplate
{
    public Guid TemplateId { get; set; }
    public Guid OrgId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? Category { get; set; }
    public QualityInspectionTemplateStatus Status { get; set; } = QualityInspectionTemplateStatus.Draft;
    public Guid? CurrentVersionId { get; set; }
    public int CurrentVersionNumber { get; set; } = 1;
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class QualityInspectionTemplateVersion
{
    public Guid TemplateVersionId { get; set; }
    public Guid OrgId { get; set; }
    public Guid TemplateId { get; set; }
    public int VersionNumber { get; set; }
    public QualityInspectionTemplateStatus Status { get; set; } = QualityInspectionTemplateStatus.Draft;
    public string? ChangeReason { get; set; }
    /// <summary>Canonical typed inspection schema snapshot (sections, fields, conditions, evidence rules).</summary>
    public string SchemaJson { get; set; } = "{}";
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? SubmittedAtUtc { get; set; }
    public Guid? SubmittedByMembershipId { get; set; }
    public DateTimeOffset? ApprovedAtUtc { get; set; }
    public Guid? ApprovedByMembershipId { get; set; }
    public DateTimeOffset? PublishedAtUtc { get; set; }
    public Guid? PublishedByMembershipId { get; set; }
    public DateTimeOffset? SupersededAtUtc { get; set; }
    public Guid? SupersededByVersionId { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class QualityPlanInspection
{
    public Guid InspectionId { get; set; }
    public Guid OrgId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid CaseId { get; set; }
    public Guid? TaskId { get; set; }
    public string? OperationKey { get; set; }
    public Guid? WorkcellId { get; set; }
    public Guid PlanId { get; set; }
    public Guid PlanVersionId { get; set; }
    public int PlanVersionNumber { get; set; }
    public Guid TemplateId { get; set; }
    public Guid TemplateVersionId { get; set; }
    public int TemplateVersionNumber { get; set; }
    public string StageCode { get; set; } = string.Empty;
    public string StageName { get; set; } = string.Empty;
    public int StageSequence { get; set; }
    public QualityInspectionStatus Status { get; set; } = QualityInspectionStatus.Draft;
    public string DecisionOutcome { get; set; } = string.Empty;
    public string? DecisionSummary { get; set; }
    /// <summary>Server explanation snapshot (passed/failed/missing criteria, warnings, policy, measurements).</summary>
    public string? DecisionJson { get; set; }
    /// <summary>Immutable submitted values snapshot (raw + normalized measurement facts).</summary>
    public string? ResultValuesJson { get; set; }
    /// <summary>Immutable template + plan stage + qualification snapshot pinned at creation.</summary>
    public string SnapshotJson { get; set; } = "{}";
    public Guid? AssignedInspectorMembershipId { get; set; }
    public Guid? InspectorMembershipId { get; set; }
    public Guid? ReviewerMembershipId { get; set; }
    public string? ReviewNote { get; set; }
    public string? EvidenceNote { get; set; }
    public string? Priority { get; set; }
    public DateTimeOffset? DueDateUtc { get; set; }
    public DateTimeOffset? StartedAtUtc { get; set; }
    public DateTimeOffset? SubmittedAtUtc { get; set; }
    public DateTimeOffset? DecidedAtUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public DateTimeOffset? ConditionalValidUntilUtc { get; set; }
    public string? ConditionalRestrictions { get; set; }
    public string? ConditionalReason { get; set; }
    public Guid? OriginalInspectionId { get; set; }
    public Guid? ReworkTaskId { get; set; }
    public Guid? HoldId { get; set; }
    public Guid? NonconformanceId { get; set; }
    public string? OpKey { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class QualityPlanInspectionResult
{
    public Guid ResultId { get; set; }
    public Guid OrgId { get; set; }
    public Guid InspectionId { get; set; }
    public string FieldCode { get; set; } = string.Empty;
    public string FieldLabel { get; set; } = string.Empty;
    public string FieldType { get; set; } = string.Empty;
    public string? RawValue { get; set; }
    public decimal? NumericValue { get; set; }
    public string? EnteredUnit { get; set; }
    public string? NormalizedUnit { get; set; }
    public decimal? NormalizedValue { get; set; }
    public decimal? MinSnapshot { get; set; }
    public decimal? MaxSnapshot { get; set; }
    public bool MinInclusive { get; set; } = true;
    public bool MaxInclusive { get; set; } = true;
    public string? Status { get; set; }
    public string? Message { get; set; }
    public string? Criticality { get; set; }
    public string? EvaluationJson { get; set; }
    public Guid RecordedByMembershipId { get; set; }
    public DateTimeOffset RecordedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class QualityPlanInspectionEvidence
{
    public Guid EvidenceId { get; set; }
    public Guid OrgId { get; set; }
    public Guid InspectionId { get; set; }
    public string? FieldCode { get; set; }
    public string? Description { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public string Sha256 { get; set; } = string.Empty;
    public string StorageKey { get; set; } = string.Empty;
    public Guid UploadedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class QualityInspectionAssignmentHistory
{
    public Guid AssignmentId { get; set; }
    public Guid OrgId { get; set; }
    public Guid InspectionId { get; set; }
    public Guid MembershipId { get; set; }
    public string Role { get; set; } = QualityInspectorRoles.Inspector;
    public string Action { get; set; } = QualityAssignmentActions.Assigned;
    public string? Reason { get; set; }
    public Guid ActorMembershipId { get; set; }
    public DateTimeOffset OccurredAtUtc { get; set; }
}

public sealed class QualityPlanNonconformance
{
    public Guid NcrId { get; set; }
    public Guid OrgId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid CaseId { get; set; }
    public Guid? InspectionId { get; set; }
    public string? FailedCriteriaJson { get; set; }
    public string Category { get; set; } = "Other";
    public string Severity { get; set; } = "Major";
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public Guid? EvidenceId { get; set; }
    public QualityPlanNonconformanceStatus Status { get; set; } = QualityPlanNonconformanceStatus.Open;
    public QualityPlanDisposition Disposition { get; set; } = QualityPlanDisposition.None;
    public string? DispositionNote { get; set; }
    public Guid? AssignedToMembershipId { get; set; }
    public Guid? ReworkTaskId { get; set; }
    public Guid? ReinspectionId { get; set; }
    public string? ResolutionNote { get; set; }
    public string? OpKey { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public DateTimeOffset? ClosedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class QualityPlanHold
{
    public Guid HoldId { get; set; }
    public Guid OrgId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid CaseId { get; set; }
    public Guid? InspectionId { get; set; }
    public Guid? NcrId { get; set; }
    public string ScopeKind { get; set; } = "Case";
    public Guid ScopeId { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string Trigger { get; set; } = "inspection-failed";
    public string RequiredAction { get; set; } = string.Empty;
    public QualityPlanHoldStatus Status { get; set; } = QualityPlanHoldStatus.Active;
    public Guid? AssignedToMembershipId { get; set; }
    /// <summary>Mirrored legacy QualityHold row so existing planning, execution, case and release enforcement sees it.</summary>
    public Guid? LegacyHoldId { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public Guid? ReleasedByMembershipId { get; set; }
    public DateTimeOffset? ReleasedAtUtc { get; set; }
    public string? ReleaseNote { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
