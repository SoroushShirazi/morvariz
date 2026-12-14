// M05 HTTP acceptance: real WAF host, real JWT middleware, real permission policies.
// Proves CRM/catalog/pricing enforcement over the wire: 401/403/404-blind/409/422.

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class M05ApiTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private readonly ApiFactory _factory;

    public M05ApiTests(ApiFactory factory, TestDatabase database)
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

    [Fact]
    public async Task HttpCycle_Clinic_Dentist_Catalog_Pricing()
    {
        await TestDatabaseSetup.ResetAsync();
        var client = Anonymous;
        await RegisterConfirmAsync(client, "m05owner", "m05owner@lab.test");
        var memberless = await LoginClientAsync("m05owner", Pw);
        var orgId = await CreateOrgAsync(memberless, "M05 Lab");
        var authed = await LoginClientAsync("m05owner", Pw, orgId);

        var clinic = await authed.PostAsJsonAsync($"/api/v1/orgs/{orgId}/clinics",
            new { name = "Riverside Dental", contactName = "Dr. A", email = null as string, phone = null as string, address = null as string, preferences = null as string, contactConsent = true, preferredChannel = null as string });
        Assert.Equal(HttpStatusCode.Created, clinic.StatusCode);
        var clinicId = (await clinic.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("clinicId").GetGuid();

        var dentist = await authed.PostAsJsonAsync($"/api/v1/clinics/{clinicId}/dentists",
            new { fullName = "Dr. Rivera", email = "rivera@dental.test", phone = null as string, specialty = "Prostho" });
        Assert.Equal(HttpStatusCode.Created, dentist.StatusCode);

        var roster = await authed.GetAsync($"/api/v1/clinics/{clinicId}/dentists");
        Assert.Equal(HttpStatusCode.OK, roster.StatusCode);
        Assert.Equal(1, (await roster.Content.ReadFromJsonAsync<JsonElement>()).GetArrayLength());

        var item = await authed.PostAsJsonAsync($"/api/v1/orgs/{orgId}/catalog/items",
            new { code = "ZIR-CRWN", name = "Zirconia Crown", category = "Crown", unit = "unit", basePrice = 120.50m, currency = "USD", description = null as string });
        Assert.Equal(HttpStatusCode.Created, item.StatusCode);
        var itemId = (await item.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("itemId").GetGuid();

        var list = await authed.PostAsJsonAsync($"/api/v1/orgs/{orgId}/price-lists",
            new { name = "2026 Standard", currency = "USD", validFrom = "2026-01-01", validTo = "2026-12-31" });
        Assert.Equal(HttpStatusCode.Created, list.StatusCode);
        var listId = (await list.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("listId").GetGuid();

        var setPrice = await authed.PostAsJsonAsync($"/api/v1/price-lists/{listId}/prices",
            new { itemId, unitPrice = 110.00m });
        Assert.Equal(HttpStatusCode.OK, setPrice.StatusCode);

        var listed = await authed.GetAsync($"/api/v1/catalog/items/{itemId}/price?on=2026-05-01");
        Assert.Equal(HttpStatusCode.OK, listed.StatusCode);
        var listedBody = await listed.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(110.00m, listedBody.GetProperty("unitPrice").GetDecimal());
        Assert.StartsWith("list ", listedBody.GetProperty("basis").GetString());

        var over = await authed.PostAsJsonAsync($"/api/v1/clinics/{clinicId}/price-overrides",
            new { itemId, unitPrice = 99.00m, note = "launch deal" });
        Assert.Equal(HttpStatusCode.OK, over.StatusCode);

        var effective = await authed.GetAsync(
            $"/api/v1/catalog/items/{itemId}/price?clinicId={clinicId}&on=2026-05-01");
        Assert.Equal(HttpStatusCode.OK, effective.StatusCode);
        var effBody = await effective.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(99.00m, effBody.GetProperty("unitPrice").GetDecimal());
        Assert.True(effBody.GetProperty("fromOverride").GetBoolean());

        // Retire keeps history: item still readable, flagged inactive.
        var retire = await authed.PatchAsJsonAsync($"/api/v1/catalog/items/{itemId}/retire",
            new { reason = "replaced by v2" });
        Assert.Equal(HttpStatusCode.OK, retire.StatusCode);
        var after = await authed.GetAsync($"/api/v1/catalog/items/{itemId}");
        Assert.Equal(HttpStatusCode.OK, after.StatusCode);
        Assert.False((await after.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("isActive").GetBoolean());

        // Audit trail covers the business writes: run the relay, then read.
        using (var scope = _factory.Services.CreateScope())
            await scope.ServiceProvider
                .GetRequiredService<DentalLab.Infrastructure.Processing.OutboxRelay>()
                .DispatchDueBatchAsync(CancellationToken.None);
        var audit = await authed.GetAsync($"/api/v1/orgs/{orgId}/audit?page=1&pageSize=50");
        var entries = await audit.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(entries.GetProperty("total").GetInt32() >= 6);
    }

    [Fact]
    public async Task CrossOrg_And_Anonymous_Are_Rejected()
    {
        await TestDatabaseSetup.ResetAsync();
        var client = Anonymous;
        await RegisterConfirmAsync(client, "m05a", "m05a@lab.test");
        var orgA = await CreateOrgAsync(await LoginClientAsync("m05a", Pw), "M05 A");
        var clientA = await LoginClientAsync("m05a", Pw, orgA);
        var clinic = await clientA.PostAsJsonAsync($"/api/v1/orgs/{orgA}/clinics",
            new { name = "Private Clinic", contactName = null as string, email = null as string, phone = null as string, address = null as string, preferences = null as string, contactConsent = true, preferredChannel = null as string });
        Assert.Equal(HttpStatusCode.Created, clinic.StatusCode);
        var clinicId = (await clinic.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("clinicId").GetGuid();

        await RegisterConfirmAsync(client, "m05b", "m05b@lab.test");
        var orgB = await CreateOrgAsync(await LoginClientAsync("m05b", Pw), "M05 B");
        var clientB = await LoginClientAsync("m05b", Pw, orgB);

        // Foreign clinic id → blind 404 (never data, never oracle).
        var cross = await clientB.GetAsync($"/api/v1/clinics/{clinicId}");
        Assert.Equal(HttpStatusCode.NotFound, cross.StatusCode);
        var forged = await clientB.PostAsJsonAsync($"/api/v1/clinics/{clinicId}/dentists",
            new { fullName = "Dr. Sneaky", email = null as string, phone = null as string, specialty = null as string });
        Assert.Equal(HttpStatusCode.NotFound, forged.StatusCode);

        // Anonymous → 401.
        var anon = await Anonymous.GetAsync($"/api/v1/orgs/{orgA}/clinics");
        Assert.Equal(HttpStatusCode.Unauthorized, anon.StatusCode);
    }

    [Fact]
    public async Task Validation_And_Conflict_Shapes()
    {
        await TestDatabaseSetup.ResetAsync();
        var client = Anonymous;
        await RegisterConfirmAsync(client, "m05v", "m05v@lab.test");
        var orgId = await CreateOrgAsync(await LoginClientAsync("m05v", Pw), "M05 V");
        var authed = await LoginClientAsync("m05v", Pw, orgId);

        // Empty name → 422 problem+json.
        var bad = await authed.PostAsJsonAsync($"/api/v1/orgs/{orgId}/clinics",
            new { name = "", contactName = null as string, email = null as string, phone = null as string, address = null as string, preferences = null as string, contactConsent = true, preferredChannel = null as string });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, bad.StatusCode);
        var badBody = await bad.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("validation", badBody.GetProperty("code").GetString());

        var ok = await authed.PostAsJsonAsync($"/api/v1/orgs/{orgId}/clinics",
            new { name = "Dup Clinic", contactName = null as string, email = null as string, phone = null as string, address = null as string, preferences = null as string, contactConsent = true, preferredChannel = null as string });
        Assert.Equal(HttpStatusCode.Created, ok.StatusCode);
        var dup = await authed.PostAsJsonAsync($"/api/v1/orgs/{orgId}/clinics",
            new { name = "Dup Clinic", contactName = null as string, email = null as string, phone = null as string, address = null as string, preferences = null as string, contactConsent = true, preferredChannel = null as string });
        Assert.Equal(HttpStatusCode.Conflict, dup.StatusCode);

        var list = await authed.PostAsJsonAsync($"/api/v1/orgs/{orgId}/price-lists",
            new { name = "L1", currency = "USD", validFrom = "2026-01-01", validTo = "2026-12-31" });
        Assert.Equal(HttpStatusCode.Created, list.StatusCode);
        var overlap = await authed.PostAsJsonAsync($"/api/v1/orgs/{orgId}/price-lists",
            new { name = "L2", currency = "USD", validFrom = "2026-06-01", validTo = "2027-06-01" });
        Assert.Equal(HttpStatusCode.Conflict, overlap.StatusCode);
    }

    [Fact]
    public async Task Member_Without_Permissions_Is_Denied()
    {
        await TestDatabaseSetup.ResetAsync();
        var client = Anonymous;
        await RegisterConfirmAsync(client, "m05perm", "m05perm@lab.test");
        var orgId = await CreateOrgAsync(await LoginClientAsync("m05perm", Pw), "M05 Perm");
        var owner = await LoginClientAsync("m05perm", Pw, orgId);

        await RegisterConfirmAsync(client, "m05tech", "m05tech@lab.test");
        var invite = await owner.PostAsJsonAsync($"/api/v1/orgs/{orgId}/invitations",
            new { email = "m05tech@lab.test", roleIds = new List<Guid>() });
        Assert.Equal(HttpStatusCode.Created, invite.StatusCode);
        var accept = await client.PostAsJsonAsync("/api/v1/invitations/accept",
            new { token = _factory.MailBox.GetToken("invite", "m05tech@lab.test"), userName = "m05techx", password = Pw });
        Assert.Equal(HttpStatusCode.Created, accept.StatusCode);
        var tech = await LoginClientAsync("m05tech", Pw, orgId);

        // No roles → no crm/catalog/pricing grants: writes AND reads denied at the policy boundary.
        var write = await tech.PostAsJsonAsync($"/api/v1/orgs/{orgId}/clinics",
            new { name = "Nope", contactName = null as string, email = null as string, phone = null as string, address = null as string, preferences = null as string, contactConsent = true, preferredChannel = null as string });
        Assert.Equal(HttpStatusCode.Forbidden, write.StatusCode);
        var read = await tech.GetAsync($"/api/v1/orgs/{orgId}/clinics");
        Assert.Equal(HttpStatusCode.Forbidden, read.StatusCode);
        var catalogWrite = await tech.PostAsJsonAsync($"/api/v1/orgs/{orgId}/catalog/items",
            new { code = "X", name = "Nope", category = "Crown", unit = "unit", basePrice = 1m, currency = "USD", description = null as string });
        Assert.Equal(HttpStatusCode.Forbidden, catalogWrite.StatusCode);
    }
}
