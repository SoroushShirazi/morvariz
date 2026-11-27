// Delivery log store port (Application-owned). The log is the terminal
// record of every delivery: recipient HASH (never the address), outcome,
// timestamps. It backs SMS/email throttling and the status API.

using DentalLab.Domain.Common;

namespace DentalLab.Application.Delivery;

public enum DeliveryOutcome
{
    Sent = 0,
    Expired = 1
}

public interface IDeliveryLogStore
{
    Task AddAsync(
        Guid messageId, Guid tenantId, DeliveryChannel channel, string templateKey,
        string recipientHash, int priority, DeliveryOutcome outcome,
        DateTimeOffset sentAtUtc, CancellationToken ct = default);

    /// <summary>Terminal outcomes for (channel, recipient) since the cutoff —
    /// the abuse/cost guard. Pass null recipientHash for the global rate.</summary>
    Task<int> CountOutcomesAsync(
        DeliveryChannel channel, string? recipientHash, DateTimeOffset sinceUtc,
        CancellationToken ct = default);

    Task<DeliveryStatusView?> FindByMessageIdAsync(Guid messageId, CancellationToken ct = default);
}
