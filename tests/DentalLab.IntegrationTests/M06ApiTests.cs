// M06 HTTP acceptance: real WAF host, real JWT middleware, real permission policies.
// Proves case enforcement over the wire: 401/403/404-blind/409/422 + full transition cycle.

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class M06ApiTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private readonly ApiFactory _factory;

    public M06ApiTests(ApiFactory factory, TestDatabase database)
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

    private static object Line(Guid itemId, string tooth = "11", string shade = "A2") =>
        new { catalogItemId = itemId, tooth, shade, material = "Zirconia", quantity = 1, notes = (string?)null };

    private async Task<(Guid ClinicId, Guid ItemId)> FixturesAsync(HttpClient authed, Guid orgId, string suffix)
    {
        var clinic = await authed.PostAsJsonAsync($"/api/v1/orgs/{orgId}/clinics",
            new { name = $"HTTP Clinic {suffix}", contactName = (string?)null, email = (string?)null, phone = (string?)null, address = (string?)null, preferences = (string?)null, contactConsent = true, preferredChannel = (string?)null });
        Assert.Equal(HttpStatusCode.Created, clinic.StatusCode);
        var clinicId = (await clinic.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("clinicId").GetGuid();
        var item = await authed.PostAsJsonAsync($"/api/v1/orgs/{orgId}/catalog/items",
            new { code = $"HTT-{suffix}", name = "HTTP Crown", category = "Crown", unit = "unit", basePrice = 50m, currency = "USD", description = (string?)null });
        Assert.Equal(HttpStatusCode.Created, item.StatusCode);
        var itemId = (await item.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("itemId").GetGuid();
        return (clinicId, itemId);
    }

    [Fact]
    public async Task HttpCycle_Create_Submit_Accept_Complete()
    {
        await TestDatabaseSetup.ResetAsync();
        var client = Anonymous;
        await RegisterConfirmAsync(client, "m06owner", "m06owner@lab.test");
        var memberless = await LoginClientAsync("m06owner", Pw);
        var orgId = await CreateOrgAsync(memberless, "M06 Lab");
        var authed = await LoginClientAsync("m06owner", Pw, orgId);
        var (clinicId, itemId) = await FixturesAsync(authed, orgId, "c1");

        var created = await authed.PostAsJsonAsync($"/api/v1/orgs/{orgId}/cases",
            new { clinicId, dentistId = (Guid?)null, patientRef = "HTTP-1", priority = "Rush", dueDate = (string?)null, notes = (string?)null, lines = new[] { Line(itemId) } });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var createdBody = await created.Content.ReadFromJsonAsync<JsonElement>();
        var caseId = createdBody.GetProperty("caseId").GetGuid();
        Assert.Equal(0, createdBody.GetProperty("duplicateWarnings").GetArrayLength());

        Assert.Equal(HttpStatusCode.OK, (await authed.PostAsync($"/api/v1/cases/{caseId}/submit", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await authed.PostAsync($"/api/v1/cases/{caseId}/accept", null)).StatusCode);

        var detail = await authed.GetAsync($"/api/v1/cases/{caseId}");
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
        Assert.Equal("Accepted", (await detail.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());

        var lines = await authed.GetAsync($"/api/v1/cases/{caseId}/lines");
        var lineBody = await lines.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(50m, lineBody[0].GetProperty("snapshotUnitPrice").GetDecimal());

        Assert.Equal(HttpStatusCode.OK, (await authed.PostAsync($"/api/v1/cases/{caseId}/complete", null)).StatusCode);
    }

    [Fact]
    public async Task Http_Draft_Correction_Works_Until_Submit()
    {
        await TestDatabaseSetup.ResetAsync();
        var client = Anonymous;
        await RegisterConfirmAsync(client, "m06draft", "m06draft@lab.test");
        var memberless = await LoginClientAsync("m06draft", Pw);
        var orgId = await CreateOrgAsync(memberless, "M06 Draft Lab");
        var authed = await LoginClientAsync("m06draft", Pw, orgId);
        var (clinicId, itemId) = await FixturesAsync(authed, orgId, "d1");

        var created = await authed.PostAsJsonAsync($"/api/v1/orgs/{orgId}/cases",
            new { clinicId, dentistId = (Guid?)null, patientRef = "DRAFT-1", priority = "Normal", dueDate = (string?)null, notes = (string?)null, lines = new[] { Line(itemId) } });
        var caseId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("caseId").GetGuid();

        var updated = await authed.PutAsJsonAsync($"/api/v1/cases/{caseId}/draft",
            new { dentistId = (Guid?)null, patientRef = "DRAFT-1b", priority = "Rush", dueDate = (string?)null, notes = "edited", lines = new[] { Line(itemId, "12", "B1") } });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        var detail = await authed.GetAsync($"/api/v1/cases/{caseId}");
        var detailBody = await detail.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("DRAFT-1b", detailBody.GetProperty("patientRef").GetString());
        Assert.Equal("Rush", detailBody.GetProperty("priority").GetString());

        Assert.Equal(HttpStatusCode.OK, (await authed.PostAsync($"/api/v1/cases/{caseId}/submit", null)).StatusCode);
        var late = await authed.PutAsJsonAsync($"/api/v1/cases/{caseId}/draft",
            new { dentistId = (Guid?)null, patientRef = "DRAFT-1c", priority = "Normal", dueDate = (string?)null, notes = (string?)null, lines = new[] { Line(itemId) } });
        Assert.Equal(HttpStatusCode.Conflict, late.StatusCode);
    }

    [Fact]
    public async Task Http_Invalid_Intake_Is_422_And_Bad_Transition_Is_409()
    {
        await TestDatabaseSetup.ResetAsync();
        var client = Anonymous;
        await RegisterConfirmAsync(client, "m06neg", "m06neg@lab.test");
        var memberless = await LoginClientAsync("m06neg", Pw);
        var orgId = await CreateOrgAsync(memberless, "M06 Neg Lab");
        var authed = await LoginClientAsync("m06neg", Pw, orgId);
        var (clinicId, itemId) = await FixturesAsync(authed, orgId, "n1");

        // Missing shade → 422 (REQ-CSE-01).
        var noShade = await authed.PostAsJsonAsync($"/api/v1/orgs/{orgId}/cases",
            new { clinicId, dentistId = (Guid?)null, patientRef = "HTTP-2", priority = "Normal", dueDate = (string?)null, notes = (string?)null, lines = new[] { Line(itemId, "11", "") } });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, noShade.StatusCode);

        // Bad tooth → 422.
        var badTooth = await authed.PostAsJsonAsync($"/api/v1/orgs/{orgId}/cases",
            new { clinicId, dentistId = (Guid?)null, patientRef = "HTTP-2", priority = "Normal", dueDate = (string?)null, notes = (string?)null, lines = new[] { Line(itemId, "99") } });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, badTooth.StatusCode);

        var created = await authed.PostAsJsonAsync($"/api/v1/orgs/{orgId}/cases",
            new { clinicId, dentistId = (Guid?)null, patientRef = "HTTP-3", priority = "Normal", dueDate = (string?)null, notes = (string?)null, lines = new[] { Line(itemId) } });
        var caseId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("caseId").GetGuid();

        // Accept while draft → 409.
        Assert.Equal(HttpStatusCode.Conflict, (await authed.PostAsync($"/api/v1/cases/{caseId}/accept", null)).StatusCode);
        // Reject without reason → 422.
        var noReason = await authed.PostAsJsonAsync($"/api/v1/cases/{caseId}/reject", new { reason = "" });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, noReason.StatusCode);
    }

    [Fact]
    public async Task Http_Null_Case_Lines_Are_422_With_Field_Error_And_Correlation()
    {
        await TestDatabaseSetup.ResetAsync();
        var client = Anonymous;
        await RegisterConfirmAsync(client, "m06null", "m06null@lab.test");
        var memberless = await LoginClientAsync("m06null", Pw);
        var orgId = await CreateOrgAsync(memberless, "M06 Null Lab");
        var authed = await LoginClientAsync("m06null", Pw, orgId);
        var (clinicId, itemId) = await FixturesAsync(authed, orgId, "nl");

        // null collection and a collection containing a null element used to NRE → 500.
        foreach (var lines in new object?[] { null, new object?[] { null } })
        {
            var response = await authed.PostAsJsonAsync($"/api/v1/orgs/{orgId}/cases",
                new { clinicId, dentistId = (Guid?)null, patientRef = "HTTP-NULL", priority = "Normal", dueDate = (string?)null, notes = (string?)null, lines });
            Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
            Assert.Contains("application/problem+json",
                response.Content.Headers.ContentType?.ToString() ?? string.Empty);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("validation", body.GetProperty("code").GetString());
            Assert.True(body.GetProperty("errors").TryGetProperty("Lines", out var fieldErrors));
            Assert.True(fieldErrors.GetArrayLength() > 0);
            Assert.True(response.Headers.TryGetValues("X-Correlation-ID", out var values));
            Assert.Equal(string.Concat(values), body.GetProperty("correlationId").GetString());
        }

        // The same shape with a real line still succeeds (fixture remains usable).
        var ok = await authed.PostAsJsonAsync($"/api/v1/orgs/{orgId}/cases",
            new { clinicId, dentistId = (Guid?)null, patientRef = "HTTP-NULL-OK", priority = "Normal", dueDate = (string?)null, notes = (string?)null, lines = new[] { Line(itemId) } });
        Assert.Equal(HttpStatusCode.Created, ok.StatusCode);
    }

    [Fact]
    public async Task Http_Anonymous_CrossOrg_And_Roleless_Are_Denied()
    {
        await TestDatabaseSetup.ResetAsync();
        var client = Anonymous;
        await RegisterConfirmAsync(client, "m06sec", "m06sec@lab.test");
        var memberless = await LoginClientAsync("m06sec", Pw);
        var orgId = await CreateOrgAsync(memberless, "M06 Sec Lab");
        var authed = await LoginClientAsync("m06sec", Pw, orgId);
        var (clinicId, itemId) = await FixturesAsync(authed, orgId, "s1");
        var created = await authed.PostAsJsonAsync($"/api/v1/orgs/{orgId}/cases",
            new { clinicId, dentistId = (Guid?)null, patientRef = "HTTP-4", priority = "Normal", dueDate = (string?)null, notes = (string?)null, lines = new[] { Line(itemId) } });
        var caseId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("caseId").GetGuid();

        // Anonymous → 401.
        Assert.Equal(HttpStatusCode.Unauthorized, (await Anonymous.GetAsync($"/api/v1/cases/{caseId}")).StatusCode);

        // Second org → blind 404 on the case, 403 on the foreign org path.
        await RegisterConfirmAsync(client, "m06other", "m06other@lab.test");
        var otherMemberless = await LoginClientAsync("m06other", Pw);
        var otherOrg = await CreateOrgAsync(otherMemberless, "M06 Other Lab");
        var other = await LoginClientAsync("m06other", Pw, otherOrg);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/v1/cases/{caseId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await other.GetAsync($"/api/v1/orgs/{orgId}/cases?includeClosed=true")).StatusCode);
    }
}
