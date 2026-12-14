// Batch82: HTTP + service auth matrix for design→production handoff routes.
// Real WAF host + JWT middleware + route policies (no service shortcuts,
// except the limited-permission case which uses a restricted ctx directly).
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
public sealed class HandoffEndpointsTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private readonly ApiFactory _factory;

    public HandoffEndpointsTests(ApiFactory factory, TestDatabase database)
    {
        _factory = factory;
        _ = database;
    }

    private static async Task<(Guid UserId, Guid OrgId)> RegisterOrgAsync(HttpClient client, ApiFactory factory, string tag)
    {
        var reg = await client.PostAsJsonAsync("/api/v1/auth/register",
            new { userName = $"st82{tag}", email = $"st82{tag}@lab.test", password = Pw });
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);
        var userId = (await reg.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("userId").GetGuid();
        var confirm = await client.PostAsJsonAsync("/api/v1/auth/email/confirm",
            new { userId = userId.ToString(), token = factory.MailBox.GetToken("confirm", $"st82{tag}@lab.test") });
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);
        var memberless = await client.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = $"st82{tag}", password = Pw });
        memberless.EnsureSuccessStatusCode();
        var memberlessBody = await memberless.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", memberlessBody.GetProperty("tokens").GetProperty("accessToken").GetString()!);
        var created = await client.PostAsJsonAsync("/api/v1/orgs",
            new { legalName = $"Handoff Lab {tag}", timeZone = "UTC" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var orgId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("orgId").GetGuid();
        var scopedClient = factory.CreateClient();
        var scoped = await scopedClient.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = $"st82{tag}", password = Pw, organizationId = orgId });
        scoped.EnsureSuccessStatusCode();
        var scopedBody = await scoped.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", scopedBody.GetProperty("tokens").GetProperty("accessToken").GetString()!);
        return (userId, orgId);
    }

    private static async Task<HttpClient> LoginClientAsync(ApiFactory factory, string user, Guid orgId)
    {
        var client = factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = user, password = Pw, organizationId = orgId });
        login.EnsureSuccessStatusCode();
        var body = await login.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", body.GetProperty("tokens").GetProperty("accessToken").GetString()!);
        return client;
    }

    private static byte[] BinaryStl(int seed = 1)
    {
        var bytes = new byte[84 + 50];
        BitConverter.GetBytes((uint)1).CopyTo(bytes, 80);
        float[] values = [seed, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0];
        for (var v = 0; v < values.Length; v++)
            BitConverter.GetBytes(values[v]).CopyTo(bytes, 84 + v * 4);
        return bytes;
    }

    private async Task<(Guid UserId, string User, Guid OrgId, Guid CaseId, Guid AssetId)> SeedAcceptedCaseWithAssetAsync(string tag)
        => await SeedCaseWithAssetAsync(tag, accept: true);

    private async Task<(Guid UserId, string User, Guid OrgId, Guid CaseId, Guid AssetId)> SeedDraftCaseWithAssetAsync(string tag)
        => await SeedCaseWithAssetAsync(tag, accept: false);

    private async Task<(Guid UserId, string User, Guid OrgId, Guid CaseId, Guid AssetId)> SeedCaseWithAssetAsync(string tag, bool accept)
    {
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var reg = await _factory.CreateClient().PostAsJsonAsync("/api/v1/auth/register",
            new { userName = $"st82s{tag}", email = $"st82s{tag}@lab.test", password = Pw });
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);
        var userId = (await reg.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("userId").GetGuid();
        var confirm = await _factory.CreateClient().PostAsJsonAsync("/api/v1/auth/email/confirm",
            new { userId = userId.ToString(), token = _factory.MailBox.GetToken("confirm", $"st82s{tag}@lab.test") });
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);
        var orgs = sp.GetRequiredService<OrganizationService>();
        var orgId = (await orgs.CreateAsync(userId, $"Handoff Seed {tag}", "UTC")).Value;
        var ms = sp.GetRequiredService<DentalLab.Application.Identity.Ports.IMembershipStore>();
        var m = (await ms.FindActiveAsync(userId, orgId))!;
        var ctx = new MembershipContext(m.UserId, m.MembershipId, m.OrgId, m.BranchId,
            true, await ms.GetPermissionsAsync(m.MembershipId), m.TokenVersion);
        var clinic = await sp.GetRequiredService<CrmService>()
            .CreateClinicAsync(ctx, $"Handoff Clinic {tag}", null, null, null, null, null, true, null);
        var item = await sp.GetRequiredService<CatalogService>()
            .CreateItemAsync(ctx, $"ST82-{tag}", "Crown", "Crown", "unit", 10m, "USD", null);
        var created = await sp.GetRequiredService<CaseService>().CreateAsync(ctx, clinic.Value, null, "P-82",
            "Normal", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)), null,
            [new CaseLineInput(item.Value, "11", "A2", null, 1, null)]);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        if (accept)
        {
            Assert.True((await sp.GetRequiredService<CaseService>().SubmitAsync(ctx, created.Value.CaseId)).IsSuccess);
            Assert.True((await sp.GetRequiredService<CaseService>().AcceptAsync(ctx, created.Value.CaseId)).IsSuccess);
        }
        var stl = BinaryStl(tag.Length);
        using var content = new MemoryStream(stl);
        var uploaded = await sp.GetRequiredService<DigitalAssetService>()
            .UploadAsync(ctx, "arch.stl", "model/stl", stl.Length, content, created.Value.CaseId);
        Assert.True(uploaded.IsSuccess, uploaded.Error?.ToString());
        return (userId, $"st82s{tag}", orgId, created.Value.CaseId, uploaded.Value.AssetId);
    }

    private async Task<Guid> CreateTaskOnCaseAsync(Guid userId, Guid orgId, Guid caseId, string title)
    {
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var ms = sp.GetRequiredService<DentalLab.Application.Identity.Ports.IMembershipStore>();
        var owner = await ms.FindActiveAsync(userId, orgId);
        Assert.NotNull(owner);
        var ctx = new MembershipContext(owner!.UserId, owner.MembershipId, owner.OrgId, owner.BranchId,
            true, await ms.GetPermissionsAsync(owner.MembershipId), owner.TokenVersion);
        var task = await sp.GetRequiredService<ProductionService>()
            .CreateTaskAsync(ctx, caseId, new TaskInput(title, null, null, null));
        Assert.True(task.IsSuccess, task.Error?.ToString());
        return task.Value.TaskId;
    }

    [Fact]
    public async Task Anonymous_Handoff_Access_Is_401()
    {
        await TestDatabaseSetup.ResetAsync();
        var (_, _, _, caseId, assetId) = await SeedAcceptedCaseWithAssetAsync("a1");
        var anon = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anon.GetAsync($"/api/v1/cases/{caseId}/handoffs")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anon.GetAsync($"/api/v1/cases/{caseId}/handoffs/preflight?assetId={assetId}&assetVersion=1")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anon.PostAsJsonAsync($"/api/v1/cases/{caseId}/handoffs",
                new { assetId, assetVersion = 1 })).StatusCode);
    }

    [Fact]
    public async Task CrossOrg_Handoff_Access_Is_Blind_404()
    {
        await TestDatabaseSetup.ResetAsync();
        var (_, _, _, caseId, assetId) = await SeedAcceptedCaseWithAssetAsync("b1");
        var clientB = _factory.CreateClient();
        await RegisterOrgAsync(clientB, _factory, "b1x");
        Assert.Equal(HttpStatusCode.NotFound,
            (await clientB.GetAsync($"/api/v1/cases/{caseId}/handoffs")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await clientB.GetAsync($"/api/v1/cases/{caseId}/handoffs/preflight?assetId={assetId}&assetVersion=1")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await clientB.PostAsJsonAsync($"/api/v1/cases/{caseId}/handoffs",
                new { assetId, assetVersion = 1 })).StatusCode);
        // Forged handoff id from another org on cancel is blind-404 as well.
        Assert.Equal(HttpStatusCode.NotFound,
            (await clientB.PostAsync($"/api/v1/cases/{caseId}/handoffs/{Guid.NewGuid()}/cancel", null)).StatusCode);
    }

    [Fact]
    public async Task Create_Preflight_List_And_Duplicate_Are_Guarded()
    {
        await TestDatabaseSetup.ResetAsync();
        var (userId, user, orgId, caseId, assetId) = await SeedAcceptedCaseWithAssetAsync("c1");
        var taskId = await CreateTaskOnCaseAsync(userId, orgId, caseId, "Mill crown");
        var client = await LoginClientAsync(_factory, user, orgId);

        var pre = await client.GetFromJsonAsync<JsonElement>(
            $"/api/v1/cases/{caseId}/handoffs/preflight?assetId={assetId}&assetVersion=1&taskId={taskId}");
        Assert.True(pre.GetProperty("ready").GetBoolean());
        Assert.Equal(7, pre.GetProperty("checks").GetArrayLength());

        var created = await client.PostAsJsonAsync($"/api/v1/cases/{caseId}/handoffs",
            new { assetId, assetVersion = 1, taskId });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var body = await created.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Active", body.GetProperty("status").GetString());
        Assert.Equal(taskId, body.GetProperty("taskId").GetGuid());

        var list = await client.GetFromJsonAsync<JsonElement>($"/api/v1/cases/{caseId}/handoffs");
        Assert.Equal(1, list.GetArrayLength());

        // Duplicate handoff for the same exact version is 409 (filtered unique index).
        var dup = await client.PostAsJsonAsync($"/api/v1/cases/{caseId}/handoffs",
            new { assetId, assetVersion = 1, taskId });
        Assert.Equal(HttpStatusCode.Conflict, dup.StatusCode);
    }

    [Fact]
    public async Task Stale_Version_And_Forged_Links_Are_Rejected()
    {
        await TestDatabaseSetup.ResetAsync();
        var (userId, user, orgId, caseId, assetId) = await SeedAcceptedCaseWithAssetAsync("d1");
        var (otherId, _, otherOrg, otherCase, otherAsset) = await SeedAcceptedCaseWithAssetAsync("d2");
        var otherTask = await CreateTaskOnCaseAsync(otherId, otherOrg, otherCase, "Foreign task");
        var client = await LoginClientAsync(_factory, user, orgId);

        // Stale version number never matches stored version.
        var stale = await client.PostAsJsonAsync($"/api/v1/cases/{caseId}/handoffs",
            new { assetId, assetVersion = 999 });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, stale.StatusCode);

        // Asset linked to another case (same org would also 404; cross-org proves blindness).
        var forgedAsset = await client.PostAsJsonAsync($"/api/v1/cases/{caseId}/handoffs",
            new { assetId = otherAsset, assetVersion = 1 });
        Assert.Equal(HttpStatusCode.NotFound, forgedAsset.StatusCode);

        // Task from another case/org is not linkable.
        var forgedTask = await client.PostAsJsonAsync($"/api/v1/cases/{caseId}/handoffs",
            new { assetId, assetVersion = 1, taskId = otherTask });
        Assert.Equal(HttpStatusCode.NotFound, forgedTask.StatusCode);
        _ = otherCase;
    }

    [Fact]
    public async Task Supersede_And_Cancel_Preserve_History()
    {
        await TestDatabaseSetup.ResetAsync();
        var (userId, user, orgId, caseId, assetId) = await SeedAcceptedCaseWithAssetAsync("e1");
        var taskId = await CreateTaskOnCaseAsync(userId, orgId, caseId, "Mill crown");
        var client = await LoginClientAsync(_factory, user, orgId);

        var h1 = await (await client.PostAsJsonAsync($"/api/v1/cases/{caseId}/handoffs",
            new { assetId, assetVersion = 1, taskId })).Content.ReadFromJsonAsync<JsonElement>();

        // New asset version after handoff: history preserved, explicit supersede link.
        Guid assetV2;
        using (var scope = _factory.Services.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var ms = sp.GetRequiredService<DentalLab.Application.Identity.Ports.IMembershipStore>();
            var owner = await ms.FindActiveAsync(userId, orgId);
            var ctx = new MembershipContext(owner!.UserId, owner.MembershipId, owner.OrgId, owner.BranchId,
                true, await ms.GetPermissionsAsync(owner.MembershipId), owner.TokenVersion);
            var stl = BinaryStl(7);
            using var content = new MemoryStream(stl);
            var up = await sp.GetRequiredService<DigitalAssetService>()
                .UploadAsync(ctx, "arch-v2.stl", "model/stl", stl.Length, content, caseId, supersedesAssetId: assetId);
            Assert.True(up.IsSuccess, up.Error?.ToString());
            assetV2 = up.Value.AssetId;
        }
        var h2Res = await client.PostAsJsonAsync($"/api/v1/cases/{caseId}/handoffs",
            new { assetId = assetV2, assetVersion = 2, taskId, supersedesHandoffId = h1.GetProperty("handoffId").GetGuid() });
        Assert.Equal(HttpStatusCode.Created, h2Res.StatusCode);

        var list = await client.GetFromJsonAsync<JsonElement>($"/api/v1/cases/{caseId}/handoffs");
        Assert.Equal(2, list.GetArrayLength());
        var statuses = list.EnumerateArray().Select(e => e.GetProperty("status").GetString()).Order().ToArray();
        Assert.Equal(["Active", "Superseded"], statuses);
        // Original input version is untouched.
        var old = list.EnumerateArray().Single(e => e.GetProperty("status").GetString() == "Superseded");
        Assert.Equal(1, old.GetProperty("assetVersion").GetInt32());

        var h2Id = (await h2Res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("handoffId").GetGuid();
        var cancel = await client.PostAsync($"/api/v1/cases/{caseId}/handoffs/{h2Id}/cancel", null);
        Assert.Equal(HttpStatusCode.OK, cancel.StatusCode);
        Assert.Equal("Cancelled", (await cancel.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());
        var cancelAgain = await client.PostAsync($"/api/v1/cases/{caseId}/handoffs/{h2Id}/cancel", null);
        Assert.Equal(HttpStatusCode.Conflict, cancelAgain.StatusCode);
    }

    [Fact]
    public async Task Suspended_Org_Blocks_Writes_But_Preserves_Reads()
    {
        await TestDatabaseSetup.ResetAsync();
        var (userId, user, orgId, caseId, assetId) = await SeedAcceptedCaseWithAssetAsync("f1");
        var client = await LoginClientAsync(_factory, user, orgId);
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var o = await db.Organizations.IgnoreQueryFilters().SingleAsync(x => x.OrgId == orgId);
            o.Status = OrgStatus.Suspended;
            await db.SaveChangesAsync();
        }
        var blocked = await client.PostAsJsonAsync($"/api/v1/cases/{caseId}/handoffs",
            new { assetId, assetVersion = 1 });
        Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await client.GetAsync($"/api/v1/cases/{caseId}/handoffs")).StatusCode);
    }

    [Fact]
    public async Task Draft_Case_Cannot_Receive_Handoff()
    {
        await TestDatabaseSetup.ResetAsync();
        var (_, user, orgId, caseId, assetId) = await SeedDraftCaseWithAssetAsync("h1");
        var client = await LoginClientAsync(_factory, user, orgId);
        var res = await client.PostAsJsonAsync($"/api/v1/cases/{caseId}/handoffs",
            new { assetId, assetVersion = 1 });
        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
    }

    [Fact]
    public async Task Member_Without_Permission_Is_Forbidden_At_Service()
    {
        await TestDatabaseSetup.ResetAsync();
        var (_, _, orgId, caseId, assetId) = await SeedAcceptedCaseWithAssetAsync("g1");
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var limited = new MembershipContext(Guid.NewGuid(), Guid.NewGuid(), orgId, null, false, ["cases.read"], 1);
        var svc = sp.GetRequiredService<DesignHandoffService>();
        Assert.Equal("forbidden", (await svc.CreateAsync(limited, caseId, assetId, 1, null, null, null)).Error!.Code);
        Assert.Equal("forbidden", (await svc.CancelAsync(limited, caseId, Guid.NewGuid())).Error!.Code);
        Assert.Equal("forbidden", (await svc.ListAsync(limited, caseId, null)).Error!.Code);
        Assert.Equal("forbidden", (await svc.PreflightAsync(limited, caseId, assetId, 1, null)).Error!.Code);
    }
}
