// A9: query-boolean contract regression. `includeClosed=1` used to 500 (framework
// bool binding throws BadHttpRequestException, catch-all handler mapped it to
// `unexpected`). Contract now: true/false (any case) + 1/0 accepted, missing or
// blank carries the endpoint default, anything else is 422 validation — on every
// bool query flag, plus a 422 safety net for any other malformed scalar binding.

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using DentalLab.Api.Query;

namespace DentalLab.IntegrationTests;

public sealed class BoolQueryTests
{
    [Theory]
    [InlineData(null, false, false, true)]
    [InlineData("", false, false, true)]
    [InlineData("   ", false, false, true)]
    [InlineData("true", false, true, true)]
    [InlineData("True", false, true, true)]
    [InlineData("TRUE", true, true, true)]
    [InlineData("false", true, false, true)]
    [InlineData("False", true, false, true)]
    [InlineData("1", false, true, true)]
    [InlineData("0", true, false, true)]
    [InlineData("yes", false, false, false)]
    [InlineData("2", false, false, false)]
    [InlineData("-1", true, true, false)]
    [InlineData("tru", false, false, false)]
    public void TryParse_Accepts_Canonical_And_Numeric_Only(string? raw, bool @default, bool expected, bool valid)
    {
        Assert.Equal(valid, BoolQuery.TryParse(raw, @default, out var value));
        Assert.Equal(expected, value);
    }

    [Theory]
    [InlineData(null, null, true)]
    [InlineData("", null, true)]
    [InlineData("true", true, true)]
    [InlineData("0", false, true)]
    [InlineData("maybe", null, false)]
    public void TryParseNullable_Missing_Is_Null_And_Garbage_Fails(string? raw, bool? expected, bool valid)
    {
        Assert.Equal(valid, BoolQuery.TryParseNullable(raw, out var value));
        Assert.Equal(expected, value);
    }
}

[Collection("database")]
public sealed class CaseQueryBoolTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private readonly ApiFactory _factory;

    public CaseQueryBoolTests(ApiFactory factory, TestDatabase database)
    {
        _factory = factory;
        _ = database;
    }

    private HttpClient Anonymous => _factory.CreateClient();

    private async Task<HttpClient> LoginClientAsync(string userOrEmail, string password, Guid? orgId = null)
    {
        var client = _factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail, password, organizationId = orgId });
        login.EnsureSuccessStatusCode();
        var body = await login.Content.ReadFromJsonAsync<JsonElement>();
        var token = body.GetProperty("tokens").GetProperty("accessToken").GetString()!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private async Task RegisterConfirmAsync(HttpClient client, string user, string email)
    {
        var reg = await client.PostAsJsonAsync("/api/v1/auth/register",
            new { userName = user, email, password = Pw });
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);
        var userId = (await reg.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("userId").GetGuid();
        var confirm = await client.PostAsJsonAsync("/api/v1/auth/email/confirm",
            new { userId = userId.ToString(), token = _factory.MailBox.GetToken("confirm", email) });
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);
    }

    private async Task<Guid> CreateOrgAsync(HttpClient client, string name)
    {
        var response = await client.PostAsJsonAsync("/api/v1/orgs",
            new { legalName = name, timeZone = "UTC" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("orgId").GetGuid();
    }

    private static object Line(Guid itemId) =>
        new { catalogItemId = itemId, tooth = "11", shade = "A2", material = "Zirconia", quantity = 1, notes = (string?)null };

    private async Task<(HttpClient Authed, Guid OrgId, Guid CaseId)> SeededOrgWithCompletedCaseAsync(string tag)
    {
        await TestDatabaseSetup.ResetAsync();
        var client = Anonymous;
        await RegisterConfirmAsync(client, $"bool{tag}", $"bool{tag}@lab.test");
        var memberless = await LoginClientAsync($"bool{tag}", Pw);
        var orgId = await CreateOrgAsync(memberless, $"Bool Lab {tag}");
        var authed = await LoginClientAsync($"bool{tag}", Pw, orgId);
        var clinic = await authed.PostAsJsonAsync($"/api/v1/orgs/{orgId}/clinics",
            new { name = $"Bool Clinic {tag}", contactName = (string?)null, email = (string?)null, phone = (string?)null, address = (string?)null, preferences = (string?)null, contactConsent = true, preferredChannel = (string?)null });
        var clinicId = (await clinic.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("clinicId").GetGuid();
        var item = await authed.PostAsJsonAsync($"/api/v1/orgs/{orgId}/catalog/items",
            new { code = $"BL{tag}", name = "Bool Crown", category = "Crown", unit = "unit", basePrice = 50m, currency = "USD", description = (string?)null });
        var itemId = (await item.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("itemId").GetGuid();
        var created = await authed.PostAsJsonAsync($"/api/v1/orgs/{orgId}/cases",
            new { clinicId, dentistId = (Guid?)null, patientRef = $"BOOL-{tag}", priority = "Normal", dueDate = (string?)null, notes = (string?)null, lines = new[] { Line(itemId) } });
        var caseId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("caseId").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await authed.PostAsync($"/api/v1/cases/{caseId}/submit", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await authed.PostAsync($"/api/v1/cases/{caseId}/accept", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await authed.PostAsync($"/api/v1/cases/{caseId}/complete", null)).StatusCode);
        return (authed, orgId, caseId);
    }

    private static async Task<int> TotalAsync(HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("total").GetInt32();
    }

    [Theory]
    [InlineData("true", 1)]
    [InlineData("True", 1)]
    [InlineData("1", 1)]
    [InlineData("false", 0)]
    [InlineData("False", 0)]
    [InlineData("0", 0)]
    public async Task IncludeClosed_Accepts_Canonical_And_Numeric(string raw, int expectedTotal)
    {
        var (authed, orgId, _) = await SeededOrgWithCompletedCaseAsync("acc");
        Assert.Equal(expectedTotal, await TotalAsync(authed, $"/api/v1/orgs/{orgId}/cases?includeClosed={raw}&page=1&pageSize=50"));
    }

    [Fact]
    public async Task IncludeClosed_Missing_Carries_Default_And_Invalid_Is_422()
    {
        var (authed, orgId, _) = await SeededOrgWithCompletedCaseAsync("def");
        // Default (missing) excludes the completed case.
        Assert.Equal(0, await TotalAsync(authed, $"/api/v1/orgs/{orgId}/cases?page=1&pageSize=50"));
        // Blank carries the same default.
        Assert.Equal(0, await TotalAsync(authed, $"/api/v1/orgs/{orgId}/cases?includeClosed=&page=1&pageSize=50"));

        foreach (var bad in new[] { "yes", "2", "tru", "-1" })
        {
            var response = await authed.GetAsync($"/api/v1/orgs/{orgId}/cases?includeClosed={bad}");
            Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("validation", body.GetProperty("code").GetString());
        }
    }

    [Fact]
    public async Task IncludeClosed_Interacts_With_Status_Filter_And_Pagination()
    {
        var (authed, orgId, _) = await SeededOrgWithCompletedCaseAsync("mix");
        // Status filter still applies on top of the flag.
        Assert.Equal(1, await TotalAsync(authed, $"/api/v1/orgs/{orgId}/cases?status=Completed&includeClosed=true&page=1&pageSize=50"));
        Assert.Equal(0, await TotalAsync(authed, $"/api/v1/orgs/{orgId}/cases?status=Completed&includeClosed=false&page=1&pageSize=50"));
        Assert.Equal(0, await TotalAsync(authed, $"/api/v1/orgs/{orgId}/cases?status=Draft&includeClosed=true&page=1&pageSize=50"));
        // Pagination metadata survives the flag.
        var page = await authed.GetAsync($"/api/v1/orgs/{orgId}/cases?includeClosed=true&page=2&pageSize=1");
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.Equal(1, (await page.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task Bool_Flags_Reject_Garbage_On_Every_List()
    {
        var (authed, orgId, caseId) = await SeededOrgWithCompletedCaseAsync("all");
        var bad = "maybe";
        var urls = new[]
        {
            $"/api/v1/orgs/{orgId}/cases?includeClosed={bad}",
            $"/api/v1/orgs/{orgId}/tasks?overdueOnly={bad}",
            $"/api/v1/orgs/{orgId}/tickets?overdueOnly={bad}",
            $"/api/v1/cases/{caseId}/tasks?overdueOnly={bad}",
            $"/api/v1/cases/{caseId}/tickets?overdueOnly={bad}",
            $"/api/v1/orgs/{orgId}/clinics?includeInactive={bad}",
            $"/api/v1/orgs/{orgId}/catalog/items?includeInactive={bad}",
            $"/api/v1/orgs/{orgId}/suppliers?includeInactive={bad}",
            $"/api/v1/orgs/{orgId}/inventory/items?isActive={bad}",
            $"/api/v1/orgs/{orgId}/inventory/locations?isActive={bad}",
        };
        foreach (var url in urls)
        {
            var response = await authed.GetAsync(url);
            Assert.True(response.StatusCode == HttpStatusCode.UnprocessableEntity, $"{url} => {response.StatusCode}");
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("validation", body.GetProperty("code").GetString());
        }

        // Numeric forms are accepted on the same flags.
        Assert.Equal(HttpStatusCode.OK, (await authed.GetAsync($"/api/v1/orgs/{orgId}/tasks?overdueOnly=0")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await authed.GetAsync($"/api/v1/orgs/{orgId}/clinics?includeInactive=1")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await authed.GetAsync($"/api/v1/orgs/{orgId}/inventory/locations?isActive=1")).StatusCode);
    }

    [Fact]
    public async Task Malformed_Scalar_Binding_Is_422_Not_500()
    {
        var (authed, orgId, _) = await SeededOrgWithCompletedCaseAsync("mal");
        // Non-numeric page used to 500 through the catch-all handler.
        var page = await authed.GetAsync($"/api/v1/orgs/{orgId}/cases?page=nope");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, page.StatusCode);
        Assert.Equal("validation", (await page.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Bool_Parsing_Does_Not_Weaken_Auth()
    {
        var (authed, orgId, _) = await SeededOrgWithCompletedCaseAsync("sec");
        // Anonymous still 401 even with a valid flag.
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await Anonymous.GetAsync($"/api/v1/orgs/{orgId}/cases?includeClosed=true")).StatusCode);
        // Cross-org still blind/403 even with numeric flags.
        await RegisterConfirmAsync(Anonymous, "boolother", "boolother@lab.test");
        var otherMemberless = await LoginClientAsync("boolother", Pw);
        var otherOrg = await CreateOrgAsync(otherMemberless, "Bool Other Lab");
        var other = await LoginClientAsync("boolother", Pw, otherOrg);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await other.GetAsync($"/api/v1/orgs/{orgId}/cases?includeClosed=1")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await other.GetAsync($"/api/v1/orgs/{orgId}/cases?includeClosed=bogus")).StatusCode);
    }
}
