// CAD/CAM production visualization: real-store integration coverage.
// Isolated Test DB; synthetic fixtures only. No writes to shared databases.

using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Enterprise;
using DentalLab.Application.Equipment;
using DentalLab.Application.Files;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Inventory;
using DentalLab.Application.Quality;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class ProductionVisualizationTests : IClassFixture<TestDatabase>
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
            (userId, token) => mail.SendEmailConfirmAsync(email, userId, token));
        Assert.True((await auth.ConfirmEmailAsync(created.Value, mail.GetToken("confirm", email))).IsSuccess);
        return created.Value;
    }

    private static async Task<Guid> CreateOrgAsync(ServiceProvider root, Guid userId, string name)
    {
        using var scope = root.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<OrganizationService>().CreateAsync(userId, name, "UTC");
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

    private static byte[] BinaryStl()
    {
        var bytes = new byte[84 + 50];
        BitConverter.GetBytes((uint)1).CopyTo(bytes, 80);
        float[] values = [0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0];
        for (var v = 0; v < values.Length; v++)
            BitConverter.GetBytes(values[v]).CopyTo(bytes, 84 + v * 4);
        return bytes;
    }

    private sealed record Seed(
        MembershipContext Ctx, Guid OrgId, Guid CaseId, Guid TaskId,
        Guid AssetId, Guid OperationId, Guid EquipmentId, Guid WorkcellId);

    private static async Task<Seed> SeedAsync(ServiceProvider root, MembershipContext ctx, string tag)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var clinic = await sp.GetRequiredService<CrmService>()
            .CreateClinicAsync(ctx, $"PV Clinic {tag}", null, null, null, null, null, true, null);
        var item = await sp.GetRequiredService<CatalogService>()
            .CreateItemAsync(ctx, $"PV-{tag}", "Zirconia Crown", "Crown", "unit", 10m, "USD", null);
        var cases = sp.GetRequiredService<CaseService>();
        var created = await cases.CreateAsync(ctx, clinic.Value, null, $"PV-{tag}", "Normal",
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)), null,
            [new CaseLineInput(item.Value, "11", "A2", "Zirconia", 1, null)]);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        Assert.True((await cases.SubmitAsync(ctx, created.Value.CaseId)).IsSuccess);
        Assert.True((await cases.AcceptAsync(ctx, created.Value.CaseId)).IsSuccess);

        var production = sp.GetRequiredService<ProductionService>();
        var task = await production.CreateTaskAsync(ctx, created.Value.CaseId,
            new TaskInput("Mill zirconia crown", null, ctx.MembershipId, DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2))));
        Assert.True(task.IsSuccess, task.Error?.ToString());

        var stl = BinaryStl();
        using var content = new MemoryStream(stl);
        var asset = await sp.GetRequiredService<DigitalAssetService>()
            .UploadAsync(ctx, "crown.stl", "model/stl", stl.Length, content, created.Value.CaseId);
        Assert.True(asset.IsSuccess, asset.Error?.ToString());
        var handoff = await sp.GetRequiredService<DesignHandoffService>()
            .CreateAsync(ctx, created.Value.CaseId, asset.Value.AssetId, asset.Value.Version,
                task.Value.TaskId, null, "machining input");
        Assert.True(handoff.IsSuccess, handoff.Error?.ToString());

        var equipment = await sp.GetRequiredService<EquipmentService>()
            .RegisterAsync(ctx, "5-axis Mill", "MX-5", $"PV-SN-{tag}", "Room A");
        Assert.True(equipment.IsSuccess, equipment.Error?.ToString());
        var branch = await sp.GetRequiredService<OrganizationService>()
            .CreateBranchAsync(ctx, $"PV Branch {tag}");
        Assert.True(branch.IsSuccess, branch.Error?.ToString());
        var workcell = await sp.GetRequiredService<WorkcellService>()
            .CreateAsync(ctx, "Milling Cell", $"PV{tag}", "Milling", branch.Value);
        Assert.True(workcell.IsSuccess, workcell.Error?.ToString());
        Assert.True((await sp.GetRequiredService<WorkcellService>()
            .LinkEquipmentAsync(ctx, workcell.Value.WorkcellId, equipment.Value.EquipmentId)).IsSuccess);

        var manufacturing = sp.GetRequiredService<ManufacturingService>();
        var op = await manufacturing.CreateAsync(ctx, created.Value.CaseId, task.Value.TaskId,
            "Mill", equipment.Value.EquipmentId);
        Assert.True(op.IsSuccess, op.Error?.ToString());
        Assert.True((await manufacturing.StartAsync(ctx, created.Value.CaseId, task.Value.TaskId,
            op.Value.OperationId, ctx.MembershipId)).IsSuccess);
        Assert.True((await manufacturing.CompleteAsync(ctx, created.Value.CaseId, task.Value.TaskId,
            op.Value.OperationId, "margin checked", null)).IsSuccess);

        return new Seed(ctx, ctx.OrgId, created.Value.CaseId, task.Value.TaskId,
            asset.Value.AssetId, op.Value.OperationId, equipment.Value.EquipmentId, workcell.Value.WorkcellId);
    }

    [Fact]
    public async Task List_Composes_Real_Case_Design_Operation_Equipment_And_Quality_Data()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "pv1", "pv1@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "PV Lab 1");
        var ctx = await CtxAsync(root, ownerId, orgId);
        var seed = await SeedAsync(root, ctx, "A");

        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var inv = sp.GetRequiredService<InventoryService>();
        var stock = await inv.CreateItemAsync(ctx, "ZR-1", "Zirconia Disc", null, "Ceramic", "pc", null, null);
        var loc = await inv.CreateLocationAsync(ctx, "Main Shelf");
        var expiry = DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(6));
        Assert.True((await inv.ReceiveAsync(ctx, stock.Value.ItemId, loc.Value.LocationId, 20m, "pc",
            "LOT-PV-1", null, null, null, null, expiry)).IsSuccess);
        var res = await inv.ReserveAsync(ctx, stock.Value.ItemId, loc.Value.LocationId, 2m,
            seed.CaseId, seed.TaskId, null, "crown unit", "LOT-PV-1", expiry);
        Assert.True(res.IsSuccess, res.Error?.ToString());
        Assert.True((await inv.ConsumeAsync(ctx, res.Value.ReservationId, 2m, "crown", false, null)).IsSuccess);

        var quality = sp.GetRequiredService<ProductionService>();
        var fail = await quality.RecordInspectionAsync(ctx, seed.CaseId, seed.TaskId, "Fail", "margin chip");
        Assert.True(fail.IsSuccess, fail.Error?.ToString());
        var hold = await sp.GetRequiredService<QualityHoldService>()
            .CreateAsync(ctx, "Case", seed.CaseId, "await clinical clarification");
        Assert.True(hold.IsSuccess, hold.Error?.ToString());

        var svc = sp.GetRequiredService<ProductionVisualizationService>();
        var page = await svc.ListAsync(ctx, orgId, null, null, null, null, null, null, null, null, 1, 50);
        Assert.True(page.IsSuccess, page.Error?.ToString());
        Assert.Equal(1, page.Value.Overview.Total);
        Assert.Equal(1, page.Value.Overview.Open);
        Assert.Equal(0, page.Value.Overview.Completed);
        Assert.Single(page.Value.Items);
        var job = page.Value.Items[0];
        Assert.Equal("Mill zirconia crown", job.Title);
        Assert.NotNull(job.CaseNumber);
        Assert.Contains("Zirconia Crown", job.RestorationSummary);
        Assert.Equal("11", job.Teeth);
        Assert.NotNull(job.DesignReference);
        Assert.Equal(seed.AssetId, job.DesignReference!.AssetId);
        Assert.Equal(1, job.DesignReference.AssetVersion);
        Assert.Equal("crown.stl", job.DesignReference.FileName);
        Assert.False(job.DesignReference.IsStale);
        Assert.Equal(1, job.Operations.Total);
        Assert.Equal(1, job.Operations.Done);
        Assert.Equal("5-axis Mill", job.EquipmentName);
        Assert.Equal("Milling Cell", job.WorkcellName);
        Assert.Equal(1, job.Quality!.Inspections);
        Assert.Equal(1, job.Quality.Failures);
        Assert.Equal(1, job.Quality.ActiveHolds);
        Assert.True(job.Materials!.Movements >= 1);
        Assert.Equal("Zirconia Disc", job.Materials.LastItemName);
        Assert.Equal("LOT-PV-1", job.Materials.LastLot);
        Assert.Contains(job.Blockers, b => b.Code == "quality.hold-active");
        Assert.Contains(job.Blockers, b => b.Code == "quality.failed-without-rework");
        Assert.DoesNotContain(job.Blockers, b => b.Code == "handoff.missing");
        Assert.Empty(page.Value.Unavailable);

        var detail = await svc.GetAsync(ctx, orgId, seed.TaskId);
        Assert.True(detail.IsSuccess, detail.Error?.ToString());
        Assert.Single(detail.Value.Lines);
        Assert.Equal("11", detail.Value.Lines[0].Tooth);
        Assert.Single(detail.Value.Operations);
        Assert.Equal("Mill", detail.Value.Operations[0].Type);
        Assert.Equal(seed.EquipmentId, detail.Value.Operations[0].EquipmentId);
        Assert.Equal("5-axis Mill", detail.Value.Operations[0].EquipmentName);
        Assert.Single(detail.Value.Assets);
        Assert.True(detail.Value.Assets[0].IsManufacturingSource);
        Assert.Single(detail.Value.Inspections);
        Assert.Equal("Fail", detail.Value.Inspections[0].Verdict);
        Assert.Single(detail.Value.Holds);
        Assert.NotEmpty(detail.Value.Materials);
        Assert.NotEmpty(detail.Value.Timeline);
        Assert.Single(detail.Value.Handoffs);
        Assert.Contains(detail.Value.Timeline, e => e.Action == "case.handoff-created");
        Assert.Contains(detail.Value.Timeline, e => e.Action == "case.qc-failed");
    }

    [Fact]
    public async Task Permission_Scope_Omits_Unavailable_Sections_But_Keeps_Task_Core()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "pv2", "pv2@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "PV Lab 2");
        var ownerCtx = await CtxAsync(root, ownerId, orgId);
        var seed = await SeedAsync(root, ownerCtx, "B");
        var limited = new MembershipContext(ownerCtx.UserId, ownerCtx.MembershipId,
            ownerCtx.OrgId, ownerCtx.BranchId, false, ["tasks.read"], ownerCtx.TokenVersion);

        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<ProductionVisualizationService>();
        var page = await svc.ListAsync(limited, orgId, null, null, null, null, null, null, null, null, 1, 50);
        Assert.True(page.IsSuccess, page.Error?.ToString());
        Assert.Single(page.Value.Items);
        var job = page.Value.Items[0];
        Assert.Null(job.CaseNumber);
        Assert.Null(job.DesignReference?.FileName);
        Assert.Null(job.Quality);
        Assert.Null(job.Materials);
        Assert.Null(job.EquipmentName);
        Assert.Equal(0, job.LineCount);
        Assert.Contains("cases", page.Value.Unavailable);
        Assert.Contains("assets", page.Value.Unavailable);
        Assert.Contains("quality", page.Value.Unavailable);
        Assert.Contains("inventory", page.Value.Unavailable);
        Assert.Contains("equipment", page.Value.Unavailable);
        Assert.Equal(1, job.Operations.Total);

        var detail = await svc.GetAsync(limited, orgId, seed.TaskId);
        Assert.True(detail.IsSuccess, detail.Error?.ToString());
        Assert.Empty(detail.Value.Lines);
        Assert.Empty(detail.Value.Assets);
        Assert.Empty(detail.Value.Inspections);
        Assert.Null(detail.Value.PatientRef);
        Assert.Contains("quality", detail.Value.Unavailable);
    }

    [Fact]
    public async Task Filters_Search_And_Tenant_Isolation_Are_Real()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerA = await SignupAsync(root, mail, "pv3a", "pv3a@lab.test");
        var orgA = await CreateOrgAsync(root, ownerA, "PV Lab A");
        var ctxA = await CtxAsync(root, ownerA, orgA);
        var seedA = await SeedAsync(root, ctxA, "C");

        var ownerB = await SignupAsync(root, mail, "pv3b", "pv3b@lab.test");
        var orgB = await CreateOrgAsync(root, ownerB, "PV Lab B");
        var ctxB = await CtxAsync(root, ownerB, orgB);
        var seedB = await SeedAsync(root, ctxB, "D");

        using var scope = root.CreateScope();
        var production = scope.ServiceProvider.GetRequiredService<ProductionService>();
        Assert.True((await production.CompleteTaskAsync(ctxA, seedA.TaskId, "done")).IsSuccess);
        var svc = scope.ServiceProvider.GetRequiredService<ProductionVisualizationService>();

        var own = await svc.ListAsync(ctxA, orgA, seedA.Ctx.MembershipId.ToString(), null, null, null, null, null, null, null, 1, 50);
        // Unknown search returns nothing rather than crossing tenants.
        Assert.True(own.IsSuccess);
        var foreignSearch = await svc.ListAsync(ctxA, orgA, "PV Lab B", null, null, null, null, null, null, null, 1, 50);
        Assert.True(foreignSearch.IsSuccess);
        Assert.Empty(foreignSearch.Value.Items);

        // Cross-tenant task id is a blind not-found.
        var foreignDetail = await svc.GetAsync(ctxA, orgA, seedB.TaskId);
        Assert.False(foreignDetail.IsSuccess);
        Assert.Equal("not-found", foreignDetail.Error!.Code);

        // Passing another org id is forbidden even with a valid session.
        var crossOrg = await svc.ListAsync(ctxA, orgB, null, null, null, null, null, null, null, null, 1, 50);
        Assert.False(crossOrg.IsSuccess);
        Assert.Equal("forbidden", crossOrg.Error!.Code);

        // Status filter returns only persisted statuses.
        var completed = await svc.ListAsync(ctxA, orgA, null, "Completed", null, null, null, null, null, null, 1, 50);
        Assert.True(completed.IsSuccess);
        Assert.Single(completed.Value.Items);
        var open = await svc.ListAsync(ctxA, orgA, null, "Open", null, null, null, null, null, null, 1, 50);
        Assert.True(open.IsSuccess);
        Assert.Empty(open.Value.Items);
        var bad = await svc.ListAsync(ctxA, orgA, null, "Bogus", null, null, null, null, null, null, 1, 50);
        Assert.False(bad.IsSuccess);
        Assert.Equal("validation", bad.Error!.Code);

        var byTitle = await svc.ListAsync(ctxA, orgA, null, null, null, null, null, null, null, "title", 1, 50);
        Assert.True(byTitle.IsSuccess);
        Assert.Equal("Mill zirconia crown", byTitle.Value.Items[0].Title);
        var badSort = await svc.ListAsync(ctxA, orgA, null, null, null, null, null, null, null, "bogus", 1, 50);
        Assert.False(badSort.IsSuccess);
        Assert.Equal("validation", badSort.Error!.Code);
    }

    [Fact]
    public async Task Newer_Asset_Version_And_Out_Of_Service_Equipment_Are_Reported_Without_Rewriting_History()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "pv4", "pv4@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "PV Lab 4");
        var ctx = await CtxAsync(root, ownerId, orgId);
        var seed = await SeedAsync(root, ctx, "E");

        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var bytes = BinaryStl();
        bytes[100] ^= 0xFF;
        using var content = new MemoryStream(bytes);
        var v2 = await sp.GetRequiredService<DigitalAssetService>()
            .UploadAsync(ctx, "crown.stl", "model/stl", bytes.Length, content, seed.CaseId,
                supersedesAssetId: seed.AssetId);
        Assert.True(v2.IsSuccess, v2.Error?.ToString());

        Assert.True((await sp.GetRequiredService<EquipmentService>()
            .TakeOutOfServiceAsync(ctx, seed.EquipmentId, "spindle service")).IsSuccess);
        var manufacturing = sp.GetRequiredService<ManufacturingService>();
        var pending = await manufacturing.CreateAsync(ctx, seed.CaseId, seed.TaskId,
            "Sinter", seed.EquipmentId);
        Assert.True(pending.IsSuccess, pending.Error?.ToString());

        var svc = sp.GetRequiredService<ProductionVisualizationService>();
        var detail = await svc.GetAsync(ctx, orgId, seed.TaskId);
        Assert.True(detail.IsSuccess, detail.Error?.ToString());
        var job = detail.Value.Summary;
        // The active handoff remains pinned to v1 even though v2 exists.
        Assert.Equal(1, job.DesignReference!.AssetVersion);
        Assert.True(job.DesignReference.IsStale);
        Assert.Equal(2, job.DesignReference.LatestCaseAssetVersion);
        Assert.Contains(job.Blockers, b => b.Code == "handoff.newer-version");
        Assert.Contains(job.Blockers, b => b.Code == "equipment.out-of-service");
        Assert.Equal(2, detail.Value.Assets.Count);
        Assert.Equal("OutOfService", job.EquipmentStatus);
    }
}
