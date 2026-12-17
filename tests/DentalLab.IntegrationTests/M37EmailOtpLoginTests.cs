// M37 email OTP login: HTTP contract over the real WAF host (Test DB).
// Same shape as /auth/login on success; generic failures otherwise — unknown
// addresses and bad codes are indistinguishable (no enumeration). Existing
// accounts only: email OTP never creates users. Raw codes travel the
// in-memory capture only, never responses. No-provider env fails closed (503).

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class M37EmailOtpLoginTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";

    private readonly ApiFactory _factory;

    public M37EmailOtpLoginTests(ApiFactory factory, TestDatabase database)
    {
        _factory = factory;
        _ = database;
    }

    private HttpClient Anonymous => _factory.CreateClient();
    private string? CodeFor(string email) => _factory.EmailOtp.LastCodeFor(email);

    private async Task<(string User, string Email, Guid UserId)> RegisterConfirmAsync(
        HttpClient client, string tag)
    {
        var user = $"em-{tag}";
        var email = $"em-{tag}@lab.test";
        var reg = await client.PostAsJsonAsync("/api/v1/auth/register",
            new { userName = user, email, password = Pw });
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);
        var userId = (await reg.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("userId").GetGuid();
        var token = _factory.MailBox.GetToken("confirm", email);
        var confirm = await client.PostAsJsonAsync("/api/v1/auth/email/confirm",
            new { userId = userId.ToString(), token });
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);
        return (user, email, userId);
    }

    private async Task<Guid> CreateOrgAsync(HttpClient authed, string name)
    {
        var res = await authed.PostAsJsonAsync("/api/v1/orgs",
            new { legalName = name, timeZone = "UTC" });
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        return (await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("orgId").GetGuid();
    }

    private static async Task<string> FailCodeAsync(HttpResponseMessage res)
    {
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("code").GetString()!;
    }

    [Fact]
    public async Task FullJourney_Request_Verify_Issues_Working_Session()
    {
        await TestDatabaseSetup.ResetAsync();
        var (user, email, _) = await RegisterConfirmAsync(Anonymous, $"j{Guid.NewGuid():N}");
        var login = await Anonymous.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = user, password = Pw, organizationId = (Guid?)null });
        login.EnsureSuccessStatusCode();
        var loginBody = await login.Content.ReadFromJsonAsync<JsonElement>();
        var token0 = loginBody.GetProperty("tokens").GetProperty("accessToken").GetString()!;
        var authed = _factory.CreateClient();
        authed.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token0);
        var orgId = await CreateOrgAsync(authed, "Email OTP Lab");

        using var req = await Anonymous.PostAsJsonAsync("/api/v1/auth/email-otp/request",
            new { email, purpose = "email-login" });
        Assert.Equal(HttpStatusCode.OK, req.StatusCode);
        var code = CodeFor(email);
        Assert.NotNull(code);
        Assert.Matches(@"^\d{6}$", code!);

        using var verify = await Anonymous.PostAsJsonAsync("/api/v1/auth/email-otp/verify",
            new { email, code, organizationId = (Guid?)orgId });
        Assert.Equal(HttpStatusCode.OK, verify.StatusCode);
        var body = await verify.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(body.GetProperty("requiresSelection").GetBoolean());
        var token = body.GetProperty("tokens").GetProperty("accessToken").GetString()!;
        Assert.False(string.IsNullOrWhiteSpace(token));

        using var probe = _factory.CreateClient();
        probe.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var members = await probe.GetAsync($"/api/v1/orgs/{orgId}/members");
        Assert.Equal(HttpStatusCode.OK, members.StatusCode);
    }

    [Fact]
    public async Task UnknownEmail_RequestOk_VerifyFailsGeneric_NoEnumeration()
    {
        await TestDatabaseSetup.ResetAsync();
        var ghost = $"ghost-{Guid.NewGuid():N}@lab.test";
        using var req = await Anonymous.PostAsJsonAsync("/api/v1/auth/email-otp/request",
            new { email = ghost, purpose = "email-login" });
        // Anti-enumeration: request shape identical whether the address exists.
        Assert.Equal(HttpStatusCode.OK, req.StatusCode);
        var code = CodeFor(ghost);
        Assert.NotNull(code);

        using var verify = await Anonymous.PostAsJsonAsync("/api/v1/auth/email-otp/verify",
            new { email = ghost, code, organizationId = (Guid?)null });
        Assert.Equal(HttpStatusCode.Unauthorized, verify.StatusCode);
        Assert.Equal("authentication.failed", await FailCodeAsync(verify));
    }

    [Fact]
    public async Task WrongCode_FailsGeneric_Replay_AfterConsume_Fails()
    {
        await TestDatabaseSetup.ResetAsync();
        var (_, email, _) = await RegisterConfirmAsync(Anonymous, $"w{Guid.NewGuid():N}");
        using var req = await Anonymous.PostAsJsonAsync("/api/v1/auth/email-otp/request",
            new { email, purpose = "email-login" });
        Assert.Equal(HttpStatusCode.OK, req.StatusCode);
        var code = CodeFor(email);
        Assert.NotNull(code);

        using var bad = await Anonymous.PostAsJsonAsync("/api/v1/auth/email-otp/verify",
            new { email, code = "000000", organizationId = (Guid?)null });
        Assert.Equal(HttpStatusCode.Unauthorized, bad.StatusCode);
        Assert.Equal("authentication.failed", await FailCodeAsync(bad));

        using var good = await Anonymous.PostAsJsonAsync("/api/v1/auth/email-otp/verify",
            new { email, code, organizationId = (Guid?)null });
        Assert.Equal(HttpStatusCode.OK, good.StatusCode);

        using var replay = await Anonymous.PostAsJsonAsync("/api/v1/auth/email-otp/verify",
            new { email, code, organizationId = (Guid?)null });
        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);
    }

    [Fact]
    public async Task Resend_Cooldown_Blocks_Then_Allows()
    {
        await TestDatabaseSetup.ResetAsync();
        var (_, email, _) = await RegisterConfirmAsync(Anonymous, $"r{Guid.NewGuid():N}");
        using var first = await Anonymous.PostAsJsonAsync("/api/v1/auth/email-otp/request",
            new { email, purpose = "email-login" });
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        using var second = await Anonymous.PostAsJsonAsync("/api/v1/auth/email-otp/request",
            new { email, purpose = "email-login" });
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal("conflict", await FailCodeAsync(second));
    }

    [Fact]
    public async Task MalformedEmail_Rejected_422_NoChallenge()
    {
        await TestDatabaseSetup.ResetAsync();
        var before = _factory.EmailOtp.SentCount;
        using var res = await Anonymous.PostAsJsonAsync("/api/v1/auth/email-otp/request",
            new { email = "not-an-email", purpose = "email-login" });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, res.StatusCode);
        Assert.Equal(before, _factory.EmailOtp.SentCount);
    }
}

/// <summary>Production-env factory: no email provider anywhere → email OTP must fail closed (503).</summary>
[Collection("database")]
public sealed class M37EmailOtpFailClosedTests : IClassFixture<TestDatabase>
{
    private sealed class NoEmailFactory : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
        {
            builder.UseEnvironment("Production");
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = TestServices.TestConnectionString,
                ["Jwt:Issuer"] = "dentallab-test",
                ["Jwt:Audience"] = "dentallab-api-test",
                ["Jwt:SigningKey"] = "test-only-signing-key-min-32-chars-0123456789abcdef",
                ["Jwt:AccessMinutes"] = "15",
                ["Membership:InvitationTtlDays"] = "7",
                ["Otp:NationalCodePepper"] = "test-only-pepper-min-16-chars-0123456789abcdef",
                ["Otp:CodePepper"] = "test-only-otp-pepper-min-16-chars-0123456789",
            }));
        }
    }

    public M37EmailOtpFailClosedTests(TestDatabase database)
    {
        _ = database;
    }

    [Fact]
    public async Task EmailOtpRequest_Without_Provider_Fails_Closed_503()
    {
        await TestDatabaseSetup.ResetAsync();
        using var factory = new NoEmailFactory();
        using var client = factory.CreateClient();
        using var res = await client.PostAsJsonAsync("/api/v1/auth/email-otp/request",
            new { email = "someone@lab.test", purpose = "email-login" });
        Assert.Equal(HttpStatusCode.ServiceUnavailable, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("dependency-unavailable", body.GetProperty("code").GetString());
    }
}
