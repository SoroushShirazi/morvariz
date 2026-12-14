// Single-level subtasks: create-under-parent inherits the case, links obey the
// top-level/same-case rules, completion is blocked by open subtasks, unlinking
// is explicit. Real WAF host, Test DB only.

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class TaskSubtaskTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private readonly ApiFactory _factory;

    public TaskSubtaskTests(ApiFactory factory, TestDatabase database)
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

    private async Task<Guid> AcceptedCaseAsync(HttpClient authed, Guid orgId, string suffix)
    {
        var clinic = await authed.PostAsJsonAsync($"/api/v1/orgs/{orgId}/clinics",
            new { name = $"Sub Clinic {suffix}", contactName = (string?)null, email = (string?)null, phone = (string?)null, address = (string?)null, preferences = (string?)null, contactConsent = true, preferredChannel = (string?)null });
        var clinicId = (await clinic.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("clinicId").GetGuid();
        var item = await authed.PostAsJsonAsync($"/api/v1/orgs/{orgId}/catalog/items",
            new { code = $"SB{suffix}", name = "Sub Crown", category = "Crown", unit = "unit", basePrice = 50m, currency = "USD", description = (string?)null });
        var itemId = (await item.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("itemId").GetGuid();
        var created = await authed.PostAsJsonAsync($"/api/v1/orgs/{orgId}/cases",
            new { clinicId, dentistId = (string?)null, patientRef = $"SUB-{suffix}", priority = "Normal", dueDate = (string?)null, notes = (string?)null, lines = new[] { new { catalogItemId = itemId, tooth = "11", shade = "A2", material = (string?)null, quantity = 1, notes = (string?)null } } });
        var caseId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("caseId").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await authed.PostAsync($"/api/v1/cases/{caseId}/submit", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await authed.PostAsync($"/api/v1/cases/{caseId}/accept", null)).StatusCode);
        return caseId;
    }

    private static async Task<JsonElement> CreateTaskAsync(HttpClient authed, Guid caseId, string title)
    {
        var response = await authed.PostAsJsonAsync($"/api/v1/cases/{caseId}/tasks",
            new { title, notes = (string?)null, assignedMembershipId = (Guid?)null, dueDate = (string?)null, requiredSkillId = (Guid?)null, priority = (string?)null });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    [Fact]
    public async Task CreateSubtask_Inherits_Case_And_Rejects_NonTopLevel_Parent()
    {
        await TestDatabaseSetup.ResetAsync();
        var client = Anonymous;
        await RegisterConfirmAsync(client, "subowner", "subowner@lab.test");
        var memberless = await LoginClientAsync("subowner", Pw);
        var orgId = await CreateOrgAsync(memberless, "Sub Lab");
        var authed = await LoginClientAsync("subowner", Pw, orgId);
        var caseId = await AcceptedCaseAsync(authed, orgId, "c1");
        var parentId = (await CreateTaskAsync(authed, caseId, "Parent mill")).GetProperty("taskId").GetGuid();

        // Create under a top-level parent: case/org inherited, priority flows.
        var created = await authed.PostAsJsonAsync($"/api/v1/tasks/{parentId}/subtasks",
            new { title = "Child polish", notes = (string?)null, assignedMembershipId = (Guid?)null, dueDate = "2026-12-10", requiredSkillId = (Guid?)null, priority = "High" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var child = await created.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(parentId, child.GetProperty("parentTaskId").GetGuid());
        Assert.Equal(caseId, child.GetProperty("caseId").GetGuid());
        Assert.Equal("High", child.GetProperty("priority").GetString());
        Assert.Equal("2026-12-10", child.GetProperty("dueDate").GetString());
        var childId = child.GetProperty("taskId").GetGuid();

        // Second level is rejected: a subtask may not be a parent.
        var grandchild = await authed.PostAsJsonAsync($"/api/v1/tasks/{childId}/subtasks",
            new { title = "Grandchild", notes = (string?)null, assignedMembershipId = (Guid?)null, dueDate = (string?)null, requiredSkillId = (Guid?)null, priority = (string?)null });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, grandchild.StatusCode);

        // Unknown priority rejected.
        var badPrio = await authed.PostAsJsonAsync($"/api/v1/tasks/{parentId}/subtasks",
            new { title = "Bad prio", notes = (string?)null, assignedMembershipId = (Guid?)null, dueDate = (string?)null, requiredSkillId = (Guid?)null, priority = "Critical" });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, badPrio.StatusCode);

        // Unknown parent → blind 404.
        var missing = await authed.PostAsJsonAsync($"/api/v1/tasks/{Guid.NewGuid()}/subtasks",
            new { title = "Orphan", notes = (string?)null, assignedMembershipId = (Guid?)null, dueDate = (string?)null, requiredSkillId = (Guid?)null, priority = (string?)null });
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        // List shows the breakdown in creation order.
        var list = await authed.GetFromJsonAsync<JsonElement>($"/api/v1/tasks/{parentId}/subtasks");
        Assert.Single(list.EnumerateArray());
        Assert.Equal(childId, list.EnumerateArray().First().GetProperty("taskId").GetGuid());
    }

    [Fact]
    public async Task Link_Unlink_Enforces_Single_Level_And_Same_Case()
    {
        await TestDatabaseSetup.ResetAsync();
        var client = Anonymous;
        await RegisterConfirmAsync(client, "sublink", "sublink@lab.test");
        var memberless = await LoginClientAsync("sublink", Pw);
        var orgId = await CreateOrgAsync(memberless, "Sub Link Lab");
        var authed = await LoginClientAsync("sublink", Pw, orgId);
        var caseId = await AcceptedCaseAsync(authed, orgId, "l1");
        var otherCase = await AcceptedCaseAsync(authed, orgId, "l2");
        var aId = (await CreateTaskAsync(authed, caseId, "Task A")).GetProperty("taskId").GetGuid();
        var bId = (await CreateTaskAsync(authed, caseId, "Task B")).GetProperty("taskId").GetGuid();
        var foreignId = (await CreateTaskAsync(authed, otherCase, "Foreign")).GetProperty("taskId").GetGuid();

        static object Link(Guid? parent, bool clear) => new { title = (string?)null, notes = (string?)null, dueDate = (string?)null, clearDueDate = false, priority = (string?)null, parentTaskId = parent, clearParent = clear };

        // Self-link and cross-case link rejected.
        Assert.Equal(HttpStatusCode.UnprocessableEntity,
            (await authed.PutAsJsonAsync($"/api/v1/tasks/{aId}", Link(aId, false))).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity,
            (await authed.PutAsJsonAsync($"/api/v1/tasks/{aId}", Link(foreignId, false))).StatusCode);
        // Both directions at once rejected.
        Assert.Equal(HttpStatusCode.UnprocessableEntity,
            (await authed.PutAsJsonAsync($"/api/v1/tasks/{aId}", new { title = (string?)null, notes = (string?)null, dueDate = (string?)null, clearDueDate = false, priority = (string?)null, parentTaskId = (Guid?)bId, clearParent = true })).StatusCode);

        // Valid link then unlink round-trip.
        var linked = await authed.PutAsJsonAsync($"/api/v1/tasks/{bId}", Link(aId, false));
        Assert.Equal(HttpStatusCode.OK, linked.StatusCode);
        Assert.Equal(aId, (await linked.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("parentTaskId").GetGuid());
        var unlinked = await authed.PutAsJsonAsync($"/api/v1/tasks/{bId}", Link(null, true));
        Assert.Equal(HttpStatusCode.OK, unlinked.StatusCode);
        Assert.Equal(JsonValueKind.Null, (await unlinked.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("parentTaskId").ValueKind);

        // A task with subtasks cannot itself become a subtask (keeps depth 1).
        var relink = await authed.PutAsJsonAsync($"/api/v1/tasks/{bId}", Link(aId, false));
        Assert.Equal(HttpStatusCode.OK, relink.StatusCode);
        var kidsOfA = await authed.GetFromJsonAsync<JsonElement>($"/api/v1/tasks/{aId}/subtasks");
        Assert.Equal(1, kidsOfA.EnumerateArray().Count());
        var cId = (await CreateTaskAsync(authed, caseId, "Task C")).GetProperty("taskId").GetGuid();
        var demote = await authed.PutAsJsonAsync($"/api/v1/tasks/{aId}", Link(cId, false));
        Assert.Equal(HttpStatusCode.Conflict, demote.StatusCode);
    }

    [Fact]
    public async Task Complete_Blocked_By_Open_Subtasks_Cancel_Allowed()
    {
        await TestDatabaseSetup.ResetAsync();
        var client = Anonymous;
        await RegisterConfirmAsync(client, "subblock", "subblock@lab.test");
        var memberless = await LoginClientAsync("subblock", Pw);
        var orgId = await CreateOrgAsync(memberless, "Sub Block Lab");
        var authed = await LoginClientAsync("subblock", Pw, orgId);
        var caseId = await AcceptedCaseAsync(authed, orgId, "b1");
        var parentId = (await CreateTaskAsync(authed, caseId, "Parent job")).GetProperty("taskId").GetGuid();
        var child = await authed.PostAsJsonAsync($"/api/v1/tasks/{parentId}/subtasks",
            new { title = "Child job", notes = (string?)null, assignedMembershipId = (Guid?)null, dueDate = (string?)null, requiredSkillId = (Guid?)null, priority = (string?)null });
        var childId = (await child.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("taskId").GetGuid();

        // Open subtask blocks the parent transition with a named reason.
        var blocked = await authed.PostAsJsonAsync($"/api/v1/tasks/{parentId}/complete", new { reason = "done" });
        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
        Assert.Contains("subtask", (await blocked.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("detail").GetString(), StringComparison.OrdinalIgnoreCase);

        // Finish the subtask, then the parent completes.
        var doneChild = await authed.PostAsJsonAsync($"/api/v1/tasks/{childId}/complete", new { reason = "polished" });
        Assert.Equal(HttpStatusCode.OK, doneChild.StatusCode);
        var doneParent = await authed.PostAsJsonAsync($"/api/v1/tasks/{parentId}/complete", new { reason = "all done" });
        Assert.Equal(HttpStatusCode.OK, doneParent.StatusCode);

        // Cancelling a parent with open subtasks stays allowed (abandon path).
        var p2Id = (await CreateTaskAsync(authed, caseId, "Parent two")).GetProperty("taskId").GetGuid();
        await authed.PostAsJsonAsync($"/api/v1/tasks/{p2Id}/subtasks",
            new { title = "Child two", notes = (string?)null, assignedMembershipId = (Guid?)null, dueDate = (string?)null, requiredSkillId = (Guid?)null, priority = (string?)null });
        Assert.Equal(HttpStatusCode.OK, (await authed.PostAsync($"/api/v1/tasks/{p2Id}/cancel", null)).StatusCode);
    }

    [Fact]
    public async Task Subtask_Endpoints_Respect_Auth_And_Tenant_Blindness()
    {
        await TestDatabaseSetup.ResetAsync();
        var client = Anonymous;
        await RegisterConfirmAsync(client, "subsec", "subsec@lab.test");
        var memberless = await LoginClientAsync("subsec", Pw);
        var orgId = await CreateOrgAsync(memberless, "Sub Sec Lab");
        var authed = await LoginClientAsync("subsec", Pw, orgId);
        var caseId = await AcceptedCaseAsync(authed, orgId, "sec1");
        var parentId = (await CreateTaskAsync(authed, caseId, "Guarded parent")).GetProperty("taskId").GetGuid();

        var payload = new { title = "X", notes = (string?)null, assignedMembershipId = (Guid?)null, dueDate = (string?)null, requiredSkillId = (Guid?)null, priority = (string?)null };
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await Anonymous.PostAsJsonAsync($"/api/v1/tasks/{parentId}/subtasks", payload)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await Anonymous.GetAsync($"/api/v1/tasks/{parentId}/subtasks")).StatusCode);

        // Plain Member role: subtask creation forbidden at the route.
        await RegisterConfirmAsync(client, "submember", "submember@lab.test");
        var roles = await authed.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{orgId}/roles");
        var memberRole = roles.EnumerateArray().First(r => r.GetProperty("name").GetString() == "Member");
        var invite = await authed.PostAsJsonAsync($"/api/v1/orgs/{orgId}/invitations",
            new { email = "submember@lab.test", roleIds = new[] { memberRole.GetProperty("roleId").GetGuid() } });
        Assert.Equal(HttpStatusCode.Created, invite.StatusCode);
        var accept = await client.PostAsJsonAsync("/api/v1/invitations/accept",
            new { token = _factory.MailBox.GetToken("invite", "submember@lab.test"), userName = "submember", password = Pw });
        Assert.Equal(HttpStatusCode.Created, accept.StatusCode);
        var memberAuthed = await LoginClientAsync("submember", Pw, orgId);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await memberAuthed.PostAsJsonAsync($"/api/v1/tasks/{parentId}/subtasks", payload)).StatusCode);

        // Foreign org → blind 404 on both endpoints.
        await RegisterConfirmAsync(client, "subother", "subother@lab.test");
        var otherMemberless = await LoginClientAsync("subother", Pw);
        var otherOrg = await CreateOrgAsync(otherMemberless, "Sub Other Lab");
        var other = await LoginClientAsync("subother", Pw, otherOrg);
        Assert.Equal(HttpStatusCode.NotFound,
            (await other.PostAsJsonAsync($"/api/v1/tasks/{parentId}/subtasks", payload)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await other.GetAsync($"/api/v1/tasks/{parentId}/subtasks")).StatusCode);
    }
}
