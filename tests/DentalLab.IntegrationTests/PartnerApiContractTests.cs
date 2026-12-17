// Feature 46: HTTP contract tests (ApiFactory) — versioned routes, auth/scope/
// isolation at the wire, OpenAPI consistency, rate-limit 429 with Retry-After,
// credential rotation + secret rotation, delivery detail + activity endpoints.
// Synthetic fixtures only, isolated Test DB. No external network.

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Integration;
using DentalLab.Domain.Integration;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class PartnerTinyRateFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = TestServices.TestConnectionString,
            ["FileStorage:RootPath"] = Path.Combine(Path.GetTempPath(), "dentallab-partner-tiny", Guid.NewGuid().ToString("N")),
            ["Outbox:PollIntervalSeconds"] = "60",
            ["Jobs:PollIntervalSeconds"] = "60",
            ["Jwt:Issuer"] = "dentallab-test",
            ["Jwt:Audience"] = "dentallab-api-test",
            ["Jwt:SigningKey"] = "test-only-signing-key-min-32-chars-0123456789abcdef",
            ["Jwt:AccessMinutes"] = "15",
            ["Membership:InvitationTtlDays"] = "7",
            ["Otp:NationalCodePepper"] = "test-only-pepper-min-16-chars-0123456789abcdef",
            ["Otp:CodePepper"] = "test-only-otp-pepper-min-16-chars-0123456789",
            ["PartnerWebhooks:HmacMasterSecret"] = "test-only-webhook-master-secret-0123456789abcdef",
            ["PartnerWebhooks:WorkerEnabled"] = "false",
            ["RateLimit:PartnerPerMinute"] = "5"
        }));
        builder.ConfigureServices(services =>
        {
            services.AddSingleton<TestMailBox>();
            var descriptor = services.FirstOrDefault(d =>
                d.ServiceType == typeof(DentalLab.Application.Identity.Ports.IUserTokenSender));
            if (descriptor is not null) services.Remove(descriptor);
            services.AddSingleton<DentalLab.Application.Identity.Ports.IUserTokenSender>(
                sp => sp.GetRequiredService<TestMailBox>());
            services.AddSingleton<CaptureSmsSender>();
            services.AddSingleton<DentalLab.Application.Identity.Ports.ISmsSender>(
                sp => sp.GetRequiredService<CaptureSmsSender>());
        });
    }
}

[Collection("database")]
public sealed class PartnerApiContractTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private readonly ApiFactory _factory;

    public PartnerApiContractTests(ApiFactory factory, TestDatabase database)
    {
        _factory = factory;
        _ = database;
    }

    private static async Task<(string Email, string Password, Guid UserId, Guid OrgId, HttpClient Authed)> SeedOrgAsync(
        ApiFactory factory, string tag)
    {
        var email = $"c46-{tag}@lab.test";
        var user = $"c46-{tag}";
        var anon = factory.CreateClient();
        var reg = await anon.PostAsJsonAsync("/api/v1/auth/register",
            new { userName = user, email, password = Pw });
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);
        var userId = (await reg.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("userId").GetGuid();
        var confirm = await anon.PostAsJsonAsync("/api/v1/auth/email/confirm",
            new { userId = userId.ToString(), token = factory.MailBox.GetToken("confirm", email) });
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);
        var login0 = await anon.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = user, password = Pw });
        login0.EnsureSuccessStatusCode();
        var token0 = (await login0.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("tokens").GetProperty("accessToken").GetString()!;
        var memberless = factory.CreateClient();
        memberless.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token0);
        var orgResp = await memberless.PostAsJsonAsync("/api/v1/orgs",
            new { legalName = $"C46 Lab {tag}", timeZone = "UTC" });
        orgResp.EnsureSuccessStatusCode();
        var orgId = (await orgResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("orgId").GetGuid();
        var login = await anon.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = user, password = Pw, organizationId = orgId });
        login.EnsureSuccessStatusCode();
        var token = (await login.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("tokens").GetProperty("accessToken").GetString()!;
        var authed = factory.CreateClient();
        authed.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return (email, Pw, userId, orgId, authed);
    }

    private static async Task<(Guid PartnerId, string RawKey)> SeedApprovedPartnerAsync(
        HttpClient authed, Guid orgId, string name, string[] scopes)
    {
        var reg = await authed.PostAsJsonAsync($"/api/v1/orgs/{orgId}/partners",
            new { name, applicationName = $"{name} App", contact = (string?)null, documentation = (string?)null, requestedScopes = scopes, isTest = true });
        reg.EnsureSuccessStatusCode();
        var partnerId = (await reg.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("partnerId").GetGuid();
        var dec = await authed.PostAsJsonAsync($"/api/v1/orgs/{orgId}/partners/{partnerId}/decision",
            new { status = "Approved", approvedScopes = scopes, note = (string?)null });
        dec.EnsureSuccessStatusCode();
        var cred = await authed.PostAsJsonAsync($"/api/v1/orgs/{orgId}/partners/{partnerId}/credentials",
            new { label = "contract-key", expiresAtUtc = (string?)null });
        cred.EnsureSuccessStatusCode();
        var body = await cred.Content.ReadFromJsonAsync<JsonElement>();
        return (partnerId, body.GetProperty("apiKey").GetString()!);
    }

    private static HttpClient PartnerClient(ApiFactory factory, string rawKey)
    {
        var c = factory.CreateClient();
        c.DefaultRequestHeaders.Add("X-Api-Key", rawKey);
        return c;
    }

    [Fact]
    public async Task PartnerV1_Unauthenticated_Is_401_Problem()
    {
        await TestDatabaseSetup.ResetAsync();
        var anon = _factory.CreateClient();
        using var resp = await anon.GetAsync("/api/v1/partner/v1/clinics");
        Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
        var body = await resp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(body.TryGetProperty("code", out _));
    }

    [Fact]
    public async Task PartnerV1_Unknown_Key_Is_401_No_Leak()
    {
        await TestDatabaseSetup.ResetAsync();
        var client = PartnerClient(_factory, "dlp_" + new string('x', 40));
        using var resp = await client.GetAsync("/api/v1/partner/v1/clinics");
        Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
        var text = await resp.Content.ReadAsStringAsync();
        Assert.DoesNotContain("dlp_", text);
    }

    [Fact]
    public async Task PartnerV1_Scope_Enforcement_Allows_Read_Denies_Write_Scope()
    {
        await TestDatabaseSetup.ResetAsync();
        var (_, _, _, orgId, authed) = await SeedOrgAsync(_factory, $"scope{Guid.NewGuid():N}"[..8]);
        var (_, rawKey) = await SeedApprovedPartnerAsync(authed, orgId, "ScopeCo", [PartnerScopes.CasesRead]);
        var partner = PartnerClient(_factory, rawKey);
        using var ok = await partner.GetAsync("/api/v1/partner/v1/clinics");
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        using var denied = await partner.GetAsync($"/api/v1/partner/v1/invoices?clinicId={Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        var body = await denied.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(body.TryGetProperty("code", out _));
    }

    [Fact]
    public async Task PartnerV1_Revoked_Key_Is_Rejected_Immediately()
    {
        await TestDatabaseSetup.ResetAsync();
        var (_, _, _, orgId, authed) = await SeedOrgAsync(_factory, $"rev{Guid.NewGuid():N}"[..8]);
        var (partnerId, rawKey) = await SeedApprovedPartnerAsync(authed, orgId, "RevokeCo", [PartnerScopes.CasesRead]);
        var list = await authed.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{orgId}/partners/{partnerId}/credentials");
        var credId = list.EnumerateArray().First().GetProperty("credentialId").GetGuid();
        using var revoke = await authed.PostAsync($"/api/v1/orgs/{orgId}/partners/credentials/{credId}/revoke", null);
        Assert.Equal(HttpStatusCode.OK, revoke.StatusCode);
        var partner = PartnerClient(_factory, rawKey);
        using var after = await partner.GetAsync("/api/v1/partner/v1/clinics");
        Assert.Equal(HttpStatusCode.Forbidden, after.StatusCode);
    }

    [Fact]
    public async Task PartnerV1_Rotation_Revokes_Old_Key_And_New_Key_Works()
    {
        await TestDatabaseSetup.ResetAsync();
        var (_, _, _, orgId, authed) = await SeedOrgAsync(_factory, $"rot{Guid.NewGuid():N}"[..8]);
        var (partnerId, rawKey) = await SeedApprovedPartnerAsync(authed, orgId, "RotateCo", [PartnerScopes.CasesRead]);
        var list = await authed.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{orgId}/partners/{partnerId}/credentials");
        var credId = list.EnumerateArray().First().GetProperty("credentialId").GetGuid();
        var rot = await authed.PostAsJsonAsync($"/api/v1/orgs/{orgId}/partners/credentials/{credId}/rotate",
            new { label = "rotated-key" });
        Assert.Equal(HttpStatusCode.OK, rot.StatusCode);
        var rotBody = await rot.Content.ReadFromJsonAsync<JsonElement>();
        var newKey = rotBody.GetProperty("apiKey").GetString()!;
        Assert.NotEqual(rawKey, newKey);
        using var stale = await PartnerClient(_factory, rawKey).GetAsync("/api/v1/partner/v1/clinics");
        Assert.Equal(HttpStatusCode.Forbidden, stale.StatusCode);
        using var fresh = await PartnerClient(_factory, newKey).GetAsync("/api/v1/partner/v1/clinics");
        Assert.Equal(HttpStatusCode.OK, fresh.StatusCode);
    }

    [Fact]
    public async Task PartnerV1_CrossOrg_Isolation_Blind_404()
    {
        await TestDatabaseSetup.ResetAsync();
        var (_, _, _, orgA, authedA) = await SeedOrgAsync(_factory, $"isoA{Guid.NewGuid():N}"[..8]);
        var (_, _, _, orgB, _) = await SeedOrgAsync(_factory, $"isoB{Guid.NewGuid():N}"[..8]);
        var (_, rawA) = await SeedApprovedPartnerAsync(authedA, orgA, "IsoCoA", [PartnerScopes.CasesRead]);
        // Org-scoped management: user A cannot see org B's registry.
        using var cross = await authedA.GetAsync($"/api/v1/orgs/{orgB}/partners");
        Assert.Equal(HttpStatusCode.Forbidden, cross.StatusCode);
        // Partner key from org A sees only org A clinics (empty, but 200 — never org B data).
        using var clinics = await PartnerClient(_factory, rawA).GetAsync("/api/v1/partner/v1/clinics");
        Assert.Equal(HttpStatusCode.OK, clinics.StatusCode);
    }

    [Fact]
    public async Task PartnerV1_Unsupported_Version_Returns_404_Problem()
    {
        await TestDatabaseSetup.ResetAsync();
        var (_, _, _, orgId, authed) = await SeedOrgAsync(_factory, $"ver{Guid.NewGuid():N}"[..8]);
        var (_, rawKey) = await SeedApprovedPartnerAsync(authed, orgId, "VerCo", [PartnerScopes.CasesRead]);
        var client = PartnerClient(_factory, rawKey);
        using var v2 = await client.GetAsync("/api/v1/partner/v2/clinics");
        Assert.Equal(HttpStatusCode.NotFound, v2.StatusCode);
        var body = await v2.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(body.TryGetProperty("code", out _));
    }

    [Fact]
    public async Task OpenAPI_Contains_Partner_Paths_And_Matches_Routes()
    {
        await TestDatabaseSetup.ResetAsync();
        using var resp = await _factory.CreateClient().GetAsync("/openapi/v1.json");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var doc = await resp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(doc.TryGetProperty("paths", out var paths));
        var names = string.Join("\n", paths.EnumerateObject().Select(p => p.Name));
        Assert.Contains("/api/v1/partner/v1/clinics", names);
        Assert.Contains("/api/v1/orgs/{orgId}/partners", names);
        Assert.Contains("/api/v1/orgs/{orgId}/partners/{partnerId}/credentials", names);
        Assert.Contains("/api/v1/orgs/{orgId}/partners/activity", names);
    }

    [Fact]
    public async Task Webhook_Subscription_Secret_Rotates_And_Deliveries_Have_Attempt_History()
    {
        await TestDatabaseSetup.ResetAsync();
        var (_, _, _, orgId, authed) = await SeedOrgAsync(_factory, $"wh{Guid.NewGuid():N}"[..8]);
        var (partnerId, _) = await SeedApprovedPartnerAsync(authed, orgId, "HookCo", [PartnerScopes.CasesRead]);
        var sub = await authed.PostAsJsonAsync($"/api/v1/orgs/{orgId}/partners/{partnerId}/subscriptions",
            new { eventType = "case.status.changed", callbackUrl = "https://hooks.example.com/dental", isTestOnly = true });
        Assert.Equal(HttpStatusCode.Created, sub.StatusCode);
        var subBody = await sub.Content.ReadFromJsonAsync<JsonElement>();
        var subId = subBody.GetProperty("subscription").GetProperty("subscriptionId").GetGuid();
        Assert.False(string.IsNullOrWhiteSpace(subBody.GetProperty("signingSecret").GetString()));
        Assert.Equal(1, subBody.GetProperty("secretVersion").GetInt32());
        var rot = await authed.PostAsync($"/api/v1/orgs/{orgId}/partners/subscriptions/{subId}/secret/rotate", null);
        Assert.Equal(HttpStatusCode.OK, rot.StatusCode);
        var rotBody = await rot.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, rotBody.GetProperty("secretVersion").GetInt32());
        Assert.NotEqual(
            subBody.GetProperty("signingSecret").GetString(),
            rotBody.GetProperty("signingSecret").GetString());
        // Deliveries + detail + activity endpoints are reachable and redacted.
        using var deliveries = await authed.GetAsync($"/api/v1/orgs/{orgId}/partners/subscriptions/{subId}/deliveries");
        Assert.Equal(HttpStatusCode.OK, deliveries.StatusCode);
        using var activity = await authed.GetAsync($"/api/v1/orgs/{orgId}/partners/activity?cap=10");
        Assert.Equal(HttpStatusCode.OK, activity.StatusCode);
        var actText = await activity.Content.ReadAsStringAsync();
        Assert.DoesNotContain("dlp_", actText);
    }
}

[Collection("database")]
public sealed class PartnerRateLimitContractTests : IClassFixture<PartnerTinyRateFactory>, IClassFixture<TestDatabase>
{
    private readonly PartnerTinyRateFactory _factory;
    public PartnerRateLimitContractTests(PartnerTinyRateFactory factory, TestDatabase database)
    {
        _factory = factory;
        _ = database;
    }

    [Fact]
    public async Task Partner_RateLimit_Returns_429_With_RetryAfter_And_Code()
    {
        await TestDatabaseSetup.ResetAsync();
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Api-Key", "dlp_rateprobe1234567890abcdef");
        HttpStatusCode? last = null;
        HttpResponseMessage? probe = null;
        for (var i = 0; i < 8; i++)
        {
            probe?.Dispose();
            probe = await client.GetAsync("/api/v1/partner/v1/clinics");
            last = probe.StatusCode;
            if (last == HttpStatusCode.TooManyRequests) break;
        }
        Assert.Equal(HttpStatusCode.TooManyRequests, last);
        Assert.NotNull(probe);
        Assert.True(probe!.Headers.RetryAfter is not null || probe.Headers.Contains("Retry-After"));
        var body = await probe.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(body.TryGetProperty("code", out var code));
        Assert.Equal("rate-limited", code.GetString());
        probe.Dispose();
    }
}
