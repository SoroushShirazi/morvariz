// Module 02: explicit API response/request projections for the Case
// Collaboration Center. Domain entities never leave the application boundary.

namespace DentalLab.Application.Collaboration;

public sealed record CollabConversationSummary(
    Guid ConversationId,
    Guid CaseId,
    string Title,
    string Category,
    string Visibility,
    string Status,
    string CreatedBySide,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    DateTimeOffset? LastMessageAtUtc,
    string? LastMessagePreview,
    string? LastMessageAuthorSide,
    bool LastMessageIsMine,
    int MessageCount,
    int UnreadCount,
    int ParticipantCount,
    bool IsMuted);

public sealed record CollabConversationPage(
    IReadOnlyList<CollabConversationSummary> Items, int Total, int Page, int PageSize);

public sealed record CollabParticipantView(
    string Side,
    string Role,
    bool IsMine,
    string? DisplayName,
    DateTimeOffset JoinedAtUtc,
    bool Muted);

public sealed record CollabConversationDetails(
    Guid ConversationId,
    Guid CaseId,
    string Title,
    string Category,
    string Visibility,
    string Status,
    string CreatedBySide,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    DateTimeOffset? ArchivedAtUtc,
    bool IsMuted,
    long LastReadSequence,
    long MaxSequence,
    int UnreadCount,
    IReadOnlyList<CollabParticipantView> Participants,
    bool CanWrite,
    bool CanArchive,
    bool CanManageParticipants);

public sealed record CollabAttachmentView(
    Guid AttachmentId,
    Guid AssetId,
    string FileName,
    string ContentType,
    long SizeBytes,
    int Version,
    bool Available,
    string? UnavailableReason,
    bool CanRemove);

public sealed record CollabMentionView(
    Guid MembershipId,
    string Side,
    string? DisplayName,
    bool IsMe,
    bool HasMembershipReference);

public sealed record CollabMessageView(
    Guid MessageId,
    Guid ConversationId,
    long Sequence,
    string Body,
    string ContentType,
    string Visibility,
    string Status,
    Guid? ParentMessageId,
    string? ParentAuthorSide,
    string? ParentPreview,
    string AuthorSide,
    string? AuthorDisplayName,
    bool IsMine,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? EditedAtUtc,
    bool IsEdited,
    bool CanEdit,
    bool CanWithdraw,
    IReadOnlyList<CollabAttachmentView> Attachments,
    IReadOnlyList<CollabMentionView> Mentions,
    bool MentionedMe);

public sealed record CollabMessagePage(
    IReadOnlyList<CollabMessageView> Items,
    bool HasMoreOlder,
    bool HasMoreNewer,
    long MaxSequence);

public sealed record CollabRevisionView(
    Guid RevisionId,
    int RevisionNumber,
    string PreviousBody,
    string EditorSide,
    string? EditorDisplayName,
    DateTimeOffset EditedAtUtc);

public sealed record CollabMentionCandidate(
    Guid MembershipId,
    string Side,
    string DisplayName,
    string? Role);

public sealed record CollabEligibleParticipant(
    Guid MembershipId,
    string Side,
    string DisplayName);

public sealed record CollabSearchItem(
    Guid MessageId,
    Guid ConversationId,
    string ConversationTitle,
    string ConversationVisibility,
    string ConversationCategory,
    long Sequence,
    string AuthorSide,
    bool IsMine,
    string Preview,
    bool IsWithdrawn,
    bool HasAttachments,
    DateTimeOffset CreatedAtUtc);

public sealed record CollabSearchPage(
    IReadOnlyList<CollabSearchItem> Items, int Total, int Page, int PageSize);

public sealed record CollabCreateConversationInput(
    string Title,
    string Category,
    string Visibility,
    IReadOnlyList<Guid>? ParticipantMembershipIds = null);

public sealed record CollabSendMessageInput(
    string Body,
    Guid? ParentMessageId = null,
    string? ClientMessageId = null,
    IReadOnlyList<Guid>? AttachmentAssetIds = null,
    IReadOnlyList<Guid>? MentionMembershipIds = null);

public sealed record CollabConversationFilter(
    string? Search = null,
    string? Category = null,
    string? Visibility = null,
    bool IncludeArchived = false,
    bool OnlyArchived = false,
    int Page = 1,
    int PageSize = 25);
