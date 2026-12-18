// Module 08 API surface checks: authentication, authorization, tenant isolation,
// validation, versioned risk models and representative lifecycle routes.

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class AdvancedCapaApiTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private readonly ApiFactory _factory;

    public AdvancedCapaApiTests(ApiFactory factory, TestDatabase database)
    {
        _factory = factory;
        _ = database;
    }

    private async Task<(HttpClient Client, Guid OrgId, Guid UserId)> OwnerAsync(string label = "capaapi")
    {
        var client = _factory.CreateClient();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var email = $"{label}{suffix}@capa.test";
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
        var org = await client.PostAsJsonAsync("/api/v1/orgs", new { legalName = $"CAPA API Lab {suffix}", timeZone = "UTC" });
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

    private async Task<HttpClient> InviteAsync(Guid orgId, Guid ownerUserId, string suffix, params string[] permissions)
    {
        var email = $"{suffix}-{Guid.NewGuid():N}@capa.test";
        var user = $"i{suffix}{Guid.NewGuid():N}"[..16];
        Guid roleId;
        using (var scope = _factory.Services.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var ms = sp.GetRequiredService<IMembershipStore>();
            var ownerMembership = await ms.FindActiveAsync(ownerUserId, orgId);
            Assert.NotNull(ownerMembership);
            var owner = new MembershipContext(ownerMembership!.UserId, ownerMembership.MembershipId, orgId,
                ownerMembership.BranchId, await ms.IsOwnerAsync(ownerMembership.MembershipId),
                await ms.GetPermissionsAsync(ownerMembership.MembershipId), ownerMembership.TokenVersion);
            var role = await sp.GetRequiredService<RoleService>().CreateAsync(owner, $"API {suffix} {Guid.NewGuid():N}"[..30], permissions);
            Assert.True(role.IsSuccess, role.Error?.Message ?? role.Error?.Code);
            roleId = role.Value;
            var invited = await sp.GetRequiredService<MembershipService>().InviteAsync(owner, email, [roleId]);
            Assert.True(invited.IsSuccess, invited.Error?.Message ?? invited.Error?.Code);
        }
        var client = _factory.CreateClient();
        var accept = await client.PostAsJsonAsync("/api/v1/invitations/accept",
            new { token = _factory.MailBox.GetToken("invite", email), userName = user, password = Pw });
        Assert.True(accept.StatusCode is HttpStatusCode.OK or HttpStatusCode.Created, $"Unexpected invite accept status {accept.StatusCode}: {await accept.Content.ReadAsStringAsync()}");
        var login = await client.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = user, password = Pw, organizationId = orgId });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var token = (await login.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("tokens").GetProperty("accessToken").GetString();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    [Fact]
    public async Task Capa_routes_require_authentication()
    {
        await TestDatabaseSetup.ResetAsync();
        var anon = _factory.CreateClient();
        var org = Guid.NewGuid();
        var paths = new (HttpMethod Method, string Url)[]
        {
            (HttpMethod.Get, $"/api/v1/orgs/{org}/capa/settings"),
            (HttpMethod.Put, $"/api/v1/orgs/{org}/capa/settings"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/capa/classifications"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/capa/risk-models"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/capa/sources"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/capa/"),
            (HttpMethod.Post, $"/api/v1/orgs/{org}/capa/"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/capa/overview"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/capa/analytics/root-causes"),
            (HttpMethod.Post, $"/api/v1/orgs/{org}/capa/maintenance/scan"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/capa/{Guid.NewGuid()}"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/capa/{Guid.NewGuid()}/closure-readiness"),
            (HttpMethod.Post, $"/api/v1/orgs/{org}/capa/{Guid.NewGuid()}/reopen"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/capa/actions/{Guid.NewGuid()}"),
        };
        foreach (var (method, url) in paths)
        {
            using var request = new HttpRequestMessage(method, url);
            using var response = await anon.SendAsync(request);
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
    }

    [Fact]
    public async Task Owner_lifecycle_risk_model_versioning_validation_permissions_and_tenant_isolation()
    {
        await TestDatabaseSetup.ResetAsync();
        var (client, orgId, userId) = await OwnerAsync();
        Guid ownerMembershipId;
        using (var scope = _factory.Services.CreateScope())
        {
            var ms = scope.ServiceProvider.GetRequiredService<IMembershipStore>();
            var membership = await ms.FindActiveAsync(userId, orgId);
            Assert.NotNull(membership);
            ownerMembershipId = membership!.MembershipId;
        }

        var classifications = await client.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{orgId}/capa/classifications");
        Assert.True(classifications.GetArrayLength() >= 10);
        var models = await client.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{orgId}/capa/risk-models");
        Assert.True(models.GetArrayLength() >= 2);

        var badModel = await client.PostAsJsonAsync($"/api/v1/orgs/{orgId}/capa/risk-models", new
        {
            code = "bad-matrix", name = "Bad matrix", description = "Invalid", method = "RiskMatrix",
            configuration = new
            {
                dimensions = new[]
                {
                    new { code = "severity", label = "Severity", scale = new[] { new { code = "Low", label = "Low", ordinal = 1 } } },
                    new { code = "likelihood", label = "Likelihood", scale = new[] { new { code = "Rare", label = "Rare", ordinal = 1 } } }
                },
                thresholds = new[] { new { category = "Low", minScore = 1m, maxScore = 10m } }
            },
            limitations = "Test"
        });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, badModel.StatusCode);

        var createdModel = await client.PostAsJsonAsync($"/api/v1/orgs/{orgId}/capa/risk-models", new
        {
            code = "api-qual", name = "API qualitative", description = "Custom API model", method = "Qualitative",
            configuration = new
            {
                dimensions = new[]
                {
                    new { code = "rating", label = "Risk rating", scale = new[] { new { code = "Low", label = "Low", ordinal = 1 }, new { code = "High", label = "High", ordinal = 2 } } }
                },
                thresholds = Array.Empty<object>()
            },
            limitations = "Qualitative classification only."
        });
        Assert.Equal(HttpStatusCode.Created, createdModel.StatusCode);
        var modelJson = await createdModel.Content.ReadFromJsonAsync<JsonElement>();
        var modelId = modelJson.GetProperty("riskModelId").GetGuid();
        Assert.False(modelJson.GetProperty("isActive").GetBoolean());
        var approveV1 = await client.PostAsync($"/api/v1/orgs/{orgId}/capa/risk-models/{modelId}/approve", null);
        Assert.Equal(HttpStatusCode.OK, approveV1.StatusCode);
        var updatedModel = await client.PutAsJsonAsync($"/api/v1/orgs/{orgId}/capa/risk-models/{modelId}", new
        {
            code = "api-qual", name = "API qualitative v2", description = "Updated methodology", method = "Qualitative",
            configuration = new
            {
                dimensions = new[]
                {
                    new { code = "rating", label = "Risk rating", scale = new[] { new { code = "Low", label = "Low", ordinal = 1 }, new { code = "High", label = "High", ordinal = 2 } } }
                },
                thresholds = Array.Empty<object>()
            },
            limitations = "Qualitative version 2."
        });
        Assert.Equal(HttpStatusCode.OK, updatedModel.StatusCode);
        var updatedJson = await updatedModel.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, updatedJson.GetProperty("version").GetInt32());
        var v2Id = updatedJson.GetProperty("riskModelId").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/v1/orgs/{orgId}/capa/risk-models/{v2Id}/approve", null)).StatusCode);
        var allModels = await client.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{orgId}/capa/risk-models");
        var versions = allModels.EnumerateArray().Where(m => m.GetProperty("code").GetString() == "api-qual").OrderBy(m => m.GetProperty("version").GetInt32()).ToList();
        Assert.Equal(2, versions.Count);
        Assert.False(versions[0].GetProperty("isActive").GetBoolean());
        Assert.True(versions[1].GetProperty("isActive").GetBoolean());

        var invalidCapa = await client.PostAsJsonAsync($"/api/v1/orgs/{orgId}/capa/", new
        {
            title = "x", classificationCode = "ProductQuality", ownerMembershipId = ownerMembershipId, targetCompletionDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(10)).ToString("yyyy-MM-dd")
        });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, invalidCapa.StatusCode);

        var createdCapa = await client.PostAsJsonAsync($"/api/v1/orgs/{orgId}/capa/", new
        {
            title = "API CAPA lifecycle test", classificationCode = "ProductQuality", ownerMembershipId = ownerMembershipId,
            responsibleManagerMembershipId = ownerMembershipId, priority = "High", priorityReason = "API test priority",
            severity = "Major", visibility = "Internal", targetCompletionDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(20)).ToString("yyyy-MM-dd")
        });
        Assert.Equal(HttpStatusCode.Created, createdCapa.StatusCode);
        var capaJson = await createdCapa.Content.ReadFromJsonAsync<JsonElement>();
        var capaId = capaJson.GetProperty("capaId").GetGuid();
        Assert.StartsWith("CAPA-", capaJson.GetProperty("reference").GetString());
        var noSlashList = await client.GetAsync($"/api/v1/orgs/{orgId}/capa?page=1&pageSize=5");
        Assert.Equal(HttpStatusCode.OK, noSlashList.StatusCode);
        var noSlashJson = await noSlashList.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains(noSlashJson.GetProperty("items").EnumerateArray(), i => i.GetProperty("capaId").GetGuid() == capaId);

        var statement = await client.PostAsJsonAsync($"/api/v1/orgs/{orgId}/capa/{capaId}/problem-statement", new
        {
            whatHappened = "A dimensional deviation was observed on two crowns in one production batch.",
            expectedOutcome = "All crowns meet tolerance.", actualOutcome = "Two crowns exceeded tolerance.",
            detectedWhere = "Final inspection", detectionMethod = "Measurement review", productProcessInvolved = "Crown milling",
            supportingRecords = "Inspection record", isConfirmed = true, confirmationNotes = "Confirmed by recheck",
            immediateImpact = "Rework required; release held."
        });
        Assert.Equal(HttpStatusCode.OK, statement.StatusCode);
        var source = await client.PostAsJsonAsync($"/api/v1/orgs/{orgId}/capa/{capaId}/sources", new
        {
            sourceType = "Management", relationship = "Primary", rationale = "Management-identified recurring quality problem.",
            manualReference = "MGMT-API-1", manualTitle = "Management review finding", manualSummary = "Recurring dimensional issue observed in review.",
            category = "ProductQuality", severity = "Major"
        });
        Assert.Equal(HttpStatusCode.Created, source.StatusCode);
        var detail = await client.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{orgId}/capa/{capaId}");
        var rv = detail.GetProperty("rowVersion").GetString();
        var submitted = await client.PostAsync($"/api/v1/orgs/{orgId}/capa/{capaId}/submit?expectedRowVersion={Uri.EscapeDataString(rv!)}", null);
        Assert.Equal(HttpStatusCode.OK, submitted.StatusCode);
        var submittedJson = await submitted.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Submitted", submittedJson.GetProperty("status").GetString());
        rv = submittedJson.GetProperty("rowVersion").GetString();
        var started = await client.PostAsJsonAsync($"/api/v1/orgs/{orgId}/capa/{capaId}/start-review", new { reason = "Begin initial review", expectedRowVersion = rv });
        Assert.Equal(HttpStatusCode.OK, started.StatusCode);
        var startedJson = await started.Content.ReadFromJsonAsync<JsonElement>();
        rv = startedJson.GetProperty("rowVersion").GetString();
        var approved = await client.PostAsJsonAsync($"/api/v1/orgs/{orgId}/capa/{capaId}/approve-problem-statement", new { reason = "Problem confirmed", expectedRowVersion = rv });
        Assert.Equal(HttpStatusCode.OK, approved.StatusCode);

        var riskAssessment = await client.PostAsJsonAsync($"/api/v1/orgs/{orgId}/capa/{capaId}/risk-assessments", new
        {
            riskModelId = v2Id, kind = "Initial", inputs = new Dictionary<string, string> { ["rating"] = "High" },
            rationale = "Custom qualitative risk assessment input.", evidenceIds = Array.Empty<Guid>()
        });
        Assert.Equal(HttpStatusCode.Created, riskAssessment.StatusCode);
        var riskJson = await riskAssessment.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("High", riskJson.GetProperty("category").GetString());
        var riskId = riskJson.GetProperty("assessmentId").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync($"/api/v1/orgs/{orgId}/capa/risk-assessments/{riskId}/submit",
            new { reason = "Submit", expectedRowVersion = riskJson.GetProperty("rowVersion").GetString() })).StatusCode);
        var risks = await client.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{orgId}/capa/{capaId}/risk-assessments");
        Assert.Equal("Submitted", risks[0].GetProperty("status").GetString());

        var overview = await client.GetAsync($"/api/v1/orgs/{orgId}/capa/overview");
        Assert.Equal(HttpStatusCode.OK, overview.StatusCode);
        var analytics = await client.GetAsync($"/api/v1/orgs/{orgId}/capa/analytics/root-causes");
        Assert.Equal(HttpStatusCode.OK, analytics.StatusCode);
        var sources = await client.GetAsync($"/api/v1/orgs/{orgId}/capa/sources?sourceType=QualityPlanNonconformance");
        Assert.Equal(HttpStatusCode.OK, sources.StatusCode);

        // Permission boundary: read-only member cannot mutate or read analytics.
        var reader = await InviteAsync(orgId, userId, "reader", "capa.read");
        Assert.Equal(HttpStatusCode.OK, (await reader.GetAsync($"/api/v1/orgs/{orgId}/capa/")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await reader.GetAsync($"/api/v1/orgs/{orgId}/capa/settings")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.GetAsync($"/api/v1/orgs/{orgId}/capa/overview")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.PostAsJsonAsync($"/api/v1/orgs/{orgId}/capa/", new { title = "Should fail", classificationCode = "ProductQuality" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.PutAsJsonAsync($"/api/v1/orgs/{orgId}/capa/settings", new { enabled = false })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.PostAsync($"/api/v1/orgs/{orgId}/capa/maintenance/scan", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.PostAsJsonAsync($"/api/v1/orgs/{orgId}/capa/{capaId}/reopen", new { reason = "No permission" })).StatusCode);

        // Cross-organization isolation through direct API calls.
        var (clientB, orgB, _) = await OwnerAsync("capaapib");
        Assert.Equal(HttpStatusCode.Forbidden, (await clientB.GetAsync($"/api/v1/orgs/{orgId}/capa/")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await clientB.GetAsync($"/api/v1/orgs/{orgId}/capa/{capaId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await clientB.GetAsync($"/api/v1/orgs/{orgId}/capa/overview")).StatusCode);
        var foreign = await clientB.GetAsync($"/api/v1/orgs/{orgB}/capa/{capaId}");
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        var ownB = await clientB.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{orgB}/capa/");
        Assert.Equal(0, ownB.GetProperty("total").GetInt32());
    }
}
