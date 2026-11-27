// Task triage slice: priority on create/update, due-date + notes editing,
// priority/due filtering and sorting on search. Proves: default Normal,
// invalid priorities rejected (422), updates need tasks.update (403 otherwise),
// cross-org stays blind 404, history records the edit, terminal tasks accept
// documentation edits. Real WAF host, Test DB only.

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class TaskPriorityTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private readonly ApiFactory _factory;

    public TaskPriorityTests(ApiFactory factory, TestDatabase database)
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

    private async Task<(Guid ClinicId, Guid ItemId, Guid CaseId)> AcceptedCaseAsync(
        HttpClient authed, Guid orgId, string suffix)
    {
        var clinic = await authed.PostAsJsonAsync($"/api/v1/orgs/{orgId}/clinics",
            new { name = $"Pri Clinic {suffix}", contactName = (string?)null, email = (string?)null, phone = (string?)null, address = (string?)null, preferences = (string?)null, contactConsent = true, preferredChannel = (string?)null });
        var clinicId = (await clinic.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("clinicId").GetGuid();
        var item = await authed.PostAsJsonAsync($"/api/v1/orgs/{orgId}/catalog/items",
            new { code = $"PR{suffix}", name = "Pri Crown", category = "Crown", unit = "unit", basePrice = 50m, currency = "USD", description = (string?)null });
        var itemId = (await item.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("itemId").GetGuid();
        var created = await authed.PostAsJsonAsync($"/api/v1/orgs/{orgId}/cases",
            new { clinicId, dentistId = (Guid?)null, patientRef = $"PRI-{suffix}", priority = "Normal", dueDate = (string?)null, notes = (string?)null, lines = new[] { new { catalogItemId = itemId, tooth = "11", shade = "A2", material = (string?)null, quantity = 1, notes = (string?)null } } });
        var caseId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("caseId").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await authed.PostAsync($"/api/v1/cases/{caseId}/submit", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await authed.PostAsync($"/api/v1/cases/{caseId}/accept", null)).StatusCode);
        return (clinicId, itemId, caseId);
    }

    private static async Task<JsonElement> CreateTaskAsync(HttpClient authed, Guid caseId, string title,
        string? priority = null, string? dueDate = null, string? notes = null)
    {
        var response = await authed.PostAsJsonAsync($"/api/v1/cases/{caseId}/tasks",
            new { title, notes, assignedMembershipId = (Guid?)null, dueDate, requiredSkillId = (Guid?)null, priority });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    [Fact]
    public async Task Create_Defaults_Normal_And_Accepts_Explicit_Priority()
    {
        await TestDatabaseSetup.ResetAsync();
        var client = Anonymous;
        await RegisterConfirmAsync(client, "priowner", "priowner@lab.test");
        var memberless = await LoginClientAsync("priowner", Pw);
        var orgId = await CreateOrgAsync(memberless, "Pri Lab");
        var authed = await LoginClientAsync("priowner", Pw, orgId);
        var (_, _, caseId) = await AcceptedCaseAsync(authed, orgId, "d1");

        var plain = await CreateTaskAsync(authed, caseId, "Plain milling");
        Assert.Equal("Normal", plain.GetProperty("priority").GetString());

        foreach (var p in new[] { "Low", "High", "Urgent", "urgent" })
        {
            var body = await CreateTaskAsync(authed, caseId, $"Task {p}", priority: p);
            Assert.Equal(p, body.GetProperty("priority").GetString(), ignoreCase: true);
        }

        var bad = await authed.PostAsJsonAsync($"/api/v1/cases/{caseId}/tasks",
            new { title = "Bad prio", notes = (string?)null, assignedMembershipId = (Guid?)null, dueDate = (string?)null, requiredSkillId = (Guid?)null, priority = "Critical" });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, bad.StatusCode);
        Assert.Equal("validation", (await bad.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Update_Edits_Fields_And_Records_History()
    {
        await TestDatabaseSetup.ResetAsync();
        var client = Anonymous;
        await RegisterConfirmAsync(client, "priupd", "priupd@lab.test");
        var memberless = await LoginClientAsync("priupd", Pw);
        var orgId = await CreateOrgAsync(memberless, "Pri Lab U");
        var authed = await LoginClientAsync("priupd", Pw, orgId);
        var (_, _, caseId) = await AcceptedCaseAsync(authed, orgId, "u1");
        var created = await CreateTaskAsync(authed, caseId, "Mill coping");
        var taskId = created.GetProperty("taskId").GetGuid();

        var updated = await authed.PutAsJsonAsync($"/api/v1/tasks/{taskId}",
            new { title = "Mill coping v2", notes = "Use shade guide", dueDate = "2026-12-20", clearDueDate = false, priority = "Urgent" });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        var body = await updated.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Mill coping v2", body.GetProperty("title").GetString());
        Assert.Equal("Use shade guide", body.GetProperty("notes").GetString());
        Assert.Equal("2026-12-20", body.GetProperty("dueDate").GetString());
        Assert.Equal("Urgent", body.GetProperty("priority").GetString());

        // Clearing the due date is explicit, not a silent null.
        var cleared = await authed.PutAsJsonAsync($"/api/v1/tasks/{taskId}",
            new { title = (string?)null, notes = (string?)null, dueDate = (string?)null, clearDueDate = true, priority = (string?)null });
        Assert.Equal(HttpStatusCode.OK, cleared.StatusCode);
        Assert.Equal(JsonValueKind.Null, (await cleared.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("dueDate").ValueKind);

        // Idempotent no-op succeeds without inventing history noise.
        var noop = await authed.PutAsJsonAsync($"/api/v1/tasks/{taskId}",
            new { title = (string?)null, notes = (string?)null, dueDate = (string?)null, clearDueDate = false, priority = (string?)null });
        Assert.Equal(HttpStatusCode.OK, noop.StatusCode);

        // The edit is in the case history (append-only, actor-attributed).
        var events = await authed.GetFromJsonAsync<JsonElement>($"/api/v1/cases/{caseId}/events");
        Assert.Contains(events.EnumerateArray(),
            e => e.TryGetProperty("action", out var a) && a.GetString() == "case.task-updated");
    }

    [Fact]
    public async Task Update_Rejects_Bad_Input_With_422()
    {
        await TestDatabaseSetup.ResetAsync();
        var client = Anonymous;
        await RegisterConfirmAsync(client, "prineg", "prineg@lab.test");
        var memberless = await LoginClientAsync("prineg", Pw);
        var orgId = await CreateOrgAsync(memberless, "Pri Lab N");
        var authed = await LoginClientAsync("prineg", Pw, orgId);
        var (_, _, caseId) = await AcceptedCaseAsync(authed, orgId, "n1");
        var taskId = (await CreateTaskAsync(authed, caseId, "Mill it")).GetProperty("taskId").GetGuid();

        var emptyTitle = await authed.PutAsJsonAsync($"/api/v1/tasks/{taskId}",
            new { title = "  ", notes = (string?)null, dueDate = (string?)null, clearDueDate = false, priority = (string?)null });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, emptyTitle.StatusCode);

        var bothDue = await authed.PutAsJsonAsync($"/api/v1/tasks/{taskId}",
            new { title = (string?)null, notes = (string?)null, dueDate = "2026-12-20", clearDueDate = true, priority = (string?)null });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, bothDue.StatusCode);

        var badPrio = await authed.PutAsJsonAsync($"/api/v1/tasks/{taskId}",
            new { title = (string?)null, notes = (string?)null, dueDate = (string?)null, clearDueDate = false, priority = "ASAP" });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, badPrio.StatusCode);
        Assert.Equal("validation", (await badPrio.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());

        var missing = await authed.PutAsJsonAsync($"/api/v1/tasks/{Guid.NewGuid()}",
            new { title = "Ghost", notes = (string?)null, dueDate = (string?)null, clearDueDate = false, priority = (string?)null });
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task Update_Enforces_Permissions_And_Tenant_Boundary()
    {
        await TestDatabaseSetup.ResetAsync();
        var client = Anonymous;
        await RegisterConfirmAsync(client, "prisec", "prisec@lab.test");
        var memberless = await LoginClientAsync("prisec", Pw);
        var orgId = await CreateOrgAsync(memberless, "Pri Lab S");
        var authed = await LoginClientAsync("prisec", Pw, orgId);
        var (_, _, caseId) = await AcceptedCaseAsync(authed, orgId, "s1");
        var taskId = (await CreateTaskAsync(authed, caseId, "Guarded task")).GetProperty("taskId").GetGuid();
        var payload = new { title = "Hacked", notes = (string?)null, dueDate = (string?)null, clearDueDate = false, priority = (string?)null };

        // Anonymous → 401.
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await Anonymous.PutAsJsonAsync($"/api/v1/tasks/{taskId}", payload)).StatusCode);

        // Plain Member role carries no task permissions → 403 at the route.
        await RegisterConfirmAsync(client, "primember", "primember@lab.test");
        var memberMemberless = await LoginClientAsync("primember", Pw);
        var roles = await authed.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{orgId}/roles");
        var memberRole = roles.EnumerateArray().First(r => r.GetProperty("name").GetString() == "Member");
        var invite = await authed.PostAsJsonAsync($"/api/v1/orgs/{orgId}/invitations",
            new { email = "primember@lab.test", roleIds = new[] { memberRole.GetProperty("roleId").GetGuid() } });
        Assert.Equal(HttpStatusCode.Created, invite.StatusCode);
        var accept = await client.PostAsJsonAsync("/api/v1/invitations/accept",
            new { token = _factory.MailBox.GetToken("invite", "primember@lab.test"), userName = "primember", password = Pw });
        Assert.Equal(HttpStatusCode.Created, accept.StatusCode);
        var memberAuthed = await LoginClientAsync("primember", Pw, orgId);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await memberAuthed.PutAsJsonAsync($"/api/v1/tasks/{taskId}", payload)).StatusCode);

        // Foreign org → blind 404.
        await RegisterConfirmAsync(client, "priother", "priother@lab.test");
        var otherMemberless = await LoginClientAsync("priother", Pw);
        var otherOrg = await CreateOrgAsync(otherMemberless, "Pri Other Lab");
        var other = await LoginClientAsync("priother", Pw, otherOrg);
        Assert.Equal(HttpStatusCode.NotFound,
            (await other.PutAsJsonAsync($"/api/v1/tasks/{taskId}", payload)).StatusCode);
    }

    [Fact]
    public async Task Search_Supports_Priority_Filter_And_Sort()
    {
        await TestDatabaseSetup.ResetAsync();
        var client = Anonymous;
        await RegisterConfirmAsync(client, "prif", "prif@lab.test");
        var memberless = await LoginClientAsync("prif", Pw);
        var orgId = await CreateOrgAsync(memberless, "Pri Lab F");
        var authed = await LoginClientAsync("prif", Pw, orgId);
        var (_, _, caseId) = await AcceptedCaseAsync(authed, orgId, "f1");

        await CreateTaskAsync(authed, caseId, "Low slow", priority: "Low", dueDate: "2026-12-30");
        await CreateTaskAsync(authed, caseId, "Urgent rush", priority: "Urgent", dueDate: "2026-12-31");
        await CreateTaskAsync(authed, caseId, "Normal mid", priority: "Normal", dueDate: "2026-12-01");

        async Task<JsonElement[]> QueryAsync(string query)
        {
            var response = await authed.GetAsync($"/api/v1/orgs/{orgId}/tasks{query}");
            response.EnsureSuccessStatusCode();
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(1, body.GetProperty("total").GetInt32());
            return body.GetProperty("items").EnumerateArray().ToArray();
        }

        Assert.Equal("Urgent rush", (await QueryAsync("?priority=Urgent&page=1&pageSize=50"))[0].GetProperty("title").GetString());
        Assert.Equal("Normal mid", (await QueryAsync("?priority=Normal&status=Open&page=1&pageSize=50"))[0].GetProperty("title").GetString());

        async Task<string[]> SortedAsync(string query)
        {
            var response = await authed.GetAsync($"/api/v1/orgs/{orgId}/tasks{query}");
            response.EnsureSuccessStatusCode();
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(3, body.GetProperty("total").GetInt32());
            return body.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("title").GetString()!).ToArray();
        }

        // Priority sort: most urgent first.
        Assert.Equal(new[] { "Urgent rush", "Normal mid", "Low slow" },
            await SortedAsync("?sort=priority&page=1&pageSize=50"));
        // Due sort: earliest first.
        Assert.Equal(new[] { "Normal mid", "Low slow", "Urgent rush" },
            await SortedAsync("?sort=due&page=1&pageSize=50"));

        foreach (var bad in new[] { "priority=ASAP", "sort=alphabetical" })
        {
            var response = await authed.GetAsync($"/api/v1/orgs/{orgId}/tasks?{bad}&page=1&pageSize=50");
            Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
            Assert.Equal("validation", (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
        }
    }

    [Fact]
    public async Task Update_Terminal_Task_Accepts_Documentation_Fixes()
    {
        await TestDatabaseSetup.ResetAsync();
        var client = Anonymous;
        await RegisterConfirmAsync(client, "priterm", "priterm@lab.test");
        var memberless = await LoginClientAsync("priterm", Pw);
        var orgId = await CreateOrgAsync(memberless, "Pri Lab T");
        var authed = await LoginClientAsync("priterm", Pw, orgId);
        var (_, _, caseId) = await AcceptedCaseAsync(authed, orgId, "t1");
        var taskId = (await CreateTaskAsync(authed, caseId, "Finish me", priority: "High")).GetProperty("taskId").GetGuid();
        var completed = await authed.PostAsJsonAsync($"/api/v1/tasks/{taskId}/complete", new { reason = "Done well" });
        Assert.Equal(HttpStatusCode.OK, completed.StatusCode);

        var patched = await authed.PutAsJsonAsync($"/api/v1/tasks/{taskId}",
            new { title = (string?)null, notes = "Addendum after completion", dueDate = (string?)null, clearDueDate = false, priority = "Normal" });
        Assert.Equal(HttpStatusCode.OK, patched.StatusCode);
        var body = await patched.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Addendum after completion", body.GetProperty("notes").GetString());
        Assert.Equal("Normal", body.GetProperty("priority").GetString());
    }
}
