// G41 service-level acceptance: per-member Home shortcut layouts.
// Self-service or users.manage; foreign/unknown memberships are blind 404s;
// unknown shortcut ids and over-cap lists are rejected, never stored; missing
// row means role defaults (IsCustomized=false), an emptied row stays empty.

using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class HomeLayoutTests : IClassFixture<TestDatabase>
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
        var sp = scope.ServiceProvider;
        var auth = sp.GetRequiredService<AuthService>();
        var created = await auth.RegisterAsync(user, email, Pw);
        Assert.True(created.IsSuccess, created.Error?.Message ?? created.Error?.Code);
        await auth.RequestEmailConfirmationAsync(email,
            (userId, token) => mail.SendEmailConfirmAsync(email, userId, token));
        Assert.True((await auth.ConfirmEmailAsync(created.Value, mail.GetToken("confirm", email))).IsSuccess);
        return created.Value;
    }

    private static async Task<Guid> CreateOrgAsync(ServiceProvider root, Guid userId, string name)
    {
        using var scope = root.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<OrganizationService>()
            .CreateAsync(userId, name, "UTC");
        Assert.True(result.IsSuccess);
        return result.Value;
    }

    private static async Task<MembershipContext> CtxAsync(ServiceProvider root, Guid userId, Guid orgId)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var ms = sp.GetRequiredService<IMembershipStore>();
        var m = await ms.FindActiveAsync(userId, orgId);
        Assert.NotNull(m);
        return new MembershipContext(m!.UserId, m.MembershipId, m.OrgId, m.BranchId,
            await ms.IsOwnerAsync(m.MembershipId), await ms.GetPermissionsAsync(m.MembershipId), m.TokenVersion);
    }

    private static T Ok<T>(DentalLab.Domain.Common.Result<T> r)
    {
        Assert.True(r.IsSuccess, r.Error?.ToString() ?? r.Error?.Code);
        return r.Value!;
    }

    private static void FailCode<T>(DentalLab.Domain.Common.Result<T> r, string code)
    {
        Assert.True(r.IsFailure, "expected failure, got success");
        Assert.Equal(code, r.Error!.Code);
    }

    private static async Task<(MembershipContext Ctx, Guid UserId)> JoinAsync(
        ServiceProvider root, TestMailBox mail, MembershipContext ownerCtx, string suffix, bool admin)
    {
        Guid roleId = Guid.Empty;
        if (admin)
        {
            using var scope = root.CreateScope();
            var roles = scope.ServiceProvider.GetRequiredService<IRoleStore>();
            roleId = (await roles.ListByOrgAsync(ownerCtx.OrgId)).Single(r => r.Name == "Administrator").RoleId;
        }
        var userId = await SignupAsync(root, mail, $"home-{suffix}", $"home-{suffix}@lab.test");
        using (var scope = root.CreateScope())
        {
            var ms = scope.ServiceProvider.GetRequiredService<MembershipService>();
            var email = $"home-{suffix}@lab.test";
            Assert.True((await ms.InviteAsync(ownerCtx, email, admin ? [roleId] : [])).IsSuccess);
            Assert.True((await ms.AcceptAsync(mail.GetToken("invite", email), $"home-{suffix}", Pw)).IsSuccess);
        }
        return (await CtxAsync(root, userId, ownerCtx.OrgId), userId);
    }

    [Fact]
    public async Task Layout_Round_Trip_With_Role_Defaults_And_Validation()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "homeowner", "homeowner@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Home Lab");
        var ctx = await CtxAsync(root, userId, orgId);

        HomeLayoutService Svc(IServiceScope scope) =>
            scope.ServiceProvider.GetRequiredService<HomeLayoutService>();

        using (var scope = root.CreateScope())
        {
            // Fresh member: no row → role defaults (not customized).
            var fresh = Ok(await Svc(scope).GetAsync(ctx, ctx.MembershipId));
            Assert.False(fresh.IsCustomized);
            Assert.Empty(fresh.ShortcutIds);

            // Persist a selection (deduped, order-preserved).
            var saved = Ok(await Svc(scope).UpdateAsync(ctx, ctx.MembershipId,
                ["queue", "finance", "queue", "desk"]));
            Assert.True(saved.IsCustomized);
            Assert.Equal(["queue", "finance", "desk"], saved.ShortcutIds);

            // Explicitly clearing stays cleared (still customized, not defaults).
            var cleared = Ok(await Svc(scope).UpdateAsync(ctx, ctx.MembershipId, []));
            Assert.True(cleared.IsCustomized);
            Assert.Empty(cleared.ShortcutIds);
            var refetched = Ok(await Svc(scope).GetAsync(ctx, ctx.MembershipId));
            Assert.True(refetched.IsCustomized);
            Assert.Empty(refetched.ShortcutIds);

            // Unknown ids and over-cap lists are rejected, never stored.
            FailCode(await Svc(scope).UpdateAsync(ctx, ctx.MembershipId, ["nope"]), "validation");
            FailCode(await Svc(scope).UpdateAsync(ctx, ctx.MembershipId,
                [.. HomeShortcutCatalog.All, "xx1", "xx2", "xx3"]), "validation");
            // Absent list replaces with empty (PUT replace semantics), like [].
            var nulled = Ok(await Svc(scope).UpdateAsync(ctx, ctx.MembershipId, null));
            Assert.True(nulled.IsCustomized);
            Assert.Empty(nulled.ShortcutIds);
        }

        // Catalog honesty: every id resolves, admin/member defaults are catalog subsets.
        Assert.Equal(10, HomeShortcutCatalog.All.Count);
        Assert.All(HomeShortcutCatalog.AdministratorDefaults, id => Assert.Contains(id, HomeShortcutCatalog.All));
        Assert.All(HomeShortcutCatalog.MemberDefaults, id => Assert.Contains(id, HomeShortcutCatalog.All));
    }

    [Fact]
    public async Task Layout_Access_Is_Self_Or_Manager_With_Blind_Foreign()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "homeowner2", "homeowner2@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Home Lab 2");
        var ctx = await CtxAsync(root, userId, orgId);

        var (memberCtx, _) = await JoinAsync(root, mail, ctx, "member2", admin: false);
        var (adminCtx, _) = await JoinAsync(root, mail, ctx, "admin2", admin: true);

        HomeLayoutService Svc(IServiceScope scope) =>
            scope.ServiceProvider.GetRequiredService<HomeLayoutService>();

        using (var scope = root.CreateScope())
        {
            // Plain member: own row fine, owner's row forbidden (never leaked).
            Ok(await Svc(scope).UpdateAsync(memberCtx, memberCtx.MembershipId, ["queue"]));
            FailCode(await Svc(scope).GetAsync(memberCtx, ctx.MembershipId), "forbidden");
            FailCode(await Svc(scope).UpdateAsync(memberCtx, ctx.MembershipId, ["queue"]), "forbidden");
            FailCode(await Svc(scope).GetAsync(memberCtx, Guid.NewGuid()), "not-found");

            // Manager (users.manage): may read/write another member's row.
            var seen = Ok(await Svc(scope).GetAsync(adminCtx, memberCtx.MembershipId));
            Assert.Equal(["queue"], seen.ShortcutIds);
            Ok(await Svc(scope).UpdateAsync(adminCtx, memberCtx.MembershipId, ["desk"]));
            var changed = Ok(await Svc(scope).GetAsync(memberCtx, memberCtx.MembershipId));
            Assert.Equal(["desk"], changed.ShortcutIds);
        }

        // Foreign org caller: blind 404 on both paths.
        var userB = await SignupAsync(root, mail, "homeowner2b", "homeowner2b@lab.test");
        var orgB = await CreateOrgAsync(root, userB, "Home Lab 2B");
        var ctxB = await CtxAsync(root, userB, orgB);
        using (var scope = root.CreateScope())
        {
            FailCode(await Svc(scope).GetAsync(ctxB, ctx.MembershipId), "not-found");
            FailCode(await Svc(scope).UpdateAsync(ctxB, ctx.MembershipId, ["queue"]), "not-found");
        }
    }
}
