// Feature 01 — Clinic Portal account surface: profile/contacts, clinic team
// management, invoice/payment visibility, dashboard summary and scoped search.

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using DentalLab.Application.Identity;
using DentalLab.Domain.Files;
using DentalLab.Infrastructure.Persistence;
using DentalLab.Infrastructure.Processing;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class PortalAccountTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private readonly ApiFactory _factory;

    public PortalAccountTests(ApiFactory factory, TestDatabase database)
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

    private async Task<Guid> CreateClinicAsync(HttpClient authed, Guid orgId, string name)
    {
        var response = await authed.PostAsJsonAsync($"/api/v1/orgs/{orgId}/clinics",
            new
            {
                name, contactName = (string?)null, email = (string?)null, phone = (string?)null,
                address = (string?)null, preferences = (string?)null, contactConsent = true,
                preferredChannel = (string?)null
            });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("clinicId").GetGuid();
    }

    private async Task AddDentistAsync(HttpClient authed, Guid clinicId, string email)
    {
        var response = await authed.PostAsJsonAsync($"/api/v1/clinics/{clinicId}/dentists",
            new { fullName = "Dr " + email.Split('@')[0], email, phone = (string?)null, specialty = (string?)null });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    private async Task<Dictionary<string, Guid>> RolesByNameAsync(HttpClient authed, Guid orgId)
    {
        var roles = await authed.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{orgId}/roles");
        return roles.EnumerateArray().ToDictionary(
            r => r.GetProperty("name").GetString()!, r => r.GetProperty("roleId").GetGuid());
    }

    private async Task<Guid> InvitePortalAsync(
        HttpClient owner, Guid orgId, Guid clinicId, string email, string userName, string roleName)
    {
        await AddDentistAsync(owner, clinicId, email);
        var roles = await RolesByNameAsync(owner, orgId);
        var invite = await owner.PostAsJsonAsync($"/api/v1/orgs/{orgId}/invitations",
            new { email, roleIds = new[] { roles[roleName] }, clinicId });
        Assert.Equal(HttpStatusCode.Created, invite.StatusCode);
        var accept = await Anonymous.PostAsJsonAsync("/api/v1/invitations/accept",
            new { token = _factory.MailBox.GetToken("invite", email), userName, password = Pw });
        Assert.Equal(HttpStatusCode.Created, accept.StatusCode);
        return (await accept.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("membershipId").GetGuid();
    }

    private async Task<Guid> CreateAcceptedCaseAsync(
        HttpClient owner, Guid orgId, Guid clinicId, string patientRef, decimal price = 100m)
    {
        var item = await owner.PostAsJsonAsync($"/api/v1/orgs/{orgId}/catalog/items",
            new
            {
                code = $"PT-{patientRef}", name = "Portal Crown", category = "Crown", unit = "unit",
                basePrice = price, currency = "USD", description = (string?)null
            });
        Assert.Equal(HttpStatusCode.Created, item.StatusCode);
        var itemId = (await item.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("itemId").GetGuid();
        var created = await owner.PostAsJsonAsync($"/api/v1/orgs/{orgId}/cases",
            new
            {
                clinicId, dentistId = (string?)null, patientRef, priority = "Normal",
                dueDate = (string?)null, notes = "Clinic billed case",
                lines = new[]
                {
                    new
                    {
                        catalogItemId = itemId, tooth = "21", shade = "B1",
                        material = (string?)null, quantity = 1, notes = (string?)null
                    }
                }
            });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var caseId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("caseId").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await owner.PostAsync($"/api/v1/cases/{caseId}/submit", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await owner.PostAsync($"/api/v1/cases/{caseId}/accept", null)).StatusCode);
        return caseId;
    }

    private async Task<Guid> CreateDraftCaseAsync(
        HttpClient owner, Guid orgId, Guid clinicId, string patientRef, string notes = "Portal draft note")
    {
        var item = await owner.PostAsJsonAsync($"/api/v1/orgs/{orgId}/catalog/items",
            new
            {
                code = $"PT-{patientRef}", name = "Portal Crown", category = "Crown", unit = "unit",
                basePrice = 100m, currency = "USD", description = (string?)null
            });
        Assert.Equal(HttpStatusCode.Created, item.StatusCode);
        var itemId = (await item.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("itemId").GetGuid();
        var created = await owner.PostAsJsonAsync($"/api/v1/orgs/{orgId}/cases",
            new
            {
                clinicId, dentistId = (string?)null, patientRef, priority = "Normal",
                dueDate = (string?)null, notes,
                lines = new[]
                {
                    new
                    {
                        catalogItemId = itemId, tooth = "11", shade = "A2",
                        material = (string?)null, quantity = 1, notes = (string?)null
                    }
                }
            });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        return (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("caseId").GetGuid();
    }

    private async Task<(Guid InvoiceId, string InvoiceNumber)> IssueInvoiceAsync(
        HttpClient owner, Guid orgId, Guid caseId)
    {
        var created = await owner.PostAsJsonAsync($"/api/v1/orgs/{orgId}/invoices",
            new { caseId, dueDate = (string?)null, discountAmount = 0m });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var body = await created.Content.ReadFromJsonAsync<JsonElement>();
        var invoiceId = body.GetProperty("invoiceId").GetGuid();
        var number = body.GetProperty("invoiceNumber").GetString()!;
        var issued = await owner.PostAsync($"/api/v1/invoices/{invoiceId}/issue", null);
        Assert.Equal(HttpStatusCode.OK, issued.StatusCode);
        return (invoiceId, number);
    }

    private sealed record Setup(
        HttpClient Owner, Guid OrgId, Guid ClinicA, Guid ClinicB,
        Dictionary<string, Guid> Roles, string Tag);

    private async Task<Setup> SetupAsync(string tag)
    {
        await TestDatabaseSetup.ResetAsync();
        var anon = Anonymous;
        await RegisterConfirmAsync(anon, $"pacctowner{tag}", $"pacctowner{tag}@lab.test");
        var memberless = await LoginClientAsync($"pacctowner{tag}", Pw);
        var orgId = await CreateOrgAsync(memberless, $"Portal Acct Lab {tag}");
        var owner = await LoginClientAsync($"pacctowner{tag}", Pw, orgId);
        var clinicA = await CreateClinicAsync(owner, orgId, $"Acct Clinic A {tag}");
        var clinicB = await CreateClinicAsync(owner, orgId, $"Acct Clinic B {tag}");
        var roles = await RolesByNameAsync(owner, orgId);
        return new Setup(owner, orgId, clinicA, clinicB, roles, tag);
    }

    [Fact]
    public async Task Presets_Seeded_And_Profile_Contacts_Respect_Permissions()
    {
        var s = await SetupAsync("p1");
        foreach (var preset in PortalRolePresets.All)
            Assert.True(s.Roles.ContainsKey(preset.Name), $"missing preset role {preset.Name}");

        var ownerEmail = $"clinicowner@s1.test";
        await InvitePortalAsync(s.Owner, s.OrgId, s.ClinicA, ownerEmail, "clinicownerp1", "Clinic Owner");
        var clinicOwner = await LoginClientAsync(ownerEmail, Pw, s.OrgId);

        var profile = await clinicOwner.GetFromJsonAsync<JsonElement>("/api/v1/portal/profile");
        Assert.Equal($"Acct Clinic A {s.Tag}", profile.GetProperty("name").GetString());
        Assert.Equal(HttpStatusCode.OK, (await clinicOwner.GetAsync("/api/v1/portal/commercial/agreements")).StatusCode);

        // Notification preferences: defaults, persistence and own-membership isolation.
        var prefDefaults = await clinicOwner.GetFromJsonAsync<JsonElement>("/api/v1/portal/notification-preferences");
        Assert.True(prefDefaults.GetProperty("caseUpdates").GetBoolean());
        Assert.True(prefDefaults.GetProperty("collaboration").GetBoolean());
        Assert.True(prefDefaults.GetProperty("delivery").GetBoolean());
        Assert.True(prefDefaults.GetProperty("billing").GetBoolean());
        var prefPut = await clinicOwner.PutAsJsonAsync("/api/v1/portal/notification-preferences",
            new { caseUpdates = false, collaboration = true, delivery = false, billing = false });
        Assert.Equal(HttpStatusCode.OK, prefPut.StatusCode);
        var prefSaved = await clinicOwner.GetFromJsonAsync<JsonElement>("/api/v1/portal/notification-preferences");
        Assert.False(prefSaved.GetProperty("caseUpdates").GetBoolean());
        Assert.False(prefSaved.GetProperty("delivery").GetBoolean());
        // Second update exercises the existing-row update path.
        Assert.Equal(HttpStatusCode.OK, (await clinicOwner.PutAsJsonAsync("/api/v1/portal/notification-preferences",
            new { caseUpdates = false, collaboration = false, delivery = true, billing = true })).StatusCode);
        var prefSaved2 = await clinicOwner.GetFromJsonAsync<JsonElement>("/api/v1/portal/notification-preferences");
        Assert.False(prefSaved2.GetProperty("collaboration").GetBoolean());
        Assert.True(prefSaved2.GetProperty("delivery").GetBoolean());

        var update = await clinicOwner.PutAsJsonAsync("/api/v1/portal/profile", new
        {
            contactName = "Front Desk", email = "front@clinic-a.test", phone = "+98 21 555",
            address = "12 Dental Ave", preferences = "Call before delivery",
            contactConsent = true, preferredChannel = "phone"
        });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        var updated = await update.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Front Desk", updated.GetProperty("contactName").GetString());
        Assert.Equal("front@clinic-a.test", updated.GetProperty("email").GetString());
        Assert.Equal("12 Dental Ave", updated.GetProperty("address").GetString());
        var staffView = await s.Owner.GetFromJsonAsync<JsonElement>($"/api/v1/clinics/{s.ClinicA}");
        Assert.Equal("Front Desk", staffView.GetProperty("contactName").GetString());
        Assert.Equal("12 Dental Ave", staffView.GetProperty("address").GetString());

        var contact = await clinicOwner.PostAsJsonAsync("/api/v1/portal/contacts", new
        {
            fullName = "Dr. Saman Rad", category = "Clinical", email = "saman@clinic-a.test",
            phone = "+98 912 000", notes = "Weekday mornings"
        });
        Assert.Equal(HttpStatusCode.Created, contact.StatusCode);
        var contactBody = await contact.Content.ReadFromJsonAsync<JsonElement>();
        var contactId = contactBody.GetProperty("contactId").GetGuid();
        Assert.Equal("Dr. Saman Rad", contactBody.GetProperty("fullName").GetString());

        var put = await clinicOwner.PutAsJsonAsync($"/api/v1/portal/contacts/{contactId}", new
        {
            fullName = "Dr. Saman Rad", category = "Order", email = "saman@clinic-a.test",
            phone = "+98 912 001", notes = "Updated"
        });
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        var deactivate = await clinicOwner.PostAsJsonAsync($"/api/v1/portal/contacts/{contactId}/status",
            new { active = false });
        Assert.Equal(HttpStatusCode.OK, deactivate.StatusCode);
        Assert.False((await deactivate.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("isActive").GetBoolean());
        var contacts = await clinicOwner.GetFromJsonAsync<JsonElement>("/api/v1/portal/contacts");
        var listed = contacts.GetProperty("items").EnumerateArray().Single(c => c.GetProperty("contactId").GetGuid() == contactId);
        Assert.False(listed.GetProperty("isActive").GetBoolean());
        Assert.False(listed.TryGetProperty("createdByMembershipId", out _));

        var coordEmail = "coord@p1.test";
        await InvitePortalAsync(s.Owner, s.OrgId, s.ClinicA, coordEmail, "coordp1", "Clinic Coordinator");
        var coordinator = await LoginClientAsync(coordEmail, Pw, s.OrgId);
        Assert.Equal(HttpStatusCode.OK, (await coordinator.GetAsync("/api/v1/portal/profile")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await coordinator.PutAsJsonAsync("/api/v1/portal/profile", new
        {
            contactName = "No", email = (string?)null, phone = (string?)null, address = (string?)null,
            preferences = (string?)null, contactConsent = true, preferredChannel = (string?)null
        })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await coordinator.PostAsJsonAsync("/api/v1/portal/contacts", new
        {
            fullName = "Blocked Contact", category = "General", email = (string?)null,
            phone = (string?)null, notes = (string?)null
        })).StatusCode);

        var readEmail = "reader@p1.test";
        await InvitePortalAsync(s.Owner, s.OrgId, s.ClinicA, readEmail, "readerp1", "Clinic Read-only");
        var reader = await LoginClientAsync(readEmail, Pw, s.OrgId);
        Assert.Equal(HttpStatusCode.OK, (await reader.GetAsync("/api/v1/portal/profile")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await reader.GetAsync("/api/v1/portal/contacts")).StatusCode);
        // Another member keeps independent preference defaults; own updates do not touch the owner's row.
        var readerPrefs = await reader.GetFromJsonAsync<JsonElement>("/api/v1/portal/notification-preferences");
        Assert.True(readerPrefs.GetProperty("caseUpdates").GetBoolean());
        Assert.True(readerPrefs.GetProperty("billing").GetBoolean());
        Assert.Equal(HttpStatusCode.OK, (await reader.PutAsJsonAsync("/api/v1/portal/notification-preferences",
            new { caseUpdates = true, collaboration = true, delivery = true, billing = false })).StatusCode);
        var ownerPrefsAfter = await clinicOwner.GetFromJsonAsync<JsonElement>("/api/v1/portal/notification-preferences");
        Assert.False(ownerPrefsAfter.GetProperty("caseUpdates").GetBoolean());
        Assert.True(ownerPrefsAfter.GetProperty("billing").GetBoolean());
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.PostAsJsonAsync("/api/v1/portal/contacts", new
        {
            fullName = "Blocked Contact", category = "General", email = (string?)null,
            phone = (string?)null, notes = (string?)null
        })).StatusCode);

        // Legacy Dentist preset keeps core workflow permissions but not profile/team/billing admin.
        var dentistEmail = "dentist@p1.test";
        await InvitePortalAsync(s.Owner, s.OrgId, s.ClinicA, dentistEmail, "dentistp1", "Dentist");
        var dentist = await LoginClientAsync(dentistEmail, Pw, s.OrgId);
        Assert.Equal(HttpStatusCode.OK, (await dentist.GetAsync("/api/v1/portal/profile")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await dentist.PutAsJsonAsync("/api/v1/portal/profile", new
        {
            contactName = "No", email = (string?)null, phone = (string?)null, address = (string?)null,
            preferences = (string?)null, contactConsent = true, preferredChannel = (string?)null
        })).StatusCode);
    }

    [Fact]
    public async Task Team_Invite_Accept_Roles_Suspend_Remove_And_Isolation()
    {
        var s = await SetupAsync("t1");
        var ownerEmail = "teamowner@t1.test";
        var ownerMembershipId = await InvitePortalAsync(
            s.Owner, s.OrgId, s.ClinicA, ownerEmail, "teamownert1", "Clinic Owner");
        var clinicOwner = await LoginClientAsync(ownerEmail, Pw, s.OrgId);

        var team = await clinicOwner.GetFromJsonAsync<JsonElement>("/api/v1/portal/team");
        var members = team.GetProperty("members").EnumerateArray().ToList();
        Assert.Single(members);
        Assert.True(members[0].GetProperty("isSelf").GetBoolean());
        Assert.Equal(ownerMembershipId, members[0].GetProperty("membershipId").GetGuid());
        var roleNames = team.GetProperty("roles").EnumerateArray().Select(r => r.GetProperty("name").GetString()).ToList();
        foreach (var preset in PortalRolePresets.All)
            Assert.Contains(preset.Name, roleNames);

        // Invite a roster dentist through the portal surface (clinic forced from scope).
        var coordEmail = "coord@t1.test";
        await AddDentistAsync(s.Owner, s.ClinicA, coordEmail);
        var inviteResp = await clinicOwner.PostAsJsonAsync("/api/v1/portal/team/invitations", new
        {
            email = coordEmail, roleIds = new[] { s.Roles["Clinic Coordinator"] }
        });
        Assert.Equal(HttpStatusCode.Created, inviteResp.StatusCode);
        var teamAfterInvite = await clinicOwner.GetFromJsonAsync<JsonElement>("/api/v1/portal/team");
        var pending = Assert.Single(teamAfterInvite.GetProperty("invitations").EnumerateArray());
        Assert.Equal(coordEmail, pending.GetProperty("email").GetString());
        var inviteToken = _factory.MailBox.GetToken("invite", coordEmail);
        var accept = await Anonymous.PostAsJsonAsync("/api/v1/invitations/accept",
            new { token = inviteToken, userName = "coordt1", password = Pw });
        Assert.Equal(HttpStatusCode.Created, accept.StatusCode);
        var coordMembershipId = (await accept.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("membershipId").GetGuid();

        // Invitation is single-use.
        Assert.NotEqual(HttpStatusCode.Created, (await Anonymous.PostAsJsonAsync("/api/v1/invitations/accept",
            new { token = inviteToken, userName = "coordt1", password = Pw })).StatusCode);

        var coordinator = await LoginClientAsync(coordEmail, Pw, s.OrgId);
        Assert.Equal(HttpStatusCode.Forbidden, (await coordinator.GetAsync("/api/v1/portal/team")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await coordinator.GetAsync("/api/v1/portal/team/history")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await coordinator.GetAsync("/api/v1/portal/cases")).StatusCode);

        // A portal coordinator cannot be escalated to staff Administrator.
        var escalate = await clinicOwner.PutAsJsonAsync($"/api/v1/portal/team/members/{coordMembershipId}/roles",
            new { roleIds = new[] { s.Roles["Administrator"] } });
        Assert.True(escalate.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.UnprocessableEntity or HttpStatusCode.Forbidden);

        // Reassign roles -> token version bumped, old token dies, new role capabilities apply.
        var setRoles = await clinicOwner.PutAsJsonAsync($"/api/v1/portal/team/members/{coordMembershipId}/roles",
            new { roleIds = new[] { s.Roles["Clinic Billing"] } });
        Assert.Equal(HttpStatusCode.OK, setRoles.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await coordinator.GetAsync("/api/v1/portal/cases")).StatusCode);
        var billing = await LoginClientAsync(coordEmail, Pw, s.OrgId);
        Assert.Equal(HttpStatusCode.OK, (await billing.GetAsync("/api/v1/portal/invoices")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await billing.GetAsync("/api/v1/portal/team")).StatusCode);

        // Self-protection.
        Assert.Equal(HttpStatusCode.Forbidden, (await clinicOwner.PostAsJsonAsync(
            $"/api/v1/portal/team/members/{ownerMembershipId}/suspend", new { reason = "self" })).StatusCode);
        Assert.True((await clinicOwner.PutAsJsonAsync($"/api/v1/portal/team/members/{ownerMembershipId}/roles",
            new { roleIds = new[] { s.Roles["Clinic Read-only"] } })).StatusCode is HttpStatusCode.Forbidden);

        // Suspend kills tokens and fresh login; reactivate restores; remove is terminal.
        var live = await LoginClientAsync(coordEmail, Pw, s.OrgId);
        Assert.Equal(HttpStatusCode.OK, (await clinicOwner.PostAsJsonAsync(
            $"/api/v1/portal/team/members/{coordMembershipId}/suspend",
            new { reason = "temporary leave" })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await live.GetAsync("/api/v1/portal/cases")).StatusCode);
        var relogin = await Anonymous.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = coordEmail, password = Pw, organizationId = s.OrgId });
        Assert.Equal(HttpStatusCode.Forbidden, relogin.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await clinicOwner.PostAsync(
            $"/api/v1/portal/team/members/{coordMembershipId}/reactivate", null)).StatusCode);
        var reactivated = await LoginClientAsync(coordEmail, Pw, s.OrgId);
        Assert.Equal(HttpStatusCode.OK, (await reactivated.GetAsync("/api/v1/portal/invoices")).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await clinicOwner.PostAsJsonAsync(
            $"/api/v1/portal/team/members/{coordMembershipId}/remove",
            new { reason = "contract ended" })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await reactivated.GetAsync("/api/v1/portal/cases")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await clinicOwner.PostAsync(
            $"/api/v1/portal/team/members/{coordMembershipId}/reactivate", null)).StatusCode);

        // Staff escalation through an invitation is rejected by the portal ceiling.
        var staffInviteEmail = "staffinvite@t1.test";
        await AddDentistAsync(s.Owner, s.ClinicA, staffInviteEmail);
        var staffInvite = await clinicOwner.PostAsJsonAsync("/api/v1/portal/team/invitations", new
        {
            email = staffInviteEmail, roleIds = new[] { s.Roles["Administrator"] }
        });
        Assert.True(staffInvite.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.UnprocessableEntity or HttpStatusCode.Forbidden);

        // Revoke a pending invitation.
        var revokeEmail = "revoke@t1.test";
        await AddDentistAsync(s.Owner, s.ClinicA, revokeEmail);
        var second = await clinicOwner.PostAsJsonAsync("/api/v1/portal/team/invitations", new
        {
            email = revokeEmail, roleIds = new[] { s.Roles["Clinic Coordinator"] }
        });
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        var secondId = (await second.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("invitationId").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await clinicOwner.PostAsync(
            $"/api/v1/portal/team/invitations/{secondId}/revoke", null)).StatusCode);
        var revokedAccept = await Anonymous.PostAsJsonAsync("/api/v1/invitations/accept",
            new { token = _factory.MailBox.GetToken("invite", revokeEmail), userName = "revokedt1", password = Pw });
        Assert.NotEqual(HttpStatusCode.Created, revokedAccept.StatusCode);

        // Cross-clinic isolation: clinic B portal member is invisible to clinic A owner.
        var bEmail = "ownerb@t1.test";
        await InvitePortalAsync(s.Owner, s.OrgId, s.ClinicB, bEmail, "ownerbt1", "Clinic Owner");
        var ownerB = await LoginClientAsync(bEmail, Pw, s.OrgId);
        var teamB = await ownerB.GetFromJsonAsync<JsonElement>("/api/v1/portal/team");
        var memberBId = teamB.GetProperty("members").EnumerateArray()
            .Single(m => m.GetProperty("email").GetString() == bEmail).GetProperty("membershipId").GetGuid();
        Assert.Equal(HttpStatusCode.NotFound, (await clinicOwner.PostAsJsonAsync(
            $"/api/v1/portal/team/members/{memberBId}/suspend", new { reason = "cross" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await clinicOwner.PutAsJsonAsync(
            $"/api/v1/portal/team/members/{memberBId}/roles",
            new { roleIds = new[] { s.Roles["Clinic Read-only"] } })).StatusCode);
        var teamA = await clinicOwner.GetFromJsonAsync<JsonElement>("/api/v1/portal/team");
        Assert.DoesNotContain(teamA.GetProperty("members").EnumerateArray(),
            m => m.GetProperty("membershipId").GetGuid() == memberBId);

        // Membership history is clinic-scoped and never exposes staff reasons/identities.
        // Audit events are persisted by the outbox relay (asynchronous in the running host).
        using (var relayScope = _factory.Services.CreateScope())
            await relayScope.ServiceProvider.GetRequiredService<OutboxRelay>().DispatchDueBatchAsync(CancellationToken.None);
        var history = (await clinicOwner.GetFromJsonAsync<JsonElement>("/api/v1/portal/team/history"))
            .EnumerateArray().ToList();
        Assert.Contains(history, e =>
            e.GetProperty("action").GetString() == "invitation.created"
            && e.GetProperty("target").GetString() == ownerEmail
            && e.GetProperty("actor").GetString() == "laboratory"
            && e.GetProperty("reason").ValueKind == JsonValueKind.Null);
        Assert.Contains(history, e =>
            e.GetProperty("action").GetString() == "portal.member.suspended"
            && e.GetProperty("target").GetString() == coordEmail
            && e.GetProperty("actor").GetString() == "you");
        Assert.Contains(history, e =>
            e.GetProperty("action").GetString() == "portal.member.reactivated"
            && e.GetProperty("target").GetString() == coordEmail);
        Assert.Contains(history, e =>
            e.GetProperty("action").GetString() == "portal.member.removed"
            && e.GetProperty("target").GetString() == coordEmail);
        var historyB = await ownerB.GetFromJsonAsync<JsonElement>("/api/v1/portal/team/history");
        Assert.DoesNotContain(historyB.EnumerateArray(), e =>
            e.GetProperty("target").GetString() == coordEmail
            || e.GetProperty("target").GetString() == ownerEmail);
    }

    [Fact]
    public async Task Invoices_Payments_Dashboard_Scoped_And_Permission_Gated()
    {
        var s = await SetupAsync("b1");
        var caseA = await CreateAcceptedCaseAsync(s.Owner, s.OrgId, s.ClinicA, "BILL-A", 100m);
        var caseB = await CreateAcceptedCaseAsync(s.Owner, s.OrgId, s.ClinicB, "BILL-B", 200m);
        var (invoiceA, numberA) = await IssueInvoiceAsync(s.Owner, s.OrgId, caseA);
        var (invoiceB, _) = await IssueInvoiceAsync(s.Owner, s.OrgId, caseB);

        var pay = await s.Owner.PostAsJsonAsync($"/api/v1/invoices/{invoiceA}/payments",
            new { amount = 40m, method = "Bank transfer", reference = "REF-1", idempotencyKey = (string?)null });
        Assert.Equal(HttpStatusCode.Created, pay.StatusCode);

        // Draft invoice stays internal.
        var draftCase = await CreateAcceptedCaseAsync(s.Owner, s.OrgId, s.ClinicA, "BILL-DRAFT", 70m);
        var draftResp = await s.Owner.PostAsJsonAsync($"/api/v1/orgs/{s.OrgId}/invoices",
            new { caseId = draftCase, dueDate = (string?)null, discountAmount = 0m });
        Assert.Equal(HttpStatusCode.Created, draftResp.StatusCode);
        var draftId = (await draftResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("invoiceId").GetGuid();

        var ownerEmail = "billingowner@b1.test";
        await InvitePortalAsync(s.Owner, s.OrgId, s.ClinicA, ownerEmail, "billingownerb1", "Clinic Owner");
        var clinicOwner = await LoginClientAsync(ownerEmail, Pw, s.OrgId);

        var list = await clinicOwner.GetFromJsonAsync<JsonElement>("/api/v1/portal/invoices");
        Assert.Equal(1, list.GetProperty("total").GetInt32());
        var item = Assert.Single(list.GetProperty("items").EnumerateArray());
        Assert.Equal(invoiceA, item.GetProperty("invoiceId").GetGuid());
        Assert.Equal(numberA, item.GetProperty("invoiceNumber").GetString());
        Assert.Equal("PartiallyPaid", item.GetProperty("status").GetString());
        Assert.Equal(100m, item.GetProperty("total").GetDecimal());
        Assert.Equal(40m, item.GetProperty("paidAmount").GetDecimal());
        Assert.Equal(60m, item.GetProperty("balance").GetDecimal());
        foreach (var forbidden in new[] { "createdByMembershipId", "idempotencyKey", "commercialSnapshotJson" })
            Assert.False(item.TryGetProperty(forbidden, out _), $"portal invoice leaks {forbidden}");

        // Draft invoice and other clinic's invoice are blind 404s.
        Assert.Equal(HttpStatusCode.NotFound, (await clinicOwner.GetAsync($"/api/v1/portal/invoices/{draftId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await clinicOwner.GetAsync($"/api/v1/portal/invoices/{invoiceB}")).StatusCode);

        var detailResp = await clinicOwner.GetAsync($"/api/v1/portal/invoices/{invoiceA}");
        Assert.Equal(HttpStatusCode.OK, detailResp.StatusCode);
        var detail = await detailResp.Content.ReadFromJsonAsync<JsonElement>();
        var line = Assert.Single(detail.GetProperty("lines").EnumerateArray());
        Assert.Equal(100m, line.GetProperty("lineTotal").GetDecimal());
        var payment = Assert.Single(detail.GetProperty("payments").EnumerateArray());
        Assert.Equal(40m, payment.GetProperty("amount").GetDecimal());
        Assert.Equal("Bank transfer", payment.GetProperty("method").GetString());
        Assert.False(payment.TryGetProperty("createdByMembershipId", out _));

        var payments = await clinicOwner.GetFromJsonAsync<JsonElement>($"/api/v1/portal/invoices/{invoiceA}/payments");
        Assert.Equal(numberA, payments.GetProperty("invoiceNumber").GetString());
        Assert.Single(payments.GetProperty("items").EnumerateArray());
        Assert.Equal(HttpStatusCode.NotFound, (await clinicOwner.GetAsync($"/api/v1/portal/invoices/{invoiceB}/payments")).StatusCode);

        // Status filters: Draft is never a valid portal filter; PartiallyPaid matches.
        var badFilter = await clinicOwner.GetAsync("/api/v1/portal/invoices?status=Draft");
        Assert.True(badFilter.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.UnprocessableEntity);
        // Outstanding filter matches Issued + PartiallyPaid only.
        var outstanding = await clinicOwner.GetFromJsonAsync<JsonElement>("/api/v1/portal/invoices?status=outstanding");
        Assert.Equal(1, outstanding.GetProperty("total").GetInt32());
        Assert.Equal(invoiceA, outstanding.GetProperty("items").EnumerateArray().Single().GetProperty("invoiceId").GetGuid());

        var partial = await clinicOwner.GetFromJsonAsync<JsonElement>("/api/v1/portal/invoices?status=PartiallyPaid");
        Assert.Equal(1, partial.GetProperty("total").GetInt32());

        // Billing preset: invoices allowed, team/admin denied. Dentist preset: billing denied.
        var billingEmail = "biller@b1.test";
        await InvitePortalAsync(s.Owner, s.OrgId, s.ClinicA, billingEmail, "billerb1", "Clinic Billing");
        var biller = await LoginClientAsync(billingEmail, Pw, s.OrgId);
        Assert.Equal(HttpStatusCode.OK, (await biller.GetAsync("/api/v1/portal/invoices")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await biller.GetAsync($"/api/v1/portal/invoices/{invoiceA}/payments")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await biller.GetAsync("/api/v1/portal/team")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await biller.PostAsJsonAsync("/api/v1/portal/contacts", new
        {
            fullName = "Blocked", category = "General", email = (string?)null, phone = (string?)null, notes = (string?)null
        })).StatusCode);

        var dentistEmail = "portal-dentist@b1.test";
        await InvitePortalAsync(s.Owner, s.OrgId, s.ClinicA, dentistEmail, "portaldentistb1", "Dentist");
        var dentist = await LoginClientAsync(dentistEmail, Pw, s.OrgId);
        Assert.Equal(HttpStatusCode.Forbidden, (await dentist.GetAsync("/api/v1/portal/invoices")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await dentist.GetAsync($"/api/v1/portal/invoices/{invoiceA}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await dentist.GetAsync($"/api/v1/portal/invoices/{invoiceA}/payments")).StatusCode);

        // Clinic B sees only its own invoice.
        var bEmail = "ownerb@b1.test";
        await InvitePortalAsync(s.Owner, s.OrgId, s.ClinicB, bEmail, "ownerbb1", "Clinic Billing");
        var billingB = await LoginClientAsync(bEmail, Pw, s.OrgId);
        var listB = await billingB.GetFromJsonAsync<JsonElement>("/api/v1/portal/invoices");
        Assert.Equal(1, listB.GetProperty("total").GetInt32());
        Assert.Equal(invoiceB, listB.GetProperty("items").EnumerateArray().Single().GetProperty("invoiceId").GetGuid());
        Assert.Equal(HttpStatusCode.NotFound, (await billingB.GetAsync($"/api/v1/portal/invoices/{invoiceA}")).StatusCode);

        // Dashboard: real status counts, pending approvals, currency-grouped balance and recent communication.
        await CreateDraftCaseAsync(s.Owner, s.OrgId, s.ClinicA, "BILL-DRAFT2");
        // Seed one portal-visible laboratory asset with no clinic decision for its exact version.
        var pendingAssetId = Guid.NewGuid();
        using (var seedScope = _factory.Services.CreateScope())
        {
            var db = seedScope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            db.DigitalAssets.Add(new DigitalAsset
            {
                AssetId = pendingAssetId, OrgId = s.OrgId, FileName = "design-v1.stl",
                ContentType = "model/stl", SizeBytes = 128, Sha256 = new string('a', 64),
                StorageKey = $"{s.OrgId:N}/pending-test.stl", UploadedByMembershipId = Guid.NewGuid(),
                CreatedAtUtc = DateTimeOffset.UtcNow, Version = 1
            });
            db.CaseAssetLinks.Add(new CaseAssetLink
            {
                CaseAssetLinkId = Guid.NewGuid(), OrgId = s.OrgId, CaseId = caseA,
                AssetId = pendingAssetId, PortalVisible = true, CreatedAtUtc = DateTimeOffset.UtcNow,
                CreatedByMembershipId = Guid.NewGuid()
            });
            await db.SaveChangesAsync();
        }
        var clinicNote = await clinicOwner.PostAsJsonAsync($"/api/v1/portal/cases/{caseA}/notes",
            new { body = "Clinic dashboard recent message check" });
        Assert.Equal(HttpStatusCode.Created, clinicNote.StatusCode);
        var pending = await clinicOwner.GetFromJsonAsync<JsonElement>("/api/v1/portal/approvals/pending");
        var pendingItem = Assert.Single(pending.EnumerateArray());
        Assert.Equal("design-v1.stl", pendingItem.GetProperty("fileName").GetString());
        Assert.Equal(1, pendingItem.GetProperty("assetVersion").GetInt32());
        Assert.Equal(caseA, pendingItem.GetProperty("caseId").GetGuid());
        Assert.Equal(0, (await clinicOwner.GetFromJsonAsync<JsonElement>("/api/v1/portal/shipments")).GetArrayLength());
        var dash = await clinicOwner.GetFromJsonAsync<JsonElement>("/api/v1/portal/dashboard");
        Assert.Equal(1, dash.GetProperty("awaitingClinicAction").GetInt32());
        Assert.Equal(2, dash.GetProperty("activeCases").GetInt32());
        Assert.Equal(2, dash.GetProperty("inProduction").GetInt32());
        Assert.Equal(0, dash.GetProperty("completedCases").GetInt32());
        Assert.Equal(1, dash.GetProperty("pendingApprovals").GetInt32());
        Assert.Equal(1, dash.GetProperty("outstandingInvoiceCount").GetInt32());
        var usd = Assert.Single(dash.GetProperty("outstandingByCurrency").EnumerateArray());
        Assert.Equal("USD", usd.GetProperty("currency").GetString());
        Assert.Equal(60m, usd.GetProperty("amount").GetDecimal());
        Assert.Equal(1, usd.GetProperty("invoiceCount").GetInt32());
        var recent = Assert.Single(dash.GetProperty("recentMessages").EnumerateArray());
        Assert.Equal("Clinic dashboard recent message check", recent.GetProperty("preview").GetString());
        Assert.True(recent.GetProperty("isMine").GetBoolean());
        Assert.Equal(caseA, recent.GetProperty("caseId").GetGuid());
        // Clinic B's billing member must not see clinic A's pending approvals.
        var pendingB = await billingB.GetFromJsonAsync<JsonElement>("/api/v1/portal/approvals/pending");
        Assert.Equal(0, pendingB.GetArrayLength());
    }

    [Fact]
    public async Task Portal_Search_Sort_Scopes_To_Clinic_And_Ignores_Internal_Notes()
    {
        var s = await SetupAsync("q1");
        await CreateDraftCaseAsync(s.Owner, s.OrgId, s.ClinicA, "PAT-ALPHA", "internal-secret-note");
        await CreateDraftCaseAsync(s.Owner, s.OrgId, s.ClinicA, "PAT-BETA", "another internal note");
        await CreateAcceptedCaseAsync(s.Owner, s.OrgId, s.ClinicA, "PAT-ACTIVE");
        await CreateDraftCaseAsync(s.Owner, s.OrgId, s.ClinicB, "PAT-GAMMA", "clinic b note");

        var ownerEmail = "searchowner@q1.test";
        await InvitePortalAsync(s.Owner, s.OrgId, s.ClinicA, ownerEmail, "searchownerq1", "Clinic Owner");
        var clinicOwner = await LoginClientAsync(ownerEmail, Pw, s.OrgId);

        var all = await clinicOwner.GetFromJsonAsync<JsonElement>("/api/v1/portal/cases");
        Assert.Equal(3, all.GetProperty("total").GetInt32());
        Assert.DoesNotContain(all.GetProperty("items").EnumerateArray(),
            c => c.GetProperty("patientRef").GetString() == "PAT-GAMMA");
        var activeBucket = await clinicOwner.GetFromJsonAsync<JsonElement>("/api/v1/portal/cases?bucket=active");
        var activeItem = Assert.Single(activeBucket.GetProperty("items").EnumerateArray());
        Assert.Equal("PAT-ACTIVE", activeItem.GetProperty("patientRef").GetString());
        var badBucket = await clinicOwner.GetAsync("/api/v1/portal/cases?bucket=unknown");
        Assert.True(badBucket.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.UnprocessableEntity);
        var conflicting = await clinicOwner.GetAsync("/api/v1/portal/cases?bucket=active&status=Draft");
        Assert.True(conflicting.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.UnprocessableEntity);

        var alpha = await clinicOwner.GetFromJsonAsync<JsonElement>("/api/v1/portal/cases?q=ALPHA");
        var alphaItem = Assert.Single(alpha.GetProperty("items").EnumerateArray());
        Assert.Equal("PAT-ALPHA", alphaItem.GetProperty("patientRef").GetString());

        // Case notes are internal and must not be searchable through the clinic portal.
        var noteProbe = await clinicOwner.GetFromJsonAsync<JsonElement>("/api/v1/portal/cases?q=internal-secret");
        Assert.Equal(0, noteProbe.GetProperty("total").GetInt32());

        var byNumber = await clinicOwner.GetFromJsonAsync<JsonElement>("/api/v1/portal/cases?sort=number");
        Assert.Equal(3, byNumber.GetProperty("items").GetArrayLength());
        var badSort = await clinicOwner.GetAsync("/api/v1/portal/cases?sort=bogus");
        Assert.True(badSort.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.UnprocessableEntity);
        var tooLong = await clinicOwner.GetAsync($"/api/v1/portal/cases?q={new string('a', 101)}");
        Assert.True(tooLong.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.UnprocessableEntity);
    }
}
