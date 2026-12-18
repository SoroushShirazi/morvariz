// W3B: user-visible AI reliability at the real HTTP boundary. Provider and
// budget doubles fail deterministically, while authentication, membership,
// rate limiting, problem+json and the real grounding tools run for real.

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using DentalLab.Application.AI;
using DentalLab.Application.Identity.Ports;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class CopilotReliabilityTests : IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";

    private enum ProviderMode { Grounded, Down, Timeout }

    private sealed class StubProvider(ProviderMode mode) : IAiProvider
    {
        public int Calls { get; private set; }
        public string Name => "openai-compatible";
        public string Model => "reliability-test-model";
        public bool ExternalModel => true;

        public Task<AiCompletionResponse> CompleteAsync(
            AiCompletionRequest request, CancellationToken ct = default)
        {
            Calls++;
            return mode switch
            {
                ProviderMode.Down => Task.FromException<AiCompletionResponse>(
                    new HttpRequestException("synthetic provider outage")),
                ProviderMode.Timeout => Task.FromException<AiCompletionResponse>(
                    new TaskCanceledException("synthetic provider deadline")),
                _ => Task.FromResult(new AiCompletionResponse(
                    // Must pass the entailment gate: every content token of the
                    // composed answer has to be supported by the deterministic draft,
                    // verified facts or source labels (see CopilotCompositionGuard).
                    "Case status is Draft with priority Normal.", Name, Model, 120, 22, false)),
            };
        }
    }

    private sealed class StubBudget(bool allowed) : IAiBudgetGuard
    {
        public Task<AiBudgetDecision> CheckAsync(
            Guid orgId, int estimatedInputChars, CancellationToken ct = default) =>
            Task.FromResult(allowed
                ? new AiBudgetDecision(true, null, 0, 500, 0, 5_000_000)
                : new AiBudgetDecision(false, "monthly-budget", 0, 500, 5_000_000, 5_000_000));
    }

    private sealed class ReliabilityFactory(
        ProviderMode mode, bool budgetAllowed = true, int aiAskPerMinute = 120)
        : WebApplicationFactory<Program>
    {
        public StubProvider Provider { get; } = new(mode);
        public string FileRoot { get; } = Path.Combine(
            Path.GetTempPath(), "dentallab-copilot-reliability", Guid.NewGuid().ToString("N"));
        public TestMailBox MailBox => Services.GetRequiredService<TestMailBox>();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ConnectionStrings:Default"] = TestServices.TestConnectionString,
                    ["FileStorage:RootPath"] = FileRoot,
                    ["Outbox:PollIntervalSeconds"] = "60",
                    ["Jobs:PollIntervalSeconds"] = "60",
                    ["Jwt:Issuer"] = "dentallab-test",
                    ["Jwt:Audience"] = "dentallab-api-test",
                    ["Jwt:SigningKey"] = "test-only-signing-key-min-32-chars-0123456789abcdef",
                    ["Jwt:AccessMinutes"] = "15",
                    ["Membership:InvitationTtlDays"] = "7",
                    ["Otp:NationalCodePepper"] = "test-only-pepper-min-16-chars-0123456789abcdef",
                    ["Otp:CodePepper"] = "test-only-otp-pepper-min-16-chars-0123456789",
                    ["PartnerWebhooks:HmacMasterSecret"] = "test-only-webhook-master-secret-0123456789abcdef",
                    ["PartnerWebhooks:WorkerEnabled"] = "false",
                    ["DeliveryWebhooks:Secret"] = "integration-test-delivery-webhook-secret-0123456789abcdef",
                    ["DeliveryWebhooks:MaxSkewSeconds"] = "300",
                    ["Saas:Platform:DevEmailDomain"] = "lab.test",
                    ["RateLimit:AiAskPerMinute"] = aiAskPerMinute.ToString(),
                }));
            builder.ConfigureServices(services =>
            {
                foreach (var descriptor in services.Where(d =>
                             d.ServiceType == typeof(IAiProvider)
                             || d.ServiceType == typeof(IAiBudgetGuard)
                             || d.ServiceType == typeof(IUserTokenSender)).ToList())
                    services.Remove(descriptor);
                services.AddSingleton<IAiProvider>(Provider);
                services.AddSingleton<IAiBudgetGuard>(new StubBudget(budgetAllowed));
                services.AddSingleton<TestMailBox>();
                services.AddSingleton<IUserTokenSender>(sp => sp.GetRequiredService<TestMailBox>());
                // Registration confirmations travel through the delivery queue
                // (AuthEndpoints enqueues EmailConfirm); dispatch inline so the
                // TestMailBox actually receives the token, mirroring ApiFactory.
                var queueDescriptor = services.FirstOrDefault(d =>
                    d.ServiceType == typeof(DentalLab.Application.Delivery.IDeliveryQueue));
                if (queueDescriptor is not null) services.Remove(queueDescriptor);
                services.AddScoped<DentalLab.Application.Delivery.IDeliveryQueue, InlineDeliveryQueue>();
            });
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            try { if (Directory.Exists(FileRoot)) Directory.Delete(FileRoot, recursive: true); } catch { }
        }
    }

    private static async Task<(Guid OrgId, HttpClient Client)> ClientAsync(
        ReliabilityFactory factory)
    {
        var user = "cpr" + Guid.NewGuid().ToString("N")[..12];
        var email = user + "@lab.test";
        var client = factory.CreateClient();
        var registered = await client.PostAsJsonAsync("/api/v1/auth/register",
            new { userName = user, email, password = Pw });
        Assert.Equal(HttpStatusCode.Created, registered.StatusCode);
        var userId = (await registered.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("userId").GetGuid();
        var confirmed = await client.PostAsJsonAsync("/api/v1/auth/email/confirm",
            new { userId, token = factory.MailBox.GetToken("confirm", email) });
        Assert.Equal(HttpStatusCode.OK, confirmed.StatusCode);

        var memberless = await client.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = user, password = Pw });
        Assert.Equal(HttpStatusCode.OK, memberless.StatusCode);
        var initial = await memberless.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", initial.GetProperty("tokens").GetProperty("accessToken").GetString());
        var created = await client.PostAsJsonAsync("/api/v1/orgs",
            new { legalName = "Copilot Reliability Lab", timeZone = "UTC" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var orgId = (await created.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("orgId").GetGuid();

        client.DefaultRequestHeaders.Authorization = null;
        var scoped = await client.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = user, password = Pw, organizationId = orgId });
        Assert.Equal(HttpStatusCode.OK, scoped.StatusCode);
        var body = await scoped.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", body.GetProperty("tokens").GetProperty("accessToken").GetString());
        return (orgId, client);
    }

    private static Task<HttpResponseMessage> AskAsync(HttpClient client, Guid orgId, string question) =>
        client.PostAsJsonAsync($"/api/v1/orgs/{orgId}/copilot/ask", new
        {
            question,
            lang = "en",
            contextKind = (string?)null,
            contextId = (Guid?)null,
            consentExternal = true,
        });

    private static Task<HttpResponseMessage> AskCaseAsync(HttpClient client, Guid orgId, Guid caseId) =>
        client.PostAsJsonAsync($"/api/v1/orgs/{orgId}/copilot/ask", new
        {
            question = "Status of this case",
            lang = "en",
            contextKind = "case",
            contextId = caseId,
            consentExternal = true,
        });

    /// <summary>One real clinic → catalog item → case so record-grounded intents
    /// have verified data (and therefore sources) to compose from.</summary>
    private static async Task<Guid> SeedCaseAsync(HttpClient client, Guid orgId)
    {
        var clinic = await client.PostAsJsonAsync($"/api/v1/orgs/{orgId}/clinics",
            new { name = $"Copilot Clinic {Guid.NewGuid():N}", isActive = true });
        Assert.True(clinic.IsSuccessStatusCode, await clinic.Content.ReadAsStringAsync());
        var clinicId = (await clinic.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("clinicId").GetGuid();
        var item = await client.PostAsJsonAsync($"/api/v1/orgs/{orgId}/catalog/items", new
        {
            code = $"CP-{Guid.NewGuid():N}"[..12],
            name = "Zirconia crown",
            category = "Crown",
            unit = "unit",
            basePrice = 100m,
            currency = "USD",
            isActive = true,
        });
        Assert.True(item.IsSuccessStatusCode, await item.Content.ReadAsStringAsync());
        var itemId = (await item.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("itemId").GetGuid();
        var created = await client.PostAsJsonAsync($"/api/v1/orgs/{orgId}/cases", new
        {
            clinicId,
            patientRef = "P-CO-1",
            priority = "Normal",
            dueDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)),
            lines = new[] { new { catalogItemId = itemId, tooth = "11", shade = "A2", quantity = 1 } },
        });
        Assert.True(created.IsSuccessStatusCode, await created.Content.ReadAsStringAsync());
        return (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("caseId").GetGuid();
    }

    private static async Task AssertProblemAsync(
        HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Contains("application/problem+json",
            response.Content.Headers.ContentType?.ToString() ?? string.Empty);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(code, body.GetProperty("code").GetString());
        Assert.Equal((int)status, body.GetProperty("status").GetInt32());
        Assert.True(Guid.TryParse(body.GetProperty("correlationId").GetString(), out _));
    }

    [Fact]
    public async Task Provider_Outage_Is_503_Provider_Unavailable()
    {
        await TestDatabaseSetup.ResetAsync();
        using var factory = new ReliabilityFactory(ProviderMode.Down);
        var (orgId, client) = await ClientAsync(factory);
        var caseId = await SeedCaseAsync(client, orgId);
        using var response = await AskCaseAsync(client, orgId, caseId);
        await AssertProblemAsync(response, HttpStatusCode.ServiceUnavailable, "ai-provider-unavailable");
    }

    [Fact]
    public async Task Provider_Timeout_Is_504_Provider_Timeout()
    {
        await TestDatabaseSetup.ResetAsync();
        using var factory = new ReliabilityFactory(ProviderMode.Timeout);
        var (orgId, client) = await ClientAsync(factory);
        var caseId = await SeedCaseAsync(client, orgId);
        using var response = await AskCaseAsync(client, orgId, caseId);
        await AssertProblemAsync(response, HttpStatusCode.GatewayTimeout, "ai-provider-timeout");
    }

    [Fact]
    public async Task Exhausted_Budget_Is_429_And_Never_Calls_Provider()
    {
        await TestDatabaseSetup.ResetAsync();
        using var factory = new ReliabilityFactory(ProviderMode.Grounded, budgetAllowed: false);
        var (orgId, client) = await ClientAsync(factory);
        var caseId = await SeedCaseAsync(client, orgId);
        using var response = await AskCaseAsync(client, orgId, caseId);
        await AssertProblemAsync(response, HttpStatusCode.TooManyRequests, "ai-budget-exceeded");
        Assert.Equal(0, factory.Provider.Calls);
    }

    [Fact]
    public async Task Ai_Rate_Limit_Is_Typed_429()
    {
        await TestDatabaseSetup.ResetAsync();
        using var factory = new ReliabilityFactory(ProviderMode.Grounded, aiAskPerMinute: 1);
        var (orgId, client) = await ClientAsync(factory);
        using var first = await AskAsync(client, orgId, "Forecast production volume for the next week");
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        using var second = await AskAsync(client, orgId, "Forecast production volume for the next week");
        await AssertProblemAsync(second, HttpStatusCode.TooManyRequests, "rate-limited");
    }

    [Fact]
    public async Task Empty_Knowledge_Base_Is_404_Knowledge_Empty()
    {
        await TestDatabaseSetup.ResetAsync();
        using var factory = new ReliabilityFactory(ProviderMode.Grounded);
        var (orgId, client) = await ClientAsync(factory);
        using var response = await client.PostAsJsonAsync(
            $"/api/v1/orgs/{orgId}/knowledge-assistant/ask", new
            {
                query = "sintering temperature",
                sourceKind = "all",
                verifiedOnly = false,
                manufacturerId = (Guid?)null,
                productId = (Guid?)null,
            });
        await AssertProblemAsync(response, HttpStatusCode.NotFound, "ai-knowledge-empty");
    }

    [Fact]
    public async Task Capability_Question_Returns_Deterministic_Answer_Without_Calling_Model()
    {
        await TestDatabaseSetup.ResetAsync();
        using var factory = new ReliabilityFactory(ProviderMode.Grounded);
        var (orgId, client) = await ClientAsync(factory);
        // Capabilities are a meta answer: no records, no sources. It must be the
        // deterministic capability list (200), and the model must never be asked
        // to free-form around data it does not have.
        using var response = await AskAsync(client, orgId, "What can you do?");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var answer = body.GetProperty("answer").GetString() ?? string.Empty;
        Assert.False(string.IsNullOrWhiteSpace(answer));
        Assert.DoesNotContain("Case status is Draft with priority Normal.", answer);
        Assert.Equal(0, factory.Provider.Calls);
    }

    [Fact]
    public async Task Grounded_Model_Answer_Returns_Real_Sources()
    {
        await TestDatabaseSetup.ResetAsync();
        using var factory = new ReliabilityFactory(ProviderMode.Grounded);
        var (orgId, client) = await ClientAsync(factory);
        var caseId = await SeedCaseAsync(client, orgId);
        using var response = await AskCaseAsync(client, orgId, caseId);
        var raw = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"{(int)response.StatusCode}: {raw}");
        var doc = JsonDocument.Parse(raw).RootElement;
        Assert.Equal("Case status is Draft with priority Normal.", doc.GetProperty("answer").GetString());
        Assert.Equal("openai-compatible", doc.GetProperty("engine").GetProperty("provider").GetString());
        var sources = doc.GetProperty("sources").EnumerateArray().ToList();
        Assert.NotEmpty(sources);
        Assert.All(sources, source =>
        {
            Assert.False(string.IsNullOrWhiteSpace(source.GetProperty("kind").GetString()));
            Assert.False(string.IsNullOrWhiteSpace(source.GetProperty("id").GetString()));
            Assert.False(string.IsNullOrWhiteSpace(source.GetProperty("label").GetString()));
            Assert.StartsWith($"/org/{orgId}/", source.GetProperty("route").GetString());
        });
    }
}
