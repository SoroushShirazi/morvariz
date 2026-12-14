// MP23: analytical correctness tests over isolated real SQL. The assertions use
// independently known timestamps and counts; they do not call the production
// formulas to derive expected values.

using DentalLab.Application.AI;
using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Workflows;
using DentalLab.Domain.Cases;
using DentalLab.Infrastructure.Persistence;
using DentalLab.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class WorkflowIntelligenceTests : IClassFixture<TestDatabase>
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
            await ms.IsOwnerAsync(m.MembershipId), await ms.GetPermissionsAsync(m.MembershipId), m.TokenVersion);
    }

    private sealed record Seed(Guid CaseId, Guid ClinicId, Guid ItemId, Guid ReworkTaskId);

    private static async Task<Seed> SeedAcceptedCaseAsync(
        ServiceProvider root, MembershipContext ctx, string tag)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var clinic = await sp.GetRequiredService<CrmService>()
            .CreateClinicAsync(ctx, $"WF Clinic {tag}", null, null, null, null, null, true, null);
        var item = await sp.GetRequiredService<CatalogService>()
            .CreateItemAsync(ctx, $"WF-{tag}", "Zirconia Crown", "Crown", "unit", 100m, "USD", null);
        var cases = sp.GetRequiredService<CaseService>();
        var created = await cases.CreateAsync(ctx, clinic.Value, null, $"WF-P-{tag}", "Normal",
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(20)), "Workflow test",
            [new CaseLineInput(item.Value, "16", "A2", "Zirconia", 1, null)]);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        Assert.True((await cases.SubmitAsync(ctx, created.Value.CaseId)).IsSuccess);
        Assert.True((await cases.AcceptAsync(ctx, created.Value.CaseId)).IsSuccess);

        var production = sp.GetRequiredService<ProductionService>();
        var inspection = await production.RecordInspectionAsync(
            ctx, created.Value.CaseId, null, "Fail", "Marginal fit");
        Assert.True(inspection.IsSuccess, inspection.Error?.ToString());
        var rework = await production.CreateReworkAsync(ctx, created.Value.CaseId,
            inspection.Value.InspectionId,
            new TaskInput("Rework margin", null, ctx.MembershipId, null, null, "Normal"));
        Assert.True(rework.IsSuccess, rework.Error?.ToString());

        return new Seed(created.Value.CaseId, clinic.Value, item.Value, rework.Value.TaskId);
    }

    private static async Task<Guid> CreateTaskAsync(
        ServiceProvider root, MembershipContext ctx, Guid caseId, string title,
        TaskKind kind)
    {
        using var scope = root.CreateScope();
        var production = scope.ServiceProvider.GetRequiredService<ProductionService>();
        var created = await production.CreateTaskAsync(ctx, caseId,
            new TaskInput(title, null, ctx.MembershipId, null, null, "Normal"));
        Assert.True(created.IsSuccess, created.Error?.ToString());
        var id = created.Value.TaskId;
        if (kind == TaskKind.InProgress || kind == TaskKind.Completed || kind == TaskKind.Blocked)
            Assert.True((await production.StartTaskAsync(ctx, id)).IsSuccess);
        if (kind == TaskKind.Blocked)
            Assert.True((await production.BlockTaskAsync(ctx, id, "Waiting on model review")).IsSuccess);
        if (kind == TaskKind.Completed)
            Assert.True((await production.CompleteTaskAsync(ctx, id, "Finished")).IsSuccess);
        return id;
    }

    private enum TaskKind { Open, InProgress, Blocked, Completed }

    private static async Task SetTimesAsync(
        Guid orgId, Guid taskId,
        DateTimeOffset created, DateTimeOffset? started = null, DateTimeOffset? completed = null)
    {
        var tenant = new AsyncLocalTenantScope();
        using var id = tenant.BeginScope(orgId);
        await using var db = TestServices.NewDbContext(tenant);
        var task = await db.ProductionTasks.IgnoreQueryFilters()
            .SingleAsync(t => t.TaskId == taskId);
        task.CreatedAtUtc = created;
        task.StartedAtUtc = started;
        task.CompletedAtUtc = completed;
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Production_Overview_Computes_Queues_Insights_And_Instances()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "wf1", "wf1@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Workflow Lab 1");
        var ctx = await CtxAsync(root, userId, orgId);
        var seed = await SeedAcceptedCaseAsync(root, ctx, "A");
        var now = DateTimeOffset.UtcNow;

        var openOld = await CreateTaskAsync(root, ctx, seed.CaseId, "Open old", TaskKind.Open);
        var openNew = await CreateTaskAsync(root, ctx, seed.CaseId, "Open new", TaskKind.Open);
        var progress = await CreateTaskAsync(root, ctx, seed.CaseId, "Running", TaskKind.InProgress);
        var blocked = await CreateTaskAsync(root, ctx, seed.CaseId, "Blocked", TaskKind.Blocked);
        var completed = new List<Guid>();
        for (var i = 1; i <= 6; i++)
            completed.Add(await CreateTaskAsync(root, ctx, seed.CaseId, $"Completed {i}", TaskKind.Completed));

        await SetTimesAsync(orgId, openOld, now.AddDays(-6));
        await SetTimesAsync(orgId, openNew, now.AddDays(-1));
        await SetTimesAsync(orgId, progress, now.AddDays(-5), now.AddDays(-4));
        await SetTimesAsync(orgId, blocked, now.AddDays(-5), now.AddDays(-4));
        for (var i = 0; i < completed.Count; i++)
        {
            var completedAt = now.AddDays(-(i + 1));
            var createdAt = now.AddDays(-2 * (i + 1));
            await SetTimesAsync(orgId, completed[i],
                createdAt, createdAt.AddHours(6), completedAt);
        }
        Assert.True((await AddDependencyAsync(root, ctx, openNew, blocked)).IsSuccess);

        using var scope = root.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<WorkflowIntelligenceService>();
        var result = await service.GetOverviewAsync(ctx, WorkflowKeys.Production, 30);
        Assert.True(result.IsSuccess, result.Error?.ToString());
        var overview = result.Value;

        Assert.Equal(WorkflowKeys.Production, overview.Workflow);
        Assert.Equal(11, overview.Metrics.TotalInstances);
        Assert.Equal(5, overview.Metrics.ActiveInstances);
        Assert.Equal(1, overview.Metrics.Blocked);
        Assert.Equal(1, overview.Metrics.ReworkActive);
        Assert.Equal(1, overview.Metrics.BlockedDependencyEdges);
        Assert.True(overview.Metrics.MedianOpenAgeHours >= 24);
        Assert.Equal(3, overview.Metrics.OpenAgeSample);
        Assert.Equal(6, overview.Metrics.LifetimeSample);
        Assert.Contains(overview.Insights, i => i.Code == "queue-age-open");
        Assert.Contains(overview.Insights, i => i.Code == "blocked-work");
        Assert.Contains(overview.Insights, i => i.Code == "dependency-blocker");
        Assert.Contains(overview.Insights, i => i.Code == "rework-recorded");
        Assert.All(overview.Insights, i => Assert.True(i.SampleSize > 0));
        Assert.All(overview.Insights, i => Assert.False(string.IsNullOrWhiteSpace(i.RecommendationKey)));
        Assert.Single(overview.Workload);
        Assert.Equal(5, overview.Workload[0].ActiveTasks);
        Assert.Contains(overview.Coverage, c => c.Key == "task-blocked-age"
            && c.State == "not-instrumented");

        var instances = await service.ListInstancesAsync(
            ctx, WorkflowKeys.Production, "Open", null, null, null, null, 1, 50, 30);
        Assert.True(instances.IsSuccess, instances.Error?.ToString());
        Assert.Equal(3, instances.Value.Total);
        Assert.All(instances.Value.Items, i => Assert.False(string.IsNullOrWhiteSpace(i.Route)));
    }

    [Fact]
    public async Task Insight_Review_Is_Persisted_And_Visible_On_Next_Read()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "wf2", "wf2@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Workflow Lab 2");
        var ctx = await CtxAsync(root, userId, orgId);
        var seed = await SeedAcceptedCaseAsync(root, ctx, "B");
        var blocked = await CreateTaskAsync(root, ctx, seed.CaseId, "Blocked review", TaskKind.Blocked);
        _ = blocked;

        using var scope = root.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<WorkflowIntelligenceService>();
        var before = await service.GetOverviewAsync(ctx, WorkflowKeys.Production, 30);
        Assert.True(before.IsSuccess, before.Error?.ToString());
        var insight = before.Value.Insights.First(i => i.Code == "blocked-work");
        var reviewed = await service.ReviewInsightAsync(ctx, new WorkflowInsightReviewRequest(
            WorkflowKeys.Production, 30, insight.Key, WorkflowInsightStatuses.Investigating,
            "Assign an owner to check the blocked task."));
        Assert.True(reviewed.IsSuccess, reviewed.Error?.ToString());

        var after = await service.GetOverviewAsync(ctx, WorkflowKeys.Production, 30);
        Assert.True(after.IsSuccess, after.Error?.ToString());
        var reloaded = after.Value.Insights.Single(i => i.Key == insight.Key);
        Assert.Equal(WorkflowInsightStatuses.Investigating, reloaded.ReviewStatus);
        Assert.Contains("owner", reloaded.ReviewNote);
    }

    [Fact]
    public async Task Case_Workflow_Reports_Stages_And_Observed_Transitions()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "wf3", "wf3@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Workflow Lab 3");
        var ctx = await CtxAsync(root, userId, orgId);
        var seed = await SeedAcceptedCaseAsync(root, ctx, "C");

        using (var seedScope = root.CreateScope())
        {
            var cases = seedScope.ServiceProvider.GetRequiredService<CaseService>();
            var completed = await cases.CreateAsync(ctx, seed.ClinicId, null, "WF-P-COMP", "Normal",
                null, null, [new CaseLineInput(seed.ItemId, "21", "A2", "Zirconia", 1, null)]);
            Assert.True(completed.IsSuccess, completed.Error?.ToString());
            Assert.True((await cases.SubmitAsync(ctx, completed.Value.CaseId)).IsSuccess);
            Assert.True((await cases.AcceptAsync(ctx, completed.Value.CaseId)).IsSuccess);
            Assert.True((await cases.CompleteAsync(ctx, completed.Value.CaseId)).IsSuccess);
        }

        using var scope = root.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<WorkflowIntelligenceService>();
        var result = await service.GetOverviewAsync(ctx, WorkflowKeys.Case, 30);
        Assert.True(result.IsSuccess, result.Error?.ToString());
        var overview = result.Value;
        Assert.Equal(WorkflowKeys.Case, overview.Workflow);
        Assert.Contains(overview.Selected.Stages, s => s.Key == "accepted" && s.CurrentCount == 1);
        var submitted = overview.Selected.Transitions.Single(t => t.TriggerKey == "wfTriggerSubmit");
        var accepted = overview.Selected.Transitions.Single(t => t.TriggerKey == "wfTriggerAccept");
        Assert.True(submitted.ObservedCount >= 1);
        Assert.True(accepted.ObservedCount >= 1);
        Assert.True(overview.Metrics.MedianCaseCycleHours is not null);
    }

    [Fact]
    public async Task Cross_Tenant_Access_Is_Blind()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var u1 = await SignupAsync(root, mail, "wf4a", "wf4a@lab.test");
        var o1 = await CreateOrgAsync(root, u1, "Workflow Lab 4A");
        var ctx1 = await CtxAsync(root, u1, o1);
        var seed = await SeedAcceptedCaseAsync(root, ctx1, "D");
        _ = seed;

        var u2 = await SignupAsync(root, mail, "wf4b", "wf4b@lab.test");
        var o2 = await CreateOrgAsync(root, u2, "Workflow Lab 4B");
        var ctx2 = await CtxAsync(root, u2, o2);
        using var scope = root.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<WorkflowIntelligenceService>();
        var other = await service.GetOverviewAsync(ctx2, WorkflowKeys.Production, 30);
        Assert.True(other.IsSuccess, other.Error?.ToString());
        Assert.Equal(0, other.Value.Metrics.TotalInstances);
        var instances = await service.ListInstancesAsync(
            ctx2, WorkflowKeys.Production, null, null, null, null, null, 1, 50, 30);
        Assert.True(instances.IsSuccess, instances.Error?.ToString());
        Assert.Empty(instances.Value.Items);
        var review = await service.ReviewInsightAsync(ctx2, new WorkflowInsightReviewRequest(
            WorkflowKeys.Production, 30, "production:blocked-work:blocked:20260101:30",
            WorkflowInsightStatuses.Reviewed, null));
        Assert.False(review.IsSuccess);
    }

    [Fact]
    public async Task Copilot_Workflow_Tool_Uses_The_Same_Authoritative_Overview()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "wf5", "wf5@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Workflow Lab 5");
        var ctx = await CtxAsync(root, userId, orgId);
        var seed = await SeedAcceptedCaseAsync(root, ctx, "E");
        var blocked = await CreateTaskAsync(root, ctx, seed.CaseId, "Blocked chat", TaskKind.Blocked);
        _ = blocked;

        using var scope = root.CreateScope();
        var copilot = scope.ServiceProvider.GetRequiredService<CopilotService>();
        var reply = await copilot.AskAsync(ctx, new CopilotAskRequest(
            "Where is work accumulating?", "en", null, null));
        Assert.True(reply.IsSuccess, reply.Error?.ToString());
        Assert.Equal(CopilotIntent.Workflow, reply.Value.Intent);
        Assert.Contains(reply.Value.Sources, s => s.Kind == "workflow-intelligence");
        Assert.Contains(reply.Value.Facts, f => f.Key == "workflow-blocked" && f.Value == "1");
        Assert.True(reply.Value.ReadOnly);
        Assert.DoesNotContain("fabricat", reply.Value.Answer, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Limited_Permissions_Do_Not_Load_Quality_Equipment_Or_Case_Data()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "wf6", "wf6@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Workflow Lab 6");
        var ctx = await CtxAsync(root, userId, orgId);
        var seed = await SeedAcceptedCaseAsync(root, ctx, "F");
        _ = seed;

        var limited = new MembershipContext(ctx.UserId, ctx.MembershipId, ctx.OrgId, null,
            false, ["tasks.read"], ctx.TokenVersion);
        using var scope = root.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<WorkflowIntelligenceService>();
        var result = await service.GetOverviewAsync(limited, WorkflowKeys.Production, 30);
        Assert.True(result.IsSuccess, result.Error?.ToString());
        var overview = result.Value;
        Assert.False(overview.Permissions.CanReadQuality);
        Assert.False(overview.Permissions.CanReadEquipment);
        Assert.False(overview.Permissions.CanReadCases);
        Assert.Equal(0, overview.Metrics.Inspections);
        Assert.Equal(0, overview.Metrics.FailedInspections);
        Assert.Equal(0, overview.Metrics.ActiveHolds);
        Assert.Empty(overview.Workcells);
        Assert.DoesNotContain(overview.Insights, i => i.Code == "quality-failures");
        var instances = await service.ListInstancesAsync(
            limited, WorkflowKeys.Production, null, null, null, null, null, 1, 50, 30);
        Assert.True(instances.IsSuccess, instances.Error?.ToString());
        Assert.All(instances.Value.Items, i => Assert.Null(i.CaseNumber));
    }

    private static async Task<DentalLab.Domain.Common.Result<TaskDependencyDetails>> AddDependencyAsync(
        ServiceProvider root, MembershipContext ctx, Guid taskId, Guid dependsOnId)
    {
        using var scope = root.CreateScope();
        var production = scope.ServiceProvider.GetRequiredService<ProductionService>();
        return await production.AddDependencyAsync(ctx, taskId, dependsOnId);
    }
}
