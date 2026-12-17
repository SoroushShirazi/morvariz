// Feature 01: clinic portal notification preference rules. Shared by the
// portal preference service and the in-app delivery dispatcher so the stored
// preference is actually honored for outbox-delivered notifications.

using DentalLab.Application.Notifications;

namespace DentalLab.Application.Identity;

public sealed record PortalNotificationPreferences(
    bool CaseUpdates, bool Collaboration, bool Delivery, bool Billing)
{
    public static readonly PortalNotificationPreferences Default = new(true, true, true, true);

    public bool Allows(string? category, string eventType)
    {
        if (NotificationEvents.Tracking.Contains(eventType)) return Delivery;
        if (NotificationEvents.Collaboration.Contains(eventType)) return Collaboration;
        return category switch
        {
            "billing" => Billing,
            "support" => Collaboration,
            "design" => Collaboration,
            _ => CaseUpdates,
        };
    }
}
