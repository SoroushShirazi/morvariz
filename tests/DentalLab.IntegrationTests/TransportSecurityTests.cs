// W1-2 (transport security, P0) proofs.
//
// Three layers, deliberately separated so each claim is proven where it can be
// observed rather than mocked:
//   1. Real host (ApiFactory, Development): live health, no HSTS, no redirect,
//      CSP present on API responses, CORS fail-closed with no configured origin.
//   2. Minimal host with TestServer: the SAME pipeline helpers Program uses, so
//      production HSTS/redirect, forwarded-header trust (and its fail-closed
//      empty-allowlist behavior) and the named CORS policy are exercised for
//      real over HTTP without booting the full app for every case.
//   3. Pure option/CSP/limits validation: defaults, startup rejection, body-cap
//      derivation and CSP hashing of the served shell.

using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using DentalLab.Api.Configuration;
using DentalLab.Api.Middleware;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpsPolicy;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DentalLab.IntegrationTests;

// ---------------------------------------------------------------- real host ---

[Collection("database")]
public sealed class TransportSecurityTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private readonly ApiFactory _factory;

    public TransportSecurityTests(ApiFactory factory, TestDatabase database)
    {
        _factory = factory;
        _ = database;
    }

    private HttpClient NewClient() =>
        _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    [Fact]
    public async Task Health_live_is_200_over_development_http_without_hsts_or_redirect()
    {
        using var client = NewClient();
        using var response = await client.GetAsync("/health/live");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        // Development is loopback HTTP: HSTS must never be emitted (browsers would
        // pin the scheme and break plain-HTTP dev/e2e runs).
        Assert.False(response.Headers.Contains("Strict-Transport-Security"));
        // No HTTPS redirection in Development (nothing listens on TLS).
        Assert.Null(response.Headers.Location);
    }

    [Fact]
    public async Task Api_responses_carry_a_spa_compatible_content_security_policy()
    {
        using var client = NewClient();
        using var response = await client.GetAsync("/api/v1/info");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var policies = response.Headers.GetValues("Content-Security-Policy").ToArray();
        var policy = Assert.Single(policies);

        Assert.Contains("default-src 'self'", policy);
        Assert.Contains("object-src 'none'", policy);
        Assert.Contains("base-uri 'self'", policy);
        Assert.Contains("frame-ancestors 'self'", policy);
        Assert.Contains("connect-src 'self'", policy);

        // Script: no inline execution. Style: inline is required (Tailwind/React/GSAP).
        var scriptDirective = Directive(policy, "script-src");
        Assert.Equal("script-src 'self'", scriptDirective);
        Assert.DoesNotContain("'unsafe-inline'", scriptDirective);
        Assert.DoesNotContain("'unsafe-eval'", scriptDirective);
        Assert.Contains("'unsafe-inline'", Directive(policy, "style-src"));

        // Blob image previews and the authorized PDF preview iframe are real
        // features (frontend/src/components/ui.tsx); both must stay allowed.
        Assert.Equal("img-src 'self' data: blob:", Directive(policy, "img-src"));
        Assert.Equal("frame-src 'self' blob:", Directive(policy, "frame-src"));

        // Regression: the pre-existing baseline headers remain in place.
        Assert.Equal("nosniff", string.Join(",", response.Headers.GetValues("X-Content-Type-Options")));
        Assert.True(response.Headers.Contains("X-Frame-Options"));
        Assert.True(response.Headers.Contains("Referrer-Policy"));
    }

    [Fact]
    public async Task Cors_is_fail_closed_when_no_origin_is_configured()
    {
        using var client = NewClient();

        using var simple = new HttpRequestMessage(HttpMethod.Get, "/api/v1/info");
        simple.Headers.Add("Origin", "https://spa.example.test");
        using var response = await client.SendAsync(simple);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));

        using var preflight = new HttpRequestMessage(HttpMethod.Options, "/api/v1/info");
        preflight.Headers.Add("Origin", "https://spa.example.test");
        preflight.Headers.Add("Access-Control-Request-Method", "GET");
        using var preflightResponse = await client.SendAsync(preflight);

        Assert.False(preflightResponse.Headers.Contains("Access-Control-Allow-Origin"));
        Assert.NotEqual(HttpStatusCode.NoContent, preflightResponse.StatusCode);
    }

    private static string Directive(string policy, string name) =>
        policy.Split(';', StringSplitOptions.TrimEntries)
            .Single(directive => directive.StartsWith(name + " ", StringComparison.Ordinal));
}

// ----------------------------------------------------- minimal host (HTTP) ---

/// <summary>
/// Boots a production-shaped pipeline with only the transport helpers Program
/// calls, so middleware ORDER and gating are the real ones. TestServer has no
/// socket, so the peer address is set explicitly (loopback = the proxy we either
/// trust or do not) to exercise the forwarded-header attestation.
/// </summary>
internal sealed class TransportProbeHost : IAsyncDisposable
{
    private TransportProbeHost(WebApplication app, HttpClient client)
    {
        App = app;
        Client = client;
    }

    public WebApplication App { get; }
    public HttpClient Client { get; }

    public static async Task<TransportProbeHost> StartAsync(
        string environment,
        Dictionary<string, string?>? settings = null,
        bool directHttps = false)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = environment,
            ApplicationName = "Morvariz.TransportSecurity.Probe",
            ContentRootPath = AppContext.BaseDirectory,
            Args = []
        });
        builder.Logging.ClearProviders();
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(settings ?? new Dictionary<string, string?>());
        builder.Services.AddTransportSecurity(builder.Configuration, builder.Environment);
        // Make the TLS port knowable so UseHttpsRedirection is observable behind
        // TestServer (production knows it from its HTTPS listener or proxy port).
        builder.Services.Configure<HttpsRedirectionOptions>(options => options.HttpsPort = 443);

        var app = builder.Build();
        var transport = TransportSecurityConfiguration.Load(app.Configuration);

        app.Use((context, next) =>
        {
            context.Connection.RemoteIpAddress = IPAddress.Loopback;
            return next(context);
        });

        app.UseTransportForwardedHeaders(transport);
        app.UseTransportHsts(transport, app.Environment);
        app.UseTransportHttpsRedirection(transport, app.Environment);
        app.UseRouting();
        app.UseTransportCors(transport);
        app.MapGet("/probe", (HttpContext http) => Results.Json(new
        {
            scheme = http.Request.Scheme,
            host = http.Request.Host.Value,
            ip = http.Connection.RemoteIpAddress?.ToString()
        }));

        await app.StartAsync();

        var client = app.GetTestClient();
        client.BaseAddress = new Uri(directHttps ? "https://app.morvariz.test" : "http://app.morvariz.test");
        return new TransportProbeHost(app, client);
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await App.StopAsync();
        await App.DisposeAsync();
    }
}

public sealed class TransportSecurityPipelineTests
{
    private static async Task<HttpResponseMessage> GetProbeAsync(
        TransportProbeHost host,
        string scheme,
        Dictionary<string, string>? headers = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{scheme}://app.morvariz.test/probe");
        foreach (var (name, value) in headers ?? [])
            request.Headers.TryAddWithoutValidation(name, value);
        return await host.Client.SendAsync(request);
    }

    [Theory]
    [InlineData("Production")] // Environments.Production
    [InlineData("Staging")]
    public async Task Outside_development_https_emits_hsts_and_http_redirects(string environment)
    {
        await using var host = await TransportProbeHost.StartAsync(environment, directHttps: true);

        using var secure = await GetProbeAsync(host, "https");
        Assert.Equal(HttpStatusCode.OK, secure.StatusCode);
        var hsts = Assert.Single(secure.Headers.GetValues("Strict-Transport-Security"));
        // 180 days default; includeSubDomains is opt-in (operator commitment).
        Assert.Equal("max-age=15552000", hsts);

        using var plain = await GetProbeAsync(host, "http");
        Assert.Equal(HttpStatusCode.TemporaryRedirect, plain.StatusCode);
        Assert.Equal("https://app.morvariz.test/probe", plain.Headers.Location?.ToString());
    }

    [Fact]
    public async Task Development_never_emits_hsts_and_never_redirects()
    {
        await using var host = await TransportProbeHost.StartAsync(Environments.Development, directHttps: true);

        using var secure = await GetProbeAsync(host, "https");
        Assert.Equal(HttpStatusCode.OK, secure.StatusCode);
        Assert.False(secure.Headers.Contains("Strict-Transport-Security"));

        using var plain = await GetProbeAsync(host, "http");
        Assert.Equal(HttpStatusCode.OK, plain.StatusCode);
    }

    [Fact]
    public async Task Hsts_max_age_and_subdomains_follow_configuration()
    {
        await using var host = await TransportProbeHost.StartAsync(Environments.Production, new()
        {
            ["TransportSecurity:HstsMaxAgeDays"] = "365",
            ["TransportSecurity:HstsIncludeSubDomains"] = "true"
        }, directHttps: true);

        using var secure = await GetProbeAsync(host, "https");
        var hsts = Assert.Single(secure.Headers.GetValues("Strict-Transport-Security"));
        Assert.Equal("max-age=31536000; includeSubDomains", hsts);
    }

    [Fact]
    public async Task Forwarded_proto_is_ignored_when_forwarding_is_enabled_without_trust_anchors()
    {
        await using var host = await TransportProbeHost.StartAsync(Environments.Production, new()
        {
            ["TransportSecurity:ForwardedHeadersEnabled"] = "true"
            // No KnownProxies / KnownNetworks: fail-closed, headers must be ignored.
        });

        // A spoofed scheme must not suppress HTTPS redirection...
        using var plain = await GetProbeAsync(host, "http", new()
        {
            ["X-Forwarded-Proto"] = "https",
            ["X-Forwarded-For"] = "203.0.113.9"
        });
        Assert.Equal(HttpStatusCode.TemporaryRedirect, plain.StatusCode);

        // ...and a spoofed client IP must not replace the real peer.
        await using var permissive = await TransportProbeHost.StartAsync(Environments.Production, new()
        {
            ["TransportSecurity:ForwardedHeadersEnabled"] = "true",
            ["TransportSecurity:HttpsRedirectionEnabled"] = "false"
        }, directHttps: true);
        using var probe = await GetProbeAsync(permissive, "http", new()
        {
            ["X-Forwarded-Proto"] = "https",
            ["X-Forwarded-For"] = "203.0.113.9"
        });
        Assert.Equal(HttpStatusCode.OK, probe.StatusCode);
        var json = await probe.Content.ReadFromJsonAsync<ProbeJson>();
        Assert.Equal("http", json!.Scheme);
        Assert.Equal(IPAddress.Loopback.ToString(), json.Ip);
    }

    [Fact]
    public async Task Trusted_proxy_headers_apply_scheme_and_client_ip_but_never_host()
    {
        await using var host = await TransportProbeHost.StartAsync(Environments.Production, new()
        {
            ["TransportSecurity:ForwardedHeadersEnabled"] = "true",
            ["TransportSecurity:HttpsRedirectionEnabled"] = "false",
            ["TransportSecurity:KnownProxies:0"] = "127.0.0.1"
        }, directHttps: true);

        using var probe = await GetProbeAsync(host, "http", new()
        {
            ["X-Forwarded-Proto"] = "https",
            ["X-Forwarded-For"] = "203.0.113.9",
            // Host is deliberately NOT in ForwardedHeaders (absolute-link forgery).
            ["X-Forwarded-Host"] = "evil.example"
        });

        Assert.Equal(HttpStatusCode.OK, probe.StatusCode);
        var json = await probe.Content.ReadFromJsonAsync<ProbeJson>();
        Assert.Equal("https", json!.Scheme);
        Assert.Equal("203.0.113.9", json.Ip);
        Assert.Equal("app.morvariz.test", json.Host);
    }

    [Fact]
    public async Task Forward_limit_consumes_only_the_nearest_hop()
    {
        await using var host = await TransportProbeHost.StartAsync(Environments.Production, new()
        {
            ["TransportSecurity:ForwardedHeadersEnabled"] = "true",
            ["TransportSecurity:HttpsRedirectionEnabled"] = "false",
            ["TransportSecurity:KnownNetworks:0"] = "127.0.0.0/8",
            ["TransportSecurity:ForwardLimit"] = "1"
        }, directHttps: true);

        using var probe = await GetProbeAsync(host, "http", new()
        {
            // A client-supplied prefix sits to the LEFT of the real proxy hop.
            ["X-Forwarded-For"] = "198.51.100.7, 203.0.113.9",
            ["X-Forwarded-Proto"] = "https"
        });

        var json = await probe.Content.ReadFromJsonAsync<ProbeJson>();
        Assert.Equal("203.0.113.9", json!.Ip);
    }

    [Fact]
    public async Task Cors_policy_is_enabled_only_for_exact_configured_origins_with_credentials()
    {
        await using var host = await TransportProbeHost.StartAsync(Environments.Development, new()
        {
            // Operator-facing alias is the documented path.
            ["Cors:AllowedOrigins:0"] = "https://spa.morvariz.test"
        });

        using var allowed = new HttpRequestMessage(HttpMethod.Get, "http://app.morvariz.test/probe");
        allowed.Headers.Add("Origin", "https://spa.morvariz.test");
        using var allowedResponse = await host.Client.SendAsync(allowed);
        Assert.Equal(HttpStatusCode.OK, allowedResponse.StatusCode);
        Assert.Equal("https://spa.morvariz.test",
            Assert.Single(allowedResponse.Headers.GetValues("Access-Control-Allow-Origin")));
        Assert.Equal("true", Assert.Single(allowedResponse.Headers.GetValues("Access-Control-Allow-Credentials")));

        using var denied = new HttpRequestMessage(HttpMethod.Get, "http://app.morvariz.test/probe");
        denied.Headers.Add("Origin", "https://evil.example");
        using var deniedResponse = await host.Client.SendAsync(denied);
        Assert.False(deniedResponse.Headers.Contains("Access-Control-Allow-Origin"));

        using var preflight = new HttpRequestMessage(HttpMethod.Options, "http://app.morvariz.test/probe");
        preflight.Headers.Add("Origin", "https://spa.morvariz.test");
        preflight.Headers.Add("Access-Control-Request-Method", "POST");
        preflight.Headers.Add("Access-Control-Request-Headers", "authorization,content-type");
        using var preflightResponse = await host.Client.SendAsync(preflight);
        Assert.Equal(HttpStatusCode.NoContent, preflightResponse.StatusCode);
        Assert.Equal("https://spa.morvariz.test",
            Assert.Single(preflightResponse.Headers.GetValues("Access-Control-Allow-Origin")));

        // The CSP must permit the same cross-origin caller once CORS is configured.
        var policy = ContentSecurityPolicy.Build(TransportSecurityConfiguration.Load(host.App.Configuration), []);
        Assert.Contains("connect-src 'self' https://spa.morvariz.test", policy);
    }

    [Fact]
    public async Task Cors_headers_are_absent_when_no_origin_is_configured()
    {
        await using var host = await TransportProbeHost.StartAsync(Environments.Development);

        using var request = new HttpRequestMessage(HttpMethod.Get, "http://app.morvariz.test/probe");
        request.Headers.Add("Origin", "https://spa.morvariz.test");
        using var response = await host.Client.SendAsync(request);

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task Untrusted_proxy_entries_do_not_apply_forwarded_headers()
    {
        await using var host = await TransportProbeHost.StartAsync(Environments.Production, new()
        {
            ["TransportSecurity:ForwardedHeadersEnabled"] = "true",
            ["TransportSecurity:HttpsRedirectionEnabled"] = "false",
            ["TransportSecurity:KnownProxies:0"] = "10.9.9.9"
        }, directHttps: true);

        using var probe = await GetProbeAsync(host, "http", new()
        {
            ["X-Forwarded-Proto"] = "https",
            ["X-Forwarded-For"] = "203.0.113.9"
        });

        var json = await probe.Content.ReadFromJsonAsync<ProbeJson>();
        Assert.Equal("http", json!.Scheme);
        Assert.Equal(IPAddress.Loopback.ToString(), json.Ip);
    }

    [Fact]
    public async Task Startup_fails_when_the_body_cap_is_below_the_upload_cap()
    {
        // ValidateOnStart must stop the host, not silently reject uploads later.
        await Assert.ThrowsAsync<OptionsValidationException>(async () =>
        {
            await TransportProbeHost.StartAsync(Environments.Development, new()
            {
                ["FileStorage:MaxBytes"] = "10485760",
                ["TransportSecurity:MaxRequestBodyBytes"] = "2048"
            });
        });
    }

    private sealed record ProbeJson(string Scheme, string Host, string? Ip);
}

// ------------------------------------------------------- pure policy tests ---

public sealed class TransportSecurityPolicyTests
{
    [Theory]
    [InlineData("Production", true, true)] // Environments.Production
    [InlineData("Staging", true, true)]
    [InlineData("Development", false, false)]
    public void Https_redirect_and_hsts_default_on_outside_development(
        string environment, bool expectRedirect, bool expectHsts)
    {
        var options = new TransportSecurityOptions();
        var env = new TestHostEnvironment { EnvironmentName = environment };

        Assert.Equal(expectRedirect, options.ResolveHttpsRedirection(env));
        Assert.Equal(expectHsts, options.ResolveHsts(env));
    }

    [Fact]
    public void Explicit_switches_override_environment_defaults()
    {
        var env = new TestHostEnvironment { EnvironmentName = Environments.Development };
        var options = new TransportSecurityOptions
        {
            HttpsRedirectionEnabled = true,
            HstsEnabled = true
        };
        Assert.True(options.ResolveHttpsRedirection(env));
        Assert.True(options.ResolveHsts(env));

        var production = new TransportSecurityOptions
        {
            HttpsRedirectionEnabled = false,
            HstsEnabled = false
        };
        var productionEnv = new TestHostEnvironment { EnvironmentName = Environments.Production };
        Assert.False(production.ResolveHttpsRedirection(productionEnv));
        Assert.False(production.ResolveHsts(productionEnv));
    }

    [Fact]
    public void Body_cap_never_undercuts_the_configured_upload_cap()
    {
        const long uploadCap = 200L * 1024 * 1024;

        // Default: file cap + multipart headroom (the value Kestrel and FormOptions get).
        var derived = TransportSecurityLimits.ResolveMaxRequestBodyBytes(new TransportSecurityOptions(), uploadCap);
        Assert.Equal(uploadCap + TransportSecurityLimits.MultipartHeadroomBytes, derived);
        Assert.True(derived > uploadCap);

        // Explicit larger value is honored (e.g. an operator raising both limits).
        var raised = new TransportSecurityOptions { MaxRequestBodyBytes = uploadCap * 2 };
        Assert.Equal(uploadCap * 2, TransportSecurityLimits.ResolveMaxRequestBodyBytes(raised, uploadCap));

        // Explicit smaller value is rejected at startup instead of breaking uploads.
        var undersized = new TransportSecurityOptions { MaxRequestBodyBytes = uploadCap - 1 };
        var result = new TransportSecurityOptionsValidator(uploadCap).Validate(null, undersized);
        Assert.True(result.Failed);
        Assert.Contains(result.Failures!, failure => failure.Contains("smaller than FileStorage:MaxBytes", StringComparison.Ordinal));
    }

    [Fact]
    public void Validator_rejects_wildcard_origins_malformed_ranges_and_proxies()
    {
        var validator = new TransportSecurityOptionsValidator(1024);

        var wildcard = new TransportSecurityOptions { CorsAllowedOrigins = ["*"] };
        Assert.True(validator.Validate(null, wildcard).Failed);

        var withPath = new TransportSecurityOptions { CorsAllowedOrigins = ["https://spa.example.test/app"] };
        Assert.True(validator.Validate(null, withPath).Failed);

        var badCidr = new TransportSecurityOptions { KnownNetworks = ["10.0.0.1"] };
        Assert.True(validator.Validate(null, badCidr).Failed);

        var openRange = new TransportSecurityOptions { KnownNetworks = ["0.0.0.0/0"] };
        Assert.True(validator.Validate(null, openRange).Failed);

        var badProxy = new TransportSecurityOptions { KnownProxies = ["proxy.local"] };
        Assert.True(validator.Validate(null, badProxy).Failed);

        var valid = new TransportSecurityOptions
        {
            CorsAllowedOrigins = ["https://spa.example.test"],
            KnownProxies = ["127.0.0.1"],
            KnownNetworks = ["10.20.0.0/16"]
        };
        Assert.True(validator.Validate(null, valid).Succeeded);
    }

    [Fact]
    public void Forwarded_headers_never_trust_implicit_defaults()
    {
        var disabled = new TransportSecurityOptions();
        Assert.False(disabled.ShouldEnableForwardedHeaders);

        // Enabled but no anchors: fail-closed (middleware is not registered at all,
        // because an empty allowlist makes ForwardedHeadersMiddleware trust every peer).
        var enabledWithoutAnchors = new TransportSecurityOptions { ForwardedHeadersEnabled = true };
        Assert.False(enabledWithoutAnchors.ShouldEnableForwardedHeaders);

        var enabled = new TransportSecurityOptions
        {
            ForwardedHeadersEnabled = true,
            ForwardLimit = 2,
            KnownProxies = ["127.0.0.1"],
            KnownNetworks = ["10.20.0.0/16"]
        };
        Assert.True(enabled.ShouldEnableForwardedHeaders);

        var built = ForwardedHeaderTrust.Build(enabled);
        // Only client IP + scheme: host/prefix spoofing stays impossible.
        Assert.Equal(
            Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor
            | Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto,
            built.ForwardedHeaders);
        Assert.Equal(2, built.ForwardLimit);
        Assert.Single(built.KnownProxies);
        Assert.Equal(IPAddress.Loopback, built.KnownProxies[0]);
        Assert.Single(built.KnownIPNetworks);
        Assert.DoesNotContain(built.KnownIPNetworks,
            network => network.PrefixLength == 0);
    }

    [Fact]
    public void Cors_alias_is_honored_and_conflicting_lists_fail_fast()
    {
        var viaAlias = TransportSecurityConfiguration.Load(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Cors:AllowedOrigins:0"] = "https://spa.example.test/"
            }).Build());
        Assert.Equal(["https://spa.example.test"], viaAlias.NormalizedCorsOrigins);

        var conflicting = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Cors:AllowedOrigins:0"] = "https://spa.example.test",
                ["TransportSecurity:CorsAllowedOrigins:0"] = "https://other.example.test"
            }).Build();
        var error = Assert.Throws<InvalidOperationException>(() => TransportSecurityConfiguration.Load(conflicting));
        Assert.Contains("exactly one list", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Content_security_policy_matches_the_verified_spa_surface()
    {
        var transport = new TransportSecurityOptions { CorsAllowedOrigins = ["https://spa.example.test"] };
        var policy = ContentSecurityPolicy.Build(transport, []);

        Assert.Contains("default-src 'self'", policy);
        Assert.Contains("script-src 'self'", policy);
        Assert.Contains("style-src 'self' 'unsafe-inline'", policy);
        Assert.Contains("img-src 'self' data: blob:", policy);
        Assert.Contains("font-src 'self' data:", policy);
        Assert.Contains("connect-src 'self' https://spa.example.test", policy);
        Assert.Contains("frame-src 'self' blob:", policy);
        Assert.Contains("frame-ancestors 'self'", policy);
        Assert.Contains("object-src 'none'", policy);
        Assert.Contains("base-uri 'self'", policy);
        Assert.DoesNotContain("script-src 'self' 'unsafe-inline'", policy);
    }

    [Fact]
    public void Shell_inline_scripts_are_hashed_but_external_and_data_blocks_are_not()
    {
        var root = Path.Combine(Path.GetTempPath(), "morvariz-csp", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            const string inline = "var t = localStorage.getItem('dl.theme');";
            const string shell =
                "<!doctype html><html><head>" +
                $"<script>{inline}</script>" +
                "<script type=\"application/ld+json\">{\"@type\":\"Organization\"}</script>" +
                "<script type=\"module\" src=\"/assets/app.js\"></script>" +
                "</head><body><div id=\"root\"></div></body></html>";
            File.WriteAllText(Path.Combine(root, "index.html"), shell, new UTF8Encoding(false));

            var hashes = ContentSecurityPolicy.InlineScriptHashes(root);

            var expected = "'sha256-" + Convert.ToBase64String(
                SHA256.HashData(Encoding.UTF8.GetBytes(inline))) + "'";
            Assert.Single(hashes);
            Assert.Equal(expected, hashes[0]);

            // The header must carry the hash and remain free of 'unsafe-inline'.
            var policy = ContentSecurityPolicy.Build(new TransportSecurityOptions(), hashes);
            Assert.Contains(expected, policy);
            Assert.Contains("script-src 'self' " + expected, policy);
            Assert.DoesNotContain("'unsafe-inline'", policy.Split(';').Single(d => d.Trim().StartsWith("script-src", StringComparison.Ordinal)));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Crlf_shells_hash_the_script_text_the_browser_parses()
    {
        // Regression: the built index.html has CRLF endings; HTML preprocessing
        // normalizes them to LF before CSP hashing. A raw-byte hash would fail in
        // the browser and silently block the anti-flash bootstrap.
        var root = Path.Combine(Path.GetTempPath(), "morvariz-csp-crlf", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            const string inline = "var a = 1;\r\nvar b = 2;\rvar c = 3;";
            var shell = "<!doctype html><html><head><script>" + inline + "</script></head><body></body></html>";
            File.WriteAllText(Path.Combine(root, "index.html"), shell, new UTF8Encoding(false));

            var hashes = ContentSecurityPolicy.InlineScriptHashes(root);

            var browserText = "var a = 1;\nvar b = 2;\nvar c = 3;";
            var expected = "'sha256-" + Convert.ToBase64String(
                SHA256.HashData(Encoding.UTF8.GetBytes(browserText))) + "'";
            Assert.Single(hashes);
            Assert.Equal(expected, hashes[0]);
            Assert.NotEqual("'sha256-" + Convert.ToBase64String(
                SHA256.HashData(Encoding.UTF8.GetBytes(inline))) + "'", hashes[0]);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Missing_shell_yields_no_hashes()
    {
        Assert.Empty(ContentSecurityPolicy.InlineScriptHashes(null));
        Assert.Empty(ContentSecurityPolicy.InlineScriptHashes(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))));
    }
}
