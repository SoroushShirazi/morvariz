// G06-S2 dentist-portal read surface: scoped case list + limited detail,
// forced clinic filter, blind 404s, field redaction, staff rejection.
// Real WAF host, Test DB only.

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using DentalLab.Domain.Quality;
using DentalLab.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class DentistPortalTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private readonly ApiFactory _factory;

    public DentistPortalTests(ApiFactory factory, TestDatabase database)
    {
        _factory = factory;
        _ = database;
    }

    private HttpClient Anonymous => _factory.CreateClient();

    /// <summary>Dispatch requires an approved quality release (P0 gate). Portal
    /// tests exercise the shipment surface, not the inspection workflow, so the
    /// decision is seeded directly.</summary>
    private async Task SeedApprovedReleaseAsync(Guid orgId, Guid caseId, Guid membershipId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
        db.QualityReleases.Add(new QualityRelease
        {
            ReleaseId = Guid.NewGuid(),
            OrgId = orgId,
            CaseId = caseId,
            Status = QualityReleaseStatus.Approved,
            RequestedByMembershipId = membershipId,
            RequestedAtUtc = DateTimeOffset.UtcNow,
            DecidedByMembershipId = membershipId,
            DecidedAtUtc = DateTimeOffset.UtcNow,
            DecisionNote = "portal shipment test fixture",
        });
        await db.SaveChangesAsync();
    }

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
            new { name, contactName = (string?)null, email = (string?)null, phone = (string?)null, address = (string?)null, preferences = (string?)null, contactConsent = true, preferredChannel = (string?)null });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("clinicId").GetGuid();
    }

    private async Task<Guid> CreateCaseAsync(HttpClient authed, Guid orgId, Guid clinicId, string patientRef)
    {
        var item = await authed.PostAsJsonAsync($"/api/v1/orgs/{orgId}/catalog/items",
            new { code = $"PT{patientRef}", name = "Portal Crown", category = "Crown", unit = "unit", basePrice = 75m, currency = "USD", description = (string?)null });
        var itemId = (await item.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("itemId").GetGuid();
        var created = await authed.PostAsJsonAsync($"/api/v1/orgs/{orgId}/cases",
            new { clinicId, dentistId = (string?)null, patientRef, priority = "Normal", dueDate = (string?)null, notes = "Portal intake note", lines = new[] { new { catalogItemId = itemId, tooth = "21", shade = "B1", material = (string?)null, quantity = 1, notes = (string?)null } } });
        var caseId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("caseId").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await authed.PostAsync($"/api/v1/cases/{caseId}/submit", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await authed.PostAsync($"/api/v1/cases/{caseId}/accept", null)).StatusCode);
        return caseId;
    }

    private async Task InviteAndAcceptScopedAsync(HttpClient owner, Guid orgId, Guid clinicId, string dentistEmail, string userName)
    {
        await owner.PostAsJsonAsync($"/api/v1/clinics/{clinicId}/dentists",
            new { fullName = "Portal Dentist", email = dentistEmail, phone = (string?)null, specialty = (string?)null });
        var roles = await owner.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{orgId}/roles");
        var dentistRole = roles.EnumerateArray().Single(r => r.GetProperty("name").GetString() == "Dentist").GetProperty("roleId").GetGuid();
        var invite = await owner.PostAsJsonAsync($"/api/v1/orgs/{orgId}/invitations",
            new { email = dentistEmail, roleIds = new[] { dentistRole }, clinicId });
        Assert.Equal(HttpStatusCode.Created, invite.StatusCode);
        var accept = await Anonymous.PostAsJsonAsync("/api/v1/invitations/accept",
            new { token = _factory.MailBox.GetToken("invite", dentistEmail), userName, password = Pw });
        Assert.Equal(HttpStatusCode.Created, accept.StatusCode);
    }

    private sealed record PortalSetup(
        HttpClient Owner, Guid OrgId, Guid ClinicA, Guid ClinicB, Guid CaseA1, Guid CaseB1, Guid OwnerMembershipId);

    private async Task<PortalSetup> SetupAsync(string tag)
    {
        await TestDatabaseSetup.ResetAsync();
        var client = Anonymous;
        await RegisterConfirmAsync(client, $"portalowner{tag}", $"portalowner{tag}@lab.test");
        var memberless = await LoginClientAsync($"portalowner{tag}", Pw);
        var orgId = await CreateOrgAsync(memberless, $"Portal Lab {tag}");
        var owner = await LoginClientAsync($"portalowner{tag}", Pw, orgId);
        var clinicA = await CreateClinicAsync(owner, orgId, $"Portal Clinic A {tag}");
        var clinicB = await CreateClinicAsync(owner, orgId, $"Portal Clinic B {tag}");
        var caseA1 = await CreateCaseAsync(owner, orgId, clinicA, $"PA-{tag}");
        var caseB1 = await CreateCaseAsync(owner, orgId, clinicB, $"PB-{tag}");
        var members = await owner.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{orgId}/members");
        var ownerMembershipId = members.EnumerateArray().Single().GetProperty("membershipId").GetGuid();
        return new PortalSetup(owner, orgId, clinicA, clinicB, caseA1, caseB1, ownerMembershipId);
    }

    [Fact]
    public async Task Portal_Lists_Only_Own_Clinic_Cases_And_Limits_Fields()
    {
        var setup = await SetupAsync("l1");
        await InviteAndAcceptScopedAsync(setup.Owner, setup.OrgId, setup.ClinicA, "portaldent@lab.test", "portaldent");
        var dentist = await LoginClientAsync("portaldent", Pw, setup.OrgId);

        var list = await dentist.GetFromJsonAsync<JsonElement>("/api/v1/portal/cases");
        var items = list.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(1, list.GetProperty("total").GetInt32());
        var item = items.Single();
        Assert.Equal(setup.CaseA1, item.GetProperty("caseId").GetGuid());
        Assert.Equal($"PA-l1", item.GetProperty("patientRef").GetString());

        // Redaction: no price snapshots, no assignees, no workflow internals.
        foreach (var forbidden in new[] { "snapshotUnitPrice", "snapshotCurrency", "assignedMembershipId", "workflowVersion", "hasSnapshot", "notes" })
            Assert.False(item.TryGetProperty(forbidden, out _), $"portal list leaks {forbidden}");
    }

    [Fact]
    public async Task Portal_Detail_Shows_Lines_And_Blinds_Other_Clinic()
    {
        var setup = await SetupAsync("d1");
        await InviteAndAcceptScopedAsync(setup.Owner, setup.OrgId, setup.ClinicA, "portaldet@lab.test", "portaldet");
        var dentist = await LoginClientAsync("portaldet", Pw, setup.OrgId);

        var detail = await dentist.GetFromJsonAsync<JsonElement>($"/api/v1/portal/cases/{setup.CaseA1}");
        Assert.Equal(setup.CaseA1, detail.GetProperty("caseId").GetGuid());
        var lines = detail.GetProperty("lines").EnumerateArray().ToList();
        Assert.Single(lines);
        Assert.Equal("21", lines[0].GetProperty("tooth").GetString());
        foreach (var forbidden in new[] { "snapshotUnitPrice", "snapshotCurrency", "catalogItemId", "statusNote", "assignedMembershipId", "notes" })
            Assert.False(detail.TryGetProperty(forbidden, out _), $"portal detail leaks {forbidden}");

        // Other clinic's case: blind 404, not a scope hint.
        Assert.Equal(HttpStatusCode.NotFound,
            (await dentist.GetAsync($"/api/v1/portal/cases/{setup.CaseB1}")).StatusCode);
        // Unknown id: same blind 404.
        Assert.Equal(HttpStatusCode.NotFound,
            (await dentist.GetAsync($"/api/v1/portal/cases/{Guid.NewGuid()}")).StatusCode);
    }

    [Fact]
    public async Task Portal_Rejects_Staff_And_Anonymous()
    {
        var setup = await SetupAsync("s1");
        // Staff (no scope) cannot use the portal surface.
        Assert.Equal(HttpStatusCode.Forbidden,
            (await setup.Owner.GetAsync("/api/v1/portal/cases")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await setup.Owner.GetAsync($"/api/v1/portal/cases/{setup.CaseA1}")).StatusCode);
        // Anonymous callers are unauthenticated, not forbidden.
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await Anonymous.GetAsync("/api/v1/portal/cases")).StatusCode);
    }

    [Fact]
    public async Task Portal_Filter_Composes_With_Status()
    {
        var setup = await SetupAsync("f1");
        await InviteAndAcceptScopedAsync(setup.Owner, setup.OrgId, setup.ClinicA, "portalfil@lab.test", "portalfil");
        var dentist = await LoginClientAsync("portalfil", Pw, setup.OrgId);

        var accepted = await dentist.GetFromJsonAsync<JsonElement>("/api/v1/portal/cases?status=Accepted");
        Assert.Equal(1, accepted.GetProperty("total").GetInt32());
        var completed = await dentist.GetFromJsonAsync<JsonElement>("/api/v1/portal/cases?status=Completed");
        Assert.Equal(0, completed.GetProperty("total").GetInt32());
        Assert.Equal(HttpStatusCode.UnprocessableEntity,
            (await dentist.GetAsync("/api/v1/portal/cases?status=Bogus")).StatusCode);
    }

    [Fact]
    public async Task Portal_Shipments_Show_Tracking_And_Blind_Others()
    {
        var setup = await SetupAsync("s1");
        await InviteAndAcceptScopedAsync(setup.Owner, setup.OrgId, setup.ClinicA, "portalship@lab.test", "portalship");
        var dentist = await LoginClientAsync("portalship", Pw, setup.OrgId);

        Assert.Equal(HttpStatusCode.OK, (await setup.Owner.PostAsync($"/api/v1/cases/{setup.CaseA1}/complete", null)).StatusCode);
        await SeedApprovedReleaseAsync(setup.OrgId, setup.CaseA1, setup.OwnerMembershipId);
        var draft = await setup.Owner.PostAsJsonAsync($"/api/v1/orgs/{setup.OrgId}/shipments",
            new { caseId = setup.CaseA1 });
        Assert.Equal(HttpStatusCode.Created, draft.StatusCode);
        var shipmentId = (await draft.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("shipmentId").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await setup.Owner.PostAsync($"/api/v1/shipments/{shipmentId}/ready", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await setup.Owner.PostAsJsonAsync($"/api/v1/shipments/{shipmentId}/handover",
            new { method = "CourierManual", trackingRef = "TRK-PORTAL-1" })).StatusCode);

        var shipments = await dentist.GetFromJsonAsync<JsonElement>($"/api/v1/portal/cases/{setup.CaseA1}/shipments");
        var item = shipments.EnumerateArray().Single();
        Assert.Equal("TRK-PORTAL-1", item.GetProperty("trackingRef").GetString());
        Assert.Equal("CourierManual", item.GetProperty("method").GetString());
        Assert.Equal("HandedOver", item.GetProperty("status").GetString());

        // Other clinic blind 404; staff 403; anon 401.
        Assert.Equal(HttpStatusCode.NotFound,
            (await dentist.GetAsync($"/api/v1/portal/cases/{setup.CaseB1}/shipments")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await setup.Owner.GetAsync($"/api/v1/portal/cases/{setup.CaseA1}/shipments")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await Anonymous.GetAsync($"/api/v1/portal/cases/{setup.CaseA1}/shipments")).StatusCode);
    }

    [Fact]
    public async Task Portal_Notes_Thread_Shows_Messages_Only_And_Accepts_Replies()    {
        var setup = await SetupAsync("n1");
        await InviteAndAcceptScopedAsync(setup.Owner, setup.OrgId, setup.ClinicA, "portalnote@lab.test", "portalnote");
        var dentist = await LoginClientAsync("portalnote", Pw, setup.OrgId);

        var labMsg = await setup.Owner.PostAsJsonAsync($"/api/v1/cases/{setup.CaseA1}/notes",
            new { body = "Shade confirmed, milling next.", kind = "Message", replyToNoteId = (Guid?)null, attachmentAssetId = (Guid?)null });
        Assert.Equal(HttpStatusCode.Created, labMsg.StatusCode);
        var labMsgId = (await labMsg.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("caseNoteId").GetGuid();
        var labInternal = await setup.Owner.PostAsJsonAsync($"/api/v1/cases/{setup.CaseA1}/notes",
            new { body = "Internal margin check.", kind = "Decision", replyToNoteId = (Guid?)null, attachmentAssetId = (Guid?)null });
        Assert.Equal(HttpStatusCode.Created, labInternal.StatusCode);

        var thread = await dentist.GetFromJsonAsync<JsonElement>($"/api/v1/portal/cases/{setup.CaseA1}/notes");
        var notes = thread.EnumerateArray().ToList();
        Assert.Single(notes);
        Assert.Equal("Shade confirmed, milling next.", notes[0].GetProperty("body").GetString());
        Assert.False(notes[0].TryGetProperty("authorMembershipId", out _), "portal must not leak staff identities");
        Assert.False(notes[0].GetProperty("isMine").GetBoolean());

        // Dentist replies; the lab sees it through the normal thread.
        var reply = await dentist.PostAsJsonAsync($"/api/v1/portal/cases/{setup.CaseA1}/notes",
            new { body = "Thanks — patient prefers a brighter shade.", replyToNoteId = labMsgId });
        Assert.Equal(HttpStatusCode.Created, reply.StatusCode);
        var mine = await reply.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(mine.GetProperty("isMine").GetBoolean());

        var labThread = await setup.Owner.GetFromJsonAsync<JsonElement>($"/api/v1/cases/{setup.CaseA1}/notes");
        Assert.Equal(3, labThread.EnumerateArray().Count());

        // Validation + blindness: empty body 422, reply to Decision 404, other clinic 404, staff 403.
        Assert.Equal(HttpStatusCode.UnprocessableEntity,
            (await dentist.PostAsJsonAsync($"/api/v1/portal/cases/{setup.CaseA1}/notes",
                new { body = "  ", replyToNoteId = (Guid?)null })).StatusCode);
        var decisionId = (await labInternal.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("caseNoteId").GetGuid();
        Assert.Equal(HttpStatusCode.NotFound,
            (await dentist.PostAsJsonAsync($"/api/v1/portal/cases/{setup.CaseA1}/notes",
                new { body = "Reply to decision", replyToNoteId = decisionId })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await dentist.PostAsJsonAsync($"/api/v1/portal/cases/{setup.CaseB1}/notes",
                new { body = "Wrong case", replyToNoteId = (Guid?)null })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await setup.Owner.PostAsJsonAsync($"/api/v1/portal/cases/{setup.CaseA1}/notes",
                new { body = "Staff cannot use portal", replyToNoteId = (Guid?)null })).StatusCode);
    }

    [Fact]
    public async Task Portal_Files_Upload_List_Download_With_Scope_Guards()
    {
        var setup = await SetupAsync("pf1");
        await InviteAndAcceptScopedAsync(setup.Owner, setup.OrgId, setup.ClinicA, "portalfile@lab.test", "portalfile");
        var dentist = await LoginClientAsync("portalfile", Pw, setup.OrgId);

        // Dentist uploads a scan to their own case.
        var png = Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");
        var pngContent = new ByteArrayContent(png);
        pngContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/png");
        using var form = new MultipartFormDataContent
        {
            { pngContent, "file", "scan.png" }
        };
        var upload = await dentist.PostAsync($"/api/v1/portal/cases/{setup.CaseA1}/files", form);
        Assert.Equal(HttpStatusCode.Created, upload.StatusCode);
        var assetId = (await upload.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("assetId").GetGuid();

        var list = await dentist.GetFromJsonAsync<JsonElement>($"/api/v1/portal/cases/{setup.CaseA1}/files");
        var listed = list.EnumerateArray().Single();
        Assert.Equal(assetId, listed.GetProperty("assetId").GetGuid());
        Assert.Equal("scan.png", listed.GetProperty("fileName").GetString());
        Assert.Equal(1, listed.GetProperty("version").GetInt32());
        Assert.False(listed.TryGetProperty("uploadedByMembershipId", out _), "portal must not leak uploader identity");
        Assert.False(listed.TryGetProperty("storageKey", out _), "portal must not leak storage keys");

        var download = await dentist.GetAsync($"/api/v1/portal/cases/{setup.CaseA1}/files/{assetId}/content");
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal("image/png", download.Content.Headers.ContentType?.MediaType);

        // Other clinic blind; staff rejected; junk rejected by sniffing.
        Assert.Equal(HttpStatusCode.NotFound,
            (await dentist.GetAsync($"/api/v1/portal/cases/{setup.CaseB1}/files")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await setup.Owner.GetAsync($"/api/v1/portal/cases/{setup.CaseA1}/files")).StatusCode);
        using var badForm = new MultipartFormDataContent
        {
            { new ByteArrayContent(System.Text.Encoding.ASCII.GetBytes("NOT A PNG AT ALL....")) { Headers = { ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/png") } }, "file", "evil.png" }
        };
        Assert.Equal(HttpStatusCode.UnprocessableEntity,
            (await dentist.PostAsync($"/api/v1/portal/cases/{setup.CaseA1}/files", badForm)).StatusCode);

        // Rejected upload on a completed case.
        Assert.Equal(HttpStatusCode.OK, (await setup.Owner.PostAsync($"/api/v1/cases/{setup.CaseA1}/complete", null)).StatusCode);
        var lateContent = new ByteArrayContent(png);
        lateContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/png");
        using var lateForm = new MultipartFormDataContent
        {
            { lateContent, "file", "late.png" }
        };
        Assert.Equal(HttpStatusCode.Conflict,
            (await dentist.PostAsync($"/api/v1/portal/cases/{setup.CaseA1}/files", lateForm)).StatusCode);
    }
}
