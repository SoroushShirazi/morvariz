// Feature 44 acceptance: saved-report execution, bounded run history, sharing,
// server-side export, scheduled artifacts + notification, deletion cleanup and
// branch/permission/cross-org enforcement. Isolated Test DB only.

using DentalLab.Application.Analytics;
using DentalLab.Application.Analytics.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Notifications;
using DentalLab.Application.Queue;
using DentalLab.Domain.Analytics;
using DentalLab.Domain.Common;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class AnalyticsExecutionTests : IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";

    private static ServiceProvider New() => TestServices.Build(new TestOptions());

    private static async Task<(Guid UserId, Guid OrgId, MembershipContext Ctx)> OwnerAsync(
        ServiceProvider root, TestMailBox mail, string suffix)
    {
        var user = await SignupAsync(root, mail, "ex" + suffix, $"ex{suffix}@lab.test");
        var org = await CreateOrgAsync(root, user, "EX Lab " + suffix);
        return (user, org, await CtxAsync(root, user, org));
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

    private static T Ok<T>(Result<T> r)
    {
        Assert.True(r.IsSuccess, r.Error?.ToString() ?? r.Error?.Code);
        return r.Value!;
    }

    private static void Ok(Result r) => Assert.True(r.IsSuccess, r.Error?.ToString() ?? r.Error?.Code);

    private static void FailCode(Result r, string code)
    {
        Assert.True(r.IsFailure, "expected failure, got success");
        Assert.Equal(code, r.Error!.Code);
    }

    private static void FailCode<T>(Result<T> r, string code)
    {
        Assert.True(r.IsFailure, "expected failure, got success");
        Assert.Equal(code, r.Error!.Code);
    }

    private static async Task<SavedReportDetails> SavedAsync(
        ServiceProvider root, MembershipContext ctx, string type = "executive",
        string filters = "{}", string name = "Weekly")
    {
        using var scope = root.CreateScope();
        return Ok(await scope.ServiceProvider.GetRequiredService<ReportService>()
            .CreateAsync(ctx, name, type, null, filters, default));
    }

    [Fact]
    public async Task Execution_Persists_Artifact_And_History_Is_Bounded()
    {
        await TestDatabaseSetup.ResetAsync();
        var root = New();
        var mail = root.GetRequiredService<TestMailBox>();
        var (_, _, ctx) = await OwnerAsync(root, mail, "h1");
        var saved = await SavedAsync(root, ctx);

        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<ReportRunService>();
            var first = Ok(await svc.ExecuteNowAsync(ctx, saved.ReportId, default));
            Assert.Equal(saved.ReportId, first.Report.ReportId);
            Assert.NotEqual(Guid.Empty, first.RunId);
            var history = Ok(await svc.ListRunsAsync(ctx, saved.ReportId, default));
            var run = Assert.Single(history);
            Assert.Equal(ReportRunStatuses.Succeeded, run.Status);
            Assert.True(run.HasResult);
            Assert.False(run.ScheduledRun);

            // The stored artifact is retrievable and carries the executed snapshot.
            var artifact = Ok(await svc.GetRunAsync(ctx, saved.ReportId, run.RunId, default));
            Assert.Equal(ReportRunStatuses.Succeeded, artifact.Status);
            Assert.Contains(saved.Name, artifact.ResultJson);
            Assert.Contains("\"sections\"", artifact.ResultJson);
        }

        // Pre-seed stale artifacts, then execute once: cap keeps the newest 50.
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var store = sp.GetRequiredService<IReportRunStore>();
            var uow = sp.GetRequiredService<IUnitOfWork>();
            for (var i = 0; i < 55; i++)
            {
                await store.AddAsync(new ReportRun
                {
                    RunId = Guid.NewGuid(), OrgId = ctx.OrgId, ReportId = saved.ReportId,
                    TriggeredByMembershipId = ctx.MembershipId, Status = ReportRunStatuses.Succeeded,
                    ResultJson = "{}", CreatedAtUtc = DateTimeOffset.UtcNow.AddMinutes(-60 - i)
                });
            }
            await uow.SaveChangesAsync();
            Ok(await sp.GetRequiredService<ReportRunService>().ExecuteNowAsync(ctx, saved.ReportId, default));
            var history = Ok(await sp.GetRequiredService<ReportRunService>()
                .ListRunsAsync(ctx, saved.ReportId, default));
            Assert.Equal(ReportRunService.HistoryCap, history.Count);
        }
    }

    [Fact]
    public async Task Execution_Applies_Saved_Filters_And_Forces_Branch_Scope()
    {
        await TestDatabaseSetup.ResetAsync();
        var root = New();
        var mail = root.GetRequiredService<TestMailBox>();
        var (_, _, ctx) = await OwnerAsync(root, mail, "f1");
        var savedBranch = Guid.NewGuid();
        var saved = await SavedAsync(root, ctx, "production",
            $"{{\"branchId\":\"{savedBranch}\",\"from\":\"2026-01-01\",\"to\":\"2026-01-31\"}}");

        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<ReportRunService>();
            var executed = Ok(await svc.ExecuteNowAsync(ctx, saved.ReportId, default));
            Assert.Equal(savedBranch, executed.Report.Filters.BranchId);
            Assert.Equal(new DateOnly(2026, 1, 1), executed.Report.Filters.From);
            Assert.Equal(31, executed.Report.Filters.To!.Value.DayNumber
                - executed.Report.Filters.From!.Value.DayNumber + 1);

            // A branch-scoped manager executes within their own branch only.
            var memberBranch = Guid.NewGuid();
            var scoped = ctx with
            {
                BranchId = memberBranch,
                IsOwner = false,
                Permissions = ["reports.view", "reports.manage"]
            };
            var forced = Ok(await svc.ExecuteNowAsync(scoped, saved.ReportId, default));
            Assert.Equal(memberBranch, forced.Report.Filters.BranchId);
        }

        var inverted = await SavedAsync(root, ctx, "executive",
            "{\"from\":\"2026-02-01\",\"to\":\"2026-01-01\"}", "Inverted");
        using (var scope = root.CreateScope())
            FailCode(await scope.ServiceProvider.GetRequiredService<ReportRunService>()
                .ExecuteNowAsync(ctx, inverted.ReportId, default), "validation");
    }

    [Fact]
    public async Task Export_Requires_Permission_And_Matches_Executed_Data()
    {
        await TestDatabaseSetup.ResetAsync();
        var root = New();
        var mail = root.GetRequiredService<TestMailBox>();
        var (_, _, ctx) = await OwnerAsync(root, mail, "x1");
        var saved = await SavedAsync(root, ctx);

        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<ReportRunService>();
            var export = Ok(await svc.ExportCsvAsync(ctx, saved.ReportId, default));
            Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, export.Content.Take(3).ToArray());
            var text = System.Text.Encoding.UTF8.GetString(export.Content);
            Assert.Contains("section,path,value", text);
            Assert.Contains($"report,name,{saved.Name}", text);
            Assert.StartsWith("report-", export.FileName);
            Assert.EndsWith(".csv", export.FileName);

            var reader = ctx with { IsOwner = false, Permissions = ["reports.view"] };
            FailCode(await svc.ExportCsvAsync(reader, saved.ReportId, default), "forbidden");
        }
    }

    [Fact]
    public async Task Sharing_Controls_Visibility_And_Execution()
    {
        await TestDatabaseSetup.ResetAsync();
        var root = New();
        var mail = root.GetRequiredService<TestMailBox>();
        var (_, orgId, owner) = await OwnerAsync(root, mail, "s1");
        var saved = await SavedAsync(root, owner);

        var colleague = owner with
        {
            UserId = Guid.NewGuid(),
            MembershipId = Guid.NewGuid(),
            IsOwner = false,
            Permissions = ["reports.view"]
        };
        using var scope = root.CreateScope();
        var reports = scope.ServiceProvider.GetRequiredService<ReportService>();
        var runs = scope.ServiceProvider.GetRequiredService<ReportRunService>();

        Assert.Empty(Ok(await reports.ListMineAsync(colleague, default)));
        FailCode(await runs.ExecuteNowAsync(colleague, saved.ReportId, default), "forbidden");
        FailCode(await reports.SetSharedAsync(colleague, saved.ReportId, true, default), "forbidden");

        Ok(await reports.SetSharedAsync(owner, saved.ReportId, true, default));
        var visible = Ok(await reports.ListMineAsync(colleague, default));
        Assert.Single(visible);
        Assert.True(visible[0].IsShared);
        // H3: read access alone never grants execution; a manager needs
        // reports.manage, and sharing only controls visibility.
        var manager = colleague with { Permissions = ["reports.view", "reports.manage"] };
        Ok(await runs.ExecuteNowAsync(manager, saved.ReportId, default));

        // Cross-org remains blind even for a shared report. The permission gate
        // runs before the existence lookup (no tenant oracle), so a view-only
        // caller is refused with forbidden; an authorized manager still gets a
        // blind not-found without learning whether the report exists.
        var other = colleague with { OrgId = Guid.NewGuid() };
        Assert.Empty(Ok(await reports.ListMineAsync(other, default)));
        FailCode(await runs.ExecuteNowAsync(other, saved.ReportId, default), "forbidden");
        var otherManager = other with { Permissions = ["reports.view", "reports.manage"] };
        FailCode(await runs.ExecuteNowAsync(otherManager, saved.ReportId, default), "not-found");
        _ = orgId;
    }

    [Fact]
    public async Task Every_Supported_Report_Type_Executes_Through_Its_Real_Sections()
    {
        await TestDatabaseSetup.ResetAsync();
        var root = New();
        var mail = root.GetRequiredService<TestMailBox>();
        var (_, _, ctx) = await OwnerAsync(root, mail, "all1");

        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var reports = sp.GetRequiredService<ReportService>();
        var runs = sp.GetRequiredService<ReportRunService>();
        var expected = new Dictionary<string, string>
        {
            ["executive"] = "executive",
            ["production"] = "throughput",
            ["quality"] = "open-nonconformances",
            ["material"] = "stock-by-warehouse",
            ["finance"] = "summary",
            ["clinic"] = "cohorts",
            ["supplier"] = "volumes",
            ["branch"] = "comparison"
        };

        foreach (var (type, section) in expected)
        {
            var saved = Ok(await reports.CreateAsync(ctx, $"All {type}", type, null, "{}", default));
            var executed = Ok(await runs.ExecuteNowAsync(ctx, saved.ReportId, default));
            Assert.Equal(type, executed.Report.ReportType);
            Assert.Contains(executed.Report.Sections, s => s.Name == section);
            Assert.Equal(saved.ReportId, executed.Report.ReportId);
        }
    }

    [Fact]
    public async Task Schedule_Produces_Artifact_And_Notification_Idempotently()
    {
        await TestDatabaseSetup.ResetAsync();
        var root = New();
        var mail = root.GetRequiredService<TestMailBox>();
        var (_, _, ctx) = await OwnerAsync(root, mail, "sch1");
        var saved = await SavedAsync(root, ctx);

        string payload;
        DateTimeOffset dueAt;
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var svc = sp.GetRequiredService<ReportRunService>();
            var schedule = Ok(await svc.ScheduleAsync(ctx, saved.ReportId, "Daily", default));
            Assert.True(schedule.Enabled);
            Assert.True(schedule.NextRunAtUtc > DateTimeOffset.UtcNow);

            // Force the schedule due, then let the monitor path enqueue a job.
            var store = sp.GetRequiredService<IReportScheduleStore>();
            var row = await store.GetAsync(schedule.ScheduleId);
            Assert.NotNull(row);
            dueAt = DateTimeOffset.UtcNow.AddMinutes(-5);
            row!.NextRunAtUtc = dueAt;
            await store.UpdateAsync(row);
            await sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync();

            Assert.Equal(1, await svc.EnqueueDueAsync(10, default));
            var db = sp.GetRequiredService<OperationsDbContext>();
            var job = await db.JobQueueItems.IgnoreQueryFilters().AsNoTracking()
                .SingleAsync(j => j.JobType == ReportRunService.JobType && j.TenantId == ctx.OrgId);
            payload = job.PayloadJson;
            var advanced = await store.GetAsync(schedule.ScheduleId);
            Assert.True(advanced!.NextRunAtUtc > dueAt.AddMinutes(4));
        }

        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var handler = sp.GetServices<IJobHandler>()
                .Single(h => h.JobType == ReportRunService.JobType);
            Ok(await handler.ExecuteAsync(payload, ctx.OrgId, default));

            var history = Ok(await sp.GetRequiredService<ReportRunService>()
                .ListRunsAsync(ctx, saved.ReportId, default));
            var run = Assert.Single(history);
            Assert.True(run.ScheduledRun);
            Assert.Equal(ReportRunStatuses.Succeeded, run.Status);

            var inbox = Ok(await sp.GetRequiredService<NotificationService>()
                .ListAsync(ctx, "analytics", null, null, null, 1, 50));
            var note = Assert.Single(inbox.Items);
            Assert.Equal(NotificationEvents.ReportReady, note.EventType);
            Assert.Equal(saved.ReportId, note.ResourceId);

            // At-least-once redelivery must not duplicate the artifact.
            Ok(await handler.ExecuteAsync(payload, ctx.OrgId, default));
            history = Ok(await sp.GetRequiredService<ReportRunService>()
                .ListRunsAsync(ctx, saved.ReportId, default));
            Assert.Single(history);
        }
    }

    [Fact]
    public async Task Schedule_Requires_Permission_And_Deletion_Cleans_Up()
    {
        await TestDatabaseSetup.ResetAsync();
        var root = New();
        var mail = root.GetRequiredService<TestMailBox>();
        var (_, _, ctx) = await OwnerAsync(root, mail, "del1");
        var saved = await SavedAsync(root, ctx);

        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var runs = sp.GetRequiredService<ReportRunService>();
        var reports = sp.GetRequiredService<ReportService>();

        var viewer = ctx with { IsOwner = false, Permissions = ["reports.view"] };
        FailCode(await runs.ScheduleAsync(viewer, saved.ReportId, "Daily", default), "forbidden");
        FailCode(await runs.ScheduleAsync(ctx, saved.ReportId, "Hourly", default), "validation");

        var schedule = Ok(await runs.ScheduleAsync(ctx, saved.ReportId, "Weekly", default));
        Ok(await runs.ExecuteNowAsync(ctx, saved.ReportId, default));
        Ok(await reports.DeleteAsync(ctx, saved.ReportId, default));

        var scheduleStore = sp.GetRequiredService<IReportScheduleStore>();
        var runStore = sp.GetRequiredService<IReportRunStore>();
        Assert.Empty(await scheduleStore.ListForReportAsync(ctx.OrgId, saved.ReportId));
        Assert.Empty(await runStore.ListForReportAsync(ctx.OrgId, saved.ReportId, 50));
        FailCode(await runs.ListRunsAsync(ctx, saved.ReportId, default), "not-found");
        _ = schedule;
    }

    [Fact]
    public async Task Scheduled_Run_Stops_When_Member_Is_No_Longer_Active()
    {
        await TestDatabaseSetup.ResetAsync();
        var root = New();
        var mail = root.GetRequiredService<TestMailBox>();
        var (_, _, ctx) = await OwnerAsync(root, mail, "rev1");
        var saved = await SavedAsync(root, ctx);

        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<ReportRunService>();
        var outcome = await svc.RunScheduledAsync(
            ctx.OrgId, saved.ReportId, Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow.AddMinutes(-1), default);
        FailCode(outcome, "conflict");
    }

    [Fact]
    public async Task Branch_Gate_Rejects_Wrong_Branch_And_Defaults_Null_To_Own()
    {
        await TestDatabaseSetup.ResetAsync();
        var root = New();
        var mail = root.GetRequiredService<TestMailBox>();
        var (_, _, ctx) = await OwnerAsync(root, mail, "bg1");

        Guid branchA, branchB;
        using (var scope = root.CreateScope())
        {
            var orgs = scope.ServiceProvider.GetRequiredService<OrganizationService>();
            branchA = Ok(await orgs.CreateBranchAsync(ctx, "Gate A", default));
            branchB = Ok(await orgs.CreateBranchAsync(ctx, "Gate B", default));
        }

        var scoped = ctx with
        {
            BranchId = branchA,
            IsOwner = false,
            Permissions = ["tasks.read", "finance.read", "procurement.request",
                "cases.read", "crm.read", "reports.view"]
        };

        using var scope2 = root.CreateScope();
        var sp = scope2.ServiceProvider;
        var production = sp.GetRequiredService<ProductionAnalyticsService>();
        var finance = sp.GetRequiredService<FinanceAnalyticsService>();
        var supply = sp.GetRequiredService<SupplyAnalyticsService>();
        var branches = sp.GetRequiredService<BranchAnalyticsService>();
        var clinics = sp.GetRequiredService<ClinicAnalyticsService>();

        // A scoped member asking for another branch is forbidden everywhere.
        FailCode(await production.TasksByStateAsync(scoped, branchB, default), "forbidden");
        FailCode(await finance.SummaryAsync(scoped, branchB, default), "forbidden");
        FailCode(await supply.VolumesAsync(scoped, branchB, default), "forbidden");
        FailCode(await branches.CompareAsync(scoped, branchB, default), "forbidden");
        FailCode(await clinics.CohortsAsync(scoped, 30, branchB, default), "forbidden");

        // Null defaults to the member's own branch: same as passing it explicitly.
        var tasksNull = Ok(await production.TasksByStateAsync(scoped, null, default));
        var tasksOwn = Ok(await production.TasksByStateAsync(scoped, branchA, default));
        Assert.Equal(
            tasksOwn.Select(t => (t.State, t.Count)),
            tasksNull.Select(t => (t.State, t.Count)));
        var finNull = Ok(await finance.SummaryAsync(scoped, null, default));
        var finOwn = Ok(await finance.SummaryAsync(scoped, branchA, default));
        Assert.Equal(
            finOwn.ByStatus.Select(b => (b.Status, b.Count)),
            finNull.ByStatus.Select(b => (b.Status, b.Count)));
        var volNull = Ok(await supply.VolumesAsync(scoped, null, default));
        var volOwn = Ok(await supply.VolumesAsync(scoped, branchA, default));
        Assert.Equal(volOwn.Count, volNull.Count);
        var cohNull = Ok(await clinics.CohortsAsync(scoped, 30, null, default));
        var cohOwn = Ok(await clinics.CohortsAsync(scoped, 30, branchA, default));
        Assert.Equal(cohOwn.Count, cohNull.Count);
    }

    [Fact]
    public async Task Compare_Scoped_Returns_Single_Own_Row()
    {
        await TestDatabaseSetup.ResetAsync();
        var root = New();
        var mail = root.GetRequiredService<TestMailBox>();
        var (_, _, ctx) = await OwnerAsync(root, mail, "bc1");

        Guid branchA, branchB;
        using (var scope = root.CreateScope())
        {
            var orgs = scope.ServiceProvider.GetRequiredService<OrganizationService>();
            branchA = Ok(await orgs.CreateBranchAsync(ctx, "Compare A", default));
            branchB = Ok(await orgs.CreateBranchAsync(ctx, "Compare B", default));
        }

        using var scope2 = root.CreateScope();
        var branches = scope2.ServiceProvider.GetRequiredService<BranchAnalyticsService>();

        var all = Ok(await branches.CompareAsync(ctx, null, default));
        Assert.Equal(2, all.Count);

        var scoped = ctx with
        {
            BranchId = branchA, IsOwner = false, Permissions = ["cases.read", "tasks.read"]
        };
        var single = Assert.Single(Ok(await branches.CompareAsync(scoped, null, default)));
        Assert.Equal(branchA, single.BranchId);
        _ = branchB;
    }

    [Fact]
    public async Task Delete_Requires_Reports_Manage()
    {
        await TestDatabaseSetup.ResetAsync();
        var root = New();
        var mail = root.GetRequiredService<TestMailBox>();
        var (_, _, ctx) = await OwnerAsync(root, mail, "dv1");
        var saved = await SavedAsync(root, ctx);

        using var scope = root.CreateScope();
        var reports = scope.ServiceProvider.GetRequiredService<ReportService>();
        // H3: read access and the unrelated users.manage grant never authorize
        // report lifecycle mutations; only reports.manage does.
        var viewer = ctx with { IsOwner = false, Permissions = ["reports.view"] };
        FailCode(await reports.DeleteAsync(viewer, saved.ReportId, default), "forbidden");
        var manager = ctx with { IsOwner = false, Permissions = ["users.manage"] };
        FailCode(await reports.DeleteAsync(manager, saved.ReportId, default), "forbidden");
        var lifecycle = ctx with { IsOwner = false, Permissions = ["reports.view", "reports.manage"] };
        Ok(await reports.DeleteAsync(lifecycle, saved.ReportId, default));
    }

    [Fact]
    public async Task Mutations_Require_Reports_Manage_Viewers_Keep_Read()
    {
        await TestDatabaseSetup.ResetAsync();
        var root = New();
        var mail = root.GetRequiredService<TestMailBox>();
        var (_, _, ctx) = await OwnerAsync(root, mail, "vm1");
        var saved = await SavedAsync(root, ctx);

        using var scope = root.CreateScope();
        var reports = scope.ServiceProvider.GetRequiredService<ReportService>();
        var runs = scope.ServiceProvider.GetRequiredService<ReportRunService>();
        var viewer = ctx with { IsOwner = false, Permissions = ["reports.view"] };

        // Read stays available to the viewer.
        Assert.Single(Ok(await reports.ListMineAsync(viewer, default)));
        // Every H3 mutation is refused for view-only access.
        FailCode(await reports.CreateAsync(viewer, "Viewer report", "executive", null, "{}", default), "forbidden");
        FailCode(await reports.SetSharedAsync(viewer, saved.ReportId, true, default), "forbidden");
        FailCode(await reports.DeleteAsync(viewer, saved.ReportId, default), "forbidden");
        FailCode(await runs.ExecuteNowAsync(viewer, saved.ReportId, default), "forbidden");

        // The dedicated lifecycle grant authorizes them without widening reads.
        var manager = viewer with { Permissions = ["reports.view", "reports.manage"] };
        var created = Ok(await reports.CreateAsync(manager, "Manager report", "executive", null, "{}", default));
        Ok(await reports.SetSharedAsync(manager, created.ReportId, true, default));
        Ok(await runs.ExecuteNowAsync(manager, created.ReportId, default));
        Ok(await reports.DeleteAsync(manager, created.ReportId, default));
    }

    [Fact]
    public async Task Schedule_Double_Post_Keeps_Single_Row_Per_Owner()
    {
        await TestDatabaseSetup.ResetAsync();
        var root = New();
        var mail = root.GetRequiredService<TestMailBox>();
        var (_, _, ctx) = await OwnerAsync(root, mail, "dp1");
        var saved = await SavedAsync(root, ctx);

        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var runs = sp.GetRequiredService<ReportRunService>();
            var first = Ok(await runs.ScheduleAsync(ctx, saved.ReportId, "Daily", default));
            var second = Ok(await runs.ScheduleAsync(ctx, saved.ReportId, "Weekly", default));

            // Second POST is an upsert, not a duplicate: same row, new cadence.
            Assert.Equal(first.ScheduleId, second.ScheduleId);
            Assert.Equal("Weekly", second.Frequency);

            var visible = Ok(await runs.ListSchedulesAsync(ctx, saved.ReportId, default));
            Assert.Single(visible);
            Assert.Equal(first.ScheduleId, visible[0].ScheduleId);
            var stored = await sp.GetRequiredService<IReportScheduleStore>()
                .ListForReportAsync(ctx.OrgId, saved.ReportId);
            Assert.Single(stored);
            Assert.Equal("Weekly", stored[0].Frequency);
        }
    }

    [Fact]
    public async Task Schedule_Cycle_Is_Idempotent_Across_Enqueue_And_Redelivery()
    {
        await TestDatabaseSetup.ResetAsync();
        var root = New();
        var mail = root.GetRequiredService<TestMailBox>();
        var (_, _, ctx) = await OwnerAsync(root, mail, "cy1");
        var saved = await SavedAsync(root, ctx);

        string payload;
        DateTimeOffset dueAt;
        Guid scheduleId;
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var svc = sp.GetRequiredService<ReportRunService>();
            var schedule = Ok(await svc.ScheduleAsync(ctx, saved.ReportId, "Daily", default));
            scheduleId = schedule.ScheduleId;

            var store = sp.GetRequiredService<IReportScheduleStore>();
            var row = await store.GetAsync(schedule.ScheduleId);
            Assert.NotNull(row);
            dueAt = DateTimeOffset.UtcNow.AddMinutes(-5);
            row!.NextRunAtUtc = dueAt;
            await store.UpdateAsync(row);
            await sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync();

            // First sweep enqueues exactly one job and advances the cycle, so a
            // second sweep for the same cycle enqueues nothing.
            Assert.Equal(1, await svc.EnqueueDueAsync(10, default));
            Assert.Equal(0, await svc.EnqueueDueAsync(10, default));

            var db = sp.GetRequiredService<OperationsDbContext>();
            var jobs = await db.JobQueueItems.IgnoreQueryFilters().AsNoTracking()
                .Where(j => j.JobType == ReportRunService.JobType && j.TenantId == ctx.OrgId)
                .ToListAsync();
            payload = Assert.Single(jobs).PayloadJson;
        }

        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var handler = sp.GetServices<IJobHandler>()
                .Single(h => h.JobType == ReportRunService.JobType);
            Ok(await handler.ExecuteAsync(payload, ctx.OrgId, default));

            var runs = sp.GetRequiredService<ReportRunService>();
            var history = Ok(await runs.ListRunsAsync(ctx, saved.ReportId, default));
            Assert.Single(history);

            // At-least-once redelivery and a repeated service call for the same
            // due instant are both no-ops: still exactly one artifact.
            Ok(await handler.ExecuteAsync(payload, ctx.OrgId, default));
            Ok(await runs.RunScheduledAsync(ctx.OrgId, saved.ReportId, scheduleId, ctx.MembershipId, dueAt, default));
            history = Ok(await runs.ListRunsAsync(ctx, saved.ReportId, default));
            Assert.Single(history);
        }
    }

    [Fact]
    public async Task Deleted_Schedule_In_Flight_Run_Is_Swallowed()
    {
        await TestDatabaseSetup.ResetAsync();
        var root = New();
        var mail = root.GetRequiredService<TestMailBox>();
        var (_, _, ctx) = await OwnerAsync(root, mail, "if1");
        var saved = await SavedAsync(root, ctx);
        var dueAt = DateTimeOffset.UtcNow.AddMinutes(-5);

        string payload;
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var runs = sp.GetRequiredService<ReportRunService>();
            var schedule = Ok(await runs.ScheduleAsync(ctx, saved.ReportId, "Daily", default));

            // Force the schedule due, let the monitor path enqueue the job,
            // then remove the schedule before the worker picks it up.
            var store = sp.GetRequiredService<IReportScheduleStore>();
            var row = await store.GetAsync(schedule.ScheduleId);
            Assert.NotNull(row);
            row!.NextRunAtUtc = dueAt;
            await store.UpdateAsync(row);
            await sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
            Assert.Equal(1, await runs.EnqueueDueAsync(10, default));

            var db = sp.GetRequiredService<OperationsDbContext>();
            var job = await db.JobQueueItems.IgnoreQueryFilters().AsNoTracking()
                .SingleAsync(j => j.JobType == ReportRunService.JobType && j.TenantId == ctx.OrgId);
            payload = job.PayloadJson;

            Ok(await runs.RemoveScheduleAsync(ctx, schedule.ScheduleId, default));
            Assert.Empty(await store.ListForReportAsync(ctx.OrgId, saved.ReportId));
        }

        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var handler = sp.GetServices<IJobHandler>()
                .Single(h => h.JobType == ReportRunService.JobType);
            // A job enqueued before removal is swallowed: success, no run, no
            // notification. Removal cancels future cycles; it does not fail
            // in-flight work.
            Ok(await handler.ExecuteAsync(payload, ctx.OrgId, default));

            var history = Ok(await sp.GetRequiredService<ReportRunService>()
                .ListRunsAsync(ctx, saved.ReportId, default));
            Assert.Empty(history);
            var inbox = Ok(await sp.GetRequiredService<NotificationService>()
                .ListAsync(ctx, "analytics", null, null, null, 1, 50));
            Assert.Empty(inbox.Items);
        }
    }
}
