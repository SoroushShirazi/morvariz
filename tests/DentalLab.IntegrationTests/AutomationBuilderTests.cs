// Phase 28: real backend acceptance over isolated SQL. Synthetic organizations
// and records only; no external connector or model is used.

using DentalLab.Application.Audit;
using DentalLab.Application.Automation;
using DentalLab.Application.Automation.Ports;
using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Notifications;
using DentalLab.Infrastructure.Processing;
using DentalLab.Infrastructure.Tenancy;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class AutomationBuilderTests : IClassFixture<TestDatabase>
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
        Assert.True(created.IsSuccess, created.Error?.ToString());
        await auth.RequestEmailConfirmationAsync(email,
            (id, token) => mail.SendEmailConfirmAsync(email, id, token));
        Assert.True((await auth.ConfirmEmailAsync(created.Value, mail.GetToken("confirm", email))).IsSuccess);
        return created.Value;
    }

    private static async Task<Guid> CreateOrgAsync(ServiceProvider root, Guid userId, string name)
    {
        using var scope = root.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<OrganizationService>()
            .CreateAsync(userId, name, "UTC");
        Assert.True(result.IsSuccess, result.Error?.ToString());
        return result.Value;
    }

    private static async Task<MembershipContext> CtxAsync(ServiceProvider root, Guid userId, Guid orgId)
    {
        using var scope = root.CreateScope();
        var ms = scope.ServiceProvider.GetRequiredService<IMembershipStore>();
        var m = await ms.FindActiveAsync(userId, orgId);
        Assert.NotNull(m);
        return new MembershipContext(m!.UserId, m.MembershipId, m.OrgId, m.BranchId,
            await ms.IsOwnerAsync(m.MembershipId), await ms.GetPermissionsAsync(m.MembershipId),
            m.TokenVersion);
    }

    private static AutomationGraph NotificationGraph(MembershipContext ctx, string triggerKey)
    {
        var trigger = new AutomationGraphNode("trigger", "trigger", triggerKey,
            new Dictionary<string, string> { ["triggerKey"] = triggerKey }, 0, 0);
        var action = new AutomationGraphNode("action-1", "action", "notification.send",
            new Dictionary<string, string>
            {
                ["actionKey"] = "notification.send",
                ["recipientMembershipId"] = ctx.MembershipId.ToString(),
                ["eventType"] = "review-requested",
                ["category"] = "production"
            }, 300, 0);
        var end = new AutomationGraphNode("end", "end", null, new Dictionary<string, string>(), 600, 0);
        return new AutomationGraph([trigger, action, end],
        [
            new("e1", "trigger", "action-1", null),
            new("e2", "action-1", "end", null)
        ]);
    }

    private static async Task<AutomationDetailView> PublishEnabledAsync(
        ServiceProvider root, MembershipContext ctx, string triggerKey, string name)
        => await PublishEnabledGraphAsync(root, ctx, triggerKey, name, NotificationGraph(ctx, triggerKey));

    private static async Task<AutomationDetailView> PublishEnabledGraphAsync(
        ServiceProvider root, MembershipContext ctx, string triggerKey, string name, AutomationGraph graph,
        Guid? branchId = null)
    {
        using var scope = root.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<AutomationService>();
        var created = await service.CreateAsync(ctx, new AutomationDefinitionInput(
            name, "Synthetic automation", "Administration", branchId, triggerKey, graph));
        Assert.True(created.IsSuccess, created.Error?.ToString());
        var id = created.Value.Definition.AutomationId;
        var validation = await service.ValidateAsync(ctx, id);
        Assert.True(validation.IsSuccess && validation.Value.Valid);
        var submit = await service.SubmitAsync(ctx, id);
        Assert.True(submit.IsSuccess, submit.Error?.ToString());
        var versionId = submit.Value.Versions.First().VersionId;
        var decision = await service.DecideAsync(ctx, id, versionId,
            new AutomationDecisionInput("Approve", "synthetic review"));
        Assert.True(decision.IsSuccess, decision.Error?.ToString());
        var published = await service.PublishAsync(ctx, id, versionId);
        Assert.True(published.IsSuccess, published.Error?.ToString());
        var enabled = await service.SetActivationAsync(ctx, id, "enable");
        Assert.True(enabled.IsSuccess, enabled.Error?.ToString());
        return enabled.Value;
    }

    [Fact]
    public async Task Lifecycle_Simulation_And_Manual_Execution_Are_Real_And_Governed()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var user = await SignupAsync(root, mail, "autoa", "autoa@lab.test");
        var org = await CreateOrgAsync(root, user, "Automation A");
        var ctx = await CtxAsync(root, user, org);
        using var scope = root.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<AutomationService>();
        var runtime = scope.ServiceProvider.GetRequiredService<AutomationRuntimeService>();
        var notifications = scope.ServiceProvider.GetRequiredService<NotificationService>();

        var created = await service.CreateAsync(ctx, new AutomationDefinitionInput(
            "Notify review", "Synthetic notification", "Administration", null, "manual.start",
            NotificationGraph(ctx, "manual.start")));
        Assert.True(created.IsSuccess, created.Error?.ToString());
        var id = created.Value.Definition.AutomationId;
        Assert.Single(created.Value.Versions);
        Assert.Equal("Draft", created.Value.Versions[0].Status);

        var simulation = await service.SimulateAsync(ctx, id,
            new AutomationSimulationRequest("manual.start", null, "fixture", null));
        Assert.True(simulation.IsSuccess, simulation.Error?.ToString());
        Assert.False(simulation.Value.SideEffects);
        Assert.Contains(simulation.Value.Steps, s => s.NodeId == "action-1" && s.Status == "planned");
        var beforeNotify = await notifications.ListAsync(ctx, null, null, null, null, 1, 50);
        Assert.True(beforeNotify.IsSuccess);
        Assert.Equal(0, beforeNotify.Value.Total);

        var submit = await service.SubmitAsync(ctx, id);
        Assert.True(submit.IsSuccess, submit.Error?.ToString());
        var versionId = submit.Value.Versions.First().VersionId;
        var denied = await runtime.ExecuteManualAsync(ctx, id, new AutomationManualExecutionInput(null, null, null));
        Assert.True(denied.IsFailure); // not enabled yet

        var approved = await service.DecideAsync(ctx, id, versionId,
            new AutomationDecisionInput("Approve", "synthetic review"));
        Assert.True(approved.IsSuccess, approved.Error?.ToString());
        var published = await service.PublishAsync(ctx, id, versionId);
        Assert.True(published.IsSuccess, published.Error?.ToString());
        var enabled = await service.SetActivationAsync(ctx, id, "enable");
        Assert.True(enabled.IsSuccess, enabled.Error?.ToString());

        var run = await runtime.ExecuteManualAsync(ctx, id, new AutomationManualExecutionInput(null, null, null));
        Assert.True(run.IsSuccess, run.Error?.ToString());
        Assert.True(run.Value.Execution.Status == "Succeeded", run.Value.Execution.ErrorMessage
            ?? string.Join("; ", run.Value.Nodes.Select(n => $"{n.NodeId}:{n.Status}:{n.ErrorMessage}")));
        Assert.Contains(run.Value.Nodes, n => n.NodeId == "action-1" && n.Status == "Succeeded");
        var afterNotify = await notifications.ListAsync(ctx, null, null, null, null, 1, 50);
        Assert.True(afterNotify.IsSuccess);
        Assert.Equal(1, afterNotify.Value.Total);

        // Changing a published automation creates a new draft; the published version stays pinned.
        var updated = await service.UpdateDraftAsync(ctx, id, new AutomationDraftUpdate(
            NotificationGraph(ctx, "manual.start"), "new draft", null));
        Assert.True(updated.IsSuccess, updated.Error?.ToString());
        Assert.Equal(2, updated.Value.Versions.Count);
        var publishedRow = updated.Value.Versions.Single(v => v.VersionId == versionId);
        Assert.Equal("Published", publishedRow.Status);
        var publishedId = updated.Value.Definition.PublishedVersionId;
        Assert.Equal(versionId, publishedId);
    }

    [Fact]
    public async Task Duplicate_Audit_Event_Does_Not_Duplicate_Execution()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var user = await SignupAsync(root, mail, "autob", "autob@lab.test");
        var org = await CreateOrgAsync(root, user, "Automation B");
        var ctx = await CtxAsync(root, user, org);
        var detail = await PublishEnabledAsync(root, ctx, "case.created", "Case created notification");
        using var scope = root.CreateScope();
        var runtime = scope.ServiceProvider.GetRequiredService<AutomationRuntimeService>();
        var eventId = Guid.NewGuid();
        var record = new AuditRecorded(eventId, "audit.recorded", 1, org, Guid.NewGuid(),
            DateTimeOffset.UtcNow, "membership", ctx.MembershipId.ToString(), "case.created",
            "case", Guid.NewGuid().ToString(), "success", "synthetic", null);
        await runtime.HandleAuditEventAsync(record);
        await runtime.HandleAuditEventAsync(record);
        var executions = await runtime.ListExecutionsAsync(ctx, detail.Definition.AutomationId);
        Assert.True(executions.IsSuccess);
        Assert.Single(executions.Value);
    }

    private static AutomationGraph TaskGraph(string triggerKey)
    {
        var trigger = new AutomationGraphNode("trigger", "trigger", triggerKey,
            new Dictionary<string, string> { ["triggerKey"] = triggerKey }, 0, 0);
        var action = new AutomationGraphNode("action-1", "action", "task.create",
            new Dictionary<string, string>
            {
                ["actionKey"] = "task.create",
                ["caseId"] = "{{event.resourceId}}",
                ["title"] = "Automation follow-up",
                ["priority"] = "High"
            }, 300, 0);
        var end = new AutomationGraphNode("end", "end", null, new Dictionary<string, string>(), 600, 0);
        return new AutomationGraph([trigger, action, end],
        [
            new("e1", "trigger", "action-1", null),
            new("e2", "action-1", "end", null)
        ]);
    }

    private static async Task<Guid> CreateAcceptedCaseAsync(
        ServiceProvider root, MembershipContext ctx, string suffix)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var clinic = await sp.GetRequiredService<CrmService>()
            .CreateClinicAsync(ctx, $"Automation Clinic {suffix}", null, null, null, null, null, true, null);
        Assert.True(clinic.IsSuccess, clinic.Error?.ToString());
        var item = await sp.GetRequiredService<CatalogService>()
            .CreateItemAsync(ctx, $"AUTO-{suffix}", "Crown", "Crown", "unit", 10m, "USD", null);
        Assert.True(item.IsSuccess, item.Error?.ToString());
        var cases = sp.GetRequiredService<CaseService>();
        var created = await cases.CreateAsync(ctx, clinic.Value, null, $"P-{suffix}", "Normal",
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)), null,
            [new CaseLineInput(item.Value, "11", "A2", null, 1, null)]);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        Assert.True((await cases.SubmitAsync(ctx, created.Value.CaseId)).IsSuccess);
        Assert.True((await cases.AcceptAsync(ctx, created.Value.CaseId)).IsSuccess);
        return created.Value.CaseId;
    }

    [Fact]
    public async Task Task_Action_Creates_A_Real_Production_Task_And_Requires_Approval()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var user = await SignupAsync(root, mail, "autoe", "autoe@lab.test");
        var org = await CreateOrgAsync(root, user, "Automation Task");
        var ctx = await CtxAsync(root, user, org);
        var caseId = await CreateAcceptedCaseAsync(root, ctx, "tp1");

        using var scope = root.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<AutomationService>();
        var runtime = scope.ServiceProvider.GetRequiredService<AutomationRuntimeService>();
        var production = scope.ServiceProvider.GetRequiredService<ProductionService>();

        var created = await service.CreateAsync(ctx, new AutomationDefinitionInput(
            "Task follow-up", "Synthetic task action", "Production", null, "manual.start",
            TaskGraph("manual.start")));
        Assert.True(created.IsSuccess, created.Error?.ToString());
        var id = created.Value.Definition.AutomationId;

        var validation = await service.ValidateAsync(ctx, id);
        Assert.True(validation.IsSuccess && validation.Value.Valid);
        Assert.Equal(2, validation.Value.RiskLevel);
        Assert.True(validation.Value.ApprovalRequired);

        var submitted = await service.SubmitAsync(ctx, id);
        Assert.True(submitted.IsSuccess, submitted.Error?.ToString());
        var versionId = submitted.Value.Versions.First().VersionId;
        Assert.True((await service.DecideAsync(ctx, id, versionId,
            new AutomationDecisionInput("Approve", "synthetic review"))).IsSuccess);
        Assert.True((await service.PublishAsync(ctx, id, versionId)).IsSuccess);
        Assert.True((await service.SetActivationAsync(ctx, id, "enable")).IsSuccess);

        var run = await runtime.ExecuteManualAsync(ctx, id,
            new AutomationManualExecutionInput(caseId, "case.accepted", "automation task run"));
        Assert.True(run.IsSuccess, run.Error?.ToString());
        Assert.True(run.Value.Execution.Status == "Succeeded", run.Value.Execution.ErrorMessage
            ?? string.Join("; ", run.Value.Nodes.Select(n => $"{n.NodeId}:{n.Status}:{n.ErrorMessage}")));
        Assert.Contains(run.Value.Nodes, n => n.NodeId == "action-1" && n.Status == "Succeeded");

        var tasks = await production.SearchTasksAsync(ctx, caseId, null, null, null);
        Assert.True(tasks.IsSuccess, tasks.Error?.ToString());
        var task = Assert.Single(tasks.Value.Items);
        Assert.Equal("Automation follow-up", task.Title);
        Assert.Equal(DentalLab.Domain.Cases.ProductionTaskPriority.High, task.Priority);
    }

    private static AutomationGraph ScheduleGraph(MembershipContext ctx)
    {
        var trigger = new AutomationGraphNode("trigger", "trigger", "schedule.daily",
            new Dictionary<string, string>
            {
                ["triggerKey"] = "schedule.daily",
                ["time"] = "09:00",
                ["timezone"] = "UTC"
            }, 0, 0);
        var action = new AutomationGraphNode("action-1", "action", "notification.send",
            new Dictionary<string, string>
            {
                ["actionKey"] = "notification.send",
                ["recipientMembershipId"] = ctx.MembershipId.ToString(),
                ["eventType"] = "review-requested",
                ["category"] = "production"
            }, 300, 0);
        var end = new AutomationGraphNode("end", "end", null, new Dictionary<string, string>(), 600, 0);
        return new AutomationGraph([trigger, action, end],
        [
            new("e1", "trigger", "action-1", null),
            new("e2", "action-1", "end", null)
        ]);
    }

    [Theory]
    [InlineData("quality.ncr.created")]
    [InlineData("document.uploaded")]
    public async Task Event_Triggers_Execute_From_The_Audit_Stream(string action)
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var tag = action.Replace('.', '-');
        var user = await SignupAsync(root, mail, $"auto-{tag}", $"auto-{tag}@lab.test");
        var org = await CreateOrgAsync(root, user, $"Automation event {tag}");
        var ctx = await CtxAsync(root, user, org);
        var detail = await PublishEnabledGraphAsync(root, ctx, action, $"Event {action}",
            NotificationGraph(ctx, action));

        using var scope = root.CreateScope();
        var runtime = scope.ServiceProvider.GetRequiredService<AutomationRuntimeService>();
        var record = new AuditRecorded(Guid.NewGuid(), "audit.recorded", 1, org, Guid.NewGuid(),
            DateTimeOffset.UtcNow, "membership", ctx.MembershipId.ToString(), action,
            "record", Guid.NewGuid().ToString(), "success", "synthetic", null);
        await runtime.HandleAuditEventAsync(record);

        var executions = await runtime.ListExecutionsAsync(ctx, detail.Definition.AutomationId);
        Assert.True(executions.IsSuccess);
        var run = Assert.Single(executions.Value);
        Assert.Equal("Succeeded", run.Status);
        Assert.Equal("event", run.TriggerKind);
    }

    [Fact]
    public async Task Schedule_Is_Persisted_Advanced_And_Executed()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var user = await SignupAsync(root, mail, "autog", "autog@lab.test");
        var org = await CreateOrgAsync(root, user, "Automation Schedule");
        var ctx = await CtxAsync(root, user, org);
        var detail = await PublishEnabledGraphAsync(root, ctx, "schedule.daily", "Daily reminder",
            ScheduleGraph(ctx));

        using var scope = root.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<IAutomationStore>();
        var runtime = scope.ServiceProvider.GetRequiredService<AutomationRuntimeService>();
        var schedules = await store.ListSchedulesAsync(org, detail.Definition.AutomationId);
        var schedule = Assert.Single(schedules);
        Assert.True(schedule.Enabled);
        Assert.True(schedule.NextRunUtc > DateTimeOffset.UtcNow);

        schedule.NextRunUtc = DateTimeOffset.UtcNow.AddMinutes(-1);
        await store.UpdateScheduleAsync(schedule);
        await store.SaveChangesAsync();

        Assert.True(await runtime.RunDueSchedulesAsync() >= 1);

        schedules = await store.ListSchedulesAsync(org, detail.Definition.AutomationId);
        Assert.True(schedules[0].NextRunUtc > DateTimeOffset.UtcNow);
        var executions = await runtime.ListExecutionsAsync(ctx, detail.Definition.AutomationId);
        var run = Assert.Single(executions.Value);
        Assert.Equal("Succeeded", run.Status);
        Assert.Equal("schedule", run.TriggerKind);
    }

    [Fact]
    public async Task Cancellation_Stops_A_Pending_Run_And_Refuses_Finished_Runs()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var user = await SignupAsync(root, mail, "autoh", "autoh@lab.test");
        var org = await CreateOrgAsync(root, user, "Automation Cancel");
        var ctx = await CtxAsync(root, user, org);

        using var scope = root.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<IAutomationStore>();
        var runtime = scope.ServiceProvider.GetRequiredService<AutomationRuntimeService>();
        var pending = new DentalLab.Domain.Automation.AutomationExecution
        {
            ExecutionId = Guid.NewGuid(), OrgId = org, AutomationId = Guid.NewGuid(),
            VersionId = Guid.NewGuid(), TriggerKey = "manual.start", TriggerKind = "manual",
            Status = "Pending", InitiatingMembershipId = ctx.MembershipId,
            IdempotencyKey = $"cancel-test:{Guid.NewGuid():N}", InputJson = "{}",
            StartedAtUtc = DateTimeOffset.UtcNow
        };
        await store.AddExecutionAsync(pending);
        await store.SaveChangesAsync();

        var cancelled = await runtime.CancelAsync(ctx, pending.ExecutionId);
        Assert.True(cancelled.IsSuccess, cancelled.Error?.ToString());
        Assert.Equal("Cancelled", cancelled.Value.Execution.Status);
        Assert.NotNull(cancelled.Value.Execution.CancelRequestedAtUtc);
        Assert.True((await runtime.CancelAsync(ctx, pending.ExecutionId)).IsFailure);
    }

    [Fact]
    public async Task Branch_Scoped_Automation_Rejects_A_Caller_From_Another_Branch()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var user = await SignupAsync(root, mail, "autoi", "autoi@lab.test");
        var org = await CreateOrgAsync(root, user, "Automation Branch");
        var ctx = await CtxAsync(root, user, org);
        var detail = await PublishEnabledGraphAsync(root, ctx, "manual.start", "Branch scoped",
            NotificationGraph(ctx, "manual.start"), Guid.NewGuid());

        using var scope = root.CreateScope();
        var runtime = scope.ServiceProvider.GetRequiredService<AutomationRuntimeService>();
        var run = await runtime.ExecuteManualAsync(ctx, detail.Definition.AutomationId,
            new AutomationManualExecutionInput(null, null, "branch run"));
        Assert.True(run.IsFailure);
    }

    [Fact]
    public async Task Templates_Create_Valid_Drafts_Using_Only_Registered_Capabilities()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var user = await SignupAsync(root, mail, "autoj", "autoj@lab.test");
        var org = await CreateOrgAsync(root, user, "Automation Templates");
        var ctx = await CtxAsync(root, user, org);

        using var scope = root.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<AutomationService>();
        Assert.Equal(4, AutomationCatalogRegistry.Templates.Count);
        foreach (var template in AutomationCatalogRegistry.Templates)
        {
            var created = await service.CreateAsync(ctx, new AutomationDefinitionInput(
                template.Name, template.Description, template.Category, null, template.TriggerKey,
                template.Graph));
            Assert.True(created.IsSuccess, created.Error?.ToString());
            var id = created.Value.Definition.AutomationId;
            var validation = await service.ValidateAsync(ctx, id);
            Assert.True(validation.IsSuccess);
            Assert.True(validation.Value.Valid, $"{template.Key}: "
                + string.Join("; ", validation.Value.Issues.Select(i => $"{i.Code}:{i.Message}")));
            Assert.Equal(template.ApprovalRequired, validation.Value.ApprovalRequired);
            var simulation = await service.SimulateAsync(ctx, id,
                new AutomationSimulationRequest(template.TriggerKey, null, "fixture", null));
            Assert.True(simulation.IsSuccess, simulation.Error?.ToString());
            Assert.False(simulation.Value.SideEffects);
        }
    }

    [Fact]
    public async Task Tenant_Isolation_And_Unpublished_Execution_Are_Denied()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userA = await SignupAsync(root, mail, "autoc", "autoc@lab.test");
        var userB = await SignupAsync(root, mail, "autod", "autod@lab.test");
        var orgA = await CreateOrgAsync(root, userA, "Automation Tenant A");
        var orgB = await CreateOrgAsync(root, userB, "Automation Tenant B");
        var ctxA = await CtxAsync(root, userA, orgA);
        var ctxB = await CtxAsync(root, userB, orgB);
        using var scopeA = root.CreateScope();
        var serviceA = scopeA.ServiceProvider.GetRequiredService<AutomationService>();
        var created = await serviceA.CreateAsync(ctxA, new AutomationDefinitionInput(
            "Private automation", "Synthetic", "Administration", null, "manual.start",
            NotificationGraph(ctxA, "manual.start")));
        Assert.True(created.IsSuccess);
        var id = created.Value.Definition.AutomationId;
        using var scopeB = root.CreateScope();
        var serviceB = scopeB.ServiceProvider.GetRequiredService<AutomationService>();
        var runtimeB = scopeB.ServiceProvider.GetRequiredService<AutomationRuntimeService>();
        Assert.True((await serviceB.GetAsync(ctxB, id)).IsFailure);
        Assert.True((await serviceB.ListAsync(ctxB)).Value!.Count == 0);
        Assert.True((await runtimeB.ExecuteManualAsync(ctxB, id,
            new AutomationManualExecutionInput(null, null, null))).IsFailure);
    }
}
