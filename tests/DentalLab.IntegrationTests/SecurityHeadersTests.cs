// Security headers: every API response (including errors) must carry the
// baseline hardening headers. CSP/HSTS are intentionally NOT asserted here
// (deferred per-environment decisions, documented in the security report).

using System.Net;
using System.Net.Http.Json;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class SecurityHeadersTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private readonly ApiFactory _factory;

    public SecurityHeadersTests(ApiFactory factory, TestDatabase database)
    {
        _factory = factory;
        _ = database;
    }

    [Theory]
    [InlineData("/api/v1/info")]
    [InlineData("/api/v1/does-not-exist")]
    public async Task Responses_Carry_Security_Headers(string path)
    {
        await TestDatabaseSetup.ResetAsync();
        using var client = _factory.CreateClient();
        using var res = await client.GetAsync(path);
        Assert.True(res.Headers.Contains("X-Content-Type-Options"));
        Assert.Equal("nosniff", string.Join(",", res.Headers.GetValues("X-Content-Type-Options")));
        Assert.True(res.Headers.Contains("Referrer-Policy"));
        Assert.True(res.Headers.Contains("X-Frame-Options"));
        var contentHeaders = res.Content.Headers.Select(h => h.Key).ToList();
        _ = contentHeaders;
    }

    [Fact]
    public async Task Error_Responses_Also_Carry_Security_Headers()
    {
        await TestDatabaseSetup.ResetAsync();
        using var client = _factory.CreateClient();
        using var res = await client.PostAsJsonAsync("/api/v1/auth/otp/request",
            new { mobile = "not-a-number", nationalCode = "x", purpose = "login" });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, res.StatusCode);
        Assert.True(res.Headers.Contains("X-Content-Type-Options"));
        Assert.True(res.Headers.Contains("X-Frame-Options"));
    }
}
