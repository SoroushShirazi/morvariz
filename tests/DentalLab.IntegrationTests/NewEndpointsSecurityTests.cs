// Mission security sweep: HTTP-level authN/Z matrix over every endpoint added
// this mission (supplier intel, audit export, home layouts, leave requests,
// task checklists, demand outlook). Real WAF host + JWT middleware + route
// policies (no direct-service shortcuts): anonymous 401s, least-privilege
// members 403 on gated routes but reach their own self-service rows, and
// cross-org callers get blind 403/404s — never data, never existence oracles.

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Procurement;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class NewEndpointsSecurityTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private readonly ApiFactory _factory;

    public NewEndpointsSecurityTests(ApiFactory factory, TestDatabase database)
    {
        _factory = factory;
        _ = database;
    }

    private HttpClient Anonymous => _factory.CreateClient();

    private async Task<HttpClient> LoginClientAsync(string userOrEmail, string password, Guid? orgId = null)
    {
        var client = _factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail, password, organizationId = orgId });
        login.EnsureSuccessStatusCode();
        var body = await login.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", body.GetProperty("tokens").GetProperty("accessToken").GetString()!);
        return client;
    }

    private async Task<(Guid UserId, Guid OrgId)> RegisterOrgAsync(
        HttpClient client, string user, string email, string org)
    {
        var reg = await client.PostAsJsonAsync("/api/v1/auth/register",
            new { userName = user, email, password = Pw });
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);
        var userId = (await reg.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("userId").GetGuid();
        var confirm = await client.PostAsJsonAsync("/api/v1/auth/email/confirm",
            new { userId = userId.ToString(), token = _factory.MailBox.GetToken("confirm", email) });
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);
        // Memberless login first: org creation requires an authenticated (org-less) token.
        var memberless = await client.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = user, password = Pw });
        Assert.Equal(HttpStatusCode.OK, memberless.StatusCode);
        var memberlessBody = await memberless.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", memberlessBody.GetProperty("tokens").GetProperty("accessToken").GetString()!);
        var created = await client.PostAsJsonAsync("/api/v1/orgs",
            new { legalName = org, timeZone = "UTC" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var orgId = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("orgId").GetGuid();
        return (userId, orgId);
    }

    private async Task<MembershipContext> CtxAsync(Guid userId, Guid orgId)
    {
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var ms = sp.GetRequiredService<IMembershipStore>();
        var m = await ms.FindActiveAsync(userId, orgId);
        Assert.NotNull(m);
        return new MembershipContext(m!.UserId, m.MembershipId, m.OrgId, m.BranchId,
            await ms.IsOwnerAsync(m.MembershipId), await ms.GetPermissionsAsync(m.MembershipId), m.TokenVersion);
    }

    private sealed record Fixtures(Guid TaskId, Guid SupplierId, Guid LeaveId, Guid OwnerMembershipId, Guid SkillId);

    private async Task<Fixtures> ArrangeAsync(MembershipContext ctx)
    {
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var clinic = await sp.GetRequiredService<CrmService>()
            .CreateClinicAsync(ctx, "Sec Clinic", null, null, null, null, null, true, null);
        Assert.True(clinic.IsSuccess);
        var catalogItem = await sp.GetRequiredService<CatalogService>()
            .CreateItemAsync(ctx, "SEC-1", "Crown", "Crown", "unit", 10m, "USD", null);
        Assert.True(catalogItem.IsSuccess);
        var cases = sp.GetRequiredService<CaseService>();
        var created = await cases.CreateAsync(ctx, clinic.Value, null, "SEC-PAT", "Normal",
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)), null,
            [new CaseLineInput(catalogItem.Value, "11", "A2", null, 1, null)]);
        Assert.True(created.IsSuccess);
        Assert.True((await cases.SubmitAsync(ctx, created.Value.CaseId)).IsSuccess);
        Assert.True((await cases.AcceptAsync(ctx, created.Value.CaseId)).IsSuccess);
        var task = await sp.GetRequiredService<ProductionService>()
            .CreateTaskAsync(ctx, created.Value.CaseId, new TaskInput("Sec task", null, ctx.MembershipId, null));
        Assert.True(task.IsSuccess);
        var sup = await sp.GetRequiredService<ProcurementService>()
            .CreateSupplierAsync(ctx, "Sec Supplies", null, null, null, null, default);
        Assert.True(sup.IsSuccess);
        var leave = await sp.GetRequiredService<LeaveService>()
            .CreateAsync(ctx, "Leave", new DateOnly(2026, 11, 2), new DateOnly(2026, 11, 3), "Rest");
        Assert.True(leave.IsSuccess);
        Assert.True((await sp.GetRequiredService<LeaveService>().SubmitAsync(ctx, leave.Value.RequestId)).IsSuccess);
        var skill = await sp.GetRequiredService<SkillService>()
            .CreateSkillAsync(ctx, "Sec Milling");
        Assert.True(skill.IsSuccess);
        return new Fixtures(task.Value.TaskId, sup.Value.SupplierId, leave.Value.RequestId, ctx.MembershipId, skill.Value.SkillId);
    }

    private async Task<MembershipContext> JoinMemberlessAsync(HttpClient ownerClient, Guid orgId, string suffix)
    {
        var email = $"sec-{suffix}@lab.test";
        // Invite with the default Member role (users.read): proves gated reads stay
        // reachable and only writes/management routes 403 — a roleless invite would
        // 403 even the roster reads and prove nothing about over-blocking.
        Guid memberRoleId;
        using (var lookup = _factory.Services.CreateScope())
            memberRoleId = (await lookup.ServiceProvider.GetRequiredService<IRoleStore>()
                .ListByOrgAsync(orgId)).Single(r => r.Name == "Member").RoleId;
        var invite = await ownerClient.PostAsJsonAsync($"/api/v1/orgs/{orgId}/invitations",
            new { email, roleIds = new[] { memberRoleId } });
        Assert.Equal(HttpStatusCode.Created, invite.StatusCode);
        var accept = await ownerClient.PostAsJsonAsync("/api/v1/invitations/accept",
            new { token = _factory.MailBox.GetToken("invite", email), userName = $"sec-{suffix}", password = Pw });
        Assert.Equal(HttpStatusCode.Created, accept.StatusCode);
        // Resolve the new user by email via the user-accounts port.
        using var scope = _factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<IUserAccounts>();
        var user = await users.FindByEmailAsync(email);
        Assert.NotNull(user);
        var ms = scope.ServiceProvider.GetRequiredService<IMembershipStore>();
        var m = await ms.FindActiveAsync(user!.UserId, orgId);
        Assert.NotNull(m);
        return new MembershipContext(m!.UserId, m.MembershipId, m.OrgId, m.BranchId,
            await ms.IsOwnerAsync(m.MembershipId), await ms.GetPermissionsAsync(m.MembershipId), m.TokenVersion);
    }

    [Fact]
    public async Task Anonymous_Callers_Get_401_On_Every_New_Route()
    {
        await TestDatabaseSetup.ResetAsync();
        var anon = Anonymous;
        var owner = _factory.CreateClient();
        var (userId, orgId) = await RegisterOrgAsync(owner, "secowner", "secowner@lab.test", "Sec Lab");
        var ctx = await CtxAsync(userId, orgId);
        var fx = await ArrangeAsync(ctx);

        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anon.GetAsync($"/api/v1/suppliers/{fx.SupplierId}/intel")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anon.GetAsync($"/api/v1/orgs/{orgId}/audit/export")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anon.GetAsync($"/api/v1/memberships/{fx.OwnerMembershipId}/home")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anon.PutAsJsonAsync($"/api/v1/memberships/{fx.OwnerMembershipId}/home", new { shortcutIds = new[] { "queue" } })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anon.GetAsync($"/api/v1/orgs/{orgId}/leave-requests")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anon.PostAsJsonAsync($"/api/v1/orgs/{orgId}/leave-requests",
                new { kind = "Leave", fromDate = "2026-11-02", toDate = "2026-11-03", reason = (string?)null })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anon.PostAsJsonAsync($"/api/v1/leave-requests/{fx.LeaveId}/submit", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anon.GetAsync($"/api/v1/tasks/{fx.TaskId}/checklist")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anon.PostAsJsonAsync($"/api/v1/tasks/{fx.TaskId}/checklist", new { text = "x" })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anon.GetAsync($"/api/v1/orgs/{orgId}/inventory/demand?windowDays=30&leadTimeDays=7")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anon.GetAsync($"/api/v1/orgs/{orgId}/skills")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anon.GetAsync($"/api/v1/memberships/{fx.OwnerMembershipId}/capabilities")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anon.PostAsJsonAsync($"/api/v1/orgs/{orgId}/skills", new { name = "x" })).StatusCode);
    }

    [Fact]
    public async Task Least_Privilege_Member_Reaches_Own_Rows_But_No_Gated_Routes()
    {
        await TestDatabaseSetup.ResetAsync();
        var owner = _factory.CreateClient();
        var (userId, orgId) = await RegisterOrgAsync(owner, "secowner2", "secowner2@lab.test", "Sec Lab 2");
        var ctx = await CtxAsync(userId, orgId);
        var fx = await ArrangeAsync(ctx);
        var ownerAuthed = await LoginClientAsync("secowner2", Pw, orgId);
        var memberCtx = await JoinMemberlessAsync(ownerAuthed, orgId, "member");
        var member = await LoginClientAsync($"sec-member", Pw, orgId);

        // Self-service rows: reachable (proves no over-blocking).
        Assert.Equal(HttpStatusCode.OK,
            (await member.GetAsync($"/api/v1/memberships/{memberCtx.MembershipId}/home")).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await member.GetAsync($"/api/v1/orgs/{orgId}/leave-requests")).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await member.GetAsync($"/api/v1/orgs/{orgId}/skills")).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await member.GetAsync($"/api/v1/memberships/{memberCtx.MembershipId}/capabilities")).StatusCode);

        // Gated routes: forbidden. Cross-member rows: forbidden, never leaked.
        Assert.Equal(HttpStatusCode.Forbidden,
            (await member.GetAsync($"/api/v1/suppliers/{fx.SupplierId}/intel")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await member.GetAsync($"/api/v1/orgs/{orgId}/audit/export")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await member.GetAsync($"/api/v1/orgs/{orgId}/inventory/demand?windowDays=30&leadTimeDays=7")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await member.GetAsync($"/api/v1/tasks/{fx.TaskId}/checklist")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await member.PostAsJsonAsync($"/api/v1/tasks/{fx.TaskId}/checklist", new { text = "x" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await member.GetAsync($"/api/v1/memberships/{fx.OwnerMembershipId}/home")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await member.PostAsJsonAsync($"/api/v1/leave-requests/{fx.LeaveId}/approve", new { note = (string?)null })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await member.PostAsJsonAsync($"/api/v1/orgs/{orgId}/skills", new { name = "Hijack" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await member.PostAsJsonAsync($"/api/v1/memberships/{memberCtx.MembershipId}/skills", new { skillId = fx.SkillId, level = (string?)null })).StatusCode);
        // Unknown ids stay blind even for existence oracles.
        Assert.Equal(HttpStatusCode.NotFound,
            (await member.GetAsync($"/api/v1/memberships/{Guid.NewGuid()}/home")).StatusCode);
    }

    [Fact]
    public async Task Cross_Org_Calls_Are_Blind_Or_Rejected_Before_Data()
    {
        await TestDatabaseSetup.ResetAsync();
        var owner = _factory.CreateClient();
        var (userId, orgId) = await RegisterOrgAsync(owner, "secowner3", "secowner3@lab.test", "Sec Lab 3");
        var ctx = await CtxAsync(userId, orgId);
        var fx = await ArrangeAsync(ctx);

        var ownerB = _factory.CreateClient();
        var (_, orgB) = await RegisterOrgAsync(ownerB, "secowner3b", "secowner3b@lab.test", "Sec Lab 3B");
        var authedB = await LoginClientAsync("secowner3b", Pw, orgB);

        // Path-org mismatch rejected before touching services...
        Assert.Equal(HttpStatusCode.Forbidden,
            (await authedB.GetAsync($"/api/v1/orgs/{orgId}/leave-requests")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await authedB.GetAsync($"/api/v1/orgs/{orgId}/audit/export")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await authedB.GetAsync($"/api/v1/orgs/{orgId}/inventory/demand?windowDays=30&leadTimeDays=7")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await authedB.GetAsync($"/api/v1/orgs/{orgId}/skills")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await authedB.PostAsJsonAsync($"/api/v1/orgs/{orgId}/skills", new { name = "Hijack" })).StatusCode);
        // ...entity routes are blind 404s (no existence oracle).
        Assert.Equal(HttpStatusCode.NotFound,
            (await authedB.GetAsync($"/api/v1/memberships/{fx.OwnerMembershipId}/home")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await authedB.GetAsync($"/api/v1/suppliers/{fx.SupplierId}/intel")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await authedB.PostAsJsonAsync($"/api/v1/leave-requests/{fx.LeaveId}/submit", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await authedB.GetAsync($"/api/v1/tasks/{fx.TaskId}/checklist")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await authedB.PostAsJsonAsync($"/api/v1/tasks/{fx.TaskId}/checklist", new { text = "x" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await authedB.GetAsync($"/api/v1/memberships/{fx.OwnerMembershipId}/capabilities")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await authedB.PostAsJsonAsync($"/api/v1/memberships/{fx.OwnerMembershipId}/skills", new { skillId = fx.SkillId, level = (string?)null })).StatusCode);
    }
}
