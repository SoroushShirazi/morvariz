// Phase 33 Stage 6 acceptance: cycle count snapshot, blind count, variance
// review, stale-stock protection and tenant isolation. Approved variances post
// one Adjust movement per non-zero line; no balance is overwritten.

using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Inventory;
using DentalLab.Application.Inventory.Ports;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class CycleCountTests : IClassFixture<TestDatabase>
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

    private static async Task<(Guid ItemA, Guid ItemB, Guid LocationId)> SeedStockAsync(
        ServiceProvider root, MembershipContext ctx, decimal a = 10m, decimal b = 5m)
    {
        using var scope = root.CreateScope();
        var inv = scope.ServiceProvider.GetRequiredService<InventoryService>();
        var itemA = await inv.CreateItemAsync(ctx, "CNT-A", "Counted material A", null,
            "Raw material", "pc", null, null, null, null, default, null, "None", false, false, "Active");
        Assert.True(itemA.IsSuccess, itemA.Error?.ToString());
        var itemB = await inv.CreateItemAsync(ctx, "CNT-B", "Counted material B", null,
            "Consumable", "pc", null, null, null, null, default, null, "None", false, false, "Active");
        Assert.True(itemB.IsSuccess, itemB.Error?.ToString());
        var location = await inv.CreateLocationFullAsync(ctx, "Count room", "COUNT-1", null);
        Assert.True(location.IsSuccess, location.Error?.ToString());
        if (a > 0)
        {
            var recvA = await inv.ReceiveAsync(ctx, itemA.Value.ItemId, location.Value.LocationId, a,
                null, null, null, null, "count seed A", null);
            Assert.True(recvA.IsSuccess, recvA.Error?.ToString());
        }
        if (b > 0)
        {
            var recvB = await inv.ReceiveAsync(ctx, itemB.Value.ItemId, location.Value.LocationId, b,
                null, null, null, null, "count seed B", null);
            Assert.True(recvB.IsSuccess, recvB.Error?.ToString());
        }
        return (itemA.Value.ItemId, itemB.Value.ItemId, location.Value.LocationId);
    }

    [Fact]
    public async Task Count_Records_Variance_Submits_And_Posts_Ledger_Adjustments()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "cnt1", "cnt1@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Cycle Count Lab");
        var ctx = await CtxAsync(root, userId, orgId);
        var (itemA, itemB, locationId) = await SeedStockAsync(root, ctx);

        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<InventoryCountService>();
        var created = await svc.CreateCountAsync(ctx, locationId, null, null, false, "Monthly cycle count");
        Assert.True(created.IsSuccess, created.Error?.ToString());
        Assert.Equal("Draft", created.Value.Status);
        Assert.Equal(2, created.Value.Lines.Count);
        Assert.Contains(created.Value.Lines, l => l.ItemId == itemA && l.ExpectedQuantity == 10m);
        Assert.Contains(created.Value.Lines, l => l.ItemId == itemB && l.ExpectedQuantity == 5m);

        var started = await svc.StartCountAsync(ctx, created.Value.CountId);
        Assert.True(started.IsSuccess, started.Error?.ToString());
        Assert.Equal("Counting", started.Value.Status);
        var lineA = started.Value.Lines.Single(l => l.ItemId == itemA);
        var lineB = started.Value.Lines.Single(l => l.ItemId == itemB);
        Assert.True((await svc.RecordLineAsync(ctx, created.Value.CountId, lineA.LineId, 8m,
            "Two units missing at the shelf")).IsSuccess);
        Assert.True((await svc.RecordLineAsync(ctx, created.Value.CountId, lineB.LineId, 7m,
            "Two extra units found")).IsSuccess);

        var submitted = await svc.SubmitCountAsync(ctx, created.Value.CountId);
        Assert.True(submitted.IsSuccess, submitted.Error?.ToString());
        Assert.Equal("Review", submitted.Value.Status);
        Assert.Equal(-2m, submitted.Value.Lines.Single(l => l.ItemId == itemA).Variance);
        Assert.Equal(2m, submitted.Value.Lines.Single(l => l.ItemId == itemB).Variance);

        var approved = await svc.ApproveCountAsync(ctx, created.Value.CountId, "Reviewed by supervisor");
        Assert.True(approved.IsSuccess, approved.Error?.ToString());
        Assert.Equal("Completed", approved.Value.Status);
        Assert.All(approved.Value.Lines, l => Assert.NotNull(l.AdjustmentMovementId));

        var movements = scope.ServiceProvider.GetRequiredService<IStockMovementStore>();
        Assert.Equal(8m, await movements.OnHandAsync(orgId, itemA, locationId));
        Assert.Equal(7m, await movements.OnHandAsync(orgId, itemB, locationId));
        var adjustRows = await movements.ListAsync(orgId, itemA, locationId, null, null, "Adjust", 1, 50);
        var adjust = Assert.Single(adjustRows);
        Assert.Equal(-2m, adjust.Quantity);
        Assert.Contains(created.Value.CountId.ToString("N"), adjust.Reason);
    }

    [Fact]
    public async Task Blind_Count_Hides_Expected_Quantity_Until_Review()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "cntb", "cntb@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Blind Count Lab");
        var ctx = await CtxAsync(root, userId, orgId);
        var (itemA, _, locationId) = await SeedStockAsync(root, ctx, 4m, 0m);

        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<InventoryCountService>();
        var created = await svc.CreateCountAsync(ctx, locationId, itemA, null, true, "Blind spot check");
        Assert.True(created.IsSuccess, created.Error?.ToString());
        Assert.True(created.Value.ExpectedHidden);
        Assert.Null(created.Value.Lines.Single().ExpectedQuantity);
        Assert.Null(created.Value.Lines.Single().Variance);

        var started = await svc.StartCountAsync(ctx, created.Value.CountId);
        Assert.True(started.IsSuccess);
        Assert.True(started.Value.ExpectedHidden);
        Assert.Null(started.Value.Lines.Single().ExpectedQuantity);

        var line = started.Value.Lines.Single();
        var recorded = await svc.RecordLineAsync(ctx, created.Value.CountId, line.LineId, 3m,
            "One unit unaccounted");
        Assert.True(recorded.IsSuccess, recorded.Error?.ToString());
        var submitted = await svc.SubmitCountAsync(ctx, created.Value.CountId);
        Assert.True(submitted.IsSuccess, submitted.Error?.ToString());
        Assert.False(submitted.Value.ExpectedHidden);
        Assert.Equal(4m, submitted.Value.Lines.Single().ExpectedQuantity);
        Assert.Equal(-1m, submitted.Value.Lines.Single().Variance);
    }

    [Fact]
    public async Task Stale_Count_Is_Rejected_When_Stock_Moves_After_Snapshot()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "cnts", "cnts@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Stale Count Lab");
        var ctx = await CtxAsync(root, userId, orgId);
        var (itemA, _, locationId) = await SeedStockAsync(root, ctx, 10m, 0m);

        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<InventoryCountService>();
        var created = await svc.CreateCountAsync(ctx, locationId, itemA, null, false, null);
        Assert.True(created.IsSuccess);
        var started = await svc.StartCountAsync(ctx, created.Value.CountId);
        Assert.True(started.IsSuccess);
        var line = started.Value.Lines.Single();
        Assert.True((await svc.RecordLineAsync(ctx, created.Value.CountId, line.LineId, 9m,
            "Counted before delivery")).IsSuccess);
        Assert.True((await svc.SubmitCountAsync(ctx, created.Value.CountId)).IsSuccess);

        var inv = scope.ServiceProvider.GetRequiredService<InventoryService>();
        Assert.True((await inv.ReceiveAsync(ctx, itemA, locationId, 1m, null, null, null,
            null, "late delivery", null)).IsSuccess);

        var approve = await svc.ApproveCountAsync(ctx, created.Value.CountId, null);
        Assert.True(approve.IsFailure);
        Assert.Equal("conflict", approve.Error!.Code);
        var movements = scope.ServiceProvider.GetRequiredService<IStockMovementStore>();
        Assert.Equal(11m, await movements.OnHandAsync(orgId, itemA, locationId));
        var adjustRows = await movements.ListAsync(orgId, itemA, locationId, null, null, "Adjust", 1, 50);
        Assert.Empty(adjustRows);
        var stillReview = await svc.GetCountAsync(ctx, created.Value.CountId);
        Assert.Equal("Review", stillReview.Value.Status);
    }

    [Fact]
    public async Task Variance_Approval_Requires_A_Reason()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "cntr", "cntr@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Reason Count Lab");
        var ctx = await CtxAsync(root, userId, orgId);
        var (itemA, _, locationId) = await SeedStockAsync(root, ctx, 10m, 0m);

        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<InventoryCountService>();
        var created = await svc.CreateCountAsync(ctx, locationId, itemA, null, false, null);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        var started = await svc.StartCountAsync(ctx, created.Value.CountId);
        Assert.True(started.IsSuccess);
        var line = Assert.Single(started.Value.Lines);
        Assert.True((await svc.RecordLineAsync(ctx, created.Value.CountId, line.LineId, 8m, null)).IsSuccess);
        Assert.True((await svc.SubmitCountAsync(ctx, created.Value.CountId)).IsSuccess);

        // No line reason and no approval note: the variance cannot post an adjustment.
        var refused = await svc.ApproveCountAsync(ctx, created.Value.CountId, null);
        Assert.True(refused.IsFailure);
        Assert.Equal("validation", refused.Error!.Code);
        var stillReview = await svc.GetCountAsync(ctx, created.Value.CountId);
        Assert.Equal("Review", stillReview.Value.Status);

        // An approval note explains the variance and the single adjustment posts once.
        var approved = await svc.ApproveCountAsync(ctx, created.Value.CountId,
            "Two units found missing during recount");
        Assert.True(approved.IsSuccess, approved.Error?.ToString());
        Assert.Equal("Completed", approved.Value.Status);
        var movements = scope.ServiceProvider.GetRequiredService<IStockMovementStore>();
        var adjust = Assert.Single(await movements.ListAsync(orgId, itemA, locationId,
            null, null, "Adjust", 1, 50));
        Assert.Equal(-2m, adjust.Quantity);
        Assert.Contains("Two units found missing", adjust.Reason);
    }

    [Fact]
    public async Task Counts_Are_Tenant_Isolated()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userA = await SignupAsync(root, mail, "cntta", "cntta@lab.test");
        var orgA = await CreateOrgAsync(root, userA, "Count Tenant A");
        var ctxA = await CtxAsync(root, userA, orgA);
        var (_, _, locationA) = await SeedStockAsync(root, ctxA, 3m, 0m);
        Guid countId;
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<InventoryCountService>();
            var created = await svc.CreateCountAsync(ctxA, locationA, null, null, false, null);
            Assert.True(created.IsSuccess);
            countId = created.Value.CountId;
        }

        var userB = await SignupAsync(root, mail, "cnttb", "cnttb@lab.test");
        var orgB = await CreateOrgAsync(root, userB, "Count Tenant B");
        var ctxB = await CtxAsync(root, userB, orgB);
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<InventoryCountService>();
            Assert.Equal("not-found", (await svc.GetCountAsync(ctxB, countId)).Error!.Code);
            Assert.Equal("not-found", (await svc.CreateCountAsync(ctxB, locationA, null, null,
                false, null)).Error!.Code);
            var search = await svc.SearchCountsAsync(ctxB, null, null, 1, 50);
            Assert.True(search.IsSuccess);
            Assert.Equal(0, search.Value.Total);
        }
    }
}
