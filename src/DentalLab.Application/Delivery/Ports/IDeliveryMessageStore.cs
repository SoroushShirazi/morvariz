// Application port (module-local contract lives under a Ports namespace).

using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DentalLab.Application.Audit;
using DentalLab.Application.Identity;
using DentalLab.Application.Saas;
using DentalLab.Domain.Common;

namespace DentalLab.Application.Delivery.Ports;

/// <summary>State mutation port. Implementations write in the caller's unit of
/// work where noted; every method is idempotent for a terminal state so a
/// replayed job or webhook cannot regress a message.</summary>
public interface IDeliveryMessageStore
{
    /// <summary>Stages the row without SaveChanges; the caller commits it with
    /// the job/business write (transactional outbox guarantee).</summary>
    Task AddAsync(
        DeliveryRequest request, Guid tenantId, DeliveryState initialState,
        CancellationToken ct = default);

    Task MarkSendingAsync(Guid messageId, CancellationToken ct = default);
    Task MarkSentAsync(
        Guid messageId, string provider, string? providerMessageId,
        CancellationToken ct = default);
    Task MarkExpiredAsync(Guid messageId, CancellationToken ct = default);
    Task MarkRetryAsync(Guid messageId, string failureCode, CancellationToken ct = default);
    Task MarkFailedAsync(Guid messageId, string failureCode, CancellationToken ct = default);
    Task MarkDeliveredAsync(
        Guid messageId, string provider, string? providerMessageId,
        DateTimeOffset occurredAtUtc, CancellationToken ct = default);
    Task MarkSuppressedAsync(Guid messageId, string reasonCode, CancellationToken ct = default);
    Task<DeliveryMessageSnapshot?> GetAsync(Guid messageId, CancellationToken ct = default);
    Task<DeliveryMessageSnapshot?> FindByProviderMessageIdAsync(
        string provider, string providerMessageId, CancellationToken ct = default);
}
