// G27 service-level acceptance: suppliers, request approval flow, orders from
// approved requests and direct, lines, receipt matching WITHOUT double
// counting, over-receive guards, idempotent re-match, tenant isolation,
// permissions, audit.

using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Inventory;
using DentalLab.Application.Procurement;
using DentalLab.Infrastructure.Persistence;
using DentalLab.Infrastructure.Processing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class ProcurementTests : IClassFixture<TestDatabase>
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

    private static ProcurementService Pro(ServiceProvider root)
    {
        var scope = root.CreateScope();
        return scope.ServiceProvider.GetRequiredService<ProcurementService>();
    }

    private static async Task<(Guid ItemId, Guid LocationId)> StockFixturesAsync(
        ServiceProvider root, MembershipContext ctx, string suffix)
    {
        using var scope = root.CreateScope();
        var inv = scope.ServiceProvider.GetRequiredService<InventoryService>();
        var item = await inv.CreateItemAsync(ctx, $"PO-{suffix}", $"PO Powder {suffix}", null,
            "Ceramic", "g", null, null);
        Assert.True(item.IsSuccess, item.Error?.ToString());
        var loc = await inv.CreateLocationAsync(ctx, $"PO Shelf {suffix}");
        Assert.True(loc.IsSuccess, loc.Error?.ToString());
        return (item.Value.ItemId, loc.Value.LocationId);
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
    public async Task Supplier_Crud_And_Open_Order_Guard()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "poowner1", "poowner1@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "PO Lab 1");
        var ctx = await CtxAsync(root, userId, orgId);
        var svc = Pro(root);

        var s = Ok(await svc.CreateSupplierAsync(ctx, "Ivoclar", "Sales", "sales@ivoclar.test", "+100", "Schaan", default));
        Assert.True(s.IsActive);
        FailCode(await svc.CreateSupplierAsync(ctx, "Ivoclar", null, null, null, null, default), "conflict");
        FailCode(await svc.CreateSupplierAsync(ctx, "Bad", null, "not-an-email", null, null, default), "validation");
        var updated = Ok(await svc.UpdateSupplierAsync(ctx, s.SupplierId, "Ivoclar AG", null, null, null, null, default));
        Assert.Equal("Ivoclar AG", updated.Name);

        var found = Ok(await svc.SearchSuppliersAsync(ctx, "Ivoclar", false, 1, 50, default));
        Assert.Equal(1, found.Total);

        // Deactivation refused while a live order references the supplier.
        var (itemId, _) = await StockFixturesAsync(root, ctx, "g1");
        var req = Ok(await svc.CreateRequestAsync(ctx, itemId, 10m, null, default));
        Ok(await svc.SubmitRequestAsync(ctx, req.RequestId, default));
        Ok(await svc.ApproveRequestAsync(ctx, req.RequestId, null, default));
        var order = Ok(await svc.CreateOrderAsync(ctx, s.SupplierId, req.RequestId, null, default));
        FailCode(await svc.DeactivateSupplierAsync(ctx, s.SupplierId, default), "conflict");
        Ok(await svc.CancelOrderAsync(ctx, order.OrderId, null, default));
        var deactivated = Ok(await svc.DeactivateSupplierAsync(ctx, s.SupplierId, default));
        Assert.False(deactivated.IsActive);
        // Retired suppliers take no new orders.
        FailCode(await svc.CreateOrderAsync(ctx, s.SupplierId, null, null, default), "conflict");
    }

    [Fact]
    public async Task Request_Lifecycle_With_Approval_Gates()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "poowner2", "poowner2@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "PO Lab 2");
        var ctx = await CtxAsync(root, userId, orgId);
        var svc = Pro(root);
        var (itemId, _) = await StockFixturesAsync(root, ctx, "g2");

        FailCode(await svc.CreateRequestAsync(ctx, itemId, 0m, null, default), "validation");
        var req = Ok(await svc.CreateRequestAsync(ctx, itemId, 25m, "Low on powder", default));
        Assert.Equal("Draft", req.Status);
        // Draft cannot be approved directly; submit first.
        FailCode(await svc.ApproveRequestAsync(ctx, req.RequestId, null, default), "conflict");
        Ok(await svc.SubmitRequestAsync(ctx, req.RequestId, default));
        // Idempotent repeat.
        var resub = Ok(await svc.SubmitRequestAsync(ctx, req.RequestId, default));
        Assert.Equal("Submitted", resub.Status);
        FailCode(await svc.RejectRequestAsync(ctx, req.RequestId, "no", default), "validation");
        var rejected = Ok(await svc.RejectRequestAsync(ctx, req.RequestId, "Budget frozen this month", default));
        Assert.Equal("Rejected", rejected.Status);
        Assert.Equal("Budget frozen this month", rejected.ReviewNote);
        // Terminal rejections cannot approve or order.
        FailCode(await svc.ApproveRequestAsync(ctx, rejected.RequestId, null, default), "conflict");
        FailCode(await svc.CreateOrderAsync(ctx,
            Ok(await svc.CreateSupplierAsync(ctx, "Sup2", null, null, null, null, default)).SupplierId,
            rejected.RequestId, null, default), "conflict");

        var req2 = Ok(await svc.CreateRequestAsync(ctx, itemId, 5m, null, default));
        Ok(await svc.SubmitRequestAsync(ctx, req2.RequestId, default));
        var approved = Ok(await svc.ApproveRequestAsync(ctx, req2.RequestId, "OK", default));
        Assert.Equal("Approved", approved.Status);
        // One order per request.
        var sup = Ok(await svc.CreateSupplierAsync(ctx, "Sup2b", null, null, null, null, default));
        Ok(await svc.CreateOrderAsync(ctx, sup.SupplierId, req2.RequestId, null, default));
        FailCode(await svc.CreateOrderAsync(ctx, sup.SupplierId, req2.RequestId, null, default), "conflict");
    }

    [Fact]
    public async Task Order_Flow_Lines_Receipt_Matching_Without_Double_Count()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "poowner3", "poowner3@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "PO Lab 3");
        var ctx = await CtxAsync(root, userId, orgId);
        var svc = Pro(root);
        var (itemId, locId) = await StockFixturesAsync(root, ctx, "g3");
        var sup = Ok(await svc.CreateSupplierAsync(ctx, "Sup3", null, null, null, null, default));

        // Direct order (no request) with a manual line.
        var order = Ok(await svc.CreateOrderAsync(ctx, sup.SupplierId, null, "Urgent", default));
        Assert.Equal("Draft", order.Status);
        FailCode(await svc.SendOrderAsync(ctx, order.OrderId, default), "validation");
        var line = Ok(await svc.AddLineAsync(ctx, order.OrderId, itemId, 100m, 2.5m, "USD", default));
        Assert.Equal(0m, line.QuantityReceived);
        FailCode(await svc.AddLineAsync(ctx, order.OrderId, itemId, 10m, 1m, null, default), "validation");
        var sent = Ok(await svc.SendOrderAsync(ctx, order.OrderId, default));
        Assert.Equal("Sent", sent.Status);
        FailCode(await svc.AddLineAsync(ctx, order.OrderId, itemId, 1m, null, null, default), "conflict");

        // Physical receipt posts stock exactly once through the inventory path.
        decimal balanceBefore;
        using (var scope = root.CreateScope())
        {
            var inv = scope.ServiceProvider.GetRequiredService<InventoryService>();
            var balances = Ok(await inv.BalancesAsync(ctx, itemId, locId, default));
            balanceBefore = balances.Count == 0 ? 0m : balances[0].Available;
            var receipt = await inv.ReceiveAsync(ctx, itemId, locId, 60m, "g", "LOT-1", null, null, order.OrderNumber, null, default);
            Assert.True(receipt.IsSuccess, receipt.Error?.ToString());
            var movementId = receipt.Value.MovementId;

            // Matching links the movement; stock does not move again.
            var matched = Ok(await svc.MatchReceiptAsync(ctx, order.OrderId, line.LineId, movementId, null, default));
            Assert.Equal("PartiallyReceived", matched.Status);
            var matchedLine = Assert.Single(matched.Lines, l => l.LineId == line.LineId);
            Assert.Equal(60m, matchedLine.QuantityReceived);

            // Re-matching the same movement is idempotent, never double-applied.
            var rematch = Ok(await svc.MatchReceiptAsync(ctx, order.OrderId, line.LineId, movementId, null, default));
            var rematchLine = Assert.Single(rematch.Lines, l => l.LineId == line.LineId);
            Assert.Equal(60m, rematchLine.QuantityReceived);

            var balancesAfter = Ok(await inv.BalancesAsync(ctx, itemId, locId, default));
            Assert.Equal(balanceBefore + 60m, balancesAfter[0].Available);
        }

        // Over-receiving is rejected against remaining quantity.
        using (var scope = root.CreateScope())
        {
            var inv = scope.ServiceProvider.GetRequiredService<InventoryService>();
            var over = await inv.ReceiveAsync(ctx, itemId, locId, 50m, "g", null, null, null, "OVER", null, default);
            Assert.True(over.IsSuccess, over.Error?.ToString());
            FailCode(await svc.MatchReceiptAsync(ctx, order.OrderId, line.LineId, over.Value.MovementId, null, default), "validation");
        }

        // Non-receipt movements and foreign items cannot match.
        using (var scope = root.CreateScope())
        {
            var inv = scope.ServiceProvider.GetRequiredService<InventoryService>();
            var other = Ok(await inv.CreateItemAsync(ctx, "PO-OTHER", "Other", null, "Ceramic", "g", null, null, default));
            var loc2 = Ok(await inv.CreateLocationAsync(ctx, "PO Shelf B"));
            var adj = await inv.AdjustAsync(ctx, itemId, locId, 1m, "count correction", null, default);
            Assert.True(adj.IsSuccess, adj.Error?.ToString());
            FailCode(await svc.MatchReceiptAsync(ctx, order.OrderId, line.LineId, adj.Value.MovementId, null, default), "validation");
        }

        // Finish the order: remaining 40 received + matched, then closed.
        using (var scope = root.CreateScope())
        {
            var inv = scope.ServiceProvider.GetRequiredService<InventoryService>();
            var rest = await inv.ReceiveAsync(ctx, itemId, locId, 40m, "g", null, null, null, "REST", null, default);
            Assert.True(rest.IsSuccess, rest.Error?.ToString());
            var done = Ok(await svc.MatchReceiptAsync(ctx, order.OrderId, line.LineId, rest.Value.MovementId, "40/40, box slightly dented", default));
            Assert.Equal("Received", done.Status);
            var closed = Ok(await svc.CloseOrderAsync(ctx, order.OrderId, default));
            Assert.Equal("Closed", closed.Status);
            FailCode(await svc.MatchReceiptAsync(ctx, order.OrderId, line.LineId, rest.Value.MovementId, null, default), "conflict");
        }
    }

    [Fact]
    public async Task Tenant_Isolation_Permissions_And_Audit_Hold()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userA = await SignupAsync(root, mail, "poowner4a", "poowner4a@lab.test");
        var orgA = await CreateOrgAsync(root, userA, "PO Lab 4A");
        var ctxA = await CtxAsync(root, userA, orgA);
        var userB = await SignupAsync(root, mail, "poowner4b", "poowner4b@lab.test");
        var orgB = await CreateOrgAsync(root, userB, "PO Lab 4B");
        var ctxB = await CtxAsync(root, userB, orgB);
        var svc = Pro(root);
        var sup = Ok(await svc.CreateSupplierAsync(ctxA, "Sup4", null, null, null, null, default));

        // Same name in another org is independent (isolation is by org, not name).
        var supB = Ok(await svc.CreateSupplierAsync(ctxB, "Sup4", null, null, null, null, default));
        Assert.NotEqual(sup.SupplierId, supB.SupplierId);
        var searchB = Ok(await svc.SearchSuppliersAsync(ctxB, "Sup4", false, 1, 50, default));
        Assert.Equal(1, searchB.Total);
        var other = await SignupAsync(root, mail, "poowner4c", "poowner4c@lab.test");
        var orgC = await CreateOrgAsync(root, other, "PO Lab 4C");
        var ctxC = await CtxAsync(root, other, orgC);
        FailCode(await svc.UpdateSupplierAsync(ctxC, sup.SupplierId, "X", null, null, null, null, default), "not-found");

        var pleb = ctxA with { IsOwner = false, Permissions = ["users.read"] };
        FailCode(await svc.CreateSupplierAsync(pleb, "SupP", null, null, null, null, default), "forbidden");
        FailCode(await svc.SearchSuppliersAsync(pleb, null, false, 1, 50, default), "forbidden");

        using (var scope = root.CreateScope())
            await scope.ServiceProvider.GetRequiredService<DentalLab.Infrastructure.Processing.OutboxRelay>()
                .DispatchDueBatchAsync(CancellationToken.None);
        using (var scope = root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var actions = await db.AuditEvents.IgnoreQueryFilters()
                .Where(a => a.TenantId == orgA && a.ResourceKind == "supplier")
                .Select(a => a.Action).ToListAsync();
            Assert.Contains("supplier.created", actions);
        }
    }
}
