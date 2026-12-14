// Batch80 P0: HTTP-level auth matrix for Studio measurement routes.
// Real WAF host + JWT middleware + route policies (no service shortcuts).
// Synthetic fixtures; isolated Test DB.

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Files;
using DentalLab.Application.Identity;
using DentalLab.Domain.Organization;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class StudioEndpointsTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private readonly ApiFactory _factory;

    public StudioEndpointsTests(ApiFactory factory, TestDatabase database)
    {
        _factory = factory;
        _ = database;
    }

    private static async Task<(Guid UserId, Guid OrgId)> RegisterOrgAsync(HttpClient client, ApiFactory factory, string tag)
    {
        var reg = await client.PostAsJsonAsync("/api/v1/auth/register",
            new { userName = $"st80{tag}", email = $"st80{tag}@lab.test", password = Pw });
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);
        var userId = (await reg.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("userId").GetGuid();
        var confirm = await client.PostAsJsonAsync("/api/v1/auth/email/confirm",
            new { userId = userId.ToString(), token = factory.MailBox.GetToken("confirm", $"st80{tag}@lab.test") });
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);
        var memberless = await client.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = $"st80{tag}", password = Pw });
        memberless.EnsureSuccessStatusCode();
        var memberlessBody = await memberless.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", memberlessBody.GetProperty("tokens").GetProperty("accessToken").GetString()!);
        var created = await client.PostAsJsonAsync("/api/v1/orgs",
            new { legalName = $"Studio Lab {tag}", timeZone = "UTC" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var orgId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("orgId").GetGuid();
        // Org-scoped token via a fresh client: never send the memberless
        // Bearer token to /auth/login (it carries no org context and a
        // presented token fails the anonymous login).
        var scopedClient = factory.CreateClient();
        var scoped = await scopedClient.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = $"st80{tag}", password = Pw, organizationId = orgId });
        scoped.EnsureSuccessStatusCode();
        var scopedBody = await scoped.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", scopedBody.GetProperty("tokens").GetProperty("accessToken").GetString()!);
        return (userId, orgId);
    }

    private static async Task<HttpClient> LoginClientAsync(ApiFactory factory, string user, Guid orgId)
    {
        // Fresh client: never send a stale (memberless) Bearer token to /auth/login.
        var client = factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = user, password = Pw, organizationId = orgId });
        login.EnsureSuccessStatusCode();
        var body = await login.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", body.GetProperty("tokens").GetProperty("accessToken").GetString()!);
        return client;
    }

    private static byte[] BinaryStl()
    {
        var bytes = new byte[84 + 50];
        BitConverter.GetBytes((uint)1).CopyTo(bytes, 80);
        float[] values = [0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0];
        for (var v = 0; v < values.Length; v++)
            BitConverter.GetBytes(values[v]).CopyTo(bytes, 84 + v * 4);
        return bytes;
    }

    private async Task<(string User, Guid OrgId, Guid CaseId, Guid AssetId)> SeedCaseWithAssetAsync(string tag)
    {
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var reg = await _factory.CreateClient().PostAsJsonAsync("/api/v1/auth/register",
            new { userName = $"st80s{tag}", email = $"st80s{tag}@lab.test", password = Pw });
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);
        var userId = (await reg.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("userId").GetGuid();
        var confirm = await _factory.CreateClient().PostAsJsonAsync("/api/v1/auth/email/confirm",
            new { userId = userId.ToString(), token = _factory.MailBox.GetToken("confirm", $"st80s{tag}@lab.test") });
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);
        var orgs = sp.GetRequiredService<OrganizationService>();
        var orgId = (await orgs.CreateAsync(userId, $"Studio Seed {tag}", "UTC")).Value;
        var ms = sp.GetRequiredService<DentalLab.Application.Identity.Ports.IMembershipStore>();
        var m = (await ms.FindActiveAsync(userId, orgId))!;
        var ctx = new MembershipContext(m.UserId, m.MembershipId, m.OrgId, m.BranchId,
            true, await ms.GetPermissionsAsync(m.MembershipId), m.TokenVersion);
        var clinic = await sp.GetRequiredService<CrmService>()
            .CreateClinicAsync(ctx, $"Studio Clinic {tag}", null, null, null, null, null, true, null);
        var item = await sp.GetRequiredService<CatalogService>()
            .CreateItemAsync(ctx, $"ST80-{tag}", "Crown", "Crown", "unit", 10m, "USD", null);
        var created = await sp.GetRequiredService<CaseService>().CreateAsync(ctx, clinic.Value, null, "P-80",
            "Normal", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)), null,
            [new CaseLineInput(item.Value, "11", "A2", null, 1, null)]);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        var stl = BinaryStl();
        using var content = new MemoryStream(stl);
        var uploaded = await sp.GetRequiredService<DigitalAssetService>()
            .UploadAsync(ctx, "arch.stl", "model/stl", stl.Length, content, created.Value.CaseId);
        Assert.True(uploaded.IsSuccess, uploaded.Error?.ToString());
        return ($"st80s{tag}", orgId, created.Value.CaseId, uploaded.Value.AssetId);
    }

    private static object MeasurementBody(Guid assetId, string label = "span") => new
    {
        assetId, label, ax = 0.0, ay = 0.0, az = 0.0, bx = 16.0, by = 0.0, bz = 0.0, scaleIsMillimetres = false,
    };

    [Fact]
    public async Task Anonymous_Measurement_Access_Is_401()
    {
        await TestDatabaseSetup.ResetAsync();
        var anon = _factory.CreateClient();
        var (_, _, caseId, assetId) = await SeedCaseWithAssetAsync("a1");
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anon.GetAsync($"/api/v1/cases/{caseId}/measurements?assetId={assetId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anon.PostAsJsonAsync($"/api/v1/cases/{caseId}/measurements", MeasurementBody(assetId))).StatusCode);
    }

    [Fact]
    public async Task CrossOrg_Measurement_Access_Is_Blind_404()
    {
        await TestDatabaseSetup.ResetAsync();
        var (_, _, caseId, assetId) = await SeedCaseWithAssetAsync("b1");
        var clientB = _factory.CreateClient();
        await RegisterOrgAsync(clientB, _factory, "b1x");
        Assert.Equal(HttpStatusCode.NotFound,
            (await clientB.GetAsync($"/api/v1/cases/{caseId}/measurements?assetId={assetId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await clientB.PostAsJsonAsync($"/api/v1/cases/{caseId}/measurements", MeasurementBody(assetId))).StatusCode);
    }

    [Fact]
    public async Task Foreign_Asset_Degenerate_And_Suspended_Are_Rejected()
    {
        await TestDatabaseSetup.ResetAsync();
        var (user, orgId, caseId, assetId) = await SeedCaseWithAssetAsync("c1");
        var (_, _, otherCase, otherAsset) = await SeedCaseWithAssetAsync("c2");
        var client = await LoginClientAsync(_factory, user, orgId);

        // Asset from another case (same org) is blind-404: attachments are case-scoped.
        var foreign = await client.PostAsJsonAsync($"/api/v1/cases/{caseId}/measurements",
            MeasurementBody(otherAsset));
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        _ = otherCase;

        // Degenerate (identical) points are 422, never stored.
        var degenerate = await client.PostAsJsonAsync($"/api/v1/cases/{caseId}/measurements",
            new { assetId, label = "dot", ax = 1.0, ay = 1.0, az = 1.0, bx = 1.0, by = 1.0, bz = 1.0, scaleIsMillimetres = false });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, degenerate.StatusCode);
        _ = assetId;

        // Listing with an asset that is not linked to this case is blind-404.
        var foreignList = await client.GetAsync($"/api/v1/cases/{caseId}/measurements?assetId={otherAsset}");
        Assert.Equal(HttpStatusCode.NotFound, foreignList.StatusCode);

        // Suspended org: writes forbidden, reads preserved.
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var o = await db.Organizations.IgnoreQueryFilters().SingleAsync(x => x.OrgId == orgId);
            o.Status = OrgStatus.Suspended;
            await db.SaveChangesAsync();
        }
        var blocked = await client.PostAsJsonAsync($"/api/v1/cases/{caseId}/measurements",
            MeasurementBody(assetId));
        Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);
        var readable = await client.GetAsync($"/api/v1/cases/{caseId}/measurements?assetId={assetId}");
        Assert.Equal(HttpStatusCode.OK, readable.StatusCode);
    }
}
