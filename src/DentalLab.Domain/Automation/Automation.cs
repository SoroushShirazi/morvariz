// Phase 28: governed automation definitions. A definition is the editable
// identity; each version is an immutable-once-published graph snapshot. Runtime
// executions always pin the exact version that started them.

namespace DentalLab.Domain.Automation;

public enum AutomationActivation
{
    Disabled = 0,
    Enabled = 1,
    Paused = 2,
    Retired = 3
}

public enum AutomationVersionStatus
{
    Draft = 0,
    InReview = 1,
    Approved = 2,
    Rejected = 3,
    Published = 4
}

public enum AutomationExecutionStatus
{
    Pending = 0,
    Running = 1,
    Succeeded = 2,
    Failed = 3,
    Cancelled = 4,
    Skipped = 5
}

public enum AutomationNodeStatus
{
    Pending = 0,
    Running = 1,
    Succeeded = 2,
    Skipped = 3,
    Failed = 4,
    Cancelled = 5
}

public sealed class AutomationDefinition
{
    public Guid AutomationId { get; set; }
    public Guid OrgId { get; set; }
    public Guid? BranchId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Category { get; set; } = "Administration";
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public Guid? PublishedVersionId { get; set; }
    public AutomationActivation Activation { get; set; } = AutomationActivation.Disabled;
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class AutomationVersion
{
    public Guid VersionId { get; set; }
    public Guid OrgId { get; set; }
    public Guid AutomationId { get; set; }
    public int VersionNumber { get; set; }
    public string TriggerKey { get; set; } = string.Empty;
    public string GraphJson { get; set; } = "{}";
    public string Status { get; set; } = nameof(AutomationVersionStatus.Draft);
    public string? ValidationJson { get; set; }
    public string? SimulationJson { get; set; }
    public string? ChangeSummary { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? SubmittedAtUtc { get; set; }
    public Guid? DecidedByMembershipId { get; set; }
    public DateTimeOffset? DecidedAtUtc { get; set; }
    public DateTimeOffset? PublishedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class AutomationApproval
{
    public Guid ApprovalId { get; set; }
    public Guid OrgId { get; set; }
    public Guid AutomationId { get; set; }
    public Guid VersionId { get; set; }
    public string Decision { get; set; } = string.Empty;
    public Guid ReviewerMembershipId { get; set; }
    public string? Note { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class AutomationExecution
{
    public Guid ExecutionId { get; set; }
    public Guid OrgId { get; set; }
    public Guid AutomationId { get; set; }
    public Guid VersionId { get; set; }
    public string TriggerKey { get; set; } = string.Empty;
    public string TriggerKind { get; set; } = string.Empty;
    public string Status { get; set; } = nameof(AutomationExecutionStatus.Pending);
    public Guid InitiatingMembershipId { get; set; }
    public string IdempotencyKey { get; set; } = string.Empty;
    public string InputJson { get; set; } = "{}";
    public string? ErrorCategory { get; set; }
    public string? ErrorMessage { get; set; }
    public DateTimeOffset StartedAtUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public DateTimeOffset? CancelRequestedAtUtc { get; set; }
    public int ChainDepth { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class AutomationNodeExecution
{
    public Guid NodeExecutionId { get; set; }
    public Guid OrgId { get; set; }
    public Guid ExecutionId { get; set; }
    public string NodeId { get; set; } = string.Empty;
    public string NodeType { get; set; } = string.Empty;
    public string? NodeKey { get; set; }
    public string Status { get; set; } = nameof(AutomationNodeStatus.Pending);
    public int Attempt { get; set; } = 1;
    public string? InputJson { get; set; }
    public string? OutputJson { get; set; }
    public string? ErrorCategory { get; set; }
    public string? ErrorMessage { get; set; }
    public DateTimeOffset StartedAtUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
}

public sealed class AutomationSchedule
{
    public Guid ScheduleId { get; set; }
    public Guid OrgId { get; set; }
    public Guid AutomationId { get; set; }
    public Guid VersionId { get; set; }
    public string Recurrence { get; set; } = "Daily";
    public string TimeOfDay { get; set; } = "09:00";
    public string? Weekday { get; set; }
    public string TimeZoneId { get; set; } = "UTC";
    public bool Enabled { get; set; }
    public DateTimeOffset NextRunUtc { get; set; }
    public DateTimeOffset? LastRunUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
