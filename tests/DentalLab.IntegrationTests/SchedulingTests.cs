// Phase 30: real scheduling lifecycle over synthetic isolated data.

using DentalLab.Application.Audit;
using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Scheduling;
using DentalLab.Application.Quality;
using DentalLab.Domain.Equipment;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class SchedulingTests : IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private static readonly int[] EveryDay = [0, 1, 2, 3, 4, 5, 6];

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
        await auth.RequestEmailConfirmationAsync(email, (id, token) => mail.SendEmailConfirmAsync(email, id, token));
        Assert.True((await auth.ConfirmEmailAsync(created.Value, mail.GetToken("confirm", email))).IsSuccess);
        return created.Value;
    }

    private static async Task<Guid> CreateOrgAsync(ServiceProvider root, Guid userId, string name)
    {
        using var scope = root.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<OrganizationService>().CreateAsync(userId, name, "UTC");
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

    private static async Task<Guid> SeedWorkcellAsync(ServiceProvider root, Guid orgId, string name, Guid? branchId = null)
    {
        using var scope = root.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
        var cell = new Workcell
        {
            WorkcellId = Guid.NewGuid(), OrgId = orgId, BranchId = branchId, Name = name,
            IsActive = true, CreatedByMembershipId = Guid.Empty, CreatedAtUtc = DateTimeOffset.UtcNow
        };
        await db.Workcells.AddAsync(cell);
        await db.SaveChangesAsync();
        return cell.WorkcellId;
    }

    private static async Task<Guid> CreateAcceptedCaseAsync(ServiceProvider root, MembershipContext ctx, string suffix, Guid? branchId = null)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var clinic = await sp.GetRequiredService<CrmService>()
            .CreateClinicAsync(ctx, $"Sched Clinic {suffix}", null, null, null, null, null, true, null);
        var item = await sp.GetRequiredService<CatalogService>()
            .CreateItemAsync(ctx, $"SCH-{suffix}", "Crown", "Crown", "unit", 10m, "USD", null);
        var cases = sp.GetRequiredService<CaseService>();
        var created = await cases.CreateAsync(ctx, clinic.Value, null, $"SCH-{suffix}", "Normal",
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(4)), null,
            [new CaseLineInput(item.Value, "11", "A2", null, 1, null)], branchId);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        Assert.True((await cases.SubmitAsync(ctx, created.Value.CaseId)).IsSuccess);
        Assert.True((await cases.AcceptAsync(ctx, created.Value.CaseId)).IsSuccess);
        return created.Value.CaseId;
    }

    private static async Task<Guid> CreateTaskAsync(
        ServiceProvider root, MembershipContext ctx, Guid caseId, string title, DateOnly? due)
    {
        using var scope = root.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<ProductionService>()
            .CreateTaskAsync(ctx, caseId, new TaskInput(title, null, null, due, null, "Normal"));
        Assert.True(result.IsSuccess, result.Error?.ToString());
        return result.Value.TaskId;
    }

    private static SchedulingPlanInput Plan(string name) =>
        new(name, null, 120, 480, 1020, 10, EveryDay);

    [Fact]
    public async Task Plan_Respects_Finite_Capacity_And_Manual_Locks()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var user = await SignupAsync(root, mail, "scha", "scha@lab.test");
        var org = await CreateOrgAsync(root, user, "Scheduling A");
        var ctx = await CtxAsync(root, user, org);
        await SeedWorkcellAsync(root, org, "Cell One");
        var caseId = await CreateAcceptedCaseAsync(root, ctx, "a1");
        await CreateTaskAsync(root, ctx, caseId, "Milling A", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2)));
        await CreateTaskAsync(root, ctx, caseId, "Milling B", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3)));

        using var scope = root.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<SchedulingService>();
        var created = await service.CreateAsync(ctx, Plan("Week plan"));
        Assert.True(created.IsSuccess, created.Error?.ToString());
        var planId = created.Value.PlanId;

        var optimized = await service.OptimizeAsync(ctx, planId);
        Assert.True(optimized.IsSuccess, optimized.Error?.ToString());
        var view = optimized.Value;
        Assert.Equal(2, view.Version!.ScheduledCount);
        Assert.Equal("Feasible", view.Version.SolverStatus);
        Assert.Equal(2, view.Allocations.Count);
        Assert.All(view.Allocations, a => Assert.Equal("Cell One", a.WorkcellName));
        var ordered = view.Allocations.OrderBy(a => a.StartUtc).ToList();
        Assert.True(DateTimeOffset.Parse(ordered[0].EndUtc) <= DateTimeOffset.Parse(ordered[1].StartUtc));
        // Allocated working minutes are the solver's planning duration. Wall-clock
        // elapsed time can exceed this when 120 working minutes cross a closed
        // window (the engine schedules within 08:00-17:00), so assert the planned
        // duration rather than a time-of-day-dependent wall-clock delta.
        Assert.Equal(120, ordered[0].Minutes);
        Assert.True(DateTimeOffset.Parse(ordered[0].EndUtc) > DateTimeOffset.Parse(ordered[0].StartUtc));

        var move = await service.MoveAsync(ctx, planId, ordered[1].AllocationId,
            new SchedulingMoveRequest(Guid.Parse(ordered[1].WorkcellId), ordered[0].StartUtc, true, "Operator request", null));
        Assert.True(move.IsFailure); // would overlap the first allocation

        var locked = await service.LockAsync(ctx, planId, ordered[0].AllocationId, true);
        Assert.True(locked.IsSuccess);
        var pinnedStart = ordered[0].StartUtc;
        var reoptimized = await service.OptimizeAsync(ctx, planId);
        Assert.True(reoptimized.IsSuccess, reoptimized.Error?.ToString());
        var pinned = reoptimized.Value.Allocations.Single(a => a.TaskId == ordered[0].TaskId);
        Assert.Equal(pinnedStart, pinned.StartUtc);
        Assert.True(pinned.Locked);
    }

    [Fact]
    public async Task Quality_Hold_Makes_Work_Unschedulable_And_Blocks_Publication()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var user = await SignupAsync(root, mail, "schb", "schb@lab.test");
        var org = await CreateOrgAsync(root, user, "Scheduling B");
        var ctx = await CtxAsync(root, user, org);
        await SeedWorkcellAsync(root, org, "Cell H");
        var caseId = await CreateAcceptedCaseAsync(root, ctx, "b1");
        var taskId = await CreateTaskAsync(root, ctx, caseId, "Held task", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2)));

        using var scope = root.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<SchedulingService>();
        var holds = scope.ServiceProvider.GetRequiredService<QualityHoldService>();
        var created = await service.CreateAsync(ctx, Plan("Held plan"));
        var planId = created.Value.PlanId;
        Assert.True((await service.OptimizeAsync(ctx, planId)).IsSuccess);

        // A quality hold added after optimization fails the shared
        // Submit/Publish gate closed with an itemized conflict, and is visible
        // as an unscheduled hard constraint on the next run.
        Assert.True((await holds.CreateAsync(ctx, "Task", taskId, "Synthetic hold for scheduling")).IsSuccess);
        var blockedSubmit = await service.SubmitAsync(ctx, planId);
        Assert.True(blockedSubmit.IsFailure, blockedSubmit.Error?.ToString());
        Assert.Equal("conflict", blockedSubmit.Error!.Code);
        Assert.True((await service.DecideAsync(ctx, planId, new SchedulingDecisionInput("Approve", "ok"))).IsFailure);
        Assert.True((await service.PublishAsync(ctx, planId)).IsFailure);

        var second = await service.CreateAsync(ctx, Plan("Held plan 2"));
        Assert.True(second.IsSuccess);
        var reoptimized = await service.OptimizeAsync(ctx, second.Value.PlanId);
        Assert.True(reoptimized.IsSuccess);
        Assert.Equal(0, reoptimized.Value.Version!.ScheduledCount);
        Assert.Contains(reoptimized.Value.Unscheduled, u => u.TaskId == taskId && u.Code == "quality-hold");
        Assert.Equal("Infeasible", reoptimized.Value.Version.SolverStatus);
    }

    [Fact]
    public async Task Variance_And_Scenario_Are_Real_And_Isolated()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var user = await SignupAsync(root, mail, "sche", "sche@lab.test");
        var org = await CreateOrgAsync(root, user, "Scheduling Variance");
        var ctx = await CtxAsync(root, user, org);
        var cellA = await SeedWorkcellAsync(root, org, "Variance Cell A");
        await SeedWorkcellAsync(root, org, "Variance Cell B");
        var caseId = await CreateAcceptedCaseAsync(root, ctx, "v1");
        var taskA = await CreateTaskAsync(root, ctx, caseId, "Variance task A", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2)));
        await CreateTaskAsync(root, ctx, caseId, "Variance task B", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3)));

        using var scope = root.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<SchedulingService>();
        var production = scope.ServiceProvider.GetRequiredService<ProductionService>();
        var created = await service.CreateAsync(ctx, Plan("Variance plan"));
        Assert.True(created.IsSuccess);
        var planId = created.Value.PlanId;
        Assert.True((await service.OptimizeAsync(ctx, planId)).IsSuccess);
        Assert.True((await service.SubmitAsync(ctx, planId)).IsSuccess);
        Assert.True((await service.DecideAsync(ctx, planId, new SchedulingDecisionInput("Approve", "ok"))).IsSuccess);
        Assert.True((await service.PublishAsync(ctx, planId)).IsSuccess);

        // Actual execution is recorded by the authoritative production service,
        // never by the schedule.
        Assert.True((await production.ReassignTaskAsync(ctx, taskA, ctx.MembershipId)).IsSuccess);
        Assert.True((await production.StartTaskAsync(ctx, taskA)).IsSuccess);
        Assert.True((await production.CompleteTaskAsync(ctx, taskA, "done in evidence")).IsSuccess);

        var variance = await service.VarianceAsync(ctx, planId);
        Assert.True(variance.IsSuccess);
        var row = variance.Value.Single(v => v.TaskId == taskA);
        Assert.Equal("actual-recorded", row.State);
        Assert.NotNull(row.ActualStartUtc);
        Assert.NotNull(row.StartDeviationMinutes);

        var before = await service.GetAsync(ctx, planId);
        var scenario = await service.ScenarioAsync(ctx, planId,
            new SchedulingScenarioRequest("Cell A down", [cellA], 60));
        Assert.True(scenario.IsSuccess, scenario.Error?.ToString());
        Assert.True(scenario.Value.ScheduledCount + scenario.Value.UnscheduledCount >= 1);
        var after = await service.GetAsync(ctx, planId);
        Assert.Equal(before.Value.Allocations.Count, after.Value.Allocations.Count);
        Assert.Equal("Published", after.Value.Version!.Status);
    }

    [Fact]
    public async Task Plans_Are_Tenant_And_Branch_Isolated()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userA = await SignupAsync(root, mail, "schc", "schc@lab.test");
        var userB = await SignupAsync(root, mail, "schd", "schd@lab.test");
        var orgA = await CreateOrgAsync(root, userA, "Scheduling Tenant A");
        var orgB = await CreateOrgAsync(root, userB, "Scheduling Tenant B");
        var ctxA = await CtxAsync(root, userA, orgA);
        var ctxB = await CtxAsync(root, userB, orgB);
        await SeedWorkcellAsync(root, orgA, "Cell T");

        using var scopeA = root.CreateScope();
        var serviceA = scopeA.ServiceProvider.GetRequiredService<SchedulingService>();
        var created = await serviceA.CreateAsync(ctxA, Plan("Private plan"));
        Assert.True(created.IsSuccess);

        using var scopeB = root.CreateScope();
        var serviceB = scopeB.ServiceProvider.GetRequiredService<SchedulingService>();
        Assert.True((await serviceB.GetAsync(ctxB, created.Value.PlanId)).IsFailure);
        Assert.Empty((await serviceB.ListAsync(ctxB)).Value!);

        Guid branchX;
        using (var scope = root.CreateScope())
        {
            var result = await scope.ServiceProvider.GetRequiredService<OrganizationService>()
                .CreateBranchAsync(ctxA, "Schedule Branch X");
            branchX = result.Value;
        }
        var branchCtx = ctxA with { BranchId = branchX };
        var other = await serviceA.CreateAsync(branchCtx, Plan("Branch plan"));
        Assert.True(other.IsSuccess);
        var wrongBranch = await serviceA.GetAsync(ctxA with { BranchId = Guid.NewGuid() }, other.Value.PlanId);
        Assert.True(wrongBranch.IsFailure);
    }

    [Fact]
    public void Branch_Columns_And_Indexes_Are_Configured()
    {
        // No database reset: this inspects the EF model only. BranchId lives
        // on the plan (M106); versions/allocations carry none by design — the
        // owning plan gates branch reads, and the snapshot scopes cases and
        // workcells. A covering (OrgId, BranchId) index is recommended as a
        // follow-up migration (M134) once the tree is quiet; it is
        // intentionally not added here to avoid a model/snapshot skew that
        // would fail closed in MigrateAsync for every suite.
        using var db = TestServices.NewDbContext(new DentalLab.Infrastructure.Tenancy.AsyncLocalTenantScope());
        var plan = db.Model.FindEntityType(typeof(DentalLab.Domain.Scheduling.SchedulePlan));
        Assert.NotNull(plan);
        Assert.NotNull(plan!.FindProperty("BranchId"));
        Assert.Contains(plan.GetIndexes(),
            i => i.GetDatabaseName() == "IX_SchedulePlan_Org_Updated");
        Assert.Contains(plan.GetIndexes(),
            i => i.GetDatabaseName() == "IX_SchedulePlan_Org_Status");
        Assert.Null(db.Model.FindEntityType(typeof(DentalLab.Domain.Scheduling.ScheduleVersion))!
            .FindProperty("BranchId"));
        Assert.Null(db.Model.FindEntityType(typeof(DentalLab.Domain.Scheduling.ScheduleAllocation))!
            .FindProperty("BranchId"));
    }

    [Fact]
    public async Task Branch_Scope_Hides_Foreign_Plans_From_List()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var user = await SignupAsync(root, mail, "schf", "schf@lab.test");
        var org = await CreateOrgAsync(root, user, "Scheduling Branch List");
        var ctx = await CtxAsync(root, user, org);
        await SeedWorkcellAsync(root, org, "Cell L");
        Guid branchX;
        using (var scope = root.CreateScope())
        {
            var result = await scope.ServiceProvider.GetRequiredService<OrganizationService>()
                .CreateBranchAsync(ctx, "Schedule Branch LX");
            Assert.True(result.IsSuccess, result.Error?.ToString());
            branchX = result.Value;
        }
        using var listScope = root.CreateScope();
        var service = listScope.ServiceProvider.GetRequiredService<SchedulingService>();
        Assert.True((await service.CreateAsync(ctx, Plan("Org-wide plan"))).IsSuccess);
        var branchCtx = ctx with { BranchId = branchX };
        Assert.True((await service.CreateAsync(branchCtx, Plan("Branch plan"))).IsSuccess);

        var scoped = await service.ListAsync(branchCtx);
        Assert.True(scoped.IsSuccess);
        Assert.Single(scoped.Value!);
        Assert.Equal(branchX, scoped.Value![0].BranchId);

        var wide = await service.ListAsync(ctx);
        Assert.True(wide.IsSuccess);
        Assert.Equal(2, wide.Value!.Count);
    }

    [Fact]
    public async Task Wrong_Branch_Operations_Return_NotFound()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var user = await SignupAsync(root, mail, "schg", "schg@lab.test");
        var org = await CreateOrgAsync(root, user, "Scheduling Wrong Branch");
        var ctx = await CtxAsync(root, user, org);
        await SeedWorkcellAsync(root, org, "Cell W");
        Guid branchX;
        using (var scope = root.CreateScope())
        {
            var result = await scope.ServiceProvider.GetRequiredService<OrganizationService>()
                .CreateBranchAsync(ctx, "Schedule Branch WX");
            Assert.True(result.IsSuccess, result.Error?.ToString());
            branchX = result.Value;
        }
        // The planned work itself belongs to the branch; the strict branch
        // snapshot (same rule as cases/tasks: scoped members never see
        // org-wide rows) only picks it up then.
        var caseId = await CreateAcceptedCaseAsync(root, ctx, "w1", branchX);
        await CreateTaskAsync(root, ctx, caseId, "Wrong-branch task", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2)));
        using var opScope = root.CreateScope();
        var service = opScope.ServiceProvider.GetRequiredService<SchedulingService>();
        var branchCtx = ctx with { BranchId = branchX };
        var created = await service.CreateAsync(branchCtx, Plan("Wrong-branch plan"));
        Assert.True(created.IsSuccess, created.Error?.ToString());
        var planId = created.Value.PlanId;
        Assert.True((await service.OptimizeAsync(branchCtx, planId)).IsSuccess);
        var view = (await service.GetAsync(branchCtx, planId)).Value!;
        var allocationId = view.Allocations[0].AllocationId;
        var wrong = ctx with { BranchId = Guid.NewGuid() };

        Assert.Equal("not-found", (await service.GetAsync(wrong, planId)).Error.Code);
        Assert.Equal("not-found", (await service.OptimizeAsync(wrong, planId)).Error.Code);
        var move = await service.MoveAsync(wrong, planId, allocationId,
            new SchedulingMoveRequest(Guid.Parse(view.Allocations[0].WorkcellId),
                DateTimeOffset.UtcNow.AddDays(1).ToString("O"), false, "probe", null));
        Assert.Equal("not-found", move.Error.Code);
        Assert.Equal("not-found", (await service.LockAsync(wrong, planId, allocationId, true)).Error.Code);
        Assert.Equal("not-found", (await service.SubmitAsync(wrong, planId)).Error.Code);
        Assert.Equal("not-found", (await service.DecideAsync(wrong, planId,
            new SchedulingDecisionInput("Approve", "ok"))).Error.Code);
        Assert.Equal("not-found", (await service.PublishAsync(wrong, planId)).Error.Code);
        Assert.Equal("not-found", (await service.ScenarioAsync(wrong, planId,
            new SchedulingScenarioRequest("probe", [], 60))).Error.Code);
        Assert.Equal("not-found", (await service.VarianceAsync(wrong, planId)).Error.Code);
    }

    [Fact]
    public async Task Cross_Plan_Overlap_On_Move_Is_Conflict()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var user = await SignupAsync(root, mail, "schh", "schh@lab.test");
        var org = await CreateOrgAsync(root, user, "Scheduling Cross Plan");
        var ctx = await CtxAsync(root, user, org);
        await SeedWorkcellAsync(root, org, "Cell X");
        var caseId = await CreateAcceptedCaseAsync(root, ctx, "x1");
        await CreateTaskAsync(root, ctx, caseId, "Cross-plan task", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2)));

        using var scope = root.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<SchedulingService>();
        var planA = (await service.CreateAsync(ctx, Plan("Plan A"))).Value!;
        Assert.True((await service.OptimizeAsync(ctx, planA.PlanId)).IsSuccess);
        Assert.True((await service.SubmitAsync(ctx, planA.PlanId)).IsSuccess);
        Assert.True((await service.DecideAsync(ctx, planA.PlanId,
            new SchedulingDecisionInput("Approve", "ok"))).IsSuccess);
        Assert.True((await service.PublishAsync(ctx, planA.PlanId)).IsSuccess);
        var publishedAlloc = (await service.GetAsync(ctx, planA.PlanId)).Value!.Allocations[0];

        var planB = (await service.CreateAsync(ctx, Plan("Plan B"))).Value!;
        Assert.True((await service.OptimizeAsync(ctx, planB.PlanId)).IsSuccess);
        var draftAlloc = (await service.GetAsync(ctx, planB.PlanId)).Value!.Allocations[0];

        // Landing inside the published plan's interval double-books the cell.
        var clashStart = DateTimeOffset.Parse(publishedAlloc.StartUtc).AddMinutes(30).ToString("O");
        var clash = await service.MoveAsync(ctx, planB.PlanId, draftAlloc.AllocationId,
            new SchedulingMoveRequest(Guid.Parse(draftAlloc.WorkcellId), clashStart, false, "cross-plan probe", null));
        Assert.True(clash.IsFailure);
        Assert.Equal("conflict", clash.Error.Code);

        // An adjacent slot (exactly at the published end) is free.
        var free = await service.MoveAsync(ctx, planB.PlanId, draftAlloc.AllocationId,
            new SchedulingMoveRequest(Guid.Parse(draftAlloc.WorkcellId), publishedAlloc.EndUtc, false, "cross-plan probe", null));
        Assert.True(free.IsSuccess, free.Error?.ToString());
    }

    [Fact]
    public async Task Move_Rejects_Stale_RowVersion_With_Conflict()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var user = await SignupAsync(root, mail, "schi", "schi@lab.test");
        var org = await CreateOrgAsync(root, user, "Scheduling RowVersion");
        var ctx = await CtxAsync(root, user, org);
        await SeedWorkcellAsync(root, org, "Cell R");
        var caseId = await CreateAcceptedCaseAsync(root, ctx, "r1");
        await CreateTaskAsync(root, ctx, caseId, "RowVersion task", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2)));

        using var scope = root.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<SchedulingService>();
        var planId = (await service.CreateAsync(ctx, Plan("RowVersion plan"))).Value!.PlanId;
        Assert.True((await service.OptimizeAsync(ctx, planId)).IsSuccess);
        var view = (await service.GetAsync(ctx, planId)).Value!;
        var alloc = view.Allocations[0];
        var versionId = view.Version!.VersionId;

        string currentToken;
        using (var dbScope = root.CreateScope())
        {
            var db = dbScope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var row = await db.ScheduleAllocations.IgnoreQueryFilters()
                .FirstAsync(a => a.OrgId == org && a.VersionId == versionId && a.AllocationId == alloc.AllocationId);
            currentToken = Convert.ToBase64String(row.RowVersion);
        }

        var freeStart = DateTimeOffset.Parse(alloc.EndUtc).ToString("O");
        var stale = await service.MoveAsync(ctx, planId, alloc.AllocationId,
            new SchedulingMoveRequest(Guid.Parse(alloc.WorkcellId), freeStart, false, "stale probe",
                Convert.ToBase64String(new byte[8])));
        Assert.True(stale.IsFailure);
        Assert.Equal("conflict", stale.Error.Code);

        var malformed = await service.MoveAsync(ctx, planId, alloc.AllocationId,
            new SchedulingMoveRequest(Guid.Parse(alloc.WorkcellId), freeStart, false, "malformed probe", "not-base64!"));
        Assert.True(malformed.IsFailure);
        Assert.Equal("conflict", malformed.Error.Code);

        var fresh = await service.MoveAsync(ctx, planId, alloc.AllocationId,
            new SchedulingMoveRequest(Guid.Parse(alloc.WorkcellId), freeStart, false, "fresh probe", currentToken));
        Assert.True(fresh.IsSuccess, fresh.Error?.ToString());
    }

    [Fact]
    public async Task Publish_After_Hold_Is_Conflict()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var user = await SignupAsync(root, mail, "schj", "schj@lab.test");
        var org = await CreateOrgAsync(root, user, "Scheduling Publish Hold");
        var ctx = await CtxAsync(root, user, org);
        await SeedWorkcellAsync(root, org, "Cell P");
        var caseId = await CreateAcceptedCaseAsync(root, ctx, "p1");
        var taskId = await CreateTaskAsync(root, ctx, caseId, "Publish-hold task", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2)));

        using var scope = root.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<SchedulingService>();
        var holds = scope.ServiceProvider.GetRequiredService<QualityHoldService>();
        var planId = (await service.CreateAsync(ctx, Plan("Publish-hold plan"))).Value!.PlanId;
        Assert.True((await service.OptimizeAsync(ctx, planId)).IsSuccess);
        Assert.True((await service.SubmitAsync(ctx, planId)).IsSuccess);
        Assert.True((await service.DecideAsync(ctx, planId,
            new SchedulingDecisionInput("Approve", "ok"))).IsSuccess);

        // The hold lands after approval: publication must fail closed.
        Assert.True((await holds.CreateAsync(ctx, "Task", taskId, "Late hold blocks publish")).IsSuccess);
        var published = await service.PublishAsync(ctx, planId);
        Assert.True(published.IsFailure);
        Assert.Equal("conflict", published.Error.Code);
    }

    [Fact]
    public async Task Move_To_Past_Is_Rejected()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var user = await SignupAsync(root, mail, "schk", "schk@lab.test");
        var org = await CreateOrgAsync(root, user, "Scheduling Past Move");
        var ctx = await CtxAsync(root, user, org);
        await SeedWorkcellAsync(root, org, "Cell M");
        var caseId = await CreateAcceptedCaseAsync(root, ctx, "m1");
        await CreateTaskAsync(root, ctx, caseId, "Past-move task", DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2)));

        using var scope = root.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<SchedulingService>();
        var planId = (await service.CreateAsync(ctx, Plan("Past-move plan"))).Value!.PlanId;
        Assert.True((await service.OptimizeAsync(ctx, planId)).IsSuccess);
        var alloc = (await service.GetAsync(ctx, planId)).Value!.Allocations[0];
        var past = await service.MoveAsync(ctx, planId, alloc.AllocationId,
            new SchedulingMoveRequest(Guid.Parse(alloc.WorkcellId), "2020-01-06T08:00:00Z", false, "past probe", null));
        Assert.True(past.IsFailure);
        Assert.Equal("validation", past.Error.Code);
    }
}
