// B68: notification store (thin EF; guards live in NotificationService).
// Reads use IgnoreQueryFilters + explicit (OrgId, RecipientUserId) pins (defense in depth,
// M04 convention). Recipient is always pinned — there is no unscoped inbox query.

using DentalLab.Application.Notifications.Ports;
using DentalLab.Domain.Notifications;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DentalLab.Infrastructure.Notifications;

public sealed class NotificationStore(OperationsDbContext db) : INotificationStore
{
    public Task<Notification?> GetAsync(Guid notificationId, CancellationToken ct = default) =>
        db.Notifications.IgnoreQueryFilters().FirstOrDefaultAsync(n => n.NotificationId == notificationId, ct);

    public Task<Notification?> FindByKeyAsync(Guid orgId, Guid recipientUserId, string dedupeKey, CancellationToken ct = default) =>
        db.Notifications.IgnoreQueryFilters()
            .FirstOrDefaultAsync(n => n.OrgId == orgId && n.RecipientUserId == recipientUserId && n.DedupeKey == dedupeKey, ct);

    public async Task<NotificationPage> ListAsync(NotificationQuery query, CancellationToken ct = default)
    {
        var q = db.Notifications.IgnoreQueryFilters()
            .Where(n => n.OrgId == query.OrgId && n.RecipientUserId == query.RecipientUserId);
        if (!string.IsNullOrEmpty(query.Category))
            q = q.Where(n => n.Category == query.Category);
        if (query.UnreadOnly.HasValue)
            q = query.UnreadOnly.Value ? q.Where(n => n.ReadAtUtc == null) : q.Where(n => n.ReadAtUtc != null);
        if (query.FromUtc.HasValue)
            q = q.Where(n => n.CreatedAtUtc >= query.FromUtc.Value);
        if (query.ToUtc.HasValue)
            q = q.Where(n => n.CreatedAtUtc <= query.ToUtc.Value);
        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(n => n.CreatedAtUtc)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToListAsync(ct);
        return new NotificationPage(items, total);
    }

    public Task<int> CountUnreadAsync(Guid orgId, Guid recipientUserId, CancellationToken ct = default) =>
        db.Notifications.IgnoreQueryFilters()
            .CountAsync(n => n.OrgId == orgId && n.RecipientUserId == recipientUserId && n.ReadAtUtc == null, ct);

    public Task AddAsync(Notification notification, CancellationToken ct = default)
    {
        db.Notifications.Add(notification);
        return Task.CompletedTask;
    }

    public async Task<int> MarkAllReadAsync(Guid orgId, Guid recipientUserId, DateTimeOffset readAtUtc, CancellationToken ct = default) =>
        await db.Notifications.IgnoreQueryFilters()
            .Where(n => n.OrgId == orgId && n.RecipientUserId == recipientUserId && n.ReadAtUtc == null)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.ReadAtUtc, readAtUtc), ct);

    public void DetachPendingInsert(Guid orgId, Guid recipientUserId, string dedupeKey)
    {
        foreach (var entry in db.ChangeTracker.Entries<Notification>()
            .Where(e => e.State == EntityState.Added
                && e.Entity.OrgId == orgId
                && e.Entity.RecipientUserId == recipientUserId
                && e.Entity.DedupeKey == dedupeKey).ToList())
            entry.State = EntityState.Detached;
    }

    // Feature 37/39: recipient/case-scoped event-type reads (tracking + collaboration).
    public Task<List<Notification>> ListForRecipientTypesAsync(
        Guid orgId, Guid recipientUserId, IReadOnlyList<string> eventTypes, int take, CancellationToken ct = default) =>
        db.Notifications.IgnoreQueryFilters().AsNoTracking()
            .Where(n => n.OrgId == orgId && n.RecipientUserId == recipientUserId && eventTypes.Contains(n.EventType))
            .OrderByDescending(n => n.CreatedAtUtc)
            .Take(Math.Clamp(take, 1, 100)).ToListAsync(ct);

    public Task<List<Notification>> ListForCaseTypesAsync(
        Guid orgId, Guid caseId, IReadOnlyList<string> eventTypes, int take, CancellationToken ct = default) =>
        db.Notifications.IgnoreQueryFilters().AsNoTracking()
            .Where(n => n.OrgId == orgId && n.CaseId == caseId && eventTypes.Contains(n.EventType))
            .OrderByDescending(n => n.CreatedAtUtc)
            .Take(Math.Clamp(take, 1, 100)).ToListAsync(ct);

    public Task<int> CountUnreadForRecipientTypesAsync(
        Guid orgId, Guid recipientUserId, IReadOnlyList<string> eventTypes, CancellationToken ct = default) =>
        db.Notifications.IgnoreQueryFilters()
            .CountAsync(n => n.OrgId == orgId && n.RecipientUserId == recipientUserId &&
                n.ReadAtUtc == null && eventTypes.Contains(n.EventType), ct);
}
