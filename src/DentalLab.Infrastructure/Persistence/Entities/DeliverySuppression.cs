// Recipient suppression list (Infrastructure-owned, platform schema).
// A bounce/complaint suppresses the channel+recipient hash globally so one
// tenant's bad address cannot keep damaging the shared sending reputation.
// Only a hash is stored; support can remove a false positive via the platform
// operator API (audited).

using DentalLab.Application.Delivery;

namespace DentalLab.Infrastructure.Persistence.Entities;

public sealed class DeliverySuppression
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public DeliveryChannel Channel { get; set; }
    public string RecipientHash { get; set; } = string.Empty;
    public string ReasonCode { get; set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; set; }
    /// <summary>Null = permanent (complaint/bounce). A future temporary
    /// suppression can carry an expiry without a schema change.</summary>
    public DateTimeOffset? ExpiresAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
