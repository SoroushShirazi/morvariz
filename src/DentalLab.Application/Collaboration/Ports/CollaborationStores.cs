// Module 02: persistence port for the Case Collaboration Center.
// Implementations live in Infrastructure; every query is OrgId-scoped and the
// collaboration service applies authorization before calling reads.

using DentalLab.Domain.Collaboration;
using DentalLab.Domain.Identity;

namespace DentalLab.Application.Collaboration.Ports;

public sealed record CollabConversationListQuery(
    Guid OrgId,
    Guid CaseId,
    IReadOnlyList<string> AllowedVisibilities,
    bool IsLabSide,
    bool CanClinicVisible,
    Guid CurrentMembershipId,
    string? Search,
    string? Category,
    bool IncludeArchived,
    bool OnlyArchived,
    int Page,
    int PageSize);

public sealed record CollabConversationListResult(IReadOnlyList<CaseConversation> Items, int Total);

public sealed record CollabMessageQueryResult(
    IReadOnlyList<CaseMessage> Items, bool HasMoreOlder, bool HasMoreNewer, long MaxSequence);

public sealed record CollabMessageSearchQuery(
    Guid OrgId,
    Guid CaseId,
    IReadOnlyList<string> AllowedVisibilities,
    bool IsLabSide,
    bool CanInternal,
    Guid CurrentMembershipId,
    string? Search,
    string? Category,
    DateTimeOffset? FromUtc,
    DateTimeOffset? ToUtc,
    bool? HasAttachment,
    int Page,
    int PageSize);

public sealed record CollabMessageSearchResult(IReadOnlyList<CaseMessage> Items, int Total);

public sealed record CollabMemberIdentity(
    Guid MembershipId,
    Guid UserId,
    string DisplayName,
    bool IsPortal,
    Guid? ClinicId,
    MembershipStatus Status,
    int TokenVersion);

public interface ICollaborationStore
{
    // ---- conversations ----
    Task<CaseConversation?> GetConversationAsync(Guid orgId, Guid conversationId, CancellationToken ct = default);
    Task AddConversationAsync(CaseConversation conversation, CancellationToken ct = default);
    /// <summary>Atomically bumps activity timestamps without optimistic
    /// concurrency on the Conversations row, so simultaneous messages from
    /// different users all persist instead of racing on RowVersion.</summary>
    Task TouchConversationAsync(
        Guid orgId, Guid conversationId, DateTimeOffset atUtc, CancellationToken ct = default);
    Task<CollabConversationListResult> ListConversationsAsync(
        CollabConversationListQuery query, CancellationToken ct = default);
    Task<Dictionary<Guid, CaseMessage>> GetLastMessagesAsync(
        Guid orgId, IReadOnlyList<Guid> conversationIds, CancellationToken ct = default);
    Task<Dictionary<Guid, int>> CountMessagesAsync(
        Guid orgId, IReadOnlyList<Guid> conversationIds, CancellationToken ct = default);
    Task<Dictionary<Guid, int>> CountUnreadAsync(
        Guid orgId, IReadOnlyList<Guid> conversationIds, Guid membershipId, CancellationToken ct = default);
    Task<Dictionary<Guid, int>> CountActiveParticipantsAsync(
        Guid orgId, IReadOnlyList<Guid> conversationIds, CancellationToken ct = default);
    Task<CollabMessageSearchResult> SearchMessagesAsync(
        CollabMessageSearchQuery query, CancellationToken ct = default);

    // ---- participants ----
    Task<CaseConversationParticipant?> GetParticipantAsync(
        Guid orgId, Guid conversationId, Guid membershipId, CancellationToken ct = default);
    Task<List<CaseConversationParticipant>> ListParticipantsAsync(
        Guid orgId, Guid conversationId, CancellationToken ct = default);
    Task<List<CaseConversationParticipant>> ListParticipantsForConversationsAsync(
        Guid orgId, IReadOnlyList<Guid> conversationIds, CancellationToken ct = default);
    Task AddParticipantAsync(CaseConversationParticipant participant, CancellationToken ct = default);
    /// <summary>Idempotent participant ensure (race-safe on SQL Server): inserts
    /// only when absent so simultaneous first messages from the same membership
    /// do not collide on the composite primary key.</summary>
    Task EnsureParticipantAsync(
        Guid orgId, Guid conversationId, Guid membershipId, Guid userId, string side,
        DateTimeOffset now, CancellationToken ct = default);

    // ---- messages ----
    Task<long> NextMessageSequenceAsync(CancellationToken ct = default);
    Task<CaseMessage?> GetMessageAsync(Guid orgId, Guid messageId, CancellationToken ct = default);
    Task<CaseMessage?> FindByClientMessageIdAsync(
        Guid orgId, Guid conversationId, Guid authorMembershipId, string clientMessageId,
        CancellationToken ct = default);
    Task<CollabMessageQueryResult> ListMessagesAsync(
        Guid orgId, Guid conversationId, long? afterSequence, long? beforeSequence, int take,
        CancellationToken ct = default);
    Task<List<CaseMessage>> GetMessagesAsync(
        Guid orgId, IReadOnlyList<Guid> messageIds, CancellationToken ct = default);
    Task<long> GetMaxSequenceAsync(Guid orgId, Guid conversationId, CancellationToken ct = default);
    Task AddMessageAsync(CaseMessage message, CancellationToken ct = default);

    // ---- revisions ----
    Task<int> GetMaxRevisionNumberAsync(Guid orgId, Guid messageId, CancellationToken ct = default);
    Task AddRevisionAsync(CaseMessageRevision revision, CancellationToken ct = default);
    Task<List<CaseMessageRevision>> ListRevisionsAsync(
        Guid orgId, Guid messageId, CancellationToken ct = default);

    // ---- attachments ----
    Task AddAttachmentsAsync(IReadOnlyList<CaseMessageAttachment> attachments, CancellationToken ct = default);
    Task<List<CaseMessageAttachment>> ListAttachmentsAsync(
        Guid orgId, IReadOnlyList<Guid> messageIds, CancellationToken ct = default);
    Task<CaseMessageAttachment?> GetAttachmentAsync(
        Guid orgId, Guid attachmentId, CancellationToken ct = default);
    Task RemoveAttachmentAsync(CaseMessageAttachment attachment, CancellationToken ct = default);

    // ---- mentions ----
    Task AddMentionsAsync(IReadOnlyList<CaseMessageMention> mentions, CancellationToken ct = default);
    Task<List<CaseMessageMention>> ListMentionsAsync(
        Guid orgId, IReadOnlyList<Guid> messageIds, CancellationToken ct = default);

    // ---- identities / eligible rosters (no emails or private profile data) ----
    Task<Dictionary<Guid, CollabMemberIdentity>> GetMembershipIdentitiesAsync(
        Guid orgId, IReadOnlyList<Guid> membershipIds, CancellationToken ct = default);
    Task<List<CollabMemberIdentity>> ListEligibleLabMembersAsync(
        Guid orgId, IReadOnlyList<string> requiredPermissions, CancellationToken ct = default);
    Task<List<CollabMemberIdentity>> ListClinicPortalMembersAsync(
        Guid orgId, Guid clinicId, CancellationToken ct = default);
}
