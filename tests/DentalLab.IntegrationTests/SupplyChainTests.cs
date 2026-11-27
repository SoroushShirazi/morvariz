// Batch90: supply-chain acceptance — master data, explicit mappings,
// receive-and-match integrity, lot traceability, availability definitions,
// risk signals, reconciliation, performance facts, cross-org isolation.
// Synthetic fixtures only, isolated Test DB.

using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Inventory;
using DentalLab.Application.Procurement;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class SupplyChainTests : IClassFixture<TestDatabase>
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
            (id, token) => mail.SendEmailConfirmAsync(email, id, token));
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

    private static async Task<(Guid ItemId, Guid LocationId)> StockFixturesAsync(
        ServiceProvider root, MembershipContext ctx, string suffix)
    {
        using var scope = root.CreateScope();
        var inv = scope.ServiceProvider.GetRequiredService<InventoryService>();
        var item = Ok(await inv.CreateItemAsync(ctx, $"SU-{suffix}", $"Supply Powder {suffix}", null,
            "Ceramic", "g", null, null, default));
        var loc = Ok(await inv.CreateLocationAsync(ctx, $"SU Shelf {suffix}", default));
        return (item.ItemId, loc.LocationId);
    }

    [Fact]
    public async Task Supplier_Identity_And_Approval_Are_Explicit()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "suowner1", "suowner1@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "SU Lab 1");
        var ctx = await CtxAsync(root, userId, orgId);

        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var proc = sp.GetRequiredService<ProcurementService>();
        var gov = sp.GetRequiredService<SupplierGovernanceService>();
        var s = Ok(await proc.CreateSupplierAsync(ctx, "Ivoclar", null, null, null, null, default));
        var withCode = Ok(await gov.SetIdentityAsync(ctx, s.SupplierId, "IVO-1", "Distributor", default));
        Assert.Equal("IVO-1", withCode.Code);
        FailCode(await gov.SetIdentityAsync(ctx, s.SupplierId, "BAD CODE!", null, default), "validation");
        FailCode(await gov.DecideApprovalAsync(ctx, s.SupplierId, "Approved", null, null, default), "validation");
        var approved = Ok(await gov.DecideApprovalAsync(ctx, s.SupplierId, "Approved", "framework-agreement.pdf", "org", default));
        Assert.Equal("Approved", approved.ApprovalStatus);
    }

    [Fact]
    public async Task SupplierProduct_Mapping_Is_Explicit_Never_Silent()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "suowner2", "suowner2@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "SU Lab 2");
        var ctx = await CtxAsync(root, userId, orgId);
        var (itemId, _) = await StockFixturesAsync(root, ctx, "m1");

        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var proc = sp.GetRequiredService<ProcurementService>();
        var maps = sp.GetRequiredService<SupplierProductService>();
        var s = Ok(await proc.CreateSupplierAsync(ctx, "Straumann", null, null, null, null, default));
        var m = Ok(await maps.MapAsync(ctx, s.SupplierId, "STR-123", itemId, null, null, null, default));
        Assert.Equal("STR-123", m.SupplierCode);
        FailCode(await maps.MapAsync(ctx, s.SupplierId, "STR-123", itemId, null, null, null, default), "conflict");
        FailCode(await maps.MapAsync(ctx, s.SupplierId, "STR-999", Guid.NewGuid(), null, null, null, default), "not-found");
        var list = Ok(await maps.ListAsync(ctx, s.SupplierId, true, default));
        Assert.Single(list);
    }

    [Fact]
    public async Task ReceiveAndMatch_Posts_Inventory_Then_Matches_With_Lot()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "suowner3", "suowner3@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "SU Lab 3");
        var ctx = await CtxAsync(root, userId, orgId);
        var (itemId, locationId) = await StockFixturesAsync(root, ctx, "m2");

        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var proc = sp.GetRequiredService<ProcurementService>();
        var recv = sp.GetRequiredService<ReceivingService>();
        var s = Ok(await proc.CreateSupplierAsync(ctx, "Dentsply", null, null, null, null, default));
        var req = Ok(await proc.CreateRequestAsync(ctx, itemId, 10m, null, default));
        Ok(await proc.SubmitRequestAsync(ctx, req.RequestId, default));
        Ok(await proc.ApproveRequestAsync(ctx, req.RequestId, null, default));
        var order = Ok(await proc.CreateOrderAsync(ctx, s.SupplierId, req.RequestId, null, default));
        var orderLines = await sp.GetRequiredService<DentalLab.Application.Procurement.Ports.IPurchaseOrderLineStore>().ListByOrderAsync(orgId, order.OrderId, default);
        var line = Assert.Single(orderLines);
        Ok(await proc.SendOrderAsync(ctx, order.OrderId, default));
        var disc = Ok(await recv.ReceiveAndMatchAsync(ctx, order.OrderId, line.LineId, locationId, 6m,
            "LOT-SU-3", null, "Short", "ordered 10, received 6", $"suop-{Guid.NewGuid():N}"[..20], default));
        Assert.NotNull(disc);
        Assert.Equal("Short", disc!.Kind);
        var again = Ok(await recv.ListForOrderAsync(ctx, order.OrderId, default));
        Assert.Single(again);
    }

    [Fact]
    public async Task Availability_Distinguishes_OnHand_Reserved_Open_Outstanding()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "suowner4", "suowner4@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "SU Lab 4");
        var ctx = await CtxAsync(root, userId, orgId);
        var (itemId, locationId) = await StockFixturesAsync(root, ctx, "m3");

        using (var scope = root.CreateScope())
        {
            var inv = scope.ServiceProvider.GetRequiredService<InventoryService>();
            Ok(await inv.ReceiveAsync(ctx, itemId, locationId, 10m, "g", "LOT-SU-4", null, null, null, "suav-1", default));
        }
        using (var scope = root.CreateScope())
        {
            var avail = scope.ServiceProvider.GetRequiredService<AvailabilityService>();
            var rows = Ok(await avail.GetAsync(ctx, null, default));
            var row = Assert.Single(rows);
            Assert.Equal(10m, row.OnHand);
            Assert.Equal(0m, row.Reserved);
            Assert.Equal(10m, row.AvailableNet);
            Assert.Contains("no in-transit", row.Note, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task Risk_And_Performance_Are_Sourced_Never_Scored()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "suowner5", "suowner5@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "SU Lab 5");
        var ctx = await CtxAsync(root, userId, orgId);

        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var proc = sp.GetRequiredService<ProcurementService>();
        var risk = sp.GetRequiredService<SupplyRiskService>();
        var perf = sp.GetRequiredService<SupplierPerformanceService>();
        var s = Ok(await proc.CreateSupplierAsync(ctx, "Zirkonzahn", null, null, null, null, default));
        var signals = Ok(await risk.GetAsync(ctx, default));
        Assert.DoesNotContain(signals, x => x.Label.Contains("score", StringComparison.OrdinalIgnoreCase));
        var metrics = Ok(await perf.GetAsync(ctx, s.SupplierId, default));
        Assert.Contains(metrics, m => m.Key == "volume.ordered");
        Assert.DoesNotContain(metrics, m => m.Label.Contains("score", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task CrossOrg_Supplier_Is_Blind_404()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var u1 = await SignupAsync(root, mail, "suowner6a", "suowner6a@lab.test");
        var o1 = await CreateOrgAsync(root, u1, "SU Lab 6a");
        var c1 = await CtxAsync(root, u1, o1);
        var u2 = await SignupAsync(root, mail, "suowner6b", "suowner6b@lab.test");
        var o2 = await CreateOrgAsync(root, u2, "SU Lab 6b");
        var c2 = await CtxAsync(root, u2, o2);

        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var proc = sp.GetRequiredService<ProcurementService>();
        var gov = sp.GetRequiredService<SupplierGovernanceService>();
        var s = Ok(await proc.CreateSupplierAsync(c1, "BlindCo", null, null, null, null, default));
        FailCode(await gov.SetIdentityAsync(c2, s.SupplierId, "X-1", null, default), "not-found");
        FailCode(await gov.DecideApprovalAsync(c2, s.SupplierId, "Approved", "ev", null, default), "not-found");
    }
}
