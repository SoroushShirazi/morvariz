// MP15 HTTP contract: real routes, JWT/policy middleware, tenant isolation,
// JSON casing, and persisted server-side recalculation.

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Files;
using DentalLab.Application.Identity;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class PrecisionMeasurementEndpointsTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private readonly ApiFactory _factory;

    public PrecisionMeasurementEndpointsTests(ApiFactory factory, TestDatabase database)
    {
        _factory = factory;
        _ = database;
    }

    private async Task<(string User, Guid OrgId, Guid CaseId, Guid AssetId)> SeedAsync(string tag)
    {
        var client = _factory.CreateClient();
        var reg = await client.PostAsJsonAsync("/api/v1/auth/register",
            new { userName = $"pm15{tag}", email = $"pm15{tag}@lab.test", password = Pw });
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);
        var userId = (await reg.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("userId").GetGuid();
        var confirm = await client.PostAsJsonAsync("/api/v1/auth/email/confirm",
            new { userId = userId.ToString(), token = _factory.MailBox.GetToken("confirm", $"pm15{tag}@lab.test") });
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var orgId = (await sp.GetRequiredService<OrganizationService>().CreateAsync(userId, $"PM15 {tag}", "UTC")).Value;
        var ms = sp.GetRequiredService<DentalLab.Application.Identity.Ports.IMembershipStore>();
        var m = (await ms.FindActiveAsync(userId, orgId))!;
        var ctx = new MembershipContext(m.UserId, m.MembershipId, m.OrgId, m.BranchId,
            true, await ms.GetPermissionsAsync(m.MembershipId), m.TokenVersion);
        var clinic = await sp.GetRequiredService<CrmService>()
            .CreateClinicAsync(ctx, $"PM15 Clinic {tag}", null, null, null, null, null, true, null);
        var item = await sp.GetRequiredService<CatalogService>()
            .CreateItemAsync(ctx, $"PM15-{tag}", "Crown", "Crown", "unit", 10m, "USD", null);
        var created = await sp.GetRequiredService<CaseService>().CreateAsync(ctx, clinic.Value, null,
            $"PM15-{tag}", "Normal", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)), null,
            [new CaseLineInput(item.Value, "11", "A2", null, 1, null)]);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        var stl = TriangleStl();
        using var content = new MemoryStream(stl);
        var uploaded = await sp.GetRequiredService<DigitalAssetService>().UploadAsync(
            ctx, "measure.stl", "model/stl", stl.Length, content, created.Value.CaseId);
        Assert.True(uploaded.IsSuccess, uploaded.Error?.ToString());
        return ($"pm15{tag}", orgId, created.Value.CaseId, uploaded.Value.AssetId);
    }

    private async Task<HttpClient> LoginAsync(string user, Guid orgId)
    {
        var client = _factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = user, password = Pw, organizationId = orgId });
        login.EnsureSuccessStatusCode();
        var body = await login.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", body.GetProperty("tokens").GetProperty("accessToken").GetString()!);
        return client;
    }

    private static byte[] TriangleStl()
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(new byte[80]);
        writer.Write(1u);
        writer.Write(0f); writer.Write(0f); writer.Write(1f);
        writer.Write(0f); writer.Write(0f); writer.Write(0f);
        writer.Write(10f); writer.Write(0f); writer.Write(0f);
        writer.Write(0f); writer.Write(10f); writer.Write(0f);
        writer.Write((ushort)0);
        writer.Flush();
        return stream.ToArray();
    }

    private static object Body(Guid assetId, string? featureKey = "span") => new
    {
        type = "distance",
        assetId,
        name = "Span",
        note = (string?)null,
        featureKey,
        tooth = "11",
        anchors = new[]
        {
            new { x = 0.0, y = 0.0, z = 0.0 },
            new { x = 10.0, y = 0.0, z = 0.0 },
        },
    };

    [Fact]
    public async Task Anonymous_and_cross_org_access_are_rejected()
    {
        await TestDatabaseSetup.ResetAsync();
        var seed = await SeedAsync("a");
        var anon = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anon.GetAsync($"/api/v1/cases/{seed.CaseId}/precision-measurements?assetId={seed.AssetId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anon.PostAsJsonAsync($"/api/v1/cases/{seed.CaseId}/precision-measurements", Body(seed.AssetId))).StatusCode);

        var other = await SeedAsync("b");
        var otherClient = await LoginAsync(other.User, other.OrgId);
        Assert.Equal(HttpStatusCode.NotFound,
            (await otherClient.GetAsync($"/api/v1/cases/{seed.CaseId}/precision-measurements?assetId={seed.AssetId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await otherClient.PostAsJsonAsync($"/api/v1/cases/{seed.CaseId}/precision-measurements", Body(seed.AssetId))).StatusCode);
    }

    [Fact]
    public async Task Create_list_compare_and_section_round_trip_through_the_real_api()
    {
        await TestDatabaseSetup.ResetAsync();
        var seed = await SeedAsync("c");
        var client = await LoginAsync(seed.User, seed.OrgId);

        var created = await client.PostAsJsonAsync($"/api/v1/cases/{seed.CaseId}/precision-measurements", Body(seed.AssetId));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var body = await created.Content.ReadFromJsonAsync<JsonElement>();
        var id = body.GetProperty("measurementId").GetGuid();
        Assert.Equal(10d, body.GetProperty("resultValue").GetDouble(), 9);
        Assert.Equal("coordinate units", body.GetProperty("unitLabel").GetString());
        Assert.Equal("unknown", body.GetProperty("unitState").GetString());
        Assert.Equal("euclidean-3d", body.GetProperty("method").GetString());
        Assert.Equal(1, body.GetProperty("assetVersion").GetInt32());

        var second = await client.PostAsJsonAsync($"/api/v1/cases/{seed.CaseId}/precision-measurements",
            new
            {
                type = "distance", assetId = seed.AssetId, name = "Span 2", note = "second",
                featureKey = "span", tooth = (string?)null,
                anchors = new[] { new { x = 0.0, y = 0.0, z = 0.0 }, new { x = 12.0, y = 0.0, z = 0.0 } },
            });
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        var secondId = (await second.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("measurementId").GetGuid();

        var list = await client.GetFromJsonAsync<JsonElement>(
            $"/api/v1/cases/{seed.CaseId}/precision-measurements?assetId={seed.AssetId}");
        Assert.Equal(2, list.GetProperty("measurements").GetArrayLength());
        Assert.Equal("coordinate units", list.GetProperty("unitLabel").GetString());

        var compare = await client.PostAsJsonAsync($"/api/v1/cases/{seed.CaseId}/precision-measurements/compare",
            new { earlierId = id, laterId = secondId });
        Assert.Equal(HttpStatusCode.OK, compare.StatusCode);
        var comparison = await compare.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2d, comparison.GetProperty("difference").GetDouble(), 9);
        Assert.True(comparison.GetProperty("sameSourceGeometry").GetBoolean());

        var section = await client.PostAsJsonAsync($"/api/v1/cases/{seed.CaseId}/precision-measurements/section",
            new
            {
                assetId = seed.AssetId,
                originX = 0.0, originY = 5.0, originZ = 0.0,
                normalX = 0.0, normalY = 1.0, normalZ = 0.0,
            });
        Assert.Equal(HttpStatusCode.OK, section.StatusCode);
        var sectionBody = await section.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(sectionBody.GetProperty("segmentCount").GetInt32() >= 1);
        Assert.True(sectionBody.GetProperty("segments")[0].TryGetProperty("ax", out var ax));
        Assert.Equal(JsonValueKind.Number, ax.ValueKind);
        Assert.Equal("coordinate units", sectionBody.GetProperty("unitLabel").GetString());

        var surface = await client.PostAsJsonAsync($"/api/v1/cases/{seed.CaseId}/precision-measurements/surface-path",
            new
            {
                assetId = seed.AssetId,
                ax = 0.0, ay = 0.0, az = 0.0,
                bx = 10.0, by = 0.0, bz = 0.0,
            });
        Assert.Equal(HttpStatusCode.OK, surface.StatusCode);
        var surfaceBody = await surface.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(10d, surfaceBody.GetProperty("length").GetDouble(), 9);
        Assert.True(surfaceBody.GetProperty("points").GetArrayLength() >= 2);

        var declaration = await client.PostAsJsonAsync(
            $"/api/v1/cases/{seed.CaseId}/precision-measurements/unit-declaration",
            new { assetId = seed.AssetId, unit = "mm", note = "CAD export is millimetres." });
        Assert.Equal(HttpStatusCode.OK, declaration.StatusCode);
        var declaredBody = await declaration.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("declared", declaredBody.GetProperty("unitState").GetString());
        Assert.Equal("mm", declaredBody.GetProperty("unit").GetString());

        var afterDeclaration = await client.PostAsJsonAsync(
            $"/api/v1/cases/{seed.CaseId}/precision-measurements",
            Body(seed.AssetId));
        Assert.Equal(HttpStatusCode.Created, afterDeclaration.StatusCode);
        var declaredMeasurement = await afterDeclaration.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("declared", declaredMeasurement.GetProperty("unitState").GetString());
        Assert.Equal("mm", declaredMeasurement.GetProperty("unitLabel").GetString());
    }

    [Fact]
    public async Task Invalid_anchor_count_is_422_and_suspended_write_is_403()
    {
        await TestDatabaseSetup.ResetAsync();
        var seed = await SeedAsync("d");
        var client = await LoginAsync(seed.User, seed.OrgId);
        var invalid = await client.PostAsJsonAsync($"/api/v1/cases/{seed.CaseId}/precision-measurements",
            new
            {
                type = "distance", assetId = seed.AssetId, name = "bad", note = (string?)null,
                featureKey = (string?)null, tooth = (string?)null,
                anchors = new[] { new { x = 0.0, y = 0.0, z = 0.0 } },
            });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, invalid.StatusCode);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var org = await db.Organizations.IgnoreQueryFilters().SingleAsync(o => o.OrgId == seed.OrgId);
            org.Status = DentalLab.Domain.Organization.OrgStatus.Suspended;
            await db.SaveChangesAsync();
        }
        var blocked = await client.PostAsJsonAsync($"/api/v1/cases/{seed.CaseId}/precision-measurements", Body(seed.AssetId));
        Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);
    }
}
