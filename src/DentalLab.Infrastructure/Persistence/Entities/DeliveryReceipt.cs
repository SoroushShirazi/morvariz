// Append-only provider receipt (Infrastructure-owned, platform schema).
// Secrets and raw addresses never land here: the message row already carries
// only a recipient hash. The unique (Provider, ProviderEventId) key makes
// webhook redelivery idempotent.

namespace DentalLab.Infrastructure.Persistence.Entities;

public sealed class DeliveryReceipt
{
    public Guid Id { get; set; }
    public Guid MessageId { get; set; }
    public Guid TenantId { get; set; }
    public string Provider { get; set; } = string.Empty;
    public string ProviderEventId { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string? ReasonCode { get; set; }
    public DateTimeOffset OccurredAtUtc { get; set; }
    public DateTimeOffset ReceivedAtUtc { get; set; }
}
