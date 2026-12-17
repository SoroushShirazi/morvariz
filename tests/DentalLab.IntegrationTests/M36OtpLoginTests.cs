// M36 OTP login binding: HTTP contract over the real WAF host (Test DB).
// Synthetic identities only. Raw codes travel test-harness-memory → request,
// never in API responses. The no-provider case must fail closed (503).

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class M36OtpLoginTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private const string Mobile = "09120000010";
    private const string MobileE164 = "+989120000010";
    private const string Mobile2 = "09120000011";
    private const string ValidCode = "1234567891"; // modulus-11 valid, synthetic
    private const string ValidCode2 = "2345678909"; // modulus-11 valid, synthetic

    private readonly ApiFactory _factory;

    public M36OtpLoginTests(ApiFactory factory, TestDatabase database)
    {
        _factory = factory;
        _ = database;
    }

    private HttpClient Anonymous => _factory.CreateClient();
    private string? CodeFor(string mobileE164) => _factory.Sms.LastCodeFor(mobileE164);

    private async Task<(string User, string Email, Guid UserId)> RegisterConfirmAsync(
        HttpClient client, string tag)
    {
        var user = $"otp-{tag}";
        var email = $"otp-{tag}@lab.test";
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

    private async Task<HttpClient> LoginClientAsync(string userOrEmail, Guid? orgId = null)
    {
        var client = _factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail, password = Pw, organizationId = orgId });
        login.EnsureSuccessStatusCode();
        var token = (await login.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("tokens").GetProperty("accessToken").GetString()!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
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

    private async Task LinkMobileAsync(HttpClient authed, string mobile, string code)
    {
        var req = await Anonymous.PostAsJsonAsync("/api/v1/auth/otp/request",
            new { mobile, nationalCode = code, purpose = "link" });
        Assert.Equal(HttpStatusCode.OK, req.StatusCode);
        var otp = CodeFor("+98" + mobile[1..]);
        Assert.NotNull(otp);
        var link = await authed.PostAsJsonAsync("/api/v1/auth/otp/link",
            new { mobile, nationalCode = code, code = otp });
        Assert.Equal(HttpStatusCode.OK, link.StatusCode);
    }

    [Fact]
    public async Task FullJourney_Request_Link_OtpLogin_Issues_Working_Session()
    {
        await TestDatabaseSetup.ResetAsync();
        var (user, _, _) = await RegisterConfirmAsync(Anonymous, $"j{Guid.NewGuid():N}");
        var orgId = await CreateOrgAsync(await LoginClientAsync(user), "OTP Lab");
        // Linking is identity-sensitive: it requires a FULL org session, not a memberless token.
        var authed = await LoginClientAsync(user, orgId);
        await LinkMobileAsync(authed, Mobile, ValidCode);

        // Anonymous OTP login: a purpose=login challenge, then verify (same shape as password login).
        using var loginReq = await Anonymous.PostAsJsonAsync("/api/v1/auth/otp/request",
            new { mobile = Mobile, nationalCode = ValidCode, purpose = "login" });
        Assert.Equal(HttpStatusCode.OK, loginReq.StatusCode);
        using var verify = await Anonymous.PostAsJsonAsync("/api/v1/auth/otp/verify",
            new { mobile = Mobile, nationalCode = ValidCode, code = CodeFor(MobileE164), organizationId = (Guid?)orgId });
        Assert.Equal(HttpStatusCode.OK, verify.StatusCode);
        var body = await verify.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(body.GetProperty("requiresSelection").GetBoolean());
        var token = body.GetProperty("tokens").GetProperty("accessToken").GetString()!;
        Assert.False(string.IsNullOrWhiteSpace(token));

        // The OTP-minted session authorizes real calls (no cross-org shortcut).
        using var probe = _factory.CreateClient();
        probe.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var members = await probe.GetAsync($"/api/v1/orgs/{orgId}/members");
        Assert.Equal(HttpStatusCode.OK, members.StatusCode);
    }

    [Fact]
    public async Task MultiOrg_OtpLogin_Requires_ServerDriven_Selection()
    {
        await TestDatabaseSetup.ResetAsync();
        var (user, _, _) = await RegisterConfirmAsync(Anonymous, $"m{Guid.NewGuid():N}");
        var orgA = await CreateOrgAsync(await LoginClientAsync(user), "OTP Lab A");
        var authed = await LoginClientAsync(user, orgA);
        var orgB = await CreateOrgAsync(authed, "OTP Lab B");
        await LinkMobileAsync(authed, Mobile, ValidCode);

        using var loginReq = await Anonymous.PostAsJsonAsync("/api/v1/auth/otp/request",
            new { mobile = Mobile, nationalCode = ValidCode, purpose = "login" });
        Assert.Equal(HttpStatusCode.OK, loginReq.StatusCode);
        using var noOrg = await Anonymous.PostAsJsonAsync("/api/v1/auth/otp/verify",
            new { mobile = Mobile, nationalCode = ValidCode, code = CodeFor(MobileE164), organizationId = (Guid?)null });
        Assert.Equal(HttpStatusCode.OK, noOrg.StatusCode);
        var body = await noOrg.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(body.GetProperty("requiresSelection").GetBoolean());
        Assert.Equal(2, body.GetProperty("memberships").GetArrayLength());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("tokens").ValueKind);

        // Another org's id is not silently accepted.
        using var loginReq2 = await Anonymous.PostAsJsonAsync("/api/v1/auth/otp/request",
            new { mobile = Mobile, nationalCode = ValidCode, purpose = "login" });
        Assert.Equal(HttpStatusCode.OK, loginReq2.StatusCode);
        using var other = await Anonymous.PostAsJsonAsync("/api/v1/auth/otp/verify",
            new { mobile = Mobile, nationalCode = ValidCode, code = CodeFor(MobileE164), organizationId = (Guid?)Guid.NewGuid() });
        Assert.Equal(HttpStatusCode.Forbidden, other.StatusCode);
        _ = orgA; _ = orgB;
    }

    [Fact]
    public async Task UnknownMobile_Request200_Verify401_NoEnumeration()
    {
        await TestDatabaseSetup.ResetAsync();
        using var req = await Anonymous.PostAsJsonAsync("/api/v1/auth/otp/request",
            new { mobile = "09120000099", nationalCode = ValidCode, purpose = "login" });
        Assert.Equal(HttpStatusCode.OK, req.StatusCode); // no account signal

        using var verifyUnknown = await Anonymous.PostAsJsonAsync("/api/v1/auth/otp/verify",
            new { mobile = "09120000099", nationalCode = ValidCode, code = "000000", organizationId = (Guid?)null });
        Assert.Equal(HttpStatusCode.Unauthorized, verifyUnknown.StatusCode);
        var unknownCode = await FailCodeAsync(verifyUnknown);

        // Bound account, wrong code: identical shape + identical code.
        var (user, _, _) = await RegisterConfirmAsync(Anonymous, $"e{Guid.NewGuid():N}");
        var orgId = await CreateOrgAsync(await LoginClientAsync(user), "OTP Enum Lab");
        var authed = await LoginClientAsync(user, orgId);
        await LinkMobileAsync(authed, Mobile2, ValidCode2);
        using var verifyWrong = await Anonymous.PostAsJsonAsync("/api/v1/auth/otp/verify",
            new { mobile = Mobile2, nationalCode = ValidCode2, code = "000000", organizationId = (Guid?)null });
        Assert.Equal(HttpStatusCode.Unauthorized, verifyWrong.StatusCode);
        Assert.Equal(unknownCode, await FailCodeAsync(verifyWrong));
        Assert.Equal("authentication.failed", unknownCode);
    }

    [Fact]
    public async Task InvalidInputs_Are_422_Without_Account_Signals()
    {
        await TestDatabaseSetup.ResetAsync();
        async Task<HttpStatusCode> RequestStatus(object dto)
        {
            using var res = await Anonymous.PostAsJsonAsync("/api/v1/auth/otp/request", dto);
            return res.StatusCode;
        }
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await RequestStatus(new { mobile = "not-a-number", nationalCode = ValidCode, purpose = "login" }));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await RequestStatus(new { mobile = Mobile, nationalCode = "1111111111", purpose = "login" }));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await RequestStatus(new { mobile = Mobile, nationalCode = "1234567890", purpose = "login" }));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await RequestStatus(new { mobile = Mobile, nationalCode = ValidCode, purpose = "recovery" }));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await RequestStatus(new { mobile = Mobile, nationalCode = ValidCode, purpose = "" }));
        // Verify path with mismatched national code stays a uniform 401, not 422.
        using var verify = await Anonymous.PostAsJsonAsync("/api/v1/auth/otp/verify",
            new { mobile = Mobile, nationalCode = "1111111111", code = "000000", organizationId = (Guid?)null });
        Assert.Equal(HttpStatusCode.Unauthorized, verify.StatusCode);
    }

    [Fact]
    public async Task Verify_BeforeLink_Cannot_Login()
    {
        await TestDatabaseSetup.ResetAsync();
        var (user, _, _) = await RegisterConfirmAsync(Anonymous, $"u{Guid.NewGuid():N}");
        var authed = await LoginClientAsync(user);
        await CreateOrgAsync(authed, "OTP Unlinked Lab");
        using var req = await Anonymous.PostAsJsonAsync("/api/v1/auth/otp/request",
            new { mobile = Mobile, nationalCode = ValidCode, purpose = "login" });
        Assert.Equal(HttpStatusCode.OK, req.StatusCode); // challenge exists, account does not
        using var verify = await Anonymous.PostAsJsonAsync("/api/v1/auth/otp/verify",
            new { mobile = Mobile, nationalCode = ValidCode, code = CodeFor(MobileE164), organizationId = (Guid?)null });
        Assert.Equal(HttpStatusCode.Unauthorized, verify.StatusCode);
        Assert.Equal("authentication.failed", await FailCodeAsync(verify));
    }

    [Fact]
    public async Task DuplicateMobile_Link_Conflicts_Without_Leaking_Ownership()
    {
        await TestDatabaseSetup.ResetAsync();
        var (userA, _, _) = await RegisterConfirmAsync(Anonymous, $"a{Guid.NewGuid():N}");
        var orgA = await CreateOrgAsync(await LoginClientAsync(userA), "OTP Dup A");
        await LinkMobileAsync(await LoginClientAsync(userA, orgA), Mobile, ValidCode);

        var (userB, _, _) = await RegisterConfirmAsync(Anonymous, $"b{Guid.NewGuid():N}");
        var orgB = await CreateOrgAsync(await LoginClientAsync(userB), "OTP Dup B");
        var authedB = await LoginClientAsync(userB, orgB);
        using var req = await Anonymous.PostAsJsonAsync("/api/v1/auth/otp/request",
            new { mobile = Mobile, nationalCode = ValidCode2, purpose = "link" });
        Assert.Equal(HttpStatusCode.OK, req.StatusCode);
        using var link = await authedB.PostAsJsonAsync("/api/v1/auth/otp/link",
            new { mobile = Mobile, nationalCode = ValidCode2, code = CodeFor(MobileE164) });
        Assert.Equal(HttpStatusCode.Conflict, link.StatusCode);
        var code = await FailCodeAsync(link);
        Assert.Equal("conflict", code);
    }

    [Fact]
    public async Task Concurrent_Verify_SingleConsume_Holds()
    {
        await TestDatabaseSetup.ResetAsync();
        var pepper = "test-only-pepper-min-16-chars-0123456789abcdef";
        var options = new DentalLab.Application.Identity.OtpOptions { CodePepper = "test-only-otp-pepper-min-16-chars-0123456789", NationalCodePepper = pepper };
        using var arrangeDb = TestServices.NewDbContext(new DentalLab.Infrastructure.Tenancy.AsyncLocalTenantScope());
        var arrangeQueue = new CaptureDeliveryQueue();
        var arrangeClock = new TestClock(DateTimeOffset.UtcNow);
        var arrangeSvc = new DentalLab.Application.Identity.OtpService(
            new DentalLab.Infrastructure.Identity.Stores.EfOtpChallengeStore(arrangeDb),
            new DentalLab.Infrastructure.Identity.Stores.EfUnitOfWork(arrangeDb),
            arrangeQueue, new AllowDeliveryGate(), new AllowDeliveryThrottle(), arrangeClock, options);
        Assert.True((await arrangeSvc.RequestAsync(Mobile, "login")).IsSuccess);
        var code = arrangeQueue.LastCodeFor(MobileE164);
        Assert.NotNull(code);

        // Two "simultaneous" requests on independent contexts: exactly one wins.
        var clock = new TestClock(arrangeClock.UtcNow);
        var dbA = TestServices.NewDbContext(new DentalLab.Infrastructure.Tenancy.AsyncLocalTenantScope());
        var dbB = TestServices.NewDbContext(new DentalLab.Infrastructure.Tenancy.AsyncLocalTenantScope());
        var svcA = new DentalLab.Application.Identity.OtpService(
            new DentalLab.Infrastructure.Identity.Stores.EfOtpChallengeStore(dbA),
            new DentalLab.Infrastructure.Identity.Stores.EfUnitOfWork(dbA),
            arrangeQueue, new AllowDeliveryGate(), new AllowDeliveryThrottle(), clock, options);
        var svcB = new DentalLab.Application.Identity.OtpService(
            new DentalLab.Infrastructure.Identity.Stores.EfOtpChallengeStore(dbB),
            new DentalLab.Infrastructure.Identity.Stores.EfUnitOfWork(dbB),
            arrangeQueue, new AllowDeliveryGate(), new AllowDeliveryThrottle(), clock, options);
        var results = await Task.WhenAll(
            svcA.VerifyAsync(Mobile, "login", code!),
            svcB.VerifyAsync(Mobile, "login", code!));
        Assert.Equal(1, results.Count(r => r.IsSuccess));
        Assert.Equal(1, results.Count(r => r.IsFailure));
        await dbA.DisposeAsync();
        await dbB.DisposeAsync();
        await arrangeDb.DisposeAsync();
    }

    private sealed class TestClock(DateTimeOffset now) : DentalLab.Domain.Common.IClock
    {
        public DateTimeOffset UtcNow { get; set; } = now;
    }

    [Fact]
    public async Task RateLimit_Policies_Are_Wired_Per_Endpoint()
    {
        var source = _factory.Services.GetRequiredService<EndpointDataSource>();
        string? PolicyFor(string route)
        {
            var endpoint = source.Endpoints.OfType<RouteEndpoint>()
                .FirstOrDefault(e => string.Equals(e.RoutePattern.RawText, route, StringComparison.Ordinal));
            Assert.NotNull(endpoint);
            return endpoint!.Metadata.OfType<Microsoft.AspNetCore.RateLimiting.EnableRateLimitingAttribute>()
                .SingleOrDefault()?.PolicyName;
        }
        Assert.Equal("auth-register", PolicyFor("/api/v1/auth/otp/request"));
        Assert.Equal("auth-login", PolicyFor("/api/v1/auth/otp/verify"));
        Assert.Equal("auth-login", PolicyFor("/api/v1/auth/otp/link"));
        await Task.CompletedTask;
    }
}

/// <summary>Production-env factory: no SMS provider anywhere → OTP must fail closed (503).</summary>
[Collection("database")]
public sealed class M36OtpFailClosedTests : IClassFixture<TestDatabase>
{
    private sealed class NoSmsFactory : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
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

    [Fact]
    public async Task OtpRequest_Without_Provider_Fails_Closed_503()
    {
        await TestDatabaseSetup.ResetAsync();
        using var factory = new NoSmsFactory();
        using var client = factory.CreateClient();
        using var res = await client.PostAsJsonAsync("/api/v1/auth/otp/request",
            new { mobile = "09120000010", nationalCode = "1234567891", purpose = "login" });
        Assert.Equal(HttpStatusCode.ServiceUnavailable, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("dependency-unavailable", body.GetProperty("code").GetString());
    }

    private sealed class NoPepperFactory : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Production");
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = TestServices.TestConnectionString,
                ["Jwt:Issuer"] = "dentallab-test",
                ["Jwt:Audience"] = "dentallab-api-test",
                ["Jwt:SigningKey"] = "test-only-signing-key-min-32-chars-0123456789abcdef",
                ["Jwt:AccessMinutes"] = "15",
                ["Membership:InvitationTtlDays"] = "7"
            }));
        }
    }

    [Fact]
    public void Production_Without_Pepper_Fails_Fast_At_Startup()
    {
        using var factory = new NoPepperFactory();
        var ex = Assert.ThrowsAny<Exception>(() => factory.CreateClient());
        Assert.Contains("NationalCodePepper", ex.ToString());
    }

    [Fact]
    public void Invalid_RateLimit_Config_Fails_Fast_At_Startup()
    {
        using var factory = new InvalidLimitsFactory();
        var ex = Assert.ThrowsAny<Exception>(() => factory.CreateClient());
        Assert.Contains("LoginPerMinute", ex.ToString());
    }

    private sealed class InvalidLimitsFactory : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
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
                ["RateLimit:LoginPerMinute"] = "0"
            }));
        }
    }
}
