// G06-S1 dentist-portal scope: invitation-with-clinic-binding, scope record on
// accept, portal claim on login, ceiling guards, confinement. Real WAF host,
// Test DB only. No portal UI yet (S2); accept/login/confinement via HTTP.

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using DentalLab.Application.Identity;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class DentistPortalScopeTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private readonly ApiFactory _factory;

    public DentistPortalScopeTests(ApiFactory factory, TestDatabase database)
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

    private static string? JwtClaim(string accessToken, string name)
    {
        // Middle segment is the payload JSON (base64url, no padding). No signature
        // check: the token just came from our own login over the test host.
        var parts = accessToken.Split('.');
        Assert.Equal(3, parts.Length);
        var payload = parts[1].Replace('-', '+').Replace('_', '/');
        payload = payload.PadRight(payload.Length + ((4 - payload.Length % 4) % 4), '=');
        var json = JsonSerializer.Deserialize<JsonElement>(
            Convert.FromBase64String(payload));
        return json.TryGetProperty(name, out var value) ? value.GetString() : null;
    }

    private static string AccessTokenOf(JsonElement loginBody) =>
        loginBody.GetProperty("tokens").GetProperty("accessToken").GetString()!;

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

    private async Task<Guid> CreateClinicAsync(HttpClient authed, Guid orgId, string name)
    {
        var response = await authed.PostAsJsonAsync($"/api/v1/orgs/{orgId}/clinics",
            new { name, contactName = (string?)null, email = (string?)null, phone = (string?)null, address = (string?)null, preferences = (string?)null, contactConsent = true, preferredChannel = (string?)null });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("clinicId").GetGuid();
    }

    private async Task AddDentistAsync(HttpClient authed, Guid clinicId, string fullName, string email)
    {
        var response = await authed.PostAsJsonAsync($"/api/v1/clinics/{clinicId}/dentists",
            new { fullName, email, phone = (string?)null, specialty = (string?)null });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    private async Task<Dictionary<string, Guid>> RolesByNameAsync(HttpClient authed, Guid orgId)
    {
        var roles = await authed.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{orgId}/roles");
        return roles.EnumerateArray().ToDictionary(
            r => r.GetProperty("name").GetString()!, r => r.GetProperty("roleId").GetGuid());
    }

    private sealed record ScopeSetup(
        HttpClient Owner, Guid OrgId, Guid ClinicId, Guid DentistRoleId, Guid AdminRoleId);

    private async Task<ScopeSetup> SetupAsync(string tag)
    {
        await TestDatabaseSetup.ResetAsync();
        var client = Anonymous;
        await RegisterConfirmAsync(client, $"scopeowner{tag}", $"scopeowner{tag}@lab.test");
        var memberless = await LoginClientAsync($"scopeowner{tag}", Pw);
        var orgId = await CreateOrgAsync(memberless, $"Scope Lab {tag}");
        var owner = await LoginClientAsync($"scopeowner{tag}", Pw, orgId);
        var clinicId = await CreateClinicAsync(owner, orgId, $"Scope Clinic {tag}");
        var roles = await RolesByNameAsync(owner, orgId);
        Assert.True(roles.ContainsKey("Dentist"));
        return new ScopeSetup(owner, orgId, clinicId, roles["Dentist"], roles["Administrator"]);
    }

    private static object Invite(string email, Guid[] roleIds, Guid? clinicId) =>
        new { email, roleIds, clinicId };

    [Fact]
    public async Task Invite_Accept_Creates_Scope_With_Claim_And_Confinement()
    {
        var setup = await SetupAsync("s1");
        const string dentistEmail = "scopedent@lab.test";
        await AddDentistAsync(setup.Owner, setup.ClinicId, "Scoped Dentist", dentistEmail);

        // Clinic-bound invite defaults to the Dentist role when none is given.
        var invite = await setup.Owner.PostAsJsonAsync($"/api/v1/orgs/{setup.OrgId}/invitations",
            Invite(dentistEmail, [], setup.ClinicId));
        Assert.Equal(HttpStatusCode.Created, invite.StatusCode);

        var pending = await setup.Owner.GetFromJsonAsync<JsonElement>(
            $"/api/v1/orgs/{setup.OrgId}/invitations");
        var listed = pending.EnumerateArray().Single(i => i.GetProperty("email").GetString() == dentistEmail);
        Assert.Equal(setup.ClinicId, listed.GetProperty("clinicId").GetGuid());

        var accept = await Anonymous.PostAsJsonAsync("/api/v1/invitations/accept",
            new { token = _factory.MailBox.GetToken("invite", dentistEmail), userName = "scopedent", password = Pw });
        Assert.Equal(HttpStatusCode.Created, accept.StatusCode);
        var scopedMembershipId = (await accept.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("membershipId").GetGuid();

        var login = await Anonymous.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = dentistEmail, password = Pw, organizationId = setup.OrgId });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var token = AccessTokenOf(await login.Content.ReadFromJsonAsync<JsonElement>());
        Assert.Equal(setup.ClinicId.ToString(), JwtClaim(token, "portal_clinic"));

        var scoped = _factory.CreateClient();
        scoped.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        // Effective permissions are exactly the dentist baseline.
        var effective = await setup.Owner.GetFromJsonAsync<JsonElement>(
            $"/api/v1/memberships/{scopedMembershipId}/effective-permissions");
        var perms = effective.GetProperty("permissions").EnumerateArray()
            .Select(p => p.GetProperty("permission").GetString()!)
            .OrderBy(p => p, StringComparer.Ordinal).ToList();
        Assert.Equal(
            PermissionCatalog.DentistRolePermissions.OrderBy(p => p, StringComparer.Ordinal).ToList(), perms);

        // Confinement: authenticated (not 401) but forbidden everywhere outside the portal.
        Assert.Equal(HttpStatusCode.Forbidden,
            (await scoped.PostAsJsonAsync($"/api/v1/orgs/{setup.OrgId}/cases", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await scoped.GetAsync($"/api/v1/orgs/{setup.OrgId}/members")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await scoped.PostAsJsonAsync($"/api/v1/orgs/{setup.OrgId}/invitations",
                Invite("other@lab.test", [], null))).StatusCode);

        // Owner tokens carry no portal claim.
        var ownerLogin = await setup.Owner.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = $"scopeowners1@lab.test", password = Pw, organizationId = setup.OrgId });
        Assert.Equal(HttpStatusCode.OK, ownerLogin.StatusCode);
        Assert.Null(JwtClaim(AccessTokenOf(await ownerLogin.Content.ReadFromJsonAsync<JsonElement>()), "portal_clinic"));
    }

    [Fact]
    public async Task Invite_Binding_Requires_Roster_Match_Same_Org_And_Ceiling()
    {
        var setup = await SetupAsync("s2");
        var roles = await RolesByNameAsync(setup.Owner, setup.OrgId);

        // Unknown email for the clinic roster → 422.
        var noRoster = await setup.Owner.PostAsJsonAsync($"/api/v1/orgs/{setup.OrgId}/invitations",
            Invite("stranger@lab.test", [setup.DentistRoleId], setup.ClinicId));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, noRoster.StatusCode);

        // Roster match exists, but Administrator is above the ceiling → 422.
        await AddDentistAsync(setup.Owner, setup.ClinicId, "Ceiling Dentist", "ceiling@lab.test");
        var nonCeiling = await setup.Owner.PostAsJsonAsync($"/api/v1/orgs/{setup.OrgId}/invitations",
            Invite("ceiling@lab.test", [setup.AdminRoleId], setup.ClinicId));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, nonCeiling.StatusCode);

        // Cross-org clinic id → blind 404.
        var other = Anonymous;
        await RegisterConfirmAsync(other, "scopeother", "scopeother@lab.test");
        var otherMemberless = await LoginClientAsync("scopeother", Pw);
        var otherOrg = await CreateOrgAsync(otherMemberless, "Scope Other Lab");
        var otherOwner = await LoginClientAsync("scopeother", Pw, otherOrg);
        var foreignClinic = await CreateClinicAsync(otherOwner, otherOrg, "Foreign Clinic");
        await AddDentistAsync(otherOwner, foreignClinic, "Foreign Dentist", "foreign@lab.test");
        var foreign = await setup.Owner.PostAsJsonAsync($"/api/v1/orgs/{setup.OrgId}/invitations",
            Invite("foreign@lab.test", [setup.DentistRoleId], foreignClinic));
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        _ = roles;
    }

    [Fact]
    public async Task SetRoles_Escalation_Blocked_For_Scoped_Membership()
    {
        var setup = await SetupAsync("s3");
        await AddDentistAsync(setup.Owner, setup.ClinicId, "Guarded Dentist", "guarded@lab.test");
        Assert.Equal(HttpStatusCode.Created, (await setup.Owner.PostAsJsonAsync(
            $"/api/v1/orgs/{setup.OrgId}/invitations",
            Invite("guarded@lab.test", [setup.DentistRoleId], setup.ClinicId))).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await Anonymous.PostAsJsonAsync("/api/v1/invitations/accept",
            new { token = _factory.MailBox.GetToken("invite", "guarded@lab.test"), userName = "guarded", password = Pw })).StatusCode);

        var members = await setup.Owner.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{setup.OrgId}/members");
        var scopedId = members.EnumerateArray()
            .Single(m => m.GetProperty("email").GetString() == "guarded@lab.test")
            .GetProperty("membershipId").GetGuid();
        var memberRole = (await RolesByNameAsync(setup.Owner, setup.OrgId))["Member"];

        // Granting Member (users.read, above ceiling) to the scoped member → 403.
        var escalate = await setup.Owner.PutAsJsonAsync($"/api/v1/memberships/{scopedId}/roles",
            new { roleIds = new[] { memberRole } });
        Assert.Equal(HttpStatusCode.Forbidden, escalate.StatusCode);

        // Re-granting the Dentist role itself stays allowed.
        var same = await setup.Owner.PutAsJsonAsync($"/api/v1/memberships/{scopedId}/roles",
            new { roleIds = new[] { setup.DentistRoleId } });
        Assert.Equal(HttpStatusCode.OK, same.StatusCode);
    }

    [Fact]
    public async Task SetPermissions_Ceiling_Guard_Blocks_Privilege_Creep()
    {
        var setup = await SetupAsync("s4");
        await AddDentistAsync(setup.Owner, setup.ClinicId, "Creep Dentist", "creep@lab.test");
        Assert.Equal(HttpStatusCode.Created, (await setup.Owner.PostAsJsonAsync(
            $"/api/v1/orgs/{setup.OrgId}/invitations",
            Invite("creep@lab.test", [setup.DentistRoleId], setup.ClinicId))).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await Anonymous.PostAsJsonAsync("/api/v1/invitations/accept",
            new { token = _factory.MailBox.GetToken("invite", "creep@lab.test"), userName = "creep", password = Pw })).StatusCode);

        // Widening the Dentist role (held by a scoped member) above the ceiling → 403.
        var widen = await setup.Owner.PutAsJsonAsync($"/api/v1/roles/{setup.DentistRoleId}/permissions",
            new { permissions = new[] { "portal.read", "cases.read" } });
        Assert.Equal(HttpStatusCode.Forbidden, widen.StatusCode);

        // Re-saving the ceiling itself stays allowed.
        var same = await setup.Owner.PutAsJsonAsync($"/api/v1/roles/{setup.DentistRoleId}/permissions",
            new { permissions = PermissionCatalog.PortalCeiling.OrderBy(p => p, StringComparer.Ordinal).ToArray() });
        Assert.Equal(HttpStatusCode.OK, same.StatusCode);
    }

    [Fact]
    public async Task Suspend_Kills_Scoped_Access()
    {
        var setup = await SetupAsync("s5");
        await AddDentistAsync(setup.Owner, setup.ClinicId, "Suspended Dentist", "suspended@lab.test");
        Assert.Equal(HttpStatusCode.Created, (await setup.Owner.PostAsJsonAsync(
            $"/api/v1/orgs/{setup.OrgId}/invitations",
            Invite("suspended@lab.test", [setup.DentistRoleId], setup.ClinicId))).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await Anonymous.PostAsJsonAsync("/api/v1/invitations/accept",
            new { token = _factory.MailBox.GetToken("invite", "suspended@lab.test"), userName = "suspended", password = Pw })).StatusCode);

        var members = await setup.Owner.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{setup.OrgId}/members");
        var scopedId = members.EnumerateArray()
            .Single(m => m.GetProperty("email").GetString() == "suspended@lab.test")
            .GetProperty("membershipId").GetGuid();

        // Capture a live token, then suspend: issued tokens must die at the
        // middleware (401) and fresh logins are refused (403, no active membership).
        var preLogin = await Anonymous.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = "suspended@lab.test", password = Pw, organizationId = setup.OrgId });
        Assert.Equal(HttpStatusCode.OK, preLogin.StatusCode);
        var preToken = AccessTokenOf(await preLogin.Content.ReadFromJsonAsync<JsonElement>());
        var preClient = _factory.CreateClient();
        preClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", preToken);

        Assert.Equal(HttpStatusCode.OK, (await setup.Owner.PatchAsJsonAsync(
            $"/api/v1/memberships/{scopedId}/suspend", new { reason = "left the clinic" })).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized,
            (await preClient.GetAsync($"/api/v1/orgs/{setup.OrgId}/members")).StatusCode);
        var login = await Anonymous.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = "suspended@lab.test", password = Pw, organizationId = setup.OrgId });
        Assert.Equal(HttpStatusCode.Forbidden, login.StatusCode);
    }


    private static object PortalOrder(string patientRef, object[] lines, string? dentistId = null) =>
        new
        {
            patientRef, priority = "Normal", dueDate = (string?)null, notes = (string?)null,
            dentistId, lines,
        };

    private static object PortalLine(string catalogItemId, string tooth = "11", string shade = "A2") =>
        new { catalogItemId, tooth, shade, material = (string?)null, quantity = 1 };

    private async Task<HttpClient> LoginScopedAsync(string email)
    {
        var login = await Anonymous.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = email, password = Pw });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var scoped = _factory.CreateClient();
        scoped.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", AccessTokenOf(await login.Content.ReadFromJsonAsync<JsonElement>()));
        return scoped;
    }

    private async Task<Guid> SeedCatalogItemAsync(HttpClient owner, Guid orgId, string code)
    {
        var item = await owner.PostAsJsonAsync($"/api/v1/orgs/{orgId}/catalog/items",
            new { code, name = $"Portal {code}", category = "Crown", unit = "unit", basePrice = 90, currency = "USD", description = (string?)null });
        Assert.Equal(HttpStatusCode.Created, item.StatusCode);
        return (await item.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("itemId").GetGuid();
    }

    private async Task<Guid> AcceptDentistAsync(HttpClient owner, Guid orgId, Guid clinicId, string email, Guid[] roleIds)
    {
        await AddDentistAsync(owner, clinicId, "Portal Order Dentist", email);
        var invite = await owner.PostAsJsonAsync($"/api/v1/orgs/{orgId}/invitations",
            Invite(email, roleIds, clinicId));
        Assert.Equal(HttpStatusCode.Created, invite.StatusCode);
        var accept = await Anonymous.PostAsJsonAsync("/api/v1/invitations/accept",
            new { token = _factory.MailBox.GetToken("invite", email), userName = email.Split('@')[0].Replace(".", ""), password = Pw });
        Assert.Equal(HttpStatusCode.Created, accept.StatusCode);
        return (await accept.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("membershipId").GetGuid();
    }

    [Fact]
    public async Task Portal_Order_Create_Edit_Submit_Drain_Stays_Scoped()
    {
        var setup = await SetupAsync("po1");
        const string dentistEmail = "portalorder@lab.test";
        await AcceptDentistAsync(setup.Owner, setup.OrgId, setup.ClinicId, dentistEmail, []);
        var scoped = await LoginScopedAsync(dentistEmail);
        var itemId = await SeedCatalogItemAsync(setup.Owner, setup.OrgId, $"PO{Guid.NewGuid():N}"[..8]);
        var lines = new[] { PortalLine(itemId.ToString()) };

        // Clinic-safe catalog: codes and names only, never prices.
        var catalog = await scoped.GetFromJsonAsync<JsonElement>("/api/v1/portal/catalog/items");
        var first = catalog.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("code").GetString()!.StartsWith("PO"));
        Assert.False(first.TryGetProperty("basePrice", out _));
        Assert.False(first.TryGetProperty("BasePrice", out _));

        // Create draft (dentist derived from the roster email match).
        var created = await scoped.PostAsJsonAsync("/api/v1/portal/orders",
            PortalOrder($"PO-1", lines));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var createdBody = await created.Content.ReadFromJsonAsync<JsonElement>();
        var caseId = createdBody.GetProperty("caseId").GetGuid();
        Assert.Empty(createdBody.GetProperty("duplicateWarnings").EnumerateArray());

        // A repeat with the same patient/tooth triggers duplicate suspicion, not a silent twin.
        var again = await scoped.PostAsJsonAsync("/api/v1/portal/orders",
            PortalOrder($"PO-1", lines));
        Assert.Equal(HttpStatusCode.Created, again.StatusCode);
        Assert.NotEmpty((await again.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("duplicateWarnings").EnumerateArray());

        // Drafts are visible to the clinic and editable.
        var drafts = await scoped.GetFromJsonAsync<JsonElement>(
            $"/api/v1/portal/cases?status=Draft&page=1&pageSize=50");
        Assert.Contains(drafts.GetProperty("items").EnumerateArray(),
            i => i.GetProperty("caseId").GetGuid() == caseId);
        var edit = await scoped.PutAsJsonAsync($"/api/v1/portal/orders/{caseId}",
            PortalOrder("PO-1-edited", lines));
        Assert.Equal(HttpStatusCode.OK, edit.StatusCode);
        var detail = await scoped.GetFromJsonAsync<JsonElement>($"/api/v1/portal/cases/{caseId}");
        Assert.Equal("PO-1-edited", detail.GetProperty("patientRef").GetString());
        Assert.Equal("Portal Order Dentist", detail.GetProperty("dentistName").GetString());

        // Blind 404 on another clinic's case (same org).
        var clinicB = await CreateClinicAsync(setup.Owner, setup.OrgId, "Scope Clinic B");
        var otherCase = await setup.Owner.PostAsJsonAsync($"/api/v1/orgs/{setup.OrgId}/cases",
            new
            {
                clinicId = clinicB, dentistId = (Guid?)null, patientRef = "PO-B", priority = "Normal",
                dueDate = (string?)null, notes = (string?)null,
                lines = new[] { new { catalogItemId = itemId, tooth = "21", shade = "A2", material = (string?)null, quantity = 1, notes = (string?)null } },
            });
        Assert.Equal(HttpStatusCode.Created, otherCase.StatusCode);
        var otherCaseId = (await otherCase.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("caseId").GetGuid();
        Assert.Equal(HttpStatusCode.NotFound,
            (await scoped.PutAsJsonAsync($"/api/v1/portal/orders/{otherCaseId}",
                PortalOrder("PO-X", lines))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await scoped.PostAsJsonAsync($"/api/v1/portal/orders/{otherCaseId}/submit", new { })).StatusCode);

        // Submit moves the draft to intake; a retried submit is a success, not a duplicate.
        Assert.Equal(HttpStatusCode.OK,
            (await scoped.PostAsJsonAsync($"/api/v1/portal/orders/{caseId}/submit", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await scoped.PostAsJsonAsync($"/api/v1/portal/orders/{caseId}/submit", new { })).StatusCode);
        var submitted = await scoped.GetFromJsonAsync<JsonElement>($"/api/v1/portal/cases/{caseId}");
        Assert.Equal("Submitted", submitted.GetProperty("status").GetString());

        // Submitted cases leave the draft workflow (409 on edit).
        Assert.Equal(HttpStatusCode.Conflict,
            (await scoped.PutAsJsonAsync($"/api/v1/portal/orders/{caseId}",
                PortalOrder("PO-1-edited-again", lines))).StatusCode);

        // A portal.read-only member cannot order (403, elevator stays shut).
        var readerRole = await setup.Owner.PostAsJsonAsync($"/api/v1/orgs/{setup.OrgId}/roles",
            new { name = "PortalReader" });
        Assert.Equal(HttpStatusCode.Created, readerRole.StatusCode);
        var readerRoleId = (await readerRole.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("roleId").GetGuid();
        var widen = await setup.Owner.PutAsJsonAsync($"/api/v1/roles/{readerRoleId}/permissions",
            new { permissions = new[] { "portal.read" } });
        Assert.Equal(HttpStatusCode.OK, widen.StatusCode);
        await AcceptDentistAsync(setup.Owner, setup.OrgId, setup.ClinicId, "portalreader@lab.test", [readerRoleId]);
        var reader = await LoginScopedAsync("portalreader@lab.test");
        Assert.Equal(HttpStatusCode.Forbidden,
            (await reader.PostAsJsonAsync("/api/v1/portal/orders", PortalOrder("PO-R", lines))).StatusCode);
    }

}
