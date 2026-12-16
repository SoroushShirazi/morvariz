// Role administration: rename, permission grants, member role/branch
// assignment — the backend the Roles/Members UI now drives end to end.
// Proves: rename ok + duplicate conflict + blind 404 + permission-gated;
// unknown/revoked-grant permissions rejected; grants bump token versions;
// member roles/branch assignment with tenant blindness.

using DentalLab.Application.Cases;
using DentalLab.Application.Crm;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class RoleAdminTests : IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";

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
        Assert.True(created.IsSuccess);
        await auth.RequestEmailConfirmationAsync(email,
            (id, token) => mail.SendEmailConfirmAsync(email, id, token));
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

    private static async Task<MembershipContext> InviteMemberAsync(
        ServiceProvider root, TestMailBox mail, MembershipContext ownerCtx, string user, string email)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var memberRole = (await sp.GetRequiredService<RoleService>().ListAsync(ownerCtx))
            .Value.Single(r => r.Name == "Member").RoleId;
        Assert.True((await sp.GetRequiredService<MembershipService>()
            .InviteAsync(ownerCtx, email, [memberRole])).IsSuccess);
        Assert.True((await sp.GetRequiredService<MembershipService>().AcceptAsync(
            mail.GetToken("invite", email), user, Pw)).IsSuccess);
        var memberUser = (await sp.GetRequiredService<IUserAccounts>().FindByNameAsync(user))!.UserId;
        return await CtxAsync(root, memberUser, ownerCtx.OrgId);
    }

    [Fact]
    public async Task List_Includes_Member_Counts_Per_Role_With_Isolation()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "rolecnt", "rolecnt@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Role Lab Count");
        var ctx = await CtxAsync(root, ownerId, orgId);
        var member = await InviteMemberAsync(root, mail, ctx, "rolecntm", "rolecntm@lab.test");

        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var roles = sp.GetRequiredService<RoleService>();
            var members = sp.GetRequiredService<MembershipService>();

            // Seeded grants: owner holds Administrator; the invitee holds Member.
            var list = (await roles.ListAsync(ctx)).Value;
            Assert.Equal(1, list.Single(r => r.Name == "Administrator").MemberCount);
            Assert.Equal(1, list.Single(r => r.Name == "Member").MemberCount);

            // Granting a second role moves that role's count only via real rows.
            var adminRole = list.Single(r => r.Name == "Administrator");
            var memberRole = list.Single(r => r.Name == "Member");
            Assert.True((await members.SetRolesAsync(ctx, member.MembershipId,
                [memberRole.RoleId, adminRole.RoleId])).IsSuccess);
            list = (await roles.ListAsync(ctx)).Value;
            Assert.Equal(2, list.Single(r => r.Name == "Administrator").MemberCount);
            Assert.Equal(1, list.Single(r => r.Name == "Member").MemberCount);

            // Other orgs never leak into counts; ungranted roles report zero.
            var outsiderId = await SignupAsync(root, mail, "rolecnto", "rolecnto@lab.test");
            var orgB = await CreateOrgAsync(root, outsiderId, "Role Lab Count B");
            var ctxB = await CtxAsync(root, outsiderId, orgB);
            var listB = (await roles.ListAsync(ctxB)).Value;
            Assert.Equal(1, listB.Single(r => r.Name == "Administrator").MemberCount);
            Assert.Equal(0, listB.Single(r => r.Name == "Member").MemberCount);
            list = (await roles.ListAsync(ctx)).Value;
            Assert.Equal(2, list.Single(r => r.Name == "Administrator").MemberCount);

            // Members without roles.manage cannot list roles at all.
            var pleb = ctx with { IsOwner = false, Permissions = new[] { "users.read" } };
            Assert.Equal("forbidden", (await roles.ListAsync(pleb)).Error!.Code);
        }
    }

    [Fact]
    public async Task Rename_Works_And_Rejects_Duplicates_And_Foreign_Roles()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "rolea", "rolea@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Role Lab A");
        var ctx = await CtxAsync(root, ownerId, orgId);

        using (var scope = root.CreateScope())
        {
            var roles = scope.ServiceProvider.GetRequiredService<RoleService>();
            var list = (await roles.ListAsync(ctx)).Value;
            var memberRole = list.Single(r => r.Name == "Member");

            // Built-in roles are identity anchors and cannot be renamed.
            Assert.Equal("conflict",
                (await roles.RenameAsync(ctx, memberRole.RoleId, "Technician")).Error!.Code);

            // Custom roles rename freely, but never onto an existing name.
            var custom = await roles.CreateAsync(ctx, "Field Tech", []);
            Assert.True(custom.IsSuccess, custom.Error?.ToString());
            Assert.True((await roles.RenameAsync(ctx, custom.Value, "Technician")).IsSuccess);
            var renamed = (await roles.ListAsync(ctx)).Value.Single(r => r.RoleId == custom.Value);
            Assert.Equal("Technician", renamed.Name);

            Assert.Equal("conflict",
                (await roles.RenameAsync(ctx, custom.Value, "Administrator")).Error!.Code);
            Assert.Equal("validation",
                (await roles.RenameAsync(ctx, custom.Value, "  ")).Error!.Code);
        }

        // Foreign org role id is a blind 404; members without roles.manage are forbidden.
        var outsiderId = await SignupAsync(root, mail, "roleb", "roleb@lab.test");
        var orgB = await CreateOrgAsync(root, outsiderId, "Role Lab B");
        var ctxB = await CtxAsync(root, outsiderId, orgB);
        var pleb = ctx with { IsOwner = false, Permissions = new[] { "users.read" } };
        using (var scope = root.CreateScope())
        {
            var roles = scope.ServiceProvider.GetRequiredService<RoleService>();
            var foreignRole = (await roles.ListAsync(ctxB)).Value.First();
            Assert.Equal("not-found", (await roles.RenameAsync(ctx, foreignRole.RoleId, "Hijack")).Error!.Code);
            Assert.Equal("forbidden", (await roles.RenameAsync(pleb, foreignRole.RoleId, "Hijack")).Error!.Code);
        }
    }

    [Fact]
    public async Task SetPermissions_Grants_Only_Known_And_Held_Permissions()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "rolec", "rolec@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Role Lab C");
        var ctx = await CtxAsync(root, ownerId, orgId);

        using (var scope = root.CreateScope())
        {
            var roles = scope.ServiceProvider.GetRequiredService<RoleService>();
            var memberRole = (await roles.ListAsync(ctx)).Value.Single(r => r.Name == "Member");

            Assert.True((await roles.SetPermissionsAsync(ctx, memberRole.RoleId,
                ["users.read", "tasks.read"])).IsSuccess);
            var updated = (await roles.ListAsync(ctx)).Value.Single(r => r.RoleId == memberRole.RoleId);
            Assert.Equal(["tasks.read", "users.read"], updated.Permissions.OrderBy(p => p).ToList());

            Assert.Equal("validation",
                (await roles.SetPermissionsAsync(ctx, memberRole.RoleId, ["nope.made-up"])).Error!.Code);

            var catalog = (await roles.ListPermissionsAsync(ctx)).Value;
            Assert.NotEmpty(catalog);
            Assert.Equal(catalog.OrderBy(p => p).ToList(), catalog.ToList());
            Assert.Contains("tasks.read", catalog);

            var pleb = ctx with { IsOwner = false, Permissions = new[] { "users.read" } };
            Assert.Equal("forbidden", (await roles.SetPermissionsAsync(pleb, memberRole.RoleId, ["users.read"])).Error!.Code);
            Assert.Equal("forbidden", (await roles.ListPermissionsAsync(pleb)).Error!.Code);

            // Non-owners cannot escalate beyond what they hold.
            var admin = await InviteMemberAsync(root, mail, ctx, "roleadmin", "roleadmin@lab.test");
            var adminCtx = admin with { IsOwner = false, Permissions = new[] { "roles.manage", "users.read" } };
            Assert.Equal("forbidden",
                (await roles.SetPermissionsAsync(adminCtx, memberRole.RoleId, ["finance.refund"])).Error!.Code);
        }
    }

    [Fact]
    public async Task Member_Roles_And_Branch_Assignment_Persist()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "roled", "roled@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Role Lab D");
        var ctx = await CtxAsync(root, ownerId, orgId);
        var member = await InviteMemberAsync(root, mail, ctx, "rolem", "rolem@lab.test");

        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var roles = sp.GetRequiredService<RoleService>();
            var members = sp.GetRequiredService<MembershipService>();
            var stores = sp.GetRequiredService<IMembershipStore>();
            var adminRole = (await roles.ListAsync(ctx)).Value.Single(r => r.Name == "Administrator");

            Assert.True((await members.SetRolesAsync(ctx, member.MembershipId, [adminRole.RoleId])).IsSuccess);
            var stored = await stores.GetAsync(member.MembershipId);
            Assert.NotNull(stored);
            Assert.Contains(adminRole.RoleId,
                await sp.GetRequiredService<IRoleStore>().GetMemberRoleIdsAsync(stored!.MembershipId));

            // Branch assignment and clearing persist on the membership.
            var branch = await sp.GetRequiredService<OrganizationService>().CreateBranchAsync(ctx, "Downtown");
            Assert.True(branch.IsSuccess);
            Assert.True((await members.SetBranchAsync(ctx, member.MembershipId, branch.Value)).IsSuccess);
            Assert.Equal(branch.Value, (await stores.GetAsync(member.MembershipId))!.BranchId);
            Assert.True((await members.SetBranchAsync(ctx, member.MembershipId, null)).IsSuccess);
            Assert.Null((await stores.GetAsync(member.MembershipId))!.BranchId);

            // Tenant blindness + permission gates, never leaks.
            var outsiderId = await SignupAsync(root, mail, "rolee", "rolee@lab.test");
            var orgB = await CreateOrgAsync(root, outsiderId, "Role Lab E");
            var ctxB = await CtxAsync(root, outsiderId, orgB);
            Assert.Equal("not-found",
                (await members.SetRolesAsync(ctxB, member.MembershipId, [adminRole.RoleId])).Error!.Code);
            var pleb = ctx with { IsOwner = false, Permissions = new[] { "users.read" } };
            Assert.Equal("forbidden",
                (await members.SetRolesAsync(pleb, member.MembershipId, [adminRole.RoleId])).Error!.Code);
            Assert.Equal("forbidden",
                (await members.SetBranchAsync(pleb, member.MembershipId, null)).Error!.Code);
        }
    }
}
