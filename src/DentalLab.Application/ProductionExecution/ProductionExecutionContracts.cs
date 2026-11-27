// Phase 34 read contracts. These are orchestration facts, not source-domain
// copies: every row carries the owning domain and source reference.

namespace DentalLab.Application.ProductionExecution;

public static class ExecutionReadinessStatus
{
    public const string Pass = "Pass";
    public const string Warning = "Warning";
    public const string Blocked = "Blocked";
    public const string Unknown = "Unknown";
    public const string NotApplicable = "NotApplicable";
}

public static class ExecutionReadinessDecision
{
    public const string Ready = "Ready";
    public const string ReadyWithWarnings = "ReadyWithWarnings";
    public const string Blocked = "Blocked";
    public const string Unknown = "Unknown";
}

public static class ExecutionReadinessStage
{
    public const string Preparation = "Preparation";
    public const string Execution = "Execution";
}

public sealed record ExecutionReadinessDimension(
    string Key, string Status, string Summary, string SourceDomain,
    string? SourceReference, string? RequiredAction, IReadOnlyList<string> Details);

public sealed record ExecutionReadinessResult(
    Guid TaskId, Guid CaseId, string CaseNumber, string TaskTitle, string TaskStatus,
    Guid? BranchId, string Stage, string Decision, DateTimeOffset EvaluatedAtUtc,
    IReadOnlyList<ExecutionReadinessDimension> Dimensions,
    IReadOnlyList<string> Blockers, IReadOnlyList<string> Warnings,
    IReadOnlyList<string> MissingData);

public sealed record ExecutionQueueRow(
    Guid TaskId, Guid CaseId, string CaseNumber, string TaskTitle, string TaskStatus,
    string Priority, DateOnly? DueDate, Guid? AssignedMembershipId, Guid? BranchId,
    string Decision, int BlockerCount, int WarningCount, string? PrimaryBlocker,
    string? PrimaryWarning, DateTimeOffset? PlannedStartUtc, DateTimeOffset? PlannedEndUtc,
    string? WorkcellName, DateTimeOffset EvaluatedAtUtc);

public sealed record ExecutionQueueResult(
    IReadOnlyList<ExecutionQueueRow> Items, int Total, int Page, int PageSize,
    DateTimeOffset EvaluatedAtUtc, IReadOnlyList<string> DataNotes,
    IReadOnlyList<string>? DataNoteCodes = null);

public sealed record ExecutionScheduleSummary(
    Guid AllocationId, Guid PlanId, string PlanName, string PlanStatus, Guid VersionId,
    int VersionNumber, string VersionStatus, Guid WorkcellId, string WorkcellName,
    DateTimeOffset StartUtc, DateTimeOffset EndUtc, int Minutes, bool Locked,
    bool IsManual, string DurationSource);

public sealed record ExecutionOperationView(
    Guid OperationId, string Type, string Status, Guid? EquipmentId, Guid? OperatorMembershipId,
    DateTimeOffset? StartedAtUtc, DateTimeOffset? CompletedAtUtc, string? Outcome,
    Guid? MovementId, DateTimeOffset CreatedAtUtc);

public sealed record ExecutionChecklistView(
    Guid ItemId, string Text, bool IsDone, int Position, DateTimeOffset? DoneAtUtc);

public sealed record ExecutionDependencyView(
    Guid TaskId, string? Title, string? Status, bool IsComplete);

public sealed record ExecutionQualityHoldView(
    Guid HoldId, string ScopeKind, string Reason, string Status, DateTimeOffset CreatedAtUtc);

public sealed record ExecutionMaterialRequirementView(
    Guid RequirementId, Guid ItemId, string Sku, string ItemName, decimal RequiredQuantity,
    string Unit, string LotPolicy, string Status, string CoverageCode,
    decimal StockAvailable, decimal ReservedForTask, decimal IssuedForTask,
    decimal Coverage, int EligibleLotCount, DateOnly? EarliestEligibleExpiry,
    IReadOnlyList<Guid> ReservationIds, IReadOnlyList<Guid> IssueIds,
    string? BlockingReason, DateTimeOffset CreatedAtUtc);

public sealed record ExecutionTimelineEntry(
    string EventType, string SourceDomain, string SourceReference, string Summary,
    Guid? ActorMembershipId, DateTimeOffset OccurredAtUtc);

public sealed record ExecutionWorkspace(
    Guid TaskId, Guid CaseId, string CaseNumber, string CaseStatus, string TaskTitle,
    string TaskStatus, string TaskPriority, Guid? AssignedMembershipId, Guid? RequiredSkillId,
    DateOnly? DueDate, Guid? BranchId, ExecutionReadinessResult Readiness,
    ExecutionScheduleSummary? Schedule,
    IReadOnlyList<ExecutionOperationView> Operations,
    IReadOnlyList<ExecutionChecklistView> Checklist,
    IReadOnlyList<ExecutionDependencyView> Dependencies,
    IReadOnlyList<ExecutionQualityHoldView> QualityHolds,
    IReadOnlyList<ExecutionMaterialRequirementView> Materials,
    IReadOnlyList<ExecutionTimelineEntry> Timeline,
    IReadOnlyList<string> DataNotes,
    IReadOnlyList<string>? DataNoteCodes = null);

public sealed record ExecutionExceptionRow(
    Guid TaskId, Guid CaseId, string CaseNumber, string TaskTitle, string Dimension,
    string Status, string Summary, string SourceDomain, string? SourceReference,
    string? RequiredAction, DateTimeOffset EvaluatedAtUtc);

public sealed record ExecutionOverview(
    int EvaluatedTasks, int Ready, int ReadyWithWarnings, int Blocked, int Unknown,
    int InProgress, int BlockingDimensions, int ExceptionCount,
    DateTimeOffset CalculatedAtUtc, IReadOnlyList<string> DataNotes,
    IReadOnlyList<string>? DataNoteCodes = null);
