// Feature 01: clinic portal notification preference mapping (pure rules).

using DentalLab.Application.Identity;
using DentalLab.Application.Notifications;

namespace DentalLab.UnitTests;

public sealed class PortalNotificationPreferencesTests
{
    [Fact]
    public void Default_preferences_allow_every_category()
    {
        var all = PortalNotificationPreferences.Default;
        Assert.True(all.Allows("case", NotificationEvents.CaseAssigned));
        Assert.True(all.Allows("billing", NotificationEvents.BillingUpdate));
        Assert.True(all.Allows("support", NotificationEvents.TicketResponded));
        Assert.True(all.Allows("case", NotificationEvents.TrackingUpdate));
        Assert.True(all.Allows("design", NotificationEvents.CollaborationApprovalDecided));
    }

    [Fact]
    public void Each_toggle_controls_its_own_category()
    {
        var onlyCases = new PortalNotificationPreferences(true, false, false, false);
        Assert.True(onlyCases.Allows("case", NotificationEvents.CaseAssigned));
        Assert.True(onlyCases.Allows("production", NotificationEvents.TaskAssigned));
        Assert.False(onlyCases.Allows("billing", NotificationEvents.BillingUpdate));
        Assert.False(onlyCases.Allows("support", NotificationEvents.TicketAssigned));
        Assert.False(onlyCases.Allows("case", NotificationEvents.TrackingUpdate));

        var onlyBilling = new PortalNotificationPreferences(false, false, false, true);
        Assert.True(onlyBilling.Allows("billing", NotificationEvents.BillingUpdate));
        Assert.False(onlyBilling.Allows("case", NotificationEvents.CaseAssigned));

        var onlyDelivery = new PortalNotificationPreferences(false, false, true, false);
        Assert.True(onlyDelivery.Allows("case", NotificationEvents.TrackingDelay));
        Assert.True(onlyDelivery.Allows("case", NotificationEvents.TrackingCustomerComment));
        Assert.False(onlyDelivery.Allows("case", NotificationEvents.CaseAssigned));

        var onlyCollaboration = new PortalNotificationPreferences(false, true, false, false);
        Assert.True(onlyCollaboration.Allows("design", NotificationEvents.ReviewCommentAdded));
        Assert.True(onlyCollaboration.Allows("support", NotificationEvents.TicketWaiting));
        Assert.False(onlyCollaboration.Allows("case", NotificationEvents.TrackingReply));
    }

    [Fact]
    public void Tracking_events_map_to_delivery_even_under_generic_case_category()
    {
        var deliveryOff = new PortalNotificationPreferences(true, true, false, true);
        Assert.False(deliveryOff.Allows("case", NotificationEvents.TrackingUpdate));
        Assert.False(deliveryOff.Allows("case", NotificationEvents.TrackingReply));
        Assert.True(deliveryOff.Allows("case", NotificationEvents.CaseAssigned));
    }
}
