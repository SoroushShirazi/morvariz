// Application port (module-local contract lives under a Ports namespace).

using DentalLab.Domain.Common;

namespace DentalLab.Application.Delivery.Ports;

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
