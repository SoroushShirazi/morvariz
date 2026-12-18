// Module 07 API surface checks: authentication, tenant isolation, validation,
// versioned template/plan lifecycle and immutable published versions.

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using DentalLab.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class AdvancedQualityApiTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private readonly ApiFactory _factory;

    public AdvancedQualityApiTests(ApiFactory factory, TestDatabase database)
    {
        _factory = factory;
        _ = database;
    }

    private async Task<(HttpClient Client, Guid OrgId, Guid UserId)> OwnerAsync(string label = "aqapi")
    {
        var client = _factory.CreateClient();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var email = $"{label}{suffix}@quality.test";
        var user = $"{label}{suffix}";
        var reg = await client.PostAsJsonAsync("/api/v1/auth/register", new { userName = user, email, password = Pw });
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);
        var userId = (await reg.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("userId").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/v1/auth/email/confirm",
            new { userId = userId.ToString(), token = _factory.MailBox.GetToken("confirm", email) })).StatusCode);
        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { userOrEmail = user, password = Pw });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var token = (await login.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("tokens").GetProperty("accessToken").GetString();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var org = await client.PostAsJsonAsync("/api/v1/orgs", new { legalName = $"Advanced Quality API Lab {suffix}", timeZone = "UTC" });
        Assert.Equal(HttpStatusCode.Created, org.StatusCode);
        var orgId = (await org.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("orgId").GetGuid();
        client.DefaultRequestHeaders.Authorization = null;
        var loginOrg = await client.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = user, password = Pw, organizationId = orgId });
        Assert.Equal(HttpStatusCode.OK, loginOrg.StatusCode);
        var orgToken = (await loginOrg.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("tokens").GetProperty("accessToken").GetString();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", orgToken);
        return (client, orgId, userId);
    }

    [Fact]
    public async Task Advanced_quality_routes_require_authentication()
    {
        await TestDatabaseSetup.ResetAsync();
        var anon = _factory.CreateClient();
        var org = Guid.NewGuid();
        var paths = new (HttpMethod Method, string Url)[]
        {
            (HttpMethod.Get, $"/api/v1/orgs/{org}/quality/settings"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/quality/stages"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/quality/plan-templates"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/quality/plans"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/quality/plan-inspections"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/quality/plan-nonconformances"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/quality/plan-holds"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/quality/releases"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/quality/analytics"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/quality/overview"),
        };
        foreach (var (method, url) in paths)
        {
            using var request = new HttpRequestMessage(method, url);
            using var response = await anon.SendAsync(request);
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
    }

    [Fact]
    public async Task Owner_publishes_versioned_template_and_plan_and_cross_org_is_isolated()
    {
        await TestDatabaseSetup.ResetAsync();
        var (client, orgId, _) = await OwnerAsync();

        var settings = await client.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{orgId}/quality/settings");
        Assert.False(settings.GetProperty("requirePublishedPlanForAcceptedCases").GetBoolean());

        var badSchema = await client.PostAsJsonAsync($"/api/v1/orgs/{orgId}/quality/plan-templates/validate",
            new { schema = new { sections = Array.Empty<object>() } });
        Assert.Equal(HttpStatusCode.OK, badSchema.StatusCode);
        Assert.False((await badSchema.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("valid").GetBoolean());

        var invalidCreate = await client.PostAsJsonAsync($"/api/v1/orgs/{orgId}/quality/plan-templates", new
        {
            code = "BAD-T", name = "Bad template", schema = new { sections = Array.Empty<object>() }
        });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, invalidCreate.StatusCode);

        var stage = await client.PostAsJsonAsync($"/api/v1/orgs/{orgId}/quality/stages", new
        {
            code = "FINAL", name = "Final inspection", sequence = 1, gateBehavior = "BeforeRelease",
            isMandatory = true, requiresApproval = false, isActive = true
        });
        Assert.Equal(HttpStatusCode.Created, stage.StatusCode);

        var schema = new
        {
            sections = new[]
            {
                new
                {
                    id = "dimensional", title = "Dimensional", order = 0,
                    fields = new[]
                    {
                        new
                        {
                            id = "f-margin", code = "margin", label = "Margin fit", type = "NumericMeasurement",
                            required = true, unit = "mm", target = 10m, tolerance = 0.05m, precision = 3,
                            criticality = "Major", failureCategory = "DimensionalDeviation",
                            evidenceRule = "Always", allowConditional = false, allowNa = false
                        }
                    }
                }
            },
            reviewRequired = false
        };
        var createdTemplate = await client.PostAsJsonAsync($"/api/v1/orgs/{orgId}/quality/plan-templates", new
        {
            code = "API-DIM", name = "API dimensional", description = "API template", category = "Dimensional",
            schema, changeReason = "Initial API version"
        });
        Assert.Equal(HttpStatusCode.Created, createdTemplate.StatusCode);
        var templateJson = await createdTemplate.Content.ReadFromJsonAsync<JsonElement>();
        var templateId = templateJson.GetProperty("templateId").GetGuid();
        var templateVersionId = templateJson.GetProperty("currentVersion").GetProperty("templateVersionId").GetGuid();

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync(
            $"/api/v1/orgs/{orgId}/quality/plan-templates/{templateId}/submit", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync(
            $"/api/v1/orgs/{orgId}/quality/plan-templates/{templateId}/approve", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync(
            $"/api/v1/orgs/{orgId}/quality/plan-templates/{templateId}/publish", null)).StatusCode);

        var editPublished = await client.PutAsJsonAsync($"/api/v1/orgs/{orgId}/quality/plan-templates/{templateId}/draft", new
        {
            name = "API dimensional", description = "edit", category = "Dimensional", schema,
            changeReason = "should fail", expectedRowVersion = templateJson.GetProperty("rowVersion").GetString()
        });
        Assert.Equal(HttpStatusCode.Conflict, editPublished.StatusCode);

        var createdPlan = await client.PostAsJsonAsync($"/api/v1/orgs/{orgId}/quality/plans", new
        {
            code = "API-PLAN", name = "API crown plan", description = "API plan", ownerMembershipId = (Guid?)null,
            definition = new
            {
                priority = 10, isMandatory = true, allowConditionalAcceptance = false,
                effectiveFromUtc = (DateTimeOffset?)null, effectiveToUtc = (DateTimeOffset?)null,
                changeReason = "Initial API plan",
                stages = new[]
                {
                    new { stageCode = "FINAL", templateVersionId, mandatory = true, requiresReview = false, gateBehavior = "BeforeRelease" }
                },
                rules = new[] { new { ruleKind = "ProductCategory", matchValue = "Crown", matchId = (Guid?)null } }
            }
        });
        Assert.Equal(HttpStatusCode.Created, createdPlan.StatusCode);
        var planJson = await createdPlan.Content.ReadFromJsonAsync<JsonElement>();
        var planId = planJson.GetProperty("planId").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/v1/orgs/{orgId}/quality/plans/{planId}/submit", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/v1/orgs/{orgId}/quality/plans/{planId}/approve", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/v1/orgs/{orgId}/quality/plans/{planId}/publish", null)).StatusCode);

        var plans = await client.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{orgId}/quality/plans");
        Assert.Equal(1, plans.GetArrayLength());
        Assert.Equal("Published", plans[0].GetProperty("status").GetString());
        var templates = await client.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{orgId}/quality/plan-templates");
        Assert.Equal(1, templates.GetArrayLength());

        var overview = await client.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{orgId}/quality/overview");
        Assert.Equal(1, overview.GetProperty("publishedPlans").GetInt32());
        Assert.Equal(1, overview.GetProperty("publishedTemplates").GetInt32());
        var analytics = await client.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{orgId}/quality/analytics");
        Assert.True(analytics.GetProperty("metrics").GetArrayLength() > 0);

        // Second organization cannot read the first organization through its own token/path.
        var (clientB, orgB, _) = await OwnerAsync("aqapib");
        var cross = await clientB.GetAsync($"/api/v1/orgs/{orgId}/quality/plans");
        Assert.Equal(HttpStatusCode.Forbidden, cross.StatusCode);
        var ownB = await clientB.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{orgB}/quality/plans");
        Assert.Equal(0, ownB.GetArrayLength());
    }
}
