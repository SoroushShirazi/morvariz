// Task comments: append-only discussion per task. Real WAF host, Test DB only.

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class TaskCommentTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private readonly ApiFactory _factory;

    public TaskCommentTests(ApiFactory factory, TestDatabase database)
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

    private async Task<(Guid CaseId, Guid TaskId)> AcceptedCaseWithTaskAsync(HttpClient authed, Guid orgId, string suffix)
    {
        var clinic = await authed.PostAsJsonAsync($"/api/v1/orgs/{orgId}/clinics",
            new { name = $"Comment Clinic {suffix}", contactName = (string?)null, email = (string?)null, phone = (string?)null, address = (string?)null, preferences = (string?)null, contactConsent = true, preferredChannel = (string?)null });
        var clinicId = (await clinic.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("clinicId").GetGuid();
        var item = await authed.PostAsJsonAsync($"/api/v1/orgs/{orgId}/catalog/items",
            new { code = $"CM{suffix}", name = "Comment Crown", category = "Crown", unit = "unit", basePrice = 50m, currency = "USD", description = (string?)null });
        var itemId = (await item.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("itemId").GetGuid();
        var created = await authed.PostAsJsonAsync($"/api/v1/orgs/{orgId}/cases",
            new { clinicId, dentistId = (string?)null, patientRef = $"CMT-{suffix}", priority = "Normal", dueDate = (string?)null, notes = (string?)null, lines = new[] { new { catalogItemId = itemId, tooth = "11", shade = "A2", material = (string?)null, quantity = 1, notes = (string?)null } } });
        var caseId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("caseId").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await authed.PostAsync($"/api/v1/cases/{caseId}/submit", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await authed.PostAsync($"/api/v1/cases/{caseId}/accept", null)).StatusCode);
        var task = await authed.PostAsJsonAsync($"/api/v1/cases/{caseId}/tasks",
            new { title = $"Discussed job {suffix}", notes = (string?)null, assignedMembershipId = (Guid?)null, dueDate = (string?)null, requiredSkillId = (Guid?)null, priority = (string?)null });
        Assert.Equal(HttpStatusCode.Created, task.StatusCode);
        var taskId = (await task.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("taskId").GetGuid();
        return (caseId, taskId);
    }

    [Fact]
    public async Task Comments_Post_List_Validate_And_Guard_Finished_Tasks()
    {
        await TestDatabaseSetup.ResetAsync();
        var client = Anonymous;
        await RegisterConfirmAsync(client, "commentowner", "commentowner@lab.test");
        var memberless = await LoginClientAsync("commentowner", Pw);
        var orgId = await CreateOrgAsync(memberless, "Comment Lab");
        var authed = await LoginClientAsync("commentowner", Pw, orgId);
        var (_, taskId) = await AcceptedCaseWithTaskAsync(authed, orgId, "c1");

        var first = await authed.PostAsJsonAsync($"/api/v1/tasks/{taskId}/comments", new { body = "Check the margin under loupe." });
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        var firstBody = await first.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Check the margin under loupe.", firstBody.GetProperty("body").GetString());

        var second = await authed.PostAsJsonAsync($"/api/v1/tasks/{taskId}/comments", new { body = "Rechecked — looks good." });
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);

        var list = await authed.GetFromJsonAsync<JsonElement>($"/api/v1/tasks/{taskId}/comments");
        var items = list.EnumerateArray().ToList();
        Assert.Equal(2, items.Count);
        Assert.Equal("Check the margin under loupe.", items[0].GetProperty("body").GetString());
        Assert.Equal("Rechecked — looks good.", items[1].GetProperty("body").GetString());

        // Empty and oversized bodies rejected.
        Assert.Equal(HttpStatusCode.UnprocessableEntity,
            (await authed.PostAsJsonAsync($"/api/v1/tasks/{taskId}/comments", new { body = "   " })).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity,
            (await authed.PostAsJsonAsync($"/api/v1/tasks/{taskId}/comments", new { body = new string('x', 2001) })).StatusCode);

        // Finished tasks refuse new comments.
        Assert.Equal(HttpStatusCode.OK, (await authed.PostAsJsonAsync($"/api/v1/tasks/{taskId}/complete", new { reason = "done" })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await authed.PostAsJsonAsync($"/api/v1/tasks/{taskId}/comments", new { body = "Too late." })).StatusCode);
        // ...but the history stays readable.
        Assert.Equal(2, (await authed.GetFromJsonAsync<JsonElement>($"/api/v1/tasks/{taskId}/comments")).EnumerateArray().Count());
    }

    [Fact]
    public async Task Comments_Respect_Auth_And_Tenant_Blindness()
    {
        await TestDatabaseSetup.ResetAsync();
        var client = Anonymous;
        await RegisterConfirmAsync(client, "commentsec", "commentsec@lab.test");
        var memberless = await LoginClientAsync("commentsec", Pw);
        var orgId = await CreateOrgAsync(memberless, "Comment Sec Lab");
        var authed = await LoginClientAsync("commentsec", Pw, orgId);
        var (_, taskId) = await AcceptedCaseWithTaskAsync(authed, orgId, "sec1");
        var payload = new { body = "Hello?" };

        Assert.Equal(HttpStatusCode.Unauthorized,
            (await Anonymous.PostAsJsonAsync($"/api/v1/tasks/{taskId}/comments", payload)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await Anonymous.GetAsync($"/api/v1/tasks/{taskId}/comments")).StatusCode);

        // Plain Member role: commenting forbidden at the route.
        await RegisterConfirmAsync(client, "commentmember", "commentmember@lab.test");
        var roles = await authed.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{orgId}/roles");
        var memberRole = roles.EnumerateArray().First(r => r.GetProperty("name").GetString() == "Member");
        var invite = await authed.PostAsJsonAsync($"/api/v1/orgs/{orgId}/invitations",
            new { email = "commentmember@lab.test", roleIds = new[] { memberRole.GetProperty("roleId").GetGuid() } });
        Assert.Equal(HttpStatusCode.Created, invite.StatusCode);
        var accept = await client.PostAsJsonAsync("/api/v1/invitations/accept",
            new { token = _factory.MailBox.GetToken("invite", "commentmember@lab.test"), userName = "commentmember", password = Pw });
        Assert.Equal(HttpStatusCode.Created, accept.StatusCode);
        var memberAuthed = await LoginClientAsync("commentmember", Pw, orgId);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await memberAuthed.PostAsJsonAsync($"/api/v1/tasks/{taskId}/comments", payload)).StatusCode);

        // Foreign org → blind 404 on both endpoints.
        await RegisterConfirmAsync(client, "commentother", "commentother@lab.test");
        var otherMemberless = await LoginClientAsync("commentother", Pw);
        var otherOrg = await CreateOrgAsync(otherMemberless, "Comment Other Lab");
        var other = await LoginClientAsync("commentother", Pw, otherOrg);
        Assert.Equal(HttpStatusCode.NotFound,
            (await other.PostAsJsonAsync($"/api/v1/tasks/{taskId}/comments", payload)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await other.GetAsync($"/api/v1/tasks/{taskId}/comments")).StatusCode);
    }

    [Fact]
    public async Task Comments_With_CaseLinked_Attachment_RoundTrips()
    {
        await TestDatabaseSetup.ResetAsync();
        var client = Anonymous;
        await RegisterConfirmAsync(client, "commentatt", "commentatt@lab.test");
        var memberless = await LoginClientAsync("commentatt", Pw);
        var orgId = await CreateOrgAsync(memberless, "Comment Attach Lab");
        var authed = await LoginClientAsync("commentatt", Pw, orgId);
        var (caseId, taskId) = await AcceptedCaseWithTaskAsync(authed, orgId, "att1");

        var assetId = await UploadPngAsync(authed, orgId, "scan.png", caseId);

        var posted = await authed.PostAsJsonAsync($"/api/v1/tasks/{taskId}/comments",
            new { body = "See the margin scan.", attachmentAssetId = assetId });
        Assert.Equal(HttpStatusCode.Created, posted.StatusCode);
        var created = await posted.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(assetId, created.GetProperty("attachmentAssetId").GetGuid());

        var list = await authed.GetFromJsonAsync<JsonElement>($"/api/v1/tasks/{taskId}/comments");
        var item = list.EnumerateArray().Single();
        Assert.Equal("See the margin scan.", item.GetProperty("body").GetString());
        Assert.Equal(assetId, item.GetProperty("attachmentAssetId").GetGuid());
    }

    [Fact]
    public async Task Comments_Reject_Unlinked_Asset()
    {
        await TestDatabaseSetup.ResetAsync();
        var client = Anonymous;
        await RegisterConfirmAsync(client, "commentunlinked", "commentunlinked@lab.test");
        var memberless = await LoginClientAsync("commentunlinked", Pw);
        var orgId = await CreateOrgAsync(memberless, "Comment Unlinked Lab");
        var authed = await LoginClientAsync("commentunlinked", Pw, orgId);
        var (_, taskId) = await AcceptedCaseWithTaskAsync(authed, orgId, "unl1");

        // Org-level upload, never linked to the task's case.
        var looseId = await UploadPngAsync(authed, orgId, "loose.png", caseId: null);

        var rejected = await authed.PostAsJsonAsync($"/api/v1/tasks/{taskId}/comments",
            new { body = "Should fail.", attachmentAssetId = looseId });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, rejected.StatusCode);
    }

    [Fact]
    public async Task Comments_Blind_Foreign_Asset()
    {
        await TestDatabaseSetup.ResetAsync();
        var client = Anonymous;
        await RegisterConfirmAsync(client, "commentforeign", "commentforeign@lab.test");
        var memberless = await LoginClientAsync("commentforeign", Pw);
        var orgId = await CreateOrgAsync(memberless, "Comment Foreign Lab");
        var authed = await LoginClientAsync("commentforeign", Pw, orgId);
        var (_, taskId) = await AcceptedCaseWithTaskAsync(authed, orgId, "for1");

        await RegisterConfirmAsync(client, "commentotherorg", "commentotherorg@lab.test");
        var otherMemberless = await LoginClientAsync("commentotherorg", Pw);
        var otherOrg = await CreateOrgAsync(otherMemberless, "Comment Foreign Other Lab");
        var other = await LoginClientAsync("commentotherorg", Pw, otherOrg);
        var (otherCaseId, _) = await AcceptedCaseWithTaskAsync(other, otherOrg, "for2");
        var foreignId = await UploadPngAsync(other, otherOrg, "foreign.png", otherCaseId);

        var missing = await authed.PostAsJsonAsync($"/api/v1/tasks/{taskId}/comments",
            new { body = "Should 404.", attachmentAssetId = foreignId });
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    private static async Task<Guid> UploadPngAsync(HttpClient authed, Guid orgId, string fileName, Guid? caseId)
    {
        var png = Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");
        var content = new ByteArrayContent(png);
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/png");
        using var form = new MultipartFormDataContent { { content, "file", fileName } };
        var url = caseId.HasValue
            ? $"/api/v1/orgs/{orgId}/files?caseId={caseId.Value}"
            : $"/api/v1/orgs/{orgId}/files";
        var upload = await authed.PostAsync(url, form);
        Assert.Equal(HttpStatusCode.Created, upload.StatusCode);
        return (await upload.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("assetId").GetGuid();
    }
}
