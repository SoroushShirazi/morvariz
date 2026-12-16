// MP23: typed, read-only workflow intelligence contracts. Every value maps to
// an existing persisted record or an explicitly derived measurement; there are
// no synthetic stages, no invented SLAs and no model-generated numbers.

namespace DentalLab.Application.Workflows;

public static class WorkflowKeys
{
    public const string Production = "production";
    public const string Case = "case";

    public static readonly IReadOnlyList<string> All = [Production, Case];
}

public static class WorkflowInsightStatuses
{
    public const string Reviewed = "Reviewed";
    public const string Investigating = "Investigating";
    public const string Dismissed = "Dismissed";
}

public sealed record WorkflowStageInfo(
    string Key,
    string LabelKey,
    bool Terminal,
    string? EntersAtField,
    int CurrentCount,
    int ActiveCount,
    double? MedianAgeHours,
    int AgeSample,
    int AgeEligible,
    string? AgeLimitationKey);

public sealed record WorkflowTransitionInfo(
    string From,
    string To,
    string TriggerKey,
    int ObservedCount,
    string EvidenceKey,
    string? LimitationKey);

public sealed record WorkflowDefinitionInfo(
    string Key,
    string NameKey,
    string DescriptionKey,
    string Source,
    string Version,
    IReadOnlyList<WorkflowStageInfo> Stages,
    IReadOnlyList<WorkflowTransitionInfo> Transitions,
    int CurrentInstances,
    int ActiveInstances);

public sealed record WorkflowEvidence(
    string Kind,
    string Id,
    string Label,
    string? Detail,
    string? Route,
    DateTimeOffset? AtUtc,
    string? Status);

public sealed record WorkflowInsightInfo(
    string Key,
    string Code,
    string Workflow,
    string? Stage,
    string Severity,
    string Reliability,
    int SampleSize,
    int Denominator,
    double? PrimaryValue,
    string Unit,
    double? BaselineValue,
    string RecommendationKey,
    IReadOnlyList<WorkflowEvidence> Evidence,
    IReadOnlyList<string> LimitationKeys,
    string? ReviewStatus,
    string? ReviewNote,
    DateTimeOffset? ReviewedAtUtc);

public sealed record WorkflowCoverage(
    string Key,
    int Eligible,
    int Measured,
    string State,
    string ExplanationKey);

public sealed record WorkflowWorkcellRow(
    Guid? WorkcellId,
    string Name,
    int EquipmentCount,
    int ActiveTasks,
    int ActiveOperations,
    int CompletedOperationsInWindow,
    double? MedianOperationHours,
    int OperationSample);

public sealed record WorkflowWorkloadRow(
    Guid? MembershipId,
    string? MemberName,
    int ActiveTasks,
    int OpenTasks,
    int InProgressTasks,
    int BlockedTasks,
    int ActiveRework,
    double? MedianActiveAgeHours,
    int AgeSample);

public sealed record WorkflowReworkRow(
    Guid TaskId,
    Guid CaseId,
    string? CaseNumber,
    string Title,
    string Status,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? CompletedAtUtc,
    Guid? SourceInspectionId,
    string? SourceReason,
    string? Route);

public sealed record WorkflowDependencyRow(
    Guid TaskId,
    string TaskTitle,
    string TaskStatus,
    Guid DependsOnTaskId,
    string DependsOnTitle,
    string DependsOnStatus,
    bool Blocking,
    string? CaseNumber,
    string? Route);

public sealed record WorkflowHandoffRow(
    Guid HandoffId,
    Guid CaseId,
    string? CaseNumber,
    string Status,
    Guid? TaskId,
    DateTimeOffset CreatedAtUtc,
    double AgeHours,
    string? Route);

public sealed record WorkflowOverviewMetrics(
    int TotalInstances,
    int ActiveInstances,
    int CreatedInWindow,
    int CompletedInWindow,
    int CancelledInWindow,
    int Blocked,
    int ReworkActive,
    int Inspections,
    int FailedInspections,
    int ActiveHolds,
    int DependencyEdges,
    int BlockedDependencyEdges,
    int ActiveHandoffs,
    int IncomingHandoffs,
    double? MedianOpenAgeHours,
    int OpenAgeSample,
    double? MedianInProgressAgeHours,
    int InProgressAgeSample,
    double? MedianLifetimeHours,
    int LifetimeSample,
    double? MedianActiveSpanHours,
    int ActiveSpanSample,
    double? MedianCaseCycleHours,
    int CaseCycleSample);

public sealed record WorkflowPermissions(
    bool CanReadCases,
    bool CanReadQuality,
    bool CanReadEquipment,
    bool CanReviewInsights);

public sealed record WorkflowOverview(
    string Workflow,
    DateTimeOffset GeneratedAtUtc,
    DateTimeOffset WindowStartUtc,
    int WindowDays,
    int DataCap,
    IReadOnlyList<WorkflowDefinitionInfo> Workflows,
    WorkflowDefinitionInfo Selected,
    WorkflowOverviewMetrics Metrics,
    IReadOnlyList<WorkflowInsightInfo> Insights,
    IReadOnlyList<WorkflowWorkcellRow> Workcells,
    IReadOnlyList<WorkflowWorkloadRow> Workload,
    IReadOnlyList<WorkflowReworkRow> Rework,
    IReadOnlyList<WorkflowDependencyRow> Dependencies,
    IReadOnlyList<WorkflowHandoffRow> Handoffs,
    IReadOnlyList<WorkflowCoverage> Coverage,
    IReadOnlyList<string> LimitationKeys,
    WorkflowPermissions Permissions);

public sealed record WorkflowInstanceRow(
    string Workflow,
    string Id,
    Guid RecordId,
    Guid? CaseId,
    string? CaseNumber,
    string Title,
    string Status,
    string? Kind,
    string? Priority,
    Guid? AssignedMembershipId,
    string? AssignedTo,
    string? WorkcellName,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? StageEnteredAtUtc,
    double? AgeHours,
    string? AgeStateKey,
    DateTimeOffset? CompletedAtUtc,
    double? LifetimeHours,
    int OpenDependencies,
    int BlockingDependencies,
    string? Blocker,
    bool IsRework,
    string? Route);

public sealed record WorkflowInstancePage(
    string Workflow,
    IReadOnlyList<WorkflowInstanceRow> Items,
    int Total,
    int Page,
    int PageSize,
    DateTimeOffset GeneratedAtUtc,
    IReadOnlyList<string> LimitationKeys,
    int Max = 100);

public sealed record WorkflowInsightReviewRequest(
    string? Workflow,
    int Days,
    string? InsightKey,
    string? Status,
    string? Note);

public sealed record WorkflowInsightReviewInfo(
    string InsightKey,
    string Status,
    string? Note,
    DateTimeOffset CreatedAtUtc);
