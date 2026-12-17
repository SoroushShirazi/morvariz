// W1/Engineer 4: tenant-isolation assurance fixtures.
//
// This file is test-only. It builds two real organizations (A and B) with real
// SQL rows in every tenant-scoped area the assurance suite probes, and exposes
// real HTTP login/token helpers against the ApiFactory host. No production
// switch is introduced; every query filter, middleware check and service guard
// is exercised exactly as shipped.

using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using DentalLab.Application.Analytics;
using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Files;
using DentalLab.Application.Finance;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Integration;
using DentalLab.Application.Inventory;
using DentalLab.Application.Notifications;
using DentalLab.Application.Queue;
using DentalLab.Application.Tenancy;
using DentalLab.Domain.Analytics;
using DentalLab.Domain.Common;
using DentalLab.Infrastructure;
using DentalLab.Infrastructure.Persistence;
using DentalLab.Infrastructure.Processing;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

/// <summary>One real organization actor (owner) plus its org/membership ids.</summary>
public sealed record TenantActor(
    Guid UserId, string UserName, string Email, Guid OrgId, Guid MembershipId);

/// <summary>Area resources created in one tenant. Markers are unique strings that
/// must never appear in another tenant's HTTP responses.</summary>
public sealed class TenantAreaResources
{
    public Guid ClinicId { get; init; }
    public string ClinicMarker { get; init; } = string.Empty;
    public Guid CaseId { get; init; }
    public string CaseNumber { get; init; } = string.Empty;
    public string CaseMarker { get; init; } = string.Empty;
    public Guid AssetId { get; init; }
    public string AssetMarker { get; init; } = string.Empty;
    public Guid InvoiceId { get; init; }
    public Guid InventoryItemId { get; init; }
    public string InventorySku { get; init; } = string.Empty;
    public Guid InventoryLocationId { get; init; }
    public string LotNumber { get; init; } = string.Empty;
    public Guid TaskId { get; init; }
    public string TaskMarker { get; init; } = string.Empty;
    public Guid InspectionId { get; init; }
    public string InspectionMarker { get; init; } = string.Empty;
    public Guid NotificationId { get; init; }
    public Guid ReportId { get; init; }
    public string ReportMarker { get; init; } = string.Empty;
    public Guid ConnectorId { get; init; }
    public string ConnectorMarker { get; init; } = string.Empty;
    public Guid PartnerId { get; init; }
    public string PartnerMarker { get; init; } = string.Empty;
    public Guid MembershipId { get; init; }
}

/// <summary>The seeded A/B world. Owns the root service provider (arrange side).</summary>
public sealed class TenantWorld : IDisposable
{
    public required ServiceProvider Root { get; init; }
    public required TestMailBox Mail { get; init; }
    public required string Suffix { get; init; }
    public required TenantActor A { get; init; }
    public required TenantActor B { get; init; }
    public required TenantAreaResources AreaA { get; init; }
    public required TenantAreaResources AreaB { get; init; }
    public required Guid CrossUserId { get; init; }
    public required string CrossUserName { get; init; }
    public required string CrossEmail { get; init; }
    public Guid CrossMembershipA { get; init; }
    public Guid CrossMembershipB { get; init; }

    public void Dispose() => Root.Dispose();
}

public static class TenantIsolationFixture
{
    public const string Password = "Str0ngPassw0rd!";

    public static readonly string[] CrossOrgPermissions =
    [
        "cases.read", "tasks.read", "quality.read", "notifications.read",
        "inventory.read", "reports.view", "integrations.read", "partners.read",
        "users.read", "audit.read", "finance.read", "assets.read", "crm.read"
    ];

    /// <summary>Reset the isolated DB, create two orgs, seed all tenant areas and
    /// (optionally) a user who is an active member of both orgs.
    /// <paramref name="full"/> = false seeds only clinic/catalog/case rows (worker tests).</summary>
    public static async Task<TenantWorld> BuildAsync(bool full = true, bool includeCrossOrgMember = true)
    {
        await TestDatabaseSetup.ResetAsync();
        var root = TestServices.Build(new TestOptions());
        var mail = root.GetRequiredService<TestMailBox>();
        var suffix = Guid.NewGuid().ToString("N")[..8];

        var a = await SignupAndCreateOrgAsync(root, mail, $"w1a{suffix}", $"w1a-{suffix}@lab.test",
            $"W1 Org A {suffix}");
        var b = await SignupAndCreateOrgAsync(root, mail, $"w1b{suffix}", $"w1b-{suffix}@lab.test",
            $"W1 Org B {suffix}");

        var areaA = full
            ? await SeedFullAreaAsync(root, a.Context, suffix, "A")
            : await SeedMinimalAreaAsync(root, a.Context, suffix, "A");
        var areaB = full
            ? await SeedFullAreaAsync(root, b.Context, suffix, "B")
            : await SeedMinimalAreaAsync(root, b.Context, suffix, "B");

        Guid crossUserId = Guid.Empty;
        var crossUserName = $"w1x{suffix}";
        var crossEmail = $"w1x-{suffix}@lab.test";
        Guid crossMembershipA = Guid.Empty;
        Guid crossMembershipB = Guid.Empty;

        if (full && includeCrossOrgMember)
        {
            crossUserId = await SignupAsync(root, mail, crossUserName, crossEmail);
            crossMembershipA = await InviteAndAcceptAsync(root, mail, a.Context, crossEmail,
                $"Cross A {suffix}", crossUserName);
            crossMembershipB = await InviteAndAcceptAsync(root, mail, b.Context, crossEmail,
                $"Cross B {suffix}", crossUserName);
        }

        return new TenantWorld
        {
            Root = root,
            Mail = mail,
            Suffix = suffix,
            A = a.Actor,
            B = b.Actor,
            AreaA = areaA,
            AreaB = areaB,
            CrossUserId = crossUserId,
            CrossUserName = crossUserName,
            CrossEmail = crossEmail,
            CrossMembershipA = crossMembershipA,
            CrossMembershipB = crossMembershipB
        };
    }

    private sealed record ActorWithContext(TenantActor Actor, MembershipContext Context);

    private static async Task<ActorWithContext> SignupAndCreateOrgAsync(
        ServiceProvider root, TestMailBox mail, string user, string email, string orgName)
    {
        var userId = await SignupAsync(root, mail, user, email);
        using var scope = root.CreateScope();
        var created = await scope.ServiceProvider.GetRequiredService<OrganizationService>()
            .CreateAsync(userId, orgName, "UTC");
        Need(created);
        var orgId = created.Value;
        var ctx = await ContextAsync(root, userId, orgId);
        return new ActorWithContext(
            new TenantActor(userId, user, email, orgId, ctx.MembershipId), ctx);
    }

    public static async Task<Guid> SignupAsync(
        ServiceProvider root, TestMailBox mail, string user, string email)
    {
        using var scope = root.CreateScope();
        var auth = scope.ServiceProvider.GetRequiredService<AuthService>();
        var created = await auth.RegisterAsync(user, email, Password);
        Need(created);
        await auth.RequestEmailConfirmationAsync(email,
            (id, token) => mail.SendEmailConfirmAsync(email, id, token));
        var confirmed = await auth.ConfirmEmailAsync(created.Value, mail.GetToken("confirm", email));
        Need(confirmed);
        return created.Value;
    }

    public static async Task<MembershipContext> ContextAsync(
        ServiceProvider root, Guid userId, Guid orgId)
    {
        using var scope = root.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<IMembershipStore>();
        var membership = await store.FindActiveAsync(userId, orgId);
        Assert.NotNull(membership);
        return new MembershipContext(
            membership!.UserId, membership.MembershipId, membership.OrgId, membership.BranchId,
            await store.IsOwnerAsync(membership.MembershipId),
            await store.GetPermissionsAsync(membership.MembershipId),
            membership.TokenVersion);
    }

    private static async Task<Guid> InviteAndAcceptAsync(
        ServiceProvider root, TestMailBox mail, MembershipContext ownerCtx,
        string email, string roleName, string userName)
    {
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var role = await sp.GetRequiredService<RoleService>()
                .CreateAsync(ownerCtx, roleName, CrossOrgPermissions);
            Need(role);
            var invite = await sp.GetRequiredService<MembershipService>()
                .InviteAsync(ownerCtx, email, [role.Value]);
            Need(invite);
        }

        using (var scope = root.CreateScope())
        {
            var accepted = await scope.ServiceProvider.GetRequiredService<MembershipService>()
                .AcceptAsync(mail.GetToken("invite", email), userName, Password);
            Need(accepted);
        }

        var userId = await UserIdByNameAsync(root, userName);
        var ctx = await ContextAsync(root, userId, ownerCtx.OrgId);
        return ctx.MembershipId;
    }

    public static async Task<Guid> UserIdByNameAsync(ServiceProvider root, string userName)
    {
        using var scope = root.CreateScope();
        var user = await scope.ServiceProvider.GetRequiredService<IUserAccounts>()
            .FindByNameAsync(userName);
        Assert.NotNull(user);
        return user!.UserId;
    }

    private static async Task<TenantAreaResources> SeedMinimalAreaAsync(
        ServiceProvider root, MembershipContext ctx, string suffix, string side)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var clinicMarker = $"{side}-ONLY-CLINIC-{suffix}";
        var caseMarker = $"{side}-ONLY-PATIENT-{suffix}";
        var clinicId = Need(await sp.GetRequiredService<CrmService>()
            .CreateClinicAsync(ctx, clinicMarker, null, null, null, null, null, true, null));
        var itemId = Need(await sp.GetRequiredService<CatalogService>()
            .CreateItemAsync(ctx, $"{side}-CAT-{suffix}", $"{side} Crown {suffix}",
                "Crown", "unit", 100m, "USD", null));
        var created = Need(await sp.GetRequiredService<CaseService>().CreateAsync(
            ctx, clinicId, null, caseMarker, "Normal",
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7)), null,
            [new CaseLineInput(itemId, "11", "A2", "Zirconia", 1, null)]));
        return new TenantAreaResources
        {
            ClinicId = clinicId,
            ClinicMarker = clinicMarker,
            CaseId = created.CaseId,
            CaseNumber = string.Empty,
            CaseMarker = caseMarker
        };
    }

    private static async Task<TenantAreaResources> SeedFullAreaAsync(
        ServiceProvider root, MembershipContext ctx, string suffix, string side)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var clinicMarker = $"{side}-ONLY-CLINIC-{suffix}";
        var caseMarker = $"{side}-ONLY-PATIENT-{suffix}";
        var taskMarker = $"{side}-ONLY-TASK-{suffix}";
        var assetMarker = $"{side}-ONLY-ASSET-{suffix}";
        var sku = $"{side}-ONLY-SKU-{suffix}".ToUpperInvariant();
        var lot = $"{side}-ONLY-LOT-{suffix}".ToUpperInvariant();
        var reportMarker = $"{side}-ONLY-REPORT-{suffix}";
        var connectorMarker = $"{side}-ONLY-CONNECTOR-{suffix}";
        var partnerMarker = $"{side}-ONLY-PARTNER-{suffix}";
        var inspectionMarker = $"{side}-ONLY-INSPECTION-{suffix}";

        var clinicId = Need(await sp.GetRequiredService<CrmService>()
            .CreateClinicAsync(ctx, clinicMarker, $"{side} Contact", null, null, null, null, true, null));
        var catalogItemId = Need(await sp.GetRequiredService<CatalogService>()
            .CreateItemAsync(ctx, $"{side}-CAT-{suffix}", $"{side} Crown {suffix}",
                "Crown", "unit", 100m, "USD", null));
        var created = Need(await sp.GetRequiredService<CaseService>().CreateAsync(
            ctx, clinicId, null, caseMarker, "Normal",
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7)), null,
            [new CaseLineInput(catalogItemId, "11", "A2", "Zirconia", 1, null)]));
        var caseId = created.CaseId;
        Need(await sp.GetRequiredService<CaseService>().SubmitAsync(ctx, caseId));
        Need(await sp.GetRequiredService<CaseService>().AcceptAsync(ctx, caseId));
        var caseNumber = Need(await sp.GetRequiredService<CaseService>().GetAsync(ctx, caseId)).CaseNumber;

        var taskId = Need(await sp.GetRequiredService<ProductionService>().CreateTaskAsync(
            ctx, caseId, new TaskInput(taskMarker, null, ctx.MembershipId, null))).TaskId;

        var inspectionId = Need(await sp.GetRequiredService<ProductionService>()
            .RecordInspectionAsync(ctx, caseId, taskId, "Fail", inspectionMarker)).InspectionId;

        var invoiceId = Need(await sp.GetRequiredService<FinanceService>()
            .CreateInvoiceAsync(ctx, caseId, null, 0m)).Details.InvoiceId;
        Need(await sp.GetRequiredService<FinanceService>().IssueInvoiceAsync(ctx, invoiceId));

        var locationId = Need(await sp.GetRequiredService<InventoryService>()
            .CreateLocationAsync(ctx, $"{side} Stock {suffix}")).LocationId;
        var inventoryItemId = Need(await sp.GetRequiredService<InventoryService>()
            .CreateItemAsync(ctx, sku, $"{side} Zirconia Block {suffix}", null, "Material",
                "pc", null, 5m, null, null, CancellationToken.None, null, "Lot", false, false))
            .ItemId;
        Need(await sp.GetRequiredService<InventoryService>().ReceiveAsync(
            ctx, inventoryItemId, locationId, 10m, "pc", lot, null, null, null, null));

        var bytes = Encoding.UTF8.GetBytes($"{assetMarker}: private tenant B bytes");
        using var stream = new MemoryStream(bytes);
        var assetId = Need(await sp.GetRequiredService<DigitalAssetService>().UploadAsync(
            ctx, $"{assetMarker}.txt", "text/plain", bytes.Length, stream, caseId)).AssetId;

        var notification = Need(await sp.GetRequiredService<NotificationService>().CreateAsync(
            ctx.OrgId, ctx.UserId, NotificationEvents.CaseAssigned, "case", "case", caseId, caseId,
            ctx.MembershipId, dedupeKey: $"w1:{suffix}:{side}:notification"));
        await sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync();

        var reportId = Need(await sp.GetRequiredService<ReportService>().CreateAsync(
            ctx, reportMarker, ReportTypes.Executive, null, "{}")).ReportId;

        var connectorId = Need(await sp.GetRequiredService<IntegrationService>().RegisterAsync(
            ctx, connectorMarker, "W1 Test Vendor", "FileExchange", "FileBased",
            null, null, null, null)).ConnectorId;

        var partnerId = Need(await sp.GetRequiredService<PartnerService>().RegisterAsync(
            ctx, partnerMarker, $"{side} Partner App {suffix}", null, null, [], true)).PartnerId;

        return new TenantAreaResources
        {
            ClinicId = clinicId,
            ClinicMarker = clinicMarker,
            CaseId = caseId,
            CaseNumber = caseNumber,
            CaseMarker = caseMarker,
            AssetId = assetId,
            AssetMarker = assetMarker,
            InvoiceId = invoiceId,
            InventoryItemId = inventoryItemId,
            InventorySku = sku,
            InventoryLocationId = locationId,
            LotNumber = lot,
            TaskId = taskId,
            TaskMarker = taskMarker,
            InspectionId = inspectionId,
            InspectionMarker = inspectionMarker,
            NotificationId = notification.NotificationId,
            ReportId = reportId,
            ReportMarker = reportMarker,
            ConnectorId = connectorId,
            ConnectorMarker = connectorMarker,
            PartnerId = partnerId,
            PartnerMarker = partnerMarker,
            MembershipId = ctx.MembershipId
        };
    }

    // ---- HTTP helpers -------------------------------------------------------

    public static HttpClient AnonymousClient(ApiFactory factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

    /// <summary>Real password login over HTTP. organizationId = null asks for the
    /// memberless/selection outcome (used by the memberless-token probe).</summary>
    public static async Task<string> LoginTokenAsync(
        ApiFactory factory, string email, Guid? organizationId)
    {
        using var client = AnonymousClient(factory);
        using var response = await client.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = email, password = Password, organizationId });
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode,
            $"login failed for {email} / {organizationId}: {(int)response.StatusCode} {body}");
        var json = JsonDocument.Parse(body).RootElement;
        return json.GetProperty("tokens").GetProperty("accessToken").GetString()!;
    }

    public static HttpClient AuthenticatedClient(ApiFactory factory, string accessToken)
    {
        var client = AnonymousClient(factory);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return client;
    }

    public static async Task<(int Status, string Body)> SendAsync(
        HttpClient client, HttpMethod method, string url, object? json = null)
    {
        using var request = new HttpRequestMessage(method, url);
        if (json is not null) request.Content = JsonContent.Create(json);
        using var response = await client.SendAsync(request);
        return ((int)response.StatusCode, await response.Content.ReadAsStringAsync());
    }

    public static Task<(int Status, string Body)> GetAsync(HttpClient client, string url) =>
        SendAsync(client, HttpMethod.Get, url);

    public static Task<(int Status, string Body)> PostAsync(
        HttpClient client, string url, object? json = null) =>
        SendAsync(client, HttpMethod.Post, url, json);

    public static Task<(int Status, string Body)> PatchAsync(
        HttpClient client, string url, object? json = null) =>
        SendAsync(client, HttpMethod.Patch, url, json);

    public static Task<(int Status, string Body)> DeleteAsync(HttpClient client, string url) =>
        SendAsync(client, HttpMethod.Delete, url);

    public static void AssertBlindDenial(
        string probe, int status, string body, params string[] forbiddenMarkers)
    {
        Assert.True(status is 403 or 404,
            $"{probe}: expected blind 403/404, observed {status}. Body: {body}");
        AssertNoForeign(body, forbiddenMarkers);
    }

    public static void AssertNoForeign(string body, params string[] forbiddenMarkers)
    {
        foreach (var marker in forbiddenMarkers)
        {
            if (string.IsNullOrWhiteSpace(marker)) continue;
            Assert.DoesNotContain(marker, body, StringComparison.OrdinalIgnoreCase);
        }
    }

    public static void AssertPageContainsNoForeign(
        string probe, int status, string body, params string[] forbiddenMarkers)
    {
        Assert.True(status == 200, $"{probe}: expected 200, observed {status}. Body: {body}");
        AssertNoForeign(body, forbiddenMarkers);
    }

    public static T Need<T>(Result<T> result)
    {
        Assert.True(result.IsSuccess, result.Error?.ToString() ?? result.Error?.Code);
        return result.Value!;
    }

    public static void Need(Result result)
    {
        Assert.True(result.IsSuccess, result.Error?.ToString() ?? result.Error?.Code);
    }

    // ---- Background worker harness -----------------------------------------

    /// <summary>Builds a real DI container (same infrastructure registration as the
    /// API, no HTTP host) so the actual JobRunner/OutboxRelay can be driven with a
    /// probe handler that has no ambient tenant.</summary>
    public static ServiceProvider BuildWorkerProvider(TenantWorkerProbe probe)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = TestServices.TestConnectionString,
            ["ASPNETCORE_ENVIRONMENT"] = "Development",
            ["FileStorage:RootPath"] = Path.Combine(Path.GetTempPath(), "dentallab-w1-worker",
                Guid.NewGuid().ToString("N")),
            ["FileStorage:MaxBytes"] = (1024 * 1024).ToString(),
            ["FileStorage:AllowedContentTypes:0"] = "text/plain",
            ["Outbox:PollIntervalSeconds"] = "60",
            ["Outbox:BatchSize"] = "50",
            ["Outbox:MaxAttempts"] = "5",
            ["Outbox:MaxDelayMinutes"] = "1",
            ["Jobs:PollIntervalSeconds"] = "60",
            ["Jobs:BatchSize"] = "50",
            ["Jobs:MaxAttempts"] = "5",
            ["Jobs:MaxDelayMinutes"] = "1",
            ["Jwt:Issuer"] = "dentallab-test",
            ["Jwt:Audience"] = "dentallab-api-test",
            ["Jwt:SigningKey"] = "test-only-signing-key-min-32-chars-0123456789abcdef",
            ["Membership:InvitationTtlDays"] = "7",
            ["Otp:NationalCodePepper"] = "test-only-pepper-min-16-chars-0123456789abcdef",
            ["Otp:CodePepper"] = "test-only-otp-pepper-min-16-chars-0123456789",
            ["DeliveryWebhooks:Secret"] = "integration-test-delivery-webhook-secret-0123456789abcdef",
            ["PartnerWebhooks:HmacMasterSecret"] = "test-only-webhook-master-secret-0123456789abcdef",
            ["PartnerWebhooks:WorkerEnabled"] = "false",
            ["Saas:Platform:DevEmailDomain"] = "lab.test",
            ["Saas:Billing:Provider"] = "sandbox",
            ["Saas:Billing:WebhookSecret"] = "test-only-billing-webhook-secret-0123456789abcdef",
            ["Saas:Billing:AllowSandboxCompletion"] = "true",
            ["Saas:Billing:MonitorEnabled"] = "false"
        }).Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(config);
        services.AddSingleton<Microsoft.Extensions.Hosting.IHostEnvironment>(new TestHostEnvironment());
        services.AddSingleton(probe);
        services.AddDentalLabInfrastructure(config);
        services.AddTransient<IJobHandler, TenantProbeJobHandler>();
        services.AddTransient<DentalLab.Application.Events.IIntegrationEventHandler<TenantProbeEvent>,
            TenantProbeEventHandler>();

        var provider = services.BuildServiceProvider();
        provider.GetRequiredService<IntegrationEventRegistry>()
            .Scan(typeof(TenantProbeEvent).Assembly);
        return provider;
    }
}

/// <summary>Mutable observations recorded by both probe handlers.</summary>
public sealed class TenantWorkerProbe
{
    public List<Guid> JobTenants { get; } = [];
    public List<Guid?> JobAmbientTenants { get; } = [];
    public List<int> JobScopedCaseCounts { get; } = [];
    public List<int> JobExplicitCaseCounts { get; } = [];
    public List<int> JobUnfilteredCaseCounts { get; } = [];

    public List<Guid> OutboxTenants { get; } = [];
    public List<Guid?> OutboxAmbientTenants { get; } = [];
    public List<int> OutboxScopedCaseCounts { get; } = [];
    public List<int> OutboxExplicitCaseCounts { get; } = [];
    public List<int> OutboxUnfilteredCaseCounts { get; } = [];
}

/// <summary>Probe job: records the ambient tenant and what tenant-filtered /
/// explicit-tenant reads can see while the real JobRunner executes it.</summary>
public sealed class TenantProbeJobHandler(IServiceProvider services, TenantWorkerProbe probe) : IJobHandler
{
    public string JobType => "w1.tenant-probe";

    public async Task<Result> ExecuteAsync(
        string payloadJson, Guid tenantId, CancellationToken cancellationToken)
    {
        var scope = services.GetRequiredService<ITenantScope>();
        var db = services.GetRequiredService<OperationsDbContext>();
        probe.JobTenants.Add(tenantId);
        probe.JobAmbientTenants.Add(scope.CurrentTenantId);
        probe.JobScopedCaseCounts.Add(await db.Cases.CountAsync(cancellationToken));
        probe.JobExplicitCaseCounts.Add(await db.Cases.IgnoreQueryFilters()
            .CountAsync(c => c.OrgId == tenantId, cancellationToken));
        probe.JobUnfilteredCaseCounts.Add(await db.Cases.IgnoreQueryFilters()
            .CountAsync(cancellationToken));
        return Result.Ok();
    }
}

public sealed record TenantProbeEvent(
    Guid EventId, string EventName, int EventVersion, Guid TenantId, Guid CorrelationId,
    DateTimeOffset OccurredAtUtc, string Marker) : DentalLab.Application.Events.IIntegrationEvent
{
    public static TenantProbeEvent Create(Guid tenantId, string marker) => new(
        Guid.NewGuid(), "w1.tenant-probe", 1, tenantId, Guid.NewGuid(), DateTimeOffset.UtcNow, marker);
}

/// <summary>Probe outbox handler: same observations as the job probe, for the relay.</summary>
public sealed class TenantProbeEventHandler(IServiceProvider services, TenantWorkerProbe probe)
    : DentalLab.Application.Events.IIntegrationEventHandler<TenantProbeEvent>
{
    public async Task HandleAsync(TenantProbeEvent @event, CancellationToken cancellationToken)
    {
        var scope = services.GetRequiredService<ITenantScope>();
        var db = services.GetRequiredService<OperationsDbContext>();
        probe.OutboxTenants.Add(@event.TenantId);
        probe.OutboxAmbientTenants.Add(scope.CurrentTenantId);
        probe.OutboxScopedCaseCounts.Add(await db.Cases.CountAsync(cancellationToken));
        probe.OutboxExplicitCaseCounts.Add(await db.Cases.IgnoreQueryFilters()
            .CountAsync(c => c.OrgId == @event.TenantId, cancellationToken));
        probe.OutboxUnfilteredCaseCounts.Add(await db.Cases.IgnoreQueryFilters()
            .CountAsync(cancellationToken));
    }
}
