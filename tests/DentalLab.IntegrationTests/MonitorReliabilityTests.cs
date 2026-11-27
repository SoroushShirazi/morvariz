// INITIATIVE 4 + SRE workstream: background monitor reliability.
// Proves, against the real Test DB where timing/claims matter and in-memory
// where logic is pure:
//   1. Concurrent ticks never overlap (MonitorTickGate: exactly one runs).
//   2. Report single-flight (M133): two concurrent EnqueueDueAsync passes
//      enqueue exactly one job for the same (schedule, due instant).
//   3. A failing item does not stop the rest of the batch.
//   4. Shutdown cancels promptly; monitors never hold the host up.
//   5. Missed schedules collapse to a single catch-up fire (skip, not backlog).
//   6. Monitors run with no ambient tenant (fan-out posture); the single-tenant
//      report handler opens an explicit scope instead.
// Isolated Test DB (DentalLab_TestConnection); no product code touched.

using DentalLab.Application.Analytics;
using DentalLab.Application.Analytics.Ports;
using DentalLab.Application.Automation;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Notifications;
using DentalLab.Application.Persistence;
using DentalLab.Application.Saas;
using DentalLab.Application.Saas.Ports;
using DentalLab.Application.Tenancy;
using DentalLab.Domain.Common;
using DentalLab.Infrastructure.Analytics;
using DentalLab.Infrastructure.Automation;
using DentalLab.Infrastructure.Health;
using DentalLab.Infrastructure.Persistence;
using DentalLab.Infrastructure.Processing;
using DentalLab.Infrastructure.Saas;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class MonitorReliabilityTests : IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";

    private static ServiceProvider New(TestOptions? options = null) =>
        TestServices.Build(options ?? new TestOptions());

    private static T Ok<T>(Result<T> r)
    {
        Assert.True(r.IsSuccess, r.Error?.ToString() ?? r.Error?.Code);
        return r.Value!;
    }

    private static void Ok(Result r) => Assert.True(r.IsSuccess, r.Error?.ToString() ?? r.Error?.Code);

    private static async Task<MembershipContext> ProvisionOwnerAsync(
        ServiceProvider root, TestMailBox mail, string suffix)
    {
        using var scope = root.CreateScope();
        var auth = scope.ServiceProvider.GetRequiredService<AuthService>();
        var created = await auth.RegisterAsync("mon" + suffix, $"mon{suffix}@lab.test", Pw);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        await auth.RequestEmailConfirmationAsync($"mon{suffix}@lab.test",
            (id, token) => mail.SendEmailConfirmAsync($"mon{suffix}@lab.test", id, token));
        Assert.True((await auth.ConfirmEmailAsync(
            created.Value, mail.GetToken("confirm", $"mon{suffix}@lab.test"))).IsSuccess);
        var orgId = Ok(await scope.ServiceProvider.GetRequiredService<OrganizationService>()
            .CreateAsync(created.Value, "Monitor Lab " + suffix, "UTC"));
        var ms = scope.ServiceProvider.GetRequiredService<IMembershipStore>();
        var m = await ms.FindActiveAsync(created.Value, orgId);
        Assert.NotNull(m);
        return new MembershipContext(m!.UserId, m.MembershipId, m.OrgId, m.BranchId,
            await ms.IsOwnerAsync(m.MembershipId), await ms.GetPermissionsAsync(m.MembershipId), m.TokenVersion);
    }

    private static IConfiguration MonitorConfig(params (string Key, string Value)[] values)
    {
        var dict = new Dictionary<string, string?>();
        foreach (var (k, v) in values) dict[k] = v;
        return new ConfigurationBuilder().AddInMemoryCollection(dict).Build();
    }

    // ---- 1. single-flight: concurrent ticks run once ------------------------

    [Fact]
    public async Task Concurrent_CaseTracking_Ticks_Run_Once()
    {
        await TestDatabaseSetup.ResetAsync();
        MonitorHeartbeat.ResetForTests();
        var root = New();
        try
        {
            var monitor = new CaseTrackingMonitor(
                root.GetRequiredService<IServiceScopeFactory>(),
                MonitorConfig(("Tracking:MonitorEnabled", "true"), ("Tracking:MonitorIntervalSeconds", "30")),
                root.GetRequiredService<ILogger<CaseTrackingMonitor>>());

            var results = await Task.WhenAll(monitor.RunTickAsync(CancellationToken.None),
                monitor.RunTickAsync(CancellationToken.None));

            // Exactly one tick did the work; the loser skipped without overlapping.
            Assert.Equal(1, results.Count(r => r is not null));
            Assert.Equal(1, results.Count(r => r is null));
            Assert.True(MonitorHeartbeat.TryGet(CaseTrackingMonitor.MonitorName, out var status));
            Assert.NotNull(status!.LastSuccessUtc);
        }
        finally { root.Dispose(); }
    }

    [Fact]
    public async Task Concurrent_SaasBilling_Ticks_Run_Once()
    {
        await TestDatabaseSetup.ResetAsync();
        MonitorHeartbeat.ResetForTests();
        var root = New();
        try
        {
            var monitor = new SaasBillingMonitor(
                root.GetRequiredService<IServiceScopeFactory>(),
                MonitorConfig(("Saas:Billing:MonitorEnabled", "true"), ("Saas:Billing:MonitorIntervalSeconds", "30")),
                root.GetRequiredService<ILogger<SaasBillingMonitor>>());

            var results = await Task.WhenAll(monitor.RunTickAsync(CancellationToken.None),
                monitor.RunTickAsync(CancellationToken.None));

            Assert.Equal(1, results.Count(r => r is not null));
            Assert.Equal(1, results.Count(r => r is null));
        }
        finally { root.Dispose(); }
    }

    [Fact]
    public async Task Concurrent_Automation_Ticks_Run_Once()
    {
        await TestDatabaseSetup.ResetAsync();
        MonitorHeartbeat.ResetForTests();
        var root = New();
        try
        {
            var monitor = new AutomationSchedulerService(
                root.GetRequiredService<IServiceScopeFactory>(),
                root.GetRequiredService<ILogger<AutomationSchedulerService>>());

            var results = await Task.WhenAll(monitor.RunTickAsync(CancellationToken.None),
                monitor.RunTickAsync(CancellationToken.None));

            Assert.Equal(1, results.Count(r => r is not null));
            Assert.Equal(1, results.Count(r => r is null));
        }
        finally { root.Dispose(); }
    }

    [Fact]
    public async Task TickGate_Allows_Exactly_One_Concurrent_Entrant()
    {
        const string gate = "test.gate.once";
        Assert.True(MonitorTickGate.TryEnter(gate, out var holder));
        using (holder)
        {
            // While the tick holds the lease, every concurrent contender skips.
            var contenders = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() =>
            {
                var entered = MonitorTickGate.TryEnter(gate, out var lease);
                lease.Dispose();
                return entered;
            })));
            Assert.All(contenders, entered => Assert.False(entered));
        }

        // The gate releases: the next tick may enter.
        Assert.True(MonitorTickGate.TryEnter(gate, out var again));
        again.Dispose();
    }

    // ---- 2. report single-flight across concurrent passes (M133) -------------

    [Fact]
    public async Task Concurrent_Report_Enqueue_Passes_Produce_One_Job()
    {
        await TestDatabaseSetup.ResetAsync();
        var root = New();
        try
        {
            var mail = root.GetRequiredService<TestMailBox>();
            var ctx = await ProvisionOwnerAsync(root, mail, "rpt1");
            Guid scheduleId;
            using (var scope = root.CreateScope())
            {
                var sp = scope.ServiceProvider;
                var saved = Ok(await sp.GetRequiredService<ReportService>()
                    .CreateAsync(ctx, "Weekly", "executive", null, "{}", default));
                var schedule = Ok(await sp.GetRequiredService<ReportRunService>()
                    .ScheduleAsync(ctx, saved.ReportId, "Daily", default));
                var store = sp.GetRequiredService<IReportScheduleStore>();
                var row = await store.GetAsync(schedule.ScheduleId);
                Assert.NotNull(row);
                row!.NextRunAtUtc = DateTimeOffset.UtcNow.AddMinutes(-5);
                await store.UpdateAsync(row);
                await sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
                scheduleId = schedule.ScheduleId;
            }

            // Two monitor passes racing the same due row (two hosts firing one
            // schedule): exactly one job is enqueued for the cycle. Each host
            // gets its own scope/DbContext, exactly like production.
            async Task<int> PassAsync(ServiceProvider root)
            {
                using var host = root.CreateScope();
                return await host.ServiceProvider.GetRequiredService<ReportRunService>()
                    .EnqueueDueAsync(10, default);
            }
            var duel = await Task.WhenAll(PassAsync(root), PassAsync(root));
            var first = duel[0];
            var second = duel[1];
            Assert.Equal(1, first + second);

            using var verify = root.CreateScope();
            var db = verify.ServiceProvider.GetRequiredService<OperationsDbContext>();
            Assert.Equal(1, await db.JobQueueItems.IgnoreQueryFilters().AsNoTracking()
                .CountAsync(j => j.JobType == ReportRunService.JobType && j.TenantId == ctx.OrgId));
            var store2 = verify.ServiceProvider.GetRequiredService<IReportScheduleStore>();
            var advanced = await store2.GetAsync(scheduleId);
            Assert.True(advanced!.NextRunAtUtc > DateTimeOffset.UtcNow);
        }
        finally { root.Dispose(); }
    }

    // ---- 3. a failing item does not stop the batch --------------------------

    [Fact]
    public async Task Failing_Item_Does_Not_Stop_Remaining_Items()
    {
        var logger = NullLogger.Instance;
        var processed = new List<string>();
        var items = new[] { "ok-1", "boom", "ok-2" };

        var (succeeded, failed) = await MonitorBatch.ForEachIsolatedAsync(
            "test.isolation",
            items,
            (item, _) =>
            {
                if (item == "boom") throw new InvalidOperationException("poison by design");
                processed.Add(item);
                return Task.CompletedTask;
            },
            item => item,
            logger,
            CancellationToken.None);

        Assert.Equal(2, succeeded);
        Assert.Equal(1, failed);
        Assert.Equal(new[] { "ok-1", "ok-2" }, processed);
    }

    [Fact]
    public async Task Batch_Isolation_Still_Honours_Cancellation()
    {
        var logger = NullLogger.Instance;
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var touched = 0;

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            MonitorBatch.ForEachIsolatedAsync(
                "test.cancel",
                new[] { "a", "b" },
                (_, _) => { touched++; return Task.CompletedTask; },
                item => item,
                logger,
                cts.Token));
        Assert.Equal(0, touched);
    }

    // ---- 4. shutdown cancels promptly ---------------------------------------

    [Fact]
    public async Task CaseTracking_Monitor_Shuts_Down_Promptly()
    {
        await TestDatabaseSetup.ResetAsync();
        var root = New();
        try
        {
            var monitor = new CaseTrackingMonitor(
                root.GetRequiredService<IServiceScopeFactory>(),
                MonitorConfig(("Tracking:MonitorEnabled", "true"), ("Tracking:MonitorIntervalSeconds", "30")),
                root.GetRequiredService<ILogger<CaseTrackingMonitor>>());

            using var cts = new CancellationTokenSource();
            await monitor.StartAsync(cts.Token);
            var stop = monitor.StopAsync(CancellationToken.None);
            var completed = await Task.WhenAny(stop, Task.Delay(TimeSpan.FromSeconds(10)));
            Assert.Same(stop, completed);
            await stop;
        }
        finally { root.Dispose(); }
    }

    [Fact]
    public async Task Disabled_Monitor_Starts_And_Stops_Without_Touching_Data()
    {
        await TestDatabaseSetup.ResetAsync();
        MonitorHeartbeat.ResetForTests();
        var root = New();
        try
        {
            var monitor = new ReportScheduleMonitor(
                root.GetRequiredService<IServiceScopeFactory>(),
                MonitorConfig(("Analytics:SchedulerEnabled", "false")),
                root.GetRequiredService<ILogger<ReportScheduleMonitor>>());

            using var cts = new CancellationTokenSource();
            await monitor.StartAsync(cts.Token);
            await monitor.StopAsync(CancellationToken.None);

            Assert.False(MonitorHeartbeat.TryGet(
                ReportScheduleMonitor.MonitorName, out _));
        }
        finally { root.Dispose(); }
    }

    // ---- 5. missed schedules: single catch-up, no backlog --------------------

    [Fact]
    public async Task SaasBilling_Missed_Period_Fires_Once_Then_Skips()
    {
        await TestDatabaseSetup.ResetAsync();
        var root = New();
        try
        {
            var mail = root.GetRequiredService<TestMailBox>();
            var ctx = await ProvisionOwnerAsync(root, mail, "bill1");
            using (var scope = root.CreateScope())
            {
                var sp = scope.ServiceProvider;
                Ok(await sp.GetRequiredService<SaasTenantService>()
                    .EnsureProvisionedAsync(ctx, null, default));
                var platform = sp.GetRequiredService<SaasPlatformService>();
                Ok(await platform.PublishPriceAsync(ctx, new PublishPlanPriceRequest(
                    "starter", "Monthly", "USD", 120m, 0, 3, 10, 5, null, null), default));
                var billing = sp.GetRequiredService<SaasBillingService>();
                var checkout = Ok(await billing.StartCheckoutAsync(ctx, "starter", "Monthly", "USD", default));
                Ok(await billing.CompleteSandboxAsync(ctx, checkout.CheckoutId, true, default));

                // Nothing due on a fresh period.
                Assert.Equal(0, await billing.ProcessDueAsync(200, default));

                // Force the period end into the past: a missed interval.
                var store = sp.GetRequiredService<ISaasSubscriptionStore>();
                var row = (await store.ListByOrgAsync(ctx.OrgId, default))
                    .OrderByDescending(s => s.Revision).First();
                row.CurrentPeriodEndUtc = DateTimeOffset.UtcNow.AddMinutes(-5);
                await store.UpdateAsync(row);
                await sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync();

                // Exactly one catch-up renewal, then silence: no backlog burst,
                // no duplicate renewal for the same period.
                Assert.Equal(1, await billing.ProcessDueAsync(200, default));
                Assert.Equal(0, await billing.ProcessDueAsync(200, default));
            }
        }
        finally { root.Dispose(); }
    }

    [Fact]
    public async Task Report_Missed_Schedule_Skips_Backlog_And_Converges()
    {
        await TestDatabaseSetup.ResetAsync();
        var root = New();
        try
        {
            var mail = root.GetRequiredService<TestMailBox>();
            var ctx = await ProvisionOwnerAsync(root, mail, "rpt2");
            using (var scope = root.CreateScope())
            {
                var sp = scope.ServiceProvider;
                var saved = Ok(await sp.GetRequiredService<ReportService>()
                    .CreateAsync(ctx, "Weekly", "executive", null, "{}", default));
                var svc = sp.GetRequiredService<ReportRunService>();
                var schedule = Ok(await svc.ScheduleAsync(ctx, saved.ReportId, "Daily", default));
                var store = sp.GetRequiredService<IReportScheduleStore>();
                var row = await store.GetAsync(schedule.ScheduleId);
                Assert.NotNull(row);
                // Missed by a full day: the monitor must fire once for the
                // cycle and jump forward, never replay 24h of occurrences.
                row!.NextRunAtUtc = DateTimeOffset.UtcNow.AddDays(-1);
                await store.UpdateAsync(row);
                await sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync();

                Assert.Equal(1, await svc.EnqueueDueAsync(10, default));
                var advanced = await store.GetAsync(schedule.ScheduleId);
                Assert.True(advanced!.NextRunAtUtc > DateTimeOffset.UtcNow);
                Assert.Equal(0, await svc.EnqueueDueAsync(10, default));
            }
        }
        finally { root.Dispose(); }
    }

    [Fact]
    public void ScheduleMath_Advances_Forward_Only_After_Downtime()
    {
        var now = DateTimeOffset.UtcNow;
        var missed = now.AddDays(-2).AddHours(-3);
        // Automation catch-up policy is gradual: each advance moves exactly one
        // occurrence forward from the last due instant (a missed fire replays on
        // the next poll, one per poll — never a multi-fire burst in one tick).
        var next = AutomationScheduleMath.Next(missed, "Daily", "09:00", "UTC", null);
        Assert.True(next > missed);
        var following = AutomationScheduleMath.Next(next.AddMinutes(1), "Daily", "09:00", "UTC", null);
        Assert.True(following > next);
    }

    // ---- 6. tenant posture ----------------------------------------------------

    [Fact]
    public async Task Monitors_Run_With_No_Ambient_Tenant()
    {
        await TestDatabaseSetup.ResetAsync();
        var root = New();
        try
        {
            using (var scope = root.CreateScope())
            {
                Assert.Null(scope.ServiceProvider.GetRequiredService<ITenantScope>().CurrentTenantId);
            }

            // Ticks across all four monitors must not set (or require) one.
            var automation = new AutomationSchedulerService(
                root.GetRequiredService<IServiceScopeFactory>(),
                root.GetRequiredService<ILogger<AutomationSchedulerService>>());
            Assert.Equal(0, await automation.RunTickAsync(CancellationToken.None));

            var reports = new ReportScheduleMonitor(
                root.GetRequiredService<IServiceScopeFactory>(),
                MonitorConfig(("Analytics:SchedulerEnabled", "true")),
                root.GetRequiredService<ILogger<ReportScheduleMonitor>>());
            Assert.Equal(0, await reports.RunTickAsync(CancellationToken.None));

            var tracking = new CaseTrackingMonitor(
                root.GetRequiredService<IServiceScopeFactory>(),
                MonitorConfig(("Tracking:MonitorEnabled", "true")),
                root.GetRequiredService<ILogger<CaseTrackingMonitor>>());
            var evaluated = await tracking.RunTickAsync(CancellationToken.None);
            Assert.NotNull(evaluated);

            var billing = new SaasBillingMonitor(
                root.GetRequiredService<IServiceScopeFactory>(),
                MonitorConfig(("Saas:Billing:MonitorEnabled", "true")),
                root.GetRequiredService<ILogger<SaasBillingMonitor>>());
            Assert.NotNull(await billing.RunTickAsync(CancellationToken.None));

            using (var scope = root.CreateScope())
            {
                // Still scope-free after every tick: no tenant leaked across.
                Assert.Null(scope.ServiceProvider.GetRequiredService<ITenantScope>().CurrentTenantId);
            }
        }
        finally { root.Dispose(); }
    }

    // ---- 7. observability: heartbeat + health ---------------------------------

    [Fact]
    public void HealthCheck_Is_Healthy_After_Success_And_Degraded_When_Stale()
    {
        MonitorHeartbeat.ResetForTests();
        const string monitor = "test.health.stale";
        var check = new MonitorHealthCheck();

        MonitorHeartbeat.RecordSuccess(monitor, TimeSpan.FromMilliseconds(12));
        var healthy = check.CheckHealthAsync(
            new HealthCheckContext(), CancellationToken.None).GetAwaiter().GetResult();
        Assert.Equal(HealthStatus.Healthy, healthy.Status);

        MonitorHeartbeat.ResetForTests();
        MonitorHeartbeat.RecordSuccess(
            monitor, TimeSpan.FromMilliseconds(12), DateTimeOffset.UtcNow.AddHours(-1));
        var stale = check.CheckHealthAsync(
            new HealthCheckContext(), CancellationToken.None).GetAwaiter().GetResult();
        Assert.Equal(HealthStatus.Degraded, stale.Status);
        Assert.NotEqual(HealthStatus.Unhealthy, stale.Status);
    }

    [Fact]
    public void HealthCheck_Degrades_On_Repeated_Failures_Never_Unhealthy()
    {
        MonitorHeartbeat.ResetForTests();
        const string monitor = "test.health.fail";
        var check = new MonitorHealthCheck();

        MonitorHeartbeat.RecordFailure(monitor);
        MonitorHeartbeat.RecordFailure(monitor);
        var early = check.CheckHealthAsync(
            new HealthCheckContext(), CancellationToken.None).GetAwaiter().GetResult();
        Assert.Equal(HealthStatus.Healthy, early.Status);

        MonitorHeartbeat.RecordFailure(monitor);
        var degraded = check.CheckHealthAsync(
            new HealthCheckContext(), CancellationToken.None).GetAwaiter().GetResult();
        Assert.Equal(HealthStatus.Degraded, degraded.Status);
        Assert.NotEqual(HealthStatus.Unhealthy, degraded.Status);

        MonitorHeartbeat.RecordSuccess(monitor, TimeSpan.FromMilliseconds(5));
        var recovered = check.CheckHealthAsync(
            new HealthCheckContext(), CancellationToken.None).GetAwaiter().GetResult();
        Assert.Equal(HealthStatus.Healthy, recovered.Status);
    }
}
