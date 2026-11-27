// Blocked tasks cannot be finished through the API. A production task in
// Blocked status and a paused workflow task (open BlockReason) must fail
// completion with 409; resume clears the way. This is the server invariant
// behind the UI hiding Complete on blocked tasks — the API must not silently
// discard the blocker on a direct call.

using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Common;
using DentalLab.Application.Workflows.Engine;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class TaskBlockedCompletionTests : IClassFixture<TestDatabase>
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

    private static async Task<Guid> CreateCaseAsync(ServiceProvider root, MembershipContext ctx, string suffix)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var clinic = await sp.GetRequiredService<CrmService>()
            .CreateClinicAsync(ctx, $"Block Clinic {suffix}", null, null, null, null, null, true, null);
        var item = await sp.GetRequiredService<CatalogService>()
            .CreateItemAsync(ctx, $"BLK-{suffix}", "Crown", "Crown", "unit", 10m, "USD", null);
        var created = await sp.GetRequiredService<CaseService>().CreateAsync(ctx, clinic.Value, null, "P-1", "Normal",
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)), null,
            [new CaseLineInput(item.Value, "11", "A2", null, 1, null)]);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        Assert.True((await sp.GetRequiredService<CaseService>().SubmitAsync(ctx, created.Value.CaseId)).IsSuccess);
        Assert.True((await sp.GetRequiredService<CaseService>().AcceptAsync(ctx, created.Value.CaseId)).IsSuccess);
        return created.Value.CaseId;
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

    [Fact]
    public async Task Blocked_Production_Task_Cannot_Complete_Until_Resumed()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "blockowner", "blockowner@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Block Lab");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateCaseAsync(root, ctx, "p1");

        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<ProductionService>();
        var task = Ok(await svc.CreateTaskAsync(ctx, caseId,
            new TaskInput("Mill coping", null, ctx.MembershipId, null)));

        // Blocking then completing directly must be a 409, not a silent finish.
        Ok(await svc.BlockTaskAsync(ctx, task.TaskId, "Shade tab missing"));
        FailCode(await svc.CompleteTaskAsync(ctx, task.TaskId, "Done anyway"), "conflict");

        // Resume clears the way: completion succeeds afterwards.
        Ok(await svc.UnblockTaskAsync(ctx, task.TaskId));
        Ok(await svc.CompleteTaskAsync(ctx, task.TaskId, "Coping milled, fits die."));
    }

    [Fact]
    public async Task Paused_Workflow_Task_Cannot_Finish_Until_Resumed()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "wfblockowner", "wfblockowner@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Wf Block Lab");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateCaseAsync(root, ctx, "w1");

        var defId = await CreateDefAsync(root, ctx);
        await PublishDefAsync(root, ctx, defId);
        var (taskId, startStageId) = await StartInstanceAsync(root, ctx, caseId, defId);

        Ok(await ActAsync(root, ctx, svc => svc.StartTaskAsync(ctx, taskId)));
        Ok(await ActAsync(root, ctx, svc => svc.PauseTaskAsync(ctx, taskId, "Waiting on shade tab")));

        // Completing or returning a paused task must be a 409, not a silent
        // discard of the open block reason.
        FailCode(await ActAsync(root, ctx, svc => svc.CompleteTaskAsync(ctx, taskId, new WorkflowTaskActionInput("Done anyway"))), "conflict");
        FailCode(await ActAsync(root, ctx, svc => svc.ReturnTaskAsync(ctx, taskId,
            new WorkflowReturnInput(startStageId, "Back to start anyway"))), "conflict");

        // Resume clears the block reason: finishing succeeds afterwards.
        Ok(await ActAsync(root, ctx, svc => svc.ResumeTaskAsync(ctx, taskId)));
        Ok(await ActAsync(root, ctx, svc => svc.CompleteTaskAsync(ctx, taskId, new WorkflowTaskActionInput("Coping milled."))));
    }

    /// <summary>One service call per scope: production serves one request per
    /// scope, so each act step gets a fresh DbContext exactly like a real
    /// HTTP call. Sharing a scope across writes would collide tracked
    /// entity instances — a test artifact, never a product path.</summary>
    private static async Task<Result<WorkflowInstanceDetail>> ActAsync(
        ServiceProvider root, MembershipContext ctx,
        Func<WorkflowEngineService, Task<Result<WorkflowInstanceDetail>>> act)
    {
        using var scope = root.CreateScope();
        return await act(scope.ServiceProvider.GetRequiredService<WorkflowEngineService>());
    }

    private static async Task<Guid> CreateDefAsync(ServiceProvider root, MembershipContext ctx)
    {
        using var scope = root.CreateScope();
        var def = Ok(await scope.ServiceProvider.GetRequiredService<WorkflowEngineService>()
            .CreateAsync(ctx, new WorkflowDefinitionInput("Blocked Test")));
        return def.Definition.WorkflowDefinitionId;
    }

    private static async Task PublishDefAsync(ServiceProvider root, MembershipContext ctx, Guid defId)
    {
        using var scope = root.CreateScope();
        Ok(await scope.ServiceProvider.GetRequiredService<WorkflowEngineService>()
            .PublishAsync(ctx, defId, "v1"));
    }

    private static async Task<(Guid TaskId, Guid StartStageId)> StartInstanceAsync(ServiceProvider root, MembershipContext ctx, Guid caseId, Guid defId)
    {
        using var scope = root.CreateScope();
        var started = Ok(await scope.ServiceProvider.GetRequiredService<WorkflowEngineService>()
            .StartAsync(ctx, caseId, new StartWorkflowInput(defId)));
        var taskId = Assert.Single(started.Tasks).TaskId;
        var startStageId = Assert.Single(started.StageInstances, s => s.StageKey == "start").StageId;
        return (taskId, startStageId);
    }
}
