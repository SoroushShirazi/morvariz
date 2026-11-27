// First-class delivery lifecycle row (Infrastructure-owned, platform schema).
// One row per send intent, written in the SAME unit of work as the job row so
// a crash can never leave "business write committed, delivery state missing".
// Terminal receipt history lives in DeliveryReceipts; this row is the current
// state used by the capability status API and the operator console.

using DentalLab.Application.Delivery;

namespace DentalLab.Infrastructure.Persistence.Entities;

public sealed class DeliveryMessage
{
    public Guid MessageId { get; set; }
    public Guid TenantId { get; set; }
    public DeliveryChannel Channel { get; set; }
    public string TemplateKey { get; set; } = string.Empty;
    public string RecipientHash { get; set; } = string.Empty;
    public int Priority { get; set; }
    public DeliveryState State { get; set; }
    public int Attempts { get; set; }
    public string? Provider { get; set; }
    public string? ProviderMessageId { get; set; }
    public string? FailureCode { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public DateTimeOffset? ExpiresAtUtc { get; set; }
    public DateTimeOffset? SentAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
