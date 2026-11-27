// Capability read-model contract: the endpoint answer comes from the delivery
// gate, never from raw configuration. Reason values are the stable client API.

using DentalLab.Application.Delivery;

namespace DentalLab.UnitTests;

public sealed class DeliveryCapabilityPolicyTests
{
    [Fact]
    public void Available_gate_reports_no_reason()
    {
        var view = DeliveryCapabilityPolicy.Read(new Gate(true, "smtp"));

        Assert.True(view.Email.Available);
        Assert.Null(view.Email.Reason);
    }

    [Fact]
    public void Missing_provider_reports_not_configured()
    {
        var view = DeliveryCapabilityPolicy.Read(new Gate(false, "file"));

        Assert.False(view.Email.Available);
        Assert.Equal(DeliveryCapabilityPolicy.NotConfigured, view.Email.Reason);
    }

    [Fact]
    public void Selected_but_incomplete_smtp_reports_provider_error()
    {
        var view = DeliveryCapabilityPolicy.Read(new Gate(false, "smtp"));

        Assert.False(view.Email.Available);
        Assert.Equal(DeliveryCapabilityPolicy.ProviderError, view.Email.Reason);
    }

    private sealed class Gate(bool canDeliver, string provider) : IDeliveryGate
    {
        public bool CanDeliver(DeliveryChannel channel, out string? reason)
        {
            reason = canDeliver ? null : channel.ToString().ToLowerInvariant();
            return canDeliver;
        }

        public string ProviderFor(DeliveryChannel channel) => provider;
    }
}
