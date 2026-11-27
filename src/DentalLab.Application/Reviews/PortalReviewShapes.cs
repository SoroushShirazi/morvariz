// Feature 38/39: portal review shapes (recovered from pre-revert assembly).

namespace DentalLab.Application.Reviews;

public sealed record PortalReviewSessionSummary(
    Guid SessionId, Guid CaseId, string CaseNumber, Guid AssetId, int AssetVersion,
    string AssetFileName, string Title, string Status, int OpenItemCount,
    int ResolvedItemCount, int ParticipantCount, string MyRole, string MyStatus,
    DateTimeOffset? LastActivityAtUtc, Guid CreatedByMembershipId,
    DateTimeOffset CreatedAtUtc, DateTimeOffset? ClosedAtUtc);

public sealed record PortalReviewSessionDetails(
    Guid SessionId, Guid CaseId, string CaseNumber, Guid AssetId, int AssetVersion,
    string AssetFileName, string Title, string Scope, string Status, string MyRole,
    string MyStatus, DateTimeOffset CreatedAtUtc, DateTimeOffset? ClosedAtUtc,
    IReadOnlyList<PortalReviewParticipantView> Participants,
    IReadOnlyList<PortalReviewItemSummary> Items,
    IReadOnlyList<PortalReviewActivityView> Activity, ReviewVersionRef? NewerVersion);

public sealed record PortalReviewItemDetails(
    PortalReviewItemSummary Item, IReadOnlyList<PortalReviewCommentView> Comments,
    IReadOnlyList<PortalReviewAssignmentView> Assignments,
    IReadOnlyList<ReviewEvidenceView> Evidence);

public sealed record PortalReviewItemSummary(
    Guid ItemId, string Category, string Title, string Body, string Status, string? Tooth,
    ReviewAnchorView? Anchor, bool HasAssignee, bool IsAssignedToMe, string? AssigneeSide,
    int CommentCount, bool IsMine, DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc,
    DateTimeOffset? ResolvedAtUtc, string? ResolutionNote);

public sealed record PortalReviewCommentView(
    Guid CommentId, Guid ItemId, bool IsMine, string Side, string Body,
    Guid? ParentCommentId, DateTimeOffset CreatedAtUtc, DateTimeOffset? EditedAtUtc);

public sealed record PortalReviewAssignmentView(
    Guid AssignmentId, bool IsMine, string Side, DateTimeOffset AssignedAtUtc,
    DateTimeOffset? EndedAtUtc, string? Note);

public sealed record PortalReviewActivityView(
    Guid ActivityId, Guid? ItemId, bool IsMine, string Side, string Action, DateTimeOffset CreatedAtUtc);
