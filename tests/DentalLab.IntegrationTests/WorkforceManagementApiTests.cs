// Module 06 API surface checks: authentication, authorization, validation,
// organization isolation, private document upload/download and maintenance job.

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using DentalLab.Application.Workforce;
using DentalLab.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class WorkforceManagementApiTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private readonly ApiFactory _factory;

    public WorkforceManagementApiTests(ApiFactory factory, TestDatabase database)
    {
        _factory = factory;
        _ = database;
    }

    private async Task<(HttpClient Client, Guid OrgId, Guid UserId, Guid MembershipId)> OwnerAsync(string label = "wfapi")
    {
        var client = _factory.CreateClient();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var email = $"{label}{suffix}@workforce.test";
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
        using var orgClient = _factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        orgClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var org = await orgClient.PostAsJsonAsync("/api/v1/orgs", new { legalName = $"Workforce API Lab {suffix}", timeZone = "UTC" });
        Assert.Equal(HttpStatusCode.Created, org.StatusCode);
        var orgId = (await org.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("orgId").GetGuid();
        var loginOrg = await client.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = user, password = Pw, organizationId = orgId });
        Assert.Equal(HttpStatusCode.OK, loginOrg.StatusCode);
        var orgToken = (await loginOrg.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("tokens").GetProperty("accessToken").GetString();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", orgToken);
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
        var membershipId = await db.Memberships.IgnoreQueryFilters()
            .Where(m => m.OrgId == orgId && m.UserId == userId).Select(m => m.MembershipId).FirstAsync();
        return (client, orgId, userId, membershipId);
    }

    [Fact]
    public async Task New_workforce_routes_require_authentication()
    {
        await TestDatabaseSetup.ResetAsync();
        var anon = _factory.CreateClient();
        var org = Guid.NewGuid();
        var paths = new (HttpMethod Method, string Url)[]
        {
            (HttpMethod.Get, $"/api/v1/orgs/{org}/workforce/overview"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/workforce/technicians"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/workforce/skills"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/workforce/skill-matrix"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/workforce/capacity"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/workforce/coverage"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/workforce/certifications"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/workforce/availability/board"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/workforce/development-plans"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/workforce/schedule-revalidations"),
            (HttpMethod.Post, $"/api/v1/orgs/{org}/workforce/eligibility/evaluate"),
            (HttpMethod.Post, $"/api/v1/orgs/{org}/workforce/maintenance/scan")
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
    public async Task Owner_can_use_dashboard_catalog_documents_and_cross_org_is_isolated()
    {
        await TestDatabaseSetup.ResetAsync();
        var (client, orgId, _, membershipId) = await OwnerAsync();
        var createdSkill = await client.PostAsJsonAsync($"/api/v1/orgs/{orgId}/workforce/skills", new
        {
            name = "API Milling Skill", code = "API-MILL", description = "API created skill",
            defaultAssessmentMethod = "Practical", defaultValidityDays = 365
        });
        Assert.Equal(HttpStatusCode.Created, createdSkill.StatusCode);
        var skillJson = await createdSkill.Content.ReadFromJsonAsync<JsonElement>();
        var skillId = skillJson.GetProperty("skillId").GetGuid();
        Assert.Equal("API-MILL", skillJson.GetProperty("code").GetString());

        var skills = await client.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{orgId}/workforce/skills");
        Assert.Equal(1, skills.GetArrayLength());
        var frameworks = await client.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{orgId}/workforce/proficiency-frameworks");
        Assert.True(frameworks.GetArrayLength() >= 1);
        Assert.Equal("STANDARD", frameworks[0].GetProperty("code").GetString());
        Assert.Equal(5, frameworks[0].GetProperty("levels").GetArrayLength());

        var overview = await client.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{orgId}/workforce/overview");
        Assert.True(overview.TryGetProperty("activeTechnicians", out _));
        Assert.Equal(JsonValueKind.Array, overview.GetProperty("sourceWarnings").ValueKind);
        var technicians = await client.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{orgId}/workforce/technicians");
        Assert.Equal(membershipId, technicians.GetProperty("items")[0].GetProperty("membershipId").GetGuid());
        var matrix = await client.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{orgId}/workforce/skill-matrix");
        Assert.True(matrix.TryGetProperty("columns", out _));
        var capacity = await client.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{orgId}/workforce/capacity");
        Assert.True(capacity.TryGetProperty("totals", out _));
        var coverage = await client.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{orgId}/workforce/coverage");
        Assert.True(coverage.TryGetProperty("overallRisk", out _));

        // Validation errors surface as 422 with stable code.
        var badRequirement = await client.PostAsJsonAsync($"/api/v1/orgs/{orgId}/workforce/requirements", new
        {
            name = "X", mode = "All", skills = Array.Empty<object>()
        });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, badRequirement.StatusCode);
        var problem = await badRequirement.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("validation", problem.GetProperty("code").GetString());

        // Private document upload/download and no storage key leak.
        var pdfBytes = Encoding.ASCII.GetBytes("%PDF-1.4\n1 0 obj\n<<>>\nendobj\ntrailer\n<<>>\n%%EOF");
        using var form = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(pdfBytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        form.Add(fileContent, "file", "certificate.pdf");
        form.Add(new StringContent("Certificate"), "kind");
        using var uploadReq = new HttpRequestMessage(HttpMethod.Post,
            $"/api/v1/orgs/{orgId}/workforce/technicians/{membershipId}/documents") { Content = form };
        var upload = await client.SendAsync(uploadReq);
        Assert.Equal(HttpStatusCode.Created, upload.StatusCode);
        var docJson = await upload.Content.ReadFromJsonAsync<JsonElement>();
        var docId = docJson.GetProperty("documentId").GetGuid();
        Assert.False(docJson.TryGetProperty("storageKey", out _));
        Assert.Equal(pdfBytes.Length, docJson.GetProperty("sizeBytes").GetInt64());
        var download = await client.GetAsync($"/api/v1/orgs/{orgId}/workforce/documents/{docId}/download");
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal("application/pdf", download.Content.Headers.ContentType!.MediaType);
        var downloadedBytes = await download.Content.ReadAsByteArrayAsync();
        Assert.Equal(pdfBytes, downloadedBytes);

        // Maintenance scan endpoint works and scan-job enqueues durable job.
        var scan = await client.PostAsync($"/api/v1/orgs/{orgId}/workforce/maintenance/scan", null);
        Assert.Equal(HttpStatusCode.OK, scan.StatusCode);
        var scanJson = await scan.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(scanJson.TryGetProperty("certificationsExpired", out _));
        var scanJob = await client.PostAsync($"/api/v1/orgs/{orgId}/workforce/maintenance/scan-job", null);
        Assert.Equal(HttpStatusCode.Accepted, scanJob.StatusCode);
        var jobJson = await scanJob.Content.ReadFromJsonAsync<JsonElement>();
        Assert.NotEqual(Guid.Empty, jobJson.GetProperty("jobId").GetGuid());

        // Second organization cannot read the first organization through its own token or route.
        var (clientB, orgB, _, _) = await OwnerAsync("wfapib");
        var crossWithOwnOrgPath = await clientB.GetAsync($"/api/v1/orgs/{orgId}/workforce/overview");
        Assert.Equal(HttpStatusCode.Forbidden, crossWithOwnOrgPath.StatusCode);
        var crossWithOwnPath = await clientB.GetAsync(
            $"/api/v1/orgs/{orgB}/workforce/documents/{docId}/download");
        Assert.Equal(HttpStatusCode.NotFound, crossWithOwnPath.StatusCode);
        var skillsB = await clientB.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{orgB}/workforce/skills");
        Assert.Equal(0, skillsB.GetArrayLength());
        _ = skillId;
    }
}
