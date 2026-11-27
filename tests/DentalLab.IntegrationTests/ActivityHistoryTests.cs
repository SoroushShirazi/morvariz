// Phase 11 user-scoped activity history: /me/activity over the real pipeline.
// Actor is always the token subject (never client-supplied); audit rows reach
// the store through the real outbox relay, drained explicitly like the
// export tests (no sleeps, no timing flakes).

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DentalLab.Infrastructure.Processing;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class ActivityHistoryTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private readonly ApiFactory _factory;

    public ActivityHistoryTests(ApiFactory factory, TestDatabase database)
    {
        _factory = factory;
        _ = database;
    }

    private HttpClient AnonymousClient() =>
        _factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

    private async Task<(Guid UserId, string Email, string Access)> RegisterLoginAsync(HttpClient client, string tag)
    {
        var user = $"ac-{tag}";
        var email = $"ac-{tag}@lab.test";
        var reg = await client.PostAsJsonAsync("/api/v1/auth/register",
            new { userName = user, email, password = Pw });
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);
        var userId = (await reg.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("userId").GetGuid();
        var token = _factory.MailBox.GetToken("confirm", email);
        var confirm = await client.PostAsJsonAsync("/api/v1/auth/email/confirm",
            new { userId = userId.ToString(), token });
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);
        var login = await client.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = user, password = Pw });
        login.EnsureSuccessStatusCode();
        var memberless = (await login.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("tokens").GetProperty("accessToken").GetString()!;
        // Full membership-bound session (memberless tokens open no /me route —
        // same rule as every other authenticated endpoint).
        using var orgClient = _factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        orgClient.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", memberless);
        var orgRes = await orgClient.PostAsJsonAsync("/api/v1/orgs",
            new { legalName = $"AC Lab {tag}", timeZone = "UTC" });
        orgRes.EnsureSuccessStatusCode();
        var orgId = (await orgRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("orgId").GetGuid();
        var full = await client.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = user, password = Pw, organizationId = orgId });
        full.EnsureSuccessStatusCode();
        var access = (await full.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("tokens").GetProperty("accessToken").GetString()!;
        return (userId, email, access);
    }

    private async Task DrainRelayAsync()
    {
        using var scope = _factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<OutboxRelay>()
            .DispatchDueBatchAsync(CancellationToken.None);
    }

    private static HttpRequestMessage Authed(string access)
    {
        var req = new HttpRequestMessage(HttpMethod.Get, "/api/v1/me/activity?page=1&pageSize=25");
        req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", access);
        return req;
    }

    [Fact]
    public async Task Activity_Returns_Only_My_Own_Events()
    {
        await TestDatabaseSetup.ResetAsync();
        using var client = AnonymousClient();
        var (userA, _, accessA) = await RegisterLoginAsync(client, $"a{Guid.NewGuid():N}"[..8]);
        var (userB, _, accessB) = await RegisterLoginAsync(client, $"b{Guid.NewGuid():N}"[..8]);
        await DrainRelayAsync();

        using var resA = await client.SendAsync(Authed(accessA));
        Assert.Equal(HttpStatusCode.OK, resA.StatusCode);
        var bodyA = await resA.Content.ReadFromJsonAsync<JsonElement>();
        var itemsA = bodyA.GetProperty("items").EnumerateArray().ToList();
        // Login itself is audited with ActorId = my user id: real history exists.
        Assert.NotEmpty(itemsA);
        Assert.All(itemsA, i =>
            Assert.Equal(userA.ToString(), i.GetProperty("actorId").GetString()));
        Assert.DoesNotContain(itemsA, i =>
            string.Equals(i.GetProperty("actorId").GetString(), userB.ToString(), StringComparison.Ordinal));

        using var resB = await client.SendAsync(Authed(accessB));
        Assert.Equal(HttpStatusCode.OK, resB.StatusCode);
        var itemsB = (await resB.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("items").EnumerateArray().ToList();
        Assert.NotEmpty(itemsB);
        Assert.All(itemsB, i =>
            Assert.Equal(userB.ToString(), i.GetProperty("actorId").GetString()));
    }

    [Fact]
    public async Task Activity_Rejects_Anonymous_And_Caps_Page_Size()
    {
        await TestDatabaseSetup.ResetAsync();
        using var client = AnonymousClient();
        using var anon = await client.GetAsync("/api/v1/me/activity?page=1&pageSize=25");
        Assert.Equal(HttpStatusCode.Unauthorized, anon.StatusCode);

        var (_, _, access) = await RegisterLoginAsync(client, $"c{Guid.NewGuid():N}"[..8]);
        await DrainRelayAsync();
        var req = new HttpRequestMessage(HttpMethod.Get, "/api/v1/me/activity?page=1&pageSize=500");
        req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", access);
        using var capped = await client.SendAsync(req);
        Assert.Equal(HttpStatusCode.OK, capped.StatusCode);
        var items = (await capped.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("items").EnumerateArray().ToList();
        Assert.True(items.Count <= 25, $"pageSize=500 must clamp to 25, got {items.Count}");
    }
}
