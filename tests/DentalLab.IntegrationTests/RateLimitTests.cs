// M06: rate-limit acceptance (AUD-007). Proves 429 problem+json + Retry-After against the REAL
// default configuration (120/min login). The limiter partitions per client IP, so this test uses
// its OWN host: sharing the suite-wide WAF let other tests' logins consume the same window and
// tripped 429 early (a non-reproducing suite flake — fixed here rather than by loosening limits).

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class RateLimitTests : IClassFixture<TestDatabase>
{
    public RateLimitTests(TestDatabase database) => _ = database;

    [Fact]
    public async Task Login_Burst_Beyond_Default_Limit_Is_429_With_Problem_Contract()
    {
        await TestDatabaseSetup.ResetAsync();
        using var factory = new ApiFactory();
        var client = factory.CreateClient();

        HttpStatusCode last = HttpStatusCode.OK;
        // Default login budget is 120/min: the first 120 are rejected as 401 (bad credentials),
        // the 121st is rejected by the limiter itself.
        for (var i = 0; i < 121; i++)
        {
            using var response = await client.PostAsJsonAsync("/api/v1/auth/login",
                new { userOrEmail = "nobody@lab.test", password = "WrongPass123!", organizationId = (Guid?)null });
            last = response.StatusCode;
            if (i < 120) Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
        Assert.Equal((HttpStatusCode)429, last);

        using var probe = await client.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = "nobody@lab.test", password = "WrongPass123!", organizationId = (Guid?)null });
        Assert.Equal((HttpStatusCode)429, probe.StatusCode);
        Assert.True(probe.Headers.Contains("Retry-After"));
        var body = await probe.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("rate-limited", body.GetProperty("code").GetString());
        Assert.False(string.IsNullOrWhiteSpace(body.GetProperty("correlationId").GetString()));
    }
}
