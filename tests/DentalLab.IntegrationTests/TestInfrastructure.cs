// M03 test doubles + shared harness. Real services, real SQL, real file roots —
// the only fakes are the event/job HANDLERS (business slices own the real ones from M04+).

using System.Collections.Concurrent;
using System.Data;
using DentalLab.Application.Events;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Queue;
using DentalLab.Application.Tenancy;
using DentalLab.Domain.Common;
using DentalLab.Infrastructure;
using DentalLab.Infrastructure.Persistence;
using DentalLab.Infrastructure.Processing;
using DentalLab.Infrastructure.Tenancy;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Respawn;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace DentalLab.IntegrationTests;

[CollectionDefinition("database", DisableParallelization = true)]
public sealed class DatabaseCollection : ICollectionFixture<TestDatabase>
{
}

public sealed class TestProbe
{
    private readonly ConcurrentDictionary<string, int> _counts = new();
    public int Record(string key)
    {
        _counts.AddOrUpdate(key, 1, (_, n) => n + 1);
        return _counts[key];
    }
    public int Get(string key) => _counts.TryGetValue(key, out var n) ? n : 0;
}

public sealed record PingEvent(
    Guid EventId, string EventName, int EventVersion, Guid TenantId, Guid CorrelationId,
    DateTimeOffset OccurredAtUtc, string Text) : IIntegrationEvent
{
    // Single public constructor is REQUIRED: the outbox round-trips events through System.Text.Json.
    public static PingEvent Create(Guid tenantId, string text) => new(
        Guid.NewGuid(), "test.ping", 1, tenantId, Guid.NewGuid(), DateTimeOffset.UtcNow, text);
}

public sealed class PingEventHandler(TestProbe probe) : IIntegrationEventHandler<PingEvent>
{
    public Task HandleAsync(PingEvent @event, CancellationToken cancellationToken)
    {
        probe.Record("ping:" + @event.EventId.ToString("N"));
        return Task.CompletedTask;
    }
}

public sealed record BoomEvent(
    Guid EventId, string EventName, int EventVersion, Guid TenantId, Guid CorrelationId,
    DateTimeOffset OccurredAtUtc) : IIntegrationEvent
{
    public static BoomEvent Create(Guid tenantId) => new(
        Guid.NewGuid(), "test.boom", 1, tenantId, Guid.NewGuid(), DateTimeOffset.UtcNow);
}

public sealed class BoomEventHandler(TestProbe probe) : IIntegrationEventHandler<BoomEvent>
{
    public Task HandleAsync(BoomEvent @event, CancellationToken cancellationToken)
    {
        probe.Record("boom");
        throw new InvalidOperationException("boom by design");
    }
}

public sealed class PingJobHandler(TestProbe probe) : IJobHandler
{
    public string JobType => "test.ping";
    public Task<Result> ExecuteAsync(string payloadJson, Guid tenantId, CancellationToken cancellationToken)
    {
        probe.Record("job:ping");
        return Task.FromResult(Result.Ok());
    }
}

public sealed class FlakyJobHandler(TestProbe probe) : IJobHandler
{
    public string JobType => "test.flaky";
    public Task<Result> ExecuteAsync(string payloadJson, Guid tenantId, CancellationToken cancellationToken) =>
        Task.FromResult(probe.Record("job:flaky") < 2
            ? Result.Fail(Errors.Unexpected("first attempt fails by design"))
            : Result.Ok());
}

public sealed class AlwaysFailJobHandler(TestProbe probe) : IJobHandler
{
    public string JobType => "test.always-fail";
    public Task<Result> ExecuteAsync(string payloadJson, Guid tenantId, CancellationToken cancellationToken)
    {
        probe.Record("job:fail");
        return Task.FromResult(Result.Fail(Errors.Unexpected("boom")));
    }
}

public sealed class TestOptions
{
    public TestProbe Probe { get; set; } = new();
    public string FileRoot { get; set; } = Path.Combine(Path.GetTempPath(), "dentallab-tests", Guid.NewGuid().ToString("N"));
    public long MaxBytes { get; set; } = 1024 * 1024;
    public int OutboxMaxAttempts { get; set; } = 10;
    public int JobMaxAttempts { get; set; } = 10;
    // Feature 45 test-environment controls.
    public string? PlatformAdminDomain { get; set; } = "lab.test";
    public bool BillingAutoSettle { get; set; } = true;
    public int BillingMaxDunning { get; set; } = 3;
    /// <summary>Replace the dev-open gate with a deny-all gate, so the
    /// production fail-closed path can be asserted without a Production host.</summary>
    public bool DenyEmailDelivery { get; set; }
}

public static class TestServices
{
    public static string TestConnectionString =>
        Environment.GetEnvironmentVariable("DentalLab_TestConnection")
        ?? "Server=localhost;Database=DentalLabOs_Test;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True;";

    public static ServiceProvider Build(TestOptions? options = null, DbCommandInterceptor? commandInterceptor = null)
    {
        options ??= new TestOptions();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = TestConnectionString,
            // The TestServices host emulates the local dev loop: file-backed
            // provider seams (overridden per-test by fakes/captures) and an
            // open delivery gate, so arrange-steps that send mail/SMS behave
            // like Development. Production fail-closed behavior is proven by
            // gate unit paths (DenyDeliveryGate) instead of host flavor.
            ["ASPNETCORE_ENVIRONMENT"] = "Development",
            ["DeliveryWebhooks:Secret"] = "integration-test-delivery-webhook-secret-0123456789abcdef",
            ["DeliveryWebhooks:MaxSkewSeconds"] = "300",
            ["FileStorage:RootPath"] = options.FileRoot,
            ["FileStorage:MaxBytes"] = options.MaxBytes.ToString(),
            ["FileStorage:AllowedContentTypes:0"] = "image/png",
            ["FileStorage:AllowedContentTypes:1"] = "image/jpeg",
            ["FileStorage:AllowedContentTypes:2"] = "application/pdf",
            ["FileStorage:AllowedContentTypes:3"] = "application/zip",
            ["FileStorage:AllowedContentTypes:4"] = "text/plain",
            ["FileStorage:AllowedContentTypes:5"] = "model/stl",
            ["FileStorage:AllowedContentTypes:6"] = "model/obj",
            ["FileStorage:AllowedContentTypes:7"] = "model/ply",
            ["FileStorage:AllowedContentTypes:8"] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            ["Outbox:PollIntervalSeconds"] = "60",
            ["Outbox:BatchSize"] = "50",
            ["Outbox:MaxAttempts"] = options.OutboxMaxAttempts.ToString(),
            ["Outbox:MaxDelayMinutes"] = "1",
            ["Jobs:PollIntervalSeconds"] = "60",
            ["Jobs:BatchSize"] = "50",
            ["Jobs:MaxAttempts"] = options.JobMaxAttempts.ToString(),
            ["Jobs:MaxDelayMinutes"] = "1",
            ["Jwt:Issuer"] = "dentallab-test",
            ["Jwt:Audience"] = "dentallab-api-test",
            ["Jwt:SigningKey"] = "test-only-signing-key-min-32-chars-0123456789abcdef",
            ["Jwt:AccessMinutes"] = "15",
            ["Membership:InvitationTtlDays"] = "7",
            ["Otp:NationalCodePepper"] = "test-only-pepper-min-16-chars-0123456789abcdef",
            ["Otp:CodePepper"] = "test-only-otp-pepper-min-16-chars-0123456789",
            // Feature 45: billing is a deterministic sandbox in tests; the
            // platform plane is limited to the lab.test test domain only.
            ["Saas:Platform:DevEmailDomain"] = options.PlatformAdminDomain ?? "",
            ["Saas:Billing:Provider"] = "sandbox",
            ["Saas:Billing:WebhookSecret"] = "test-only-billing-webhook-secret-0123456789abcdef",
            ["Saas:Billing:AllowSandboxCompletion"] = "true",
            ["Saas:Billing:AutoSettleRenewals"] = options.BillingAutoSettle ? "true" : "false",
            ["Saas:Billing:MaxDunningAttempts"] = options.BillingMaxDunning.ToString(),
            ["Saas:Billing:MonitorEnabled"] = "false",
            // Feature 46: deterministic HMAC master for webhook secrets in tests.
            ["PartnerWebhooks:HmacMasterSecret"] = "test-only-webhook-master-secret-0123456789abcdef",
            ["PartnerWebhooks:WorkerEnabled"] = "false"
        }).Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(config);
        services.AddSingleton(options.Probe);
        services.AddSingleton<TestMailBox>();
        services.AddSingleton<Microsoft.Extensions.Hosting.IHostEnvironment>(new TestHostEnvironment());
        services.AddDentalLabInfrastructure(config);
        if (options.DenyEmailDelivery)
        {
            var gateDescriptor = services.FirstOrDefault(d =>
                d.ServiceType == typeof(DentalLab.Application.Delivery.IDeliveryGate));
            if (gateDescriptor is not null) services.Remove(gateDescriptor);
            services.AddSingleton<DentalLab.Application.Delivery.IDeliveryGate>(
                new DenyDeliveryGate());
        }
        if (commandInterceptor is not null)
        {
            // Test-only final registration: same production options plus an
            // observer. The raw provider starts no hosted workers, so a counter
            // reset immediately before a workflow measures only that workflow.
            services.AddDbContext<OperationsDbContext>((sp, options) =>
            {
                var current = sp.GetRequiredService<IConfiguration>();
                var connectionString = current.GetConnectionString("Default")
                    ?? throw new InvalidOperationException("ConnectionStrings:Default is not configured.");
                options.UseSqlServer(connectionString, sql => sql.UseCompatibilityLevel(150));
                options.AddInterceptors(commandInterceptor);
            });
        }
        // Test mailbox replaces the file/logging senders (registered by DI above, never in Api).
        var senderDescriptor = services.FirstOrDefault(d => d.ServiceType == typeof(IUserTokenSender));
        if (senderDescriptor is not null) services.Remove(senderDescriptor);
        services.AddSingleton<IUserTokenSender>(sp => sp.GetRequiredService<TestMailBox>());
        // Delivery broker: TestServices tests assert through the provider
        // captures synchronously (same inline shortcut as ApiFactory). The
        // real durable loop is proven by DeliveryBrokerTests with a manually
        // constructed queue + driven runner.
        var deliveryQueueDescriptor = services.FirstOrDefault(d =>
            d.ServiceType == typeof(DentalLab.Application.Delivery.IDeliveryQueue));
        if (deliveryQueueDescriptor is not null) services.Remove(deliveryQueueDescriptor);
        services.AddScoped<DentalLab.Application.Delivery.IDeliveryQueue, InlineDeliveryQueue>();
        services.AddTransient<TestScope>();
        services.AddTransient<IIntegrationEventHandler<PingEvent>, PingEventHandler>();
        services.AddTransient<IIntegrationEventHandler<BoomEvent>, BoomEventHandler>();
        services.AddTransient<IJobHandler, PingJobHandler>();
        services.AddTransient<IJobHandler, FlakyJobHandler>();
        services.AddTransient<IJobHandler, AlwaysFailJobHandler>();

        var provider = services.BuildServiceProvider();
        provider.GetRequiredService<IntegrationEventRegistry>()
            .ScanHandlers(typeof(TestServices).Assembly);
        return provider;
    }

    public static OperationsDbContext NewDbContext(ITenantScope scope)
    {
        var options = new DbContextOptionsBuilder<OperationsDbContext>()
            .UseSqlServer(TestConnectionString, sql => sql.UseCompatibilityLevel(150))
            .Options;
        return new OperationsDbContext(options, scope);
    }
}

public static class TestDatabaseSetup
{
    public static async Task EnsureReadyAsync()
    {
        var builder = new SqlConnectionStringBuilder(TestServices.TestConnectionString);
        var dbName = builder.InitialCatalog;
        builder.InitialCatalog = "master";
        await using var conn = new SqlConnection(builder.ConnectionString);
        await conn.OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = $"IF DB_ID(N'{dbName.Replace("'", "''")}') IS NULL "
            + $"CREATE DATABASE [{dbName.Replace("]", "]]")}]; "
            + $"ALTER DATABASE [{dbName.Replace("]", "]]")}] SET COMPATIBILITY_LEVEL = 150;";
        await cmd.ExecuteNonQueryAsync();

        using var db = TestServices.NewDbContext(new AsyncLocalTenantScope());
        await db.Database.MigrateAsync();
    }

    public static async Task ResetAsync()
    {
        await using var conn = new SqlConnection(TestServices.TestConnectionString);
        await conn.OpenAsync();
        var respawner = await Respawner.CreateAsync(conn, new RespawnerOptions
        {
            // Every business schema: tests own the whole Test DB (history table lives in dbo, untouched).
            // cases/files/studio were added with M06/M07/M10 — omitting them leaked rows across tests
            // (order-dependent flakes); all business schemas must reset together.
            SchemasToInclude = ["platform", "identity", "org", "audit", "crm", "catalog", "cases", "files", "studio", "billing", "inventory", "dispatch", "procurement", "import", "knowledge", "integration", "quality", "equipment", "governance", "analytics", "saas", "documents", "branding", "commercial", "scheduling", "licensing", "collab", "prescription", "workforce", "capa", "costing"],
            DbAdapter = DbAdapter.SqlServer
        });
        await respawner.ResetAsync(conn);
    }
}

/// <summary>Test-only helper: begins an explicit tenant scope for arrange/act steps.</summary>
public sealed class TestScope(DentalLab.Application.Tenancy.ITenantScope scope)
{
    public IDisposable Begin(Guid tenant) => scope.BeginScope(tenant);
}

/// <summary>Test-host environment stamp. TestServices builds a raw service
/// collection (no generic host), but infrastructure switches on
/// IHostEnvironment exactly like the real host does — so the test host
/// declares itself Development, matching the local dev loop.</summary>
public sealed class TestHostEnvironment : Microsoft.Extensions.Hosting.IHostEnvironment
{
    public string EnvironmentName { get; set; } = Microsoft.Extensions.Hosting.Environments.Development;
    public string ApplicationName { get; set; } = "DentalLab.IntegrationTests";
    public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
    public IServiceProvider Services { get; set; } = default!;
    public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider
    {
        get => new Microsoft.Extensions.FileProviders.PhysicalFileProvider(ContentRootPath);
        set { }
    }
}

/// <summary>In-memory token mailbox (test seam only; production senders never expose raw tokens).
/// Ordered (locked list): GetToken returns the MOST RECENTLY sent matching token.</summary>
public sealed class TestMailBox : DentalLab.Application.Identity.Ports.IUserTokenSender
{
    private readonly List<(string Kind, string Email, Guid Id, string Token)> _sent = [];
    private readonly List<(string Email, string OrgName, Guid InvitationId)> _invites = [];
    private void Add((string Kind, string Email, Guid Id, string Token) item)
    {
        lock (_sent) _sent.Add(item);
    }
    public Task SendInviteAsync(string email, string orgName, Guid invitationId, string acceptToken, CancellationToken ct = default)
    {
        Add(("invite", email, invitationId, acceptToken));
        lock (_invites) _invites.Add((email, orgName, invitationId));
        return Task.CompletedTask;
    }
    public Task SendResetAsync(string email, Guid userId, string resetToken, CancellationToken ct = default)
    {
        Add(("reset", email, userId, resetToken));
        return Task.CompletedTask;
    }
    public Task SendEmailConfirmAsync(string email, Guid userId, string confirmToken, CancellationToken ct = default)
    {
        Add(("confirm", email, userId, confirmToken));
        return Task.CompletedTask;
    }
    public string GetToken(string kind, string email)
    {
        lock (_sent) return _sent.Last(s => s.Kind == kind && s.Email == email).Token;
    }

    /// <summary>Feature 40: org name captured at invite time (branded invite display).</summary>
    public string GetInviteOrgName(string email)
    {
        lock (_invites) return _invites.Last(s => s.Email == email).OrgName;
    }
}

/// <summary>Per-class fresh database: migrated schema + empty platform tables.</summary>
public sealed class TestDatabase : IAsyncLifetime
{
    public Task InitializeAsync() =>
        TestDatabaseSetup.EnsureReadyAsync().ContinueWith(_ => TestDatabaseSetup.ResetAsync()).Unwrap();

    public Task DisposeAsync() => Task.CompletedTask;
}
