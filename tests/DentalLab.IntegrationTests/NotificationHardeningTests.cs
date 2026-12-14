// Batch69 §14 hardening: existing-org permission backfill, mark-unread round-trip,
// and same-key concurrent creation. Synthetic fixtures, isolated Test DB.

using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Notifications;
using DentalLab.Domain.Common;
using DentalLab.Domain.Organization;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class NotificationHardeningTests : IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";

    public NotificationHardeningTests(TestDatabase database)
    {
        _ = database;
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

    private static async Task<Guid> MemberRoleIdAsync(ServiceProvider root, MembershipContext ownerCtx)
    {
        using var scope = root.CreateScope();
        return (await scope.ServiceProvider.GetRequiredService<RoleService>()
            .ListAsync(ownerCtx)).Value.Single(r => r.Name == "Member").RoleId;
    }

    private static async Task<IReadOnlyList<string>> RolePermissionsAsync(
        ServiceProvider root, MembershipContext ownerCtx, string roleName)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var roleId = (await sp.GetRequiredService<RoleService>().ListAsync(ownerCtx)).Value.Single(r => r.Name == roleName).RoleId;
        return await sp.GetRequiredService<IRoleStore>().GetPermissionsAsync(roleId);
    }

    [Fact]
    public async Task New_Orgs_Seed_Notification_Read_On_Staff_Roles()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "hardown", "hardown@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Hardening Lab");
        var ownerCtx = await CtxAsync(root, ownerId, orgId);

        foreach (var name in new[] { "Administrator", "Member" })
            Assert.Contains("notifications.read", await RolePermissionsAsync(root, ownerCtx, name));
        // Dentist/portal ceiling untouched.
        Assert.DoesNotContain("notifications.read", await RolePermissionsAsync(root, ownerCtx, "Dentist"));
    }

    [Fact]
    public async Task Existing_Orgs_Gain_Access_Idempotently_On_Invite()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "hardown2", "hardown2@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Hardening Lab 2");
        var ownerCtx = await CtxAsync(root, ownerId, orgId);
        var memberRoleId = await MemberRoleIdAsync(root, ownerCtx);

        // Simulate a pre-Batch68 org: strip the permission the seed would have granted.
        using (var scope = root.CreateScope())
        {
            var roles = scope.ServiceProvider.GetRequiredService<RoleService>();
            Assert.True((await roles.SetPermissionsAsync(ownerCtx, memberRoleId, ["users.read"])).IsSuccess);
            Assert.DoesNotContain("notifications.read",
                await scope.ServiceProvider.GetRequiredService<IRoleStore>().GetPermissionsAsync(memberRoleId));
        }

        // Inviting (privileged inviter path) backfills the staff roles — additively only.
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            Assert.True((await sp.GetRequiredService<MembershipService>()
                .InviteAsync(ownerCtx, "hardmem@lab.test", [memberRoleId])).IsSuccess);
            var store = sp.GetRequiredService<IRoleStore>();
            Assert.Contains("notifications.read", await store.GetPermissionsAsync(memberRoleId));
            var adminId = (await sp.GetRequiredService<RoleService>().ListAsync(ownerCtx)).Value.Single(r => r.Name == "Administrator").RoleId;
            Assert.Contains("notifications.read", await store.GetPermissionsAsync(adminId));
            var dentistId = (await sp.GetRequiredService<RoleService>().ListAsync(ownerCtx)).Value.Single(r => r.Name == "Dentist").RoleId;
            Assert.DoesNotContain("notifications.read", await store.GetPermissionsAsync(dentistId));
            Assert.Contains("users.read", await store.GetPermissionsAsync(memberRoleId));
        }

        // Re-inviting is a no-op for the backfill (idempotent): permissions survive intact.
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            Assert.True((await sp.GetRequiredService<MembershipService>()
                .InviteAsync(ownerCtx, "hardmem2@lab.test", [memberRoleId])).IsSuccess);
            Assert.Contains("notifications.read",
                await sp.GetRequiredService<IRoleStore>().GetPermissionsAsync(memberRoleId));
        }

        // The pre-existing member can now actually use the inbox (non-owner, role-granted).
        Assert.True((await AcceptAndVerifyAsync(root, mail, "hardmem@lab.test", "hardmem", orgId)).IsSuccess);
    }

    private static async Task<Result<bool>> AcceptAndVerifyAsync(
        ServiceProvider root, TestMailBox mail, string email, string user, Guid orgId)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var accepted = await sp.GetRequiredService<MembershipService>()
            .AcceptAsync(mail.GetToken("invite", email), user, Pw);
        if (!accepted.IsSuccess) return Result<bool>.Fail(accepted.Error);
        var memberUser = (await sp.GetRequiredService<IUserAccounts>().FindByNameAsync(user))!.UserId;
        var memberCtx = await CtxAsync(root, memberUser, orgId);
        Assert.Contains("notifications.read", memberCtx.Permissions);
        var inbox = await sp.GetRequiredService<NotificationService>().ListAsync(memberCtx, null, null, null, null, 1, 50);
        Assert.True(inbox.IsSuccess);
        Assert.Empty(inbox.Value.Items);
        return Result<bool>.Ok(true);
    }

    [Fact]
    public async Task Mark_Unread_Round_Trip_Restores_Unread_State()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "hardown3", "hardown3@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Hardening Lab 3");
        var ownerCtx = await CtxAsync(root, ownerId, orgId);

        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var svc = sp.GetRequiredService<NotificationService>();
        var created = await svc.CreateAsync(orgId, ownerId, NotificationEvents.TaskAssigned,
            "production", "task", Guid.NewGuid(), Guid.NewGuid(), ownerCtx.MembershipId);
        Assert.True(created.IsSuccess);
        await sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
        var id = created.Value.NotificationId;

        Assert.True((await svc.SetReadAsync(ownerCtx, id, true)).IsSuccess);
        Assert.Equal(0, (await svc.CountUnreadAsync(ownerCtx)).Value);
        var readList = await svc.ListAsync(ownerCtx, null, false, null, null, 1, 50);
        Assert.Single(readList.Value.Items);

        // Mark-unread is a real backend transition, not a UI-only flag.
        Assert.True((await svc.SetReadAsync(ownerCtx, id, false)).IsSuccess);
        Assert.Equal(1, (await svc.CountUnreadAsync(ownerCtx)).Value);
        var unreadList = await svc.ListAsync(ownerCtx, null, true, null, null, 1, 50);
        Assert.Single(unreadList.Value.Items);
        Assert.Null(unreadList.Value.Items[0].ReadAtUtc);
    }

    [Fact]
    public async Task Concurrent_Same_Key_Creates_Exactly_One_Row_With_Controlled_Conflict()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "hardown4", "hardown4@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Hardening Lab 4");
        var ownerCtx = await CtxAsync(root, ownerId, orgId);

        // Two overlapping units of work stage the same key; both pass the
        // check-then-insert read (neither has committed yet).
        using var scopeA = root.CreateScope();
        using var scopeB = root.CreateScope();
        var svcA = scopeA.ServiceProvider.GetRequiredService<NotificationService>();
        var svcB = scopeB.ServiceProvider.GetRequiredService<NotificationService>();
        var resourceId = Guid.NewGuid();
        Assert.True((await svcA.CreateAsync(orgId, ownerId, NotificationEvents.TaskAssigned,
            "production", "task", resourceId, Guid.NewGuid(), ownerCtx.MembershipId)).IsSuccess);
        Assert.True((await svcB.CreateAsync(orgId, ownerId, NotificationEvents.TaskAssigned,
            "production", "task", resourceId, Guid.NewGuid(), ownerCtx.MembershipId)).IsSuccess);

        await scopeA.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
        var conflict = await Record.ExceptionAsync(() =>
            scopeB.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync());

        // Exactly one row: no duplicates from duplicate delivery.
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<NotificationService>();
            Assert.Equal(1, (await svc.CountUnreadAsync(ownerCtx)).Value);
        }

        // The loser fails closed as a concurrency conflict (EfUnitOfWork translates
        // SQL 2601/2627 to UniqueIndexConflictException, a documented subclass of
        // ConcurrencyConflictException) — GlobalExceptionHandler maps the hierarchy
        // to 409 conflict, never a raw leak. A retry then resolves to the row above.
        var concurrency = Assert.IsAssignableFrom<ConcurrencyConflictException>(conflict);
        Assert.Contains("duplicate key", concurrency.Message, StringComparison.OrdinalIgnoreCase);
    }
}
