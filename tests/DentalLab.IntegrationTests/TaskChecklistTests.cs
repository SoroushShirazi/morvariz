// G13 acceptance: task checklists with a server-enforced completion guardrail.
// Items append (positioned), toggle done, remove; completing a task with open
// items is a conflict; finished tasks reject checklist edits; foreign ids are
// blind 404s; permission gates hold; add/remove are audited.

using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class TaskChecklistTests : IClassFixture<TestDatabase>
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

    private static async Task<Guid> CreateTaskAsync(ServiceProvider root, MembershipContext ctx, string suffix)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var clinic = await sp.GetRequiredService<CrmService>()
            .CreateClinicAsync(ctx, $"Check Clinic {suffix}", null, null, null, null, null, true, null);
        var item = await sp.GetRequiredService<CatalogService>()
            .CreateItemAsync(ctx, $"CHK-{suffix}", "Crown", "Crown", "unit", 10m, "USD", null);
        var cases = sp.GetRequiredService<CaseService>();
        var created = await cases.CreateAsync(ctx, clinic.Value, null, "P-1", "Normal",
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)), null,
            [new CaseLineInput(item.Value, "11", "A2", null, 1, null)]);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        Assert.True((await cases.SubmitAsync(ctx, created.Value.CaseId)).IsSuccess);
        Assert.True((await cases.AcceptAsync(ctx, created.Value.CaseId)).IsSuccess);
        var task = await sp.GetRequiredService<ProductionService>()
            .CreateTaskAsync(ctx, created.Value.CaseId,
                new TaskInput("Mill coping", null, ctx.MembershipId, null));
        Assert.True(task.IsSuccess, task.Error?.ToString());
        return task.Value.TaskId;
    }

    private static T Ok<T>(DentalLab.Domain.Common.Result<T> r)
    {
        Assert.True(r.IsSuccess, r.Error?.ToString() ?? r.Error?.Code);
        return r.Value!;
    }

    private static void Ok(DentalLab.Domain.Common.Result r)
    {
        Assert.True(r.IsSuccess, r.Error?.ToString() ?? r.Error?.Code);
    }

    private static void FailCode<T>(DentalLab.Domain.Common.Result<T> r, string code)
    {
        Assert.True(r.IsFailure, "expected failure, got success");
        Assert.Equal(code, r.Error!.Code);
    }

    private static void FailCode(DentalLab.Domain.Common.Result r, string code)
    {
        Assert.True(r.IsFailure, "expected failure, got success");
        Assert.Equal(code, r.Error!.Code);
    }

    [Fact]
    public async Task Checklist_Gates_Completion_And_Survives_It()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "checkowner", "checkowner@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Check Lab");
        var ctx = await CtxAsync(root, userId, orgId);
        var taskId = await CreateTaskAsync(root, ctx, "g1");

        ProductionService Svc(IServiceScope scope) =>
            scope.ServiceProvider.GetRequiredService<ProductionService>();

        using (var scope = root.CreateScope())
        {
            // Validation: blank and over-long text rejected.
            FailCode(await Svc(scope).AddChecklistItemAsync(ctx, taskId, "  "), "validation");
            FailCode(await Svc(scope).AddChecklistItemAsync(ctx, taskId, new string('x', 201)), "validation");

            var first = Ok(await Svc(scope).AddChecklistItemAsync(ctx, taskId, "Try-in on die"));
            var second = Ok(await Svc(scope).AddChecklistItemAsync(ctx, taskId, "Check margins"));
            Assert.Equal(0, first.Position);
            Assert.Equal(1, second.Position);

            // Open items block completion (server-enforced guardrail).
            FailCode(await Svc(scope).CompleteTaskAsync(ctx, taskId, "Done-ish"), "conflict");
            Ok(await Svc(scope).SetChecklistItemDoneAsync(ctx, taskId, first.ItemId, true));
            FailCode(await Svc(scope).CompleteTaskAsync(ctx, taskId, "Done-ish"), "conflict");
            Ok(await Svc(scope).SetChecklistItemDoneAsync(ctx, taskId, second.ItemId, true));
            Ok(await Svc(scope).CompleteTaskAsync(ctx, taskId, "Coping milled, fits die."));

            // Finished tasks reject checklist edits — but history survives completion.
            FailCode(await Svc(scope).AddChecklistItemAsync(ctx, taskId, "Late"), "conflict");
            FailCode(await Svc(scope).SetChecklistItemDoneAsync(ctx, taskId, first.ItemId, false), "conflict");
            FailCode(await Svc(scope).RemoveChecklistItemAsync(ctx, taskId, first.ItemId), "conflict");
            var items = Ok(await Svc(scope).ListChecklistAsync(ctx, taskId));
            Assert.Equal(2, items.Count);
            Assert.All(items, i => Assert.True(i.IsDone));
        }

        // Structural changes were audited (drain the outbox relay first).
        using (var scope = root.CreateScope())
            await scope.ServiceProvider.GetRequiredService<DentalLab.Infrastructure.Processing.OutboxRelay>()
                .DispatchDueBatchAsync(CancellationToken.None);
        using (var scope = root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var actions = await db.AuditEvents.IgnoreQueryFilters()
                .Where(a => a.TenantId == orgId && a.ResourceKind == "task")
                .Select(a => a.Action).ToListAsync();
            Assert.Contains("task.checklist-added", actions);
        }
    }

    [Fact]
    public async Task Checklist_Is_Permission_Gated_And_Tenant_Isolated()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "checkowner2", "checkowner2@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Check Lab 2");
        var ctx = await CtxAsync(root, userId, orgId);
        var taskId = await CreateTaskAsync(root, ctx, "g2");

        ProductionService Svc(IServiceScope scope) =>
            scope.ServiceProvider.GetRequiredService<ProductionService>();

        var bare = ctx with { IsOwner = false, Permissions = ["tasks.read"] };
        using (var scope = root.CreateScope())
        {
            // tasks.read lists; tasks.update mutations are forbidden.
            Assert.Empty(Ok(await Svc(scope).ListChecklistAsync(bare, taskId)));
            FailCode(await Svc(scope).AddChecklistItemAsync(bare, taskId, "Nope"), "forbidden");
            FailCode(await Svc(scope).ListChecklistAsync(bare, Guid.NewGuid()), "not-found");

            // Item/task pairing is strict: foreign item ids are blind.
            var item = Ok(await Svc(scope).AddChecklistItemAsync(ctx, taskId, "Real step"));
            FailCode(await Svc(scope).SetChecklistItemDoneAsync(ctx, Guid.NewGuid(), item.ItemId, true), "not-found");
            FailCode(await Svc(scope).SetChecklistItemDoneAsync(ctx, taskId, Guid.NewGuid(), true), "not-found");
            Ok(await Svc(scope).RemoveChecklistItemAsync(ctx, taskId, item.ItemId));
            Assert.Empty(Ok(await Svc(scope).ListChecklistAsync(ctx, taskId)));
        }

        var userB = await SignupAsync(root, mail, "checkowner2b", "checkowner2b@lab.test");
        var orgB = await CreateOrgAsync(root, userB, "Check Lab 2B");
        var ctxB = await CtxAsync(root, userB, orgB);
        using (var scope = root.CreateScope())
        {
            FailCode(await Svc(scope).ListChecklistAsync(ctxB, taskId), "not-found");
            FailCode(await Svc(scope).AddChecklistItemAsync(ctxB, taskId, "Foreign"), "not-found");
        }
    }
}
