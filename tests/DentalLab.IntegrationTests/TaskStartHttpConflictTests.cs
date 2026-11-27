// Batch65: endpoint-level HTTP conflict verification for Task Start (ApiFactory pipeline).
// Service-level concurrency is proven in TaskStartConcurrencyTests; this file proves the
// HTTP mapping: second start -> 409 problem+json code "conflict", no duplicate transition.
// No product code touched. Isolated Test DB via ApiFactory + TestDatabase fixture.

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class TaskStartHttpConflictTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private readonly ApiFactory _factory;

    public TaskStartHttpConflictTests(ApiFactory factory, TestDatabase database)
    {
        _factory = factory;
        _ = database;
    }

    private HttpClient Anonymous => _factory.CreateClient();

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

    private async Task<(HttpClient Client, JsonElement Body)> LoginAsync(string userOrEmail, Guid? orgId = null)
    {
        var client = _factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail, password = Pw, organizationId = orgId });
        login.EnsureSuccessStatusCode();
        var body = await login.Content.ReadFromJsonAsync<JsonElement>();
        var token = body.GetProperty("tokens").GetProperty("accessToken").GetString()!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return (client, body);
    }

    [Fact]
    public async Task Second_Start_Returns_409_Conflict_Over_Http_With_No_Duplicate_Transition()
    {
        await TestDatabaseSetup.ResetAsync();
        var tag = $"http{DateTime.UtcNow.Ticks % 100000}";
        var anon = Anonymous;
        await RegisterConfirmAsync(anon, $"h{tag}", $"h{tag}@lab.test");
        var (memberless, _) = await LoginAsync($"h{tag}@lab.test");
        var created = await memberless.PostAsJsonAsync("/api/v1/orgs",
            new { legalName = $"Http Lab {tag}", timeZone = "UTC" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var orgId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("orgId").GetGuid();
        var (authed, boundBody) = await LoginAsync($"h{tag}@lab.test", orgId);
        Assert.False(boundBody.GetProperty("requiresSelection").GetBoolean());
        var membershipId = boundBody.GetProperty("memberships")[0].GetProperty("membershipId").GetGuid();

        var clinic = await authed.PostAsJsonAsync($"/api/v1/orgs/{orgId}/clinics",
            new { name = $"Http Clinic {tag}", contactName = (string?)null, email = (string?)null, phone = (string?)null, address = (string?)null, preferences = (string?)null, contactConsent = true, preferredChannel = (string?)null });
        Assert.Equal(HttpStatusCode.Created, clinic.StatusCode);
        var clinicId = (await clinic.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("clinicId").GetGuid();
        var item = await authed.PostAsJsonAsync($"/api/v1/orgs/{orgId}/catalog/items",
            new { code = $"HT{tag}", name = "Http Crown", category = "Crown", unit = "unit", basePrice = 50m, currency = "USD", description = (string?)null });
        Assert.Equal(HttpStatusCode.Created, item.StatusCode);
        var itemId = (await item.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("itemId").GetGuid();
        var createdCase = await authed.PostAsJsonAsync($"/api/v1/orgs/{orgId}/cases",
            new { clinicId, dentistId = (Guid?)null, patientRef = $"HTTP-{tag}", priority = "Normal", dueDate = (string?)null, notes = (string?)null, lines = new[] { new { catalogItemId = itemId, tooth = "11", shade = "A2", material = "Zirconia", quantity = 1, notes = (string?)null } } });
        Assert.Equal(HttpStatusCode.Created, createdCase.StatusCode);
        var caseId = (await createdCase.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("caseId").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await authed.PostAsync($"/api/v1/cases/{caseId}/submit", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await authed.PostAsync($"/api/v1/cases/{caseId}/accept", null)).StatusCode);

        var newTask = await authed.PostAsJsonAsync($"/api/v1/cases/{caseId}/tasks",
            new { title = "Http race task", notes = (string?)null, assignedMembershipId = (Guid?)membershipId, dueDate = (DateOnly?)null, requiredSkillId = (Guid?)null, priority = (string?)null });
        Assert.Equal(HttpStatusCode.Created, newTask.StatusCode);
        var taskId = (await newTask.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("taskId").GetGuid();

        using var first = await authed.PostAsync($"/api/v1/tasks/{taskId}/start", null);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal("InProgress", (await first.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());

        using var second = await authed.PostAsync($"/api/v1/tasks/{taskId}/start", null);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        var problem = await second.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("conflict", problem.GetProperty("code").GetString());

        var list = await authed.GetAsync($"/api/v1/cases/{caseId}/tasks?page=1&pageSize=50");
        list.EnsureSuccessStatusCode();
        var page = await list.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, page.GetProperty("total").GetInt32());
        Assert.Equal("InProgress", page.GetProperty("items")[0].GetProperty("status").GetString());
    }
}
