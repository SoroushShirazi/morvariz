// Real end-to-end optimistic concurrency over HTTP for CaseDetails and TaskDetails.
// Each test follows the same round-trip: load the detail (rowVersion token) →
// update with that token (200) → replay the same, now stale, token (409) →
// reload and prove the newer value and a rotated token. Isolated Test DB via
// ApiFactory + TestDatabase; every test creates its own org/clinic/catalog rows.

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class CaseTaskConcurrencyHttpTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private readonly ApiFactory _factory;

    public CaseTaskConcurrencyHttpTests(ApiFactory factory, TestDatabase database)
    {
        _factory = factory;
        _ = database;
    }

    private sealed record Scenario(
        HttpClient Client, Guid OrgId, Guid MembershipId, Guid ClinicId, Guid ItemId);

    private static object Line(Guid itemId, string tooth = "11", string shade = "A2") => new
    {
        catalogItemId = itemId,
        tooth,
        shade,
        material = (string?)"Zirconia",
        quantity = 1,
        notes = (string?)null
    };

    private async Task<(HttpClient Client, JsonElement Body)> LoginAsync(string email, Guid? orgId = null)
    {
        var client = _factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = email, password = Pw, organizationId = orgId });
        login.EnsureSuccessStatusCode();
        var body = await login.Content.ReadFromJsonAsync<JsonElement>();
        var token = body.GetProperty("tokens").GetProperty("accessToken").GetString()!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return (client, body);
    }

    private async Task<Scenario> SeedAsync(string tag)
    {
        var email = $"{tag}@lab.test";
        var anon = _factory.CreateClient();
        var reg = await anon.PostAsJsonAsync("/api/v1/auth/register",
            new { userName = tag, email, password = Pw });
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);
        var userId = (await reg.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("userId").GetGuid();
        var confirm = await anon.PostAsJsonAsync("/api/v1/auth/email/confirm",
            new { userId = userId.ToString(), token = _factory.MailBox.GetToken("confirm", email) });
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);

        var (memberless, _) = await LoginAsync(email);
        var created = await memberless.PostAsJsonAsync("/api/v1/orgs",
            new { legalName = $"RowVersion Lab {tag}", timeZone = "UTC" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var orgId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("orgId").GetGuid();
        var (client, body) = await LoginAsync(email, orgId);
        var membershipId = body.GetProperty("memberships")[0].GetProperty("membershipId").GetGuid();

        var clinic = await client.PostAsJsonAsync($"/api/v1/orgs/{orgId}/clinics", new
        {
            name = $"RV Clinic {tag}",
            contactName = (string?)null,
            email = (string?)null,
            phone = (string?)null,
            address = (string?)null,
            preferences = (string?)null,
            contactConsent = true,
            preferredChannel = (string?)null
        });
        Assert.Equal(HttpStatusCode.Created, clinic.StatusCode);
        var clinicId = (await clinic.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("clinicId").GetGuid();

        var item = await client.PostAsJsonAsync($"/api/v1/orgs/{orgId}/catalog/items", new
        {
            code = $"RV{tag}",
            name = "RV Crown",
            category = "Crown",
            unit = "unit",
            basePrice = 40m,
            currency = "USD",
            description = (string?)null
        });
        Assert.Equal(HttpStatusCode.Created, item.StatusCode);
        var itemId = (await item.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("itemId").GetGuid();

        return new Scenario(client, orgId, membershipId, clinicId, itemId);
    }

    private static async Task<Guid> CreateDraftCaseAsync(Scenario s, string patientRef)
    {
        var created = await s.Client.PostAsJsonAsync($"/api/v1/orgs/{s.OrgId}/cases", new
        {
            clinicId = s.ClinicId,
            dentistId = (Guid?)null,
            patientRef,
            priority = "Normal",
            dueDate = (string?)null,
            notes = "initial",
            lines = new[] { Line(s.ItemId) }
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        return (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("caseId").GetGuid();
    }

    private static async Task<(JsonElement Body, string RowVersion)> GetCaseAsync(Scenario s, Guid caseId)
    {
        var detail = await s.Client.GetAsync($"/api/v1/cases/{caseId}");
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
        var body = await detail.Content.ReadFromJsonAsync<JsonElement>();
        return (body, body.GetProperty("rowVersion").GetString()!);
    }

    [Fact]
    public async Task Case_Draft_Update_Rejects_Stale_RowVersion_And_Reload_Shows_Newer_Value()
    {
        await TestDatabaseSetup.ResetAsync();
        var s = await SeedAsync($"rv-draft-{DateTime.UtcNow.Ticks % 100000}");
        var caseId = await CreateDraftCaseAsync(s, "RV-DRAFT-1");

        var (before, v1) = await GetCaseAsync(s, caseId);
        Assert.Equal("RV-DRAFT-1", before.GetProperty("patientRef").GetString());
        Assert.False(string.IsNullOrWhiteSpace(v1));
        // The read model emits the stored token, not a fresh value per request.
        Assert.Equal(v1, (await GetCaseAsync(s, caseId)).RowVersion);

        var first = await s.Client.PutAsJsonAsync($"/api/v1/cases/{caseId}/draft", new
        {
            dentistId = (Guid?)null,
            patientRef = "RV-DRAFT-1b",
            priority = "Rush",
            dueDate = (string?)null,
            notes = "first edit",
            lines = new[] { Line(s.ItemId, "12", "B1") },
            expectedRowVersion = v1
        });
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        var stale = await s.Client.PutAsJsonAsync($"/api/v1/cases/{caseId}/draft", new
        {
            dentistId = (Guid?)null,
            patientRef = "RV-DRAFT-STALE",
            priority = "Normal",
            dueDate = (string?)null,
            notes = "stale edit",
            lines = new[] { Line(s.ItemId) },
            expectedRowVersion = v1
        });
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal("conflict",
            (await stale.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());

        var (after, v2) = await GetCaseAsync(s, caseId);
        Assert.NotEqual(v1, v2);
        Assert.Equal("RV-DRAFT-1b", after.GetProperty("patientRef").GetString());
        Assert.Equal("Rush", after.GetProperty("priority").GetString());
        Assert.Equal("first edit", after.GetProperty("notes").GetString());

        // The reloaded token is the one that now wins.
        var second = await s.Client.PutAsJsonAsync($"/api/v1/cases/{caseId}/draft", new
        {
            dentistId = (Guid?)null,
            patientRef = "RV-DRAFT-1c",
            priority = "Rush",
            dueDate = (string?)null,
            notes = "second edit",
            lines = new[] { Line(s.ItemId, "12", "B1") },
            expectedRowVersion = v2
        });
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        var (_, v3) = await GetCaseAsync(s, caseId);
        Assert.NotEqual(v2, v3);
    }

    [Fact]
    public async Task Case_Revise_Rejects_Stale_RowVersion_And_Reload_Shows_Newer_Revision()
    {
        await TestDatabaseSetup.ResetAsync();
        var s = await SeedAsync($"rv-revise-{DateTime.UtcNow.Ticks % 100000}");
        var caseId = await CreateDraftCaseAsync(s, "RV-REVISE-1");
        Assert.Equal(HttpStatusCode.OK,
            (await s.Client.PostAsync($"/api/v1/cases/{caseId}/submit", null)).StatusCode);

        var (_, v1) = await GetCaseAsync(s, caseId);
        Assert.False(string.IsNullOrWhiteSpace(v1));

        var first = await s.Client.PostAsJsonAsync($"/api/v1/cases/{caseId}/revise", new
        {
            reason = "Due date negotiated with the clinic.",
            notes = "first revision",
            dueDate = (string?)null,
            priority = (string?)null,
            dentistId = (Guid?)null,
            expectedRowVersion = v1
        });
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        var stale = await s.Client.PostAsJsonAsync($"/api/v1/cases/{caseId}/revise", new
        {
            reason = "Concurrent revision replay.",
            notes = "stale revision",
            dueDate = (string?)null,
            priority = (string?)null,
            dentistId = (Guid?)null,
            expectedRowVersion = v1
        });
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal("conflict",
            (await stale.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());

        var (after, v2) = await GetCaseAsync(s, caseId);
        Assert.NotEqual(v1, v2);
        Assert.Equal("first revision", after.GetProperty("notes").GetString());
        Assert.Equal("Submitted", after.GetProperty("status").GetString());
        Assert.Equal(1, after.GetProperty("revisionCount").GetInt32());
    }

    [Fact]
    public async Task Task_Update_Rejects_Stale_RowVersion_And_Reload_Shows_Newer_Value()
    {
        await TestDatabaseSetup.ResetAsync();
        var s = await SeedAsync($"rv-task-{DateTime.UtcNow.Ticks % 100000}");
        var caseId = await CreateDraftCaseAsync(s, "RV-TASK-1");
        Assert.Equal(HttpStatusCode.OK,
            (await s.Client.PostAsync($"/api/v1/cases/{caseId}/submit", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await s.Client.PostAsync($"/api/v1/cases/{caseId}/accept", null)).StatusCode);

        var created = await s.Client.PostAsJsonAsync($"/api/v1/cases/{caseId}/tasks", new
        {
            title = "RV task",
            notes = (string?)null,
            assignedMembershipId = (Guid?)s.MembershipId,
            dueDate = (DateOnly?)null,
            requiredSkillId = (Guid?)null,
            priority = (string?)null
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var createdBody = await created.Content.ReadFromJsonAsync<JsonElement>();
        var taskId = createdBody.GetProperty("taskId").GetGuid();
        var v1 = createdBody.GetProperty("rowVersion").GetString();
        Assert.False(string.IsNullOrWhiteSpace(v1));

        // The task list read model exposes the same token as the detail write model.
        var list = await s.Client.GetAsync($"/api/v1/cases/{caseId}/tasks?page=1&pageSize=50");
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        var listBody = await list.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, listBody.GetProperty("total").GetInt32());
        Assert.Equal(v1, listBody.GetProperty("items")[0].GetProperty("rowVersion").GetString());

        var first = await s.Client.PutAsJsonAsync($"/api/v1/tasks/{taskId}", new
        {
            title = "RV task v2",
            notes = "first edit",
            dueDate = (DateOnly?)null,
            clearDueDate = false,
            priority = (string?)null,
            parentTaskId = (Guid?)null,
            clearParent = false,
            expectedRowVersion = v1
        });
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var firstBody = await first.Content.ReadFromJsonAsync<JsonElement>();
        var v2 = firstBody.GetProperty("rowVersion").GetString();
        Assert.False(string.IsNullOrWhiteSpace(v2));
        Assert.NotEqual(v1, v2);
        Assert.Equal("RV task v2", firstBody.GetProperty("title").GetString());

        var stale = await s.Client.PutAsJsonAsync($"/api/v1/tasks/{taskId}", new
        {
            title = "RV stale write",
            notes = (string?)null,
            dueDate = (DateOnly?)null,
            clearDueDate = false,
            priority = (string?)null,
            parentTaskId = (Guid?)null,
            clearParent = false,
            expectedRowVersion = v1
        });
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal("conflict",
            (await stale.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());

        var reload = await s.Client.GetAsync($"/api/v1/cases/{caseId}/tasks?page=1&pageSize=50");
        Assert.Equal(HttpStatusCode.OK, reload.StatusCode);
        var reloaded = (await reload.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("items")[0];
        Assert.Equal("RV task v2", reloaded.GetProperty("title").GetString());
        Assert.Equal("first edit", reloaded.GetProperty("notes").GetString());
        Assert.Equal(v2, reloaded.GetProperty("rowVersion").GetString());
    }

    [Fact]
    public async Task Case_Draft_Concurrent_Race_One_Wins_One_Conflicts_No_Lost_Update()
    {
        // Phase 12 chaos: two writers, same token, truly concurrent (Task.WhenAll on
        // one HttpClient). Exactly one must win; the loser fails closed with 409;
        // the persisted notes must equal the WINNER's value (never a mix, never silent).
        await TestDatabaseSetup.ResetAsync();
        var s = await SeedAsync($"rv-race-{DateTime.UtcNow.Ticks % 100000}");
        var caseId = await CreateDraftCaseAsync(s, "RV-RACE-1");
        var v1 = (await GetCaseAsync(s, caseId)).RowVersion;

        Task<HttpResponseMessage> WriteAsync(string notes) =>
            s.Client.PutAsJsonAsync($"/api/v1/cases/{caseId}/draft", new
            {
                dentistId = (Guid?)null,
                patientRef = "RV-RACE-1",
                priority = "Normal",
                dueDate = (string?)null,
                notes,
                lines = new[] { Line(s.ItemId) },
                expectedRowVersion = v1
            });

        var responses = await Task.WhenAll(WriteAsync("race-writer-A"), WriteAsync("race-writer-B"));
        var codes = responses.Select(r => r.StatusCode).OrderBy(c => c).ToArray();
        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], codes);

        // The persisted row is exactly one writer's value — never a mix, never silent.
        var (after, v2) = await GetCaseAsync(s, caseId);
        Assert.NotEqual(v1, v2);
        var notes = after.GetProperty("notes").GetString();
        Assert.True(notes is "race-writer-A" or "race-writer-B", $"unexpected notes: {notes}");
    }
}
