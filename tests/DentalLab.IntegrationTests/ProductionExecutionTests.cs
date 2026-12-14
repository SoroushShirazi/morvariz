// Phase 34 acceptance: cross-domain readiness uses real Production, Scheduling,
// Equipment and Quality source facts; multiple blockers remain visible; no
// source-domain writes occur from the readiness path.

using DentalLab.Application.Audit;
using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Equipment;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.ProductionExecution;
using DentalLab.Application.Scheduling;
using DentalLab.Domain.Equipment;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class ProductionExecutionTests : IClassFixture<TestDatabase>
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

    private static async Task<Guid> CreateAcceptedCaseAsync(ServiceProvider root, MembershipContext ctx, string suffix)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var clinic = await sp.GetRequiredService<CrmService>()
            .CreateClinicAsync(ctx, $"Exec Clinic {suffix}", null, null, null, null, null, true, null);
        Assert.True(clinic.IsSuccess, clinic.Error?.ToString());
        var item = await sp.GetRequiredService<CatalogService>()
            .CreateItemAsync(ctx, $"EXE-{suffix}", "Crown", "Crown", "unit", 10m, "USD", null);
        Assert.True(item.IsSuccess, item.Error?.ToString());
        var cases = sp.GetRequiredService<CaseService>();
        var created = await cases.CreateAsync(ctx, clinic.Value, null, $"EXE-{suffix}", "Normal",
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(4)), null,
            [new CaseLineInput(item.Value, "11", "A2", null, 1, null)]);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        Assert.True((await cases.SubmitAsync(ctx, created.Value.CaseId)).IsSuccess);
        Assert.True((await cases.AcceptAsync(ctx, created.Value.CaseId)).IsSuccess);
        return created.Value.CaseId;
    }

    private static async Task<Guid> CreateTaskAsync(ServiceProvider root, MembershipContext ctx,
        Guid caseId, string title)
    {
        using var scope = root.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<ProductionService>()
            .CreateTaskAsync(ctx, caseId, new TaskInput(title, null, null, null, null, "Normal"));
        Assert.True(result.IsSuccess, result.Error?.ToString());
        return result.Value.TaskId;
    }

    private static async Task<Guid> CreateWorkcellAsync(ServiceProvider root, Guid orgId, string name)
    {
        using var scope = root.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
        var cell = new Workcell
        {
            WorkcellId = Guid.NewGuid(), OrgId = orgId, Name = name,
            IsActive = true, CreatedByMembershipId = Guid.Empty, CreatedAtUtc = DateTimeOffset.UtcNow
        };
        db.Workcells.Add(cell);
        await db.SaveChangesAsync();
        return cell.WorkcellId;
    }

    private static async Task<Guid> PublishPlanAsync(ServiceProvider root, MembershipContext ctx)
    {
        using var scope = root.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<SchedulingService>();
        var created = await service.CreateAsync(ctx, new SchedulingPlanInput(
            $"Execution plan {Guid.NewGuid():N}", null, 30, 0, 1440, 14, EveryDay));
        Assert.True(created.IsSuccess, created.Error?.ToString());
        var planId = created.Value.PlanId;
        Assert.True((await service.OptimizeAsync(ctx, planId)).IsSuccess);
        Assert.True((await service.SubmitAsync(ctx, planId)).IsSuccess);
        Assert.True((await service.DecideAsync(ctx, planId, new SchedulingDecisionInput("Approve", "verified"))).IsSuccess);
        Assert.True((await service.PublishAsync(ctx, planId)).IsSuccess);
        return planId;
    }

    private static async Task<Guid> CreateEligibleEquipmentAsync(ServiceProvider root, MembershipContext ctx, string suffix)
    {
        using var scope = root.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<EquipmentCenterService>();
        var branch = await scope.ServiceProvider.GetRequiredService<OrganizationService>()
            .CreateBranchAsync(ctx, $"Execution branch {suffix}");
        Assert.True(branch.IsSuccess, branch.Error?.ToString());
        var registered = await service.RegisterAsync(ctx, new EquipmentRegistrationInput(
            $"Milling unit {suffix}", "M1", $"SN-{suffix}", null, branch.Value, "Milling",
            "Synthetic manufacturer", null, "High", "NotRequired", false, null, null,
            "Phase 34 readiness seed"));
        Assert.True(registered.IsSuccess, registered.Error?.ToString());
        var equipmentId = registered.Value.EquipmentId;
        Assert.True((await service.CommissionAsync(ctx, equipmentId, "Readiness evaluation")).IsSuccess);
        Assert.True((await service.AddCapabilityAsync(ctx, equipmentId, "Milling",
            "Synthetic manufacturer manual", "section 1", true,
            DateOnly.FromDateTime(DateTime.UtcNow), null, "Approved for readiness test")).IsSuccess);
        return equipmentId;
    }

    [Fact]
    public async Task Preparation_Shows_Multiple_Blockers_And_Does_Not_Invent_Material_Or_Traveler_Readiness()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "exec1", "exec1@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Execution Lab One");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateAcceptedCaseAsync(root, ctx, "READY1");
        var taskId = await CreateTaskAsync(root, ctx, caseId, "Mill coping");
        var predecessorId = await CreateTaskAsync(root, ctx, caseId, "Prepare model");

        using var scope = root.CreateScope();
        var production = scope.ServiceProvider.GetRequiredService<ProductionService>();
        Assert.True((await production.AddDependencyAsync(ctx, taskId, predecessorId)).IsSuccess);
        var service = scope.ServiceProvider.GetRequiredService<ProductionExecutionService>();
        var first = await service.GetTaskReadinessAsync(ctx, taskId, "Preparation");
        Assert.True(first.IsSuccess, first.Error?.ToString());
        Assert.Equal("Blocked", first.Value.Decision);
        Assert.Contains(first.Value.Dimensions, d => d.Key == "dependencies"
            && d.Status == "Blocked");
        Assert.Contains(first.Value.Dimensions, d => d.Key == "traveler"
            && d.Status == "NotApplicable");
        Assert.Contains(first.Value.Dimensions, d => d.Key == "materials"
            && d.Status == "NotApplicable");
        Assert.Contains(first.Value.Warnings, w => w.Contains("No planned material requirement", StringComparison.OrdinalIgnoreCase));

        var quality = scope.ServiceProvider.GetRequiredService<DentalLab.Application.Quality.QualityHoldService>();
        Assert.True((await quality.CreateAsync(ctx, "Task", taskId, "Synthetic execution hold")).IsSuccess);
        var second = await service.GetTaskReadinessAsync(ctx, taskId, "Preparation");
        Assert.True(second.IsSuccess);
        Assert.Equal("Blocked", second.Value.Decision);
        Assert.Contains(second.Value.Dimensions, d => d.Key == "quality" && d.Status == "Blocked");
        Assert.True(second.Value.Blockers.Count >= 2);
    }

    [Fact]
    public async Task Published_Schedule_And_Phase32_Equipment_Eligibility_Are_Evaluated_From_Source_Domains()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "exec2", "exec2@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Execution Lab Two");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateAcceptedCaseAsync(root, ctx, "READY2");
        var taskId = await CreateTaskAsync(root, ctx, caseId, "Mill zirconia");
        var workcellId = await CreateWorkcellAsync(root, orgId, "Milling cell");
        var equipmentId = await CreateEligibleEquipmentAsync(root, ctx, "READY2");
        using (var scope = root.CreateScope())
        {
            var manufacturing = scope.ServiceProvider.GetRequiredService<ManufacturingService>();
            var operation = await manufacturing.CreateAsync(ctx, caseId, taskId, "Milling", equipmentId);
            Assert.True(operation.IsSuccess, operation.Error?.ToString());
        }
        await PublishPlanAsync(root, ctx);

        using var checkScope = root.CreateScope();
        var service = checkScope.ServiceProvider.GetRequiredService<ProductionExecutionService>();
        var readiness = await service.GetTaskReadinessAsync(ctx, taskId, "Preparation");
        Assert.True(readiness.IsSuccess, readiness.Error?.ToString());
        Assert.Equal("ReadyWithWarnings", readiness.Value.Decision);
        Assert.Contains(readiness.Value.Dimensions, d => d.Key == "schedule" && d.Status == "Pass");
        Assert.Contains(readiness.Value.Dimensions, d => d.Key == "equipment" && d.Status == "Pass");
        Assert.Contains(readiness.Value.Dimensions, d => d.Key == "workcell" && d.Status == "Pass");

        var workspace = await service.GetWorkspaceAsync(ctx, taskId, "Preparation");
        Assert.True(workspace.IsSuccess, workspace.Error?.ToString());
        Assert.NotNull(workspace.Value.Schedule);
        Assert.Contains(workspace.Value.Operations, o => o.Type == "Milling" && o.EquipmentId == equipmentId);
        Assert.Contains(workspace.Value.Timeline, t => t.SourceDomain == "scheduling");
        Assert.Contains(workspace.Value.Timeline, t => t.EventType == "OperationCreated");

        var equipment = checkScope.ServiceProvider.GetRequiredService<EquipmentCenterService>();
        var restriction = await equipment.ApplyRestrictionAsync(ctx, equipmentId, "Operational",
            "Synthetic readiness restriction", "P34-TEST");
        Assert.True(restriction.IsSuccess, restriction.Error?.ToString());
        var blocked = await service.GetTaskReadinessAsync(ctx, taskId, "Preparation");
        Assert.True(blocked.IsSuccess);
        Assert.Equal("Blocked", blocked.Value.Decision);
        Assert.Contains(blocked.Value.Dimensions, d => d.Key == "equipment" && d.Status == "Blocked");
        Assert.Contains(blocked.Value.Blockers, b => b.Contains("equipment", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Execution_Readiness_Is_Unknown_Without_Traveler_And_Material_Requirement_Sources()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "exec3", "exec3@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Execution Lab Three");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateAcceptedCaseAsync(root, ctx, "READY3");
        var taskId = await CreateTaskAsync(root, ctx, caseId, "Finish crown");
        await CreateWorkcellAsync(root, orgId, "Finish cell");
        await PublishPlanAsync(root, ctx);

        using var scope = root.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<ProductionExecutionService>();
        var readiness = await service.GetTaskReadinessAsync(ctx, taskId, "Execution");
        Assert.True(readiness.IsSuccess);
        Assert.Equal("Unknown", readiness.Value.Decision);
        Assert.Contains(readiness.Value.Dimensions, d => d.Key == "traveler" && d.Status == "Unknown");
        Assert.Contains(readiness.Value.Dimensions, d => d.Key == "materials" && d.Status == "Unknown");
        Assert.Contains(readiness.Value.MissingData, m => m.Contains("material", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Queue_Workspace_And_Tenant_Isolation_Use_The_Calling_Context()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userA = await SignupAsync(root, mail, "exec4a", "exec4a@lab.test");
        var orgA = await CreateOrgAsync(root, userA, "Execution Tenant A");
        var ctxA = await CtxAsync(root, userA, orgA);
        var caseA = await CreateAcceptedCaseAsync(root, ctxA, "READY4A");
        var taskA = await CreateTaskAsync(root, ctxA, caseA, "Tenant A task");

        using var scopeA = root.CreateScope();
        var serviceA = scopeA.ServiceProvider.GetRequiredService<ProductionExecutionService>();
        var queueA = await serviceA.GetQueueAsync(ctxA, "all", null, 1, 25);
        Assert.True(queueA.IsSuccess);
        Assert.Contains(queueA.Value.Items, r => r.TaskId == taskA);

        var userB = await SignupAsync(root, mail, "exec4b", "exec4b@lab.test");
        var orgB = await CreateOrgAsync(root, userB, "Execution Tenant B");
        var ctxB = await CtxAsync(root, userB, orgB);
        using var scopeB = root.CreateScope();
        var serviceB = scopeB.ServiceProvider.GetRequiredService<ProductionExecutionService>();
        Assert.Equal("not-found", (await serviceB.GetTaskReadinessAsync(ctxB, taskA, "Preparation")).Error!.Code);
        var queueB = await serviceB.GetQueueAsync(ctxB, "all", null, 1, 25);
        Assert.True(queueB.IsSuccess);
        Assert.Equal(0, queueB.Value.Total);

        var emptyPermissions = new MembershipContext(ctxA.UserId, ctxA.MembershipId, ctxA.OrgId,
            ctxA.BranchId, false, [], ctxA.TokenVersion);
        Assert.Equal("forbidden", (await serviceA.GetQueueAsync(emptyPermissions, "all", null, 1, 25)).Error!.Code);
    }
}
