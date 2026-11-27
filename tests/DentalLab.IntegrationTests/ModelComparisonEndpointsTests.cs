// MP16 HTTP contract: exact-version comparison routes, JWT/policy middleware,
// tenant isolation, persistence, and reuse through the real API pipeline.

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Files;
using DentalLab.Application.Identity;
using DentalLab.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class ModelComparisonEndpointsTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private readonly ApiFactory _factory;

    public ModelComparisonEndpointsTests(ApiFactory factory, TestDatabase database)
    {
        _factory = factory;
        _ = database;
    }

    private static string Quad(double z) => $"""
        solid quad
        facet normal 0 0 1
        outer loop
        vertex 0 0 {z}
        vertex 10 0 {z}
        vertex 10 10 {z}
        endloop
        endfacet
        facet normal 0 0 1
        outer loop
        vertex 0 0 {z}
        vertex 10 10 {z}
        vertex 0 10 {z}
        endloop
        endfacet
        endsolid quad
        """;

    private async Task<(string User, Guid OrgId, Guid CaseId, Guid V1, Guid V2)> SeedAsync(string tag)
    {
        var client = _factory.CreateClient();
        var reg = await client.PostAsJsonAsync("/api/v1/auth/register",
            new { userName = $"mp16{tag}", email = $"mp16{tag}@lab.test", password = Pw });
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);
        var userId = (await reg.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("userId").GetGuid();
        var confirm = await client.PostAsJsonAsync("/api/v1/auth/email/confirm",
            new { userId = userId.ToString(), token = _factory.MailBox.GetToken("confirm", $"mp16{tag}@lab.test") });
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var orgId = (await sp.GetRequiredService<OrganizationService>().CreateAsync(userId, $"MP16 {tag}", "UTC")).Value;
        var ms = sp.GetRequiredService<DentalLab.Application.Identity.Ports.IMembershipStore>();
        var m = (await ms.FindActiveAsync(userId, orgId))!;
        var ctx = new MembershipContext(m.UserId, m.MembershipId, m.OrgId, m.BranchId,
            true, await ms.GetPermissionsAsync(m.MembershipId), m.TokenVersion);
        var clinic = await sp.GetRequiredService<CrmService>()
            .CreateClinicAsync(ctx, $"MP16 Clinic {tag}", null, null, null, null, null, true, null);
        var item = await sp.GetRequiredService<CatalogService>()
            .CreateItemAsync(ctx, $"MP16-{tag}", "Crown", "Crown", "unit", 10m, "USD", null);
        var created = await sp.GetRequiredService<CaseService>().CreateAsync(ctx, clinic.Value, null,
            $"MP16-{tag}", "Normal", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)), null,
            [new CaseLineInput(item.Value, "11", "A2", null, 1, null)]);
        Assert.True(created.IsSuccess, created.Error?.ToString());

        async Task<Guid> Upload(string name, string text, Guid? supersedes)
        {
            var bytes = Encoding.UTF8.GetBytes(text);
            using var stream = new MemoryStream(bytes);
            var uploaded = await sp.GetRequiredService<DigitalAssetService>().UploadAsync(
                ctx, name, "model/stl", bytes.Length, stream, created.Value.CaseId, default, supersedes);
            Assert.True(uploaded.IsSuccess, uploaded.Error?.ToString());
            return uploaded.Value.AssetId;
        }

        var v1 = await Upload("v1.stl", Quad(0), null);
        var v2 = await Upload("v2.stl", Quad(2), v1);
        return ($"mp16{tag}", orgId, created.Value.CaseId, v1, v2);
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

    [Fact]
    public async Task Anonymous_and_cross_org_access_are_rejected()
    {
        await TestDatabaseSetup.ResetAsync();
        var seed = await SeedAsync("a");
        var anon = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anon.GetAsync($"/api/v1/assets/{seed.V2}/mesh-comparisons")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anon.PostAsJsonAsync($"/api/v1/assets/{seed.V2}/mesh-comparisons",
                new { referenceAssetId = seed.V1 })).StatusCode);

        var other = await SeedAsync("b");
        var otherClient = await LoginAsync(other.User, other.OrgId);
        Assert.Equal(HttpStatusCode.NotFound,
            (await otherClient.GetAsync($"/api/v1/assets/{seed.V2}/mesh-comparisons")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await otherClient.PostAsJsonAsync($"/api/v1/assets/{seed.V2}/mesh-comparisons",
                new { referenceAssetId = seed.V1 })).StatusCode);
    }

    [Fact]
    public async Task Workspace_run_reuse_and_details_round_trip_through_the_real_api()
    {
        await TestDatabaseSetup.ResetAsync();
        var seed = await SeedAsync("c");
        var client = await LoginAsync(seed.User, seed.OrgId);

        var workspace = await client.GetAsync($"/api/v1/assets/{seed.V2}/mesh-comparisons");
        Assert.Equal(HttpStatusCode.OK, workspace.StatusCode);
        var ws = await workspace.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(seed.V2, ws.GetProperty("targetAssetId").GetGuid());
        Assert.Equal(seed.V1, ws.GetProperty("defaultReferenceAssetId").GetGuid());
        Assert.Equal(2, ws.GetProperty("versions").GetArrayLength());

        var run = await client.PostAsJsonAsync($"/api/v1/assets/{seed.V2}/mesh-comparisons",
            new { referenceAssetId = seed.V1 });
        Assert.Equal(HttpStatusCode.Created, run.StatusCode);
        var created = await run.Content.ReadFromJsonAsync<JsonElement>();
        var id = created.GetProperty("comparisonId").GetGuid();
        Assert.Equal("Completed", created.GetProperty("status").GetString());
        Assert.Equal("direct-raw-coordinates", created.GetProperty("compatibility").GetString());
        Assert.Equal("mp16.1", created.GetProperty("algorithmVersion").GetString());
        Assert.Equal(2d, created.GetProperty("geometry").GetProperty("symmetricMax").GetDouble(), 6);

        var again = await client.PostAsJsonAsync($"/api/v1/assets/{seed.V2}/mesh-comparisons",
            new { referenceAssetId = seed.V1 });
        Assert.Equal(HttpStatusCode.Created, again.StatusCode);
        Assert.Equal(id, (await again.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("comparisonId").GetGuid());

        var details = await client.GetAsync($"/api/v1/assets/{seed.V2}/mesh-comparisons/{id}");
        Assert.Equal(HttpStatusCode.OK, details.StatusCode);
        var persisted = await details.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(seed.V2, persisted.GetProperty("targetAssetId").GetGuid());
        Assert.Equal(seed.V1, persisted.GetProperty("referenceAssetId").GetGuid());
        Assert.Equal("v1.stl", persisted.GetProperty("referenceFileName").GetString());
        Assert.Equal("v2.stl", persisted.GetProperty("targetFileName").GetString());
        Assert.True(persisted.GetProperty("file").GetProperty("sameBinary").GetBoolean() is false);

        var refreshed = await (await client.GetAsync($"/api/v1/assets/{seed.V2}/mesh-comparisons"))
            .Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, refreshed.GetProperty("history").GetArrayLength());
    }

    [Fact]
    public async Task Different_chain_and_same_version_are_rejected_with_typed_problems()
    {
        await TestDatabaseSetup.ResetAsync();
        var seed = await SeedAsync("d");
        var other = await SeedAsync("e");
        var client = await LoginAsync(seed.User, seed.OrgId);

        var same = await client.PostAsJsonAsync($"/api/v1/assets/{seed.V2}/mesh-comparisons",
            new { referenceAssetId = seed.V2 });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, same.StatusCode);
        Assert.Equal("validation",
            (await same.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());

        var foreign = await client.PostAsJsonAsync($"/api/v1/assets/{seed.V2}/mesh-comparisons",
            new { referenceAssetId = other.V1 });
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Equal("not-found",
            (await foreign.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
    }
}
