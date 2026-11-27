// MP17: EF implementation of the collaborative review store.

using DentalLab.Application.Reviews.Ports;
using DentalLab.Domain.Reviews;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Reviews;

public sealed class ReviewStore(OperationsDbContext db) : IReviewStore
{
    public Task<ReviewSession?> GetSessionAsync(Guid orgId, Guid sessionId, CancellationToken ct = default) =>
        db.ReviewSessions.IgnoreQueryFilters()
            .FirstOrDefaultAsync(s => s.OrgId == orgId && s.SessionId == sessionId, ct);

    public Task<List<ReviewSession>> ListSessionsAsync(
        Guid orgId, Guid caseId, Guid? assetId, CancellationToken ct = default)
    {
        var query = db.ReviewSessions.IgnoreQueryFilters().AsNoTracking()
            .Where(s => s.OrgId == orgId && s.CaseId == caseId);
        if (assetId is Guid id) query = query.Where(s => s.AssetId == id);
        return query.OrderByDescending(s => s.CreatedAtUtc).Take(100).ToListAsync(ct);
    }

    public Task AddSessionAsync(ReviewSession session, CancellationToken ct = default)
    {
        db.ReviewSessions.Add(session);
        return Task.CompletedTask;
    }

    public Task<List<ReviewParticipant>> ListParticipantsAsync(
        Guid orgId, Guid sessionId, CancellationToken ct = default) =>
        db.ReviewParticipants.IgnoreQueryFilters().AsNoTracking()
            .Where(p => p.OrgId == orgId && p.SessionId == sessionId)
            .OrderBy(p => p.InvitedAtUtc).ToListAsync(ct);

    public Task<ReviewParticipant?> GetParticipantAsync(
        Guid orgId, Guid sessionId, Guid membershipId, CancellationToken ct = default) =>
        db.ReviewParticipants.IgnoreQueryFilters()
            .FirstOrDefaultAsync(p => p.OrgId == orgId && p.SessionId == sessionId && p.MembershipId == membershipId, ct);

    public Task AddParticipantAsync(ReviewParticipant participant, CancellationToken ct = default)
    {
        db.ReviewParticipants.Add(participant);
        return Task.CompletedTask;
    }

    public Task UpdateParticipantAsync(ReviewParticipant participant, CancellationToken ct = default)
    {
        db.ReviewParticipants.Update(participant);
        return Task.CompletedTask;
    }

    public Task<List<ReviewItem>> ListItemsAsync(
        Guid orgId, Guid sessionId, CancellationToken ct = default) =>
        db.ReviewItems.IgnoreQueryFilters().AsNoTracking()
            .Where(i => i.OrgId == orgId && i.SessionId == sessionId)
            .OrderByDescending(i => i.UpdatedAtUtc).Take(500).ToListAsync(ct);

    public Task<ReviewItem?> GetItemAsync(
        Guid orgId, Guid sessionId, Guid itemId, CancellationToken ct = default) =>
        db.ReviewItems.IgnoreQueryFilters()
            .FirstOrDefaultAsync(i => i.OrgId == orgId && i.SessionId == sessionId && i.ItemId == itemId, ct);

    public Task AddItemAsync(ReviewItem item, CancellationToken ct = default)
    {
        db.ReviewItems.Add(item);
        return Task.CompletedTask;
    }

    public Task UpdateItemAsync(ReviewItem item, CancellationToken ct = default)
    {
        db.ReviewItems.Update(item);
        return Task.CompletedTask;
    }

    public Task<List<ReviewComment>> ListCommentsAsync(
        Guid orgId, Guid sessionId, Guid itemId, CancellationToken ct = default) =>
        db.ReviewComments.IgnoreQueryFilters().AsNoTracking()
            .Where(c => c.OrgId == orgId && c.SessionId == sessionId && c.ItemId == itemId)
            .OrderBy(c => c.CreatedAtUtc).Take(500).ToListAsync(ct);

    public Task<int> CountCommentsAsync(
        Guid orgId, Guid sessionId, Guid itemId, CancellationToken ct = default) =>
        db.ReviewComments.IgnoreQueryFilters()
            .CountAsync(c => c.OrgId == orgId && c.SessionId == sessionId && c.ItemId == itemId, ct);

    public Task AddCommentAsync(ReviewComment comment, CancellationToken ct = default)
    {
        db.ReviewComments.Add(comment);
        return Task.CompletedTask;
    }

    public Task<List<ReviewAssignment>> ListAssignmentsAsync(
        Guid orgId, Guid sessionId, Guid itemId, CancellationToken ct = default) =>
        db.ReviewAssignments.IgnoreQueryFilters().AsNoTracking()
            .Where(a => a.OrgId == orgId && a.SessionId == sessionId && a.ItemId == itemId)
            .OrderByDescending(a => a.AssignedAtUtc).ToListAsync(ct);

    public Task<ReviewAssignment?> GetActiveAssignmentAsync(
        Guid orgId, Guid sessionId, Guid itemId, CancellationToken ct = default) =>
        db.ReviewAssignments.IgnoreQueryFilters()
            .Where(a => a.OrgId == orgId && a.SessionId == sessionId && a.ItemId == itemId && a.EndedAtUtc == null)
            .OrderByDescending(a => a.AssignedAtUtc)
            .FirstOrDefaultAsync(ct);

    public Task AddAssignmentAsync(ReviewAssignment assignment, CancellationToken ct = default)
    {
        db.ReviewAssignments.Add(assignment);
        return Task.CompletedTask;
    }

    public Task UpdateAssignmentAsync(ReviewAssignment assignment, CancellationToken ct = default)
    {
        db.ReviewAssignments.Update(assignment);
        return Task.CompletedTask;
    }

    public Task<List<ReviewActivity>> ListActivityAsync(
        Guid orgId, Guid sessionId, int cap, CancellationToken ct = default) =>
        db.ReviewActivity.IgnoreQueryFilters().AsNoTracking()
            .Where(a => a.OrgId == orgId && a.SessionId == sessionId)
            .OrderByDescending(a => a.CreatedAtUtc).Take(Math.Clamp(cap, 1, 500)).ToListAsync(ct);

    public Task AddActivityAsync(ReviewActivity activity, CancellationToken ct = default)
    {
        db.ReviewActivity.Add(activity);
        return Task.CompletedTask;
    }

    public Task<List<ReviewPresenceConnection>> ListPresenceAsync(
        Guid orgId, Guid sessionId, CancellationToken ct = default) =>
        db.ReviewPresence.IgnoreQueryFilters().AsNoTracking()
            .Where(p => p.OrgId == orgId && p.SessionId == sessionId)
            .ToListAsync(ct);

    public Task<ReviewPresenceConnection?> GetPresenceAsync(
        Guid orgId, Guid sessionId, Guid connectionId, CancellationToken ct = default) =>
        db.ReviewPresence.IgnoreQueryFilters()
            .FirstOrDefaultAsync(p => p.OrgId == orgId && p.SessionId == sessionId && p.ConnectionId == connectionId, ct);

    public Task AddPresenceAsync(ReviewPresenceConnection presence, CancellationToken ct = default)
    {
        db.ReviewPresence.Add(presence);
        return Task.CompletedTask;
    }

    public Task UpdatePresenceAsync(ReviewPresenceConnection presence, CancellationToken ct = default)
    {
        db.ReviewPresence.Update(presence);
        return Task.CompletedTask;
    }

    public Task DeletePresenceAsync(
        Guid orgId, Guid sessionId, Guid connectionId, CancellationToken ct = default) =>
        db.ReviewPresence.IgnoreQueryFilters()
            .Where(p => p.OrgId == orgId && p.SessionId == sessionId && p.ConnectionId == connectionId)
            .ExecuteDeleteAsync(ct);

    public Task<int> PrunePresenceAsync(
        Guid orgId, Guid sessionId, DateTimeOffset staleBefore, CancellationToken ct = default) =>
        db.ReviewPresence.IgnoreQueryFilters()
            .Where(p => p.OrgId == orgId && p.SessionId == sessionId && p.LastSeenAtUtc < staleBefore)
            .ExecuteDeleteAsync(ct);
}
