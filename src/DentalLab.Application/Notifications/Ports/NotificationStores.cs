// B68: notification store seam (Application owns it, Infrastructure implements it).

using DentalLab.Domain.Notifications;

namespace DentalLab.Application.Notifications.Ports;

public sealed record NotificationQuery(
    Guid OrgId,
    Guid RecipientUserId,
    string? Category,
    bool? UnreadOnly,
    DateTimeOffset? FromUtc,
    DateTimeOffset? ToUtc,
    int Page,
    int PageSize);

public sealed record NotificationPage(IReadOnlyList<Notification> Items, int Total);

public interface INotificationStore
{
    Task<Notification?> GetAsync(Guid notificationId, CancellationToken ct = default);
    Task<Notification?> FindByKeyAsync(Guid orgId, Guid recipientUserId, string dedupeKey, CancellationToken ct = default);
    Task<NotificationPage> ListAsync(NotificationQuery query, CancellationToken ct = default);
    Task<int> CountUnreadAsync(Guid orgId, Guid recipientUserId, CancellationToken ct = default);
    Task AddAsync(Notification notification, CancellationToken ct = default);
    Task<int> MarkAllReadAsync(Guid orgId, Guid recipientUserId, DateTimeOffset readAtUtc, CancellationToken ct = default);
    void DetachPendingInsert(Guid orgId, Guid recipientUserId, string dedupeKey);
    // Feature 37/39: recipient/case-scoped event-type reads for tracking + collaboration.
    Task<List<Notification>> ListForRecipientTypesAsync(
        Guid orgId, Guid recipientUserId, IReadOnlyList<string> eventTypes, int take, CancellationToken ct = default);
    Task<int> CountUnreadForRecipientTypesAsync(
        Guid orgId, Guid recipientUserId, IReadOnlyList<string> eventTypes, CancellationToken ct = default);
    Task<List<Notification>> ListForCaseTypesAsync(
        Guid orgId, Guid caseId, IReadOnlyList<string> eventTypes, int take, CancellationToken ct = default);
}
