// Module 02: Case Collaboration Center end-to-end integration tests.
// Real API host + real SQL Server test database. Covers internal vs
// clinic-visible isolation, clinic/lab flow, threads/mentions/edits/withdraw,
// secure attachments, idempotency/concurrency/pagination, notifications/prefs/
// mute, search, realtime SSE targeting, access revocation and audit.

using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class CaseCollaborationTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private static readonly byte[] PngBytes = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+/p9sAAAAASUVORK5CYII=");
    private static readonly string[] LabStaffPermissions =
    [
        "cases.read", "messages.internal", "messages.customer", "notifications.read",
        "assets.read", "assets.upload", "assets.download", "assets.share"
    ];

    private readonly ApiFactory _factory;

    public CaseCollaborationTests(ApiFactory factory, TestDatabase database)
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

    private async Task<Guid> CreateOrgAsync(HttpClient owner, string name)
    {
        var response = await owner.PostAsJsonAsync("/api/v1/orgs", new { legalName = name, timeZone = "UTC" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("orgId").GetGuid();
    }

    private async Task<Guid> CreateClinicAsync(HttpClient owner, Guid orgId, string name)
    {
        var response = await owner.PostAsJsonAsync($"/api/v1/orgs/{orgId}/clinics", new
        {
            name, contactName = (string?)null, email = (string?)null, phone = (string?)null,
            address = (string?)null, preferences = (string?)null, contactConsent = true, preferredChannel = (string?)null
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("clinicId").GetGuid();
    }

    private async Task<Guid> CreateAcceptedCaseAsync(HttpClient owner, Guid orgId, Guid clinicId, string patientRef)
    {
        var item = await owner.PostAsJsonAsync($"/api/v1/orgs/{orgId}/catalog/items", new
        {
            code = $"CC-{patientRef}", name = "Collab Crown", category = "Crown", unit = "unit",
            basePrice = 110m, currency = "USD", description = (string?)null
        });
        Assert.Equal(HttpStatusCode.Created, item.StatusCode);
        var itemId = (await item.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("itemId").GetGuid();
        var created = await owner.PostAsJsonAsync($"/api/v1/orgs/{orgId}/cases", new
        {
            clinicId, dentistId = (string?)null, patientRef, priority = "Normal", dueDate = (string?)null,
            notes = (string?)null,
            lines = new[] { new { catalogItemId = itemId, tooth = "11", shade = "A2", material = (string?)null, quantity = 1, notes = (string?)null } }
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var caseId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("caseId").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await owner.PostAsync($"/api/v1/cases/{caseId}/submit", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await owner.PostAsync($"/api/v1/cases/{caseId}/accept", null)).StatusCode);
        return caseId;
    }

    private async Task<Guid> InvitePortalAsync(
        HttpClient owner, Guid orgId, Guid clinicId, string email, string user, string roleName)
    {
        var dentist = await owner.PostAsJsonAsync($"/api/v1/clinics/{clinicId}/dentists",
            new { fullName = "Dr Collab", email, phone = (string?)null, specialty = (string?)null });
        Assert.Equal(HttpStatusCode.Created, dentist.StatusCode);
        var roles = await owner.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{orgId}/roles");
        var roleId = roles.EnumerateArray().Single(r => r.GetProperty("name").GetString() == roleName)
            .GetProperty("roleId").GetGuid();
        var invite = await owner.PostAsJsonAsync($"/api/v1/orgs/{orgId}/invitations",
            new { email, roleIds = new[] { roleId }, clinicId });
        Assert.Equal(HttpStatusCode.Created, invite.StatusCode);
        var accept = await Anonymous.PostAsJsonAsync("/api/v1/invitations/accept",
            new { token = _factory.MailBox.GetToken("invite", email), userName = user, password = Pw });
        Assert.Equal(HttpStatusCode.Created, accept.StatusCode);
        return (await accept.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("membershipId").GetGuid();
    }

    private async Task<(HttpClient Client, Guid MembershipId)> InviteLabAsync(
        HttpClient owner, Guid orgId, string email, string user, string[] permissions)
    {
        var roleName = $"Collab Lab {Guid.NewGuid():N}"[..28];
        var created = await owner.PostAsJsonAsync($"/api/v1/orgs/{orgId}/roles", new { name = roleName });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var roleId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("roleId").GetGuid();
        var widened = await owner.PutAsJsonAsync($"/api/v1/roles/{roleId}/permissions", new { permissions });
        Assert.Equal(HttpStatusCode.OK, widened.StatusCode);
        var invite = await owner.PostAsJsonAsync($"/api/v1/orgs/{orgId}/invitations",
            new { email, roleIds = new[] { roleId } });
        Assert.Equal(HttpStatusCode.Created, invite.StatusCode);
        var accept = await Anonymous.PostAsJsonAsync("/api/v1/invitations/accept",
            new { token = _factory.MailBox.GetToken("invite", email), userName = user, password = Pw });
        Assert.Equal(HttpStatusCode.Created, accept.StatusCode);
        var membershipId = (await accept.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("membershipId").GetGuid();
        return (await LoginAsync(user, orgId), membershipId);
    }

    private async Task<Guid> UploadAssetAsync(
        HttpClient client, Guid orgId, Guid caseId, string fileName, bool shareToPortal,
        bool portal = false)
    {
        using var form = new MultipartFormDataContent();
        var bytes = new ByteArrayContent(PngBytes);
        bytes.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(bytes, "file", fileName);
        var relative = portal
            ? $"/api/v1/portal/cases/{caseId}/files"
            : $"/api/v1/orgs/{orgId}/files?caseId={caseId}";
        var upload = await client.PostAsync(relative, form);
        Assert.Equal(HttpStatusCode.Created, upload.StatusCode);
        var assetId = (await upload.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("assetId").GetGuid();
        if (shareToPortal)
        {
            var share = await client.PutAsJsonAsync(
                $"/api/v1/orgs/{orgId}/cases/{caseId}/assets/{assetId}/portal-visibility",
                new { visible = true });
            Assert.Equal(HttpStatusCode.OK, share.StatusCode);
        }
        return assetId;
    }

    private sealed record Setup(
        HttpClient Owner, HttpClient LabStaff, Guid LabStaffMembershipId,
        HttpClient ClinicA, Guid ClinicAMembershipId,
        HttpClient ClinicB, Guid ClinicBMembershipId,
        Guid OrgId, Guid ClinicAId, Guid ClinicBId, Guid CaseA, Guid CaseB, Guid AssetA,
        string OwnerUser, string LabStaffUser, string ClinicAUser, string ClinicBUser);

    private static string LabBase(Guid orgId, Guid caseId) =>
        $"/api/v1/orgs/{orgId}/cases/{caseId}/collaboration";

    private static string PortalBase(Guid caseId) =>
        $"/api/v1/portal/cases/{caseId}/collaboration";

    private async Task<Setup> SetupAsync(string tag)
    {
        await TestDatabaseSetup.ResetAsync();
        var ownerUser = $"ccowner{tag}";
        var ownerEmail = $"{ownerUser}@lab.test";
        await RegisterConfirmAsync(Anonymous, ownerUser, ownerEmail);
        var memberless = await LoginAsync(ownerUser);
        var orgId = await CreateOrgAsync(memberless, $"Collab Lab {tag}");
        var owner = await LoginAsync(ownerUser, orgId);
        var clinicA = await CreateClinicAsync(owner, orgId, $"Collab Clinic A {tag}");
        var clinicB = await CreateClinicAsync(owner, orgId, $"Collab Clinic B {tag}");
        var caseA = await CreateAcceptedCaseAsync(owner, orgId, clinicA, $"CA-{tag}");
        var caseB = await CreateAcceptedCaseAsync(owner, orgId, clinicB, $"CB-{tag}");

        var labUser = $"cclab{tag}";
        var (labStaff, labStaffMembershipId) = await InviteLabAsync(
            owner, orgId, $"{labUser}@lab.test", labUser, LabStaffPermissions);

        var clinicAUser = $"ccca{tag}";
        var clinicAMembershipId = await InvitePortalAsync(
            owner, orgId, clinicA, $"{clinicAUser}@clinic.test", clinicAUser, "Clinic Owner");
        var clinicAclient = await LoginAsync(clinicAUser, orgId);

        var clinicBUser = $"cccb{tag}";
        var clinicBMembershipId = await InvitePortalAsync(
            owner, orgId, clinicB, $"{clinicBUser}@clinic.test", clinicBUser, "Clinic Owner");
        var clinicBClient = await LoginAsync(clinicBUser, orgId);

        var assetA = await UploadAssetAsync(owner, orgId, caseA, "shared-scan.png", shareToPortal: true);
        return new Setup(owner, labStaff, labStaffMembershipId, clinicAclient, clinicAMembershipId,
            clinicBClient, clinicBMembershipId, orgId, clinicA, clinicB, caseA, caseB, assetA,
            ownerUser, labUser, clinicAUser, clinicBUser);
    }

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        return JsonDocument.Parse(text).RootElement.Clone();
    }

    private static async Task<Guid> CreateConversationAsync(
        HttpClient client, string basePath, string title, string category, string visibility,
        params Guid[] participants)
    {
        var response = await client.PostAsJsonAsync($"{basePath}/conversations",
            new { title, category, visibility, participantMembershipIds = participants });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await JsonAsync(response)).GetProperty("conversationId").GetGuid();
    }

    private static async Task<JsonElement> SendAsync(
        HttpClient client, string basePath, Guid conversationId, object payload)
    {
        var response = await client.PostAsJsonAsync($"{basePath}/conversations/{conversationId}/messages", payload);
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.Created,
            $"Expected 201, got {(int)response.StatusCode}: {body}");
        return JsonDocument.Parse(body).RootElement.Clone();
    }

    [Fact]
    public async Task Internal_Discussion_Is_Participant_Gated_And_Invisible_To_Clinic()
    {
        var s = await SetupAsync("int");
        var lab = LabBase(s.OrgId, s.CaseA);
        var portal = PortalBase(s.CaseA);

        var convId = await CreateConversationAsync(s.Owner, lab, "Internal production",
            "Production", "Internal", s.LabStaffMembershipId);
        var msg = await SendAsync(s.Owner, lab, convId, new
        {
            body = "Internal note: check sintering temperature",
            mentionMembershipIds = new[] { s.LabStaffMembershipId },
            clientMessageId = "internal-1"
        });
        var messageId = msg.GetProperty("messageId").GetGuid();
        Assert.Equal("Internal", msg.GetProperty("visibility").GetString());
        Assert.Contains(msg.GetProperty("mentions").EnumerateArray(),
            m => m.GetProperty("membershipId").GetGuid() == s.LabStaffMembershipId);

        // Mentioned participant receives an in-app notification with case context.
        var notifs = await s.LabStaff.GetFromJsonAsync<JsonElement>("/api/v1/notifications/?pageSize=50");
        Assert.Contains(notifs.GetProperty("items").EnumerateArray(), n =>
            n.GetProperty("eventType").GetString() == "collab-mention"
            && n.GetProperty("caseId").GetGuid() == s.CaseA
            && n.GetProperty("resourceType").GetString() == "collab-conversation"
            && n.GetProperty("resourceId").GetGuid() == convId);

        // Participant can list/read; unread count starts at 1, mark-read clears it.
        var list = await JsonAsync(await s.LabStaff.GetAsync($"{lab}/conversations"));
        var summary = list.GetProperty("items").EnumerateArray()
            .Single(c => c.GetProperty("conversationId").GetGuid() == convId);
        Assert.Equal(1, summary.GetProperty("unreadCount").GetInt32());
        var messages = await JsonAsync(await s.LabStaff.GetAsync($"{lab}/conversations/{convId}/messages"));
        Assert.Single(messages.GetProperty("items").EnumerateArray(),
            m => m.GetProperty("body").GetString() == "Internal note: check sintering temperature");
        var seq = msg.GetProperty("sequence").GetInt64();
        Assert.Equal(HttpStatusCode.OK,
            (await s.LabStaff.PostAsJsonAsync($"{lab}/conversations/{convId}/read",
                new { lastReadSequence = seq })).StatusCode);
        var list2 = await JsonAsync(await s.LabStaff.GetAsync($"{lab}/conversations"));
        Assert.Equal(0, list2.GetProperty("items").EnumerateArray()
            .Single(c => c.GetProperty("conversationId").GetGuid() == convId).GetProperty("unreadCount").GetInt32());

        // Clinic side cannot discover or touch internal conversations by any route.
        var portalList = await JsonAsync(await s.ClinicA.GetAsync($"{portal}/conversations"));
        Assert.Empty(portalList.GetProperty("items").EnumerateArray());
        Assert.Equal(HttpStatusCode.NotFound, (await s.ClinicA.GetAsync($"{portal}/conversations/{convId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await s.ClinicA.GetAsync($"{portal}/conversations/{convId}/messages")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await s.ClinicA.PostAsJsonAsync(
            $"{portal}/conversations/{convId}/messages", new { body = "forged" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await s.ClinicA.GetAsync(
            $"{portal}/conversations/{convId}/mention-candidates")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await s.ClinicA.GetAsync(
            $"{portal}/conversations/{convId}/messages/{messageId}/revisions")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await s.ClinicA.PostAsJsonAsync($"{portal}/conversations",
            new { title = "Clinic internal", category = "General", visibility = "Internal" })).StatusCode);

        // A different lab employee with messages.internal is still not a participant by default.
        var conv2 = await CreateConversationAsync(s.Owner, lab, "Owner only notes", "Quality", "Internal");
        var staffList = await JsonAsync(await s.LabStaff.GetAsync($"{lab}/conversations"));
        Assert.DoesNotContain(staffList.GetProperty("items").EnumerateArray(),
            c => c.GetProperty("conversationId").GetGuid() == conv2);
        Assert.Equal(HttpStatusCode.NotFound, (await s.LabStaff.GetAsync($"{lab}/conversations/{conv2}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await s.LabStaff.GetAsync($"{lab}/conversations/{conv2}/messages")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await s.Owner.PostAsJsonAsync($"{lab}/conversations/{conv2}/participants",
            new { membershipId = s.LabStaffMembershipId })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await s.LabStaff.GetAsync($"{lab}/conversations/{conv2}")).StatusCode);

        // Cross-case path cannot load a conversation belonging to another case, and anonymous is 401.
        Assert.Equal(HttpStatusCode.NotFound, (await s.Owner.GetAsync(
            $"{LabBase(s.OrgId, s.CaseB)}/conversations/{convId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Anonymous.GetAsync($"{lab}/conversations/{convId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Anonymous.GetAsync($"{portal}/conversations/{convId}")).StatusCode);
    }

    [Fact]
    public async Task Clinic_Lab_Conversation_Flow_Archive_And_Cross_Clinic_Tenant_Isolation()
    {
        var s = await SetupAsync("flow");
        var lab = LabBase(s.OrgId, s.CaseA);
        var portal = PortalBase(s.CaseA);
        var convId = await CreateConversationAsync(s.Owner, lab, "Prescription clarification",
            "PrescriptionClarification", "ClinicVisible");

        // Clinic B cannot see the clinic A conversation/case.
        Assert.Equal(HttpStatusCode.NotFound, (await s.ClinicB.GetAsync($"{portal}/conversations/{convId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await s.ClinicB.GetAsync($"{portal}/conversations/{convId}/messages")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await s.ClinicB.GetAsync($"/api/v1/portal/cases/{s.CaseA}")).StatusCode);

        var clinicMsg = await SendAsync(s.ClinicA, portal, convId, new
        {
            body = "Clarification request: shade on tooth 11?", clientMessageId = "clinic-1"
        });
        Assert.Equal("Clinic", clinicMsg.GetProperty("authorSide").GetString());
        Assert.Equal("ClinicVisible", clinicMsg.GetProperty("visibility").GetString());
        Assert.Equal(JsonValueKind.Null, clinicMsg.GetProperty("authorDisplayName").ValueKind);

        // Laboratory staff with messages.customer receive a notification for the clinic message.
        var staffNotifs = await s.LabStaff.GetFromJsonAsync<JsonElement>("/api/v1/notifications/?pageSize=50");
        Assert.Contains(staffNotifs.GetProperty("items").EnumerateArray(), n =>
            n.GetProperty("eventType").GetString() == "collab-message"
            && n.GetProperty("caseId").GetGuid() == s.CaseA
            && n.GetProperty("resourceId").GetGuid() == convId);

        var labMsg = await SendAsync(s.Owner, lab, convId, new { body = "Use A2; confirmed with design." });
        Assert.Equal("Lab", labMsg.GetProperty("authorSide").GetString());
        Assert.NotEqual(JsonValueKind.Null, labMsg.GetProperty("authorDisplayName").ValueKind);

        // Clinic portal updates include the laboratory response with no staff identity.
        var updates = await s.ClinicA.GetFromJsonAsync<JsonElement>("/api/v1/portal/updates?take=20");
        Assert.Contains(updates.GetProperty("items").EnumerateArray(), u =>
            u.GetProperty("eventType").GetString() == "collab-message"
            && u.GetProperty("caseId").GetGuid() == s.CaseA);
        var portalMessages = await JsonAsync(await s.ClinicA.GetAsync($"{portal}/conversations/{convId}/messages"));
        var portalItems = portalMessages.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(2, portalItems.Count);
        Assert.Equal("Clarification request: shade on tooth 11?", portalItems[0].GetProperty("body").GetString());
        Assert.True(portalItems[0].GetProperty("isMine").GetBoolean());
        Assert.Equal("Use A2; confirmed with design.", portalItems[1].GetProperty("body").GetString());
        Assert.Equal(JsonValueKind.Null, portalItems[1].GetProperty("authorDisplayName").ValueKind);
        Assert.All(portalItems, m => Assert.Equal("ClinicVisible", m.GetProperty("visibility").GetString()));

        // Archive blocks writes; restore re-enables them. Only creator clinic user can archive on clinic side.
        var archived = await s.Owner.PostAsync($"{lab}/conversations/{convId}/archive", null);
        Assert.Equal(HttpStatusCode.OK, archived.StatusCode);
        Assert.Equal("Archived", (await JsonAsync(archived)).GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.Conflict, (await s.ClinicA.PostAsJsonAsync(
            $"{portal}/conversations/{convId}/messages", new { body = "while archived" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await s.Owner.PostAsync($"{lab}/conversations/{convId}/restore", null)).StatusCode);
        await SendAsync(s.ClinicA, portal, convId, new { body = "Thanks, proceeding." });

        // Read-only clinic role can read but cannot post or create.
        var roUser = $"ccro{s.OrgId:N}"[..18];
        var roEmail = $"{roUser}@clinic.test";
        var roMembership = await InvitePortalAsync(s.Owner, s.OrgId, s.ClinicAId, roEmail, roUser, "Clinic Read-only");
        Assert.NotEqual(Guid.Empty, roMembership);
        var roClient = await LoginAsync(roUser, s.OrgId);
        Assert.Equal(HttpStatusCode.OK, (await roClient.GetAsync($"{portal}/conversations/{convId}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await roClient.GetAsync($"{portal}/conversations/{convId}/messages")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await roClient.PostAsJsonAsync(
            $"{portal}/conversations/{convId}/messages", new { body = "read-only attempt" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await roClient.PostAsJsonAsync($"{portal}/conversations",
            new { title = "Read only create", category = "General", visibility = "ClinicVisible" })).StatusCode);

        // Cross-tenant lab isolation: second organization token cannot use org A case routes.
        await RegisterConfirmAsync(Anonymous, "ccother", "ccother@lab.test");
        var otherMemberless = await LoginAsync("ccother");
        var otherOrg = await CreateOrgAsync(otherMemberless, "Other Collab Lab");
        var otherOwner = await LoginAsync("ccother", otherOrg);
        Assert.Equal(HttpStatusCode.Forbidden, (await otherOwner.GetAsync($"{lab}/conversations/{convId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await otherOwner.GetAsync(
            $"{LabBase(otherOrg, s.CaseA)}/conversations/{convId}")).StatusCode);
    }

    [Fact]
    public async Task Threads_Edits_Revisions_Withdraw_Mentions_And_Validation()
    {
        var s = await SetupAsync("edit");
        var lab = LabBase(s.OrgId, s.CaseA);
        var portal = PortalBase(s.CaseA);
        var convId = await CreateConversationAsync(s.Owner, lab, "Design feedback",
            "DesignFeedback", "ClinicVisible");

        // A second clinic colleague makes mention candidates observable.
        var colleagueUser = $"cccol{s.OrgId:N}"[..18];
        var colleagueMembership = await InvitePortalAsync(s.Owner, s.OrgId, s.ClinicAId,
            $"{colleagueUser}@clinic.test", colleagueUser, "Clinic Coordinator");
        Assert.NotEqual(Guid.Empty, colleagueMembership);

        var clinicMsg = await SendAsync(s.ClinicA, portal, convId, new
        {
            body = "Original clinic question", clientMessageId = "clinic-q"
        });
        var clinicMsgId = clinicMsg.GetProperty("messageId").GetGuid();

        // Reply references the root message.
        var reply = await SendAsync(s.Owner, lab, convId, new
        {
            body = "Reply from lab", parentMessageId = clinicMsgId
        });
        var replyId = reply.GetProperty("messageId").GetGuid();
        Assert.Equal(clinicMsgId, reply.GetProperty("parentMessageId").GetGuid());
        Assert.Equal("Clinic", reply.GetProperty("parentAuthorSide").GetString());
        Assert.Equal("Original clinic question", reply.GetProperty("parentPreview").GetString());

        // Author edits within window; previous body survives in revision history.
        var edited = await s.Owner.PatchAsJsonAsync($"{lab}/conversations/{convId}/messages/{replyId}",
            new { body = "Reply from lab (edited)" });
        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        var editedBody = await JsonAsync(edited);
        Assert.True(editedBody.GetProperty("isEdited").GetBoolean());
        Assert.Equal("Reply from lab (edited)", editedBody.GetProperty("body").GetString());
        var labRevisions = await s.Owner.GetFromJsonAsync<JsonElement>(
            $"{lab}/conversations/{convId}/messages/{replyId}/revisions");
        var rev = Assert.Single(labRevisions.EnumerateArray());
        Assert.Equal("Reply from lab", rev.GetProperty("previousBody").GetString());
        Assert.Equal("Lab", rev.GetProperty("editorSide").GetString());
        Assert.NotEqual(JsonValueKind.Null, rev.GetProperty("editorDisplayName").ValueKind);
        var clinicRevisions = await s.ClinicA.GetFromJsonAsync<JsonElement>(
            $"{portal}/conversations/{convId}/messages/{replyId}/revisions");
        Assert.Equal(JsonValueKind.Null, clinicRevisions.EnumerateArray().Single().GetProperty("editorDisplayName").ValueKind);

        // Doctor edits again -> second revision; non-author edits are rejected (same or other side).
        Assert.Equal(HttpStatusCode.OK, (await s.Owner.PatchAsJsonAsync(
            $"{lab}/conversations/{convId}/messages/{replyId}", new { body = "Reply from lab (edited twice)" })).StatusCode);
        var revisions2 = await s.Owner.GetFromJsonAsync<JsonElement>(
            $"{lab}/conversations/{convId}/messages/{replyId}/revisions");
        Assert.Equal(2, revisions2.GetArrayLength());
        Assert.Equal(HttpStatusCode.Forbidden, (await s.ClinicA.PatchAsJsonAsync(
            $"{portal}/conversations/{convId}/messages/{replyId}", new { body = "clinic edit lab message" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await s.LabStaff.PatchAsJsonAsync(
            $"{lab}/conversations/{convId}/messages/{replyId}", new { body = "other staff edit" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await s.ClinicA.DeleteAsync(
            $"{portal}/conversations/{convId}/messages/{replyId}")).StatusCode);

        // Mention candidates never expose lab staff to the clinic.
        var clinicCandidates = await s.ClinicA.GetFromJsonAsync<JsonElement>(
            $"{portal}/conversations/{convId}/mention-candidates");
        Assert.All(clinicCandidates.EnumerateArray(), c => Assert.Equal("Clinic", c.GetProperty("side").GetString()));
        Assert.DoesNotContain(clinicCandidates.EnumerateArray(), c =>
            c.GetProperty("membershipId").GetGuid() == s.LabStaffMembershipId);
        Assert.Contains(clinicCandidates.EnumerateArray(), c =>
            c.GetProperty("membershipId").GetGuid() == colleagueMembership);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await s.ClinicA.PostAsJsonAsync(
            $"{portal}/conversations/{convId}/messages",
            new { body = "forged lab mention", mentionMembershipIds = new[] { s.LabStaffMembershipId } })).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await s.ClinicA.PostAsJsonAsync(
            $"{portal}/conversations/{convId}/messages",
            new { body = "forged unknown mention", mentionMembershipIds = new[] { Guid.NewGuid() } })).StatusCode);

        var labCandidates = await s.Owner.GetFromJsonAsync<JsonElement>(
            $"{lab}/conversations/{convId}/mention-candidates");
        Assert.Contains(labCandidates.EnumerateArray(), c => c.GetProperty("membershipId").GetGuid() == s.ClinicAMembershipId);
        Assert.Contains(labCandidates.EnumerateArray(), c => c.GetProperty("membershipId").GetGuid() == s.LabStaffMembershipId);
        await SendAsync(s.Owner, lab, convId, new
        {
            body = "Mentioning the clinic owner", mentionMembershipIds = new[] { s.ClinicAMembershipId }
        });
        var clinicNotifs = await s.ClinicA.GetFromJsonAsync<JsonElement>("/api/v1/portal/updates?take=20");
        Assert.Contains(clinicNotifs.GetProperty("items").EnumerateArray(), n =>
            n.GetProperty("eventType").GetString() == "collab-mention");

        // Withdraw: body removed from projections, replies/edits blocked, clinic history stays coherent.
        var withdrawn = await s.Owner.DeleteAsync($"{lab}/conversations/{convId}/messages/{replyId}");
        Assert.Equal(HttpStatusCode.OK, withdrawn.StatusCode);
        var w = await JsonAsync(withdrawn);
        Assert.Equal("Withdrawn", w.GetProperty("status").GetString());
        Assert.Equal(string.Empty, w.GetProperty("body").GetString());
        Assert.Equal(HttpStatusCode.Conflict, (await s.ClinicA.PostAsJsonAsync(
            $"{portal}/conversations/{convId}/messages", new { body = "reply", parentMessageId = replyId })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await s.Owner.PatchAsJsonAsync(
            $"{lab}/conversations/{convId}/messages/{replyId}", new { body = "edit withdrawn" })).StatusCode);

        // Edit window expiry: backdate the message in the test DB then edit -> conflict.
        var timed = await SendAsync(s.Owner, lab, convId, new { body = "Will expire" });
        var timedId = timed.GetProperty("messageId").GetGuid();
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            await db.CaseMessages.IgnoreQueryFilters()
                .Where(m => m.MessageId == timedId)
                .ExecuteUpdateAsync(u => u.SetProperty(m => m.CreatedAtUtc, DateTimeOffset.UtcNow.AddMinutes(-20)));
        }
        Assert.Equal(HttpStatusCode.Conflict, (await s.Owner.PatchAsJsonAsync(
            $"{lab}/conversations/{convId}/messages/{timedId}", new { body = "Too late" })).StatusCode);

        // Validation + stored XSS stays inert text.
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await s.Owner.PostAsJsonAsync(
            $"{lab}/conversations/{convId}/messages", new { body = "   " })).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await s.Owner.PostAsJsonAsync(
            $"{lab}/conversations/{convId}/messages", new { body = new string('x', 4001) })).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await s.Owner.PostAsJsonAsync(
            $"{lab}/conversations/{convId}/messages", new { body = "bad\u0001control" })).StatusCode);
        const string xss = "<script>alert('xss')</script> & <img src=x onerror=alert(1)>";
        var xssResp = await SendAsync(s.Owner, lab, convId, new { body = xss });
        Assert.Equal(xss, xssResp.GetProperty("body").GetString());
        Assert.Equal("text", xssResp.GetProperty("contentType").GetString());
    }

    [Fact]
    public async Task Attachments_Revalidate_Authorization_And_Preserve_History()
    {
        var s = await SetupAsync("file");
        var lab = LabBase(s.OrgId, s.CaseA);
        var portal = PortalBase(s.CaseA);

        // Unshared lab asset cannot be attached to a clinic-visible message.
        var unshared = await UploadAssetAsync(s.Owner, s.OrgId, s.CaseA, "internal-only.png", shareToPortal: false);
        var visibleConv = await CreateConversationAsync(s.Owner, lab, "Clinic file exchange",
            "General", "ClinicVisible");
        var blocked = await s.Owner.PostAsJsonAsync($"{lab}/conversations/{visibleConv}/messages",
            new { body = "Attach private", attachmentAssetIds = new[] { unshared } });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, blocked.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await s.Owner.PostAsJsonAsync(
            $"{lab}/conversations/{visibleConv}/messages",
            new { body = "Too many files", attachmentAssetIds = Enumerable.Range(0, 6).Select(_ => Guid.NewGuid()).ToArray() })).StatusCode);

        // Internal message can attach an unshared lab asset; clinic can never reach it.
        var internalConv = await CreateConversationAsync(s.Owner, lab, "Internal files",
            "Quality", "Internal", s.LabStaffMembershipId);
        var internalMsg = await SendAsync(s.Owner, lab, internalConv, new
        {
            body = "Internal file", attachmentAssetIds = new[] { unshared }
        });
        var internalAtt = Assert.Single(internalMsg.GetProperty("attachments").EnumerateArray());
        var internalAttId = internalAtt.GetProperty("attachmentId").GetGuid();
        Assert.True(internalAtt.GetProperty("available").GetBoolean());
        var labDownload = await s.LabStaff.GetAsync(
            $"{lab}/conversations/{internalConv}/messages/{internalMsg.GetProperty("messageId").GetGuid()}/attachments/{internalAttId}/download");
        Assert.Equal(HttpStatusCode.OK, labDownload.StatusCode);
        Assert.Equal(PngBytes, await labDownload.Content.ReadAsByteArrayAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await s.ClinicA.GetAsync(
            $"{portal}/conversations/{internalConv}/messages/{internalMsg.GetProperty("messageId").GetGuid()}/attachments/{internalAttId}/download")).StatusCode);

        // Clinic-visible shared asset downloads for authorized clinic/lab only.
        var shareMsg = await SendAsync(s.Owner, lab, visibleConv, new
        {
            body = "Shared scan", attachmentAssetIds = new[] { s.AssetA }
        });
        var shareMsgId = shareMsg.GetProperty("messageId").GetGuid();
        var sharedAtt = Assert.Single(shareMsg.GetProperty("attachments").EnumerateArray());
        var sharedAttId = sharedAtt.GetProperty("attachmentId").GetGuid();
        Assert.Equal(1, sharedAtt.GetProperty("version").GetInt32());
        var clinicDownload = await s.ClinicA.GetAsync(
            $"{portal}/conversations/{visibleConv}/messages/{shareMsgId}/attachments/{sharedAttId}/download");
        Assert.Equal(HttpStatusCode.OK, clinicDownload.StatusCode);
        Assert.Equal("image/png", clinicDownload.Content.Headers.ContentType?.MediaType);
        Assert.Equal(PngBytes, await clinicDownload.Content.ReadAsByteArrayAsync());
        Assert.Equal(HttpStatusCode.OK, (await s.LabStaff.GetAsync(
            $"{lab}/conversations/{visibleConv}/messages/{shareMsgId}/attachments/{sharedAttId}/download")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Anonymous.GetAsync(
            $"{portal}/conversations/{visibleConv}/messages/{shareMsgId}/attachments/{sharedAttId}/download")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await s.ClinicB.GetAsync(
            $"{portal}/conversations/{visibleConv}/messages/{shareMsgId}/attachments/{sharedAttId}/download")).StatusCode);

        // Deleted asset: metadata stays visible as unavailable, download is gone.
        var tempAsset = await UploadAssetAsync(s.Owner, s.OrgId, s.CaseA, "to-delete.png", shareToPortal: true);
        var tempMsg = await SendAsync(s.Owner, lab, visibleConv, new
        {
            body = "Attached then removed", attachmentAssetIds = new[] { tempAsset }
        });
        var tempMsgId = tempMsg.GetProperty("messageId").GetGuid();
        var tempAttId = tempMsg.GetProperty("attachments").EnumerateArray().Single().GetProperty("attachmentId").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await s.Owner.DeleteAsync($"/api/v1/files/{tempAsset}")).StatusCode);
        var history = await JsonAsync(await s.ClinicA.GetAsync($"{portal}/conversations/{visibleConv}/messages"));
        var historyMsg = history.GetProperty("items").EnumerateArray()
            .Single(m => m.GetProperty("messageId").GetGuid() == tempMsgId);
        var historyAtt = historyMsg.GetProperty("attachments").EnumerateArray().Single();
        Assert.False(historyAtt.GetProperty("available").GetBoolean());
        Assert.Equal("unavailable", historyAtt.GetProperty("unavailableReason").GetString());
        Assert.Equal("to-delete.png", historyAtt.GetProperty("fileName").GetString());
        Assert.Equal(HttpStatusCode.NotFound, (await s.ClinicA.GetAsync(
            $"{portal}/conversations/{visibleConv}/messages/{tempMsgId}/attachments/{tempAttId}/download")).StatusCode);

        // Author removes attachment relationship within edit window; asset bytes are untouched.
        var removed = await s.Owner.DeleteAsync(
            $"{lab}/conversations/{visibleConv}/messages/{shareMsgId}/attachments/{sharedAttId}");
        Assert.Equal(HttpStatusCode.OK, removed.StatusCode);
        Assert.Empty((await JsonAsync(removed)).GetProperty("attachments").EnumerateArray());
        Assert.Equal(HttpStatusCode.NotFound, (await s.ClinicA.GetAsync(
            $"{portal}/conversations/{visibleConv}/messages/{shareMsgId}/attachments/{sharedAttId}/download")).StatusCode);
    }

    [Fact]
    public async Task Idempotency_Concurrency_And_Pagination_Work_With_Real_Data()
    {
        var s = await SetupAsync("conc");
        var lab = LabBase(s.OrgId, s.CaseA);
        var portal = PortalBase(s.CaseA);
        var conv = await CreateConversationAsync(s.Owner, lab, "Concurrent replies",
            "Production", "ClinicVisible");

        // Sequential retry with the same client message id returns the same persisted message.
        var first = await SendAsync(s.Owner, lab, conv, new { body = "Original idempotent", clientMessageId = "retry-1" });
        var replay = await SendAsync(s.Owner, lab, conv, new { body = "Different body on replay", clientMessageId = "retry-1" });
        Assert.Equal(first.GetProperty("messageId").GetGuid(), replay.GetProperty("messageId").GetGuid());
        Assert.Equal("Original idempotent", replay.GetProperty("body").GetString());
        var afterReplay = await JsonAsync(await s.Owner.GetAsync($"{lab}/conversations/{conv}/messages?take=100"));
        Assert.Single(afterReplay.GetProperty("items").EnumerateArray(),
            m => m.GetProperty("body").GetString() == "Original idempotent");

        // Concurrent sends from two users must all persist with unique monotonic sequences.
        var clients = new List<HttpClient>();
        for (var i = 0; i < 3; i++)
        {
            clients.Add(await LoginAsync(s.OwnerUser, s.OrgId));
            clients.Add(await LoginAsync(s.LabStaffUser, s.OrgId));
        }
        var sends = clients.Select((client, index) => client.PostAsJsonAsync(
            $"{lab}/conversations/{conv}/messages",
            new { body = $"Concurrent-{index}", clientMessageId = $"conc-{index}" })).ToList();
        var responses = await Task.WhenAll(sends);
        Assert.All(responses, r => Assert.Equal(HttpStatusCode.Created, r.StatusCode));
        var parsed = await Task.WhenAll(responses.Select(JsonAsync));
        var concurrentIds = parsed.Select(p => p.GetProperty("messageId").GetGuid()).ToHashSet();
        Assert.Equal(clients.Count, concurrentIds.Count);
        var sequences = parsed.Select(p => p.GetProperty("sequence").GetInt64()).ToList();
        Assert.Equal(sequences.Count, sequences.Distinct().Count());

        // Concurrent duplicate retries never create duplicate rows.
        var dupClients = new[] { await LoginAsync(s.OwnerUser, s.OrgId), await LoginAsync(s.OwnerUser, s.OrgId) };
        var dupResponses = await Task.WhenAll(dupClients.Select(c => c.PostAsJsonAsync(
            $"{lab}/conversations/{conv}/messages",
            new { body = "Parallel duplicate", clientMessageId = "parallel-dup" })));
        Assert.Contains(dupResponses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.All(dupResponses, r => Assert.True(r.StatusCode is HttpStatusCode.Created or HttpStatusCode.Conflict,
            $"Unexpected duplicate status {(int)r.StatusCode}"));
        var all = await JsonAsync(await s.Owner.GetAsync($"{lab}/conversations/{conv}/messages?take=100"));
        Assert.Single(all.GetProperty("items").EnumerateArray(),
            m => m.GetProperty("body").GetString() == "Parallel duplicate");

        // Message pagination: newest page, older cursor, after-sequence polling.
        var pageConv = await CreateConversationAsync(s.ClinicA, portal, "Pagination thread",
            "General", "ClinicVisible");
        var sentBodies = new List<string>();
        for (var i = 0; i < 7; i++)
        {
            var body = $"Paged {i}";
            sentBodies.Add(body);
            await SendAsync(s.ClinicA, portal, pageConv, new { body });
        }
        var latest = await JsonAsync(await s.Owner.GetAsync($"{lab}/conversations/{pageConv}/messages?take=3"));
        var latestItems = latest.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(["Paged 4", "Paged 5", "Paged 6"], latestItems.Select(m => m.GetProperty("body").GetString()).ToArray());
        Assert.True(latest.GetProperty("hasMoreOlder").GetBoolean());
        var oldestOnPage = latestItems[0].GetProperty("sequence").GetInt64();
        var older = await JsonAsync(await s.Owner.GetAsync(
            $"{lab}/conversations/{pageConv}/messages?beforeSequence={oldestOnPage}&take=3"));
        Assert.Equal(["Paged 1", "Paged 2", "Paged 3"], older.GetProperty("items").EnumerateArray()
            .Select(m => m.GetProperty("body").GetString()).ToArray());
        Assert.True(older.GetProperty("hasMoreOlder").GetBoolean());
        var oldest2 = older.GetProperty("items").EnumerateArray().First().GetProperty("sequence").GetInt64();
        var oldestPage = await JsonAsync(await s.Owner.GetAsync(
            $"{lab}/conversations/{pageConv}/messages?beforeSequence={oldest2}&take=3"));
        Assert.Single(oldestPage.GetProperty("items").EnumerateArray());
        Assert.False(oldestPage.GetProperty("hasMoreOlder").GetBoolean());
        var lastSeq = latestItems[^1].GetProperty("sequence").GetInt64();
        await SendAsync(s.ClinicA, portal, pageConv, new { body = "Paged 7" });
        var newer = await JsonAsync(await s.Owner.GetAsync(
            $"{lab}/conversations/{pageConv}/messages?afterSequence={lastSeq}"));
        Assert.Single(newer.GetProperty("items").EnumerateArray());
        Assert.Equal("Paged 7", newer.GetProperty("items").EnumerateArray().Single().GetProperty("body").GetString());
    }

    [Fact]
    public async Task Notifications_Preferences_Mute_And_Access_Revocation()
    {
        var s = await SetupAsync("notif");
        var lab = LabBase(s.OrgId, s.CaseA);
        var portal = PortalBase(s.CaseA);
        var conv = await CreateConversationAsync(s.Owner, lab, "Notification controls",
            "General", "ClinicVisible");

        static int CountForCase(JsonElement updates, Guid caseId) => updates.GetProperty("items")
            .EnumerateArray().Count(u => u.GetProperty("caseId").GetGuid() == caseId);

        // Clinic user disables collaboration notifications -> lab message creates no portal update.
        var off = await s.ClinicA.PutAsJsonAsync("/api/v1/portal/notification-preferences",
            new { caseUpdates = true, collaboration = false, delivery = true, billing = true });
        Assert.Equal(HttpStatusCode.OK, off.StatusCode);
        await SendAsync(s.Owner, lab, conv, new { body = "Suppressed by preferences" });
        var updatesOff = await s.ClinicA.GetFromJsonAsync<JsonElement>("/api/v1/portal/updates?take=50");
        Assert.Equal(0, CountForCase(updatesOff, s.CaseA));

        // Re-enable -> notification appears; mute suppresses general messages but not mentions.
        Assert.Equal(HttpStatusCode.OK, (await s.ClinicA.PutAsJsonAsync("/api/v1/portal/notification-preferences",
            new { caseUpdates = true, collaboration = true, delivery = true, billing = true })).StatusCode);
        await SendAsync(s.Owner, lab, conv, new { body = "Delivered after re-enable" });
        var updatesOn = await s.ClinicA.GetFromJsonAsync<JsonElement>("/api/v1/portal/updates?take=50");
        Assert.Equal(1, CountForCase(updatesOn, s.CaseA));

        var mute = await s.ClinicA.PostAsJsonAsync($"{portal}/conversations/{conv}/mute", new { muted = true });
        Assert.Equal(HttpStatusCode.OK, mute.StatusCode);
        await SendAsync(s.Owner, lab, conv, new { body = "Suppressed by mute" });
        var updatesMuted = await s.ClinicA.GetFromJsonAsync<JsonElement>("/api/v1/portal/updates?take=50");
        Assert.Equal(1, CountForCase(updatesMuted, s.CaseA));
        await SendAsync(s.Owner, lab, conv, new { body = "Mention overrides mute", mentionMembershipIds = new[] { s.ClinicAMembershipId } });
        var updatesMention = await s.ClinicA.GetFromJsonAsync<JsonElement>("/api/v1/portal/updates?take=50");
        Assert.Equal(2, CountForCase(updatesMention, s.CaseA));
        Assert.Contains(updatesMention.GetProperty("items").EnumerateArray(), u =>
            u.GetProperty("eventType").GetString() == "collab-mention");

        // Participant removal revokes internal access and future notifications.
        var internalConv = await CreateConversationAsync(s.Owner, lab, "Revocation test",
            "Quality", "Internal", s.LabStaffMembershipId);
        await SendAsync(s.Owner, lab, internalConv, new { body = "Before removal" });
        var beforeNotifs = await s.LabStaff.GetFromJsonAsync<JsonElement>("/api/v1/notifications/?pageSize=50");
        Assert.Contains(beforeNotifs.GetProperty("items").EnumerateArray(),
            n => n.GetProperty("resourceId").GetGuid() == internalConv && n.GetProperty("eventType").GetString() == "collab-message");
        var removed = await s.Owner.DeleteAsync($"{lab}/conversations/{internalConv}/participants/{s.LabStaffMembershipId}");
        Assert.Equal(HttpStatusCode.OK, removed.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await s.LabStaff.GetAsync($"{lab}/conversations/{internalConv}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await s.LabStaff.GetAsync($"{lab}/conversations/{internalConv}/messages")).StatusCode);
        var staffListAfter = await JsonAsync(await s.LabStaff.GetAsync($"{lab}/conversations"));
        Assert.DoesNotContain(staffListAfter.GetProperty("items").EnumerateArray(),
            c => c.GetProperty("conversationId").GetGuid() == internalConv);
        await SendAsync(s.Owner, lab, internalConv, new { body = "After removal" });
        var afterNotifs = await s.LabStaff.GetFromJsonAsync<JsonElement>("/api/v1/notifications/?pageSize=50");
        Assert.Single(afterNotifs.GetProperty("items").EnumerateArray(),
            n => n.GetProperty("resourceId").GetGuid() == internalConv);

        // Suspended account loses access even with an existing token.
        var suspend = await s.Owner.PatchAsJsonAsync($"/api/v1/memberships/{s.LabStaffMembershipId}/suspend",
            new { reason = "Collaboration security test suspension" });
        Assert.Equal(HttpStatusCode.OK, suspend.StatusCode);
        var afterSuspend = await s.LabStaff.GetAsync($"{lab}/conversations");
        Assert.True(afterSuspend.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden,
            $"Suspended account got {(int)afterSuspend.StatusCode}");
    }

    [Fact]
    public async Task Search_Filters_And_Visibility_Isolation_Are_Enforced()
    {
        var s = await SetupAsync("srch");
        var lab = LabBase(s.OrgId, s.CaseA);
        var portal = PortalBase(s.CaseA);
        var internalConv = await CreateConversationAsync(s.Owner, lab, "Internal alpha thread",
            "Production", "Internal", s.LabStaffMembershipId);
        await SendAsync(s.Owner, lab, internalConv, new { body = "internal secret keyword alpha" });
        var visibleConv = await CreateConversationAsync(s.Owner, lab, "Clinic alpha thread",
            "DesignFeedback", "ClinicVisible");
        await SendAsync(s.ClinicA, portal, visibleConv, new { body = "clinic visible keyword alpha" });
        await SendAsync(s.Owner, lab, visibleConv, new { body = "lab reply beta", attachmentAssetIds = new[] { s.AssetA } });

        // Clinic search/list never surfaces internal content.
        var clinicSearch = await s.ClinicA.GetFromJsonAsync<JsonElement>($"{portal}/search?q=keyword");
        Assert.Equal(1, clinicSearch.GetProperty("total").GetInt32());
        Assert.Equal("clinic visible keyword alpha", clinicSearch.GetProperty("items").EnumerateArray().Single().GetProperty("preview").GetString());
        Assert.Equal(0, (await s.ClinicA.GetFromJsonAsync<JsonElement>($"{portal}/search?q=internal")).GetProperty("total").GetInt32());
        var clinicList = await s.ClinicA.GetFromJsonAsync<JsonElement>($"{portal}/conversations?search=alpha");
        var clinicItem = Assert.Single(clinicList.GetProperty("items").EnumerateArray());
        Assert.Equal(visibleConv, clinicItem.GetProperty("conversationId").GetGuid());
        Assert.Equal("ClinicVisible", clinicItem.GetProperty("visibility").GetString());

        // Lab participant with both permissions finds both; a clinic-visible-only lab employee never sees internal.
        Assert.Equal(2, (await s.Owner.GetFromJsonAsync<JsonElement>($"{lab}/search?q=keyword")).GetProperty("total").GetInt32());
        var clinicOnlyUser = $"ccco{s.OrgId:N}"[..18];
        var (clinicOnly, _) = await InviteLabAsync(s.Owner, s.OrgId, $"{clinicOnlyUser}@lab.test",
            clinicOnlyUser, ["cases.read", "messages.customer", "notifications.read"]);
        Assert.Equal(0, (await clinicOnly.GetFromJsonAsync<JsonElement>($"{lab}/search?q=internal")).GetProperty("total").GetInt32());
        Assert.Equal(1, (await clinicOnly.GetFromJsonAsync<JsonElement>($"{lab}/search?q=keyword")).GetProperty("total").GetInt32());
        var clinicOnlyList = await clinicOnly.GetFromJsonAsync<JsonElement>($"{lab}/conversations");
        Assert.DoesNotContain(clinicOnlyList.GetProperty("items").EnumerateArray(),
            c => c.GetProperty("conversationId").GetGuid() == internalConv);
        Assert.Equal(HttpStatusCode.NotFound, (await clinicOnly.GetAsync($"{lab}/conversations/{internalConv}")).StatusCode);

        // Filters: category, hasAttachment, date range, validation + bounded pagination.
        var attachSearch = await s.Owner.GetFromJsonAsync<JsonElement>($"{lab}/search?hasAttachment=true");
        Assert.Equal(1, attachSearch.GetProperty("total").GetInt32());
        var categorySearch = await s.Owner.GetFromJsonAsync<JsonElement>($"{lab}/search?category=DesignFeedback");
        Assert.All(categorySearch.GetProperty("items").EnumerateArray(),
            i => Assert.Equal("DesignFeedback", i.GetProperty("conversationCategory").GetString()));
        var future = Uri.EscapeDataString(DateTimeOffset.UtcNow.AddDays(2).ToString("O"));
        Assert.Equal(0, (await s.Owner.GetFromJsonAsync<JsonElement>($"{lab}/search?fromUtc={future}")).GetProperty("total").GetInt32());
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await s.Owner.GetAsync(
            $"{lab}/search?fromUtc={future}&toUtc={Uri.EscapeDataString(DateTimeOffset.UtcNow.ToString("O"))}")).StatusCode);
        var paged = await s.Owner.GetFromJsonAsync<JsonElement>($"{lab}/search?q=keyword&page=1&pageSize=1");
        Assert.Equal(2, paged.GetProperty("total").GetInt32());
        Assert.Single(paged.GetProperty("items").EnumerateArray());
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await s.Owner.GetAsync(
            $"{lab}/conversations?category=NotACategory")).StatusCode);
    }

    private sealed class SseCollector : IAsyncDisposable
    {
        private readonly ConcurrentQueue<string> _lines = new();
        private readonly CancellationTokenSource _cts;
        private readonly Task _loop;
        public SseCollector(StreamReader reader, CancellationToken ct)
        {
            _cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            _loop = Task.Run(async () =>
            {
                try
                {
                    while (!_cts.IsCancellationRequested)
                    {
                        var line = await reader.ReadLineAsync(_cts.Token);
                        if (line is null) break;
                        _lines.Enqueue(line);
                    }
                }
                catch { /* stream closed or test done */ }
            });
        }

        public async Task<bool> WaitForAsync(string marker, int timeoutMs)
        {
            var deadline = DateTimeOffset.UtcNow.AddMilliseconds(timeoutMs);
            while (DateTimeOffset.UtcNow < deadline)
            {
                if (_lines.Any(l => l.Contains(marker, StringComparison.Ordinal))) return true;
                await Task.Delay(50);
            }
            return _lines.Any(l => l.Contains(marker, StringComparison.Ordinal));
        }

        public async ValueTask DisposeAsync()
        {
            _cts.Cancel();
            try { await _loop; } catch { }
            _cts.Dispose();
        }
    }

    [Fact]
    public async Task Realtime_Sse_Hints_Are_Authorized_And_Internal_Not_Leaked_To_Clinic()
    {
        var s = await SetupAsync("sse");
        var lab = LabBase(s.OrgId, s.CaseA);
        var portal = PortalBase(s.CaseA);
        var internalConv = await CreateConversationAsync(s.Owner, lab, "SSE internal",
            "Production", "Internal", s.LabStaffMembershipId);
        var visibleConv = await CreateConversationAsync(s.Owner, lab, "SSE clinic",
            "General", "ClinicVisible");

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        using var labStreamClient = _factory.CreateClient();
        labStreamClient.DefaultRequestHeaders.Authorization = s.LabStaff.DefaultRequestHeaders.Authorization;
        using var labResponse = await labStreamClient.GetAsync(
            $"{lab}/stream", HttpCompletionOption.ResponseHeadersRead, cts.Token);
        Assert.Equal(HttpStatusCode.OK, labResponse.StatusCode);
        Assert.StartsWith("text/event-stream", labResponse.Content.Headers.ContentType?.MediaType);
        using var labReader = new StreamReader(await labResponse.Content.ReadAsStreamAsync(cts.Token));
        await using var labCollector = new SseCollector(labReader, cts.Token);

        using var clinicStreamClient = _factory.CreateClient();
        clinicStreamClient.DefaultRequestHeaders.Authorization = s.ClinicA.DefaultRequestHeaders.Authorization;
        using var clinicResponse = await clinicStreamClient.GetAsync(
            $"{portal}/stream", HttpCompletionOption.ResponseHeadersRead, cts.Token);
        Assert.Equal(HttpStatusCode.OK, clinicResponse.StatusCode);
        using var clinicReader = new StreamReader(await clinicResponse.Content.ReadAsStreamAsync(cts.Token));
        await using var clinicCollector = new SseCollector(clinicReader, cts.Token);
        await Task.Delay(400, cts.Token);

        // Internal message sends a hint to the lab participant, never to the clinic connection.
        await SendAsync(s.Owner, lab, internalConv, new { body = "Internal SSE message" });
        Assert.True(await labCollector.WaitForAsync("event: collaboration", 8000),
            "Lab collaboration stream did not receive the internal message hint.");
        Assert.False(await clinicCollector.WaitForAsync("event: collaboration", 1200),
            "Clinic stream must not receive hints for an internal message.");

        // Clinic-visible message reaches the clinic connection (opaque hint; content comes from REST).
        await SendAsync(s.Owner, lab, visibleConv, new { body = "Clinic SSE message" });
        Assert.True(await clinicCollector.WaitForAsync("event: collaboration", 8000),
            "Clinic collaboration stream did not receive the clinic-visible message hint.");

        // Stream requires authentication and case/clinic authorization.
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await Anonymous.GetAsync($"{lab}/stream")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await Anonymous.GetAsync($"{portal}/stream")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await s.ClinicB.GetAsync($"{portal}/stream")).StatusCode);
    }

    [Fact]
    public async Task Audit_Outbox_Records_Collaboration_Events_Without_Message_Bodies()
    {
        var s = await SetupAsync("audit");
        var lab = LabBase(s.OrgId, s.CaseA);
        var conv = await CreateConversationAsync(s.Owner, lab, "Audit thread", "General", "ClinicVisible");
        await SendAsync(s.ClinicA, PortalBase(s.CaseA), conv, new
        {
            body = "CONFIDENTIAL_BODY_MARKER_93", clientMessageId = "audit-1"
        });

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
        var payloads = await db.OutboxMessages.IgnoreQueryFilters().AsNoTracking()
            .Where(m => m.TenantId == s.OrgId && m.EventName == "audit.recorded")
            .Select(m => m.PayloadJson)
            .ToListAsync();
        Assert.Contains(payloads, p => p.Contains("collab.conversation-created", StringComparison.Ordinal));
        Assert.Contains(payloads, p => p.Contains("collab.message-posted", StringComparison.Ordinal));
        Assert.DoesNotContain(payloads, p => p.Contains("CONFIDENTIAL_BODY_MARKER_93", StringComparison.Ordinal));
    }
}
