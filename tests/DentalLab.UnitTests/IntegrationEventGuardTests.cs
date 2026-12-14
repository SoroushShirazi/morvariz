// M03: event-envelope guard — malformed envelopes never reach the outbox (ADR-0010).

using DentalLab.Application.Audit;
using DentalLab.Application.Events;

namespace DentalLab.UnitTests;

public sealed class IntegrationEventGuardTests
{
    private sealed record TestEvent(
        Guid EventId, string EventName, int EventVersion, Guid TenantId, Guid CorrelationId,
        DateTimeOffset OccurredAtUtc) : IIntegrationEvent;

    private static TestEvent Valid() => new(
        Guid.NewGuid(), "test.ping", 1, Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow);

    [Fact]
    public void Valid_envelope_passes()
    {
        var result = IntegrationEventGuard.Validate(Valid());
        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void Null_event_fails()
    {
        var result = IntegrationEventGuard.Validate(null!);
        Assert.True(result.IsFailure);
        Assert.Equal("validation", result.Error?.Code);
    }

    [Theory]
    [InlineData("00000000-0000-0000-0000-000000000000", "test.ping")]
    public void Empty_event_id_fails(string eventId, string name)
    {
        var valid = Valid();
        var broken = valid with { EventId = Guid.Parse(eventId), EventName = name };
        var result = IntegrationEventGuard.Validate(broken);
        Assert.True(result.IsFailure);
        Assert.Equal("validation", result.Error?.Code);
    }

    [Fact]
    public void Missing_name_or_tenant_or_correlation_fails()
    {
        var valid = Valid();
        Assert.True(IntegrationEventGuard.Validate(valid with { EventName = " " }).IsFailure);
        Assert.True(IntegrationEventGuard.Validate(valid with { TenantId = Guid.Empty }).IsFailure);
        Assert.True(IntegrationEventGuard.Validate(valid with { CorrelationId = Guid.Empty }).IsFailure);
    }

    [Fact]
    public void Tenantless_audit_events_are_accepted_but_business_events_are_not()
    {
        var audit = AuditRecorded.Create(Guid.Empty, "user", "u1", "auth.login",
            "user", "u1", "failure");
        Assert.True(IntegrationEventGuard.Validate(audit).IsSuccess);

        var business = Valid() with { TenantId = Guid.Empty };
        var result = IntegrationEventGuard.Validate(business);
        Assert.True(result.IsFailure);
        Assert.Equal("validation", result.Error?.Code);
    }
}
