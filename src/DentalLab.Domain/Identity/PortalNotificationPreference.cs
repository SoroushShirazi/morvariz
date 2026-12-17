// Feature 01: per-membership in-app notification preferences for clinic portal
// members. Preferences are an optional row: missing row = all enabled.

namespace DentalLab.Domain.Identity;

public sealed class PortalNotificationPreference
{
    public Guid MembershipId { get; set; }
    public Guid OrgId { get; set; }
    public bool CaseUpdates { get; set; } = true;
    public bool Collaboration { get; set; } = true;
    public bool Delivery { get; set; } = true;
    public bool Billing { get; set; } = true;
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
