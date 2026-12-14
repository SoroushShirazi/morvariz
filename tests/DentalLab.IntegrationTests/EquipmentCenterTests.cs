// Phase 32 acceptance: lifecycle, availability explanations, incident/downtime,
// maintenance + return-to-service separation, calibration governance, restriction
// authority, tenant/branch isolation and inventory-reference-only parts usage.

using DentalLab.Application.Enterprise;
using DentalLab.Application.Equipment;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Inventory.Ports;
using DentalLab.Domain.Inventory;
using DentalLab.Domain.Organization;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class EquipmentCenterTests : IClassFixture<TestDatabase>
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
        Assert.True(created.IsSuccess);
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

    private static EquipmentRegistrationInput Input(Guid? branchId, string serial = "SN-P32-1") => new(
        "Milling Unit P32", "Ceramill Motion", serial, "Room A", branchId, "Milling",
        "Manufacturer", "ASSET-1", "High", "NotRequired", true, "Vendor", null, "Initial registration");

    [Fact]
    public async Task Lifecycle_Availability_Incident_Maintenance_Calibration_And_Return_To_Service()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "p32owner", "p32owner@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Phase 32 Lab");
        var ctx = await CtxAsync(root, userId, orgId);
        Guid branchId, workcellId;
        using (var scope = root.CreateScope())
        {
            var orgSvc = scope.ServiceProvider.GetRequiredService<OrganizationService>();
            var branch = await orgSvc.CreateBranchAsync(ctx, "Main Branch");
            Assert.True(branch.IsSuccess, branch.Error?.ToString());
            branchId = branch.Value;
            var cell = await scope.ServiceProvider.GetRequiredService<WorkcellService>()
                .CreateAsync(ctx, "Milling Cell", "CELL-1", "Milling", branchId);
            Assert.True(cell.IsSuccess, cell.Error?.ToString());
            workcellId = cell.Value.WorkcellId;
        }

        Guid equipmentId, incidentId, downtimeId, orderId;
        using (var scope = root.CreateScope())
        {
            var center = scope.ServiceProvider.GetRequiredService<EquipmentCenterService>();
            var registered = await center.RegisterAsync(ctx, Input(branchId));
            Assert.True(registered.IsSuccess, registered.Error?.ToString());
            Assert.Equal("Registered", registered.Value.Lifecycle);
            equipmentId = registered.Value.EquipmentId;

            var detail = await center.GetDetailAsync(ctx, equipmentId);
            Assert.True(detail.IsSuccess, detail.Error?.ToString());
            Assert.Equal(AvailabilityStates.Unavailable, detail.Value.Availability.State);
            Assert.Contains(detail.Value.Availability.Reasons, r => r.Code == "not-commissioned");

            Assert.True((await center.CommissionAsync(ctx, equipmentId, "Installed and identified")).IsSuccess);
            Assert.True((await center.AssignWorkcellAsync(ctx, equipmentId, workcellId, "Assigned to milling cell")).IsSuccess);
            detail = await center.GetDetailAsync(ctx, equipmentId);
            Assert.True(detail.IsSuccess);
            Assert.Equal(AvailabilityStates.Available, detail.Value.Availability.State);
            Assert.Equal(workcellId, Assert.Single(detail.Value.Workcells).WorkcellId);

            var incident = await center.ReportIncidentAsync(ctx, equipmentId, "Spindle",
                "Spindle vibration and abnormal noise during operation", "Critical",
                DateTimeOffset.UtcNow.AddMinutes(-30), true, DateTimeOffset.UtcNow.AddHours(4), "Floor report");
            Assert.True(incident.IsSuccess, incident.Error?.ToString());
            incidentId = incident.Value.IncidentId;
            detail = await center.GetDetailAsync(ctx, equipmentId);
            Assert.True(detail.IsSuccess);
            Assert.Equal(AvailabilityStates.Unavailable, detail.Value.Availability.State);
            Assert.Contains(detail.Value.Availability.Reasons, r => r.Code == "downtime-open");
            Assert.Single(detail.Value.Downtime);
            downtimeId = detail.Value.Downtime[0].DowntimeId;

            var extended = await center.ExtendDowntimeAsync(ctx, downtimeId,
                DateTimeOffset.UtcNow.AddHours(8), "Spare bearing required");
            Assert.True(extended.IsSuccess, extended.Error?.ToString());
            Assert.Equal(1, extended.Value.AdjustmentCount);
            Assert.True((await center.EndDowntimeAsync(ctx, downtimeId, null, "Temporary restoration verified")).IsSuccess);

            Assert.True((await center.SetIncidentStatusAsync(ctx, incidentId, "Triaged", "Triaged by maintenance")).IsSuccess);
            Assert.True((await center.SetIncidentStatusAsync(ctx, incidentId, "Investigating", "Technician investigating")).IsSuccess);
            Assert.True((await center.SetIncidentStatusAsync(ctx, incidentId, "Resolved", "Bearing replaced and vibration re-checked")).IsSuccess);
            Assert.True((await center.SetIncidentStatusAsync(ctx, incidentId, "Closed", "Incident closed after verification")).IsSuccess);

            var order = await center.CreateWorkOrderAsync(ctx, equipmentId, "Replace spindle bearing", null,
                DateOnly.FromDateTime(DateTime.UtcNow), "Corrective", "High", null, incidentId, null, true);
            Assert.True(order.IsSuccess, order.Error?.ToString());
            orderId = order.Value.OrderId;
            Assert.True((await center.StartWorkOrderAsync(ctx, orderId)).IsSuccess);
            var completed = await center.CompleteWorkOrderAsync(ctx, orderId,
                "Bearing replaced; run-in completed", "Awaiting authorized return to service");
            Assert.True(completed.IsSuccess, completed.Error?.ToString());
            Assert.Equal("AwaitingReturnToService", completed.Value.Status);

            detail = await center.GetDetailAsync(ctx, equipmentId);
            Assert.True(detail.IsSuccess);
            Assert.Equal(AvailabilityStates.Unavailable, detail.Value.Availability.State);
            Assert.Contains(detail.Value.Availability.Reasons, r => r.Code == "awaiting-return-to-service");

            var rts = await center.DecideReturnToServiceAsync(ctx, equipmentId, orderId, "Approved",
                "Repair verified by maintenance supervisor", null);
            Assert.True(rts.IsSuccess, rts.Error?.ToString());
            detail = await center.GetDetailAsync(ctx, equipmentId);
            Assert.True(detail.IsSuccess);
            Assert.Equal(AvailabilityStates.Available, detail.Value.Availability.State);
            Assert.Equal("Done", detail.Value.Maintenance.Single(o => o.OrderId == orderId).Status);

            var required = await center.UpdateProfileAsync(ctx, equipmentId, new EquipmentProfileInput(
                "Milling Unit P32", "Ceramill Motion", "Room A", branchId, "Milling",
                "Manufacturer", "ASSET-1", "High", "Required", true, "Vendor", null, "Calibration policy assessment"));
            Assert.True(required.IsSuccess, required.Error?.ToString());
            detail = await center.GetDetailAsync(ctx, equipmentId);
            Assert.True(detail.IsSuccess);
            Assert.Equal(AvailabilityStates.Unavailable, detail.Value.Availability.State);
            Assert.Contains(detail.Value.Availability.Reasons, r => r.Code == "calibration-missing");

            var calibration = await center.RecordCalibrationAsync(ctx, equipmentId, "ExternalCalibration",
                DateTimeOffset.UtcNow.AddDays(-1), "External Metrology Ltd", "External Metrology Ltd",
                "CERT-2026-001", null, "Passed", "Recorded by provider", "Provider certificate",
                "v1", null, DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1)),
                DateOnly.FromDateTime(DateTime.UtcNow.AddDays(180)));
            Assert.True(calibration.IsSuccess, calibration.Error?.ToString());
            Assert.Equal("Pending", calibration.Value.ReviewStatus);
            var reviewed = await center.ReviewCalibrationAsync(ctx, calibration.Value.CalibrationId,
                "Approved", "Certificate checked against equipment identity");
            Assert.True(reviewed.IsSuccess, reviewed.Error?.ToString());
            detail = await center.GetDetailAsync(ctx, equipmentId);
            Assert.True(detail.IsSuccess);
            Assert.Equal(AvailabilityStates.Available, detail.Value.Availability.State);

            var restriction = await center.ApplyRestrictionAsync(ctx, equipmentId, "Operational",
                "Temporary restriction pending engineering review", "ENG-1");
            Assert.True(restriction.IsSuccess, restriction.Error?.ToString());
            detail = await center.GetDetailAsync(ctx, equipmentId);
            Assert.True(detail.IsSuccess);
            Assert.Equal(AvailabilityStates.Unavailable, detail.Value.Availability.State);
            Assert.True((await center.ReleaseRestrictionAsync(ctx, restriction.Value.RestrictionId,
                "Engineering review completed")).IsSuccess);
            detail = await center.GetDetailAsync(ctx, equipmentId);
            Assert.True(detail.IsSuccess);
            Assert.Equal(AvailabilityStates.Available, detail.Value.Availability.State);

            var retired = await center.RetireCenterAsync(ctx, equipmentId, "Replaced by new milling unit");
            Assert.True(retired.IsSuccess, retired.Error?.ToString());
            detail = await center.GetDetailAsync(ctx, equipmentId);
            Assert.True(detail.IsSuccess);
            Assert.Equal(AvailabilityStates.Unavailable, detail.Value.Availability.State);
            Assert.Contains(detail.Value.Availability.Reasons, r => r.Code == "retired");

            var overview = await center.GetOverviewAsync(ctx);
            Assert.True(overview.IsSuccess, overview.Error?.ToString());
            Assert.Equal(1, overview.Value.TotalEquipment);
            Assert.Equal(0, overview.Value.CalibrationRequired); // retired equipment is excluded from active calibration load
            Assert.Equal(0, overview.Value.CalibrationDueSoon);
            Assert.Equal(0, overview.Value.ActiveDowntime);
            Assert.Equal(0, overview.Value.AwaitingReturnToService);
        }
    }

    [Fact]
    public async Task Tenant_Branch_And_ReadOnly_Isolation_Is_Enforced()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userA = await SignupAsync(root, mail, "p32a", "p32a@lab.test");
        var orgA = await CreateOrgAsync(root, userA, "P32 Tenant A");
        var ctxA = await CtxAsync(root, userA, orgA);
        var userB = await SignupAsync(root, mail, "p32b", "p32b@lab.test");
        var orgB = await CreateOrgAsync(root, userB, "P32 Tenant B");
        var ctxB = await CtxAsync(root, userB, orgB);
        Guid branchA, equipmentId;
        using (var scope = root.CreateScope())
        {
            var orgSvc = scope.ServiceProvider.GetRequiredService<OrganizationService>();
            branchA = (await orgSvc.CreateBranchAsync(ctxA, "Branch A")).Value;
            var center = scope.ServiceProvider.GetRequiredService<EquipmentCenterService>();
            var registered = await center.RegisterAsync(ctxA, Input(branchA));
            Assert.True(registered.IsSuccess, registered.Error?.ToString());
            equipmentId = registered.Value.EquipmentId;
        }

        using (var scope = root.CreateScope())
        {
            var center = scope.ServiceProvider.GetRequiredService<EquipmentCenterService>();
            Assert.Equal("not-found", (await center.GetDetailAsync(ctxB, equipmentId)).Error!.Code);
            Assert.Equal("not-found", (await center.ReportIncidentAsync(ctxB, equipmentId, "Spindle",
                "Cross tenant incident attempt", "High", null, false, null, null)).Error!.Code);
            Assert.Equal("not-found", (await center.StartDowntimeAsync(ctxB, equipmentId, null, null, null,
                "Manual", "Cross tenant downtime", null)).Error!.Code);
            Assert.Equal("not-found", (await center.RecordCalibrationAsync(ctxB, equipmentId, "ExternalCalibration",
                DateTimeOffset.UtcNow, "Provider", null, null, null, "Passed", null, null, null, null, null, null)).Error!.Code);
            Assert.Equal("not-found", (await center.RetireCenterAsync(ctxB, equipmentId, "Cross tenant retire")).Error!.Code);

            var limited = ctxA with { IsOwner = false, Permissions = ["equipment.read"] };
            Assert.True((await center.GetOverviewAsync(limited)).IsSuccess);
            Assert.True((await center.GetRegistryAsync(limited, null, null, null, null, null, null, 1, 25)).IsSuccess);
            Assert.Equal("forbidden", (await center.RegisterAsync(limited, Input(branchA, "SN-READONLY"))).Error!.Code);
            Assert.Equal("forbidden", (await center.ReportIncidentAsync(limited, equipmentId, "Spindle",
                "Read-only incident attempt", "High", null, false, null, null)).Error!.Code);
            Assert.Equal("forbidden", (await center.RecordCalibrationAsync(limited, equipmentId, "ExternalCalibration",
                DateTimeOffset.UtcNow, "Provider", null, null, null, "Passed", null, null, null, null, null, null)).Error!.Code);
            Assert.Equal("forbidden", (await center.DecideReturnToServiceAsync(limited, equipmentId, null,
                "Approved", "Read-only approval attempt", null)).Error!.Code);

            var foreignBranchCtx = ctxA with { BranchId = Guid.NewGuid() };
            Assert.Equal("not-found", (await center.GetDetailAsync(foreignBranchCtx, equipmentId)).Error!.Code);
            var registry = await center.GetRegistryAsync(foreignBranchCtx, null, null, null, null, null, null, 1, 25);
            Assert.True(registry.IsSuccess);
            Assert.Equal(0, registry.Value.Total);
            Assert.Equal("forbidden", (await center.RegisterAsync(foreignBranchCtx, Input(branchA, "SN-WRONGBRANCH"))).Error!.Code);
        }
    }

    [Fact]
    public async Task Maintenance_Parts_Reference_Existing_Inventory_Movements_Only()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "p32parts", "p32parts@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "P32 Parts Lab");
        var ctx = await CtxAsync(root, userId, orgId);
        Guid equipmentId, orderId, elementId, consumeId, receiptId;
        using (var scope = root.CreateScope())
        {
            var center = scope.ServiceProvider.GetRequiredService<EquipmentCenterService>();
            var registered = await center.RegisterAsync(ctx, Input(null, "SN-PARTS-1"));
            Assert.True(registered.IsSuccess, registered.Error?.ToString());
            equipmentId = registered.Value.EquipmentId;
            Assert.True((await center.CommissionAsync(ctx, equipmentId, "Commissioned for parts test")).IsSuccess);
            var order = await center.CreateWorkOrderAsync(ctx, equipmentId, "Replace heating element", null,
                DateOnly.FromDateTime(DateTime.UtcNow), "Corrective", "Normal", null, null, null, false);
            Assert.True(order.IsSuccess, order.Error?.ToString());
            orderId = order.Value.OrderId;

            var items = scope.ServiceProvider.GetRequiredService<IInventoryItemStore>();
            var movements = scope.ServiceProvider.GetRequiredService<IStockMovementStore>();
            var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            elementId = Guid.NewGuid();
            await items.AddAsync(new InventoryItem
            {
                ItemId = elementId, OrgId = orgId, Sku = "PART-ELEM-1", Name = "Heating element",
                Unit = "pc", Category = "Spare part", CreatedByMembershipId = ctx.MembershipId,
                CreatedAtUtc = DateTimeOffset.UtcNow
            });
            consumeId = Guid.NewGuid();
            await movements.AddAsync(new StockMovement
            {
                MovementId = consumeId, OrgId = orgId, ItemId = elementId, Type = StockMovementType.Consume,
                Quantity = 2, Unit = "pc", Reason = "Maintenance consumption",
                ActorMembershipId = ctx.MembershipId, CreatedAtUtc = DateTimeOffset.UtcNow
            });
            receiptId = Guid.NewGuid();
            await movements.AddAsync(new StockMovement
            {
                MovementId = receiptId, OrgId = orgId, ItemId = elementId, Type = StockMovementType.Receipt,
                Quantity = 5, Unit = "pc", Reason = "Initial receipt",
                ActorMembershipId = ctx.MembershipId, CreatedAtUtc = DateTimeOffset.UtcNow
            });
            await uow.SaveChangesAsync();
        }

        using (var scope = root.CreateScope())
        {
            var center = scope.ServiceProvider.GetRequiredService<EquipmentCenterService>();
            var first = await center.AddMaintenancePartAsync(ctx, orderId, elementId, consumeId, 1, null,
                "One element used");
            Assert.True(first.IsSuccess, first.Error?.ToString());
            Assert.Equal("PART-ELEM-1", first.Value.ItemSku);
            Assert.Equal(consumeId, first.Value.StockMovementId);

            var duplicate = await center.AddMaintenancePartAsync(ctx, orderId, elementId, consumeId, 1, null, null);
            Assert.Equal("conflict", duplicate.Error!.Code);
            var over = await center.AddMaintenancePartAsync(ctx, orderId, elementId, consumeId, 99, null, null);
            Assert.Equal("validation", over.Error!.Code);
            var wrongType = await center.AddMaintenancePartAsync(ctx, orderId, elementId, receiptId, 1, null, null);
            Assert.Equal("validation", wrongType.Error!.Code);

            var detail = await center.GetDetailAsync(ctx, equipmentId);
            Assert.True(detail.IsSuccess);
            Assert.Single(detail.Value.Parts);
            Assert.Equal("Heating element", detail.Value.Parts[0].ItemName);
            var orderView = detail.Value.Maintenance.Single(o => o.OrderId == orderId);
            Assert.Equal(1, orderView.PartsCount);
        }
    }
}
