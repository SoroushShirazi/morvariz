// Batch77: new query contracts — order itemId filter, movement reservationId
// filter, item sort. Additive only; existing defaults unchanged.
// Synthetic fixtures; isolated Test DB.

using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Finance;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Inventory;
using DentalLab.Application.Procurement;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class Batch77InventoryTests : IClassFixture<TestDatabase>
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

    [Fact]
    public async Task Item_Search_Sorts_By_Name_Sku_And_Newest()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "sort77", "sort77@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Sort Lab 77");
        var ctx = await CtxAsync(root, ownerId, orgId);

        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<InventoryService>();
            Assert.True((await svc.CreateItemAsync(ctx, "ZC-1", "Zebra Crown", null, "General", "pc", null, null)).IsSuccess);
            Assert.True((await svc.CreateItemAsync(ctx, "AB-1", "Alpha Bridge", null, "General", "pc", null, null)).IsSuccess);

            var byName = await svc.SearchItemsAsync(ctx, null, null, null, 1, 50, default, "name");
            Assert.Equal("Alpha Bridge", byName.Value.Items[0].Name);

            var bySku = await svc.SearchItemsAsync(ctx, null, null, null, 1, 50, default, "sku");
            Assert.Equal("AB-1", bySku.Value.Items[0].Sku);

            var newest = await svc.SearchItemsAsync(ctx, null, null, null, 1, 50, default, "newest");
            Assert.Equal("Alpha Bridge", newest.Value.Items[0].Name);

            var legacy = await svc.SearchItemsAsync(ctx, null, null, null, 1, 50);
            Assert.Equal("AB-1", legacy.Value.Items[0].Sku);

            var bad = await svc.SearchItemsAsync(ctx, null, null, null, 1, 50, default, "price");
            Assert.Equal("validation", bad.Error!.Code);
        }
    }

    [Fact]
    public async Task Order_Search_Filters_By_Item_And_Movements_By_Reservation()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "trace77", "trace77@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Trace Lab 77");
        var ctx = await CtxAsync(root, ownerId, orgId);

        Guid itemA;
        Guid reservationId;
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var inv = sp.GetRequiredService<InventoryService>();
            var pro = sp.GetRequiredService<ProcurementService>();
            var a = await inv.CreateItemAsync(ctx, "TA-1", "Trace Item A", null, "General", "pc", null, null);
            var b = await inv.CreateItemAsync(ctx, "TB-1", "Trace Item B", null, "General", "pc", null, null);
            itemA = a.Value.ItemId;
            var loc = await inv.CreateLocationAsync(ctx, "Main");
            Assert.True(loc.IsSuccess, loc.Error?.ToString());
            Assert.True((await inv.OpenBalanceAsync(ctx, itemA, loc.Value.LocationId, 100m, null)).IsSuccess);

            var sup = await pro.CreateSupplierAsync(ctx, "Trace Supplier", null, null, null, null);
            var req = await pro.CreateRequestAsync(ctx, itemA, 10m, null);
            Assert.True((await pro.SubmitRequestAsync(ctx, req.Value.RequestId)).IsSuccess);
            Assert.True((await pro.ApproveRequestAsync(ctx, req.Value.RequestId, null)).IsSuccess);
            var order = await pro.CreateOrderAsync(ctx, sup.Value.SupplierId, req.Value.RequestId, null);
            Assert.True(order.IsSuccess);

            var ordersForA = await pro.SearchOrdersAsync(ctx, null, null, 1, 50, default, itemA);
            Assert.Single(ordersForA.Value.Items);
            var ordersForB = await pro.SearchOrdersAsync(ctx, null, null, 1, 50, default, b.Value.ItemId);
            Assert.Empty(ordersForB.Value.Items);

            var res = await inv.ReserveAsync(ctx, itemA,
                (await inv.ListLocationsAsync(ctx, null)).Value.Single(l => l.Name == "Main").LocationId,
                5m, null, null, null, null, null);
            Assert.True(res.IsSuccess, res.Error?.ToString());
            reservationId = res.Value.ReservationId;
        }

        using (var scope = root.CreateScope())
        {
            var inv = scope.ServiceProvider.GetRequiredService<InventoryService>();
            var byRes = await inv.ListMovementsAsync(ctx, null, null, null, null, null, 1, 50, default, reservationId);
            Assert.True(byRes.IsSuccess);
            Assert.All(byRes.Value.Items, m => Assert.Equal(reservationId, m.ReservationId));
            Assert.True(byRes.Value.Items.Count >= 1);

            var other = await inv.ListMovementsAsync(ctx, null, null, null, null, null, 1, 50, default, Guid.NewGuid());
            Assert.Empty(other.Value.Items);
        }
    }

    [Fact]
    public async Task New_Filters_Are_Blind_Cross_Org()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerA = await SignupAsync(root, mail, "bl77a", "bl77a@lab.test");
        var orgA = await CreateOrgAsync(root, ownerA, "Blind A 77");
        var ctxA = await CtxAsync(root, ownerA, orgA);
        var ownerB = await SignupAsync(root, mail, "bl77b", "bl77b@lab.test");
        var orgB = await CreateOrgAsync(root, ownerB, "Blind B 77");
        var ctxB = await CtxAsync(root, ownerB, orgB);

        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var inv = sp.GetRequiredService<InventoryService>();
            var pro = sp.GetRequiredService<ProcurementService>();
            var item = await inv.CreateItemAsync(ctxA, "SA-77", "Secret Alloy", null, "General", "pc", null, null);
            var sup = await pro.CreateSupplierAsync(ctxA, "Secret Supplier", null, null, null, null);
            var req = await pro.CreateRequestAsync(ctxA, item.Value.ItemId, 5m, null);
            Assert.True((await pro.SubmitRequestAsync(ctxA, req.Value.RequestId)).IsSuccess);

            var orders = await pro.SearchOrdersAsync(ctxB, null, null, 1, 50, default, item.Value.ItemId);
            Assert.True(orders.IsSuccess);
            Assert.Empty(orders.Value.Items);

            var moves = await inv.ListMovementsAsync(ctxB, item.Value.ItemId, null, null, null, null, 1, 50, default);
            Assert.Equal("not-found", moves.Error!.Code);
        }
    }
}
