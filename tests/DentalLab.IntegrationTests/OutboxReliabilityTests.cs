// INITIATIVE 4: outbox reliability. Proves single-flight claim (two concurrent relays dispatch
// each message exactly once), retry-then-dead-letter with backoff, lease survival across restart,
// and CreatedAtUtc dispatch order. Every test starts from a reset database.

using DentalLab.Application.Outbox;
using DentalLab.Infrastructure.Processing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class OutboxReliabilityTests : IClassFixture<TestDatabase>
{
    [Fact]
    public async Task Concurrent_relays_dispatch_each_message_exactly_once()
    {
        await TestDatabaseSetup.ResetAsync();
        var options = new TestOptions();
        using var root = TestServices.Build(options);
        var tenant = Guid.NewGuid();

        List<Guid> ids;
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            using var _ = sp.GetRequiredService<TestScope>().Begin(tenant);
            var writer = sp.GetRequiredService<IOutboxWriter>();
            ids = [];
            for (var i = 0; i < 20; i++)
            {
                var @event = PingEvent.Create(tenant, "race-" + i);
                Assert.True((await writer.EnqueueAsync(@event)).IsSuccess);
                ids.Add(@event.EventId);
            }
        }

        // Two relay instances racing like two hosts: each call opens its own scope/DbContext.
        using var scopeA = root.CreateScope();
        using var scopeB = root.CreateScope();
        var relayA = scopeA.ServiceProvider.GetRequiredService<OutboxRelay>();
        var relayB = scopeB.ServiceProvider.GetRequiredService<OutboxRelay>();
        var results = await Task.WhenAll(
            relayA.DispatchDueBatchAsync(CancellationToken.None),
            relayB.DispatchDueBatchAsync(CancellationToken.None));

        // Exactly one winner per message: no duplicate, no loss.
        Assert.Equal(20, results[0] + results[1]);
        foreach (var id in ids)
            Assert.Equal(1, options.Probe.Get("ping:" + id.ToString("N")));

        // Steady state afterwards: nothing left due.
        using var verify = root.CreateScope();
        var relay = verify.ServiceProvider.GetRequiredService<OutboxRelay>();
        Assert.Equal(0, await relay.DispatchDueBatchAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Failing_handler_retries_with_backoff_then_dead_letters()
    {
        await TestDatabaseSetup.ResetAsync();
        var options = new TestOptions { OutboxMaxAttempts = 3 };
        using var root = TestServices.Build(options);
        var tenant = Guid.NewGuid();
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        using var _ = sp.GetRequiredService<TestScope>().Begin(tenant);
        var writer = sp.GetRequiredService<IOutboxWriter>();
        var relay = sp.GetRequiredService<OutboxRelay>();
        var @event = BoomEvent.Create(tenant);
        Assert.True((await writer.EnqueueAsync(@event)).IsSuccess);

        // First attempt fails: backoff is scheduled in the future (with jitter under the cap).
        Assert.Equal(0, await relay.DispatchDueBatchAsync(CancellationToken.None));
        Assert.Equal(1, options.Probe.Get("boom"));

        Guid rowId;
        using (var check = root.CreateScope())
        {
            var db = check.ServiceProvider.GetRequiredService<Infrastructure.Persistence.OperationsDbContext>();
            var row = await db.OutboxMessages.IgnoreQueryFilters().SingleAsync();
            rowId = row.Id;
            Assert.False(row.IsDeadLetter);
            Assert.Equal(1, row.DispatchAttempts);
            Assert.NotNull(row.NextAttemptUtc);
            Assert.True(row.NextAttemptUtc > DateTimeOffset.UtcNow);
            Assert.True(row.NextAttemptUtc <= DateTimeOffset.UtcNow.AddMinutes(1).AddMinutes(1));
            // The real handler cause surfaces, not the reflection wrapper.
            Assert.Contains("boom by design", row.LastError);
        }

        // Drive the remaining attempts: force each backoff due, then redispatch.
        for (var i = 0; i < 5; i++)
        {
            using (var force = root.CreateScope())
            {
                var db = force.ServiceProvider.GetRequiredService<Infrastructure.Persistence.OperationsDbContext>();
                var row = await db.OutboxMessages.IgnoreQueryFilters().SingleAsync(r => r.Id == rowId);
                if (row.IsDeadLetter) break;
                row.NextAttemptUtc = DateTimeOffset.UtcNow.AddMinutes(-1);
                await db.SaveChangesAsync();
            }
            await relay.DispatchDueBatchAsync(CancellationToken.None);
        }

        using var verify = root.CreateScope();
        var vdb = verify.ServiceProvider.GetRequiredService<Infrastructure.Persistence.OperationsDbContext>();
        var final = await vdb.OutboxMessages.IgnoreQueryFilters().AsNoTracking().SingleAsync(r => r.Id == rowId);
        Assert.True(final.IsDeadLetter);
        Assert.Equal(3, final.DispatchAttempts);
        Assert.Equal(3, options.Probe.Get("boom"));
        Assert.Null(final.NextAttemptUtc);
        Assert.Contains("boom by design", final.LastError);
    }

    [Fact]
    public async Task Leased_message_survives_restart_without_loss_or_duplicate()
    {
        await TestDatabaseSetup.ResetAsync();
        var options = new TestOptions();
        using var root = TestServices.Build(options);
        var tenant = Guid.NewGuid();
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        using var _ = sp.GetRequiredService<TestScope>().Begin(tenant);
        var writer = sp.GetRequiredService<IOutboxWriter>();
        var relay = sp.GetRequiredService<OutboxRelay>();
        var @event = PingEvent.Create(tenant, "lease");
        Assert.True((await writer.EnqueueAsync(@event)).IsSuccess);

        // Simulate a relay that crashed between claim and outcome: the row is leased.
        using (var lease = root.CreateScope())
        {
            var db = lease.ServiceProvider.GetRequiredService<Infrastructure.Persistence.OperationsDbContext>();
            var row = await db.OutboxMessages.IgnoreQueryFilters().SingleAsync();
            row.NextAttemptUtc = DateTimeOffset.UtcNow.AddMinutes(5);
            await db.SaveChangesAsync();
        }

        // A "restarted" relay must not see (and must not duplicate) the leased row.
        Assert.Equal(0, await relay.DispatchDueBatchAsync(CancellationToken.None));
        Assert.Equal(0, options.Probe.Get("ping:" + @event.EventId.ToString("N")));

        // After the lease expires the message is redelivered exactly once — no loss.
        using (var expire = root.CreateScope())
        {
            var db = expire.ServiceProvider.GetRequiredService<Infrastructure.Persistence.OperationsDbContext>();
            var row = await db.OutboxMessages.IgnoreQueryFilters().SingleAsync();
            row.NextAttemptUtc = DateTimeOffset.UtcNow.AddMinutes(-1);
            await db.SaveChangesAsync();
        }

        Assert.Equal(1, await relay.DispatchDueBatchAsync(CancellationToken.None));
        Assert.Equal(1, options.Probe.Get("ping:" + @event.EventId.ToString("N")));
    }

    [Fact]
    public async Task Dispatch_follows_created_order()
    {
        await TestDatabaseSetup.ResetAsync();
        using var root = TestServices.Build();
        var tenant = Guid.NewGuid();
        List<Guid> eventIds;
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            using var _ = sp.GetRequiredService<TestScope>().Begin(tenant);
            var writer = sp.GetRequiredService<IOutboxWriter>();
            eventIds = [];
            for (var i = 0; i < 5; i++)
            {
                var @event = PingEvent.Create(tenant, "order-" + i);
                Assert.True((await writer.EnqueueAsync(@event)).IsSuccess);
                eventIds.Add(@event.EventId);
            }
        }

        // Scramble CreatedAtUtc out of insert order: the relay must dispatch in
        // CreatedAtUtc order, not insert order (per-aggregate ordering guarantee).
        var createdOrder = eventIds.AsEnumerable().Reverse().ToList();
        var baseTime = DateTimeOffset.UtcNow.AddMinutes(-10);
        using (var arrange = root.CreateScope())
        {
            var db = arrange.ServiceProvider.GetRequiredService<Infrastructure.Persistence.OperationsDbContext>();
            var rows = await db.OutboxMessages.IgnoreQueryFilters().ToListAsync();
            for (var i = 0; i < rows.Count; i++)
                rows.Single(r => r.EventId == createdOrder[i]).CreatedAtUtc = baseTime.AddSeconds(i);
            await db.SaveChangesAsync();
        }

        using (var scope = root.CreateScope())
        {
            var relay = scope.ServiceProvider.GetRequiredService<OutboxRelay>();
            Assert.Equal(5, await relay.DispatchDueBatchAsync(CancellationToken.None));
        }

        using var verify = root.CreateScope();
        var vdb = verify.ServiceProvider.GetRequiredService<Infrastructure.Persistence.OperationsDbContext>();
        var dispatched = await vdb.OutboxMessages.IgnoreQueryFilters().AsNoTracking()
            .OrderBy(m => m.DispatchedAtUtc).Select(m => m.EventId).ToListAsync();
        Assert.Equal(createdOrder, dispatched);
    }

    [Fact]
    public async Task Malformed_payload_dead_letters_immediately_without_retry()
    {
        await TestDatabaseSetup.ResetAsync();
        using var root = TestServices.Build();
        var tenant = Guid.NewGuid();
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        using var _ = sp.GetRequiredService<TestScope>().Begin(tenant);
        var db = sp.GetRequiredService<Infrastructure.Persistence.OperationsDbContext>();
        var relay = sp.GetRequiredService<OutboxRelay>();

        // Valid registration, corrupt payload: permanent poison, must not consume retries.
        var @event = PingEvent.Create(tenant, "corrupt");
        db.OutboxMessages.Add(new Infrastructure.Persistence.Entities.OutboxMessage
        {
            EventId = @event.EventId,
            EventName = @event.EventName,
            EventVersion = @event.EventVersion,
            EventClrType = typeof(PingEvent).AssemblyQualifiedName!,
            TenantId = tenant,
            CorrelationId = Guid.NewGuid(),
            PayloadJson = "{not valid json",
            CreatedAtUtc = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync();

        Assert.Equal(0, await relay.DispatchDueBatchAsync(CancellationToken.None));

        using var verify = root.CreateScope();
        var vdb = verify.ServiceProvider.GetRequiredService<Infrastructure.Persistence.OperationsDbContext>();
        var row = await vdb.OutboxMessages.IgnoreQueryFilters().AsNoTracking().SingleAsync();
        Assert.True(row.IsDeadLetter);
        Assert.Equal(0, row.DispatchAttempts);
        Assert.Contains("JSON", row.LastError);
    }
}
