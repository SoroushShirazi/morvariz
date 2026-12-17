// M36-remediation (P1): refresh token must live ONLY in the HttpOnly cookie —
// never in JSON bodies, web storage, or URLs — and cookie-authenticated mutations
// must enforce antiforgery. Real WAF host + real middleware (no shortcuts).

using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class M36CookieSessionTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private readonly ApiFactory _factory;

    public M36CookieSessionTests(ApiFactory factory, TestDatabase database)
    {
        _factory = factory;
        _ = database;
    }

    private sealed class Jar
    {
        private readonly Dictionary<string, string> _cookies = new(StringComparer.OrdinalIgnoreCase);
        public void StoreRaw(string setCookieHeader)
        {
            // ASP.NET Core URL-encodes cookie values on the wire (e.g. base64 '+'/'/'/'=').
            // Decode once here so hashing/comparisons use the RAW token, exactly as the
            // server sees it after its own request-side decoding.
            var semi = setCookieHeader.IndexOf(';');
            var pair = semi < 0 ? setCookieHeader : setCookieHeader[..semi];
            var eq = pair.IndexOf('=');
            if (eq > 0) _cookies[pair[..eq].Trim()] = Uri.UnescapeDataString(pair[(eq + 1)..].Trim());
        }
        public void Store(HttpResponseMessage res)
        {
            if (!res.Headers.TryGetValues("Set-Cookie", out var values)) return;
            foreach (var v in values) StoreRaw(v);
        }
        public void Apply(HttpRequestMessage req)
        {
            if (_cookies.Count == 0) return;
            req.Headers.Add("Cookie", string.Join("; ", _cookies.Select(kv => $"{kv.Key}={kv.Value}")));
        }
        public void MergeFrom(Jar other)
        {
            foreach (var kv in other._cookies) _cookies[kv.Key] = kv.Value;
        }
        public string? Get(string name) => _cookies.TryGetValue(name, out var v) ? v : null;
    }

    private async Task<(string User, string Email)> RegisterConfirmAsync(HttpClient client, string tag, TestMailBox? mailBox = null)
    {
        var user = $"ck-{tag}";
        var email = $"ck-{tag}@lab.test";
        var reg = await client.PostAsJsonAsync("/api/v1/auth/register",
            new { userName = user, email, password = Pw });
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);
        var userId = (await reg.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("userId").GetGuid();
        var token = (mailBox ?? _factory.MailBox).GetToken("confirm", email);
        var confirm = await client.PostAsJsonAsync("/api/v1/auth/email/confirm",
            new { userId = userId.ToString(), token });
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);
        return (user, email);
    }

    private async Task<Guid> CreateOrgAsync(HttpClient client, string name)
    {
        var res = await client.PostAsJsonAsync("/api/v1/orgs",
            new { legalName = name, timeZone = "UTC" });
        res.EnsureSuccessStatusCode();
        return (await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("orgId").GetGuid();
    }

    private async Task<(HttpResponseMessage Res, Jar Jar)> LoginAsync(HttpClient client, string user)
    {
        var jar = new Jar();
        // Memberless first (fresh account), then create the org, then log in WITH the
        // org for full tokens — the refresh cookie is only issued for full sessions.
        var prelim = await client.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = user, password = Pw, organizationId = (Guid?)null });
        prelim.EnsureSuccessStatusCode();
        var prelimBody = await prelim.Content.ReadFromJsonAsync<JsonElement>();
        var memberless = prelimBody.GetProperty("tokens").GetProperty("accessToken").GetString()!;
        using var orgClient = AnonymousClient();
        orgClient.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", memberless);
        var orgId = await CreateOrgAsync(orgClient, $"Cookie Lab {Guid.NewGuid():N}");
        var res = await client.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = user, password = Pw, organizationId = (Guid?)orgId });
        jar.Store(res);
        return (res, jar);
    }

    private async Task<(string RequestToken, Jar Jar)> CsrfAsync(HttpClient client)
    {
        var jar = new Jar();
        var res = await client.GetAsync("/api/v1/auth/csrf");
        jar.Store(res);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        return (body.GetProperty("requestToken").GetString()!, jar);
    }

    private static HttpRequestMessage Post(string url, Jar jar, string? csrf)
    {
        var req = new HttpRequestMessage(HttpMethod.Post, url) { Content = new StringContent("{}", Encoding.UTF8, "application/json") };
        jar.Apply(req);
        if (csrf is not null) req.Headers.Add("RequestVerificationToken", csrf);
        return req;
    }

    private static Jar Combined(params Jar[] jars)
    {
        var jar = new Jar();
        foreach (var j in jars) jar.MergeFrom(j);
        return jar;
    }

    private HttpClient AnonymousClient() =>
        _factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

    [Fact]
    public async Task Login_Sets_HttpOnly_Cookie_And_No_Refresh_In_Body()
    {
        await TestDatabaseSetup.ResetAsync();
        using var client = AnonymousClient();
        var (user, _) = await RegisterConfirmAsync(client, $"c{Guid.NewGuid():N}");
        var (login, _) = await LoginAsync(client, user);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        // Refresh credential travels ONLY as a cookie (HttpOnly, Strict, auth path).
        var setCookies = login.Headers.GetValues("Set-Cookie").ToList();
        var refresh = setCookies.SingleOrDefault(h => h.StartsWith("dl.refresh=", StringComparison.Ordinal));
        Assert.NotNull(refresh);
        Assert.Contains("httponly", refresh!, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", refresh!.Replace(" ", ""), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/api/v1/auth", refresh!.Replace(" ", ""), StringComparison.OrdinalIgnoreCase);

        // And NEVER in the JSON body.
        var body = await login.Content.ReadAsStringAsync();
        Assert.DoesNotContain("refreshToken", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("refresh_token", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Refresh_Rotates_Via_Cookie_And_Old_Cookie_Dies()
    {
        await TestDatabaseSetup.ResetAsync();
        using var client = AnonymousClient();
        var (user, _) = await RegisterConfirmAsync(client, $"r{Guid.NewGuid():N}");
        var (loginRes, loginJar) = await LoginAsync(client, user);
        Assert.Equal(HttpStatusCode.OK, loginRes.StatusCode);
        var firstCookie = loginJar.Get("dl.refresh");
        Assert.False(string.IsNullOrEmpty(firstCookie));

        var (csrf, csrfJar) = await CsrfAsync(client);
        var jar = Combined(loginJar, csrfJar);
        using var rotated = await client.SendAsync(Post("/api/v1/auth/refresh", jar, csrf));
        Assert.Equal(HttpStatusCode.OK, rotated.StatusCode);
        using (var dbm = TestServices.NewDbContext(new DentalLab.Infrastructure.Tenancy.AsyncLocalTenantScope()))
        {
            var mid = await dbm.RefreshTokens.IgnoreQueryFilters().ToListAsync();
            var midDetail = $"after-rotation rows={mid.Count} revoked=[{string.Join(",", mid.Select(r => r.RevokedAtUtc.HasValue ? "R" : "L"))}]";
            Assert.True(mid.Any(r => r.TokenHash == Sha256Of(firstCookie!) && r.RevokedAtUtc.HasValue), "mid: " + midDetail);
        }
        var rotatedBody = await rotated.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(rotatedBody.TryGetProperty("accessToken", out _));
        Assert.False(rotatedBody.TryGetProperty("refreshToken", out _));
        jar.Store(rotated);
        var secondCookie = jar.Get("dl.refresh");
        Assert.NotNull(secondCookie);
        Assert.NotEqual(firstCookie, secondCookie);

        // Replaying the consumed cookie fails (reuse → family revoked), and even the
        // rotated successor is dead afterwards: exactly-once rotation, fail closed.
        var staleJar = Combined(new Jar());
        staleJar.StoreRaw($"dl.refresh={firstCookie}");
        staleJar.MergeFrom(csrfJar);
        var staleReq = Post("/api/v1/auth/refresh", staleJar, csrf);
        var sentCookie = staleReq.Headers.TryGetValues("Cookie", out var cvs) ? string.Join("|", cvs) : "<none>";
        using var replay = await client.SendAsync(staleReq);
        var replayBody = await replay.Content.ReadAsStringAsync();
        using (var db = TestServices.NewDbContext(new DentalLab.Infrastructure.Tenancy.AsyncLocalTenantScope()))
        {
            var rows = await db.RefreshTokens.IgnoreQueryFilters().ToListAsync();
            var detail = $"status={replay.StatusCode} rows={rows.Count} revoked=[{string.Join(",", rows.Select(r => r.RevokedAtUtc.HasValue ? "R" : "L"))}] sent=[{sentCookie.Substring(0, Math.Min(90, sentCookie.Length))}] body={replayBody.Substring(0, Math.Min(120, replayBody.Length))}";
            Assert.True(replay.StatusCode == HttpStatusCode.Unauthorized, detail);
        }

        var winnerJar = Combined(new Jar());
        winnerJar.StoreRaw($"dl.refresh={secondCookie}");
        winnerJar.MergeFrom(csrfJar);
        using var afterRevoke = await client.SendAsync(Post("/api/v1/auth/refresh", winnerJar, csrf));
        Assert.Equal(HttpStatusCode.Unauthorized, afterRevoke.StatusCode);
    }

    private static string Sha256Of(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    [Fact]
    public async Task Rotation_Marks_Old_Row_Revoked_At_Rest()
    {
        await TestDatabaseSetup.ResetAsync();
        using var client = AnonymousClient();
        var (user, _) = await RegisterConfirmAsync(client, $"d{Guid.NewGuid():N}");
        var (loginRes, loginJar) = await LoginAsync(client, user);
        Assert.Equal(HttpStatusCode.OK, loginRes.StatusCode);
        var firstCookie = loginJar.Get("dl.refresh");
        Assert.False(string.IsNullOrEmpty(firstCookie));
        using (var db = TestServices.NewDbContext(new DentalLab.Infrastructure.Tenancy.AsyncLocalTenantScope()))
        {
            var rows = await db.RefreshTokens.IgnoreQueryFilters().ToListAsync();
            Assert.True(rows.Any(r => r.TokenHash == Sha256Of(firstCookie!) && !r.RevokedAtUtc.HasValue));
        }
        var (csrf, csrfJar) = await CsrfAsync(client);
        var jar = Combined(loginJar, csrfJar);
        using var rotated = await client.SendAsync(Post("/api/v1/auth/refresh", jar, csrf));
        Assert.Equal(HttpStatusCode.OK, rotated.StatusCode);
        using (var db = TestServices.NewDbContext(new DentalLab.Infrastructure.Tenancy.AsyncLocalTenantScope()))
        {
            var rows = await db.RefreshTokens.IgnoreQueryFilters().ToListAsync();
            var oldRow = rows.Single(r => r.TokenHash == Sha256Of(firstCookie!));
            Assert.NotNull(oldRow.RevokedAtUtc);
        }
    }

    [Fact]
    public async Task Concurrent_Refresh_Exactly_One_Wins()
    {
        await TestDatabaseSetup.ResetAsync();
        using var client = AnonymousClient();
        var (user, _) = await RegisterConfirmAsync(client, $"cc{Guid.NewGuid():N}");
        var (loginRes, loginJar) = await LoginAsync(client, user);
        Assert.Equal(HttpStatusCode.OK, loginRes.StatusCode);
        var (csrf, csrfJar) = await CsrfAsync(client);
        var firstCookie = loginJar.Get("dl.refresh");
        Assert.False(string.IsNullOrEmpty(firstCookie));

        Jar Fork() => Combined(loginJar, csrfJar);
        var results = await Task.WhenAll(
            client.SendAsync(Post("/api/v1/auth/refresh", Fork(), csrf)),
            client.SendAsync(Post("/api/v1/auth/refresh", Fork(), csrf)));

        var statuses = string.Join(",", results.Select(r => (int)r.StatusCode));
        // A lost rotation race is a typed 401, never a 500 from the audit save.
        Assert.DoesNotContain(results, r => (int)r.StatusCode >= 500);
        Assert.Equal(1, results.Count(r => r.StatusCode == HttpStatusCode.OK));
        var denied = results.Single(r => r.StatusCode == HttpStatusCode.Unauthorized);
        var problem = await denied.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("authentication.failed", problem.GetProperty("code").GetString());

        using var db = TestServices.NewDbContext(new DentalLab.Infrastructure.Tenancy.AsyncLocalTenantScope());
        var rows = await db.RefreshTokens.IgnoreQueryFilters().ToListAsync();
        var detail = $"statuses=[{statuses}] rows={rows.Count} revoked=[{string.Join(",", rows.Select(r => r.RevokedAtUtc.HasValue ? "R" : "L"))}]";
        Assert.True(rows.Any(r => r.TokenHash == Sha256Of(firstCookie!)), detail);
        // The replay revokes the whole family exactly once: no row is left live.
        Assert.All(rows, r => Assert.True(r.RevokedAtUtc.HasValue, detail));
        Assert.Equal(rows.Count, rows.Select(r => r.Id).Distinct().Count());
    }

    [Fact]
    public async Task Logout_Clears_Cookie_And_Revokes_Family()
    {
        await TestDatabaseSetup.ResetAsync();
        using var client = AnonymousClient();
        var (user, _) = await RegisterConfirmAsync(client, $"l{Guid.NewGuid():N}");
        var (loginRes, loginJar) = await LoginAsync(client, user);
        Assert.Equal(HttpStatusCode.OK, loginRes.StatusCode);
        var (csrf, csrfJar) = await CsrfAsync(client);

        var jar = Combined(loginJar, csrfJar);
        using var logout = await client.SendAsync(Post("/api/v1/auth/logout", jar, csrf));
        Assert.Equal(HttpStatusCode.OK, logout.StatusCode);
        var cleared = logout.Headers.GetValues("Set-Cookie")
            .FirstOrDefault(h => h.StartsWith("dl.refresh=", StringComparison.Ordinal));
        Assert.NotNull(cleared);
        Assert.Contains("expires=", cleared!.ToLowerInvariant());

        using var after = await client.SendAsync(Post("/api/v1/auth/refresh", jar, csrf));
        Assert.Equal(HttpStatusCode.Unauthorized, after.StatusCode);
    }

    [Fact]
    public async Task Refresh_Without_Csrf_Is_Rejected()
    {
        await TestDatabaseSetup.ResetAsync();
        using var client = AnonymousClient();
        var (user, _) = await RegisterConfirmAsync(client, $"x{Guid.NewGuid():N}");
        var (loginRes, loginJar) = await LoginAsync(client, user);
        Assert.Equal(HttpStatusCode.OK, loginRes.StatusCode);

        // Valid cookie but no antiforgery materials at all → 422, never auth-adjacent.
        using var noCsrf = await client.SendAsync(Post("/api/v1/auth/refresh", loginJar, null));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, noCsrf.StatusCode);

        // Wrong request token (right cookie) → 422 as well.
        var (_, csrfJar) = await CsrfAsync(client);
        using var badToken = await client.SendAsync(
            Post("/api/v1/auth/refresh", Combined(loginJar, csrfJar), "bogus-token"));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, badToken.StatusCode);
    }

    [Fact]
    public async Task Missing_Cookie_Is_Unauthorized_Not_Enumeration()
    {
        await TestDatabaseSetup.ResetAsync();
        using var client = AnonymousClient();
        var (csrf, csrfJar) = await CsrfAsync(client);
        using var res = await client.SendAsync(Post("/api/v1/auth/refresh", csrfJar, csrf));
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("authentication.failed", body.GetProperty("code").GetString());
    }

    [Theory]
    [InlineData("absent")]
    [InlineData("malformed")]
    public async Task Protected_Endpoint_Rejects_Missing_And_Malformed_Tokens(string kind)
    {
        await TestDatabaseSetup.ResetAsync();
        using var client = AnonymousClient();
        using var req = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/orgs/{Guid.NewGuid()}/members");
        if (kind == "malformed")
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "not-a-jwt");
        using var res = await client.SendAsync(req);
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task Protected_Endpoint_Rejects_Forged_Expired_WrongIssuer_Tokens()
    {
        await TestDatabaseSetup.ResetAsync();
        using var client = AnonymousClient();
        const string key = "test-only-signing-key-min-32-chars-0123456789abcdef";
        var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key));

        string Mint(DateTime? expires, DateTime? notBefore, string? issuer, string? audience, string? alg, bool tamper)
        {
            var handler = new JwtSecurityTokenHandler();
            var descriptor = new SecurityTokenDescriptor
            {
                Subject = new ClaimsIdentity([new Claim(JwtRegisteredClaimNames.Sub, Guid.NewGuid().ToString())]),
                Expires = expires,
                Audience = audience,
                SigningCredentials = new SigningCredentials(signingKey, alg ?? SecurityAlgorithms.HmacSha256),
            };
            if (notBefore.HasValue) descriptor.NotBefore = notBefore.Value;
            if (issuer is not null) descriptor.Issuer = issuer;
            var raw = handler.CreateEncodedJwt(descriptor);
            if (tamper) raw = raw[..^2] + (raw[^1] == 'A' ? 'B' : 'A');
            return raw;
        }

        string NoneAlg(DateTime expires)
        {
            var header = Convert.ToBase64String(Encoding.UTF8.GetBytes("{\"alg\":\"none\",\"typ\":\"JWT\"}"))
                .TrimEnd('=').Replace('+', '-').Replace('/', '_');
            var payload = Convert.ToBase64String(Encoding.UTF8.GetBytes(
                    $"{{\"sub\":\"{Guid.NewGuid()}\",\"exp\":{new DateTimeOffset(expires).ToUnixTimeSeconds()}}}"))
                .TrimEnd('=').Replace('+', '-').Replace('/', '_');
            return $"{header}.{payload}.";
        }

        async Task<HttpStatusCode> Probe(string bearer)
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/orgs/{Guid.NewGuid()}/members");
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
            using var res = await client.SendAsync(req);
            return res.StatusCode;
        }

        const string iss = "dentallab-test";
        const string aud = "dentallab-api-test";
        var now = DateTime.UtcNow;
        Assert.Equal(HttpStatusCode.Unauthorized, await Probe(Mint(now.AddMinutes(-10), now.AddMinutes(-20), iss, aud, null, false))); // expired
        Assert.Equal(HttpStatusCode.Unauthorized, await Probe(Mint(now.AddMinutes(10), null, iss, aud, null, true))); // tampered signature
        Assert.Equal(HttpStatusCode.Unauthorized, await Probe(Mint(now.AddMinutes(10), null, "evil-issuer", aud, null, false))); // issuer
        Assert.Equal(HttpStatusCode.Unauthorized, await Probe(Mint(now.AddMinutes(10), null, iss, "evil-aud", null, false))); // audience
        Assert.Equal(HttpStatusCode.Unauthorized, await Probe(Mint(now.AddMinutes(10), now.AddMinutes(5), iss, aud, null, false))); // future nbf
        Assert.Equal(HttpStatusCode.Unauthorized, await Probe(NoneAlg(now.AddMinutes(10)))); // alg=none
    }

    [Fact]
    public async Task Secure_Cookie_Flag_Is_Set_In_Production_Only()
    {
        await TestDatabaseSetup.ResetAsync();
        // Development/TestServer (this host): Secure must be absent (plain HTTP).
        using var devClient = AnonymousClient();
        var (devUser, _) = await RegisterConfirmAsync(devClient, $"s{Guid.NewGuid():N}");
        var (devLogin, _) = await LoginAsync(devClient, devUser);
        var devCookie = devLogin.Headers.GetValues("Set-Cookie")
            .Single(h => h.StartsWith("dl.refresh=", StringComparison.Ordinal));
        Assert.DoesNotContain("secure", devCookie, StringComparison.OrdinalIgnoreCase);

        // Production configuration: Secure must be present (browsers enforce it on HTTPS).
        using var prod = new ProdCookieFactory();
        using var prodClient = prod.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var (prodUser, _) = await RegisterConfirmAsync(prodClient, $"p{Guid.NewGuid():N}", prod.MailBox);
        var (prodLogin, _) = await LoginAsync(prodClient, prodUser);
        var prodCookie = prodLogin.Headers.GetValues("Set-Cookie")
            .Single(h => h.StartsWith("dl.refresh=", StringComparison.Ordinal));
        Assert.Contains("secure", prodCookie, StringComparison.OrdinalIgnoreCase);
    }

    private sealed class ProdCookieFactory : WebApplicationFactory<Program>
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
                // A Production host WITH a configured provider delivers: the
                // gate only fails closed when no provider exists. File keeps
                // tokens in-process for assertions (never real delivery).
                ["Smtp:Provider"] = "File"
            }));
            builder.ConfigureServices(services =>
            {
                services.AddSingleton<TestMailBox>();
                var descriptor = services.FirstOrDefault(d =>
                    d.ServiceType == typeof(DentalLab.Application.Identity.Ports.IUserTokenSender));
                if (descriptor is not null) services.Remove(descriptor);
                services.AddSingleton<DentalLab.Application.Identity.Ports.IUserTokenSender>(
                    sp => sp.GetRequiredService<TestMailBox>());
                // Same inline delivery shortcut as ApiFactory: the contract
                // under test is cookie flags, not the durable loop.
                var queueDescriptor = services.FirstOrDefault(d =>
                    d.ServiceType == typeof(DentalLab.Application.Delivery.IDeliveryQueue));
                if (queueDescriptor is not null) services.Remove(queueDescriptor);
                services.AddScoped<DentalLab.Application.Delivery.IDeliveryQueue, InlineDeliveryQueue>();
            });
        }

        public TestMailBox MailBox => Services.GetRequiredService<TestMailBox>();
    }
}
