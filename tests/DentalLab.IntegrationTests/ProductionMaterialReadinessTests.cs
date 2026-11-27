// Phase 34 acceptance: production material requirements + authoritative
// Inventory availability, lots, reservations and issued material. These tests
// use real application services and the isolated test database.

using DentalLab.Application.Audit;
using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Inventory;
using DentalLab.Application.ProductionExecution;
using DentalLab.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class ProductionMaterialReadinessTests : IClassFixture<TestDatabase>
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
            .CreateClinicAsync(ctx, $"Material Clinic {suffix}", null, null, null, null, null, true, null);
        Assert.True(clinic.IsSuccess, clinic.Error?.ToString());
        var item = await sp.GetRequiredService<CatalogService>()
            .CreateItemAsync(ctx, $"MAT-{suffix}", "Crown", "Crown", "unit", 10m, "USD", null);
        Assert.True(item.IsSuccess, item.Error?.ToString());
        var cases = sp.GetRequiredService<CaseService>();
        var created = await cases.CreateAsync(ctx, clinic.Value, null, $"MAT-{suffix}", "Normal",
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

    private static async Task<(Guid ItemId, Guid LocationId)> CreateStockAsync(
        ServiceProvider root, MembershipContext ctx, string suffix, decimal quantity,
        string trackingMode = "None")
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var inventory = sp.GetRequiredService<InventoryService>();
        var item = await inventory.CreateItemAsync(ctx, $"RES-{suffix}", $"Resin {suffix}",
            null, "Raw material", "g", null, null, trackingMode: trackingMode);
        Assert.True(item.IsSuccess, item.Error?.ToString());
        var location = await inventory.CreateLocationFullAsync(ctx, $"Rack {suffix}",
            $"R{suffix}", null);
        Assert.True(location.IsSuccess, location.Error?.ToString());
        var opening = await inventory.OpenBalanceAsync(ctx, item.Value.ItemId,
            location.Value.LocationId, quantity, $"P34-OPEN-{suffix}");
        Assert.True(opening.IsSuccess, opening.Error?.ToString());
        return (item.Value.ItemId, location.Value.LocationId);
    }

    private static async Task<Guid> CreateRequirementAsync(ServiceProvider root, MembershipContext ctx,
        Guid taskId, Guid itemId, decimal quantity, string? lotPolicy = null)
    {
        using var scope = root.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<MaterialRequirementService>()
            .CreateAsync(ctx, taskId, new CreateMaterialRequirementInput(itemId, quantity,
                "g", lotPolicy, "Phase 34 acceptance requirement"));
        Assert.True(result.IsSuccess, result.Error?.ToString());
        return result.Value.RequirementId;
    }

    [Fact]
    public async Task Real_Stock_Satisfies_Material_Readiness_And_Is_Shown_In_The_Workspace()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "mat1", "mat1@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Material Lab One");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateAcceptedCaseAsync(root, ctx, "M1");
        var taskId = await CreateTaskAsync(root, ctx, caseId, "Prepare resin");
        var (itemId, _) = await CreateStockAsync(root, ctx, "M1", 100m);
        var requirementId = await CreateRequirementAsync(root, ctx, taskId, itemId, 40m);

        using var scope = root.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<ProductionExecutionService>();
        var readiness = await service.GetTaskReadinessAsync(ctx, taskId, "Preparation");
        Assert.True(readiness.IsSuccess, readiness.Error?.ToString());
        var materials = readiness.Value.Dimensions.Single(d => d.Key == "materials");
        Assert.Equal("Pass", materials.Status);
        Assert.Contains("requirement", materials.Summary, StringComparison.OrdinalIgnoreCase);
        Assert.NotEqual("Blocked", readiness.Value.Decision);

        var workspace = await service.GetWorkspaceAsync(ctx, taskId, "Preparation");
        Assert.True(workspace.IsSuccess, workspace.Error?.ToString());
        var requirement = Assert.Single(workspace.Value.Materials);
        Assert.Equal(requirementId, requirement.RequirementId);
        Assert.Equal("Covered", requirement.CoverageCode);
        Assert.Equal(100m, requirement.StockAvailable);
        Assert.Equal(40m, requirement.RequiredQuantity);
        Assert.Contains(workspace.Value.Timeline,
            e => e.EventType == "MaterialRequirementRecorded"
                && e.SourceReference == requirementId.ToString());
    }

    [Fact]
    public async Task Shortage_Blocks_Material_Readiness_With_Source_Attribution()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "mat2", "mat2@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Material Lab Two");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateAcceptedCaseAsync(root, ctx, "M2");
        var taskId = await CreateTaskAsync(root, ctx, caseId, "Prepare scarce resin");
        var (itemId, _) = await CreateStockAsync(root, ctx, "M2", 10m);
        await CreateRequirementAsync(root, ctx, taskId, itemId, 25m);

        using var scope = root.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<ProductionExecutionService>();
        var readiness = await service.GetTaskReadinessAsync(ctx, taskId, "Preparation");
        Assert.True(readiness.IsSuccess);
        Assert.Equal("Blocked", readiness.Value.Decision);
        var materials = readiness.Value.Dimensions.Single(d => d.Key == "materials");
        Assert.Equal("Blocked", materials.Status);
        Assert.Equal("production/inventory", materials.SourceDomain);
        Assert.Contains(materials.Details, d => d.Contains("available 10", StringComparison.OrdinalIgnoreCase));
        var workspace = await service.GetWorkspaceAsync(ctx, taskId, "Preparation");
        Assert.True(workspace.IsSuccess);
        Assert.Equal("Shortage", Assert.Single(workspace.Value.Materials).CoverageCode);
    }

    [Fact]
    public async Task Active_Reservation_Counts_As_Task_Coverage_And_Appears_In_Timeline()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "mat3", "mat3@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Material Lab Three");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateAcceptedCaseAsync(root, ctx, "M3");
        var taskId = await CreateTaskAsync(root, ctx, caseId, "Prepare reserved resin");
        var (itemId, locationId) = await CreateStockAsync(root, ctx, "M3", 20m);
        await CreateRequirementAsync(root, ctx, taskId, itemId, 20m);
        using (var scope = root.CreateScope())
        {
            var inventory = scope.ServiceProvider.GetRequiredService<InventoryService>();
            var reserved = await inventory.ReserveAsync(ctx, itemId, locationId, 10m,
                caseId, taskId, $"P34-RES-{Guid.NewGuid():N}", "Phase 34 reservation");
            Assert.True(reserved.IsSuccess, reserved.Error?.ToString());
        }

        using var checkScope = root.CreateScope();
        var service = checkScope.ServiceProvider.GetRequiredService<ProductionExecutionService>();
        var workspace = await service.GetWorkspaceAsync(ctx, taskId, "Preparation");
        Assert.True(workspace.IsSuccess, workspace.Error?.ToString());
        var requirement = Assert.Single(workspace.Value.Materials);
        Assert.Equal("Covered", requirement.CoverageCode);
        Assert.Equal(10m, requirement.ReservedForTask);
        Assert.Equal(10m, requirement.StockAvailable);
        Assert.Single(requirement.ReservationIds);
        Assert.Contains(workspace.Value.Timeline, e => e.EventType == "MaterialReserved");
    }

    [Fact]
    public async Task Cancellation_Preserves_The_Requirement_And_Removes_It_From_Active_Readiness()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "mat4", "mat4@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Material Lab Four");
        var ctx = await CtxAsync(root, userId, orgId);
        var caseId = await CreateAcceptedCaseAsync(root, ctx, "M4");
        var taskId = await CreateTaskAsync(root, ctx, caseId, "Cancel requirement");
        var (itemId, _) = await CreateStockAsync(root, ctx, "M4", 100m);
        var requirementId = await CreateRequirementAsync(root, ctx, taskId, itemId, 10m);

        using var scope = root.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<MaterialRequirementService>();
        var cancelled = await service.CancelAsync(ctx, taskId, requirementId, "No longer required");
        Assert.True(cancelled.IsSuccess, cancelled.Error?.ToString());
        Assert.Equal("Cancelled", cancelled.Value.Status);
        var active = await service.ListAsync(ctx, taskId);
        Assert.True(active.IsSuccess);
        Assert.Empty(active.Value);
        var history = await service.ListAsync(ctx, taskId, includeCancelled: true);
        Assert.True(history.IsSuccess);
        Assert.Equal("Cancelled", Assert.Single(history.Value).Status);
        var idempotent = await service.CancelAsync(ctx, taskId, requirementId, "No longer required");
        Assert.True(idempotent.IsSuccess);
        Assert.Equal("Cancelled", idempotent.Value.Status);
    }

    [Fact]
    public async Task Requirement_Service_Enforces_Tenant_And_Permission_Scope()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userA = await SignupAsync(root, mail, "mat5a", "mat5a@lab.test");
        var orgA = await CreateOrgAsync(root, userA, "Material Tenant A");
        var ctxA = await CtxAsync(root, userA, orgA);
        var caseA = await CreateAcceptedCaseAsync(root, ctxA, "M5A");
        var taskA = await CreateTaskAsync(root, ctxA, caseA, "Tenant A material task");
        var (itemA, _) = await CreateStockAsync(root, ctxA, "M5A", 10m);

        var userB = await SignupAsync(root, mail, "mat5b", "mat5b@lab.test");
        var orgB = await CreateOrgAsync(root, userB, "Material Tenant B");
        var ctxB = await CtxAsync(root, userB, orgB);
        using var scopeB = root.CreateScope();
        var serviceB = scopeB.ServiceProvider.GetRequiredService<MaterialRequirementService>();
        Assert.Equal("not-found", (await serviceB.ListAsync(ctxB, taskA)).Error!.Code);
        Assert.Equal("not-found", (await serviceB.CreateAsync(ctxB, taskA,
            new CreateMaterialRequirementInput(itemA, 1m, "g", null, null))).Error!.Code);

        var noPermission = new MembershipContext(ctxA.UserId, ctxA.MembershipId, ctxA.OrgId,
            ctxA.BranchId, false, [], ctxA.TokenVersion);
        using var scopeA = root.CreateScope();
        var serviceA = scopeA.ServiceProvider.GetRequiredService<MaterialRequirementService>();
        Assert.Equal("forbidden", (await serviceA.CreateAsync(noPermission, taskA,
            new CreateMaterialRequirementInput(itemA, 1m, "g", null, null))).Error!.Code);
        Assert.Equal("forbidden", (await serviceA.ListAsync(noPermission, taskA)).Error!.Code);
    }
}
