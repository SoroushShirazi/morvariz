// M03: outbox mechanics (ADR-0010, INV-012): idempotent enqueue, exactly-once effect,
// no double dispatch on redelivery, poison dead-letters visibly.
// Every test starts from a reset database: per-test isolation is explicit, not assumed.

using DentalLab.Application.Outbox;
using DentalLab.Infrastructure.Persistence.Entities;
using DentalLab.Infrastructure.Processing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class OutboxTests : IClassFixture<TestDatabase>
{
    [Fact]
    public async Task Writer_is_idempotent_per_event_id()
    {
        await TestDatabaseSetup.ResetAsync();
        using var root = TestServices.Build();
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var tenant = Guid.NewGuid();
        using var _ = sp.GetRequiredService<TestScope>().Begin(tenant);
        var writer = sp.GetRequiredService<IOutboxWriter>();
        var @event = PingEvent.Create(tenant, "hello");

        var first = await writer.EnqueueAsync(@event);
        var second = await writer.EnqueueAsync(@event);

        Assert.True(first.IsSuccess && second.IsSuccess);
        Assert.Equal(first.Value, second.Value);

        using var db = sp.GetRequiredService<Infrastructure.Persistence.OperationsDbContext>();
        Assert.Equal(1, await db.OutboxMessages.IgnoreQueryFilters().CountAsync(m => m.EventId == @event.EventId));
    }

    [Fact]
    public async Task Relay_dispatches_exactly_once_and_skips_dispatched_rows()
    {
        await TestDatabaseSetup.ResetAsync();
        var options = new TestOptions();
        using var root = TestServices.Build(options);
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var tenant = Guid.NewGuid();
        using var _ = sp.GetRequiredService<TestScope>().Begin(tenant);
        var writer = sp.GetRequiredService<IOutboxWriter>();
        var relay = sp.GetRequiredService<OutboxRelay>();
        var @event = PingEvent.Create(tenant, "once");

        var enqueued = await writer.EnqueueAsync(@event);
        Assert.True(enqueued.IsSuccess);
        var dispatched = await relay.DispatchDueBatchAsync(CancellationToken.None);

        Assert.Equal(1, dispatched);
        Assert.Equal(1, options.Probe.Get("ping:" + @event.EventId.ToString("N")));

        var redispatched = await relay.DispatchDueBatchAsync(CancellationToken.None);
        Assert.Equal(0, redispatched);
        Assert.Equal(1, options.Probe.Get("ping:" + @event.EventId.ToString("N")));
    }

    [Fact]
    public async Task Relay_dead_letters_unroutable_events_immediately()
    {
        await TestDatabaseSetup.ResetAsync();
        using var root = TestServices.Build();
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var tenant = Guid.NewGuid();
        using var _ = sp.GetRequiredService<TestScope>().Begin(tenant);
        var db = sp.GetRequiredService<Infrastructure.Persistence.OperationsDbContext>();
        var relay = sp.GetRequiredService<OutboxRelay>();

        // No handler type can ever resolve: retrying would be pointless, so poison dead-letters on sight.
        db.OutboxMessages.Add(new OutboxMessage
        {
            EventId = Guid.NewGuid(), EventName = "ghost.event", EventVersion = 1,
            EventClrType = "No.Such.Type, NoAssembly", TenantId = tenant,
            CorrelationId = Guid.NewGuid(), PayloadJson = "{}",
            CreatedAtUtc = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync();

        await relay.DispatchDueBatchAsync(CancellationToken.None);

        using var verify = root.CreateScope();
        var vdb = verify.ServiceProvider.GetRequiredService<Infrastructure.Persistence.OperationsDbContext>();
        var row = await vdb.OutboxMessages.IgnoreQueryFilters().AsNoTracking().SingleAsync();
        Assert.True(row.IsDeadLetter);
        Assert.Contains("No handler", row.LastError);
    }

    [Fact]
    public async Task Relay_retries_failing_handlers_then_dead_letters()
    {
        await TestDatabaseSetup.ResetAsync();
        var options = new TestOptions { OutboxMaxAttempts = 2 };
        using var root = TestServices.Build(options);
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var tenant = Guid.NewGuid();
        using var _ = sp.GetRequiredService<TestScope>().Begin(tenant);
        var writer = sp.GetRequiredService<IOutboxWriter>();
        var relay = sp.GetRequiredService<OutboxRelay>();
        var @event = BoomEvent.Create(tenant);

        Assert.True((await writer.EnqueueAsync(@event)).IsSuccess);
        await relay.DispatchDueBatchAsync(CancellationToken.None);
        Assert.Equal(1, options.Probe.Get("boom"));

        // Force the retry due immediately (backoff would otherwise delay it).
        using (var force = root.CreateScope())
        {
            var fdb = force.ServiceProvider.GetRequiredService<Infrastructure.Persistence.OperationsDbContext>();
            var row = await fdb.OutboxMessages.IgnoreQueryFilters().SingleAsync();
            Assert.False(row.IsDeadLetter);
            Assert.Equal(1, row.DispatchAttempts);
            row.NextAttemptUtc = DateTimeOffset.UtcNow.AddMinutes(-1);
            await fdb.SaveChangesAsync();
        }

        await relay.DispatchDueBatchAsync(CancellationToken.None);

        using var verify = root.CreateScope();
        var vdb = verify.ServiceProvider.GetRequiredService<Infrastructure.Persistence.OperationsDbContext>();
        var final = await vdb.OutboxMessages.IgnoreQueryFilters().AsNoTracking().SingleAsync();
        Assert.True(final.IsDeadLetter);
        Assert.Equal(2, final.DispatchAttempts);
        Assert.Equal(2, options.Probe.Get("boom"));
    }
}
