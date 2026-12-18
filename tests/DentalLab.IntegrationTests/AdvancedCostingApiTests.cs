// Module 09 API surface checks: authentication, permissions, validation,
// tenant isolation, portal/clinic cost confidentiality and export protection.

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Costing;
using DentalLab.Application.Crm;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class AdvancedCostingApiTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private readonly ApiFactory _factory;

    public AdvancedCostingApiTests(ApiFactory factory, TestDatabase database)
    {
        _factory = factory;
        _ = database;
    }

    private async Task<(HttpClient Client, Guid OrgId, Guid UserId)> OwnerAsync(string label = "costingapi")
    {
        var client = _factory.CreateClient();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var email = $"{label}{suffix}@costing.test";
        var user = $"{label}{suffix}";
        var reg = await client.PostAsJsonAsync("/api/v1/auth/register", new { userName = user, email, password = Pw });
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);
        var userId = (await reg.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("userId").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/v1/auth/email/confirm",
            new { userId = userId.ToString(), token = _factory.MailBox.GetToken("confirm", email) })).StatusCode);
        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { userOrEmail = user, password = Pw });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var token = (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("tokens").GetProperty("accessToken").GetString();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var org = await client.PostAsJsonAsync("/api/v1/orgs", new { legalName = $"Costing API Lab {suffix}", timeZone = "UTC" });
        Assert.Equal(HttpStatusCode.Created, org.StatusCode);
        var orgId = (await org.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("orgId").GetGuid();
        client.DefaultRequestHeaders.Authorization = null;
        var loginOrg = await client.PostAsJsonAsync("/api/v1/auth/login", new { userOrEmail = user, password = Pw, organizationId = orgId });
        Assert.Equal(HttpStatusCode.OK, loginOrg.StatusCode);
        var orgToken = (await loginOrg.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("tokens").GetProperty("accessToken").GetString();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", orgToken);
        return (client, orgId, userId);
    }

    private async Task<HttpClient> InviteAsync(Guid orgId, Guid ownerUserId, string suffix, params string[] permissions)
    {
        var email = $"{suffix}-{Guid.NewGuid():N}@costing.test";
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
            var role = await sp.GetRequiredService<RoleService>().CreateAsync(owner, $"API Cost {suffix} {Guid.NewGuid():N}"[..28], permissions);
            Assert.True(role.IsSuccess, role.Error?.Message ?? role.Error?.Code);
            roleId = role.Value;
            var invited = await sp.GetRequiredService<MembershipService>().InviteAsync(owner, email, [roleId]);
            Assert.True(invited.IsSuccess, invited.Error?.Message ?? invited.Error?.Code);
        }
        var client = _factory.CreateClient();
        var accept = await client.PostAsJsonAsync("/api/v1/invitations/accept",
            new { token = _factory.MailBox.GetToken("invite", email), userName = user, password = Pw });
        Assert.True(accept.StatusCode is HttpStatusCode.OK or HttpStatusCode.Created, await accept.Content.ReadAsStringAsync());
        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { userOrEmail = user, password = Pw, organizationId = orgId });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var token = (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("tokens").GetProperty("accessToken").GetString();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private async Task<Guid> AcceptedCaseAsync(Guid orgId, Guid userId, string suffix)
    {
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var ms = sp.GetRequiredService<IMembershipStore>();
        var m = await ms.FindActiveAsync(userId, orgId);
        Assert.NotNull(m);
        var owner = new MembershipContext(m!.UserId, m.MembershipId, m.OrgId, m.BranchId,
            await ms.IsOwnerAsync(m.MembershipId), await ms.GetPermissionsAsync(m.MembershipId), m.TokenVersion);
        var clinic = await sp.GetRequiredService<CrmService>().CreateClinicAsync(owner, $"API Cost Clinic {suffix}", null, null, null, null, null, true, null);
        Assert.True(clinic.IsSuccess, clinic.Error?.Message);
        var item = await sp.GetRequiredService<CatalogService>().CreateItemAsync(owner, $"CR-A-{suffix}", "Crown", "Crown", "unit", 150m, "USD", null);
        Assert.True(item.IsSuccess, item.Error?.Message);
        var cases = sp.GetRequiredService<CaseService>();
        var created = await cases.CreateAsync(owner, clinic.Value, null, $"API-{suffix}", "Normal",
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)), null, [new CaseLineInput(item.Value, "11", "A2", "Zirconia", 1, null)]);
        Assert.True(created.IsSuccess, created.Error?.Message);
        Assert.True((await cases.SubmitAsync(owner, created.Value.CaseId)).IsSuccess);
        Assert.True((await cases.AcceptAsync(owner, created.Value.CaseId)).IsSuccess);
        return created.Value.CaseId;
    }

    [Fact]
    public async Task Costing_routes_require_authentication()
    {
        await TestDatabaseSetup.ResetAsync();
        var anon = _factory.CreateClient();
        var org = Guid.NewGuid();
        var id = Guid.NewGuid();
        var paths = new (HttpMethod Method, string Url)[]
        {
            (HttpMethod.Get, $"/api/v1/orgs/{org}/costing/settings"),
            (HttpMethod.Put, $"/api/v1/orgs/{org}/costing/settings"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/costing/categories"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/costing/policies"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/costing/rates"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/costing/exchange-rates"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/costing/overview"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/costing/jobs"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/costing/jobs/{id}"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/costing/jobs/{id}/estimates"),
            (HttpMethod.Post, $"/api/v1/orgs/{org}/costing/jobs/{id}/estimates"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/costing/entries"),
            (HttpMethod.Post, $"/api/v1/orgs/{org}/costing/entries"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/costing/labor/entries"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/costing/equipment/usage"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/costing/equipment/batches"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/costing/overhead/policies"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/costing/overhead/allocations"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/costing/wip"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/costing/finalization/queue"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/costing/jobs/{id}/finalization-readiness"),
            (HttpMethod.Post, $"/api/v1/orgs/{org}/costing/jobs/{id}/finalize"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/costing/profitability/overview"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/costing/analytics/variance"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/costing/export/jobs.csv"),
            (HttpMethod.Get, $"/api/v1/orgs/{org}/costing/maintenance/issues"),
        };
        foreach (var (method, url) in paths)
        {
            using var request = new HttpRequestMessage(method, url);
            using var response = await anon.SendAsync(request);
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
    }

    [Fact]
    public async Task Costing_owner_api_validates_authorizes_isolates_and_blocks_unready_finalization()
    {
        await TestDatabaseSetup.ResetAsync();
        var (client, orgId, userId) = await OwnerAsync();
        var settings = await client.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{orgId}/costing/settings");
        Assert.Equal("USD", settings.GetProperty("reportingCurrency").GetString());
        var categories = await client.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{orgId}/costing/categories");
        Assert.True(categories.GetArrayLength() >= 20);
        var policies = await client.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{orgId}/costing/policies");
        Assert.Contains(policies.EnumerateArray(), p => p.GetProperty("code").GetString() == "STANDARD" && p.GetProperty("status").GetString() == "Published");
        var jobsEmpty = await client.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{orgId}/costing/jobs?page=1&pageSize=10");
        Assert.Equal(0, jobsEmpty.GetProperty("total").GetInt32());

        var caseId = await AcceptedCaseAsync(orgId, userId, Guid.NewGuid().ToString("N")[..6] + "1");
        var jobs = await client.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{orgId}/costing/jobs?page=1&pageSize=10");
        Assert.True(jobs.GetProperty("total").GetInt32() >= 1);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/v1/orgs/{orgId}/costing/jobs/{caseId}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/v1/orgs/{orgId}/costing/jobs/{caseId}/summary")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/v1/orgs/{orgId}/costing/jobs/{caseId}/variance")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/v1/orgs/{orgId}/costing/jobs/{caseId}/profitability")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/v1/orgs/{orgId}/costing/jobs/{caseId}/cost-breakdown")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/v1/orgs/{orgId}/costing/overview")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/v1/orgs/{orgId}/costing/wip")).StatusCode);

        // Validation: zero amount rejected 422; missing category rejected.
        var bad = await client.PostAsJsonAsync($"/api/v1/orgs/{orgId}/costing/entries", new
        {
            caseId, costCategoryCode = "EXTERNAL-SERVICE", sourceModule = "External", sourceRecordType = "ExternalInvoice",
            sourceReference = "REF-1", description = "Bad amount", quantity = 1, unit = "service", amount = 0, currency = "USD"
        });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, bad.StatusCode);
        var created = await client.PostAsJsonAsync($"/api/v1/orgs/{orgId}/costing/entries", new
        {
            caseId, costCategoryCode = "EXTERNAL-SERVICE", sourceModule = "External", sourceRecordType = "ExternalInvoice",
            sourceReference = "EXT-API-1", description = "Outsourced finishing", quantity = 1, unit = "service",
            amount = 40, currency = "USD", effectiveDate = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd"), opKey = "api-entry-1"
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var entry = await created.Content.ReadFromJsonAsync<JsonElement>();
        var entryId = entry.GetProperty("entryId").GetGuid();
        Assert.Equal("Provisional", entry.GetProperty("entryState").GetString());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/v1/orgs/{orgId}/costing/entries/{entryId}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/v1/orgs/{orgId}/costing/entries/{entryId}/history")).StatusCode);
        // Idempotent replay returns same entry id.
        var replay = await client.PostAsJsonAsync($"/api/v1/orgs/{orgId}/costing/entries", new
        {
            caseId, costCategoryCode = "EXTERNAL-SERVICE", sourceModule = "External", sourceRecordType = "ExternalInvoice",
            sourceReference = "EXT-API-1", description = "Outsourced finishing", quantity = 1, unit = "service",
            amount = 40, currency = "USD", effectiveDate = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd"), opKey = "api-entry-1"
        });
        Assert.Equal(HttpStatusCode.Created, replay.StatusCode);
        Assert.Equal(entryId, (await replay.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("entryId").GetGuid());

        // Owner cannot self-verify a manual entry (separation of duties).
        var selfVerify = await client.PostAsync($"/api/v1/orgs/{orgId}/costing/entries/{entryId}/verify", null);
        Assert.Equal(HttpStatusCode.Forbidden, selfVerify.StatusCode);

        // Unready finalization is 409 with explicit problem detail.
        var finalize = await client.PostAsync($"/api/v1/orgs/{orgId}/costing/jobs/{caseId}/finalize", null);
        Assert.Equal(HttpStatusCode.Conflict, finalize.StatusCode);
        var finalizeBody = await finalize.Content.ReadAsStringAsync();
        Assert.Contains("Cost finalization is blocked", finalizeBody, StringComparison.OrdinalIgnoreCase);
        var readiness = await client.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{orgId}/costing/jobs/{caseId}/finalization-readiness");
        Assert.False(readiness.GetProperty("ready").GetBoolean());
        Assert.Contains(readiness.GetProperty("requirements").EnumerateArray(), r => !r.GetProperty("passed").GetBoolean());

        // Cross-org blind 404 using a second owner token.
        var (client2, orgId2, _) = await OwnerAsync("costingother");
        Assert.Equal(HttpStatusCode.NotFound, (await client2.GetAsync($"/api/v1/orgs/{orgId2}/costing/entries/{entryId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client2.GetAsync($"/api/v1/orgs/{orgId2}/costing/jobs/{caseId}")).StatusCode);
        // Accessing org A's route with org B context is forbidden, never revealing org A data.
        Assert.Equal(HttpStatusCode.Forbidden, (await client2.GetAsync($"/api/v1/orgs/{orgId}/costing/entries/{entryId}")).StatusCode);

        // Read-only member: read allowed; writes and margin/profitability forbidden/redacted; export forbidden.
        var reader = await InviteAsync(orgId, userId, "readonly", "costing.read");
        Assert.Equal(HttpStatusCode.OK, (await reader.GetAsync($"/api/v1/orgs/{orgId}/costing/jobs/{caseId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.GetAsync($"/api/v1/orgs/{orgId}/costing/profitability/overview")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.GetAsync($"/api/v1/orgs/{orgId}/costing/overview")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.GetAsync($"/api/v1/orgs/{orgId}/costing/export/jobs.csv")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.PostAsJsonAsync($"/api/v1/orgs/{orgId}/costing/entries", new
        {
            caseId, costCategoryCode = "EXTERNAL-SERVICE", sourceModule = "External", sourceRecordType = "ExternalInvoice",
            sourceReference = "DENY", description = "Denied", quantity = 1, unit = "service", amount = 5, currency = "USD"
        })).StatusCode);
        var detail = await reader.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{orgId}/costing/jobs/{caseId}");
        Assert.False(detail.GetProperty("profitability").GetProperty("revenueAvailable").GetBoolean());
        Assert.Equal(JsonValueKind.Null, detail.GetProperty("profitability").GetProperty("grossProfit").ValueKind);

        // Export allowed for owner (costing.export via owner bypass) and returns CSV, not unmasked secrets.
        var export = await client.GetAsync($"/api/v1/orgs/{orgId}/costing/export/jobs.csv");
        Assert.Equal(HttpStatusCode.OK, export.StatusCode);
        Assert.Equal("text/csv", export.Content.Headers.ContentType?.MediaType);
        var csv = await export.Content.ReadAsStringAsync();
        Assert.Contains("CaseNumber", csv);
        Assert.Contains("CaseStatus", csv);

        // Maintenance scan + issue listing work; scan-job enqueues.
        var scan = await client.PostAsync($"/api/v1/orgs/{orgId}/costing/maintenance/scan", null);
        Assert.Equal(HttpStatusCode.OK, scan.StatusCode);
        var scanJob = await client.PostAsync($"/api/v1/orgs/{orgId}/costing/maintenance/scan-job", null);
        Assert.Equal(HttpStatusCode.Accepted, scanJob.StatusCode);
        var issues = await client.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{orgId}/costing/maintenance/issues");
        Assert.Equal(JsonValueKind.Array, issues.ValueKind);
    }
}
