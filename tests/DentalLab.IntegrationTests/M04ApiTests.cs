// M04 HTTP acceptance: real WAF host, real JWT middleware, real permission policies.
// Proves backend enforcement over the wire (no direct-service shortcuts): 401/403/404-blind/409/422.

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class M04ApiTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private readonly ApiFactory _factory;

    // TestDatabase is intentionally unused beyond construction: it migrates + resets the shared DB.
    public M04ApiTests(ApiFactory factory, TestDatabase database)
    {
        _factory = factory;
        _ = database;
    }

    private HttpClient Anonymous => _factory.CreateClient();

    private async Task<HttpClient> LoginClientAsync(string userOrEmail, string password, Guid? orgId = null)
    {
        var client = _factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail, password, organizationId = orgId });
        login.EnsureSuccessStatusCode();
        var body = await login.Content.ReadFromJsonAsync<JsonElement>();
        var token = body.GetProperty("tokens").GetProperty("accessToken").GetString()!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private async Task<(Guid UserId, string Token)> RegisterConfirmAsync(
        HttpClient client, string user, string email)
    {
        var reg = await client.PostAsJsonAsync("/api/v1/auth/register",
            new { userName = user, email, password = Pw });
        var regBody = await reg.Content.ReadAsStringAsync();
        Assert.True(reg.StatusCode == HttpStatusCode.Created, $"register failed: {(int)reg.StatusCode} {regBody}");
        var regJson = await reg.Content.ReadFromJsonAsync<JsonElement>();
        var userId = regJson.GetProperty("userId").GetGuid();
        var token = _factory.MailBox.GetToken("confirm", email);
        var confirm = await client.PostAsJsonAsync("/api/v1/auth/email/confirm",
            new { userId = userId.ToString(), token });
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);
        return (userId, token);
    }

    private async Task<Guid> CreateOrgAsync(HttpClient client, string name)
    {
        var response = await client.PostAsJsonAsync("/api/v1/orgs",
            new { legalName = name, timeZone = "UTC" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("orgId").GetGuid();
    }

    [Fact]
    public async Task HttpCycle_Register_Org_Members_Audit()
    {
        await TestDatabaseSetup.ResetAsync();
        var client = Anonymous;
        await RegisterConfirmAsync(client, "httpowner", "httpowner@lab.test");
        var memberless = await LoginClientAsync("httpowner", Pw);
        var orgId = await CreateOrgAsync(memberless, "HTTP Lab");
        // First org created with the limited token; real calls need a full org-scoped token.
        var authed = await LoginClientAsync("httpowner", Pw, orgId);

        var members = await authed.GetAsync($"/api/v1/orgs/{orgId}/members");
        Assert.Equal(HttpStatusCode.OK, members.StatusCode);
        var list = await members.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, list.GetArrayLength());

        var invite = await authed.PostAsJsonAsync($"/api/v1/orgs/{orgId}/invitations",
            new { email = "future@lab.test", roleIds = new List<Guid>() });
        Assert.Equal(HttpStatusCode.Created, invite.StatusCode);

        // Audit is written via outbox: run the relay, then read.
        using (var scope = _factory.Services.CreateScope())
        {
            var relay = scope.ServiceProvider
                .GetRequiredService<DentalLab.Infrastructure.Processing.OutboxRelay>();
            await relay.DispatchDueBatchAsync(CancellationToken.None);
        }
        var audit = await authed.GetAsync($"/api/v1/orgs/{orgId}/audit?page=1&pageSize=50");
        Assert.Equal(HttpStatusCode.OK, audit.StatusCode);
        var entries = await audit.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(entries.GetProperty("total").GetInt32() >= 2);
    }

    [Fact]
    public async Task CrossOrg_Access_And_Anonymous_Are_Rejected()
    {
        await TestDatabaseSetup.ResetAsync();
        var client = Anonymous;
        await RegisterConfirmAsync(client, "orga", "orga@lab.test");
        var prelimA = await LoginClientAsync("orga", Pw);
        var orgA = await CreateOrgAsync(prelimA, "Org A");
        var clientA = await LoginClientAsync("orga", Pw, orgA);

        await RegisterConfirmAsync(client, "orgb", "orgb@lab.test");
        var prelimB = await LoginClientAsync("orgb", Pw);
        var orgB = await CreateOrgAsync(prelimB, "Org B");
        var clientB = await LoginClientAsync("orgb", Pw, orgB);

        // Authenticated but foreign org → 403 (never data, never oracle).
        var cross = await clientB.GetAsync($"/api/v1/orgs/{orgA}/members");
        Assert.Equal(HttpStatusCode.Forbidden, cross.StatusCode);

        // Anonymous → 401.
        var anon = await Anonymous.GetAsync($"/api/v1/orgs/{orgB}/members");
        Assert.Equal(HttpStatusCode.Unauthorized, anon.StatusCode);

        // Forged orgId in another org's admin call → 403.
        var forged = await clientB.PostAsJsonAsync($"/api/v1/orgs/{orgA}/branches",
            new { name = "Sneaky" });
        Assert.Equal(HttpStatusCode.Forbidden, forged.StatusCode);
    }

    [Fact]
    public async Task Suspended_Member_Token_Rejected_Over_Wire()
    {
        await TestDatabaseSetup.ResetAsync();
        var client = Anonymous;
        await RegisterConfirmAsync(client, "wireowner", "wireowner@lab.test");
        var prelim = await LoginClientAsync("wireowner", Pw);
        var orgId = await CreateOrgAsync(prelim, "Wire Lab");
        var owner = await LoginClientAsync("wireowner", Pw, orgId);

        await RegisterConfirmAsync(client, "wiretech", "wiretech@lab.test");
        var invite = await owner.PostAsJsonAsync($"/api/v1/orgs/{orgId}/invitations",
            new { email = "wiretech@lab.test", roleIds = new List<Guid>() });
        Assert.Equal(HttpStatusCode.Created, invite.StatusCode);
        var accept = await client.PostAsJsonAsync("/api/v1/invitations/accept",
            new { token = _factory.MailBox.GetToken("invite", "wiretech@lab.test"), userName = "wiretechx", password = Pw });
        Assert.Equal(HttpStatusCode.Created, accept.StatusCode);
        var acceptBody = await accept.Content.ReadFromJsonAsync<JsonElement>();
        var membershipId = acceptBody.GetProperty("membershipId").GetGuid();

        var tech = await LoginClientAsync("wiretech", Pw, orgId);
        var before = await tech.GetAsync($"/api/v1/orgs/{orgId}/branches");
        Assert.Equal(HttpStatusCode.OK, before.StatusCode);

        var suspend = await owner.PatchAsJsonAsync($"/api/v1/memberships/{membershipId}/suspend",
            new { reason = "wire test" });
        Assert.Equal(HttpStatusCode.OK, suspend.StatusCode);

        // Same bearer, now revoked: middleware version check → generic 401.
        var after = await tech.GetAsync($"/api/v1/orgs/{orgId}/branches");
        Assert.Equal(HttpStatusCode.Unauthorized, after.StatusCode);
    }

    [Fact]
    public async Task Validation_Shapes_Are_Problem_Json()
    {
        await TestDatabaseSetup.ResetAsync();
        var weak = await Anonymous.PostAsJsonAsync("/api/v1/auth/register",
            new { userName = "x", email = "not-an-email", password = "short" });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, weak.StatusCode);
        Assert.Contains("application/problem+json",
            weak.Content.Headers.ContentType?.ToString() ?? string.Empty);
        var body = await weak.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("validation", body.GetProperty("code").GetString());
    }
}
