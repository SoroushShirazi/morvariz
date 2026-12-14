// REQ-TSK-01 task dependencies: user-declared same-case sequencing with cycle
// rejection. Proves: link creation · self-link/cross-case/duplicate/cycle
// rejection · start + complete blocked naming the blocker · removal unblocks ·
// terminal-task changes rejected · cross-org ids blind · permission gates.
// Fresh scope per arrange/act step.

using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class TaskDependencyTests : IClassFixture<TestDatabase>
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
            .CreateClinicAsync(ctx, $"Dep Clinic {suffix}", null, null, null, null, null, true, null);
        Assert.True(clinic.IsSuccess);
        var item = await sp.GetRequiredService<CatalogService>()
            .CreateItemAsync(ctx, $"DEP-{suffix}", "Crown", "Crown", "unit", 10m, "USD", null);
        Assert.True(item.IsSuccess);
        var cases = sp.GetRequiredService<CaseService>();
        var created = await cases.CreateAsync(ctx, clinic.Value, null, "D-1", "Normal",
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)), null,
            [new CaseLineInput(item.Value, "11", "A2", null, 1, null)]);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        Assert.True((await cases.SubmitAsync(ctx, created.Value.CaseId)).IsSuccess);
        Assert.True((await cases.AcceptAsync(ctx, created.Value.CaseId)).IsSuccess);
        return created.Value.CaseId;
    }

    private static T Need<T>(DentalLab.Domain.Common.Result<T> r)
    {
        Assert.True(r.IsSuccess, r.Error?.ToString() ?? r.Error?.Code);
        return r.Value!;
    }

    private static void Need(DentalLab.Domain.Common.Result r)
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
    public async Task Dependencies_Link_Guard_Start_And_Complete()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "depowner", "depowner@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Dependency Lab");
        var ctx = await CtxAsync(root, ownerId, orgId);
        var caseId = await CreateAcceptedCaseAsync(root, ctx, "d1");

        Guid millId, glazeId, fireId;
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<ProductionService>();
            millId = Need(await svc.CreateTaskAsync(ctx, caseId,
                new TaskInput("Mill coping", null, ctx.MembershipId, null))).TaskId;
            glazeId = Need(await svc.CreateTaskAsync(ctx, caseId,
                new TaskInput("Layer porcelain", null, ctx.MembershipId, null))).TaskId;
            fireId = Need(await svc.CreateTaskAsync(ctx, caseId,
                new TaskInput("Fire glaze", null, ctx.MembershipId, null))).TaskId;

            // Link glaze -> mill; mill starts freely, glaze is gated.
            var edge = Need(await svc.AddDependencyAsync(ctx, glazeId, millId));
            Assert.Equal("Mill coping", edge.DependsOnTitle);
            Assert.Single(Need(await svc.ListDependenciesAsync(ctx, glazeId)));
            Need(await svc.StartTaskAsync(ctx, millId));
            var blocked = await svc.StartTaskAsync(ctx, glazeId);
            Assert.True(blocked.IsFailure);
            Assert.Equal("conflict", blocked.Error!.Code);
            Assert.Contains("Mill coping", blocked.Error!.Message);

            // Completing the prerequisite unblocks start.
            Need(await svc.CompleteTaskAsync(ctx, millId, "Milled to die"));
            Need(await svc.StartTaskAsync(ctx, glazeId));
            var unguarded = Need(await svc.CreateTaskAsync(ctx, caseId,
                new TaskInput("Fire glaze", null, ctx.MembershipId, null)));
            // Tasks without dependencies complete normally.
            Need(await svc.CompleteTaskAsync(ctx, unguarded.TaskId, "No prerequisites"));
        }

        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<ProductionService>();
            // Chain glaze -> fire; completing fire while glaze runs is rejected.
            Need(await svc.AddDependencyAsync(ctx, fireId, glazeId));
            var blocked = await svc.CompleteTaskAsync(ctx, fireId, "Too early");
            Assert.True(blocked.IsFailure);
            Assert.Equal("conflict", blocked.Error!.Code);
            // Removing the edge is the documented escape.
            Need(await svc.RemoveDependencyAsync(ctx, fireId, glazeId));
            Assert.Empty(Need(await svc.ListDependenciesAsync(ctx, fireId)));
        }
    }

    [Fact]
    public async Task Dependencies_Reject_Self_Duplicate_Cycle_And_Foreign_Links()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "depowner2", "depowner2@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Dependency Lab 2");
        var ctx = await CtxAsync(root, ownerId, orgId);
        var caseId = await CreateAcceptedCaseAsync(root, ctx, "d2");
        var otherCase = await CreateAcceptedCaseAsync(root, ctx, "d3");

        Guid aId, bId, cId, foreignId;
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<ProductionService>();
            aId = Need(await svc.CreateTaskAsync(ctx, caseId, new TaskInput("Task A", null, ctx.MembershipId, null))).TaskId;
            bId = Need(await svc.CreateTaskAsync(ctx, caseId, new TaskInput("Task B", null, ctx.MembershipId, null))).TaskId;
            cId = Need(await svc.CreateTaskAsync(ctx, caseId, new TaskInput("Task C", null, ctx.MembershipId, null))).TaskId;
            foreignId = Need(await svc.CreateTaskAsync(ctx, otherCase, new TaskInput("Elsewhere", null, null, null))).TaskId;

            FailCode(await svc.AddDependencyAsync(ctx, aId, aId), "validation");
            FailCode(await svc.AddDependencyAsync(ctx, aId, foreignId), "validation");
            FailCode(await svc.AddDependencyAsync(ctx, aId, Guid.NewGuid()), "not-found");

            Need(await svc.AddDependencyAsync(ctx, bId, aId));
            FailCode(await svc.AddDependencyAsync(ctx, bId, aId), "conflict");
            Need(await svc.AddDependencyAsync(ctx, cId, bId));
            // Closing the triangle is a cycle even though no single edge repeats.
            FailCode(await svc.AddDependencyAsync(ctx, aId, cId), "conflict");
            // Direct two-node cycle is rejected too.
            FailCode(await svc.AddDependencyAsync(ctx, aId, bId), "conflict");
            // Removing a non-existent edge is a 404, not a silent no-op.
            FailCode(await svc.RemoveDependencyAsync(ctx, aId, bId), "not-found");
        }

        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<ProductionService>();
            // Terminal tasks cannot gain or lose edges.
            Need(await svc.StartTaskAsync(ctx, aId));
            Need(await svc.CompleteTaskAsync(ctx, aId, "Done"));
            FailCode(await svc.AddDependencyAsync(ctx, aId, bId), "conflict");
            Need(await svc.StartTaskAsync(ctx, bId));
            Need(await svc.CompleteTaskAsync(ctx, bId, "Done too"));
            FailCode(await svc.RemoveDependencyAsync(ctx, bId, aId), "conflict");
        }

        // Cross-org task ids stay blind.
        var userB = await SignupAsync(root, mail, "depowner2b", "depowner2b@lab.test");
        var orgB = await CreateOrgAsync(root, userB, "Dependency Lab 2B");
        var ctxB = await CtxAsync(root, userB, orgB);
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<ProductionService>();
            FailCode(await svc.AddDependencyAsync(ctxB, aId, bId), "not-found");
            FailCode(await svc.ListDependenciesAsync(ctxB, aId), "not-found");
        }

        // A member without tasks.update reads but cannot link.
        var limited = ctx with { IsOwner = false, Permissions = ["tasks.read"] };
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<ProductionService>();
            Assert.True((await svc.ListDependenciesAsync(limited, bId)).IsSuccess);
            FailCode(await svc.AddDependencyAsync(limited, bId, cId), "forbidden");
            FailCode(await svc.RemoveDependencyAsync(limited, bId, aId), "forbidden");
        }
    }
}
