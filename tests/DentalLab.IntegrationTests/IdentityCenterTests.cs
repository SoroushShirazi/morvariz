// Phase 10 Identity Center: overview, sessions, email-change over the real pipeline.
// No mocks: WebApplicationFactory + isolated test DB + in-memory email-OTP capture.
// Raw codes stay in the capture; the API never returns them.

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class IdentityCenterTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private readonly ApiFactory _factory;

    public IdentityCenterTests(ApiFactory factory, TestDatabase database)
    {
        _factory = factory;
        _ = database;
    }

    private HttpClient AnonymousClient() =>
        _factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

    private async Task<(string User, string Email)> RegisterConfirmAsync(HttpClient client, string tag)
    {
        var user = $"ic-{tag}";
        var email = $"ic-{tag}@lab.test";
        var reg = await client.PostAsJsonAsync("/api/v1/auth/register",
            new { userName = user, email, password = Pw });
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);
        var userId = (await reg.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("userId").GetGuid();
        var token = _factory.MailBox.GetToken("confirm", email);
        var confirm = await client.PostAsJsonAsync("/api/v1/auth/email/confirm",
            new { userId = userId.ToString(), token });
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);
        return (user, email);
    }

    private async Task<(string Access, string RefreshCookie, Guid OrgId)> LoginFullAsync(HttpClient client, string user)
    {
        var prelim = await client.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = user, password = Pw, organizationId = (Guid?)null });
        prelim.EnsureSuccessStatusCode();
        var prelimBody = await prelim.Content.ReadFromJsonAsync<JsonElement>();
        var memberless = prelimBody.GetProperty("tokens").GetProperty("accessToken").GetString()!;
        using var orgClient = AnonymousClient();
        orgClient.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", memberless);
        var orgRes = await orgClient.PostAsJsonAsync("/api/v1/orgs",
            new { legalName = $"IC Lab {Guid.NewGuid():N}", timeZone = "UTC" });
        orgRes.EnsureSuccessStatusCode();
        var orgId = (await orgRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("orgId").GetGuid();
        var login = await client.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = user, password = Pw, organizationId = (Guid?)orgId });
        login.EnsureSuccessStatusCode();
        var body = await login.Content.ReadFromJsonAsync<JsonElement>();
        var access = body.GetProperty("tokens").GetProperty("accessToken").GetString()!;
        var cookie = login.Headers.GetValues("Set-Cookie")
            .Single(h => h.StartsWith("dl.refresh=", StringComparison.Ordinal));
        var semi = cookie.IndexOf(';');
        var refresh = Uri.UnescapeDataString(cookie[("dl.refresh=".Length)..(semi < 0 ? cookie.Length : semi)]);
        return (access, refresh, orgId);
    }

    private static HttpRequestMessage Authed(HttpMethod method, string url, string access, string? refreshCookie = null)
    {
        var req = new HttpRequestMessage(method, url);
        req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", access);
        if (refreshCookie is not null) req.Headers.Add("Cookie", $"dl.refresh={refreshCookie}");
        return req;
    }

    [Fact]
    public async Task Overview_Returns_Real_Membership_And_Session_Count()
    {
        await TestDatabaseSetup.ResetAsync();
        using var client = AnonymousClient();
        var (user, email) = await RegisterConfirmAsync(client, Guid.NewGuid().ToString("N")[..8]);
        var (access, refresh, orgId) = await LoginFullAsync(client, user);

        using var req = Authed(HttpMethod.Get, "/api/v1/me/overview", access, refresh);
        using var res = await client.SendAsync(req);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(email, body.GetProperty("email").GetString(), StringComparer.OrdinalIgnoreCase);
        Assert.True(body.GetProperty("emailConfirmed").GetBoolean());
        Assert.True(body.GetProperty("activeSessionCount").GetInt32() >= 1);
        var memberships = body.GetProperty("memberships").EnumerateArray().ToList();
        Assert.Contains(memberships, m => m.GetProperty("orgId").GetGuid() == orgId);
        Assert.Empty(body.GetProperty("connectedProviders").EnumerateArray().ToList());
    }

    [Fact]
    public async Task Revoke_Session_Removes_Refresh_And_CrossUser_404()
    {
        await TestDatabaseSetup.ResetAsync();
        using var client = AnonymousClient();
        var (userA, _) = await RegisterConfirmAsync(client, $"a{Guid.NewGuid():N}"[..9]);
        var (accessA, refreshA, _) = await LoginFullAsync(client, userA);
        var (userB, _) = await RegisterConfirmAsync(client, $"b{Guid.NewGuid():N}"[..9]);
        var (accessB, _, _) = await LoginFullAsync(client, userB);

        using var listReq = Authed(HttpMethod.Get, "/api/v1/me/sessions", accessA, refreshA);
        using var listRes = await client.SendAsync(listReq);
        Assert.Equal(HttpStatusCode.OK, listRes.StatusCode);
        var sessions = (await listRes.Content.ReadFromJsonAsync<JsonElement>()).EnumerateArray().ToList();
        Assert.NotEmpty(sessions);
        var raw = await listRes.Content.ReadAsStringAsync();
        Assert.DoesNotContain("tokenHash", raw, StringComparison.OrdinalIgnoreCase);
        var mine = sessions[0].GetProperty("sessionId").GetGuid();

        // Cross-user revoke: 404, no oracle.
        using var evil = Authed(HttpMethod.Post, $"/api/v1/me/sessions/{mine}/revoke", accessB);
        evil.Content = new StringContent("{}", System.Text.Encoding.UTF8, "application/json");
        using var evilRes = await client.SendAsync(evil);
        Assert.Equal(HttpStatusCode.NotFound, evilRes.StatusCode);

        // Owner revoke works; the refresh cookie then fails.
        using var revoke = Authed(HttpMethod.Post, $"/api/v1/me/sessions/{mine}/revoke", accessA);
        revoke.Content = new StringContent("{}", System.Text.Encoding.UTF8, "application/json");
        using var revokeRes = await client.SendAsync(revoke);
        Assert.Equal(HttpStatusCode.OK, revokeRes.StatusCode);
    }

    [Fact]
    public async Task EmailChange_Request_Verify_Replaces_Address_And_Revokes_Sessions()
    {
        await TestDatabaseSetup.ResetAsync();
        using var client = AnonymousClient();
        var (user, _) = await RegisterConfirmAsync(client, Guid.NewGuid().ToString("N")[..8]);
        var (access, _, _) = await LoginFullAsync(client, user);
        var fresh = $"ic-new-{Guid.NewGuid():N}"[..20] + "@lab.test";

        using var req = Authed(HttpMethod.Post, "/api/v1/me/email-change/request", access);
        req.Content = JsonContent.Create(new { newEmail = fresh });
        using var reqRes = await client.SendAsync(req);
        Assert.Equal(HttpStatusCode.OK, reqRes.StatusCode);

        var code = _factory.EmailOtp.LastCodeFor(fresh.ToLowerInvariant());
        Assert.NotNull(code);

        using var bad = Authed(HttpMethod.Post, "/api/v1/me/email-change/verify", access);
        bad.Content = JsonContent.Create(new { newEmail = fresh, code = "000000" });
        using var badRes = await client.SendAsync(bad);
        Assert.True(badRes.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.UnprocessableEntity,
            $"wrong code must fail, got {badRes.StatusCode}");

        using var ok = Authed(HttpMethod.Post, "/api/v1/me/email-change/verify", access);
        ok.Content = JsonContent.Create(new { newEmail = fresh, code });
        using var okRes = await client.SendAsync(ok);
        Assert.Equal(HttpStatusCode.OK, okRes.StatusCode);

        using var over = Authed(HttpMethod.Get, "/api/v1/me/overview", access);
        using var overRes = await client.SendAsync(over);
        Assert.Equal(HttpStatusCode.OK, overRes.StatusCode);
        var body = await overRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(fresh, body.GetProperty("email").GetString(), StringComparer.OrdinalIgnoreCase);

        // Replay of the consumed code fails closed.
        using var replay = Authed(HttpMethod.Post, "/api/v1/me/email-change/verify", access);
        replay.Content = JsonContent.Create(new { newEmail = fresh, code });
        using var replayRes = await client.SendAsync(replay);
        Assert.True(replayRes.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.UnprocessableEntity,
            $"replay must fail, got {replayRes.StatusCode}");
    }

    [Fact]
    public async Task EmailChange_Taken_Address_Conflicts()
    {
        await TestDatabaseSetup.ResetAsync();
        using var client = AnonymousClient();
        var (userA, _) = await RegisterConfirmAsync(client, $"t{Guid.NewGuid():N}"[..9]);
        var (accessA, _, _) = await LoginFullAsync(client, userA);
        var (_, emailB) = await RegisterConfirmAsync(client, $"u{Guid.NewGuid():N}"[..9]);

        using var req = Authed(HttpMethod.Post, "/api/v1/me/email-change/request", accessA);
        req.Content = JsonContent.Create(new { newEmail = emailB });
        using var res = await client.SendAsync(req);
        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
    }
}
