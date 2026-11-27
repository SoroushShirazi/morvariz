// Phase 29: real aggregation tests for the Production Control Tower. Synthetic
// organizations only; isolated test database; no production record is written
// by the tower itself.

using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.ProductionControl;
using DentalLab.Application.Quality;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class ProductionControlTests : IClassFixture<TestDatabase>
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

    private static async Task<Guid> CreateAcceptedCaseAsync(
        ServiceProvider root, MembershipContext ctx, string suffix,
        DateOnly? dueDate = null, Guid? branchId = null)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var clinic = await sp.GetRequiredService<CrmService>()
            .CreateClinicAsync(ctx, $"CT Clinic {suffix}", null, null, null, null, null, true, null);
        Assert.True(clinic.IsSuccess, clinic.Error?.ToString());
        var item = await sp.GetRequiredService<CatalogService>()
            .CreateItemAsync(ctx, $"CT-{suffix}", "Crown", "Crown", "unit", 10m, "USD", null);
        Assert.True(item.IsSuccess, item.Error?.ToString());
        var cases = sp.GetRequiredService<CaseService>();
        var created = await cases.CreateAsync(ctx, clinic.Value, null, $"CT-{suffix}", "Normal",
            dueDate, null, [new CaseLineInput(item.Value, "11", "A2", null, 1, null)], branchId);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        Assert.True((await cases.SubmitAsync(ctx, created.Value.CaseId)).IsSuccess);
        Assert.True((await cases.AcceptAsync(ctx, created.Value.CaseId)).IsSuccess);
        return created.Value.CaseId;
    }

    private static async Task<Guid> CreateTaskAsync(
        ServiceProvider root, MembershipContext ctx, Guid caseId, string title, DateOnly? dueDate)
    {
        using var scope = root.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<ProductionService>()
            .CreateTaskAsync(ctx, caseId, new TaskInput(title, null, null, dueDate, null, "Normal"));
        Assert.True(result.IsSuccess, result.Error?.ToString());
        return result.Value.TaskId;
    }

    private static async Task BackdateCaseAsync(ServiceProvider root, Guid orgId, Guid caseId, DateOnly dueDate)
    {
        using var scope = root.CreateScope();
        var db = scope.ServiceProvider
            .GetRequiredService<DentalLab.Infrastructure.Persistence.OperationsDbContext>();
        var kase = await db.Cases.IgnoreQueryFilters()
            .FirstAsync(c => c.OrgId == orgId && c.CaseId == caseId);
        kase.DueDate = dueDate;
        await db.SaveChangesAsync();
    }

    private static long Metric(ProductionControlOverview overview, string key) =>
        overview.Metrics.Single(m => m.Key == key).Value;

    [Fact]
    public async Task Overview_Counts_Are_Real_And_Drilldown_Reconciles()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var user = await SignupAsync(root, mail, "cta", "cta@lab.test");
        var org = await CreateOrgAsync(root, user, "Control A");
        var ctx = await CtxAsync(root, user, org);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        var caseA = await CreateAcceptedCaseAsync(root, ctx, "a1", today.AddDays(1));
        await BackdateCaseAsync(root, org, caseA, today.AddDays(-2));
        var overdueTask = await CreateTaskAsync(root, ctx, caseA, "Overdue crown", today.AddDays(-1));
        await CreateTaskAsync(root, ctx, caseA, "Due soon crown", today.AddDays(2));
        var blockedTask = await CreateTaskAsync(root, ctx, caseA, "Blocked crown", null);
        using (var scope = root.CreateScope())
        {
            Assert.True((await scope.ServiceProvider.GetRequiredService<ProductionService>()
                .BlockTaskAsync(ctx, blockedTask, "Waiting for material")).IsSuccess);
        }

        var caseB = await CreateAcceptedCaseAsync(root, ctx, "b1", today.AddDays(10));
        var completedTask = await CreateTaskAsync(root, ctx, caseB, "Finished crown", today);
        using (var scope = root.CreateScope())
        {
            var produced = scope.ServiceProvider.GetRequiredService<ProductionService>();
            Assert.True((await produced.CompleteTaskAsync(ctx, completedTask, "Synthetic completion")).IsSuccess);
        }

        using var readScope = root.CreateScope();
        var service = readScope.ServiceProvider.GetRequiredService<ProductionControlService>();
        var overview = await service.GetOverviewAsync(ctx, null, 3, 30);
        Assert.True(overview.IsSuccess, overview.Error?.ToString());
        var data = overview.Value;

        Assert.Equal(3, Metric(data, "work.open"));
        Assert.Equal(2, Metric(data, "work.waiting"));
        Assert.Equal(0, Metric(data, "work.active"));
        Assert.Equal(1, Metric(data, "work.blocked"));
        Assert.Equal(1, Metric(data, "work.overdue"));
        Assert.Equal(1, Metric(data, "work.due-soon"));
        Assert.Equal(1, Metric(data, "work.completed"));
        Assert.Equal(2, Metric(data, "cases.active"));
        Assert.Equal(1, Metric(data, "cases.overdue"));
        Assert.True(data.DataQuality.MissingDueDateCases == 0);
        Assert.Equal("ct-metrics-v1", data.DefinitionVersion);
        Assert.Equal("live-source-tables", data.DataSource);

        var open = await service.ListWorkItemsAsync(ctx, "open", null, null, 3, 30, 1, 25);
        Assert.True(open.IsSuccess);
        Assert.Equal(Metric(data, "work.open"), open.Value.Total);
        var overdue = await service.ListWorkItemsAsync(ctx, "overdue", null, null, 3, 30, 1, 25);
        Assert.Equal(Metric(data, "work.overdue"), overdue.Value.Total);
        Assert.Contains(overdue.Value.Items, i => i.TaskId == overdueTask && i.Reasons.Contains("overdue"));
        var blocked = await service.ListWorkItemsAsync(ctx, "blocked", null, null, 3, 30, 1, 25);
        Assert.Equal(Metric(data, "work.blocked"), blocked.Value.Total);
        Assert.All(blocked.Value.Items, i => Assert.Contains("blocked", i.Reasons));

        var activeCases = await service.ListCasesAsync(ctx, "active", null, null, 1, 25);
        Assert.Equal(Metric(data, "cases.active"), activeCases.Value.Total);
        var overdueCases = await service.ListCasesAsync(ctx, "overdue", null, null, 1, 25);
        Assert.Equal(Metric(data, "cases.overdue"), overdueCases.Value.Total);
        Assert.Contains(overdueCases.Value.Items, c => c.CaseId == caseA);
    }

    [Fact]
    public async Task Branch_Scope_Is_Resolved_Server_Side_And_Isolated()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var user = await SignupAsync(root, mail, "ctb", "ctb@lab.test");
        var org = await CreateOrgAsync(root, user, "Control Branch");
        var ctx = await CtxAsync(root, user, org);

        Guid branchX;
        Guid branchY;
        using (var scope = root.CreateScope())
        {
            var orgs = scope.ServiceProvider.GetRequiredService<OrganizationService>();
            var x = await orgs.CreateBranchAsync(ctx, "Branch X");
            var y = await orgs.CreateBranchAsync(ctx, "Branch Y");
            Assert.True(x.IsSuccess && y.IsSuccess);
            branchX = x.Value;
            branchY = y.Value;
        }

        var caseX = await CreateAcceptedCaseAsync(root, ctx, "x1", null, branchX);
        await CreateTaskAsync(root, ctx, caseX, "X task", null);
        var caseY = await CreateAcceptedCaseAsync(root, ctx, "y1", null, branchY);
        await CreateTaskAsync(root, ctx, caseY, "Y task", null);

        var branchCtx = ctx with { BranchId = branchX };
        using var scope2 = root.CreateScope();
        var service = scope2.ServiceProvider.GetRequiredService<ProductionControlService>();

        var scoped = await service.GetOverviewAsync(branchCtx, null, 3, 30);
        Assert.True(scoped.IsSuccess, scoped.Error?.ToString());
        Assert.Equal(branchX, scoped.Value.Scope.BranchId);
        Assert.Equal(1, Metric(scoped.Value, "work.open"));
        Assert.Equal(1, Metric(scoped.Value, "cases.active"));

        var rows = await service.ListWorkItemsAsync(branchCtx, "open", null, null, 3, 30, 1, 25);
        Assert.All(rows.Value.Items, i => Assert.Equal(branchX, i.BranchId));

        // A branch-scoped caller cannot request another branch.
        Assert.True((await service.GetOverviewAsync(branchCtx, branchY, 3, 30)).IsFailure);

        var orgWide = await service.GetOverviewAsync(ctx, null, 3, 30);
        Assert.Equal(2, Metric(orgWide.Value, "work.open"));
        Assert.Contains(orgWide.Value.Branches, b => b.BranchId == branchX && b.Open == 1);
        Assert.Contains(orgWide.Value.Branches, b => b.BranchId == branchY && b.Open == 1);
    }

    [Fact]
    public async Task Tenant_Isolation_And_Invalid_Filters_Are_Rejected()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userA = await SignupAsync(root, mail, "ctc", "ctc@lab.test");
        var userB = await SignupAsync(root, mail, "ctd", "ctd@lab.test");
        var orgA = await CreateOrgAsync(root, userA, "Control Tenant A");
        var orgB = await CreateOrgAsync(root, userB, "Control Tenant B");
        var ctxA = await CtxAsync(root, userA, orgA);
        var ctxB = await CtxAsync(root, userB, orgB);

        var caseA = await CreateAcceptedCaseAsync(root, ctxA, "ta1");
        await CreateTaskAsync(root, ctxA, caseA, "Tenant A task", null);

        using var scope = root.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<ProductionControlService>();
        var b = await service.GetOverviewAsync(ctxB, null, 3, 30);
        Assert.True(b.IsSuccess);
        Assert.Equal(0, Metric(b.Value, "work.open"));
        Assert.Empty((await service.ListWorkItemsAsync(ctxB, "open", null, null, 3, 30, 1, 25)).Value.Items);
        Assert.Empty((await service.ListCasesAsync(ctxB, "active", null, null, 1, 25)).Value.Items);

        Assert.True((await service.ListWorkItemsAsync(ctxA, "nonsense", null, null, 3, 30, 1, 25)).IsFailure);
        Assert.True((await service.GetOverviewAsync(ctxA, Guid.NewGuid(), 3, 30)).IsFailure);
    }

    [Fact]
    public async Task Quality_Hold_And_Data_Quality_Are_Reported_Without_Mutation()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var user = await SignupAsync(root, mail, "cte", "cte@lab.test");
        var org = await CreateOrgAsync(root, user, "Control Hold");
        var ctx = await CtxAsync(root, user, org);

        var caseId = await CreateAcceptedCaseAsync(root, ctx, "h1");
        using (var scope = root.CreateScope())
        {
            var holds = scope.ServiceProvider.GetRequiredService<QualityHoldService>();
            var created = await holds.CreateAsync(ctx, "Case", caseId, "Synthetic quality hold");
            Assert.True(created.IsSuccess, created.Error?.ToString());
        }

        using var readScope = root.CreateScope();
        var service = readScope.ServiceProvider.GetRequiredService<ProductionControlService>();
        var overview = await service.GetOverviewAsync(ctx, null, 3, 30);
        Assert.True(overview.IsSuccess);
        var data = overview.Value;
        Assert.Equal(1, Metric(data, "quality.active-holds"));
        var blocker = Assert.Single(data.Blockers);
        Assert.Equal(caseId, blocker.CaseId);
        Assert.Contains("Synthetic quality hold", blocker.Reason);
        Assert.Contains("cases.missing-due-date", data.DataQuality.Codes);
        Assert.Equal(1, data.DataQuality.MissingDueDateCases);
        Assert.Empty((await service.ListWorkItemsAsync(ctx, "open", null, null, 3, 30, 1, 25)).Value.Items);
    }

    [Fact]
    public async Task Trend_And_Export_Use_The_Same_Real_Filter()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var user = await SignupAsync(root, mail, "ctg", "ctg@lab.test");
        var org = await CreateOrgAsync(root, user, "Control Trend");
        var ctx = await CtxAsync(root, user, org);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        var caseId = await CreateAcceptedCaseAsync(root, ctx, "t1");
        var taskId = await CreateTaskAsync(root, ctx, caseId, "Trend crown", today.AddDays(-1));
        using (var scope = root.CreateScope())
        {
            Assert.True((await scope.ServiceProvider.GetRequiredService<ProductionService>()
                .CompleteTaskAsync(ctx, taskId, "done")).IsSuccess);
        }

        using var readScope = root.CreateScope();
        var service = readScope.ServiceProvider.GetRequiredService<ProductionControlService>();
        var overview = await service.GetOverviewAsync(ctx, null, 3, 7);
        Assert.True(overview.IsSuccess);
        var point = Assert.Single(overview.Value.Trend.Where(p => p.CompletedTasks > 0));
        Assert.Equal(today, point.Date);
        Assert.Equal(1, point.CompletedTasks);

        var export = await service.ExportAsync(ctx, "work", "completed", "Trend", null, 3, 7);
        Assert.True(export.IsSuccess, export.Error?.ToString());
        Assert.Equal(1, export.Value.Rows);
        var csv = System.Text.Encoding.UTF8.GetString(export.Value.Content);
        Assert.Contains("Trend crown", csv);
        Assert.Contains("DefinitionVersion", csv);
        Assert.Contains("production-control-work-completed", export.Value.FileName);

        var deniedCtx = ctx with
        {
            IsOwner = false,
            Permissions = ctx.Permissions.Where(p => p != "production.export").ToList()
        };
        Assert.True((await service.ExportAsync(deniedCtx, "work", "completed", null, null, 3, 7)).IsFailure);
    }

    [Fact]
    public async Task Completed_Period_And_Search_Use_Real_Records()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var user = await SignupAsync(root, mail, "ctf", "ctf@lab.test");
        var org = await CreateOrgAsync(root, user, "Control Period");
        var ctx = await CtxAsync(root, user, org);

        var caseId = await CreateAcceptedCaseAsync(root, ctx, "p1");
        var taskId = await CreateTaskAsync(root, ctx, caseId, "Polishing step", null);
        using (var scope = root.CreateScope())
        {
            Assert.True((await scope.ServiceProvider.GetRequiredService<ProductionService>()
                .CompleteTaskAsync(ctx, taskId, "done")).IsSuccess);
        }

        using var readScope = root.CreateScope();
        var service = readScope.ServiceProvider.GetRequiredService<ProductionControlService>();
        var overview = await service.GetOverviewAsync(ctx, null, 3, 7);
        Assert.Equal(1, Metric(overview.Value, "work.completed"));
        Assert.Equal(0, Metric(overview.Value, "work.open"));

        var completed = await service.ListWorkItemsAsync(ctx, "completed", "Polishing", null, 3, 7, 1, 25);
        Assert.True(completed.IsSuccess);
        Assert.Equal(1, completed.Value.Total);
        Assert.Equal(taskId, completed.Value.Items[0].TaskId);
        var miss = await service.ListWorkItemsAsync(ctx, "completed", "no-such-case", null, 3, 7, 1, 25);
        Assert.Equal(0, miss.Value.Total);
    }
}
