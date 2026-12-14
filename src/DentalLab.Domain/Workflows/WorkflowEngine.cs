// Configurable workflow engine. Deliberately modeled as separate roots:
// Definition (editable identity) -> Version (immutable once published) ->
// Stage/Transition graph -> Instance (pins one version for life) ->
// StageInstance -> Task -> Assignment + append-only TransitionHistory.
//
// A published version is never mutated; edits clone into a new Draft. A running
// instance keeps its original WorkflowVersionId even after newer versions publish.
// All rows are tenant-scoped by OrgId (fail-closed DbContext filters).

namespace DentalLab.Domain.Workflows;

public enum WorkflowVersionStatus
{
    Draft = 0,
    Published = 1,
    Archived = 2
}

public enum WorkflowStageType
{
    Start = 0,
    Task = 1,
    Approval = 2,
    Condition = 3,
    Parallel = 4,
    Notification = 5,
    Delay = 6,
    End = 7
}

public enum WorkflowInstanceStatus
{
    Running = 0,
    Paused = 1,
    Completed = 2,
    Cancelled = 3
}

public enum WorkflowStageInstanceStatus
{
    Pending = 0,
    Active = 1,
    WaitingApproval = 2,
    Completed = 3,
    Rejected = 4,
    Skipped = 5,
    Cancelled = 6
}

public enum WorkflowTaskStatus
{
    New = 0,
    InProgress = 1,
    Paused = 2,
    WaitingApproval = 3,
    Completed = 4,
    Rejected = 5,
    Cancelled = 6
}

public enum WorkflowAssignmentMode
{
    Manual = 0,
    Auto = 1,
    Group = 2
}

public enum WorkflowTransitionOutcome
{
    Complete = 0,
    Approve = 1,
    Reject = 2,
    Condition = 3
}

public enum WorkflowPriority
{
    Low = 0,
    Normal = 1,
    High = 2,
    Urgent = 3
}

public enum WorkflowTaskAssignmentKind
{
    Assignee = 0,
    Reviewer = 1,
    Successor = 2
}

public sealed class WorkflowDefinition
{
    public Guid WorkflowDefinitionId { get; set; }
    public Guid OrgId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Category { get; set; } = "General";
    public Guid? PublishedVersionId { get; set; }
    public bool IsActive { get; set; } = true;
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class WorkflowVersion
{
    public Guid WorkflowVersionId { get; set; }
    public Guid OrgId { get; set; }
    public Guid WorkflowDefinitionId { get; set; }
    public int VersionNumber { get; set; }
    public WorkflowVersionStatus Status { get; set; } = WorkflowVersionStatus.Draft;
    public string? ChangeSummary { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public Guid? PublishedByMembershipId { get; set; }
    public DateTimeOffset? PublishedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class WorkflowStage
{
    public Guid WorkflowStageId { get; set; }
    public Guid OrgId { get; set; }
    public Guid WorkflowVersionId { get; set; }
    /// <summary>Stable key inside a version; referenced by transitions and history.</summary>
    public string StageKey { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public WorkflowStageType StageType { get; set; } = WorkflowStageType.Task;
    public int SortOrder { get; set; }
    public double PositionX { get; set; }
    public double PositionY { get; set; }
    public WorkflowAssignmentMode AssignmentMode { get; set; } = WorkflowAssignmentMode.Manual;
    public Guid? AssigneeMembershipId { get; set; }
    public Guid? AssigneeRoleId { get; set; }
    public Guid? AssigneeOrgUnitId { get; set; }
    public int? DueHours { get; set; }
    public WorkflowPriority Priority { get; set; } = WorkflowPriority.Normal;
    /// <summary>When true a task may be sent back to any previously completed stage.</summary>
    public bool AllowReturn { get; set; }
    /// <summary>JSON array: [{key,label,type,required,options?}].</summary>
    public string FormSchemaJson { get; set; } = "[]";
    /// <summary>JSON array: [{key,label,required}].</summary>
    public string ChecklistJson { get; set; } = "[]";
}

public sealed class WorkflowTransition
{
    public Guid WorkflowTransitionId { get; set; }
    public Guid OrgId { get; set; }
    public Guid WorkflowVersionId { get; set; }
    public Guid FromStageId { get; set; }
    public Guid ToStageId { get; set; }
    public string? Label { get; set; }
    public WorkflowTransitionOutcome Outcome { get; set; } = WorkflowTransitionOutcome.Complete;
    /// <summary>JSON array of simple predicates evaluated against the case context.</summary>
    public string? ConditionJson { get; set; }
    public int SortOrder { get; set; }
}

public sealed class WorkflowInstance
{
    public Guid WorkflowInstanceId { get; set; }
    public Guid OrgId { get; set; }
    public Guid WorkflowDefinitionId { get; set; }
    /// <summary>Pinned at start; never re-pointed when newer versions publish.</summary>
    public Guid WorkflowVersionId { get; set; }
    public Guid CaseId { get; set; }
    public WorkflowInstanceStatus Status { get; set; } = WorkflowInstanceStatus.Running;
    public Guid StartedByMembershipId { get; set; }
    public DateTimeOffset StartedAtUtc { get; set; }
    public DateTimeOffset? PausedAtUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public DateTimeOffset? CancelledAtUtc { get; set; }
    public string? CancelReason { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class WorkflowStageInstance
{
    public Guid WorkflowStageInstanceId { get; set; }
    public Guid OrgId { get; set; }
    public Guid WorkflowInstanceId { get; set; }
    public Guid WorkflowStageId { get; set; }
    public WorkflowStageInstanceStatus Status { get; set; } = WorkflowStageInstanceStatus.Pending;
    public int Attempt { get; set; } = 1;
    /// <summary>Set for branches created by a Parallel stage; used to join branches.</summary>
    public Guid? ForkStageInstanceId { get; set; }
    public int Sequence { get; set; }
    public DateTimeOffset? ActivatedAtUtc { get; set; }
    public DateTimeOffset? DueAtUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public Guid? CompletedByMembershipId { get; set; }
    public string? Outcome { get; set; }
    public string? Notes { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class WorkflowTask
{
    public Guid WorkflowTaskId { get; set; }
    public Guid OrgId { get; set; }
    public Guid WorkflowInstanceId { get; set; }
    public Guid WorkflowStageInstanceId { get; set; }
    public Guid CaseId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public WorkflowTaskStatus Status { get; set; } = WorkflowTaskStatus.New;
    public WorkflowPriority Priority { get; set; } = WorkflowPriority.Normal;
    public WorkflowAssignmentMode AssignmentMode { get; set; } = WorkflowAssignmentMode.Manual;
    public Guid? AssignedMembershipId { get; set; }
    public Guid? AssignedOrgUnitId { get; set; }
    public DateTimeOffset? DueAtUtc { get; set; }
    public DateTimeOffset? StartedAtUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public Guid? CompletedByMembershipId { get; set; }
    public string? Outcome { get; set; }
    public string? BlockReason { get; set; }
    /// <summary>JSON object of stage form values (validated keys only).</summary>
    public string FormDataJson { get; set; } = "{}";
    /// <summary>JSON array snapshot: [{key,label,required,done,doneByMembershipId,doneAtUtc}].</summary>
    public string ChecklistStateJson { get; set; } = "[]";
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class WorkflowTaskAssignment
{
    public Guid WorkflowTaskAssignmentId { get; set; }
    public Guid OrgId { get; set; }
    public Guid WorkflowTaskId { get; set; }
    public Guid MembershipId { get; set; }
    public WorkflowTaskAssignmentKind Kind { get; set; } = WorkflowTaskAssignmentKind.Assignee;
    public Guid AssignedByMembershipId { get; set; }
    public DateTimeOffset AssignedAtUtc { get; set; }
    public DateTimeOffset? UnassignedAtUtc { get; set; }
    public string? Reason { get; set; }
}

public sealed class WorkflowTransitionHistory
{
    public Guid WorkflowTransitionHistoryId { get; set; }
    public Guid OrgId { get; set; }
    public Guid WorkflowInstanceId { get; set; }
    public Guid? FromStageId { get; set; }
    public Guid? ToStageId { get; set; }
    public Guid? TaskId { get; set; }
    public string Action { get; set; } = string.Empty;
    public string? Outcome { get; set; }
    public Guid? ActorMembershipId { get; set; }
    public string? Note { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}
