// M36 OTP rate-limit proof (Phase 1): real HTTP 429 from the middleware —
// not just endpoint metadata. A dedicated factory with a tiny fixed window
// (2 req/min per policy) keeps the test deterministic and isolated from every
// other suite (the limiter is host-scoped; sharing a factory would flake).

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class M36OtpRateLimitTests : IClassFixture<TestDatabase>
{
    private sealed class TinyWindowFactory : WebApplicationFactory<Program>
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
                ["RateLimit:LoginPerMinute"] = "2",
                ["RateLimit:RegisterPerMinute"] = "2"
            }));
            builder.ConfigureServices(services =>
            {
                services.AddSingleton<CaptureSmsSender>();
                var descriptor = services.FirstOrDefault(d =>
                    d.ServiceType == typeof(DentalLab.Application.Identity.Ports.ISmsSender));
                if (descriptor is not null) services.Remove(descriptor);
                services.AddSingleton<DentalLab.Application.Identity.Ports.ISmsSender>(
                    sp => sp.GetRequiredService<CaptureSmsSender>());
            });
        }
    }

    private static async Task<HttpStatusCode> PostOtpRequest(HttpClient client, string mobile) =>
        (await client.PostAsJsonAsync("/api/v1/auth/otp/request",
            new { mobile, nationalCode = "1234567891", purpose = "login" })).StatusCode;

    private static async Task<HttpStatusCode> PostOtpVerify(HttpClient client, string mobile) =>
        (await client.PostAsJsonAsync("/api/v1/auth/otp/verify",
            new { mobile, nationalCode = "1234567891", code = "000000", organizationId = (Guid?)null })).StatusCode;

    [Fact]
    public async Task OtpRequest_RegisterPolicy_Rejects_Third_Request_With_429()
    {
        await TestDatabaseSetup.ResetAsync();
        using var factory = new TinyWindowFactory();
        using var client = factory.CreateClient();
        // First two pass the middleware (200: challenge created regardless of account).
        Assert.Equal(HttpStatusCode.OK, await PostOtpRequest(client, "09120000031"));
        Assert.Equal(HttpStatusCode.OK, await PostOtpRequest(client, "09120000032"));
        // Third request inside the same fixed window is rejected by the middleware.
        using var rejected = await client.PostAsJsonAsync("/api/v1/auth/otp/request",
            new { mobile = "09120000033", nationalCode = "1234567891", purpose = "login" });
        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
        var body = await rejected.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("rate-limited", body.GetProperty("code").GetString());
        Assert.True(rejected.Headers.Contains("Retry-After"));
    }

    [Fact]
    public async Task OtpVerify_LoginPolicy_Rejects_Third_Request_With_429()    {
        await TestDatabaseSetup.ResetAsync();
        using var factory = new TinyWindowFactory();
        using var client = factory.CreateClient();
        // Wrong code on unknown mobiles: passes the limiter, fails auth (uniform 401).
        Assert.Equal(HttpStatusCode.Unauthorized, await PostOtpVerify(client, "09120000034"));
        Assert.Equal(HttpStatusCode.Unauthorized, await PostOtpVerify(client, "09120000035"));
        // Third verify in the window never reaches the handler: 429, shared Login bucket.
        Assert.Equal(HttpStatusCode.TooManyRequests, await PostOtpVerify(client, "09120000036"));
        // The /otp/link endpoint shares the Login policy bucket, so it is throttled too —
        // proving the policy wiring, not just one route.
        using var link = await client.PostAsJsonAsync("/api/v1/auth/otp/link",
            new { mobile = "09120000034", nationalCode = "1234567891", code = "000000" });
        Assert.Equal(HttpStatusCode.TooManyRequests, link.StatusCode);
    }
}
