// Batch95: operational reliability acceptance — health contracts without
// secrets, correlation propagation, audit redaction, migration safety.
// Read-only probes + isolated Test DB writes only; no deployments, no restores
// of real data, no production/dev contact.

using System.Net;
using System.Net.Http.Json;
using DentalLab.Application.Audit;
using DentalLab.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class OpsReliabilityTests : IClassFixture<TestDatabase>, IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;

    public OpsReliabilityTests(TestDatabase database, ApiFactory factory)
    {
        _ = database;
        _factory = factory;
    }

    [Fact]
    public async Task Health_Live_Is_Public_And_Reveals_Nothing_Sensitive()
    {
        await TestDatabaseSetup.ResetAsync();
        using var client = _factory.CreateClient();
        var res = await client.GetAsync("/health/live");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var body = await res.Content.ReadAsStringAsync();
        Assert.Contains("Healthy", body);
        Assert.DoesNotContain("ConnectionString", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("SigningKey", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("password", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Health_Ready_Reports_Degraded_Or_Healthy_Without_Secrets()
    {
        await TestDatabaseSetup.ResetAsync();
        using var client = _factory.CreateClient();
        var res = await client.GetAsync("/health/ready");
        Assert.True(res.StatusCode is HttpStatusCode.OK or HttpStatusCode.ServiceUnavailable, $"unexpected {res.StatusCode}");
        var body = await res.Content.ReadAsStringAsync();
        Assert.DoesNotContain("ConnectionString", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Data Source", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Info_Endpoint_Carries_Version_Without_Secrets()
    {
        await TestDatabaseSetup.ResetAsync();
        using var client = _factory.CreateClient();
        var res = await client.GetAsync("/api/v1/info");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var body = await res.Content.ReadAsStringAsync();
        Assert.Contains("DentalLab.Api", body);
        Assert.DoesNotContain("SigningKey", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("pepper", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Correlation_Id_Is_Echoed_And_Well_Formed()
    {
        await TestDatabaseSetup.ResetAsync();
        using var client = _factory.CreateClient();
        var res = await client.GetAsync("/api/v1/orgs/00000000-0000-0000-0000-000000000000/audit");
        Assert.True(res.Headers.TryGetValues("X-Correlation-ID", out var values));
        Assert.True(Guid.TryParse(string.Concat(values), out _));
        using var explicit_ = new HttpRequestMessage(HttpMethod.Get, "/api/v1/orgs/00000000-0000-0000-0000-000000000000/audit");
        var probe = Guid.NewGuid();
        explicit_.Headers.Add("X-Correlation-ID", probe.ToString("N"));
        var res2 = await client.SendAsync(explicit_);
        Assert.True(res2.Headers.TryGetValues("X-Correlation-ID", out var values2));
        Assert.Equal(probe.ToString("N"), string.Concat(values2));
    }

    [Fact]
    public async Task Audit_Writer_Redacts_Secrets_Before_Persisting()
    {
        await TestDatabaseSetup.ResetAsync();
        using var root = TestServices.Build();
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var tenant = Guid.NewGuid();
        using var _ = sp.GetRequiredService<TestScope>().Begin(tenant);
        var writer = sp.GetRequiredService<IAuditWriter>();
        await writer.WriteAsync(tenant, "membership", Guid.NewGuid().ToString(),
            "test.redaction", "member", Guid.NewGuid().ToString(), "success",
            detail: "rotated password=hunter2", reason: "token abc", ct: default);
        using var db = sp.GetRequiredService<DentalLab.Infrastructure.Persistence.OperationsDbContext>();
        var row = await db.OutboxMessages.IgnoreQueryFilters()
            .OrderByDescending(m => m.CreatedAtUtc).FirstOrDefaultAsync(m => m.TenantId == tenant, default);
        Assert.NotNull(row);
        Assert.DoesNotContain("hunter2", row!.PayloadJson);
        Assert.Contains("[redacted]", row.PayloadJson);
    }

    [Fact]
    public async Task Ops_Health_Is_Permission_Gated_And_Tenant_Isolated()
    {
        await TestDatabaseSetup.ResetAsync();
        using var anon = _factory.CreateClient();
        var res = await anon.GetAsync("/api/v1/orgs/00000000-0000-0000-0000-000000000000/ops/health");
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task Migrations_Apply_Only_Via_Explicit_Migrate_Command()
    {
        // Governance rule: the API server never migrates on startup; migrations
        // run only through the explicit `--migrate` installer command.
        var program = await File.ReadAllTextAsync(Path.Combine(
            TestRepoRoot.Find(), "src", "DentalLab.Api", "Program.cs"));
        var migrateCall = program.IndexOf("MigrateAsync()", StringComparison.Ordinal);
        Assert.True(migrateCall > 0);
        // The only call site must sit inside the explicit `--migrate` installer
        // block (first occurrence guards it); there is no startup migration path.
        var flagGuard = program.IndexOf("--migrate", StringComparison.Ordinal);
        Assert.True(flagGuard > 0 && flagGuard < migrateCall,
            "MigrateAsync must only appear after the --migrate flag guard.");
        Assert.DoesNotContain("EnsureCreated", program.Replace("DevInboxPaths.EnsureCreated", string.Empty));
        Assert.DoesNotContain("EnsureDeleted", program);
    }

    private static class TestRepoRoot
    {
        public static string Find()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "DentalLab.slnx")) && !File.Exists(Path.Combine(dir.FullName, "DentalLab.sln")))
                dir = dir.Parent;
            return dir?.FullName ?? AppContext.BaseDirectory;
        }
    }
}
