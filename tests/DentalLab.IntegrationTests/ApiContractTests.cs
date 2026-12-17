// M03: HTTP contract proof (A8): info identity, live/ready health (real probes),
// problem+json 404 with code + correlation, correlation echo. Served by WebApplicationFactory.

using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

/// <summary>Test-only SMS capture for WAF API tests (replaces File/Disabled senders;
/// raw codes stay in-process, never in responses).</summary>
public sealed class CaptureSmsSender : DentalLab.Application.Identity.Ports.ISmsSender
{
    private readonly List<(string Mobile, string Code)> _sent = [];
    public Task SendOtpAsync(string mobileE164, string code, CancellationToken ct = default)
    {
        lock (_sent) _sent.Add((mobileE164, code));
        return Task.CompletedTask;
    }
    public string? LastCodeFor(string mobileE164)
    {
        lock (_sent)
        {
            for (var i = _sent.Count - 1; i >= 0; i--)
                if (_sent[i].Mobile == mobileE164) return _sent[i].Code;
            return null;
        }
    }
}

/// <summary>Test-only email OTP capture for WAF API tests (replaces File/Disabled
/// senders; raw codes stay in-process, never in responses).</summary>
public sealed class CaptureEmailOtpSender : DentalLab.Application.Identity.Ports.IEmailOtpSender
{
    private readonly List<(string Email, string Code)> _sent = [];
    public Task SendOtpAsync(string email, string code, CancellationToken ct = default)
    {
        lock (_sent) _sent.Add((email, code));
        return Task.CompletedTask;
    }
    public string? LastCodeFor(string email)
    {
        lock (_sent)
        {
            for (var i = _sent.Count - 1; i >= 0; i--)
                if (string.Equals(_sent[i].Email, email, StringComparison.OrdinalIgnoreCase)) return _sent[i].Code;
            return null;
        }
    }
    public int SentCount { get { lock (_sent) return _sent.Count; } }
}

[Collection("database")]
public sealed class ApiFactory : WebApplicationFactory<Program>
{    public string FileRoot { get; } =
        Path.Combine(Path.GetTempPath(), "dentallab-apitests", Guid.NewGuid().ToString("N"));

    protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = TestServices.TestConnectionString,
            ["FileStorage:RootPath"] = FileRoot,
            // Quiet (not silent) background polling inside the test host; workers run at most
            // once per minute here and are covered directly. 60 stays inside the [1,60] guard —
            // the guard is intentionally NOT widened for tests.
            ["Outbox:PollIntervalSeconds"] = "60",
            ["Jobs:PollIntervalSeconds"] = "60",
            ["Jwt:Issuer"] = "dentallab-test",
            ["Jwt:Audience"] = "dentallab-api-test",
            ["Jwt:SigningKey"] = "test-only-signing-key-min-32-chars-0123456789abcdef",
            ["Jwt:AccessMinutes"] = "15",
            ["Membership:InvitationTtlDays"] = "7",
            ["Otp:NationalCodePepper"] = "test-only-pepper-min-16-chars-0123456789abcdef",
            ["Otp:CodePepper"] = "test-only-otp-pepper-min-16-chars-0123456789",
            // Feature 46: deterministic HMAC master for webhook secrets in HTTP tests.
            ["PartnerWebhooks:HmacMasterSecret"] = "test-only-webhook-master-secret-0123456789abcdef",
            ["PartnerWebhooks:WorkerEnabled"] = "false",
            ["DeliveryWebhooks:Secret"] = "integration-test-delivery-webhook-secret-0123456789abcdef",
            ["DeliveryWebhooks:MaxSkewSeconds"] = "300",
            ["Saas:Platform:DevEmailDomain"] = "lab.test"
        }));
        builder.ConfigureServices(services =>
        {
            services.AddSingleton<TestMailBox>();
            var descriptor = services.FirstOrDefault(d =>
                d.ServiceType == typeof(DentalLab.Application.Identity.Ports.IUserTokenSender));
            if (descriptor is not null) services.Remove(descriptor);
            services.AddSingleton<DentalLab.Application.Identity.Ports.IUserTokenSender>(
                sp => sp.GetRequiredService<TestMailBox>());
            // Delivery broker: HTTP contract tests prove send semantics
            // synchronously through the same dispatcher (inline), without
            // driving the background runner per test. The real durable loop
            // (enqueue→runner→retry→redact→status) is proven by
            // DeliveryBrokerTests and the E2E suite against the real worker.
            var queueDescriptor = services.FirstOrDefault(d =>
                d.ServiceType == typeof(DentalLab.Application.Delivery.IDeliveryQueue));
            if (queueDescriptor is not null) services.Remove(queueDescriptor);
            services.AddScoped<DentalLab.Application.Delivery.IDeliveryQueue, InlineDeliveryQueue>();
            // OTP contract: capture outbound codes in-memory (never any real provider).
            var smsDescriptor = services.FirstOrDefault(d =>
                d.ServiceType == typeof(DentalLab.Application.Identity.Ports.ISmsSender));
            if (smsDescriptor is not null) services.Remove(smsDescriptor);
            services.AddSingleton<CaptureSmsSender>();
            services.AddSingleton<DentalLab.Application.Identity.Ports.ISmsSender>(
                sp => sp.GetRequiredService<CaptureSmsSender>());
            // Email OTP: same in-memory capture contract as SMS (no real delivery in tests).
            var emailOtpDescriptor = services.FirstOrDefault(d =>
                d.ServiceType == typeof(DentalLab.Application.Identity.Ports.IEmailOtpSender));
            if (emailOtpDescriptor is not null) services.Remove(emailOtpDescriptor);
            services.AddSingleton<CaptureEmailOtpSender>();
            services.AddSingleton<DentalLab.Application.Identity.Ports.IEmailOtpSender>(
                sp => sp.GetRequiredService<CaptureEmailOtpSender>());
        });
    }

    public TestMailBox MailBox => Services.GetRequiredService<TestMailBox>();

    public CaptureSmsSender Sms => Services.GetRequiredService<CaptureSmsSender>();

    public CaptureEmailOtpSender EmailOtp => Services.GetRequiredService<CaptureEmailOtpSender>();

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        try { if (Directory.Exists(FileRoot)) Directory.Delete(FileRoot, recursive: true); } catch { }
    }
}

[Collection("database")]
public sealed class ApiContractTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private readonly ApiFactory _factory;

    // TestDatabase is intentionally unused: its construction migrates + resets the shared DB (side effect).
    public ApiContractTests(ApiFactory factory, TestDatabase database)
    {
        _factory = factory;
        _ = database;
    }

    private HttpClient Client => _factory.CreateClient();

    [Fact]
    public async Task Info_returns_real_service_identity()
    {
        using var response = await Client.GetAsync("/api/v1/info");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        Assert.Equal("DentalLab.Api", body.GetProperty("service").GetString());
        Assert.False(string.IsNullOrWhiteSpace(body.GetProperty("version").GetString()));
    }

    [Fact]
    public async Task Live_and_ready_are_healthy()
    {
        using var live = await Client.GetAsync("/health/live");
        Assert.Equal(HttpStatusCode.OK, live.StatusCode);
        using var ready = await Client.GetAsync("/health/ready");
        Assert.Equal(HttpStatusCode.OK, ready.StatusCode);
    }

    [Fact]
    public async Task Unknown_route_returns_problem_json_with_code_and_correlation()
    {
        using var response = await Client.GetAsync("/api/v1/does-not-exist");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("application/problem+json",
            response.Content.Headers.ContentType?.ToString() ?? string.Empty);

        var body = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        Assert.Equal("not-found", body.GetProperty("code").GetString());
        Assert.True(body.TryGetProperty("correlationId", out var correlation)
            && Guid.TryParse(correlation.GetString(), out _));
    }

    [Fact]
    public async Task Correlation_id_is_echoed()
    {
        var sent = Guid.NewGuid();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/info");
        request.Headers.Add("X-Correlation-ID", sent.ToString("N"));
        using var response = await Client.SendAsync(request);

        Assert.True(response.Headers.TryGetValues("X-Correlation-ID", out var values));
        Assert.Equal(sent.ToString("N"), string.Concat(values));
    }

    [Fact]
    public async Task Correlation_header_survives_an_error_response()
    {
        // Malformed JSON reaches GlobalExceptionHandler (which clears headers), so the
        // header must be re-applied and match the body correlationId.
        using var response = await Client.PostAsync("/api/v1/auth/login",
            new StringContent("{", Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Contains("application/problem+json",
            response.Content.Headers.ContentType?.ToString() ?? string.Empty);
        var body = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        Assert.Equal("validation", body.GetProperty("code").GetString());
        Assert.True(response.Headers.TryGetValues("X-Correlation-ID", out var values));
        Assert.Equal(string.Concat(values), body.GetProperty("correlationId").GetString());
    }
}
