// G30 service-level acceptance: supplier intelligence aggregates persisted
// purchase rows into counted facts (no scores) — order counts, fill
// quantities, spend per currency, receipts/discrepancies, warnings, recents.
// Permission-gated and tenant-isolated.

using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Inventory;
using DentalLab.Application.Procurement;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class SupplierIntelTests : IClassFixture<TestDatabase>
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

    private static void FailCode<T>(DentalLab.Domain.Common.Result<T> r, string code)
    {
        Assert.True(r.IsFailure, "expected failure, got success");
        Assert.Equal(code, r.Error!.Code);
    }

    [Fact]
    public async Task Intel_Aggregates_Real_Rows_With_Counts_Only()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "intelowner", "intelowner@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Intel Lab");
        var ctx = await CtxAsync(root, userId, orgId);

        Guid supId;
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var pro = sp.GetRequiredService<ProcurementService>();
            var inv = sp.GetRequiredService<InventoryService>();
            supId = Ok(await pro.CreateSupplierAsync(ctx, "Intel Supplies", null, null, null, null, default)).SupplierId;
            var (itemId, locId) = await StockAsync(inv, ctx, "i1");

            // Order 1: sent, 100 ordered at 2.5 USD, 60 received, then closed short.
            var o1 = Ok(await pro.CreateOrderAsync(ctx, supId, null, null, default));
            var l1 = Ok(await pro.AddLineAsync(ctx, o1.OrderId, itemId, 100m, 2.5m, "USD", default));
            Ok(await pro.SendOrderAsync(ctx, o1.OrderId, default));
            var receipt = Ok(await inv.ReceiveAsync(ctx, itemId, locId, 60m, "g", "LOT-I1", null, null, o1.OrderNumber, null, default));
            Ok(await pro.MatchReceiptAsync(ctx, o1.OrderId, l1.LineId, receipt.MovementId, "box dented", default));
            Ok(await pro.CloseOrderAsync(ctx, o1.OrderId, default));

            // Order 2: stays in Draft (counts, contributes nothing received).
            var o2 = Ok(await pro.CreateOrderAsync(ctx, supId, null, null, default));
            Ok(await pro.AddLineAsync(ctx, o2.OrderId, itemId, 10m, null, null, default));
        }

        async Task<SupplierIntel> Intel()
        {
            using var scope = root.CreateScope();
            return Ok(await scope.ServiceProvider.GetRequiredService<SupplierIntelService>().IntelAsync(ctx, supId));
        }

        var intel = await Intel();
        Assert.Equal(supId, intel.SupplierId);
        Assert.Equal("Intel Supplies", intel.SupplierName);
        Assert.Equal(2, intel.Orders.Total);
        Assert.Equal(1, intel.Orders.Draft);
        Assert.Equal(1, intel.Orders.Closed);
        Assert.Equal(0, intel.Orders.Cancelled);
        Assert.Equal(110m, intel.QuantityOrdered);
        Assert.Equal(60m, intel.QuantityReceived);
        var usd = Assert.Single(intel.Spend);
        Assert.Equal("USD", usd.Currency);
        Assert.Equal(250m, usd.OrderedValue);
        Assert.Equal(150m, usd.ReceivedValue);
        Assert.Equal(1, intel.ReceiptCount);
        Assert.Equal(1, intel.DiscrepancyCount);
        Assert.Equal(2, intel.RecentOrders.Count);
        Assert.Contains(intel.Warnings, w => w.Key == "receipt-discrepancies" && w.Count == 1);
        Assert.Contains(intel.Warnings, w => w.Key == "closed-short" && w.Count == 1);
        Assert.False(intel.Truncated);
        // No scores anywhere in the payload.
        var json = System.Text.Json.JsonSerializer.Serialize(intel);
        Assert.DoesNotContain("score", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("rating", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Intel_Is_Permission_Gated_And_Tenant_Isolated()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "intelowner2", "intelowner2@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Intel Lab 2");
        var ctx = await CtxAsync(root, userId, orgId);
        Guid supId;
        using (var scope = root.CreateScope())
            supId = Ok(await scope.ServiceProvider.GetRequiredService<ProcurementService>()
                .CreateSupplierAsync(ctx, "Intel Supplies 2", null, null, null, null, default)).SupplierId;

        SupplierIntelService Svc()
        {
            var scope = root.CreateScope();
            return scope.ServiceProvider.GetRequiredService<SupplierIntelService>();
        }

        var bare = ctx with { IsOwner = false, Permissions = ["users.read"] };
        FailCode(await Svc().IntelAsync(bare, supId), "forbidden");
        FailCode(await Svc().IntelAsync(ctx, Guid.NewGuid()), "not-found");

        var userB = await SignupAsync(root, mail, "intelowner2b", "intelowner2b@lab.test");
        var orgB = await CreateOrgAsync(root, userB, "Intel Lab 2B");
        var ctxB = await CtxAsync(root, userB, orgB);
        FailCode(await Svc().IntelAsync(ctxB, supId), "not-found");
    }

    private static async Task<(Guid ItemId, Guid LocationId)> StockAsync(
        InventoryService inv, MembershipContext ctx, string suffix)
    {
        var item = await inv.CreateItemAsync(ctx, $"IN-{suffix}", $"Intel Powder {suffix}", null,
            "Ceramic", "g", null, null);
        Assert.True(item.IsSuccess, item.Error?.ToString());
        var loc = await inv.CreateLocationAsync(ctx, $"Intel Shelf {suffix}");
        Assert.True(loc.IsSuccess, loc.Error?.ToString());
        return (item.Value.ItemId, loc.Value.LocationId);
    }
}
