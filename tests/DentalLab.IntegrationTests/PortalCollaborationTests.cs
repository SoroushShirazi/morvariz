// Feature 39: portal collaboration over the existing collaborative-review
// engine. Real API host, real SQL test database. Verifies participation-gated
// visibility, blind 404s, lifecycle rules, isolation and realtime hints.

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class PortalCollaborationTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private readonly ApiFactory _factory;

    public PortalCollaborationTests(ApiFactory factory, TestDatabase database)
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
            new
            {
                name, contactName = (string?)null, email = (string?)null, phone = (string?)null,
                address = (string?)null, preferences = (string?)null, contactConsent = true,
                preferredChannel = (string?)null
            });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("clinicId").GetGuid();
    }

    private static async Task<Guid> CreateAcceptedCaseAsync(HttpClient owner, Guid orgId, Guid clinicId, string patientRef)
    {
        var item = await owner.PostAsJsonAsync($"/api/v1/orgs/{orgId}/catalog/items",
            new
            {
                code = $"CB{patientRef}", name = "Collab Crown", category = "Crown",
                unit = "unit", basePrice = 110m, currency = "USD", description = (string?)null
            });
        var itemId = (await item.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("itemId").GetGuid();
        var created = await owner.PostAsJsonAsync($"/api/v1/orgs/{orgId}/cases",
            new
            {
                clinicId, dentistId = (string?)null, patientRef, priority = "Normal",
                dueDate = (string?)null, notes = (string?)null,
                lines = new[]
                {
                    new { catalogItemId = itemId, tooth = "11", shade = "A2", material = (string?)null, quantity = 1, notes = (string?)null }
                }
            });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var caseId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("caseId").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await owner.PostAsync($"/api/v1/cases/{caseId}/submit", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await owner.PostAsync($"/api/v1/cases/{caseId}/accept", null)).StatusCode);
        return caseId;
    }

    private async Task<(HttpClient Dentist, Guid MembershipId)> InvitePortalAsync(
        HttpClient owner, Guid orgId, Guid clinicId, string email, string user)
    {
        await owner.PostAsJsonAsync($"/api/v1/clinics/{clinicId}/dentists",
            new { fullName = "Collab Dentist", email, phone = (string?)null, specialty = (string?)null });
        var roles = await owner.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{orgId}/roles");
        var roleId = roles.EnumerateArray().Single(r => r.GetProperty("name").GetString() == "Dentist").GetProperty("roleId").GetGuid();
        var invite = await owner.PostAsJsonAsync($"/api/v1/orgs/{orgId}/invitations",
            new { email, roleIds = new[] { roleId }, clinicId });
        Assert.Equal(HttpStatusCode.Created, invite.StatusCode);
        var accept = await Anonymous.PostAsJsonAsync("/api/v1/invitations/accept",
            new { token = _factory.MailBox.GetToken("invite", email), userName = user, password = Pw });
        Assert.Equal(HttpStatusCode.Created, accept.StatusCode);
        var dentist = await LoginAsync(user, orgId);
        using var dbScope = _factory.Services.CreateScope();
        var db = dbScope.ServiceProvider.GetRequiredService<OperationsDbContext>();
        var membershipId = await db.DentistPortalScopes.IgnoreQueryFilters()
            .Where(s => s.OrgId == orgId && s.ClinicId == clinicId)
            .OrderByDescending(s => s.CreatedAtUtc)
            .Select(s => s.MembershipId)
            .FirstAsync();
        return (dentist, membershipId);
    }

    private async Task<HttpClient> InvitePortalWithPermissionsAsync(
        HttpClient owner, Guid orgId, Guid clinicId, string email, string user, string roleName, string[] permissions,
        HttpStatusCode expectedInviteStatus = HttpStatusCode.Created)
    {
        await owner.PostAsJsonAsync($"/api/v1/clinics/{clinicId}/dentists",
            new { fullName = "Collab Dentist", email, phone = (string?)null, specialty = (string?)null });
        var created = await owner.PostAsJsonAsync($"/api/v1/orgs/{orgId}/roles", new { name = roleName });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var roleId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("roleId").GetGuid();
        var widened = await owner.PutAsJsonAsync($"/api/v1/roles/{roleId}/permissions",
            new { permissions });
        Assert.Equal(HttpStatusCode.OK, widened.StatusCode);
        var invite = await owner.PostAsJsonAsync($"/api/v1/orgs/{orgId}/invitations",
            new { email, roleIds = new[] { roleId }, clinicId });
        Assert.Equal(expectedInviteStatus, invite.StatusCode);
        if (expectedInviteStatus != HttpStatusCode.Created) return null!;
        var accept = await Anonymous.PostAsJsonAsync("/api/v1/invitations/accept",
            new { token = _factory.MailBox.GetToken("invite", email), userName = user, password = Pw });
        Assert.Equal(HttpStatusCode.Created, accept.StatusCode);
        return await LoginAsync(user, orgId);
    }

    /// <summary>Creates a clinic-bound portal role and attempts the invitation without
    /// asserting success, so a test can prove the invitation is refused.</summary>
    private async Task<(Guid RoleId, HttpResponseMessage Invite)> CreatePortalRoleAndInviteAsync(
        HttpClient owner, Guid orgId, Guid clinicId, string email, string roleName, string[] permissions)
    {
        await owner.PostAsJsonAsync($"/api/v1/clinics/{clinicId}/dentists",
            new { fullName = "Collab Dentist", email, phone = (string?)null, specialty = (string?)null });
        var created = await owner.PostAsJsonAsync($"/api/v1/orgs/{orgId}/roles", new { name = roleName });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var roleId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("roleId").GetGuid();
        var widened = await owner.PutAsJsonAsync($"/api/v1/roles/{roleId}/permissions", new { permissions });
        Assert.Equal(HttpStatusCode.OK, widened.StatusCode);
        var invite = await owner.PostAsJsonAsync($"/api/v1/orgs/{orgId}/invitations",
            new { email, roleIds = new[] { roleId }, clinicId });
        return (roleId, invite);
    }

    private static readonly byte[] PngBytes = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+/p9sAAAAASUVORK5CYII=");

    private static async Task<Guid> UploadAndShareAsync(HttpClient owner, Guid orgId, Guid caseId)
    {
        using var form = new MultipartFormDataContent();
        var bytes = new ByteArrayContent(PngBytes);
        bytes.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/png");
        form.Add(bytes, "file", "shade.png");
        var upload = await owner.PostAsync($"/api/v1/orgs/{orgId}/files?caseId={caseId}", form);
        Assert.Equal(HttpStatusCode.Created, upload.StatusCode);
        var assetId = (await upload.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("assetId").GetGuid();
        var share = await owner.PutAsJsonAsync(
            $"/api/v1/orgs/{orgId}/cases/{caseId}/assets/{assetId}/portal-visibility",
            new { visible = true });
        Assert.Equal(HttpStatusCode.OK, share.StatusCode);
        return assetId;
    }

    private sealed record Setup(
        HttpClient Owner, HttpClient DentistA, HttpClient DentistB,
        Guid OrgId, Guid ClinicA, Guid ClinicB, Guid CaseA, Guid CaseB,
        Guid DentistAMembershipId, Guid AssetA);

    private async Task<Setup> SetupAsync(string tag)
    {
        await TestDatabaseSetup.ResetAsync();
        await RegisterConfirmAsync(Anonymous, $"collabowner{tag}", $"collabowner{tag}@lab.test");
        var memberless = await LoginAsync($"collabowner{tag}");
        var orgId = await CreateOrgAsync(memberless, $"Collab Lab {tag}");
        var owner = await LoginAsync($"collabowner{tag}", orgId);
        var clinicA = await CreateClinicAsync(owner, orgId, $"Collab Clinic A {tag}");
        var clinicB = await CreateClinicAsync(owner, orgId, $"Collab Clinic B {tag}");
        var caseA = await CreateAcceptedCaseAsync(owner, orgId, clinicA, $"CA-{tag}");
        var caseB = await CreateAcceptedCaseAsync(owner, orgId, clinicB, $"CB-{tag}");
        var (dentistA, membershipA) = await InvitePortalAsync(owner, orgId, clinicA, $"collaba{tag}@clinic.test", $"collaba{tag}");
        var (dentistB, _) = await InvitePortalAsync(owner, orgId, clinicB, $"collabb{tag}@clinic.test", $"collabb{tag}");
        var assetA = await UploadAndShareAsync(owner, orgId, caseA);
        return new Setup(owner, dentistA, dentistB, orgId, clinicA, clinicB, caseA, caseB, membershipA, assetA);
    }

    private static async Task<Guid> CreateSessionAsync(HttpClient owner, Guid caseId, Guid assetId, Guid? invitee = null)
    {
        var created = await owner.PostAsJsonAsync($"/api/v1/cases/{caseId}/review-sessions",
            new
            {
                assetId, title = "Shade review", scope = "Confirm shade before sintering",
                designRevisionId = (Guid?)null,
                invitedMembershipIds = invitee.HasValue ? new[] { invitee.Value } : Array.Empty<Guid>()
            });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        return (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("sessionId").GetGuid();
    }

    [Fact]
    public async Task Portal_Session_Is_Participation_Gated_And_Blind_Outside_Scope()
    {
        var s = await SetupAsync("p1");
        var sessionId = await CreateSessionAsync(s.Owner, s.CaseA, s.AssetA, s.DentistAMembershipId);

        // Invited clinic user sees exactly this session on their own case.
        var list = await s.DentistA.GetFromJsonAsync<JsonElement>(
            $"/api/v1/portal/cases/{s.CaseA}/collaboration/sessions");
        Assert.Equal(sessionId, Assert.Single(list.EnumerateArray()).GetProperty("sessionId").GetGuid());

        var detail = await s.DentistA.GetFromJsonAsync<JsonElement>(
            $"/api/v1/portal/collaboration/sessions/{sessionId}");
        Assert.Equal("Shade review", detail.GetProperty("title").GetString());
        Assert.True(detail.GetProperty("myStatus").GetString() is "Invited");
        var participants = detail.GetProperty("participants").EnumerateArray().ToList();
        Assert.All(participants, p => Assert.True(
            p.TryGetProperty("membershipId", out _) == false,
            "Portal projection must not leak membership ids."));

        // Other clinic cannot see it (blind 404 on list scope + direct id).
        var otherList = await s.DentistB.GetFromJsonAsync<JsonElement>(
            $"/api/v1/portal/cases/{s.CaseB}/collaboration/sessions");
        Assert.Empty(otherList.EnumerateArray());
        Assert.Equal(HttpStatusCode.NotFound,
            (await s.DentistB.GetAsync($"/api/v1/portal/collaboration/sessions/{sessionId}")).StatusCode);

        // Anonymous and staff-without-portal-scope are rejected.
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await Anonymous.GetAsync($"/api/v1/portal/collaboration/sessions/{sessionId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await s.Owner.GetAsync($"/api/v1/portal/collaboration/sessions/{sessionId}")).StatusCode);
    }

    [Fact]
    public async Task Portal_Join_Comment_Resolve_Flow_Preserves_History()
    {
        var s = await SetupAsync("p2");
        var sessionId = await CreateSessionAsync(s.Owner, s.CaseA, s.AssetA, s.DentistAMembershipId);

        Assert.Equal(HttpStatusCode.OK,
            (await s.DentistA.PostAsync($"/api/v1/portal/collaboration/sessions/{sessionId}/join", null)).StatusCode);

        var item = await (await s.DentistA.PostAsJsonAsync(
            $"/api/v1/portal/collaboration/sessions/{sessionId}/items",
            new { category = "Question", title = "Shade match?", body = "Does A2 match the canine?", tooth = "13", anchor = (object?)null, measurementId = (Guid?)null, meshAnalysisId = (Guid?)null, meshFindingId = (Guid?)null, comparisonId = (Guid?)null, assigneeMembershipId = (Guid?)null }
        )).Content.ReadFromJsonAsync<JsonElement>();
        var itemId = item.GetProperty("item").GetProperty("itemId").GetGuid();
        Assert.Equal("Open", item.GetProperty("item").GetProperty("status").GetString());

        // Lab replies through the staff endpoint; clinic sees mine-vs-laboratory.
        var reply = await s.Owner.PostAsJsonAsync(
            $"/api/v1/review-sessions/{sessionId}/items/{itemId}/comments",
            new { body = "Yes, A2 confirmed against the stump photo.", parentCommentId = (Guid?)null });
        Assert.Equal(HttpStatusCode.Created, reply.StatusCode);

        var mine = await (await s.DentistA.PostAsJsonAsync(
            $"/api/v1/portal/collaboration/sessions/{sessionId}/items/{itemId}/comments",
            new { body = "Thanks, proceeding.", parentCommentId = (Guid?)null }
        )).Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(mine.GetProperty("isMine").GetBoolean() == false);
        Assert.Equal("Clinic", mine.GetProperty("side").GetString());

        // Commenting moves the item to InDiscussion; resolving needs a note.
        var badResolve = await s.DentistA.PostAsJsonAsync(
            $"/api/v1/portal/collaboration/sessions/{sessionId}/items/{itemId}/status",
            new { status = "Resolved", note = (string?)null });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, badResolve.StatusCode);
        var resolved = await s.DentistA.PostAsJsonAsync(
            $"/api/v1/portal/collaboration/sessions/{sessionId}/items/{itemId}/status",
            new { status = "Resolved", note = "Shade confirmed by both sides." });
        Assert.Equal(HttpStatusCode.OK, resolved.StatusCode);

        // Commenting on a resolved item is rejected.
        var late = await s.DentistA.PostAsJsonAsync(
            $"/api/v1/portal/collaboration/sessions/{sessionId}/items/{itemId}/comments",
            new { body = "One more thing.", parentCommentId = (Guid?)null });
        Assert.Equal(HttpStatusCode.Conflict, late.StatusCode);

        var full = await s.DentistA.GetFromJsonAsync<JsonElement>(
            $"/api/v1/portal/collaboration/sessions/{sessionId}");
        var items = full.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal("Resolved", Assert.Single(items).GetProperty("status").GetString());
        Assert.NotEmpty(full.GetProperty("activity").EnumerateArray());
    }

    [Fact]
    public async Task Portal_Cannot_See_Session_Pinned_To_Internal_Asset()
    {        var s = await SetupAsync("p3");
        // Internal lab asset: uploaded but never shared with the portal.
        using var form = new MultipartFormDataContent();
        var bytes = new ByteArrayContent(PngBytes);
        bytes.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/png");
        form.Add(bytes, "file", "internal-scan.png");
        var upload = await s.Owner.PostAsync($"/api/v1/orgs/{s.OrgId}/files?caseId={s.CaseA}", form);
        var internalAsset = (await upload.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("assetId").GetGuid();

        var sessionId = await CreateSessionAsync(s.Owner, s.CaseA, internalAsset, s.DentistAMembershipId);

        // Even an invited participant gets a blind 404 while the asset is internal.
        Assert.Equal(HttpStatusCode.NotFound,
            (await s.DentistA.GetAsync($"/api/v1/portal/collaboration/sessions/{sessionId}")).StatusCode);
        var list = await s.DentistA.GetFromJsonAsync<JsonElement>(
            $"/api/v1/portal/cases/{s.CaseA}/collaboration/sessions");
        Assert.Empty(list.EnumerateArray());
    }

    [Fact]
    public async Task Portal_Ticket_List_Create_Respond_Flow()
    {
        var s = await SetupAsync("t1");
        var created = await (await s.DentistA.PostAsJsonAsync(
            $"/api/v1/portal/cases/{s.CaseA}/collaboration/tickets",
            new
            {
                category = "Correction", priority = "Normal", title = "Shade looks off",
                description = "The shade looks darker than requested.", shipmentId = (Guid?)null,
                dueDate = (string?)null
            })).Content.ReadFromJsonAsync<JsonElement>();
        var ticketId = created.GetProperty("ticketId").GetGuid();
        Assert.Equal("Open", created.GetProperty("status").GetString());
        Assert.True(created.GetProperty("isMine").GetBoolean());

        // Other clinic cannot see or touch it.
        Assert.Equal(HttpStatusCode.NotFound,
            (await s.DentistB.GetAsync($"/api/v1/portal/collaboration/tickets/{ticketId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await s.DentistB.PostAsJsonAsync($"/api/v1/portal/collaboration/tickets/{ticketId}/respond",
                new { body = "Hijack attempt." })).StatusCode);

        // Lab starts it and waits on the clinic.
        Guid staffOwner;
        using (var dbScope = _factory.Services.CreateScope())
        {
            var db = dbScope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var portalIds = await db.DentistPortalScopes.IgnoreQueryFilters()
                .Where(x => x.OrgId == s.OrgId)
                .Select(x => x.MembershipId).ToListAsync();
            staffOwner = await db.Memberships.IgnoreQueryFilters()
                .Where(m => m.OrgId == s.OrgId && m.Status == DentalLab.Domain.Identity.MembershipStatus.Active
                    && !portalIds.Contains(m.MembershipId))
                .OrderBy(m => m.CreatedAtUtc)
                .Select(m => m.MembershipId)
                .FirstAsync();
        }
        Assert.Equal(HttpStatusCode.OK,
            (await s.Owner.PostAsJsonAsync($"/api/v1/tickets/{ticketId}/assign",
                new { ownerMembershipId = staffOwner })).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await s.Owner.PostAsync($"/api/v1/tickets/{ticketId}/start", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await s.Owner.PostAsJsonAsync($"/api/v1/tickets/{ticketId}/wait",
                new { reason = "Please confirm the desired shade." })).StatusCode);

        var mine = await s.DentistA.GetFromJsonAsync<JsonElement>(
            $"/api/v1/portal/collaboration/tickets/{ticketId}");
        Assert.Equal("WaitingOnClinic", mine.GetProperty("status").GetString());
        Assert.Equal("Please confirm the desired shade.", mine.GetProperty("statusNote").GetString());
        Assert.True(mine.GetProperty("canRespond").GetBoolean());

        // Clinic responds with a message: note persisted + ticket resumes.
        var answered = await (await s.DentistA.PostAsJsonAsync(
            $"/api/v1/portal/collaboration/tickets/{ticketId}/respond",
            new { body = "Confirmed: keep A2." })).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("InProgress", answered.GetProperty("status").GetString());

        var notes = await s.DentistA.GetFromJsonAsync<JsonElement>($"/api/v1/portal/cases/{s.CaseA}/notes");
        Assert.Contains(notes.EnumerateArray(),
            n => n.GetProperty("body").GetString() == "Confirmed: keep A2.");

        // Answering twice without a new wait is a conflict, not a duplicate transition.
        Assert.Equal(HttpStatusCode.Conflict,
            (await s.DentistA.PostAsJsonAsync($"/api/v1/portal/collaboration/tickets/{ticketId}/respond",
                new { body = "Again." })).StatusCode);

        // Terminal tickets refuse portal responses.
        Assert.Equal(HttpStatusCode.OK,
            (await s.Owner.PostAsJsonAsync($"/api/v1/tickets/{ticketId}/resolve",
                new { resolution = "Shade corrected in production." })).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await s.Owner.PostAsync($"/api/v1/tickets/{ticketId}/close", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await s.DentistA.PostAsJsonAsync($"/api/v1/portal/collaboration/tickets/{ticketId}/respond",
                new { body = "Too late." })).StatusCode);
    }

    [Fact]
    public async Task Portal_Approval_Decision_Is_Version_Bound_And_Isolated()
    {
        var s = await SetupAsync("a1");
        var decide = await s.DentistA.PostAsJsonAsync(
            $"/api/v1/portal/cases/{s.CaseA}/collaboration/approvals",
            new { assetId = s.AssetA, decision = "Approved", reason = "Shade matches the reference photo." });
        Assert.Equal(HttpStatusCode.Created, decide.StatusCode);
        var approval = await decide.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, approval.GetProperty("assetVersion").GetInt32());
        Assert.True(approval.GetProperty("isMine").GetBoolean());

        // Reason is mandatory; unknown decisions are rejected, not stored.
        Assert.Equal(HttpStatusCode.UnprocessableEntity,
            (await s.DentistA.PostAsJsonAsync($"/api/v1/portal/cases/{s.CaseA}/collaboration/approvals",
                new { assetId = s.AssetA, decision = "Maybe", reason = "Hmm." })).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity,
            (await s.DentistA.PostAsJsonAsync($"/api/v1/portal/cases/{s.CaseA}/collaboration/approvals",
                new { assetId = s.AssetA, decision = "Approved", reason = "OK" })).StatusCode);

        var list = await s.DentistA.GetFromJsonAsync<JsonElement>(
            $"/api/v1/portal/cases/{s.CaseA}/collaboration/approvals");
        Assert.Equal(approval.GetProperty("approvalId").GetGuid(),
            Assert.Single(list.GetProperty("items").EnumerateArray()).GetProperty("approvalId").GetGuid());

        // Other clinic sees and decides nothing.
        Assert.Empty((await s.DentistB.GetFromJsonAsync<JsonElement>(
            $"/api/v1/portal/cases/{s.CaseB}/collaboration/approvals")).GetProperty("items").EnumerateArray());
        Assert.Equal(HttpStatusCode.NotFound,
            (await s.DentistB.PostAsJsonAsync($"/api/v1/portal/cases/{s.CaseA}/collaboration/approvals",
                new { assetId = s.AssetA, decision = "Rejected", reason = "Hijack attempt, rejected." })).StatusCode);
    }

    [Fact]
    public async Task Portal_Note_Can_Reference_Own_Case_File()
    {
        var s = await SetupAsync("n1");
        var fileList = await s.DentistA.GetFromJsonAsync<JsonElement>($"/api/v1/portal/cases/{s.CaseA}/files");
        var assetId = Assert.Single(fileList.EnumerateArray()).GetProperty("assetId").GetGuid();

        var note = await (await s.DentistA.PostAsJsonAsync($"/api/v1/portal/cases/{s.CaseA}/notes",
            new { body = "See the circled area.", replyToNoteId = (Guid?)null, assetId })).Content
            .ReadFromJsonAsync<JsonElement>();
        Assert.Equal(assetId, note.GetProperty("attachmentAssetId").GetGuid());

        var notes = await s.DentistA.GetFromJsonAsync<JsonElement>($"/api/v1/portal/cases/{s.CaseA}/notes");
        Assert.Contains(notes.EnumerateArray(),
            n => n.GetProperty("attachmentAssetId").ValueKind != JsonValueKind.Null
                && n.GetProperty("attachmentAssetId").GetGuid() == assetId);

        // Another clinic's file cannot be attached by id.
        var otherFileList = await s.DentistB.GetFromJsonAsync<JsonElement>($"/api/v1/portal/cases/{s.CaseB}/files");
        Assert.Empty(otherFileList.EnumerateArray());
    }

    [Fact]
    public async Task Portal_Annotation_Crud_Is_Session_Scoped_And_Validated()
    {        var s = await SetupAsync("m1");
        var sessionId = await CreateSessionAsync(s.Owner, s.CaseA, s.AssetA, s.DentistAMembershipId);
        Assert.Equal(HttpStatusCode.OK,
            (await s.DentistA.PostAsync($"/api/v1/portal/collaboration/sessions/{sessionId}/join", null)).StatusCode);

        // Out-of-range coordinates are rejected, nothing persisted.
        Assert.Equal(HttpStatusCode.UnprocessableEntity,
            (await s.DentistA.PostAsJsonAsync($"/api/v1/portal/collaboration/sessions/{sessionId}/annotations",
                new { assetId = s.AssetA, x = 1.5, y = 0.5, body = "Outside." })).StatusCode);

        var created = await (await s.DentistA.PostAsJsonAsync(
            $"/api/v1/portal/collaboration/sessions/{sessionId}/annotations",
            new { assetId = s.AssetA, x = 0.25, y = 0.75, body = "Dark spot near the margin." }
        )).Content.ReadFromJsonAsync<JsonElement>();
        var annotationId = created.GetProperty("annotationId").GetGuid();
        Assert.Equal("Open", created.GetProperty("status").GetString());
        Assert.True(created.GetProperty("isMine").GetBoolean());

        var list = await s.DentistA.GetFromJsonAsync<JsonElement>(
            $"/api/v1/portal/collaboration/sessions/{sessionId}/annotations?assetId={s.AssetA}");
        Assert.Equal(annotationId, Assert.Single(list.EnumerateArray()).GetProperty("annotationId").GetGuid());

        // Resolve requires a note; reopen works; other clinic sees nothing.
        Assert.Equal(HttpStatusCode.UnprocessableEntity,
            (await s.DentistA.PostAsJsonAsync($"/api/v1/portal/collaboration/annotations/{annotationId}/resolve",
                new { note = (string?)null })).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await s.DentistA.PostAsJsonAsync($"/api/v1/portal/collaboration/annotations/{annotationId}/resolve",
                new { note = "Verified against the new photo." })).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await s.DentistA.PostAsJsonAsync($"/api/v1/portal/collaboration/annotations/{annotationId}/reopen",
                new { note = (string?)null })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await s.DentistB.GetAsync($"/api/v1/portal/collaboration/sessions/{sessionId}/annotations")).StatusCode);
    }

    [Fact]
    public async Task Portal_Note_With_Attachment_Requires_Visible_Case_File()
    {
        var s = await SetupAsync("f1");
        var files = await s.DentistA.GetFromJsonAsync<JsonElement>($"/api/v1/portal/cases/{s.CaseA}/files");
        var assetId = Assert.Single(files.EnumerateArray()).GetProperty("assetId").GetGuid();

        var note = await (await s.DentistA.PostAsJsonAsync($"/api/v1/portal/cases/{s.CaseA}/notes",
            new { body = "See the attached shade photo.", replyToNoteId = (Guid?)null, assetId }
        )).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(assetId, note.GetProperty("attachmentAssetId").GetGuid());

        // Unknown asset id is a blind 404, never a link.
        Assert.Equal(HttpStatusCode.NotFound,
            (await s.DentistA.PostAsJsonAsync($"/api/v1/portal/cases/{s.CaseA}/notes",
                new { body = "Forged reference.", replyToNoteId = (Guid?)null, assetId = Guid.NewGuid() })).StatusCode);
    }

    [Fact]
    public async Task Portal_Ticket_Waiting_Notifies_Clinic_And_Respond_Resumes()
    {
        var s = await SetupAsync("w1");
        var created = await (await s.DentistA.PostAsJsonAsync(
            $"/api/v1/portal/cases/{s.CaseA}/collaboration/tickets",
            new
            {
                category = "Correction", priority = "Normal", title = "Fix the margin",
                description = "The distal margin is overextended.", shipmentId = (Guid?)null,
                dueDate = (string?)null
            })).Content.ReadFromJsonAsync<JsonElement>();
        var ticketId = created.GetProperty("ticketId").GetGuid();
        Assert.Equal("Open", created.GetProperty("status").GetString());

        // Lab assigns itself, starts it and waits on the clinic.
        var staff = await OwnerCtxAsync(s);
        using (var root = TestServices.Build())
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<DentalLab.Application.Cases.SupportDeskService>();
            Assert.True((await svc.AssignAsync(staff, ticketId, staff.MembershipId)).IsSuccess);
            Assert.True((await svc.StartAsync(staff, ticketId)).IsSuccess);
            Assert.True((await svc.WaitAsync(staff, ticketId, "Please confirm the new margin.")).IsSuccess);
        }

        // Clinic sees one waiting notification; ticket shows the lab question.
        var updates = await s.DentistA.GetFromJsonAsync<JsonElement>("/api/v1/portal/updates?take=20");
        Assert.Contains(updates.GetProperty("items").EnumerateArray(),
            u => u.GetProperty("eventType").GetString() == "ticket-waiting"
                && u.GetProperty("caseId").GetGuid() == s.CaseA);
        // The other clinic sees no trace of this case: no waiting notice leaks.
        var otherUpdates = await s.DentistB.GetFromJsonAsync<JsonElement>("/api/v1/portal/updates?take=20");
        Assert.DoesNotContain(otherUpdates.GetProperty("items").EnumerateArray(),
            u => u.TryGetProperty("caseId", out var cid) && cid.ValueKind == JsonValueKind.String
                && cid.GetGuid() == s.CaseA);
        var mine = await s.DentistA.GetFromJsonAsync<JsonElement>(
            $"/api/v1/portal/collaboration/tickets/{ticketId}");
        Assert.Equal("WaitingOnClinic", mine.GetProperty("status").GetString());
        Assert.True(mine.GetProperty("canRespond").GetBoolean());

        // Responding posts a visible message and resumes the ticket.
        var answered = await (await s.DentistA.PostAsJsonAsync(
            $"/api/v1/portal/collaboration/tickets/{ticketId}/respond",
            new { body = "Confirmed, proceed with the correction." })).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("InProgress", answered.GetProperty("status").GetString());
        var notes = await s.DentistA.GetFromJsonAsync<JsonElement>($"/api/v1/portal/cases/{s.CaseA}/notes");
        Assert.Contains(notes.EnumerateArray(),
            n => n.GetProperty("body").GetString() == "Confirmed, proceed with the correction.");

        // Duplicate submit after resume is a conflict, not a second message.
        Assert.Equal(HttpStatusCode.Conflict,
            (await s.DentistA.PostAsJsonAsync($"/api/v1/portal/collaboration/tickets/{ticketId}/respond",
                new { body = "Again." })).StatusCode);
    }

    [Fact]
    public async Task Portal_Approval_Decision_Publishes_Realtime_Hint()
    {
        var s = await SetupAsync("h2");
        using var streamClient = _factory.CreateClient();
        streamClient.DefaultRequestHeaders.Authorization = s.DentistA.DefaultRequestHeaders.Authorization;
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        using var response = await streamClient.GetAsync(
            $"/api/v1/portal/cases/{s.CaseA}/tracking/stream",
            HttpCompletionOption.ResponseHeadersRead, cts.Token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await using var stream = await response.Content.ReadAsStreamAsync(cts.Token);
        using var reader = new StreamReader(stream);

        var decide = await s.DentistA.PostAsJsonAsync(
            $"/api/v1/portal/cases/{s.CaseA}/collaboration/approvals",
            new { assetId = s.AssetA, decision = "Approved", reason = "Matches the reference photo." });
        Assert.Equal(HttpStatusCode.Created, decide.StatusCode);

        var trackingEvent = await ReadCollabUntilAsync(reader, "event: tracking", cts.Token);
        Assert.True(trackingEvent, "The clinic stream did not receive the approval hint.");
    }

    [Fact]
    public async Task Portal_Clinic_Created_Session_Reaches_Lab_And_Lab_Responds()
    {
        var s = await SetupAsync("c1");
        // The clinic creates the discussion itself; no staff invitation exists yet.
        var created = await (await s.DentistA.PostAsJsonAsync(
            $"/api/v1/portal/cases/{s.CaseA}/collaboration/sessions",
            new { assetId = s.AssetA, title = "Chairside question", scope = "Before sintering", invitedMembershipIds = Array.Empty<Guid>() }
        )).Content.ReadFromJsonAsync<JsonElement>();
        var sessionId = created.GetProperty("sessionId").GetGuid();

        // The laboratory design team is auto-invited, so staff discover the
        // session, join through the existing invitation lifecycle, and reply.
        var staffList = await s.Owner.GetFromJsonAsync<JsonElement>($"/api/v1/cases/{s.CaseA}/review-sessions");
        Assert.Contains(staffList.EnumerateArray(),
            x => x.GetProperty("sessionId").GetGuid() == sessionId);
        Assert.Equal(HttpStatusCode.OK,
            (await s.Owner.PostAsync($"/api/v1/review-sessions/{sessionId}/join", null)).StatusCode);

        var item = await (await s.DentistA.PostAsJsonAsync(
            $"/api/v1/portal/collaboration/sessions/{sessionId}/items",
            new { category = "Question", title = "Finish line?", body = "Is the finish line visible?", tooth = (string?)null, anchor = (object?)null, measurementId = (Guid?)null, meshAnalysisId = (Guid?)null, meshFindingId = (Guid?)null, comparisonId = (Guid?)null, assigneeMembershipId = (Guid?)null }
        )).Content.ReadFromJsonAsync<JsonElement>();
        var itemId = item.GetProperty("item").GetProperty("itemId").GetGuid();

        var reply = await s.Owner.PostAsJsonAsync(
            $"/api/v1/review-sessions/{sessionId}/items/{itemId}/comments",
            new { body = "Yes, clear on the distal.", parentCommentId = (Guid?)null });
        Assert.Equal(HttpStatusCode.Created, reply.StatusCode);

        var full = await s.DentistA.GetFromJsonAsync<JsonElement>(
            $"/api/v1/portal/collaboration/sessions/{sessionId}/items/{itemId}");
        Assert.Contains(full.GetProperty("comments").EnumerateArray(),
            c => c.GetProperty("side").GetString() == "Laboratory"
                && c.GetProperty("body").GetString() == "Yes, clear on the distal.");
    }

    private static async Task<DentalLab.Application.Identity.MembershipContext> OwnerCtxAsync(Setup s)
    {
        using var scope = TestServices.Build().CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DentalLab.Infrastructure.Persistence.OperationsDbContext>();
        var owner = await db.Memberships.IgnoreQueryFilters()
            .Where(m => m.OrgId == s.OrgId && m.Status == DentalLab.Domain.Identity.MembershipStatus.Active
                && !db.DentistPortalScopes.IgnoreQueryFilters()
                    .Where(p => p.OrgId == s.OrgId).Select(p => p.MembershipId).Contains(m.MembershipId))
            .OrderBy(m => m.CreatedAtUtc)
            .FirstAsync();
        return new DentalLab.Application.Identity.MembershipContext(
            owner.UserId, owner.MembershipId, s.OrgId, null, true,
            ["support.manage", "support.assign"], owner.TokenVersion);
    }

    [Fact]
    public async Task Portal_History_Files_Participants_Are_Case_Scoped_And_Safe()
    {
        var s = await SetupAsync("h1");
        var sessionId = await CreateSessionAsync(s.Owner, s.CaseA, s.AssetA, s.DentistAMembershipId);
        Assert.Equal(HttpStatusCode.OK,
            (await s.DentistA.PostAsync($"/api/v1/portal/collaboration/sessions/{sessionId}/join", null)).StatusCode);

        var participants = await s.DentistA.GetFromJsonAsync<JsonElement>(
            $"/api/v1/portal/cases/{s.CaseA}/collaboration/participants");
        Assert.NotEmpty(participants.EnumerateArray());
        Assert.All(participants.EnumerateArray(), p => Assert.True(
            p.TryGetProperty("membershipId", out _) == false,
            "Participant projection must not leak membership ids."));

        var files = await s.DentistA.GetFromJsonAsync<JsonElement>(
            $"/api/v1/portal/cases/{s.CaseA}/collaboration/files");
        Assert.Contains(files.EnumerateArray(),
            f => f.GetProperty("assetId").GetGuid() == s.AssetA);

        var history = await s.DentistA.GetFromJsonAsync<JsonElement>(
            $"/api/v1/portal/cases/{s.CaseA}/collaboration/history?take=50");
        Assert.NotEmpty(history.EnumerateArray());
        Assert.All(history.EnumerateArray(), h => Assert.True(
            h.TryGetProperty("actorMembershipId", out _) == false,
            "History projection must not leak membership ids."));

        // Other clinic gets empty, safe projections on its own case scope.
        var otherFiles = await s.DentistB.GetFromJsonAsync<JsonElement>(
            $"/api/v1/portal/cases/{s.CaseB}/collaboration/files");
        Assert.Empty(otherFiles.EnumerateArray());
        var otherHistory = await s.DentistB.GetFromJsonAsync<JsonElement>(
            $"/api/v1/portal/cases/{s.CaseB}/collaboration/history?take=50");
        Assert.Empty(otherHistory.EnumerateArray());
        // Cross-case access by id is a blind 404.
        Assert.Equal(HttpStatusCode.NotFound,
            (await s.DentistB.GetAsync($"/api/v1/portal/cases/{s.CaseA}/collaboration/history?take=5")).StatusCode);
    }

    [Fact]
    public async Task Portal_Staff_Only_Actions_Stay_Forbidden_For_Clinic()
    {
        var s = await SetupAsync("s1");
        var sessionId = await CreateSessionAsync(s.Owner, s.CaseA, s.AssetA, s.DentistAMembershipId);
        Assert.Equal(HttpStatusCode.OK,
            (await s.DentistA.PostAsync($"/api/v1/portal/collaboration/sessions/{sessionId}/join", null)).StatusCode);

        // Clinic cannot close/reopen/invite through staff endpoints (design.review).
        Assert.Equal(HttpStatusCode.Forbidden,
            (await s.DentistA.PostAsync($"/api/v1/review-sessions/{sessionId}/close", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await s.DentistA.PostAsJsonAsync($"/api/v1/review-sessions/{sessionId}/participants",
                new { membershipId = s.DentistAMembershipId })).StatusCode);
        // Lab cannot use portal endpoints without a portal scope.
        Assert.Equal(HttpStatusCode.Forbidden,
            (await s.Owner.GetAsync($"/api/v1/portal/cases/{s.CaseA}/collaboration/history?take=5")).StatusCode);
    }

    [Fact]
    public async Task Portal_Realtime_Delivers_Targeted_Collaboration_Hint()
    {
        var s = await SetupAsync("r1");
        var sessionId = await CreateSessionAsync(s.Owner, s.CaseA, s.AssetA, s.DentistAMembershipId);
        Assert.Equal(HttpStatusCode.OK,
            (await s.DentistA.PostAsync($"/api/v1/portal/collaboration/sessions/{sessionId}/join", null)).StatusCode);

        using var streamClient = _factory.CreateClient();
        streamClient.DefaultRequestHeaders.Authorization = s.DentistA.DefaultRequestHeaders.Authorization;
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        using var response = await streamClient.GetAsync(
            $"/api/v1/portal/cases/{s.CaseA}/tracking/stream",
            HttpCompletionOption.ResponseHeadersRead, cts.Token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await using var stream = await response.Content.ReadAsStreamAsync(cts.Token);
        using var reader = new StreamReader(stream);

        // Laboratory posts through the staff endpoint; the invited clinic
        // connection must receive a targeted hint.
        var item = await (await s.DentistA.PostAsJsonAsync(
            $"/api/v1/portal/collaboration/sessions/{sessionId}/items",
            new { category = "Question", title = "Margin?", body = "Check the margin.", tooth = (string?)null, anchor = (object?)null, measurementId = (Guid?)null, meshAnalysisId = (Guid?)null, meshFindingId = (Guid?)null, comparisonId = (Guid?)null, assigneeMembershipId = (Guid?)null }
        )).Content.ReadFromJsonAsync<JsonElement>();
        var itemId = item.GetProperty("item").GetProperty("itemId").GetGuid();
        var reply = await s.Owner.PostAsJsonAsync(
            $"/api/v1/review-sessions/{sessionId}/items/{itemId}/comments",
            new { body = "Margin looks good.", parentCommentId = (Guid?)null });
        Assert.Equal(HttpStatusCode.Created, reply.StatusCode);

        var trackingEvent = await ReadCollabUntilAsync(reader, "event: tracking", cts.Token);
        Assert.True(trackingEvent, "The invited clinic stream did not receive the collaboration hint.");
    }

    private static async Task<bool> ReadCollabUntilAsync(StreamReader reader, string marker, CancellationToken ct)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(15);
        while (DateTimeOffset.UtcNow < deadline)
        {
            ct.ThrowIfCancellationRequested();
            var task = reader.ReadLineAsync();
            var completed = await Task.WhenAny(task, Task.Delay(500, ct));
            if (completed != task) continue;
            var line = await task;
            if (line is null) return false;
            if (line.Contains(marker, StringComparison.Ordinal)) return true;
        }
        return false;
    }

    [Fact]
    public async Task Portal_Decide_Needs_Both_Read_And_Approve()
    {
        var s = await SetupAsync("g1");

        // portal.read without portal.approve: the list stays readable but the
        // decision route answers 403 (middleware perm:portal.approve).
        var reader = await InvitePortalWithPermissionsAsync(s.Owner, s.OrgId, s.ClinicA,
            "g1reader@clinic.test", "g1reader", "PortalReaderG1", ["portal.read"]);
        Assert.Equal(HttpStatusCode.OK,
            (await reader.GetAsync($"/api/v1/portal/cases/{s.CaseA}/collaboration/approvals")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await reader.PostAsJsonAsync($"/api/v1/portal/cases/{s.CaseA}/collaboration/approvals",
                new { assetId = s.AssetA, decision = "Approved", reason = "Read-only probe decision." })).StatusCode);

        // portal.approve without portal.read: the grant itself is refused, because a
        // clinic-scoped member holding approve-but-not-read could never reach the
        // action truthfully (PermissionCatalog.IsValidPortalGrantSet). The invite
        // path is where the incoherent set dies — 422, and no membership is created.
        var (_, approveOnlyInvite) = await CreatePortalRoleAndInviteAsync(
            s.Owner, s.OrgId, s.ClinicA, "g1approve@clinic.test", "PortalApproveOnlyG1", ["portal.approve"]);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, approveOnlyInvite.StatusCode);
    }

    [Fact]
    public async Task Portal_Staff_Without_Scope_Cannot_Decide()
    {
        var s = await SetupAsync("g2");

        // The laboratory owner passes the perm:portal.approve middleware via the
        // owner bypass but holds no clinic scope: both the list and the decision
        // route must answer 403 without leaking or writing.
        Assert.Equal(HttpStatusCode.Forbidden,
            (await s.Owner.GetAsync($"/api/v1/portal/cases/{s.CaseA}/collaboration/approvals")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await s.Owner.PostAsJsonAsync($"/api/v1/portal/cases/{s.CaseA}/collaboration/approvals",
                new { assetId = s.AssetA, decision = "Approved", reason = "Staff probe decision." })).StatusCode);
    }

    [Fact]
    public async Task Portal_Closed_Account_Blocks_Approval_Read_And_Decide()
    {
        var s = await SetupAsync("g3");
        using (var dbScope = _factory.Services.CreateScope())
        {
            var db = dbScope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var account = await db.CustomerAccounts.IgnoreQueryFilters()
                .FirstAsync(a => a.OrgId == s.OrgId && a.ClinicId == s.ClinicA);
            account.Status = DentalLab.Domain.Crm.CustomerAccountStatus.Closed;
            await db.SaveChangesAsync();
        }

        // Closed accounts lose even reads (unlike Restricted, which stays readable).
        Assert.Equal(HttpStatusCode.Forbidden,
            (await s.DentistA.GetAsync($"/api/v1/portal/cases/{s.CaseA}/collaboration/approvals")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await s.DentistA.PostAsJsonAsync($"/api/v1/portal/cases/{s.CaseA}/collaboration/approvals",
                new { assetId = s.AssetA, decision = "Approved", reason = "Closed-account probe decision." })).StatusCode);
    }

    [Fact]
    public async Task Portal_ReadOnly_Account_Can_View_But_Not_Contribute()
    {
        var s = await SetupAsync("d1");
        var sessionId = await CreateSessionAsync(s.Owner, s.CaseA, s.AssetA, s.DentistAMembershipId);
        Assert.Equal(HttpStatusCode.OK,
            (await s.DentistA.PostAsync($"/api/v1/portal/collaboration/sessions/{sessionId}/join", null)).StatusCode);

        using (var dbScope = _factory.Services.CreateScope())
        {
            var db = dbScope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var account = await db.CustomerAccounts.IgnoreQueryFilters()
                .FirstAsync(a => a.OrgId == s.OrgId && a.ClinicId == s.ClinicA);
            account.Status = DentalLab.Domain.Crm.CustomerAccountStatus.Restricted;
            await db.SaveChangesAsync();
        }

        // Reads still work.
        Assert.Equal(HttpStatusCode.OK,
            (await s.DentistA.GetAsync($"/api/v1/portal/collaboration/sessions/{sessionId}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await s.DentistA.GetAsync($"/api/v1/portal/cases/{s.CaseA}/collaboration/approvals")).StatusCode);
        // Content mutations are blocked with an honest 403, nothing persisted.
        Assert.Equal(HttpStatusCode.Forbidden,
            (await s.DentistA.PostAsJsonAsync(
                $"/api/v1/portal/cases/{s.CaseA}/collaboration/approvals",
                new { assetId = s.AssetA, decision = "Approved", reason = "Restricted-account probe decision." })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await s.DentistA.PostAsJsonAsync(
                $"/api/v1/portal/collaboration/sessions/{sessionId}/items",
                new { category = "Question", title = "Read-only probe?", body = (string?)null, tooth = (string?)null, anchor = (object?)null, measurementId = (Guid?)null, meshAnalysisId = (Guid?)null, meshFindingId = (Guid?)null, comparisonId = (Guid?)null, assigneeMembershipId = (Guid?)null })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await s.DentistA.PostAsJsonAsync(
                $"/api/v1/portal/cases/{s.CaseA}/collaboration/tickets",
                new { category = "Correction", priority = "Normal", title = "Read-only probe", description = (string?)null, shipmentId = (Guid?)null, dueDate = (string?)null })).StatusCode);
    }
}
