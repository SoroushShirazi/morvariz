// M38: safe bulk task operations — per-record guards, partial failures reported
// as data, tenant blindness, permission enforcement, request validation.

using DentalLab.Application.Cases;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class TaskBulkTests : IClassFixture<TestDatabase>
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

    private static async Task<Guid> CreateAcceptedCaseAsync(ServiceProvider root, MembershipContext ctx, string suffix)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var clinic = await sp.GetRequiredService<CrmService>()
            .CreateClinicAsync(ctx, $"Bulk Clinic {suffix}", null, null, null, null, null, true, null);
        var item = await sp.GetRequiredService<CatalogService>()
            .CreateItemAsync(ctx, $"BLK-{suffix}", "Crown", "Crown", "unit", 10m, "USD", null);
        var cases = sp.GetRequiredService<CaseService>();
        var created = await cases.CreateAsync(ctx, clinic.Value, null, "B-1", "Normal",
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)), null,
            [new CaseLineInput(item.Value, "11", "A2", null, 1, null)]);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        Assert.True((await cases.SubmitAsync(ctx, created.Value.CaseId)).IsSuccess);
        Assert.True((await cases.AcceptAsync(ctx, created.Value.CaseId)).IsSuccess);
        return created.Value.CaseId;
    }

    private static async Task<Guid> CreateTaskAsync(
        ServiceProvider root, MembershipContext ctx, Guid caseId, string title)
    {
        using var scope = root.CreateScope();
        var created = await scope.ServiceProvider.GetRequiredService<ProductionService>()
            .CreateTaskAsync(ctx, caseId, new TaskInput(title, null, null, null));
        Assert.True(created.IsSuccess, created.Error?.ToString());
        return created.Value.TaskId;
    }

    [Fact]
    public async Task Bulk_Reassign_Moves_Many_And_Reports_Terminal_Conflict()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "bulk1", "bulk1@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Bulk Lab 1");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateAcceptedCaseAsync(root, ctx, "a");

        var t1 = await CreateTaskAsync(root, ctx, caseId, "Bulk one");
        var t2 = await CreateTaskAsync(root, ctx, caseId, "Bulk two");
        var t3 = await CreateTaskAsync(root, ctx, caseId, "Bulk three");
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<ProductionService>();
            Assert.True((await svc.ReassignTaskAsync(ctx, t3, ctx.MembershipId)).IsSuccess);
            Assert.True((await svc.StartTaskAsync(ctx, t3)).IsSuccess);
            Assert.True((await svc.CompleteTaskAsync(ctx, t3, "done")).IsSuccess);
        }

        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<ProductionService>();
            var outcome = await svc.BulkReassignAsync(ctx, [t1, t2, t3], ctx.MembershipId);
            Assert.True(outcome.IsSuccess);
            Assert.Equal(2, outcome.Value.Succeeded.Count);
            var failure = Assert.Single(outcome.Value.Failed);
            Assert.Equal(t3, failure.TaskId);
            Assert.Equal("conflict", failure.Code);

            var page = await svc.SearchTasksAsync(ctx, caseId, "me", null, null, page: 1, pageSize: 50);
            Assert.True(page.IsSuccess);
            var assigned = page.Value.Items.Where(t => t.AssignedMembershipId == ctx.MembershipId)
                .Select(t => t.TaskId).ToHashSet();
            Assert.Contains(t1, assigned);
            Assert.Contains(t2, assigned);
        }
    }

    [Fact]
    public async Task Bulk_Transition_Starts_Many_And_Reports_Per_Record_Failures()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "bulk2", "bulk2@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Bulk Lab 2");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateAcceptedCaseAsync(root, ctx, "b");

        var ready = await CreateTaskAsync(root, ctx, caseId, "Ready one");
        var unassigned = await CreateTaskAsync(root, ctx, caseId, "No assignee");
        var ghost = Guid.NewGuid();

        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<ProductionService>();
            // Assign only the first: the second legitimately fails (start needs assignee).
            Assert.True((await svc.ReassignTaskAsync(ctx, ready, ctx.MembershipId)).IsSuccess);

            var outcome = await svc.BulkTransitionAsync(ctx, [ready, unassigned, ghost], "start", null);
            Assert.True(outcome.IsSuccess);
            Assert.Equal([ready], outcome.Value.Succeeded.Select(s => s.TaskId).ToList());
            Assert.Equal(2, outcome.Value.Failed.Count);
            Assert.Contains(outcome.Value.Failed, f => f.TaskId == unassigned && f.Code == "conflict");
            Assert.Contains(outcome.Value.Failed, f => f.TaskId == ghost && f.Code == "not-found");

            // Unknown actions and empty selections are request-level validation.
            Assert.Equal("validation",
                (await svc.BulkTransitionAsync(ctx, [ready], "fly", null)).Error!.Code);
            Assert.Equal("validation",
                (await svc.BulkTransitionAsync(ctx, [], "start", null)).Error!.Code);
        }
    }

    [Fact]
    public async Task Bulk_Enforces_Permissions_And_Tenant_Boundaries()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "bulk3", "bulk3@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Bulk Lab 3");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateAcceptedCaseAsync(root, ctx, "c");
        var taskId = await CreateTaskAsync(root, ctx, caseId, "Guarded");

        // Member without task permissions: forbidden, not silent.
        var pleb = ctx with { IsOwner = false, Permissions = new[] { "cases.read", "tasks.read" } };
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<ProductionService>();
            Assert.Equal("forbidden", (await svc.BulkReassignAsync(pleb, [taskId], ctx.MembershipId)).Error!.Code);
            Assert.Equal("forbidden", (await svc.BulkTransitionAsync(pleb, [taskId], "start", null)).Error!.Code);
        }

        // Foreign org task id is a blind not-found, never a leak.
        var outsiderId = await SignupAsync(root, mail, "bulk3b", "bulk3b@lab.test");
        var orgB = await CreateOrgAsync(root, outsiderId, "Bulk Lab 3B");
        var ctxB = await CtxAsync(root, outsiderId, orgB);
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<ProductionService>();
            var outcome = await svc.BulkTransitionAsync(ctxB, [taskId], "cancel", null);
            Assert.True(outcome.IsSuccess);
            Assert.Empty(outcome.Value.Succeeded);
            Assert.Equal("not-found", Assert.Single(outcome.Value.Failed).Code);
        }
    }
}
