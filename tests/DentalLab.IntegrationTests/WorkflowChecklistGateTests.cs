// Workflow checklist gate (QA prod Q1): a stage whose checklist has a required
// item can only be completed when the completion request carries that item's
// key. The client used to post `doneChecklistKeys: []`, so the task could never
// be finished; this pins the server half of the contract in both directions.

using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Workflows.Engine;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class WorkflowChecklistGateTests : IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private const string RequiredKey = "qa-check";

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
        Assert.True(created.IsSuccess, created.Error?.ToString());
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
        var ms = scope.ServiceProvider.GetRequiredService<IMembershipStore>();
        var m = await ms.FindActiveAsync(userId, orgId);
        Assert.NotNull(m);
        return new MembershipContext(m!.UserId, m.MembershipId, m.OrgId, m.BranchId,
            await ms.IsOwnerAsync(m.MembershipId), await ms.GetPermissionsAsync(m.MembershipId), m.TokenVersion);
    }

    private static async Task<Guid> CreateCaseAsync(ServiceProvider root, MembershipContext ctx)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var clinic = await sp.GetRequiredService<CrmService>()
            .CreateClinicAsync(ctx, "Checklist Clinic", null, null, null, null, null, true, null);
        var item = await sp.GetRequiredService<CatalogService>()
            .CreateItemAsync(ctx, "CHK-1", "Crown", "Crown", "unit", 10m, "USD", null);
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
    public async Task Required_Checklist_Key_Is_Needed_To_Complete()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "chkgateowner", "chkgateowner@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Checklist Gate Lab");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateCaseAsync(root, ctx);
        var defId = await CreateChecklistWorkflowAsync(root, ctx);
        var (taskId, instanceId) = await StartInstanceAsync(root, ctx, caseId, defId);

        Ok(await ActAsync(root, ctx, svc => svc.StartTaskAsync(ctx, taskId)));

        // No keys (what the broken dialog posted) and a wrong key both fail.
        FailCode(await ActAsync(root, ctx, svc => svc.CompleteTaskAsync(ctx, taskId,
            new WorkflowTaskActionInput("Done"))), "validation");
        FailCode(await ActAsync(root, ctx, svc => svc.CompleteTaskAsync(ctx, taskId,
            new WorkflowTaskActionInput("Done", ["not-the-key"]))), "validation");

        // The refusal is not a silent completion: the task stays in progress.
        var afterFailure = Ok(await ActAsync(root, ctx, svc => svc.GetInstanceAsync(ctx, instanceId)));
        var stillOpen = afterFailure.Tasks.Single(t => t.TaskId == taskId);
        Assert.Equal("InProgress", stillOpen.Status);
        Assert.Contains(stillOpen.Checklist, c => c.Key == RequiredKey && !c.Done);

        // With the required key the completion succeeds and the item is recorded.
        var completed = Ok(await ActAsync(root, ctx, svc => svc.CompleteTaskAsync(ctx, taskId,
            new WorkflowTaskActionInput("QA check done", [RequiredKey]))));
        var task = completed.Tasks.Single(t => t.TaskId == taskId);
        Assert.Equal("Completed", task.Status);
        Assert.Contains(task.Checklist, c => c.Key == RequiredKey && c.Done);
    }

    /// <summary>Start → Task(with a required checklist item) → End. The checklist
    /// lives on the Task stage that the instance activates first (the Start stage is
    /// an automatic entry point, never a task), which is exactly the dialog QA opened.</summary>
    private static async Task<Guid> CreateChecklistWorkflowAsync(ServiceProvider root, MembershipContext ctx)
    {
        Guid defId;
        using (var scope = root.CreateScope())
            defId = Ok(await scope.ServiceProvider.GetRequiredService<WorkflowEngineService>()
                .CreateAsync(ctx, new WorkflowDefinitionInput("Checklist Gate"))).Definition.WorkflowDefinitionId;

        using (var scope = root.CreateScope())
        {
            Ok(await scope.ServiceProvider.GetRequiredService<WorkflowEngineService>().UpdateDraftAsync(
                ctx, defId, new WorkflowDraftInput("Checklist gate", [
                    new WorkflowStageInput("start", "Start", "Start", 0),
                    new WorkflowStageInput("process", "Process", "Task", 1,
                        Checklist: [new WorkflowChecklistItemInput(RequiredKey, "QA check one", true)]),
                    new WorkflowStageInput("end", "End", "End", 2),
                ], [
                    new WorkflowTransitionInput("start", "process", "Complete", "Start", SortOrder: 0),
                    new WorkflowTransitionInput("process", "end", "Complete", "Done", SortOrder: 1),
                ]), default));
        }

        using (var scope = root.CreateScope())
            Ok(await scope.ServiceProvider.GetRequiredService<WorkflowEngineService>()
                .PublishAsync(ctx, defId, "v1"));

        return defId;
    }

    private static async Task<(Guid TaskId, Guid InstanceId)> StartInstanceAsync(
        ServiceProvider root, MembershipContext ctx, Guid caseId, Guid defId)
    {
        using var scope = root.CreateScope();
        var started = Ok(await scope.ServiceProvider.GetRequiredService<WorkflowEngineService>()
            .StartAsync(ctx, caseId, new StartWorkflowInput(defId)));
        return (Assert.Single(started.Tasks).TaskId, started.Instance.WorkflowInstanceId);
    }

    /// <summary>One service call per scope, matching one HTTP request per scope.</summary>
    private static async Task<DentalLab.Domain.Common.Result<WorkflowInstanceDetail>> ActAsync(
        ServiceProvider root, MembershipContext ctx,
        Func<WorkflowEngineService, Task<DentalLab.Domain.Common.Result<WorkflowInstanceDetail>>> act)
    {
        using var scope = root.CreateScope();
        return await act(scope.ServiceProvider.GetRequiredService<WorkflowEngineService>());
    }
}
