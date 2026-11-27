// M38: saved task-queue views — private per membership, validated filter shape,
// blind 404s across members/orgs, 20-view cap, name/filter validation.

using DentalLab.Application.Cases;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class TaskSavedViewTests : IClassFixture<TestDatabase>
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

    private static TaskSavedViewService Svc(ServiceProvider root)
    {
        var scope = root.CreateScope();
        return scope.ServiceProvider.GetRequiredService<TaskSavedViewService>();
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
    public async Task View_Lifecycle_Create_List_Update_Delete()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "view1", "view1@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "View Lab 1");
        var ctx = await CtxAsync(root, userId, orgId);

        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<TaskSavedViewService>();
            var created = await svc.CreateAsync(ctx, new TaskViewInput("My overdue", "me", "", true));
            Assert.True(created.IsSuccess, created.Error?.ToString());
            Assert.Equal("My overdue", created.Value.Name);
            Assert.Equal("me", created.Value.AssignedTo);
            Assert.True(created.Value.OverdueOnly);

            var list = await svc.ListAsync(ctx);
            Assert.True(list.IsSuccess);
            var row = Assert.Single(list.Value);
            Assert.Equal(created.Value.ViewId, row.ViewId);

            var updated = await svc.UpdateAsync(ctx, created.Value.ViewId,
                new TaskViewInput("Blocked work", "", "Blocked", false));
            Assert.True(updated.IsSuccess, updated.Error?.ToString());
            Assert.Equal("Blocked work", updated.Value.Name);
            Assert.Equal("Blocked", updated.Value.Status);

            Assert.True((await svc.DeleteAsync(ctx, created.Value.ViewId)).IsSuccess);
            var empty = await svc.ListAsync(ctx);
            Assert.True(empty.IsSuccess);
            Assert.Empty(empty.Value);
        }
    }

    [Fact]
    public async Task Views_Are_Private_Per_Member_And_Blind_Across_Orgs()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "viewa", "viewa@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "View Lab A");
        var owner = await CtxAsync(root, ownerId, orgId);

        Guid viewId;
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<TaskSavedViewService>();
            viewId = (await svc.CreateAsync(owner, new TaskViewInput("Mine", "me", "", true))).Value.ViewId;
        }

        // Second member of the same org sees nothing and cannot touch the view.
        // Grant tasks.read so the empty list proves privacy, not missing permission.
        var other = await InviteMemberAsync(root, mail, owner, "viewb", "viewb@lab.test");
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var roles = sp.GetRequiredService<RoleService>();
            var memberRole = (await roles.ListAsync(owner)).Value.Single(r => r.Name == "Member").RoleId;
            Assert.True((await roles.SetPermissionsAsync(owner, memberRole, ["users.read", "tasks.read"])).IsSuccess);
        }
        other = await CtxAsync(root, other.UserId, orgId);
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<TaskSavedViewService>();
            var list = await svc.ListAsync(other);
            Assert.True(list.IsSuccess);
            Assert.Empty(list.Value);
            Assert.Equal("not-found", (await svc.UpdateAsync(other, viewId,
                new TaskViewInput("Hijack", "", "", false))).Error!.Code);
            Assert.Equal("not-found", (await svc.DeleteAsync(other, viewId)).Error!.Code);
        }

        // Foreign org is blind too.
        var outsiderId = await SignupAsync(root, mail, "viewc", "viewc@lab.test");
        var orgB = await CreateOrgAsync(root, outsiderId, "View Lab B");
        var outsider = await CtxAsync(root, outsiderId, orgB);
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<TaskSavedViewService>();
            Assert.Equal("not-found", (await svc.UpdateAsync(outsider, viewId,
                new TaskViewInput("Hijack", "", "", false))).Error!.Code);
        }
    }

    [Fact]
    public async Task View_Validation_And_Cap_Are_Enforced()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "viewd", "viewd@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "View Lab D");
        var ctx = await CtxAsync(root, userId, orgId);

        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<TaskSavedViewService>();
            Assert.Equal("validation", (await svc.CreateAsync(ctx,
                new TaskViewInput("", "me", "", false))).Error!.Code);
            Assert.Equal("validation", (await svc.CreateAsync(ctx,
                new TaskViewInput("Bad status", "", "Flying", false))).Error!.Code);
            Assert.Equal("validation", (await svc.CreateAsync(ctx,
                new TaskViewInput("Bad assignee", "someone-else", "", false))).Error!.Code);
            for (var i = 0; i < 20; i++)
                Assert.True((await svc.CreateAsync(ctx,
                    new TaskViewInput($"View {i}", "", "", false))).IsSuccess);
            Assert.Equal("validation", (await svc.CreateAsync(ctx,
                new TaskViewInput("Twenty-first", "", "", false))).Error!.Code);
        }

        // Without tasks.read the whole surface is forbidden.
        var pleb = ctx with { IsOwner = false, Permissions = new[] { "cases.read" } };
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<TaskSavedViewService>();
            Assert.Equal("forbidden", (await svc.ListAsync(pleb)).Error!.Code);
            Assert.Equal("forbidden", (await svc.CreateAsync(pleb,
                new TaskViewInput("Nope", "", "", false))).Error!.Code);
        }
    }
}
