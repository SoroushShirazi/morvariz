// MP25: forecasting acceptance over isolated real SQL. Synthetic records only;
// timestamps are seeded to create known historical and active populations.

using DentalLab.Application.Forecasting;
using DentalLab.Application.AI;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Equipment;
using DentalLab.Domain.Forecasting;
using DentalLab.Infrastructure.Persistence;
using DentalLab.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class ProductionForecastingTests : IClassFixture<TestDatabase>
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

    private sealed record SeedIds(Guid WorkcellId, Guid EquipmentId, Guid InProgressTaskId,
        Guid OpenTaskId, Guid BlockedTaskId);

    private static async Task<SeedIds> SeedAsync(Guid orgId, MembershipContext ctx)
    {
        var tenant = new AsyncLocalTenantScope();
        using var _ = tenant.BeginScope(orgId);
        await using var db = TestServices.NewDbContext(tenant);
        var now = DateTimeOffset.UtcNow;
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var cases = new List<Case>();
        for (var i = 0; i < 42; i++)
        {
            var day = now.AddDays(-i - 1);
            cases.Add(new Case
            {
                CaseId = Guid.NewGuid(), OrgId = orgId,
                CaseNumber = $"C-2026-{i + 1:0000}",
                ClinicId = Guid.NewGuid(), PatientRef = $"P-{i:000}", Priority = CasePriority.Normal,
                Status = CaseStatus.Completed, WorkflowVersion = 1, NumberingSystem = "FDI",
                CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = day,
                SubmittedAtUtc = day, DecidedAtUtc = day.AddHours(20),
                RowVersion = []
            });
        }
        // Explicit missing-timestamp examples for coverage accounting.
        cases.Add(new Case
        {
            CaseId = Guid.NewGuid(), OrgId = orgId, CaseNumber = "C-2026-9001",
            ClinicId = Guid.NewGuid(), PatientRef = "P-9001", Priority = CasePriority.Normal,
            Status = CaseStatus.Submitted, WorkflowVersion = 1, NumberingSystem = "FDI",
            CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now.AddDays(-2),
            SubmittedAtUtc = null, RowVersion = []
        });
        db.Cases.AddRange(cases);

        var equipment = new DentalLab.Domain.Equipment.Equipment
        {
            EquipmentId = Guid.NewGuid(), OrgId = orgId, Name = "Milling Unit F",
            Model = "Test", Serial = "SN-F-1", Status = EquipmentStatus.Active,
            CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now.AddDays(-90),
            RowVersion = []
        };
        var workcell = new Workcell
        {
            WorkcellId = Guid.NewGuid(), OrgId = orgId, Name = "Milling Cell F",
            Category = "Milling", IsActive = true, CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = now.AddDays(-90), RowVersion = []
        };
        db.Equipment.Add(equipment);
        db.Workcells.Add(workcell);
        db.WorkcellEquipmentLinks.Add(new WorkcellEquipmentLink
        {
            WorkcellEquipmentLinkId = Guid.NewGuid(), OrgId = orgId,
            WorkcellId = workcell.WorkcellId, EquipmentId = equipment.EquipmentId,
            CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now.AddDays(-90)
        });

        var tasks = new List<ProductionTask>();
        for (var i = 0; i < 30; i++)
        {
            var completed = now.AddDays(-i - 1);
            tasks.Add(new ProductionTask
            {
                TaskId = Guid.NewGuid(), OrgId = orgId, CaseId = cases[i].CaseId,
                Kind = ProductionTaskKind.Standard, Title = $"Completed task {i}",
                Status = ProductionTaskStatus.Completed, Priority = ProductionTaskPriority.Normal,
                CreatedByMembershipId = ctx.MembershipId,
                CreatedAtUtc = completed.AddHours(-20), StartedAtUtc = completed.AddHours(-10),
                CompletedAtUtc = completed,
                DueDate = i % 2 == 0
                    ? DateOnly.FromDateTime(completed.UtcDateTime).AddDays(1)
                    : DateOnly.FromDateTime(completed.UtcDateTime).AddDays(-1),
                RowVersion = []
            });
        }
        var inProgress = new ProductionTask
        {
            TaskId = Guid.NewGuid(), OrgId = orgId, CaseId = cases[30].CaseId,
            Kind = ProductionTaskKind.Standard, Title = "Active in progress",
            Status = ProductionTaskStatus.InProgress, Priority = ProductionTaskPriority.Normal,
            CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now.AddHours(-12),
            StartedAtUtc = now.AddHours(-2), DueDate = today.AddDays(1), RowVersion = []
        };
        var open = new ProductionTask
        {
            TaskId = Guid.NewGuid(), OrgId = orgId, CaseId = cases[31].CaseId,
            Kind = ProductionTaskKind.Standard, Title = "Active open",
            Status = ProductionTaskStatus.Open, Priority = ProductionTaskPriority.High,
            CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now.AddHours(-5),
            DueDate = today.AddDays(2), RowVersion = []
        };
        var blocked = new ProductionTask
        {
            TaskId = Guid.NewGuid(), OrgId = orgId, CaseId = cases[32].CaseId,
            Kind = ProductionTaskKind.Standard, Title = "Blocked on material",
            Status = ProductionTaskStatus.Blocked, Priority = ProductionTaskPriority.Normal,
            StatusNote = "Material hold", CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = now.AddHours(-30), DueDate = today, RowVersion = []
        };
        tasks.Add(inProgress);
        tasks.Add(open);
        tasks.Add(blocked);
        db.ProductionTasks.AddRange(tasks);

        var operations = new List<ProductionOperation>();
        for (var i = 0; i < 56; i++)
        {
            var day = now.AddDays(-i - 1);
            for (var j = 0; j < 2; j++)
            {
                operations.Add(new ProductionOperation
                {
                    OperationId = Guid.NewGuid(), OrgId = orgId, TaskId = tasks[i % 30].TaskId,
                    Type = j == 0 ? "Mill" : "Sinter", Status = ProductionOperationStatus.Done,
                    EquipmentId = equipment.EquipmentId, OperatorMembershipId = ctx.MembershipId,
                    CreatedAtUtc = day.AddHours(-2), StartedAtUtc = day.AddHours(-2),
                    CompletedAtUtc = day, RowVersion = []
                });
            }
        }
        operations.Add(new ProductionOperation
        {
            OperationId = Guid.NewGuid(), OrgId = orgId, TaskId = inProgress.TaskId,
            Type = "Polish", Status = ProductionOperationStatus.InProgress,
            EquipmentId = equipment.EquipmentId, OperatorMembershipId = ctx.MembershipId,
            CreatedAtUtc = now.AddHours(-2), StartedAtUtc = now.AddHours(-2), RowVersion = []
        });
        operations.Add(new ProductionOperation
        {
            OperationId = Guid.NewGuid(), OrgId = orgId, TaskId = open.TaskId,
            Type = "Mill", Status = ProductionOperationStatus.Pending,
            EquipmentId = equipment.EquipmentId, CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = now.AddHours(-4), RowVersion = []
        });
        db.ProductionOperations.AddRange(operations);
        await db.SaveChangesAsync();
        return new SeedIds(workcell.WorkcellId, equipment.EquipmentId,
            inProgress.TaskId, open.TaskId, blocked.TaskId);
    }

    [Fact]
    public async Task Readiness_And_Aggregate_Forecast_Use_Real_Prior_History()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var user = await SignupAsync(root, mail, "fcowner", "fcowner@lab.test");
        var org = await CreateOrgAsync(root, user, "Forecast Lab");
        var ctx = await CtxAsync(root, user, org);
        await SeedAsync(org, ctx);

        using var scope = root.CreateScope();
        var readiness = await scope.ServiceProvider.GetRequiredService<ForecastReadinessService>().GetAsync(ctx);
        Assert.True(readiness.IsSuccess, readiness.Error?.ToString());
        var ops = readiness.Value.Single(r => r.TargetKey == ForecastTargets.CompletedOperations);
        Assert.Equal(ForecastReadinessStates.ReadyWithLimitations, ops.State);
        Assert.True(ops.SampleSize >= 100);
        var submitted = readiness.Value.Single(r => r.TargetKey == ForecastTargets.SubmittedCases);
        Assert.Equal(ForecastReadinessStates.ReadyWithLimitations, submitted.State);
        Assert.True(submitted.MissingTimestamps >= 1);
        var capacity = readiness.Value.Single(r => r.TargetKey == "capacity");
        Assert.Equal(ForecastReadinessStates.NotSupported, capacity.State);

        var forecast = await scope.ServiceProvider.GetRequiredService<VolumeForecastService>()
            .GenerateAsync(ctx, ForecastTargets.CompletedOperations, 7);
        Assert.True(forecast.IsSuccess, forecast.Error?.ToString());
        var f = forecast.Value;
        Assert.NotEqual(Guid.Empty, f.RunId);
        Assert.Equal(7, f.Forecast.Count);
        Assert.Equal(21, f.History.Count);
        Assert.Equal(ForecastReadinessStates.ReadyWithLimitations, f.Readiness);
        Assert.NotNull(f.Metrics);
        Assert.True(f.Metrics!.TestDays >= ForecastMath.MinBacktestDays);
        Assert.All(f.Forecast, p =>
        {
            Assert.True(p.Point >= 0);
            Assert.True(p.Lower <= p.Point);
            Assert.True(p.Upper >= p.Point);
            Assert.True(p.PeriodDate >= DateOnly.FromDateTime(f.AsOfUtc.UtcDateTime));
        });

        var history = await scope.ServiceProvider.GetRequiredService<ForecastHistoryService>()
            .ListRunsAsync(ctx, ForecastTargets.CompletedOperations, 10);
        Assert.True(history.IsSuccess);
        Assert.Contains(history.Value, r => r.RunId == f.RunId);
    }

    [Fact]
    public async Task Insufficient_History_Is_Not_A_Zero_Forecast()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var user = await SignupAsync(root, mail, "fcempty", "fcempty@lab.test");
        var org = await CreateOrgAsync(root, user, "Forecast Empty Lab");
        var ctx = await CtxAsync(root, user, org);
        using var scope = root.CreateScope();
        var readiness = await scope.ServiceProvider.GetRequiredService<ForecastReadinessService>().GetAsync(ctx);
        Assert.True(readiness.IsSuccess);
        var ops = readiness.Value.Single(r => r.TargetKey == ForecastTargets.CompletedOperations);
        Assert.Equal(ForecastReadinessStates.NotInstrumented, ops.State);

        var forecast = await scope.ServiceProvider.GetRequiredService<VolumeForecastService>()
            .GenerateAsync(ctx, ForecastTargets.CompletedOperations, 7);
        Assert.True(forecast.IsSuccess);
        Assert.Empty(forecast.Value.Forecast);
        Assert.Equal(Guid.Empty, forecast.Value.RunId);
        Assert.Equal(ForecastReadinessStates.NotInstrumented, forecast.Value.Readiness);
    }

    [Fact]
    public async Task Individual_Estimate_Uses_Comparable_History_And_Blocked_Is_Unavailable()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var user = await SignupAsync(root, mail, "fcindividual", "fcindividual@lab.test");
        var org = await CreateOrgAsync(root, user, "Forecast Individual Lab");
        var ctx = await CtxAsync(root, user, org);
        var ids = await SeedAsync(org, ctx);

        using var scope = root.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<IndividualForecastService>();
        var estimate = await service.GenerateAsync(ctx, ids.InProgressTaskId);
        Assert.True(estimate.IsSuccess, estimate.Error?.ToString());
        var e = estimate.Value;
        Assert.Equal(ForecastReadinessStates.ReadyWithLimitations, e.Readiness);
        Assert.NotNull(e.RemainingPointHours);
        Assert.True(e.RemainingPointHours >= 0);
        Assert.True(e.RemainingLowerHours <= e.RemainingPointHours);
        Assert.True(e.RemainingUpperHours >= e.RemainingPointHours);
        Assert.True(e.SampleSize >= 10);
        Assert.NotNull(e.RunId);

        var history = await service.HistoryAsync(ctx, ids.InProgressTaskId);
        Assert.True(history.IsSuccess);
        Assert.Single(history.Value);

        var blocked = await service.GenerateAsync(ctx, ids.BlockedTaskId);
        Assert.True(blocked.IsSuccess);
        Assert.Equal(ForecastReadinessStates.ModelUnavailable, blocked.Value.Readiness);
        Assert.Null(blocked.Value.RemainingPointHours);
        Assert.Contains("forecastBlockedResolutionNotModeled", blocked.Value.Limitations);

        var candidates = await service.CandidatesAsync(ctx);
        Assert.True(candidates.IsSuccess);
        Assert.Contains(candidates.Value, c => c.TaskId == ids.OpenTaskId);
    }

    [Fact]
    public async Task Scenario_Is_Hypothetical_And_Does_Not_Mutate_Production()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var user = await SignupAsync(root, mail, "fcscenario", "fcscenario@lab.test");
        var org = await CreateOrgAsync(root, user, "Forecast Scenario Lab");
        var ctx = await CtxAsync(root, user, org);
        await SeedAsync(org, ctx);

        var tenant = new AsyncLocalTenantScope();
        int before;
        int beforeCompleted;
        await using (var readDb = TestServices.NewDbContext(tenant))
        {
            using var _ = tenant.BeginScope(org);
            before = await readDb.ProductionTasks.CountAsync();
            beforeCompleted = await readDb.ProductionTasks.CountAsync(t =>
                t.Status == ProductionTaskStatus.Completed);
        }

        using var scope = root.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<ScenarioForecastService>();
        var result = await service.RunAsync(ctx, new ScenarioInputs(5, 1.25, 14, 10));
        Assert.True(result.IsSuccess, result.Error?.ToString());
        Assert.Equal(14, result.Value.Points.Count);
        Assert.Equal(ForecastReadinessStates.ReadyWithLimitations, result.Value.Readiness);
        Assert.Contains("forecastScenarioHypothetical", result.Value.Limitations);

        var saved = await service.SaveAsync(ctx, "More volume", new ScenarioInputs(5, 1.25, 14, 10));
        Assert.True(saved.IsSuccess, saved.Error?.ToString());
        var list = await service.ListAsync(ctx);
        Assert.True(list.IsSuccess);
        Assert.Contains(list.Value, s => s.Name == "More volume");

        var invalid = await service.RunAsync(ctx, new ScenarioInputs(-1, 3, 99, 0));
        Assert.True(invalid.IsFailure);

        await using (var afterDb = TestServices.NewDbContext(tenant))
        {
            using var _ = tenant.BeginScope(org);
            Assert.Equal(before, await afterDb.ProductionTasks.CountAsync());
            Assert.Equal(beforeCompleted, await afterDb.ProductionTasks.CountAsync(t =>
                t.Status == ProductionTaskStatus.Completed));
        }
    }

    [Fact]
    public async Task Delay_Risk_Requires_A_Recorded_Due_Date()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var user = await SignupAsync(root, mail, "fcdelay", "fcdelay@lab.test");
        var org = await CreateOrgAsync(root, user, "Forecast Delay Lab");
        var ctx = await CtxAsync(root, user, org);
        await SeedAsync(org, ctx);

        using var scope = root.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<DelayRiskForecastService>()
            .GetAsync(ctx);
        Assert.True(result.IsSuccess, result.Error?.ToString());
        var s = result.Value;
        Assert.True(s.TasksWithDueDate >= 3);
        Assert.True(s.Evaluated >= 1);
        Assert.True(s.ComparableCompletedSamples >= 10);
        Assert.NotNull(s.HistoricalMissRate);
        Assert.All(s.Rows, r => Assert.True(r.DueDate > DateOnly.MinValue));
        Assert.Contains(s.Rows, r => r.Status == "Blocked" && r.RemainingPointHours == null);
        Assert.Contains(s.Limitations, l => l == "forecastNoCalibratedProbability");
    }

    [Fact]
    public async Task Summary_Is_Read_Only_And_Monitoring_Reconciles_Completed_Outcome()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var user = await SignupAsync(root, mail, "fcsummary", "fcsummary@lab.test");
        var org = await CreateOrgAsync(root, user, "Forecast Summary Lab");
        var ctx = await CtxAsync(root, user, org);
        var ids = await SeedAsync(org, ctx);

        using var scope = root.CreateScope();
        var summary = await scope.ServiceProvider.GetRequiredService<ForecastSummaryService>()
            .GetAsync(ctx);
        Assert.True(summary.IsSuccess, summary.Error?.ToString());
        Assert.Equal(ForecastReadinessStates.ReadyWithLimitations, summary.Value.Readiness);
        Assert.NotNull(summary.Value.Total);
        Assert.True(summary.Value.Lower <= summary.Value.Total);
        Assert.True(summary.Value.Upper >= summary.Value.Total);
        Assert.True(summary.Value.DueTasks >= 3);
        Assert.True(summary.Value.DelayVisible);
        Assert.Null(summary.Value.GeneratedAtUtc);

        var aggregateRuns = await scope.ServiceProvider
            .GetRequiredService<ForecastHistoryService>()
            .ListRunsAsync(ctx, ForecastTargets.CompletedOperations, 5);
        Assert.True(aggregateRuns.IsSuccess);
        Assert.Empty(aggregateRuns.Value);

        var individual = await scope.ServiceProvider.GetRequiredService<IndividualForecastService>()
            .GenerateAsync(ctx, ids.InProgressTaskId);
        Assert.True(individual.IsSuccess, individual.Error?.ToString());
        var asOf = individual.Value.AsOfUtc;

        var tenant = new AsyncLocalTenantScope();
        using (var _ = tenant.BeginScope(org))
        await using (var db = TestServices.NewDbContext(tenant))
        {
            var task = await db.ProductionTasks.FirstAsync(t => t.TaskId == ids.InProgressTaskId);
            task.Status = ProductionTaskStatus.Completed;
            task.CompletedAtUtc = asOf.AddHours(3);
            await db.SaveChangesAsync();
        }

        var monitoring = await scope.ServiceProvider.GetRequiredService<ForecastMonitoringService>()
            .GetAsync(ctx);
        Assert.True(monitoring.IsSuccess, monitoring.Error?.ToString());
        Assert.Equal("ACTIVE_OBSERVATION", monitoring.Value.State);
        Assert.True(monitoring.Value.ReconciledPredictions >= 1);
        Assert.NotNull(monitoring.Value.IndividualMaeHours);
        Assert.Equal(5, monitoring.Value.Signals.Count);
        Assert.Contains(monitoring.Value.Signals, s => s.Key == "completed_operations");
        Assert.Contains(monitoring.Value.Signals, s => s.Key == "rework_share");
        Assert.Contains("forecastNoCalibration", monitoring.Value.Limitations);
        Assert.Contains("forecastNoDriftThreshold", monitoring.Value.Limitations);
    }

    [Fact]
    public async Task Workcell_Forecast_Uses_Equipment_Links_And_Reports_Capacity_Unavailable()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var user = await SignupAsync(root, mail, "fcworkcell", "fcworkcell@lab.test");
        var org = await CreateOrgAsync(root, user, "Forecast Workcell Lab");
        var ctx = await CtxAsync(root, user, org);
        var ids = await SeedAsync(org, ctx);

        using var scope = root.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<WorkcellForecastService>()
            .GetAsync(ctx);
        Assert.True(result.IsSuccess, result.Error?.ToString());
        var row = Assert.Single(result.Value, w => w.WorkcellId == ids.WorkcellId);
        Assert.Equal(2, row.ActiveOperations);
        Assert.True(row.CompletedLast28Days >= 40);
        Assert.False(row.CapacityAvailable);
        Assert.Equal("forecastCapacityNotConfigured", row.CapacityReason);
        Assert.Equal(7, row.Forecast.Count);
        Assert.Contains("forecastWorkcellEquipmentLinksOnly", row.Limitations);
    }

    [Fact]
    public async Task Copilot_Forecast_Intent_Returns_Structured_Baseline_And_Limitations()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var user = await SignupAsync(root, mail, "fccopilot", "fccopilot@lab.test");
        var org = await CreateOrgAsync(root, user, "Forecast Copilot Lab");
        var ctx = await CtxAsync(root, user, org);
        await SeedAsync(org, ctx);

        using var scope = root.CreateScope();
        var copilot = scope.ServiceProvider.GetRequiredService<CopilotService>();
        var reply = await copilot.AskAsync(ctx, new CopilotAskRequest(
            "Forecast production volume for next week", "en", null, null));
        Assert.True(reply.IsSuccess, reply.Error?.ToString());
        Assert.Equal(CopilotIntent.Forecasting, reply.Value.Intent);
        Assert.Contains(reply.Value.Facts, f => f.Key == "forecastTotal");
        Assert.Contains(reply.Value.Sources, s => s.Route == $"/org/{org}/forecasting");
        Assert.Contains(reply.Value.Limitations,
            l => l.Contains("deterministic historical baselines", StringComparison.OrdinalIgnoreCase));
        Assert.Contains("completed operations", reply.Value.Answer, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Forecast_Records_Are_Tenant_Isolated()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userA = await SignupAsync(root, mail, "fctenanta", "fctenanta@lab.test");
        var orgA = await CreateOrgAsync(root, userA, "Forecast Tenant A");
        var ctxA = await CtxAsync(root, userA, orgA);
        await SeedAsync(orgA, ctxA);
        var userB = await SignupAsync(root, mail, "fctenantb", "fctenantb@lab.test");
        var orgB = await CreateOrgAsync(root, userB, "Forecast Tenant B");
        var ctxB = await CtxAsync(root, userB, orgB);

        using var scope = root.CreateScope();
        var generated = await scope.ServiceProvider.GetRequiredService<VolumeForecastService>()
            .GenerateAsync(ctxA, ForecastTargets.CompletedOperations, 7);
        Assert.True(generated.IsSuccess);
        var runId = generated.Value.RunId;
        var history = scope.ServiceProvider.GetRequiredService<ForecastHistoryService>();
        var runForB = await history.GetRunAsync(ctxB, runId);
        Assert.True(runForB.IsFailure);
        Assert.Equal("not-found", runForB.Error!.Code);
        var listB = await history.ListRunsAsync(ctxB, null, 10);
        Assert.True(listB.IsSuccess);
        Assert.Empty(listB.Value);

        var tenant = new AsyncLocalTenantScope();
        using var _ = tenant.BeginScope(orgB);
        await using var db = TestServices.NewDbContext(tenant);
        Assert.Equal(0, await db.ForecastRuns.CountAsync());
        Assert.Equal(0, await db.ForecastPoints.CountAsync());
    }

    [Fact]
    public async Task Suspended_Organization_Cannot_Persist_Forecast_Snapshots()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var user = await SignupAsync(root, mail, "fcsuspended", "fcsuspended@lab.test");
        var org = await CreateOrgAsync(root, user, "Forecast Suspended Lab");
        var ctx = await CtxAsync(root, user, org);
        var ids = await SeedAsync(org, ctx);
        using (var scope = root.CreateScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<IOrganizationStore>();
            var organization = await store.GetAsync(org);
            Assert.NotNull(organization);
            organization!.Status = DentalLab.Domain.Organization.OrgStatus.Suspended;
            await store.UpdateAsync(organization);
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
        }
        using (var scope = root.CreateScope())
        {
            var individual = await scope.ServiceProvider.GetRequiredService<IndividualForecastService>()
                .GenerateAsync(ctx, ids.InProgressTaskId);
            Assert.True(individual.IsFailure);
            Assert.Equal("forbidden", individual.Error!.Code);
            var scenario = await scope.ServiceProvider.GetRequiredService<ScenarioForecastService>()
                .SaveAsync(ctx, "Suspended", new ScenarioInputs(1, 1, 7, 0));
            Assert.True(scenario.IsFailure);
            Assert.Equal("forbidden", scenario.Error!.Code);
        }
    }
}
