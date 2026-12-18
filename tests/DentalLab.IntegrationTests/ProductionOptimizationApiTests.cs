// Module 05 API surface checks: route mapping, authentication, problem
// responses, run enqueue + background execution contract and planning reads.

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using DentalLab.Application.Scheduling;
using DentalLab.Domain.Scheduling;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class ProductionOptimizationApiTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private readonly ApiFactory _factory;

    public ProductionOptimizationApiTests(ApiFactory factory, TestDatabase database)
    {
        _factory = factory;
        _ = database;
    }

    private async Task<(HttpClient Client, Guid OrgId)> OwnerAsync()
    {
        var client = _factory.CreateClient();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var email = $"advapi{suffix}@optimization.test";
        var user = $"advapi{suffix}";
        var reg = await client.PostAsJsonAsync("/api/v1/auth/register",
            new { userName = user, email, password = Pw });
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);
        var userId = (await reg.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("userId").GetGuid();
        var confirm = await client.PostAsJsonAsync("/api/v1/auth/email/confirm",
            new { userId = userId.ToString(), token = _factory.MailBox.GetToken("confirm", email) });
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);
        var login = await client.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = user, password = Pw });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var token = (await login.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("tokens").GetProperty("accessToken").GetString();
        using var orgClient = _factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        orgClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var org = await orgClient.PostAsJsonAsync("/api/v1/orgs", new { legalName = "API Opt Lab", timeZone = "UTC" });
        Assert.Equal(HttpStatusCode.Created, org.StatusCode);
        var orgId = (await org.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("orgId").GetGuid();
        var loginOrg = await client.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = user, password = Pw, organizationId = orgId });
        Assert.Equal(HttpStatusCode.OK, loginOrg.StatusCode);
        var orgToken = (await loginOrg.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("tokens").GetProperty("accessToken").GetString();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", orgToken);
        return (client, orgId);
    }

    [Fact]
    public async Task New_routes_require_authentication()
    {
        await TestDatabaseSetup.ResetAsync();
        var anon = _factory.CreateClient();
        var org = Guid.NewGuid();
        var paths = new (HttpMethod Method, string Url)[]
        {
            (HttpMethod.Get, $"/api/v1/orgs/{org}/production/planning/overview"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/production/planning/backlog"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/production/planning/resources"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/production/planning/capacity"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/production/planning/insights"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/production/routings"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/production/calendars"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/production/optimization-runs"),
            (HttpMethod.Post, $"/api/v1/orgs/{org}/production/optimization-runs"),
            (HttpMethod.Post, $"/api/v1/orgs/{org}/production/simulations"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/production/schedules/proposals/{Guid.NewGuid()}"),
            (HttpMethod.Post, $"/api/v1/orgs/{org}/production/planning/tasks/{Guid.NewGuid()}/hold")
        };
        foreach (var (method, url) in paths)
        {
            using var request = new HttpRequestMessage(method, url);
            if (method == HttpMethod.Post) request.Content = JsonContent.Create(new { });
            using var response = await anon.SendAsync(request);
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
    }

    [Fact]
    public async Task Owner_can_read_planning_and_run_background_job_contract_holds()
    {
        await TestDatabaseSetup.ResetAsync();
        var (client, orgId) = await OwnerAsync();

        var overview = await client.GetAsync($"/api/v1/orgs/{orgId}/production/planning/overview");
        Assert.Equal(HttpStatusCode.OK, overview.StatusCode);
        var overviewJson = await overview.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(orgId, overviewJson.GetProperty("orgId").GetGuid());
        Assert.Equal(0, overviewJson.GetProperty("openTasks").GetInt32());
        Assert.Equal(JsonValueKind.Null, overviewJson.GetProperty("activeScheduleRunId").ValueKind);

        var routings = await client.GetAsync($"/api/v1/orgs/{orgId}/production/routings");
        Assert.Equal(HttpStatusCode.OK, routings.StatusCode);
        Assert.Equal(JsonValueKind.Array, (await routings.Content.ReadFromJsonAsync<JsonElement>()).ValueKind);

        var badCalendar = await client.PostAsJsonAsync($"/api/v1/orgs/{orgId}/production/calendars", new
        {
            scopeKind = "NotAScope", name = "Bad", timeZoneId = "UTC",
            shifts = Array.Empty<object>(), exceptions = Array.Empty<object>()
        });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, badCalendar.StatusCode);
        var problem = await badCalendar.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("validation", problem.GetProperty("code").GetString());

        var created = await client.PostAsJsonAsync($"/api/v1/orgs/{orgId}/production/optimization-runs", new
        {
            horizonDays = 2, priorityPolicy = "DueDateFirst", idempotencyKey = "api-no-tasks"
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var run = await created.Content.ReadFromJsonAsync<JsonElement>();
        var runId = run.GetProperty("runId").GetGuid();
        Assert.Equal(OptimizationRunStatuses.Queued, run.GetProperty("status").GetString());
        Assert.Equal(ProductionOptimizationEngine.AlgorithmVersion, run.GetProperty("algorithmVersion").GetString());

        using (var scope = _factory.Services.CreateScope())
        {
            var executed = await scope.ServiceProvider.GetRequiredService<ProductionOptimizationExecutor>()
                .ExecuteRunAsync(orgId, runId);
            Assert.True(executed.IsSuccess, executed.Error?.ToString());
        }
        var after = await client.GetAsync($"/api/v1/orgs/{orgId}/production/optimization-runs/{runId}");
        Assert.Equal(HttpStatusCode.OK, after.StatusCode);
        var afterJson = await after.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(OptimizationRunStatuses.Failed, afterJson.GetProperty("status").GetString());
        Assert.Equal("no-tasks", afterJson.GetProperty("errorCode").GetString());
        var result = await client.GetAsync($"/api/v1/orgs/{orgId}/production/optimization-runs/{runId}/result");
        Assert.Equal(HttpStatusCode.OK, result.StatusCode);
        var resultJson = await result.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("no-tasks", resultJson.GetProperty("errorCode").GetString());
        Assert.Equal(JsonValueKind.Object, resultJson.GetProperty("result").ValueKind);

        var simulations = await client.GetAsync($"/api/v1/orgs/{orgId}/production/simulations");
        Assert.Equal(HttpStatusCode.OK, simulations.StatusCode);
        var calendars = await client.GetAsync($"/api/v1/orgs/{orgId}/production/calendars");
        Assert.Equal(HttpStatusCode.OK, calendars.StatusCode);
        var capacity = await client.GetAsync($"/api/v1/orgs/{orgId}/production/planning/capacity?fromUtc={Uri.EscapeDataString(DateTimeOffset.UtcNow.ToString("O"))}&toUtc={Uri.EscapeDataString(DateTimeOffset.UtcNow.AddDays(2).ToString("O"))}");
        Assert.Equal(HttpStatusCode.OK, capacity.StatusCode);
        var insights = await client.GetAsync($"/api/v1/orgs/{orgId}/production/planning/insights");
        Assert.Equal(HttpStatusCode.OK, insights.StatusCode);
    }
}
