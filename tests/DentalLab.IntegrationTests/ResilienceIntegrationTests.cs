// Phase 12 resilience: outbox redelivery is idempotent, and audit history is
// append-only. Registering enqueues audit outbox messages; draining the relay
// twice must persist each event exactly once (EventId unique guard).
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DentalLab.Infrastructure.Processing;
using DentalLab.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class ResilienceIntegrationTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private readonly ApiFactory _factory;

    public ResilienceIntegrationTests(ApiFactory factory, TestDatabase database)
    {
        _factory = factory;
        _ = database;
    }

    private static async Task<int> AuditRowCountAsync()
    {
        using var db = TestServices.NewDbContext(new AsyncLocalTenantScope());
        return await db.AuditEvents.IgnoreQueryFilters().CountAsync();
    }

    private static async Task DrainRelayAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<OutboxRelay>()
            .DispatchDueBatchAsync(CancellationToken.None);
    }

    [Fact]
    public async Task Outbox_Redelivery_Does_Not_Duplicate_Audit_Rows()
    {
        await TestDatabaseSetup.ResetAsync();
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var tag = $"dup{Guid.NewGuid():N}"[..10];
        var reg = await client.PostAsJsonAsync("/api/v1/auth/register",
            new { userName = $"dup-{tag}", email = $"dup-{tag}@lab.test", password = Pw });
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);

        await DrainRelayAsync(_factory.Services);
        var first = await AuditRowCountAsync();
        Assert.True(first > 0, "registration must have produced audit rows");

        // Second drain = duplicate delivery of the same outbox batch.
        await DrainRelayAsync(_factory.Services);
        var second = await AuditRowCountAsync();
        Assert.Equal(first, second);
    }
}
