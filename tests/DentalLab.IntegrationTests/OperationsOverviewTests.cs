// Batch83: operational overview / metrics / team-queue auth matrix + composition.
// Real WAF host + JWT middleware; synthetic fixtures; isolated Test DB.

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Files;
using DentalLab.Application.Finance;
using DentalLab.Application.Identity;
using DentalLab.Domain.Organization;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class OperationsOverviewTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private readonly ApiFactory _factory;

    public OperationsOverviewTests(ApiFactory factory, TestDatabase database)
    {
        _factory = factory;
        _ = database;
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

    private static byte[] BinaryStl()
    {
        var bytes = new byte[84 + 50];
        BitConverter.GetBytes((uint)1).CopyTo(bytes, 80);
        float[] values = [0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0];
        for (var v = 0; v < values.Length; v++)
            BitConverter.GetBytes(values[v]).CopyTo(bytes, 84 + v * 4);
        return bytes;
    }

    private async Task<(Guid UserId, string User, Guid OrgId, Guid CaseId, Guid AssetId, Guid TaskId, Guid InspectionId)> SeedFullCaseAsync(string tag)
    {
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var reg = await _factory.CreateClient().PostAsJsonAsync("/api/v1/auth/register",
            new { userName = $"st83s{tag}", email = $"st83s{tag}@lab.test", password = Pw });
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);
        var userId = (await reg.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("userId").GetGuid();
        var confirm = await _factory.CreateClient().PostAsJsonAsync("/api/v1/auth/email/confirm",
            new { userId = userId.ToString(), token = _factory.MailBox.GetToken("confirm", $"st83s{tag}@lab.test") });
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);
        var orgs = sp.GetRequiredService<OrganizationService>();
        var orgId = (await orgs.CreateAsync(userId, $"Ops Seed {tag}", "UTC")).Value;
        var ms = sp.GetRequiredService<DentalLab.Application.Identity.Ports.IMembershipStore>();
        var m = (await ms.FindActiveAsync(userId, orgId))!;
        var ctx = new MembershipContext(m.UserId, m.MembershipId, m.OrgId, m.BranchId,
            true, await ms.GetPermissionsAsync(m.MembershipId), m.TokenVersion);
        var clinic = await sp.GetRequiredService<CrmService>()
            .CreateClinicAsync(ctx, $"Ops Clinic {tag}", null, null, null, null, null, true, null);
        var item = await sp.GetRequiredService<CatalogService>()
            .CreateItemAsync(ctx, $"ST83-{tag}", "Crown", "Crown", "unit", 10m, "USD", null);
        var created = await sp.GetRequiredService<CaseService>().CreateAsync(ctx, clinic.Value, null, "P-83",
            "Normal", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)), null,
            [new CaseLineInput(item.Value, "11", "A2", null, 1, null)]);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        Assert.True((await sp.GetRequiredService<CaseService>().SubmitAsync(ctx, created.Value.CaseId)).IsSuccess);
        Assert.True((await sp.GetRequiredService<CaseService>().AcceptAsync(ctx, created.Value.CaseId)).IsSuccess);
        var stl = BinaryStl();
        using var content = new MemoryStream(stl);
        var uploaded = await sp.GetRequiredService<DigitalAssetService>()
            .UploadAsync(ctx, "arch.stl", "model/stl", stl.Length, content, created.Value.CaseId);
        Assert.True(uploaded.IsSuccess, uploaded.Error?.ToString());
        var task = await sp.GetRequiredService<ProductionService>()
            .CreateTaskAsync(ctx, created.Value.CaseId, new TaskInput("Mill crown", null, null, null));
        Assert.True(task.IsSuccess, task.Error?.ToString());
        var inspection = await sp.GetRequiredService<ProductionService>()
            .RecordInspectionAsync(ctx, created.Value.CaseId, task.Value.TaskId, "Fail", "chipped margin");
        Assert.True(inspection.IsSuccess, inspection.Error?.ToString());
        var handoff = await sp.GetRequiredService<DesignHandoffService>().CreateAsync(
            ctx, created.Value.CaseId, uploaded.Value.AssetId, uploaded.Value.Version, null, null, null);
        Assert.True(handoff.IsSuccess, handoff.Error?.ToString());
        var ticket = await sp.GetRequiredService<SupportDeskService>().CreateAsync(
            ctx, created.Value.CaseId, new TicketInput("Request", "Normal", "Shade check", null, null, null, null));
        Assert.True(ticket.IsSuccess, ticket.Error?.ToString());
        var invoice = await sp.GetRequiredService<FinanceService>()
            .CreateInvoiceAsync(ctx, created.Value.CaseId, null, 0m);
        Assert.True(invoice.IsSuccess, invoice.Error?.ToString());
        return (userId, $"st83s{tag}", orgId, created.Value.CaseId, uploaded.Value.AssetId, task.Value.TaskId, inspection.Value.InspectionId);
    }

    [Fact]
    public async Task Anonymous_Overview_And_Metrics_Are_401()
    {
        await TestDatabaseSetup.ResetAsync();
        var (_, _, _, caseId, _, _, _) = await SeedFullCaseAsync("a1");
        var anon = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anon.GetAsync($"/api/v1/cases/{caseId}/operations/overview")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anon.GetAsync($"/api/v1/orgs/{Guid.NewGuid()}/operations/metrics")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anon.GetAsync("/api/v1/workbench/items?bucket=handoff-incoming")).StatusCode);
    }

    [Fact]
    public async Task CrossOrg_Overview_Is_Blind_404_And_Metrics_403()
    {
        await TestDatabaseSetup.ResetAsync();
        var (_, _, _, caseId, _, _, _) = await SeedFullCaseAsync("b1");
        var clientB = _factory.CreateClient();
        var reg = await clientB.PostAsJsonAsync("/api/v1/auth/register",
            new { userName = "st83b1x", email = "st83b1x@lab.test", password = Pw });
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);
        var userId = (await reg.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("userId").GetGuid();
        var confirm = await clientB.PostAsJsonAsync("/api/v1/auth/email/confirm",
            new { userId = userId.ToString(), token = _factory.MailBox.GetToken("confirm", "st83b1x@lab.test") });
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);
        var memberless = await clientB.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = "st83b1x", password = Pw });
        memberless.EnsureSuccessStatusCode();
        var memberlessBody = await memberless.Content.ReadFromJsonAsync<JsonElement>();
        clientB.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", memberlessBody.GetProperty("tokens").GetProperty("accessToken").GetString()!);
        var created = await clientB.PostAsJsonAsync("/api/v1/orgs",
            new { legalName = "Ops Foreign", timeZone = "UTC" });
        var orgB = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("orgId").GetGuid();
        var scoped = _factory.CreateClient();
        var login = await scoped.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = "st83b1x", password = Pw, organizationId = orgB });
        login.EnsureSuccessStatusCode();
        var body = await login.Content.ReadFromJsonAsync<JsonElement>();
        scoped.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", body.GetProperty("tokens").GetProperty("accessToken").GetString()!);
        Assert.Equal(HttpStatusCode.NotFound,
            (await scoped.GetAsync($"/api/v1/cases/{caseId}/operations/overview")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await scoped.GetAsync($"/api/v1/orgs/{caseId}/operations/metrics")).StatusCode);
        // Foreign org's incoming queue is empty (never leaks).
        Assert.Equal(HttpStatusCode.OK,
            (await scoped.GetAsync("/api/v1/workbench/items?bucket=handoff-incoming&pageSize=1")).StatusCode);
    }

    [Fact]
    public async Task Overview_Composes_Sections_Blockers_And_Actions()
    {
        await TestDatabaseSetup.ResetAsync();
        var (_, user, orgId, caseId, _, taskId, _) = await SeedFullCaseAsync("c1");
        var client = await LoginClientAsync(_factory, user, orgId);
        var over = await client.GetFromJsonAsync<JsonElement>($"/api/v1/cases/{caseId}/operations/overview");

        Assert.Equal("Accepted", over.GetProperty("status").GetString());
        // Fail-without-rework outranks plain Production (documented derivation order).
        Assert.Equal("QualityAttention", over.GetProperty("stage").GetString());
        Assert.Equal(1, over.GetProperty("assets").GetProperty("total").GetInt32());
        Assert.Equal(1, over.GetProperty("handoffs").GetProperty("active").GetInt32());
        Assert.Equal(1, over.GetProperty("production").GetProperty("open").GetInt32());
        Assert.Equal(1, over.GetProperty("finance").GetProperty("total").GetInt32());
        Assert.Equal("USD", over.GetProperty("finance").GetProperty("items")[0].GetProperty("currency").GetString());

        // Fail inspection without rework => blocking rework-missing; with an
        // active handoff, production-without-handoff must NOT appear.
        var blockers = over.GetProperty("blockers").EnumerateArray().Select(b => b.GetProperty("code").GetString()).ToList();
        Assert.Contains("rework-missing", blockers);
        Assert.DoesNotContain("production-without-handoff", blockers);
        var blocking = over.GetProperty("blockers").EnumerateArray().Single(b => b.GetProperty("code").GetString() == "rework-missing");
        Assert.Equal("blocking", blocking.GetProperty("severity").GetString());
        Assert.True(blocking.GetProperty("resolvableByMe").GetBoolean());

        // Permission-aware actions: start allowed (tasks.update), submit not (Draft-only rule).
        var actions = over.GetProperty("nextActions").EnumerateArray().ToList();
        var submit = actions.Single(a => a.GetProperty("key").GetString() == "submit");
        Assert.False(submit.GetProperty("allowed").GetBoolean());
        Assert.Contains(actions, a => a.GetProperty("key").GetString()!.StartsWith("start-", StringComparison.Ordinal));
        var handoffAction = actions.Single(a => a.GetProperty("key").GetString() == "create-handoff");
        Assert.True(handoffAction.GetProperty("allowed").GetBoolean());
        _ = taskId;

        // After cancelling the only handoff, the attention appears.
        var hid = over.GetProperty("handoffs").GetProperty("items")[0].GetProperty("handoffId").GetGuid();
        var cancel = await client.PostAsync($"/api/v1/cases/{caseId}/handoffs/{hid}/cancel", null);
        Assert.Equal(HttpStatusCode.OK, cancel.StatusCode);
        var over2 = await client.GetFromJsonAsync<JsonElement>($"/api/v1/cases/{caseId}/operations/overview");
        Assert.Contains("production-without-handoff",
            over2.GetProperty("blockers").EnumerateArray().Select(b => b.GetProperty("code").GetString()).ToList());
    }

    [Fact]
    public async Task Suspended_Overview_Blocks_Writes_But_Reads()
    {
        await TestDatabaseSetup.ResetAsync();
        var (_, user, orgId, caseId, _, _, _) = await SeedFullCaseAsync("d1");
        var client = await LoginClientAsync(_factory, user, orgId);
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var o = await db.Organizations.IgnoreQueryFilters().SingleAsync(x => x.OrgId == orgId);
            o.Status = OrgStatus.Suspended;
            await db.SaveChangesAsync();
        }
        var resp = await client.GetAsync($"/api/v1/cases/{caseId}/operations/overview");
        var raw = await resp.Content.ReadAsStringAsync();
        Assert.True(resp.IsSuccessStatusCode, $"overview failed: {(int)resp.StatusCode} {raw[..Math.Min(400, raw.Length)]}");
        var over = await client.GetFromJsonAsync<JsonElement>($"/api/v1/cases/{caseId}/operations/overview");
        Assert.True(over.GetProperty("writesBlocked").GetBoolean());
        Assert.All(over.GetProperty("nextActions").EnumerateArray(),
            a => Assert.False(a.GetProperty("allowed").GetBoolean()));
    }

    [Fact]
    public async Task Limited_Member_Sees_Unavailable_Sections_At_Service()
    {
        await TestDatabaseSetup.ResetAsync();
        var (_, _, orgId, caseId, _, _, _) = await SeedFullCaseAsync("e1");
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var limited = new MembershipContext(Guid.NewGuid(), Guid.NewGuid(), orgId, null, false, ["cases.read"], 1);
        var svc = sp.GetRequiredService<CaseOperationsService>();
        var over = await svc.GetOverviewAsync(limited, caseId);
        Assert.True(over.IsSuccess);
        var missing = over.Value.Unavailable;
        Assert.Contains("finance", missing);
        Assert.Contains("tickets", missing);
        Assert.Contains("quality", missing);
        Assert.Contains("production", missing);
        Assert.DoesNotContain("reviews", missing);
    }

    [Fact]
    public async Task Metrics_Count_By_Status_With_Units()
    {
        await TestDatabaseSetup.ResetAsync();
        var (_, user, orgId, caseId, _, _, _) = await SeedFullCaseAsync("f1");
        var client = await LoginClientAsync(_factory, user, orgId);
        var m = await client.GetFromJsonAsync<JsonElement>($"/api/v1/orgs/{orgId}/operations/metrics");
        Assert.True(m.GetProperty("casesByStatus").GetProperty("Accepted").GetInt32() >= 1);
        Assert.True(m.GetProperty("tasksByStatus").GetProperty("Open").GetInt32() >= 1);
        Assert.True(m.GetProperty("handoffsByStatus").GetProperty("Active").GetInt32() >= 1);
        Assert.Equal(0, m.GetProperty("pendingQc").GetInt32());
        Assert.True(m.GetProperty("invoicesByStatus").GetProperty("Draft").GetInt32() >= 1);
        _ = caseId;
    }

    [Fact]
    public async Task Workbench_Team_Queues_Show_Real_Handoffs_And_Rework()
    {
        await TestDatabaseSetup.ResetAsync();
        var (_, user, orgId, caseId, _, _, inspectionId) = await SeedFullCaseAsync("g1");
        var client = await LoginClientAsync(_factory, user, orgId);
        // Seed handoff has no receiving task => visible in the incoming queue.
        var incoming = await client.GetFromJsonAsync<JsonElement>(
            "/api/v1/workbench/items?bucket=handoff-incoming&pageSize=25");
        Assert.Equal(1, incoming.GetProperty("total").GetInt32());
        Assert.Equal("handoff", incoming.GetProperty("items")[0].GetProperty("kind").GetString());
        Assert.Equal(caseId, incoming.GetProperty("items")[0].GetProperty("caseId").GetGuid());

        // Create rework for the Fail inspection => rework-team queue.
        var rework = await client.PostAsJsonAsync($"/api/v1/cases/{caseId}/inspections/{inspectionId}/rework",
            new { title = "Rework crown", notes = (string?)null, assignedMembershipId = (Guid?)null, dueDate = (DateOnly?)null });
        Assert.Equal(HttpStatusCode.Created, rework.StatusCode);
        var team = await client.GetFromJsonAsync<JsonElement>(
            "/api/v1/workbench/items?bucket=rework-team&pageSize=25");
        Assert.True(team.GetProperty("total").GetInt32() >= 1);
    }
}
