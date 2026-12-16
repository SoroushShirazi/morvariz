// G05 service-level acceptance: rule-based exception worklists fire from real
// recorded states, stay silent when healthy, gate categories by the caller's
// own read permissions, and never leak across orgs.

using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Dispatch;
using DentalLab.Application.Exceptions;
using DentalLab.Application.Files;
using DentalLab.Application.Finance;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Inventory;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class ExceptionTests : IClassFixture<TestDatabase>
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
        var sp = scope.ServiceProvider;
        var auth = sp.GetRequiredService<AuthService>();
        var created = await auth.RegisterAsync(user, email, Pw);
        Assert.True(created.IsSuccess, created.Error?.Message ?? created.Error?.Code);
        await auth.RequestEmailConfirmationAsync(email,
            (userId, token) => mail.SendEmailConfirmAsync(email, userId, token));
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
        var sp = scope.ServiceProvider;
        var ms = sp.GetRequiredService<IMembershipStore>();
        var m = await ms.FindActiveAsync(userId, orgId);
        Assert.NotNull(m);
        return new MembershipContext(m!.UserId, m.MembershipId, m.OrgId, m.BranchId,
            await ms.IsOwnerAsync(m.MembershipId), await ms.GetPermissionsAsync(m.MembershipId), m.TokenVersion);
    }

    private static T Ok<T>(DentalLab.Domain.Common.Result<T> r)
    {
        Assert.True(r.IsSuccess, r.Error?.ToString() ?? r.Error?.Code);
        return r.Value!;
    }

    private static async Task<Guid> CompletedCaseAsync(
        ServiceProvider root, MembershipContext ctx, Guid clinicId, Guid itemId, string patient,
        DateOnly? due = null)
    {
        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<CaseService>();
        var created = await svc.CreateAsync(ctx, clinicId, null, patient, "Normal",
            due ?? DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7)), null,
            [new CaseLineInput(itemId, "11", "A2", "Zirconia", 1, null)]);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        var caseId = created.Value.CaseId;
        Assert.True((await svc.SubmitAsync(ctx, caseId)).IsSuccess);
        Assert.True((await svc.AcceptAsync(ctx, caseId)).IsSuccess);
        Assert.True((await svc.CompleteAsync(ctx, caseId)).IsSuccess);
        return caseId;
    }

    private static async Task<Guid> AcceptedCaseAsync(
        ServiceProvider root, MembershipContext ctx, Guid clinicId, Guid itemId, string patient)
    {
        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<CaseService>();
        var created = await svc.CreateAsync(ctx, clinicId, null, patient, "Normal",
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7)), null,
            [new CaseLineInput(itemId, "11", "A2", "Zirconia", 1, null)]);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        var caseId = created.Value.CaseId;
        Assert.True((await svc.SubmitAsync(ctx, caseId)).IsSuccess);
        Assert.True((await svc.AcceptAsync(ctx, caseId)).IsSuccess);
        return caseId;
    }

    private static ExceptionService Exc(ServiceProvider root)
    {
        var scope = root.CreateScope();
        return scope.ServiceProvider.GetRequiredService<ExceptionService>();
    }

    private static async Task SeedTroubleAsync(ServiceProvider root, MembershipContext ctx)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var crm = sp.GetRequiredService<CrmService>();
        var catalog = sp.GetRequiredService<CatalogService>();
        var clinic = Ok(await crm.CreateClinicAsync(ctx, "Exc Clinic", null, null, null, null, null, true, null));
        var item = Ok(await catalog.CreateItemAsync(ctx, "EXC-1", "Exc Crown", "Crown", "unit", 50m, "USD", null));

        // Overdue open case: created due-today (API forbids past dues), then time
        // is simulated by backdating the row — mirrors a due date passing in production.
        Guid overdueId;
        using (var s2 = root.CreateScope())
        {
            var svc = s2.ServiceProvider.GetRequiredService<CaseService>();
            var created = await svc.CreateAsync(ctx, clinic, null, "EXC-OVERDUE", "Normal",
                DateOnly.FromDateTime(DateTime.UtcNow), null,
                [new CaseLineInput(item, "11", "A2", "Zirconia", 1, null)]);
            Assert.True(created.IsSuccess, created.Error?.ToString());
            overdueId = created.Value.CaseId;
            Assert.True((await svc.SubmitAsync(ctx, overdueId)).IsSuccess);
            Assert.True((await svc.AcceptAsync(ctx, overdueId)).IsSuccess);
        }
        using (var s2b = root.CreateScope())
        {
            var db = s2b.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var kase = await db.Cases.IgnoreQueryFilters().SingleAsync(c => c.CaseId == overdueId);
            kase.DueDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1));
            await db.SaveChangesAsync();
        }

        // Stalled: accepted, zero open tasks.
        await AcceptedCaseAsync(root, ctx, clinic, item, "EXC-STALLED");

        // Failed QC on an accepted case.
        var qcCase = await AcceptedCaseAsync(root, ctx, clinic, item, "EXC-QC");
        using (var s3 = root.CreateScope())
        {
            var prod = s3.ServiceProvider.GetRequiredService<ProductionService>();
            var recorded = await prod.RecordInspectionAsync(ctx, qcCase, null, "Fail", "Chipped margin");
            Assert.True(recorded.IsSuccess, recorded.Error?.ToString());
        }

        // Low stock: threshold 100, on hand 5.
        using (var s4 = root.CreateScope())
        {
            var inv = s4.ServiceProvider.GetRequiredService<InventoryService>();
            var stock = Ok(await inv.CreateItemAsync(ctx, "EXC-STOCK", "Exc Powder", null, "Ceramic", "g", null, 100m));
            var loc = Ok(await inv.CreateLocationAsync(ctx, "Exc Shelf"));
            var received = await inv.ReceiveAsync(ctx, stock.ItemId, loc.LocationId, 5m, "g", null, null, null, "EXC-1", null);
            Assert.True(received.IsSuccess, received.Error?.ToString());
        }

        // Unpaid overdue invoice on a completed case.
        var billCase = await CompletedCaseAsync(root, ctx, clinic, item, "EXC-BILL");
        using (var s5 = root.CreateScope())
        {
            var fin = s5.ServiceProvider.GetRequiredService<FinanceService>();
            var invoice = Ok(await fin.CreateInvoiceAsync(ctx, billCase,
                DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-2)), 0m));
            Assert.True((await fin.IssueInvoiceAsync(ctx, invoice.Details.InvoiceId)).IsSuccess);
        }

        // Failed delivery on another completed case.
        var shipCase = await CompletedCaseAsync(root, ctx, clinic, item, "EXC-SHIP");
        await QualityReleaseFixture.SeedApprovedAsync(root, ctx.OrgId, shipCase);
        using (var s6 = root.CreateScope())
        {
            var ship = s6.ServiceProvider.GetRequiredService<ShipmentService>();
            var draft = Ok(await ship.CreateDraftAsync(ctx, shipCase));
            Ok(await ship.MarkReadyAsync(ctx, draft.ShipmentId));
            Ok(await ship.HandOverAsync(ctx, draft.ShipmentId, "CourierManual", null));
            Ok(await ship.FailAsync(ctx, draft.ShipmentId, "Nobody answered the door"));
        }
    }

    private static ExceptionGroup Group(IReadOnlyList<ExceptionGroup> groups, string kind) =>
        Assert.Single(groups, g => g.Kind == kind);

    private static async Task SeedAnomalyAsync(ServiceProvider root, MembershipContext ctx)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var crm = sp.GetRequiredService<CrmService>();
        var catalog = sp.GetRequiredService<CatalogService>();
        var clinic = Ok(await crm.CreateClinicAsync(ctx, "Anom Clinic", null, null, null, null, null, true, null));
        var item = Ok(await catalog.CreateItemAsync(ctx, "ANOM-1", "Anom Crown", "Crown", "unit", 50m, "USD", null));

        // Unusual consumption: 13 recent 10g consumes; 8 of them are backdated
        // 20d so the trailing baseline is 80g/23d while the last 7d used 50g —
        // over 2x the run-rate. Backdating mirrors history aging in production
        // (same simulation pattern as the overdue case above).
        var inv = sp.GetRequiredService<InventoryService>();
        var stock = Ok(await inv.CreateItemAsync(ctx, "ANOM-STOCK", "Anom Powder", null, "Ceramic", "g", null, null));
        var loc = Ok(await inv.CreateLocationAsync(ctx, "Anom Shelf"));
        Ok(await inv.ReceiveAsync(ctx, stock.ItemId, loc.LocationId, 1000m, "g", null, null, null, "ANOM-R", null));
        var spikeCase = await AcceptedCaseAsync(root, ctx, clinic, item, "ANOM-SPIKE-BASE");
        Guid spikeTask;
        using (var s = root.CreateScope())
        {
            var prod = s.ServiceProvider.GetRequiredService<ProductionService>();
            var task = await prod.CreateTaskAsync(ctx, spikeCase,
                new TaskInput("Anom milling", null, ctx.MembershipId, null));
            Assert.True(task.IsSuccess, task.Error?.ToString());
            spikeTask = task.Value.TaskId;
        }
        for (var i = 0; i < 13; i++)
        {
            using var s = root.CreateScope();
            var consumed = await s.ServiceProvider.GetRequiredService<InventoryService>()
                .ConsumeDirectAsync(ctx, stock.ItemId, loc.LocationId, 10m, spikeTask, null, false, $"ANOM-C-{i}");
            Assert.True(consumed.IsSuccess, consumed.Error?.ToString());
        }
        using (var s = root.CreateScope())
        {
            var db = s.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var moves = await db.StockMovements.IgnoreQueryFilters()
                .Where(m => m.OrgId == ctx.OrgId && m.ItemId == stock.ItemId
                    && m.Type == DentalLab.Domain.Inventory.StockMovementType.Consume)
                .OrderBy(m => m.CreatedAtUtc).Take(8).ToListAsync();
            Assert.Equal(8, moves.Count);
            foreach (var m in moves) m.CreatedAtUtc = DateTimeOffset.UtcNow.AddDays(-20);
            await db.SaveChangesAsync();
        }

        // Rework spike: 3 failed inspections + 3 rework tasks, all this week.
        var rwCase = await AcceptedCaseAsync(root, ctx, clinic, item, "ANOM-REWORK");
        using (var s = root.CreateScope())
        {
            var prod = s.ServiceProvider.GetRequiredService<ProductionService>();
            for (var i = 1; i <= 3; i++)
            {
                var recorded = await prod.RecordInspectionAsync(ctx, rwCase, null, "Fail", $"Anom defect {i}");
                Assert.True(recorded.IsSuccess, recorded.Error?.ToString());
                var rework = await prod.CreateReworkAsync(ctx, rwCase, recorded.Value.InspectionId,
                    new TaskInput($"Anom rework {i}", null, ctx.MembershipId, null));
                Assert.True(rework.IsSuccess, rework.Error?.ToString());
            }
        }

        // Odd duration: started task backdated 20d, still in progress.
        var oldCase = await AcceptedCaseAsync(root, ctx, clinic, item, "ANOM-OLD");
        using (var s = root.CreateScope())
        {
            var prod = s.ServiceProvider.GetRequiredService<ProductionService>();
            var task = await prod.CreateTaskAsync(ctx, oldCase,
                new TaskInput("Anom slow task", null, ctx.MembershipId, null));
            Assert.True(task.IsSuccess, task.Error?.ToString());
            Assert.True((await prod.StartTaskAsync(ctx, task.Value.TaskId)).IsSuccess);
        }
        using (var s = root.CreateScope())
        {
            var db = s.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var tasks = await db.ProductionTasks.IgnoreQueryFilters()
                .Where(t => t.OrgId == ctx.OrgId && t.Title == "Anom slow task").ToListAsync();
            var row = Assert.Single(tasks);
            row.StartedAtUtc = DateTimeOffset.UtcNow.AddDays(-20);
            await db.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task Anomaly_Detectors_Fire_From_Threshold_States()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "excowner4", "excowner4@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Exc Lab 4");
        var ctx = await CtxAsync(root, userId, orgId);
        await SeedAnomalyAsync(root, ctx);

        var groups = Ok(await Exc(root).ListAsync(ctx));
        var unusual = Group(groups, "unusual-consumption");
        Assert.True(unusual.Total >= 1);
        Assert.Contains(unusual.Items, i => i.Title.Contains("ANOM-STOCK") && i.Detail.Contains("vs avg"));
        var spike = Group(groups, "rework-spike");
        Assert.Equal(3, spike.Total);
        Assert.Contains(spike.Items, i => i.Detail.Contains("3 in 7d"));
        var odd = Group(groups, "odd-durations");
        Assert.Equal(1, odd.Total);
        Assert.Contains(odd.Items, i => i.Detail.Contains("started 20d ago"));

        // Gated like their G05 siblings: no inventory/quality reads, no groups.
        var limited = ctx with { IsOwner = false, Permissions = ["cases.read", "tasks.read"] };
        var gated = Ok(await Exc(root).ListAsync(limited));
        Assert.Contains(gated, g => g.Kind == "odd-durations");
        Assert.DoesNotContain(gated, g => g.Kind == "unusual-consumption");
        Assert.DoesNotContain(gated, g => g.Kind == "rework-spike");

        // Another org sees nothing, never our records.
        var userB = await SignupAsync(root, mail, "excowner4b", "excowner4b@lab.test");
        var orgB = await CreateOrgAsync(root, userB, "Exc Lab 4B");
        var ctxB = await CtxAsync(root, userB, orgB);
        var groupsB = Ok(await Exc(root).ListAsync(ctxB));
        Assert.Equal(0, Group(groupsB, "unusual-consumption").Total);
        Assert.Equal(0, Group(groupsB, "rework-spike").Total);
        Assert.Equal(0, Group(groupsB, "odd-durations").Total);
    }

    [Fact]
    public async Task Detectors_Fire_From_Real_Recorded_States()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "excowner1", "excowner1@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Exc Lab 1");
        var ctx = await CtxAsync(root, userId, orgId);
        await SeedTroubleAsync(root, ctx);

        var groups = Ok(await Exc(root).ListAsync(ctx));
        Assert.True(Group(groups, "overdue-cases").Total >= 1);
        Assert.True(Group(groups, "awaiting-acceptance").Total >= 0);
        Assert.True(Group(groups, "stalled-production").Total >= 1);
        var qc = Group(groups, "failed-qc");
        Assert.True(qc.Total >= 1);
        Assert.Contains(qc.Items, i => i.Detail.Contains("Chipped margin"));
        var low = Group(groups, "low-stock");
        Assert.True(low.Total >= 1);
        Assert.Contains(low.Items, i => i.Title.Contains("EXC-STOCK"));
        Assert.True(Group(groups, "unpaid-overdue").Total >= 1);
        var failed = Group(groups, "delivery-failed");
        Assert.True(failed.Total >= 1);
        Assert.Contains(failed.Items, i => i.Detail.Contains("Nobody answered"));
    }

    [Fact]
    public async Task Healthy_Lab_Has_Empty_Groups()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "excowner2", "excowner2@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Exc Lab 2");
        var ctx = await CtxAsync(root, userId, orgId);

        var groups = Ok(await Exc(root).ListAsync(ctx));
        foreach (var g in groups)
            Assert.Equal(0, g.Total);
    }

    [Fact]
    public async Task Categories_Follow_Caller_Permissions_And_Org()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "excowner3", "excowner3@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Exc Lab 3");
        var ctx = await CtxAsync(root, userId, orgId);
        await SeedTroubleAsync(root, ctx);

        // A member with only cases.read sees case groups, nothing financial.
        var limited = ctx with { IsOwner = false, Permissions = ["cases.read", "tasks.read"] };
        var groups = Ok(await Exc(root).ListAsync(limited));
        Assert.Contains(groups, g => g.Kind == "overdue-cases");
        Assert.DoesNotContain(groups, g => g.Kind == "unpaid-overdue");
        Assert.DoesNotContain(groups, g => g.Kind == "low-stock");
        Assert.DoesNotContain(groups, g => g.Kind == "delivery-failed");

        // Another org sees a healthy (empty) picture, never our records.
        var userB = await SignupAsync(root, mail, "excowner3b", "excowner3b@lab.test");
        var orgB = await CreateOrgAsync(root, userB, "Exc Lab 3B");
        var ctxB = await CtxAsync(root, userB, orgB);
        var groupsB = Ok(await Exc(root).ListAsync(ctxB));
        foreach (var g in groupsB)
            Assert.Equal(0, g.Total);
    }

    // Open revision requests (G09-S3) surface with case links; resolved ones go
    // quiet. Fresh scopes per step (no EF tracker leakage between steps).
    private static readonly byte[] ReviewPngBytes =
    [
        0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A,
        0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52,
        0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x01,
        0x08, 0x06, 0x00, 0x00, 0x00, 0x1F, 0x15, 0xC4,
        0x89, 0x00, 0x00, 0x00, 0x0A, 0x49, 0x44, 0x41,
        0x54, 0x78, 0x9C, 0x63, 0x00, 0x01, 0x00, 0x00,
        0x05, 0x00, 0x01, 0x0D, 0x0A, 0x2D, 0xB4, 0x00,
        0x00, 0x00, 0x00, 0x49, 0x45, 0x4E, 0x44, 0xAE,
        0x42, 0x60, 0x82
    ];

    [Fact]
    public async Task Open_Revision_Requests_Surface_With_Case_Links()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "excowner5", "excowner5@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Exc Lab 5");
        var ctx = await CtxAsync(root, userId, orgId);

        Guid caseId;
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var crm = sp.GetRequiredService<CrmService>();
            var catalog = sp.GetRequiredService<CatalogService>();
            var clinic = Ok(await crm.CreateClinicAsync(ctx, "Review Exc Clinic", null, null, null, null, null, true, null));
            var item = Ok(await catalog.CreateItemAsync(ctx, "REV-EXC", "Crown", "Crown", "unit", 10m, "USD", null));
            caseId = await AcceptedCaseAsync(root, ctx, clinic, item, "REV-EXC-1");
        }
        Guid assetId;
        using (var scope = root.CreateScope())
        {
            var files = scope.ServiceProvider.GetRequiredService<DigitalAssetService>();
            using var content = new MemoryStream(ReviewPngBytes);
            var uploaded = await files.UploadAsync(ctx, "review.png", "image/png",
                ReviewPngBytes.Length, content, caseId);
            Assert.True(uploaded.IsSuccess, uploaded.Error?.ToString());
            assetId = uploaded.Value.AssetId;
        }
        Guid requestId;
        using (var scope = root.CreateScope())
        {
            var reviews = scope.ServiceProvider.GetRequiredService<DesignRevisionService>();
            var created = await reviews.CreateAsync(ctx, caseId, assetId, "Please re-check the margin");
            Assert.True(created.IsSuccess, created.Error?.ToString());
            requestId = created.Value.RequestId;
        }

        var groups = Ok(await Exc(root).ListAsync(ctx));
        var open = Group(groups, "open-revision-requests");
        Assert.Equal(1, open.Total);
        var hit = Assert.Single(open.Items);
        Assert.Equal(caseId, hit.CaseId);
        Assert.Contains("v1", hit.Title);

        // Resolving goes quiet; the detector shows open work only.
        using (var scope = root.CreateScope())
        {
            var reviews = scope.ServiceProvider.GetRequiredService<DesignRevisionService>();
            Assert.True((await reviews.ResolveAsync(ctx, caseId, requestId, "Margin corrected")).IsSuccess);
        }
        groups = Ok(await Exc(root).ListAsync(ctx));
        Assert.Equal(0, Group(groups, "open-revision-requests").Total);

        // Gated like its cases.read siblings: no cases.read, no group.
        var limited = ctx with { IsOwner = false, Permissions = ["tasks.read"] };
        var gated = Ok(await Exc(root).ListAsync(limited));
        Assert.DoesNotContain(gated, g => g.Kind == "open-revision-requests");

        // Another org never sees our request.
        var userB = await SignupAsync(root, mail, "excowner5b", "excowner5b@lab.test");
        var orgB = await CreateOrgAsync(root, userB, "Exc Lab 5B");
        var ctxB = await CtxAsync(root, userB, orgB);
        var groupsB = Ok(await Exc(root).ListAsync(ctxB));
        Assert.Equal(0, Group(groupsB, "open-revision-requests").Total);
    }
}
