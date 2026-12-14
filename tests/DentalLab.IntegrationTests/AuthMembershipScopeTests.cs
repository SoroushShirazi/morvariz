// Batch65: HTTP-level regression for the Batch58/Batch63 token-scope question (ApiFactory pipeline).
// Locks the documented contract: memberless tokens are challenged (401) on org-scoped reads;
// a membership-bound login for the same account succeeds (200). No product code touched.

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class AuthMembershipScopeTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private readonly ApiFactory _factory;

    public AuthMembershipScopeTests(ApiFactory factory, TestDatabase database)
    {
        _factory = factory;
        _ = database;
    }

    [Fact]
    public async Task Memberless_Token_Is_Challenged_And_Bound_Token_Succeeds_On_Org_Read()
    {
        await TestDatabaseSetup.ResetAsync();
        var tag = $"scope{DateTime.UtcNow.Ticks % 100000}";
        var anon = _factory.CreateClient();

        var reg = await anon.PostAsJsonAsync("/api/v1/auth/register",
            new { userName = $"s{tag}", email = $"s{tag}@lab.test", password = Pw });
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);
        var userId = (await reg.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("userId").GetGuid();
        var confirm = await anon.PostAsJsonAsync("/api/v1/auth/email/confirm",
            new { userId = userId.ToString(), token = _factory.MailBox.GetToken("confirm", $"s{tag}@lab.test") });
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);

        // Zero memberships -> memberless token (requiresSelection), by documented design.
        var firstLogin = await anon.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = $"s{tag}@lab.test", password = Pw, organizationId = (Guid?)null });
        firstLogin.EnsureSuccessStatusCode();
        var firstBody = await firstLogin.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(firstBody.GetProperty("requiresSelection").GetBoolean());
        var memberless = _factory.CreateClient();
        memberless.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            firstBody.GetProperty("tokens").GetProperty("accessToken").GetString()!);

        // Memberless token on an org-scoped read is challenged (401), not forbidden.
        using var challenged = await memberless.GetAsync($"/api/v1/orgs/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.Unauthorized, challenged.StatusCode);
        Assert.Equal("authentication.failed",
            (await challenged.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());

        // Anonymous callers are challenged the same way.
        using var anonCall = await anon.GetAsync($"/api/v1/orgs/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.Unauthorized, anonCall.StatusCode);

        var created = await memberless.PostAsJsonAsync("/api/v1/orgs",
            new { legalName = $"Scope Lab {tag}", timeZone = "UTC" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var orgId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("orgId").GetGuid();

        // Exactly one active membership -> bound token, no selection.
        var secondLogin = await anon.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = $"s{tag}@lab.test", password = Pw, organizationId = (Guid?)null });
        secondLogin.EnsureSuccessStatusCode();
        var secondBody = await secondLogin.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(secondBody.GetProperty("requiresSelection").GetBoolean());
        var bound = _factory.CreateClient();
        bound.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            secondBody.GetProperty("tokens").GetProperty("accessToken").GetString()!);

        using var ok = await bound.GetAsync($"/api/v1/orgs/{orgId}");
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
    }
}
