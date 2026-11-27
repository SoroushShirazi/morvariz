// Phase 14 bounded concurrency load: real pipeline, isolated Test DB.
// Correctness is asserted strictly (status codes, row counts, single-winner
// races); latencies are recorded with generous environment-proof caps —
// never tuned to look fast, never run against shared/production infra.
using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class LoadConcurrencyTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private readonly ApiFactory _factory;

    public LoadConcurrencyTests(ApiFactory factory, TestDatabase database, Xunit.Abstractions.ITestOutputHelper output)
    {
        _factory = factory;
        _ = database;
        _output = output;
    }

    private readonly Xunit.Abstractions.ITestOutputHelper _output;

    private async Task<(HttpClient Client, Guid OrgId)> SeedAsync(string tag)
    {
        var email = $"load-{tag}@lab.test";
        using var anon = _factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var reg = await anon.PostAsJsonAsync("/api/v1/auth/register",
            new { userName = $"load-{tag}", email, password = Pw });
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);
        var userId = (await reg.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("userId").GetGuid();
        var confirm = await anon.PostAsJsonAsync("/api/v1/auth/email/confirm",
            new { userId = userId.ToString(), token = _factory.MailBox.GetToken("confirm", email) });
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);
        var login = await anon.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = email, password = Pw });
        var memberless = (await login.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("tokens").GetProperty("accessToken").GetString()!;
        using var orgClient = _factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        orgClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", memberless);
        var created = await orgClient.PostAsJsonAsync("/api/v1/orgs",
            new { legalName = $"Load Lab {tag}", timeZone = "UTC" });
        var orgId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("orgId").GetGuid();
        var full = await anon.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = email, password = Pw, organizationId = orgId });
        var access = (await full.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("tokens").GetProperty("accessToken").GetString()!;
        var authed = _factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        authed.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", access);
        return (authed, orgId);
    }

    private static double Percentile(List<double> sorted, double p) =>
        sorted[(int)Math.Floor(p * (sorted.Count - 1))];

    [Theory]
    [InlineData(10)]
    [InlineData(25)]
    [InlineData(50)]
    public async Task Concurrent_CaseList_Reads_All_Succeed_Within_Budget(int parallelism)
    {
        await TestDatabaseSetup.ResetAsync();
        var (client, orgId) = await SeedAsync($"r{parallelism}{Guid.NewGuid():N}"[..12]);
        var url = $"/api/v1/orgs/{orgId}/cases?page=1&pageSize=25";
        // Warmup (JIT/EF) outside the measurement.
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(url)).StatusCode);
        var sw = Stopwatch.StartNew();
        var latencies = await Task.WhenAll(Enumerable.Range(0, parallelism).Select(async _ =>
        {
            var inner = Stopwatch.StartNew();
            var res = await client.GetAsync(url);
            inner.Stop();
            return (Status: res.StatusCode, Ms: inner.Elapsed.TotalMilliseconds);
        }));
        sw.Stop();
        Assert.All(latencies, l => Assert.Equal(HttpStatusCode.OK, l.Status));
        var sorted = latencies.Select(l => l.Ms).OrderBy(x => x).ToList();
        _output.WriteLine($"concurrency={parallelism} p50={Percentile(sorted, 0.5):N1}ms p95={Percentile(sorted, 0.95):N1}ms max={sorted.Max():N1}ms wall={sw.Elapsed.TotalSeconds:N1}s");
        // Generous caps for shared CI hardware; the recorded values are the evidence.
        Assert.True(Percentile(sorted, 0.95) < 5000, $"p95={Percentile(sorted, 0.95):N0}ms over budget");
        Assert.True(sw.Elapsed.TotalSeconds < 60, $"wall={sw.Elapsed.TotalSeconds:N1}s over budget");
    }

    [Fact]
    public async Task Concurrent_Distinct_Case_Creates_All_Persist_No_Duplicates()
    {
        await TestDatabaseSetup.ResetAsync();
        var (client, orgId) = await SeedAsync($"w{Guid.NewGuid():N}"[..10]);
        var clinic = await client.PostAsJsonAsync($"/api/v1/orgs/{orgId}/clinics", new
        {
            name = "Load Clinic", contactName = (string?)null, email = (string?)null,
            phone = (string?)null, address = (string?)null, preferences = (string?)null,
            contactConsent = true, preferredChannel = (string?)null
        });
        var clinicId = (await clinic.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("clinicId").GetGuid();
        var item = await client.PostAsJsonAsync($"/api/v1/orgs/{orgId}/catalog/items", new
        {
            code = $"LD{DateTime.UtcNow.Ticks % 100000}", name = "Load Crown", category = "Crown",
            unit = "unit", basePrice = 40m, currency = "USD", description = (string?)null
        });
        var itemId = (await item.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("itemId").GetGuid();

        const int N = 25;
        var results = await Task.WhenAll(Enumerable.Range(0, N).Select(async i =>
            await client.PostAsJsonAsync($"/api/v1/orgs/{orgId}/cases", new
            {
                clinicId, dentistId = (Guid?)null, patientRef = $"LOAD-{i:00}",
                priority = "Normal", dueDate = (string?)null, notes = (string?)null,
                lines = new[] { new { catalogItemId = itemId, tooth = "11", shade = "A2", material = (string?)null, quantity = 1, notes = (string?)null } }
            })));
        Assert.All(results, r => Assert.Equal(HttpStatusCode.Created, r.StatusCode));
        var list = await client.GetAsync($"/api/v1/orgs/{orgId}/cases?page=1&pageSize=100");
        var total = (await list.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("total").GetInt32();
        Assert.Equal(N, total);
    }

    [Fact]
    public async Task Ten_Way_Same_Row_Race_Exactly_One_Wins()
    {
        await TestDatabaseSetup.ResetAsync();
        var (client, orgId) = await SeedAsync($"m{Guid.NewGuid():N}"[..10]);
        var clinic = await client.PostAsJsonAsync($"/api/v1/orgs/{orgId}/clinics", new
        {
            name = "Race Clinic", contactName = (string?)null, email = (string?)null,
            phone = (string?)null, address = (string?)null, preferences = (string?)null,
            contactConsent = true, preferredChannel = (string?)null
        });
        var clinicId = (await clinic.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("clinicId").GetGuid();
        var item = await client.PostAsJsonAsync($"/api/v1/orgs/{orgId}/catalog/items", new
        {
            code = $"RC{DateTime.UtcNow.Ticks % 100000}", name = "Race Crown", category = "Crown",
            unit = "unit", basePrice = 40m, currency = "USD", description = (string?)null
        });
        var itemId = (await item.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("itemId").GetGuid();
        var created = await client.PostAsJsonAsync($"/api/v1/orgs/{orgId}/cases", new
        {
            clinicId, dentistId = (Guid?)null, patientRef = "RACE-10", priority = "Normal",
            dueDate = (string?)null, notes = (string?)null,
            lines = new[] { new { catalogItemId = itemId, tooth = "11", shade = "A2", material = (string?)null, quantity = 1, notes = (string?)null } }
        });
        var caseId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("caseId").GetGuid();
        var detail = await client.GetAsync($"/api/v1/cases/{caseId}");
        var v1 = (await detail.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("rowVersion").GetString()!;

        const int N = 10;
        var responses = await Task.WhenAll(Enumerable.Range(0, N).Select(i =>
            client.PutAsJsonAsync($"/api/v1/cases/{caseId}/draft", new
            {
                dentistId = (Guid?)null, patientRef = "RACE-10", priority = "Normal",
                dueDate = (string?)null, notes = $"racer-{i:00}",
                lines = new[] { new { catalogItemId = itemId, tooth = "11", shade = "A2", material = (string?)null, quantity = 1, notes = (string?)null } },
                expectedRowVersion = v1
            })));
        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.OK));
        Assert.Equal(N - 1, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        var after = await client.GetAsync($"/api/v1/cases/{caseId}");
        var notes = (await after.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("notes").GetString();
        Assert.Matches(@"^racer-\d{2}$", notes);
    }
}
