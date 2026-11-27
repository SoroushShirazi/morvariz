// MP17: collaborative review domain. A session pins one exact immutable asset
// version and owns review items, anchors, threaded comments, assignments,
// activity, and ephemeral presence connections. It never duplicates cases,
// assets, revisions, measurements, findings, comparisons, or approvals.

namespace DentalLab.Domain.Reviews;

public static class ReviewSessionStatuses
{
    public const string Open = "Open";
    public const string Closed = "Closed";
    public const string Archived = "Archived";
    public static readonly string[] All = [Open, Closed, Archived];
}

public static class ReviewParticipantRoles
{
    public const string Initiator = "Initiator";
    public const string Reviewer = "Reviewer";
    public const string Observer = "Observer";
    public static readonly string[] All = [Initiator, Reviewer, Observer];
}

public static class ReviewParticipantStatuses
{
    public const string Invited = "Invited";
    public const string Joined = "Joined";
    public const string Removed = "Removed";
    public static readonly string[] All = [Invited, Joined, Removed];
}

public static class ReviewItemStatuses
{
    public const string Open = "Open";
    public const string InDiscussion = "InDiscussion";
    public const string Resolved = "Resolved";
    public const string Dismissed = "Dismissed";
    public static readonly string[] All = [Open, InDiscussion, Resolved, Dismissed];
    public static bool IsOpen(string status) => status is Open or InDiscussion;
}

public static class ReviewItemCategories
{
    public const string Observation = "Observation";
    public const string Question = "Question";
    public const string Concern = "Concern";
    public const string Measurement = "Measurement";
    public const string Finding = "Finding";
    public const string Comparison = "Comparison";
    public static readonly string[] All = [Observation, Question, Concern, Measurement, Finding, Comparison];
}

public static class ReviewActions
{
    public const string SessionCreated = "session-created";
    public const string ParticipantInvited = "participant-invited";
    public const string ParticipantJoined = "participant-joined";
    public const string ParticipantLeft = "participant-left";
    public const string ItemCreated = "item-created";
    public const string CommentAdded = "comment-added";
    public const string Assigned = "assigned";
    public const string StatusChanged = "status-changed";
    public const string SessionClosed = "session-closed";
    public const string SessionReopened = "session-reopened";
    public const string SessionArchived = "session-archived";
}

public sealed class ReviewSession
{
    public Guid SessionId { get; set; }
    public Guid OrgId { get; set; }
    public Guid CaseId { get; set; }
    public Guid? DesignId { get; set; }
    public Guid? DesignRevisionId { get; set; }
    public int? DesignRevisionNumber { get; set; }

    // Exact pinned source. Every participant reviews this immutable row.
    public Guid AssetId { get; set; }
    public int AssetVersion { get; set; }
    public string AssetSha256 { get; set; } = string.Empty;
    public string AssetFileName { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;
    public string Scope { get; set; } = string.Empty;
    public string Status { get; set; } = ReviewSessionStatuses.Open;

    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? ClosedAtUtc { get; set; }
    public Guid? ClosedByMembershipId { get; set; }
    public DateTimeOffset? ReopenedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class ReviewParticipant
{
    public Guid ParticipantId { get; set; }
    public Guid SessionId { get; set; }
    public Guid OrgId { get; set; }
    public Guid MembershipId { get; set; }
    public string Role { get; set; } = ReviewParticipantRoles.Reviewer;
    public string Status { get; set; } = ReviewParticipantStatuses.Invited;
    public Guid InvitedByMembershipId { get; set; }
    public DateTimeOffset InvitedAtUtc { get; set; }
    public DateTimeOffset? JoinedAtUtc { get; set; }
    public DateTimeOffset? RemovedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class ReviewItem
{
    public Guid ItemId { get; set; }
    public Guid SessionId { get; set; }
    public Guid OrgId { get; set; }
    public string Category { get; set; } = ReviewItemCategories.Observation;
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public string Status { get; set; } = ReviewItemStatuses.Open;
    public string? Tooth { get; set; }

    // Serialized ReviewAnchor. Null = session-level item without a point.
    public string? AnchorJson { get; set; }

    // Exact existing-record references (ADR-0008 Guid references, re-checked).
    public Guid? MeasurementId { get; set; }
    public Guid? MeshAnalysisId { get; set; }
    public Guid? MeshFindingId { get; set; }
    public Guid? ComparisonId { get; set; }

    public Guid CreatedByMembershipId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public DateTimeOffset? ResolvedAtUtc { get; set; }
    public Guid? ResolvedByMembershipId { get; set; }
    public string? ResolutionNote { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class ReviewComment
{
    public Guid CommentId { get; set; }
    public Guid SessionId { get; set; }
    public Guid ItemId { get; set; }
    public Guid OrgId { get; set; }
    public Guid AuthorMembershipId { get; set; }
    public string Body { get; set; } = string.Empty;
    public Guid? ParentCommentId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? EditedAtUtc { get; set; }
}

public sealed class ReviewAssignment
{
    public Guid AssignmentId { get; set; }
    public Guid SessionId { get; set; }
    public Guid ItemId { get; set; }
    public Guid OrgId { get; set; }
    public Guid AssignedToMembershipId { get; set; }
    public Guid AssignedByMembershipId { get; set; }
    public DateTimeOffset AssignedAtUtc { get; set; }
    public DateTimeOffset? EndedAtUtc { get; set; }
    public Guid? EndedByMembershipId { get; set; }
    public string? Note { get; set; }
}

public sealed class ReviewActivity
{
    public Guid ActivityId { get; set; }
    public Guid SessionId { get; set; }
    public Guid OrgId { get; set; }
    public Guid? ItemId { get; set; }
    public Guid ActorMembershipId { get; set; }
    public string Action { get; set; } = string.Empty;
    public string Detail { get; set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; set; }
}

/// <summary>Ephemeral-but-persisted authenticated presence connection. One row per
/// browser mount; multiple rows per user are correct. Online = LastSeen within the
/// documented window. No high-frequency business records are written.</summary>
public sealed class ReviewPresenceConnection
{
    public Guid ConnectionId { get; set; }
    public Guid SessionId { get; set; }
    public Guid OrgId { get; set; }
    public Guid MembershipId { get; set; }
    public DateTimeOffset ConnectedAtUtc { get; set; }
    public DateTimeOffset LastSeenAtUtc { get; set; }
}
