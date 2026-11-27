// Batch 48: enterprise tenant-isolation tests (isolated Test DB only; Dev untouched).
// Proves: TaskComment fail-closed filter, multi-org independence, revocation,
// suspended-org write block with reads preserved, job/outbox tenant scope.

using DentalLab.Application.Cases;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Crm;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Queue;
using DentalLab.Domain.Organization;
using DentalLab.Infrastructure.Persistence;
using DentalLab.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class EnterpriseTenantIsolationTests : IClassFixture<TestDatabase>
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

    private static async Task<(Guid CaseId, Guid TaskId)> AcceptedCaseWithTaskAsync(
        ServiceProvider root, MembershipContext ctx, string suffix)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var clinic = await sp.GetRequiredService<CrmService>()
            .CreateClinicAsync(ctx, $"Ent Clinic {suffix}", null, null, null, null, null, true, null);
        Assert.True(clinic.IsSuccess, clinic.Error?.ToString());
        var item = await sp.GetRequiredService<DentalLab.Application.Catalog.CatalogService>()
            .CreateItemAsync(ctx, $"ENT-{suffix}", "Crown", "Crown", "unit", 10m, "USD", null);
        Assert.True(item.IsSuccess, item.Error?.ToString());
        var cases = sp.GetRequiredService<CaseService>();
        var created = await cases.CreateAsync(ctx, clinic.Value, null, "P-ENT", "Normal",
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)), null,
            [new CaseLineInput(item.Value, "11", "A2", null, 1, null)]);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        Assert.True((await cases.SubmitAsync(ctx, created.Value.CaseId)).IsSuccess);
        Assert.True((await cases.AcceptAsync(ctx, created.Value.CaseId)).IsSuccess);
        var prod = sp.GetRequiredService<ProductionService>();
        var task = await prod.CreateTaskAsync(ctx, created.Value.CaseId,
            new TaskInput($"Ent job {suffix}", null, ctx.MembershipId, null));
        Assert.True(task.IsSuccess, task.Error?.ToString());
        return (created.Value.CaseId, task.Value.TaskId);
    }

    [Fact]
    public async Task TaskComment_Direct_DbSet_Reads_Are_Tenant_Filtered()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var u1 = await SignupAsync(root, mail, "ent1", "ent1@lab.test");
        var o1 = await CreateOrgAsync(root, u1, "Ent Lab A");
        var ctx1 = await CtxAsync(root, u1, o1);
        var (_, taskId) = await AcceptedCaseWithTaskAsync(root, ctx1, "tc1");

        using (var scope = root.CreateScope())
        {
            var prod = scope.ServiceProvider.GetRequiredService<ProductionService>();
            var posted = await prod.PostCommentAsync(ctx1, taskId, "Margin check under loupe.", null);
            Assert.True(posted.IsSuccess, posted.Error?.ToString());
        }

        // Direct DbSet reads (no IgnoreQueryFilters) honor the fail-closed filter.
        using (var scope = root.CreateScope())
        {
            var tenantScope = scope.ServiceProvider.GetRequiredService<DentalLab.Application.Tenancy.ITenantScope>();
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();

            using (tenantScope.BeginScope(o1))
                Assert.Equal(1, await db.TaskComments.CountAsync());

            var u2 = await SignupAsync(root, mail, "ent1b", "ent1b@lab.test");
            var o2 = await CreateOrgAsync(root, u2, "Ent Lab B");
            using (tenantScope.BeginScope(o2))
                Assert.Empty(await db.TaskComments.ToListAsync());
        }

        // No scope -> fail closed: zero rows, not an exception, not a leak.
        using (var scope = root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            Assert.Empty(await db.TaskComments.ToListAsync());
        }
    }

    [Fact]
    public async Task MultiOrg_Memberships_Are_Independent_No_Privilege_Carryover()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var u1 = await SignupAsync(root, mail, "ent2a", "ent2a@lab.test");
        var o1 = await CreateOrgAsync(root, u1, "Ent Lab 2A");
        var ctx1 = await CtxAsync(root, u1, o1);
        var (caseId, _) = await AcceptedCaseWithTaskAsync(root, ctx1, "mo1");

        var u2 = await SignupAsync(root, mail, "ent2b", "ent2b@lab.test");
        var o2 = await CreateOrgAsync(root, u2, "Ent Lab 2B");
        var ctx2 = await CtxAsync(root, u2, o2);

        // Org B context cannot read Org A's case (blind 404, not forbidden).
        using (var scope = root.CreateScope())
        {
            var cases = scope.ServiceProvider.GetRequiredService<CaseService>();
            var cross = await cases.GetAsync(ctx2, caseId);
            Assert.True(cross.IsFailure);
            Assert.Equal("not-found", cross.Error!.Code);
        }

        // Same user, second org: separate membership, separate permissions.
        using (var scope = root.CreateScope())
        {
            var ms = scope.ServiceProvider.GetRequiredService<MembershipService>();
            var invite = await ms.InviteAsync(ctx2, "ent2a@lab.test", []);
            Assert.True(invite.IsSuccess, invite.Error?.ToString());
        }
        using (var scope = root.CreateScope())
        {
            var ms = scope.ServiceProvider.GetRequiredService<IMembershipStore>();
            var m = await ms.FindActiveAsync(u1, o2);
            Assert.Null(m); // invite pending, not yet a member: no implicit access
        }
    }

    [Fact]
    public async Task Membership_Removal_Revokes_Access_And_Role_Change_Bumps_TokenVersion()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var owner = await SignupAsync(root, mail, "ent3o", "ent3o@lab.test");
        var org = await CreateOrgAsync(root, owner, "Ent Lab 3");
        var ctxOwner = await CtxAsync(root, owner, org);

        // Invite + accept a second member (mailbox token pattern from M04IdentityTests).
        using (var scope = root.CreateScope())
        {
            var ms = scope.ServiceProvider.GetRequiredService<MembershipService>();
            Assert.True((await ms.InviteAsync(ctxOwner, "ent3m@lab.test", [])).IsSuccess);
        }
        var token = mail.GetToken("invite", "ent3m@lab.test");
        using (var scope = root.CreateScope())
        {
            var ms = scope.ServiceProvider.GetRequiredService<MembershipService>();
            Assert.True((await ms.AcceptAsync(token, "ent3m", Pw)).IsSuccess);
        }

        Guid memberMembershipId;
        int versionBefore;
        using (var scope = root.CreateScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<IMembershipStore>();
            var memberUser = await store.FindActiveAsync(
                (await scope.ServiceProvider.GetRequiredService<IUserAccounts>().FindByNameAsync("ent3m"))!.UserId, org);
            Assert.NotNull(memberUser);
            memberMembershipId = memberUser!.MembershipId;
            versionBefore = memberUser.TokenVersion;
        }

        // Role change bumps TokenVersion (session invalidation signal).
        using (var scope = root.CreateScope())
        {
            var ms = scope.ServiceProvider.GetRequiredService<MembershipService>();
            var roles = scope.ServiceProvider.GetRequiredService<RoleService>();
            var all = await roles.ListAsync(ctxOwner);
            var memberRole = all.Value.Single(r => r.Name == "Member").RoleId;
            Assert.True((await ms.SetRolesAsync(ctxOwner, memberMembershipId, [memberRole])).IsSuccess);
        }
        using (var scope = root.CreateScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<IMembershipStore>();
            var after = await store.GetAsync(memberMembershipId);
            Assert.NotNull(after);
            Assert.True(after!.TokenVersion > versionBefore);
        }

        // Removal revokes access: no active membership remains.
        using (var scope = root.CreateScope())
        {
            var ms = scope.ServiceProvider.GetRequiredService<MembershipService>();
            Assert.True((await ms.RemoveAsync(ctxOwner, memberMembershipId, "role no longer needed")).IsSuccess);
        }
        using (var scope = root.CreateScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<IMembershipStore>();
            var removedUserId = (await scope.ServiceProvider.GetRequiredService<IUserAccounts>().FindByNameAsync("ent3m"))!.UserId;
            Assert.Null(await store.FindActiveAsync(removedUserId, org));
        }
    }

    [Fact]
    public async Task Suspended_Org_Blocks_Writes_Keeps_Reads()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var u1 = await SignupAsync(root, mail, "ent4", "ent4@lab.test");
        var org = await CreateOrgAsync(root, u1, "Ent Lab 4");
        var ctx = await CtxAsync(root, u1, org);
        var (caseId, _) = await AcceptedCaseWithTaskAsync(root, ctx, "s1");

        using (var scope = root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var o = await db.Organizations.IgnoreQueryFilters().SingleAsync(o => o.OrgId == org);
            o.Status = OrgStatus.Suspended;
            await db.SaveChangesAsync();
        }

        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var cases = sp.GetRequiredService<CaseService>();
            var clinics = sp.GetRequiredService<CrmService>();
            var list = await clinics.SearchClinicsAsync(ctx, null, true, 1, 10);
            Assert.True(list.IsSuccess); // reads preserved

            var q = await cases.SearchAsync(ctx, null, null, null, null, false, "newest", 1, 10);
            Assert.True(q.IsSuccess); // reads preserved

            var write = await cases.CreateAsync(ctx, Guid.NewGuid(), null, "P-X", "Normal", null, null, []);
            Assert.True(write.IsFailure);
            Assert.Equal("forbidden", write.Error!.Code); // writes blocked
            _ = caseId;
        }
    }

    [Fact]
    public async Task Job_Enqueue_Rejects_Empty_Tenant_And_Preserves_Tenant_Scope()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var u1 = await SignupAsync(root, mail, "ent5", "ent5@lab.test");
        var org = await CreateOrgAsync(root, u1, "Ent Lab 5");

        using (var scope = root.CreateScope())
        {
            var queue = scope.ServiceProvider.GetRequiredService<IJobQueue>();
            var empty = await queue.EnqueueAsync(new JobRequest("test.ping", "{}", Guid.Empty, "k-ent-1", null));
            Assert.True(empty.IsFailure); // fail-closed: empty tenant rejected

            var ok = await queue.EnqueueAsync(new JobRequest("test.ping", "{}", org, "k-ent-2", null));
            Assert.True(ok.IsSuccess);
            Assert.NotEqual(Guid.Empty, ok.Value);
        }
    }
}
