// MP17: persistence port for version-pinned collaborative review.

using DentalLab.Domain.Reviews;

namespace DentalLab.Application.Reviews.Ports;

public interface IReviewStore
{
    Task<ReviewSession?> GetSessionAsync(Guid orgId, Guid sessionId, CancellationToken ct = default);
    Task<List<ReviewSession>> ListSessionsAsync(
        Guid orgId, Guid caseId, Guid? assetId, CancellationToken ct = default);
    Task AddSessionAsync(ReviewSession session, CancellationToken ct = default);

    Task<List<ReviewParticipant>> ListParticipantsAsync(Guid orgId, Guid sessionId, CancellationToken ct = default);
    Task<ReviewParticipant?> GetParticipantAsync(
        Guid orgId, Guid sessionId, Guid membershipId, CancellationToken ct = default);
    Task AddParticipantAsync(ReviewParticipant participant, CancellationToken ct = default);
    Task UpdateParticipantAsync(ReviewParticipant participant, CancellationToken ct = default);

    Task<List<ReviewItem>> ListItemsAsync(Guid orgId, Guid sessionId, CancellationToken ct = default);
    Task<ReviewItem?> GetItemAsync(Guid orgId, Guid sessionId, Guid itemId, CancellationToken ct = default);
    Task AddItemAsync(ReviewItem item, CancellationToken ct = default);
    Task UpdateItemAsync(ReviewItem item, CancellationToken ct = default);

    Task<List<ReviewComment>> ListCommentsAsync(
        Guid orgId, Guid sessionId, Guid itemId, CancellationToken ct = default);
    Task<int> CountCommentsAsync(Guid orgId, Guid sessionId, Guid itemId, CancellationToken ct = default);
    Task AddCommentAsync(ReviewComment comment, CancellationToken ct = default);

    Task<List<ReviewAssignment>> ListAssignmentsAsync(
        Guid orgId, Guid sessionId, Guid itemId, CancellationToken ct = default);
    Task<ReviewAssignment?> GetActiveAssignmentAsync(
        Guid orgId, Guid sessionId, Guid itemId, CancellationToken ct = default);
    Task AddAssignmentAsync(ReviewAssignment assignment, CancellationToken ct = default);
    Task UpdateAssignmentAsync(ReviewAssignment assignment, CancellationToken ct = default);

    Task<List<ReviewActivity>> ListActivityAsync(
        Guid orgId, Guid sessionId, int cap, CancellationToken ct = default);
    Task AddActivityAsync(ReviewActivity activity, CancellationToken ct = default);

    Task<List<ReviewPresenceConnection>> ListPresenceAsync(
        Guid orgId, Guid sessionId, CancellationToken ct = default);
    Task<ReviewPresenceConnection?> GetPresenceAsync(
        Guid orgId, Guid sessionId, Guid connectionId, CancellationToken ct = default);
    Task AddPresenceAsync(ReviewPresenceConnection presence, CancellationToken ct = default);
    Task UpdatePresenceAsync(ReviewPresenceConnection presence, CancellationToken ct = default);
    Task DeletePresenceAsync(Guid orgId, Guid sessionId, Guid connectionId, CancellationToken ct = default);
    Task<int> PrunePresenceAsync(
        Guid orgId, Guid sessionId, DateTimeOffset staleBefore, CancellationToken ct = default);
}
