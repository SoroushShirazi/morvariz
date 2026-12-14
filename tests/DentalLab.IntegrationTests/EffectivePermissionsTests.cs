// Effective-permissions attribution: the read-only explanation of WHY a member
// holds each permission (which roles grant it, whether ownership alone grants it).
// Proves: owner sees the full catalog with viaOwner; members see exactly the union
// of their role grants with correct sources; attribution follows role changes;
// tenant-blind 404; users.read gated.

using DentalLab.Application.Cases;
using DentalLab.Application.Crm;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class EffectivePermissionsTests : IClassFixture<TestDatabase>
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
        ServiceProvider root, TestMailBox mail, MembershipContext ownerCtx, string user, string email, Guid roleId)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        Assert.True((await sp.GetRequiredService<MembershipService>()
            .InviteAsync(ownerCtx, email, [roleId])).IsSuccess);
        Assert.True((await sp.GetRequiredService<MembershipService>().AcceptAsync(
            mail.GetToken("invite", email), user, Pw)).IsSuccess);
        var memberUser = (await sp.GetRequiredService<IUserAccounts>().FindByNameAsync(user))!.UserId;
        return await CtxAsync(root, memberUser, ownerCtx.OrgId);
    }

    [Fact]
    public async Task Owner_Sees_Full_Catalog_Via_Owner_While_Member_Sees_Role_Union_With_Sources()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "effowner", "effowner@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Eff Lab");
        var ctx = await CtxAsync(root, ownerId, orgId);

        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var members = sp.GetRequiredService<MembershipService>();
            var roles = sp.GetRequiredService<RoleService>();

            // Owner: full catalog, every entry viaOwner — even with zero roles held
            // directly the bypass grants everything (mirrors MembershipContext.Has).
            var ownerView = (await members.GetEffectivePermissionsAsync(ctx, ctx.MembershipId)).Value;
            Assert.True(ownerView.IsOwner);
            var catalog = (await roles.ListPermissionsAsync(ctx)).Value;
            Assert.Equal(catalog.Count, ownerView.Permissions.Count);
            Assert.All(ownerView.Permissions, e => Assert.True(e.ViaOwner));
            Assert.Contains(ownerView.Permissions, e => e.Permission == "finance.read");

            // Member role holds users.read (+ tasks.read after grant below); give the
            // member the stock Member role first.
            var memberRole = (await roles.ListAsync(ctx)).Value.Single(r => r.Name == "Member");
            var member = await InviteMemberAsync(root, mail, ctx, "effmember", "effmember@lab.test", memberRole.RoleId);

            var memberView = (await members.GetEffectivePermissionsAsync(ctx, member.MembershipId)).Value;
            Assert.False(memberView.IsOwner);
            Assert.All(memberView.Permissions, e => Assert.False(e.ViaOwner));
            var read = memberView.Permissions.Single(e => e.Permission == "users.read");
            Assert.Contains(read.GrantedBy, g => g.RoleId == memberRole.RoleId && g.RoleName == "Member");

            // Grant an extra permission to the Member role: attribution follows.
            Assert.True((await roles.SetPermissionsAsync(ctx, memberRole.RoleId, ["users.read", "tasks.read"])).IsSuccess);
            var after = (await members.GetEffectivePermissionsAsync(ctx, member.MembershipId)).Value;
            var task = after.Permissions.Single(e => e.Permission == "tasks.read");
            Assert.Equal("Member", task.GrantedBy.Single().RoleName);
            Assert.DoesNotContain(after.Permissions, e => e.Permission == "finance.read");

            // Least-privilege viewer without users.read is forbidden, not leaked.
            var pleb = ctx with { IsOwner = false, Permissions = new[] { "tasks.read" } };
            Assert.Equal("forbidden",
                (await members.GetEffectivePermissionsAsync(pleb, member.MembershipId)).Error!.Code);
        }
    }

    [Fact]
    public async Task EffectivePermissions_Are_Tenant_Blind()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "effa", "effa@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Eff Lab A");
        var ctx = await CtxAsync(root, ownerId, orgId);

        var outsiderId = await SignupAsync(root, mail, "effb", "effb@lab.test");
        var orgB = await CreateOrgAsync(root, outsiderId, "Eff Lab B");
        var ctxB = await CtxAsync(root, outsiderId, orgB);

        using var scope = root.CreateScope();
        var members = scope.ServiceProvider.GetRequiredService<MembershipService>();
        // Cross-org id is a blind 404, never a cross-tenant read.
        Assert.Equal("not-found",
            (await members.GetEffectivePermissionsAsync(ctxB, ctx.MembershipId)).Error!.Code);
        Assert.Equal("not-found",
            (await members.GetEffectivePermissionsAsync(ctx, ctxB.MembershipId)).Error!.Code);
    }
}
