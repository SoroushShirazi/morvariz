// Delivery log row (Infrastructure-owned, platform schema). Terminal record
// only: written by the delivery handler once per outcome. No addresses, no
// secrets — RecipientHash is SHA-256 over "channel:normalized-recipient".

using DentalLab.Domain.Common;

namespace DentalLab.Infrastructure.Persistence.Entities;

public sealed class DeliveryLog
{
    public Guid MessageId { get; set; }
    public Guid TenantId { get; set; }
    public string Channel { get; set; } = string.Empty;
    public string TemplateKey { get; set; } = string.Empty;
    public string RecipientHash { get; set; } = string.Empty;
    public int Priority { get; set; }
    public string Outcome { get; set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset SentAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
