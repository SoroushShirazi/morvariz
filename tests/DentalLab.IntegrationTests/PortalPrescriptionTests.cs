// Feature 38: digital prescription integration evidence. Real API host, real
// SQL Test DB. Covers draft with unit-level instructions, server validation,
// revision immutability, history visibility and clinic isolation.

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class PortalPrescriptionTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private readonly ApiFactory _factory;

    public PortalPrescriptionTests(ApiFactory factory, TestDatabase database)
    {
        _factory = factory;
        _ = database;
    }

    private HttpClient Anonymous => _factory.CreateClient();

    private async Task<HttpClient> LoginAsync(string userOrEmail, Guid? orgId = null)
    {
        var client = _factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail, password = Pw, organizationId = orgId });
        login.EnsureSuccessStatusCode();
        var body = await login.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            body.GetProperty("tokens").GetProperty("accessToken").GetString());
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

    private async Task<Guid> CreateClinicAsync(HttpClient owner, Guid orgId, string name)
    {
        var response = await owner.PostAsJsonAsync($"/api/v1/orgs/{orgId}/clinics",
            new { name, contactName = (string?)null, email = (string?)null, phone = (string?)null, address = (string?)null, preferences = (string?)null, contactConsent = true, preferredChannel = (string?)null });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("clinicId").GetGuid();
    }

    private async Task<Guid> CreateCatalogItemAsync(HttpClient owner, Guid orgId, string code)
    {
        var item = await owner.PostAsJsonAsync($"/api/v1/orgs/{orgId}/catalog/items",
            new { code, name = "Prescription Crown", category = "Crown", unit = "unit", basePrice = 90m, currency = "USD", description = (string?)null });
        Assert.Equal(HttpStatusCode.Created, item.StatusCode);
        return (await item.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("itemId").GetGuid();
    }

    private async Task InvitePortalAsync(HttpClient owner, Guid orgId, Guid clinicId, string email, string user)
    {
        await owner.PostAsJsonAsync($"/api/v1/clinics/{clinicId}/dentists",
            new { fullName = "Rx Dentist", email, phone = (string?)null, specialty = (string?)null });
        var roles = await owner.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{orgId}/roles");
        var roleId = roles.EnumerateArray().Single(r => r.GetProperty("name").GetString() == "Dentist").GetProperty("roleId").GetGuid();
        var invite = await owner.PostAsJsonAsync($"/api/v1/orgs/{orgId}/invitations",
            new { email, roleIds = new[] { roleId }, clinicId });
        Assert.Equal(HttpStatusCode.Created, invite.StatusCode);
        var accept = await Anonymous.PostAsJsonAsync("/api/v1/invitations/accept",
            new { token = _factory.MailBox.GetToken("invite", email), userName = user, password = Pw });
        Assert.Equal(HttpStatusCode.Created, accept.StatusCode);
    }

    private sealed record Setup(HttpClient Owner, HttpClient Dentist, HttpClient DentistB, Guid OrgId, Guid ClinicA, Guid ClinicB, Guid ItemA);

    private async Task<Setup> SetupAsync(string tag)
    {
        await TestDatabaseSetup.ResetAsync();
        await RegisterConfirmAsync(Anonymous, $"rxowner{tag}", $"rxowner{tag}@lab.test");
        var memberless = await LoginAsync($"rxowner{tag}");
        var orgId = await CreateOrgAsync(memberless, $"Rx Lab {tag}");
        var owner = await LoginAsync($"rxowner{tag}", orgId);
        var clinicA = await CreateClinicAsync(owner, orgId, $"Rx Clinic A {tag}");
        var clinicB = await CreateClinicAsync(owner, orgId, $"Rx Clinic B {tag}");
        var itemA = await CreateCatalogItemAsync(owner, orgId, $"RX{tag}");
        await InvitePortalAsync(owner, orgId, clinicA, $"rxa{tag}@clinic.test", $"rxa{tag}");
        await InvitePortalAsync(owner, orgId, clinicB, $"rxb{tag}@clinic.test", $"rxb{tag}");
        var dentist = await LoginAsync($"rxa{tag}", orgId);
        var dentistB = await LoginAsync($"rxb{tag}", orgId);
        return new Setup(owner, dentist, dentistB, orgId, clinicA, clinicB, itemA);
    }

    private static object Line(Guid itemId, string tooth, string? notes = null) => new
    {
        catalogItemId = itemId, tooth, shade = "A2", material = "Zirconia",
        quantity = 1, shadeSystem = "Vita Classical", implantSystem = (string?)null,
        implantComponentRef = (string?)null, notes
    };

    [Fact]
    public async Task Draft_Persists_Unit_Level_Instructions_And_Submits_Idempotently()
    {
        var s = await SetupAsync("d1");
        var created = await s.Dentist.PostAsJsonAsync("/api/v1/portal/orders", new
        {
            patientRef = "RX-P1", priority = "Normal", dueDate = (string?)null, notes = "Handle with care",
            dentistId = (Guid?)null,
            lines = new[] { Line(s.ItemA, "21", "Margin: chamfer"), Line(s.ItemA, "22", "Stump shade B1") }
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var caseId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("caseId").GetGuid();

        var detail = await s.Dentist.GetFromJsonAsync<JsonElement>($"/api/v1/portal/cases/{caseId}");
        var lines = detail.GetProperty("lines").EnumerateArray().ToList();
        Assert.Equal(2, lines.Count);
        Assert.Contains(lines, l => l.GetProperty("tooth").GetString() == "21"
            && (l.TryGetProperty("notes", out var n) ? n.GetString() : null) == "Margin: chamfer");

        Assert.Equal(HttpStatusCode.OK, (await s.Dentist.PostAsync($"/api/v1/portal/orders/{caseId}/submit", null)).StatusCode);
        // Retry-safe resubmit of an already-submitted draft.
        Assert.Equal(HttpStatusCode.OK, (await s.Dentist.PostAsync($"/api/v1/portal/orders/{caseId}/submit", null)).StatusCode);

        var history = await s.Dentist.GetFromJsonAsync<JsonElement>($"/api/v1/portal/cases/{caseId}/prescription-history");
        var actions = history.GetProperty("events").EnumerateArray().Select(e => e.GetProperty("action").GetString()).ToList();
        Assert.Contains("case.created", actions);
        Assert.Contains("case.submitted", actions);
    }

    [Fact]
    public async Task Server_Rejects_Invalid_Tooth_And_Retired_Catalog_Item()
    {
        var s = await SetupAsync("d2");
        var badTooth = await s.Dentist.PostAsJsonAsync("/api/v1/portal/orders", new
        {
            patientRef = "RX-P2", priority = "Normal", dueDate = (string?)null, notes = (string?)null,
            dentistId = (Guid?)null, lines = new[] { Line(s.ItemA, "99") }
        });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, badTooth.StatusCode);

        // Retire the catalog item, then verify new drafts referencing it are rejected.
        var retire = await s.Owner.PatchAsJsonAsync($"/api/v1/catalog/items/{s.ItemA}/retire",
            new { reason = "Superseded by new ceramic" });
        Assert.Equal(HttpStatusCode.OK, retire.StatusCode);
        var retired = await s.Dentist.PostAsJsonAsync("/api/v1/portal/orders", new
        {
            patientRef = "RX-P2", priority = "Normal", dueDate = (string?)null, notes = (string?)null,
            dentistId = (Guid?)null, lines = new[] { Line(s.ItemA, "21") }
        });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, retired.StatusCode);
    }

    [Fact]
    public async Task Clinic_Revision_Creates_Immutable_History_And_Returns_To_Submitted()
    {
        var s = await SetupAsync("d3");
        var created = await s.Dentist.PostAsJsonAsync("/api/v1/portal/orders", new
        {
            patientRef = "RX-P3", priority = "Normal", dueDate = (string?)null, notes = "Original",
            dentistId = (Guid?)null, lines = new[] { Line(s.ItemA, "21") }
        });
        var caseId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("caseId").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await s.Dentist.PostAsync($"/api/v1/portal/orders/{caseId}/submit", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await s.Owner.PostAsync($"/api/v1/cases/{caseId}/accept", null)).StatusCode);

        var revision = await s.Dentist.PostAsJsonAsync($"/api/v1/portal/orders/{caseId}/revision", new
        {
            reason = "Shade correction requested", notes = "Updated instructions", dueDate = (string?)null, priority = "Rush"
        });
        Assert.Equal(HttpStatusCode.OK, revision.StatusCode);

        var detail = await s.Dentist.GetFromJsonAsync<JsonElement>($"/api/v1/portal/cases/{caseId}");
        Assert.Equal("Submitted", detail.GetProperty("status").GetString());

        var history = await s.Dentist.GetFromJsonAsync<JsonElement>($"/api/v1/portal/cases/{caseId}/prescription-history");
        var actions = history.GetProperty("events").EnumerateArray().Select(e => e.GetProperty("action").GetString()).ToList();
        Assert.Contains("case.revised", actions);
        var revisions = history.GetProperty("revisions").EnumerateArray().ToList();
        var mine = Assert.Single(revisions);
        Assert.Equal("Shade correction requested", mine.GetProperty("reason").GetString());
    }

    [Fact]
    public async Task Revision_And_History_Are_Clinic_Isolated_And_Terminal_Cases_Locked()
    {
        var s = await SetupAsync("d4");
        var created = await s.Dentist.PostAsJsonAsync("/api/v1/portal/orders", new
        {
            patientRef = "RX-P4", priority = "Normal", dueDate = (string?)null, notes = (string?)null,
            dentistId = (Guid?)null, lines = new[] { Line(s.ItemA, "21") }
        });
        var caseId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("caseId").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await s.Dentist.PostAsync($"/api/v1/portal/orders/{caseId}/submit", null)).StatusCode);

        // Other clinic: blind 404 on history and revision.
        Assert.Equal(HttpStatusCode.NotFound,
            (await s.DentistB.GetAsync($"/api/v1/portal/cases/{caseId}/prescription-history")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await s.DentistB.PostAsJsonAsync($"/api/v1/portal/orders/{caseId}/revision",
                new { reason = "Trying cross-clinic", notes = (string?)null, dueDate = (string?)null, priority = (string?)null })).StatusCode);

        // Terminal state cannot be revised through the portal.
        Assert.Equal(HttpStatusCode.OK, (await s.Owner.PostAsync($"/api/v1/cases/{caseId}/accept", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await s.Owner.PostAsync($"/api/v1/cases/{caseId}/complete", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await s.Dentist.PostAsJsonAsync($"/api/v1/portal/orders/{caseId}/revision",
                new { reason = "Too late", notes = (string?)null, dueDate = (string?)null, priority = (string?)null })).StatusCode);
    }
}
