// Delivery status read model. Exposed through GET /api/v1/deliveries/{id} as a
// capability URL (unguessable MessageId): state machine + timestamps only,
// never the recipient address, the secret, or raw provider errors.

namespace DentalLab.Application.Delivery;

/// <summary>Public delivery states. Queued/Sending while the job row is alive;
/// Sent/Expired once the handler records the outcome; Failed once the job
/// dead-letters after exhausting retries.</summary>
public enum DeliveryState
{
    Unknown = 0,
    Queued = 1,
    Sending = 2,
    Sent = 3,
    Expired = 4,
    Failed = 5,
    /// <summary>Provider confirmed final delivery (receipt webhook).</summary>
    Delivered = 6,
    /// <summary>Bounce/complaint suppression; no provider send is attempted.</summary>
    Suppressed = 7,
    /// <summary>Operator cancelled before the provider call.</summary>
    Cancelled = 8
}

public sealed record DeliveryStatusView(
    Guid MessageId,
    DeliveryChannel Channel,
    string TemplateKey,
    DeliveryState State,
    int Attempts,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? SentAtUtc,
    DateTimeOffset? UpdatedAtUtc = null,
    DateTimeOffset? ExpiresAtUtc = null,
    string? FailureCode = null,
    string? Provider = null);

/// <summary>Status read port. Infrastructure merges the live job row with the
/// terminal delivery log (log wins once the handler records an outcome).</summary>
public interface IDeliveryStatusReader
{
    Task<DeliveryStatusView?> GetByMessageIdAsync(Guid messageId, CancellationToken ct = default);
}
