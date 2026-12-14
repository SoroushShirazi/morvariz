// Phase 33 disposal acceptance: disposal is a ledger Waste movement, not a
// status-only edit. Partial disposal keeps the lot usable; full disposal marks
// it Disposed. Reserved stock cannot be disposed.

using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Inventory;
using DentalLab.Application.Inventory.Ports;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class InventoryDisposalTests : IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";

    private static (ServiceProvider Root, TestMailBox Mail) New()
    {
        var root = TestServices.Build(new TestOptions());
        return (root, root.GetRequiredService<TestMailBox>());
    }

    private sealed record DisposalSeed(MembershipContext Ctx, Guid OrgId, Guid ItemId, Guid LocationId, Guid LotId);

    private static async Task<DisposalSeed> SeedAsync(ServiceProvider root, TestMailBox mail,
        string suffix, decimal quantity = 10m)
    {
        using var scope = root.CreateScope();
        var auth = scope.ServiceProvider.GetRequiredService<AuthService>();
        var created = await auth.RegisterAsync(suffix, $"{suffix}@lab.test", Pw);
        Assert.True(created.IsSuccess);
        await auth.RequestEmailConfirmationAsync($"{suffix}@lab.test",
            (id, token) => mail.SendEmailConfirmAsync($"{suffix}@lab.test", id, token));
        Assert.True((await auth.ConfirmEmailAsync(created.Value, mail.GetToken("confirm", $"{suffix}@lab.test"))).IsSuccess);
        var org = await scope.ServiceProvider.GetRequiredService<OrganizationService>()
            .CreateAsync(created.Value, $"Disposal Lab {suffix}", "UTC");
        Assert.True(org.IsSuccess);
        var orgId = org.Value;
        var ms = scope.ServiceProvider.GetRequiredService<IMembershipStore>();
        var m = await ms.FindActiveAsync(created.Value, orgId);
        Assert.NotNull(m);
        var ctx = new MembershipContext(m!.UserId, m.MembershipId, m.OrgId, m.BranchId,
            await ms.IsOwnerAsync(m.MembershipId), await ms.GetPermissionsAsync(m.MembershipId), m.TokenVersion);

        var inv = scope.ServiceProvider.GetRequiredService<InventoryService>();
        var item = await inv.CreateItemAsync(ctx, $"DSP-{suffix}", "Disposable lot material", null,
            "Raw material", "pc", null, null, null, null, default, null, "Lot", false, false, "Active");
        Assert.True(item.IsSuccess, item.Error?.ToString());
        var itemId = item.Value.ItemId;
        var loc = await inv.CreateLocationFullAsync(ctx, $"Disposal rack {suffix}", null, null);
        Assert.True(loc.IsSuccess, loc.Error?.ToString());
        var locationId = loc.Value.LocationId;
        var intel = scope.ServiceProvider.GetRequiredService<InventoryIntelligenceService>();
        var received = await intel.ReceiveLotAsync(ctx, itemId, locationId, quantity, "pc",
            $"LOT-{suffix}", "SUP-LOT", "MFG-LOT", null, null, null, null, null, null,
            "disposal seed", null, null);
        Assert.True(received.IsSuccess, received.Error?.ToString());
        var lotId = received.Value.Lot.LotId;
        return new DisposalSeed(ctx, orgId, itemId, locationId, lotId);
    }

    [Fact]
    public async Task Partial_Disposal_Keeps_Lot_And_Full_Disposal_Marks_It_Disposed()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var (ctx, orgId, itemId, locationId, lotId) = await SeedAsync(root, mail, "dsp1");

        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<InventoryDisposalService>();
        var first = await svc.DisposeAsync(ctx, lotId, locationId, 4m, "pc",
            "Damaged during handling", "PROC-1", "Sealed package broken", null);
        Assert.True(first.IsSuccess, first.Error?.ToString());
        Assert.Equal(4m, first.Value.Quantity);
        Assert.NotNull(first.Value.MovementId);

        var intel = scope.ServiceProvider.GetRequiredService<InventoryIntelligenceService>();
        var afterPartial = await intel.GetLotAsync(ctx, lotId);
        Assert.True(afterPartial.IsSuccess);
        Assert.Equal("Accepted", afterPartial.Value.Status);
        Assert.Equal(6m, afterPartial.Value.OnHand);
        Assert.Single((await svc.ListByLotAsync(ctx, lotId)).Value);

        var second = await svc.DisposeAsync(ctx, lotId, locationId, 6m, "pc",
            "Remaining stock expired", "PROC-2", null, null);
        Assert.True(second.IsSuccess, second.Error?.ToString());
        var afterFull = await intel.GetLotAsync(ctx, lotId);
        Assert.Equal("Disposed", afterFull.Value.Status);
        Assert.Equal(0m, afterFull.Value.OnHand);
        Assert.Equal(2, (await svc.ListByLotAsync(ctx, lotId)).Value.Count);

        var movements = scope.ServiceProvider.GetRequiredService<IStockMovementStore>();
        var waste = await movements.ListAsync(orgId, itemId, locationId, null, null, "Waste", 1, 50);
        Assert.Equal(2, waste.Count);
        Assert.All(waste, m => Assert.True(m.Quantity < 0));
    }

    [Fact]
    public async Task Reserved_Stock_Cannot_Be_Disposed()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var (ctx, _, itemId, locationId, lotId) = await SeedAsync(root, mail, "dsp2");

        using var scope = root.CreateScope();
        var inv = scope.ServiceProvider.GetRequiredService<InventoryService>();
        var reserved = await inv.ReserveAsync(ctx, itemId, locationId, 4m, null, null,
            null, "disposal reservation", $"LOT-dsp2", null);
        Assert.True(reserved.IsSuccess, reserved.Error?.ToString());

        var svc = scope.ServiceProvider.GetRequiredService<InventoryDisposalService>();
        var blocked = await svc.DisposeAsync(ctx, lotId, locationId, 7m, "pc",
            "Attempt beyond unreserved stock", null, null, null);
        Assert.True(blocked.IsFailure);
        Assert.Equal("validation", blocked.Error!.Code);
        var allowed = await svc.DisposeAsync(ctx, lotId, locationId, 6m, "pc",
            "Dispose only unreserved stock", null, null, null);
        Assert.True(allowed.IsSuccess, allowed.Error?.ToString());
    }

    [Fact]
    public async Task Disposal_OpKey_Replay_Does_Not_Duplicate_The_Movement()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var (ctx, orgId, itemId, locationId, lotId) = await SeedAsync(root, mail, "dsp3", 5m);

        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<InventoryDisposalService>();
        var first = await svc.DisposeAsync(ctx, lotId, locationId, 2m, "pc",
            "Disposal for testing", "PROC-1", null, "dispose-op-1");
        Assert.True(first.IsSuccess, first.Error?.ToString());
        var replay = await svc.DisposeAsync(ctx, lotId, locationId, 2m, "pc",
            "Disposal for testing", "PROC-1", null, "dispose-op-1");
        Assert.True(replay.IsSuccess, replay.Error?.ToString());
        Assert.Equal(first.Value.DisposalId, replay.Value.DisposalId);
        var movements = scope.ServiceProvider.GetRequiredService<IStockMovementStore>();
        var waste = await movements.ListAsync(orgId, itemId, locationId, null, null, "Waste", 1, 50);
        Assert.Single(waste);
    }

    [Fact]
    public async Task Disposal_List_Is_Tenant_Isolated()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var (ctxA, _, _, locationA, lotA) = await SeedAsync(root, mail, "dsp4a");
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<InventoryDisposalService>();
            Assert.True((await svc.DisposeAsync(ctxA, lotA, locationA, 1m,
                "pc", "Authorized disposal", null, null, null)).IsSuccess);
        }

        using var scope2 = root.CreateScope();
        var auth = scope2.ServiceProvider.GetRequiredService<AuthService>();
        var org = scope2.ServiceProvider.GetRequiredService<OrganizationService>();
        var created = await auth.RegisterAsync("dsp4b", "dsp4b@lab.test", Pw);
        Assert.True(created.IsSuccess);
        await auth.RequestEmailConfirmationAsync("dsp4b@lab.test",
            (id, token) => mail.SendEmailConfirmAsync("dsp4b@lab.test", id, token));
        Assert.True((await auth.ConfirmEmailAsync(created.Value, mail.GetToken("confirm", "dsp4b@lab.test"))).IsSuccess);
        var orgB = await org.CreateAsync(created.Value, "Disposal Tenant B", "UTC");
        Assert.True(orgB.IsSuccess);
        var ms = scope2.ServiceProvider.GetRequiredService<IMembershipStore>();
        var m = await ms.FindActiveAsync(created.Value, orgB.Value);
        Assert.NotNull(m);
        var ctxB = new MembershipContext(m!.UserId, m.MembershipId, m.OrgId, m.BranchId,
            await ms.IsOwnerAsync(m.MembershipId), await ms.GetPermissionsAsync(m.MembershipId), m.TokenVersion);
        var svcB = scope2.ServiceProvider.GetRequiredService<InventoryDisposalService>();
        Assert.Equal("not-found", (await svcB.ListByLotAsync(ctxB, lotA)).Error!.Code);
    }

}
