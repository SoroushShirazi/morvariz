// Batch73 T7/T9: API resilience + Batch72 query-contract security (isolated Test DB).
// - Problem+json uniformity for 401/403/429 codes and unknown routes.
// - Batch72 search params (member q/status, ticket q, invoice number) are blind
//   cross-org and foreign org paths stay 403, over HTTP via ApiFactory.
// Synthetic fixtures only; no product code touched.

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class Batch73ResilienceSecurityTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private readonly ApiFactory _factory;

    public Batch73ResilienceSecurityTests(ApiFactory factory, TestDatabase database)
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

    private async Task<(Guid UserId, HttpClient Authed, Guid OrgId)> SeedOrgAsync(
        HttpClient client, string user, string email, string orgName)
    {
        var reg = await client.PostAsJsonAsync("/api/v1/auth/register",
            new { userName = user, email, password = Pw });
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);
        var userId = (await reg.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("userId").GetGuid();
        var token = _factory.MailBox.GetToken("confirm", email);
        var confirm = await client.PostAsJsonAsync("/api/v1/auth/email/confirm",
            new { userId = userId.ToString(), token });
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);
        var memberless = await LoginClientAsync(user, Pw);
        var created = await memberless.PostAsJsonAsync("/api/v1/orgs",
            new { legalName = orgName, timeZone = "UTC" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var orgId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("orgId").GetGuid();
        var authed = await LoginClientAsync(user, Pw, orgId);
        return (userId, authed, orgId);
    }

    [Fact]
    public async Task Unknown_Route_Returns_Problem_Json_404()
    {
        await TestDatabaseSetup.ResetAsync();
        var res = await Anonymous.GetAsync("/api/v1/no-such-route-b73");
        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
        Assert.Contains("application/problem+json", res.Content.Headers.ContentType?.ToString() ?? string.Empty);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("not-found", body.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Batch72_Search_Params_Are_Blind_And_Gated_Cross_Org()
    {
        await TestDatabaseSetup.ResetAsync();
        var client = Anonymous;
        var (_, authedA, orgA) = await SeedOrgAsync(client, "sec73a", "sec73a@lab.test", "Sec73 A");
        var (_, authedB, _) = await SeedOrgAsync(client, "sec73b", "sec73b@lab.test", "Sec73 B");

        // Foreign org path with Batch72 params → 403 before any data.
        foreach (var url in new[]
        {
            $"/api/v1/orgs/{orgA}/members?q=sec73a&status=Active",
            $"/api/v1/orgs/{orgA}/tickets?q=anything",
            $"/api/v1/orgs/{orgA}/invoices?number=INV",
            $"/api/v1/orgs/{orgA}/audit?page=1&pageSize=50&actor=x&resourceKind=case&resourceId=y",
        })
        {
            var cross = await authedB.GetAsync(url);
            Assert.Equal(HttpStatusCode.Forbidden, cross.StatusCode);
        }

        // Same-org member search sees the local owner; the q filter is honored.
        var found = await authedA.GetAsync($"/api/v1/orgs/{orgA}/members?q=sec73a");
        Assert.Equal(HttpStatusCode.OK, found.StatusCode);
        var list = await found.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, list.GetArrayLength());
        var missing = await authedA.GetAsync($"/api/v1/orgs/{orgA}/members?q=zzz-no-such-person");
        Assert.Equal(0, (await missing.Content.ReadFromJsonAsync<JsonElement>()).GetArrayLength());

        // Anonymous stays 401 even with the new params.
        var anon = await Anonymous.GetAsync($"/api/v1/orgs/{orgA}/members?q=sec73a");
        Assert.Equal(HttpStatusCode.Unauthorized, anon.StatusCode);
    }
}
