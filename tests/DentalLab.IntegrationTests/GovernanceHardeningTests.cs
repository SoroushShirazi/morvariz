// Governance hardening: suspended-org write gates, remove/revoke lifecycle,
// audit filter contract, and endpoint auth. Synthetic fixtures, isolated Test DB.

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Organization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class GovernanceHardeningTests : IClassFixture<TestDatabase>, IClassFixture<ApiFactory>
{
    private const string Pw = "Str0ngPassw0rd!";
    private readonly ApiFactory _factory;

    public GovernanceHardeningTests(TestDatabase database, ApiFactory factory)
    {
        _ = database;
        _factory = factory;
    }

    private static (ServiceProvider Root, TestMailBox Mail) New()
    {
        var root = TestServices.Build(new TestOptions());
        return (root, root.GetRequiredService<TestMailBox>());
    }

    private static async Task<Guid> SignupAsync(ServiceProvider root, TestMailBox mail, string user, string email)
    {
        using var scope = root.CreateScope();
        var auth = scope.ServiceProvider.GetRequiredService<AuthService>();
        var created = await auth.RegisterAsync(user, email, Pw);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        await auth.RequestEmailConfirmationAsync(email,
            (userId, token) => mail.SendEmailConfirmAsync(email, userId, token));
        Assert.True((await auth.ConfirmEmailAsync(created.Value, mail.GetToken("confirm", email))).IsSuccess);
        return created.Value;
    }

    private static async Task<Guid> CreateOrgAsync(ServiceProvider root, Guid userId, string name)
    {
        using var scope = root.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<OrganizationService>().CreateAsync(userId, name, "UTC");
        Assert.True(result.IsSuccess);
        return result.Value;
    }

    private static async Task<MembershipContext> CtxAsync(ServiceProvider root, Guid userId, Guid orgId)
    {
        using var scope = root.CreateScope();
        var ms = scope.ServiceProvider.GetRequiredService<IMembershipStore>();
        var m = await ms.FindActiveAsync(userId, orgId);
        Assert.NotNull(m);
        return new MembershipContext(m!.UserId, m.MembershipId, m.OrgId, m.BranchId,
            await ms.IsOwnerAsync(m.MembershipId), await ms.GetPermissionsAsync(m.MembershipId), m.TokenVersion);
    }

    private static async Task SuspendOrgAsync(ServiceProvider root, Guid orgId)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var org = await sp.GetRequiredService<IOrganizationStore>().GetAsync(orgId);
        Assert.NotNull(org);
        org!.Status = OrgStatus.Suspended;
        await sp.GetRequiredService<IOrganizationStore>().UpdateAsync(org);
        await sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
    }

    [Fact]
    public async Task Suspended_Org_Blocks_Governance_Writes_But_Keeps_Reads()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "govown", "govown@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Gov Lab");
        var ownerCtx = await CtxAsync(root, ownerId, orgId);
        await SuspendOrgAsync(root, orgId);
        var ctx = await CtxAsync(root, ownerId, orgId);

        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var members = sp.GetRequiredService<MembershipService>();
        var roles = sp.GetRequiredService<RoleService>();
        var leaves = sp.GetRequiredService<LeaveService>();

        Assert.Equal("forbidden", (await members.InviteAsync(ctx, "x@lab.test", [])).Error!.Code);
        Assert.Equal("forbidden", (await members.SuspendAsync(ctx, ctx.MembershipId, "r", default)).Error!.Code);
        Assert.Equal("forbidden", (await roles.CreateAsync(ctx, "Temp", ["tasks.read"], default)).Error!.Code);
        Assert.Equal("forbidden", (await leaves.CreateAsync(ctx, "Leave",
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)),
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2)), null, default)).Error!.Code);

        // Reads still work while suspended.
        Assert.True((await members.ListMembersAsync(ctx, default)).IsSuccess);
        Assert.True((await roles.ListAsync(ctx, default)).IsSuccess);
    }

    [Fact]
    public async Task Suspend_Remove_And_Revoke_Lifecycle_Holds()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "govown2", "govown2@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Gov Lab 2");
        var ownerCtx = await CtxAsync(root, ownerId, orgId);

        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var members = sp.GetRequiredService<MembershipService>();
        var memberRoleId = (await sp.GetRequiredService<RoleService>().ListAsync(ownerCtx)).Value.Single(r => r.Name == "Member").RoleId;
        Assert.True((await members.InviteAsync(ownerCtx, "govmem@lab.test", [memberRoleId])).IsSuccess);
        // Inviting twice is a pending-invitation conflict, not a duplicate row.
        Assert.Equal("conflict", (await members.InviteAsync(ownerCtx, "govmem@lab.test", [memberRoleId])).Error!.Code);

        Assert.True((await members.AcceptAsync(mail.GetToken("invite", "govmem@lab.test"), "govmem", Pw)).IsSuccess);
        var memberUser = (await sp.GetRequiredService<IUserAccounts>().FindByNameAsync("govmem"))!.UserId;
        var memberCtx = await CtxAsync(root, memberUser, orgId);

        Assert.True((await members.SuspendAsync(ownerCtx, memberCtx.MembershipId, "policy breach", default)).IsSuccess);
        Assert.True((await members.RemoveAsync(ownerCtx, memberCtx.MembershipId, "left the lab", default)).IsSuccess);

        // Removed members cannot reactivate (must be re-invited).
        Assert.Equal("conflict", (await members.ReactivateAsync(ownerCtx, memberCtx.MembershipId, default)).Error!.Code);
    }

    [Fact]
    public async Task Invitations_Revoke_Only_Pending_And_Audit_Filters_Work()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "govown3", "govown3@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Gov Lab 3");
        var ownerCtx = await CtxAsync(root, ownerId, orgId);

        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var members = sp.GetRequiredService<MembershipService>();
            var memberRoleId = (await sp.GetRequiredService<RoleService>().ListAsync(ownerCtx)).Value.Single(r => r.Name == "Member").RoleId;
            var inviteId = (await members.InviteAsync(ownerCtx, "govrev@lab.test", [memberRoleId])).Value;
            Assert.True((await members.RevokeAsync(ownerCtx, inviteId, default)).IsSuccess);
            Assert.Equal("conflict", (await members.RevokeAsync(ownerCtx, inviteId, default)).Error!.Code);
        }

        // Audit travels via the outbox relay: dispatch it before asserting.
        using (var scope = root.CreateScope())
            await scope.ServiceProvider.GetRequiredService<DentalLab.Infrastructure.Processing.OutboxRelay>()
                .DispatchDueBatchAsync(default);

        using (var scope = root.CreateScope())
        {
            var audit = scope.ServiceProvider.GetRequiredService<DentalLab.Application.Audit.IAuditReader>();
            var page = await audit.QueryAsync(orgId, "invitation.revoked", null, null, 1, 50, default);
            Assert.True(page.Total >= 1);
            Assert.All(page.Items, i => Assert.Equal("invitation.revoked", i.Action));
        }
    }

    [Fact]
    public async Task Governance_Endpoints_Enforce_Auth_And_Perms()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "govown4", "govown4@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Gov Http Lab");
        _ = await CtxAsync(root, userId, orgId);

        using var anon = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anon.GetAsync($"/api/v1/orgs/{orgId}/members")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anon.GetAsync($"/api/v1/orgs/{orgId}/audit?page=1&pageSize=25")).StatusCode);

        var authed = _factory.CreateClient();
        var login = await authed.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = "govown4@lab.test", password = Pw, organizationId = (Guid?)null });
        login.EnsureSuccessStatusCode();
        var body = await login.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        authed.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            body.GetProperty("tokens").GetProperty("accessToken").GetString()!);

        using var members = await authed.GetAsync($"/api/v1/orgs/{orgId}/members");
        Assert.Equal(HttpStatusCode.OK, members.StatusCode);

        using var bad = await authed.GetAsync($"/api/v1/orgs/{orgId}/audit?page=0&pageSize=500");
        Assert.True(bad.IsSuccessStatusCode);

        // Foreign org id: forbidden, never another tenant's roster.
        using var foreign = await authed.GetAsync($"/api/v1/orgs/{Guid.NewGuid()}/members");
        Assert.Equal(HttpStatusCode.Forbidden, foreign.StatusCode);
    }
}
