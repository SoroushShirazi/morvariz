// M08: production tasks and quality inspections bound to the Case aggregate.
// No parallel Order/Workflow universe: a task is a unit of work ON a case, an inspection is a
// verdict ON a case (optionally tied to the task it inspected). Both are tenant-scoped by OrgId
// with blind 404s and permission checks in the service. History is append-only: inspections are
// never updated, rework creates a NEW task linked to the failed inspection.

namespace DentalLab.Domain.Cases;

public enum ProductionTaskStatus
{
    Open = 0,
    InProgress = 1,
    Blocked = 2,
    Completed = 3,
    Cancelled = 4
}

public enum ProductionTaskKind
{
    Standard = 0,
    Rework = 1
}

/// <summary>Triage ordering only: priority never gates a status transition,
/// assignment, or completion. Higher value = more urgent (Urgent sorts first).</summary>
public enum ProductionTaskPriority
{
    Low = 0,
    Normal = 1,
    High = 2,
    Urgent = 3
}

/// <summary>G13: checklist step on a production task. Done flags gate task
/// completion (server-enforced guardrail); items are never deleted by
/// completion — history stays intact.</summary>
public sealed class TaskChecklistItem
{
    public Guid ItemId { get; set; }
    public Guid OrgId { get; set; }
    public Guid TaskId { get; set; }
    public string Text { get; set; } = string.Empty;
    public bool IsDone { get; set; }
    public int Position { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? DoneAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>REQ-TSK-01: user-declared sequencing edge — TaskId waits for
/// DependsOnTaskId. Same case+org only (ADR-0008: Guid references, no FKs).
/// Cycles are rejected at creation; start/complete require all dependencies
/// Completed. Edges are removed explicitly, never by automation.</summary>
public sealed class TaskDependency
{
    public Guid TaskId { get; set; }
    public Guid DependsOnTaskId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

/// <summary>Task discussion entry. Flat chronological thread per task —
/// timestamped evidence with an author. No edits, no deletes (same
/// append-only rule as case notes). Tenant == OrgId, blind 404s.</summary>
public sealed class TaskComment
{
    public Guid CommentId { get; set; }
    public Guid OrgId { get; set; }
    public Guid TaskId { get; set; }
    public Guid AuthorMembershipId { get; set; }
    /// <summary>Free text, 1-2000 chars, validated at the service boundary.</summary>
    public string Body { get; set; } = string.Empty;
    /// <summary>Optional file already linked to the task's case (display reference,
    /// never a copy; same convention as case notes).</summary>
    public Guid? AttachmentAssetId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class ProductionTask
{
    public Guid TaskId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CaseId { get; set; }
    public ProductionTaskKind Kind { get; set; } = ProductionTaskKind.Standard;
    /// <summary>Rework tasks point at the failed inspection that caused them; otherwise null.</summary>
    public Guid? SourceInspectionId { get; set; }
    /// <summary>Single-level subtask link (same case+org, ADR-0008: no FK).
    /// Only top-level tasks (ParentTaskId null, no subtasks of their own) may
    /// be parents, and a task with subtasks may not become a subtask — so max
    /// depth is always 1 and cycles are structurally impossible.</summary>
    public Guid? ParentTaskId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Notes { get; set; }
    public ProductionTaskStatus Status { get; set; } = ProductionTaskStatus.Open;
    public ProductionTaskPriority Priority { get; set; } = ProductionTaskPriority.Normal;
    /// <summary>Membership reference checked by the service (ADR-0008: no cross-schema FK).</summary>
    public Guid? AssignedMembershipId { get; set; }
    /// <summary>G12-S2: optional required skill (identity.Skills reference, ADR-0008: no
    /// cross-schema FK). When set, assignment/start require a live grant; null = no gate.</summary>
    public Guid? RequiredSkillId { get; set; }
    public DateOnly? DueDate { get; set; }
    /// <summary>Block reason or completion note, depending on the last transition.</summary>
    public string? StatusNote { get; set; }
    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? StartedAtUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public enum InspectionVerdict
{
    Pass = 0,
    Fail = 1
}

/// <summary>Phase 35: an inspection result is recorded first and reviewed
/// separately. Approval confirms the result; it does not release the product.</summary>
public enum InspectionReviewStatus
{
    PendingReview = 0,
    Approved = 1,
    Rejected = 2,
    ChangesRequested = 3
}

public sealed class QualityInspection
{
    public Guid InspectionId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CaseId { get; set; }
    /// <summary>The inspected task, when the verdict targets one; otherwise a case-level verdict.</summary>
    public Guid? TaskId { get; set; }
    public InspectionVerdict Verdict { get; set; }
    /// <summary>Mandatory for Fail (the defect), optional note for Pass.</summary>
    public string? Reason { get; set; }
    /// <summary>Batch87: template used, if any. Stamped at record time;
    /// old inspections keep their revision when templates are superseded.</summary>
    public Guid? TemplateId { get; set; }
    public int? TemplateRevisionNumber { get; set; }
    public Guid InspectorMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    /// <summary>Phase 35 review state; recorded at PendingReview for new and
    /// legacy rows until an authorized reviewer acts.</summary>
    public InspectionReviewStatus ReviewStatus { get; set; } = InspectionReviewStatus.PendingReview;
    public Guid? ReviewedByMembershipId { get; set; }
    public DateTimeOffset? ReviewedAtUtc { get; set; }
    public string? ReviewNote { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
