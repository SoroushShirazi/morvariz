// M03 foundation: transactional outbox writer port (ADR-0010, owner approval A7).
// Writers enqueue in the SAME transaction as the business change; the relay publishes afterwards.

using DentalLab.Application.Events;
using DentalLab.Domain.Common;

namespace DentalLab.Application.Outbox;

public interface IOutboxWriter
{
    /// <summary>
    /// Serializes the event itself as the payload (full envelope round-trip: ids survive redelivery)
    /// and enqueues it idempotently by EventId. Event types MUST stay System.Text.Json friendly
    /// (single public constructor); non-conforming payloads dead-letter visibly instead of half-applying.
    /// </summary>
    Task<Result<Guid>> EnqueueAsync(IIntegrationEvent @event, CancellationToken cancellationToken = default);
}
