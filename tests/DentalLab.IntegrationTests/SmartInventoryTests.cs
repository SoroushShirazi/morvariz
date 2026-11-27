// Phase 33 acceptance: lot provenance, inspection, issue/custody, return/waste,
// conversion, traceability, quality hold and tenant isolation on the isolated DB.

using DentalLab.Application.Inventory;
using DentalLab.Application.Inventory.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Quality;
using DentalLab.Application.Quality.Ports;
using DentalLab.Domain.Quality;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class SmartInventoryTests : IClassFixture<TestDatabase>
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

    [Fact]
    public async Task Lot_Receipt_Inspection_Issue_Consumption_Return_Waste_And_Trace()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "inv33a", "inv33a@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Inventory 33 Lab");
        var ctx = await CtxAsync(root, userId, orgId);
        Guid itemId, locationId, lotId;
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<InventoryService>();
            var item = await svc.CreateItemAsync(ctx, "ZIR-33", "Zirconia disc", null, "Raw material",
                "pc", null, 5, null, null, default, null, "Lot", false, true, "Active");
            Assert.True(item.IsSuccess, item.Error?.ToString());
            itemId = item.Value.ItemId;
            var location = await svc.CreateLocationFullAsync(ctx, "Main rack", "RACK-33", null);
            Assert.True(location.IsSuccess, location.Error?.ToString());
            locationId = location.Value.LocationId;
        }

        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<InventoryIntelligenceService>();
            var received = await svc.ReceiveLotAsync(ctx, itemId, locationId, 10, "pc", "LOT-33-1",
                "SUP-LOT-1", "MFG-LOT-1", null, null, null, null, null, null,
                "PO-REF-1", "Synthetic discovery/acceptance", null);
            Assert.True(received.IsSuccess, received.Error?.ToString());
            lotId = received.Value.Lot.LotId;
            Assert.Equal("AwaitingInspection", received.Value.Lot.Status);

            var pendingIssue = await svc.IssueMaterialAsync(ctx, itemId, locationId, 4, "pc", lotId,
                null, null, null, "ISSUE-PENDING", null, null);
            Assert.True(pendingIssue.IsFailure);
            Assert.Equal("conflict", pendingIssue.Error!.Code);

            var accepted = await svc.AcceptLotAsync(ctx, lotId, "Certificate checked against supplier lot");
            Assert.True(accepted.IsSuccess, accepted.Error?.ToString());
            Assert.Equal("Accepted", accepted.Value.Status);

            var issue = await svc.IssueMaterialAsync(ctx, itemId, locationId, 4, "pc", lotId,
                null, null, null, "ISSUE-33-1", "Manual production issue", null);
            Assert.True(issue.IsSuccess, issue.Error?.ToString());
            Assert.Equal(4, issue.Value.Quantity);
            Assert.Equal("Issued", issue.Value.Status);

            var consumed = await svc.RecordIssueConsumptionAsync(ctx, issue.Value.IssueId, 2.5m,
                "pc", "Actual use recorded by authorized manual workflow", null);
            Assert.True(consumed.IsSuccess, consumed.Error?.ToString());
            Assert.Equal(2.5m, consumed.Value.ConsumedQuantity);

            var returned = await svc.RecordIssueReturnAsync(ctx, issue.Value.IssueId, 1, "pc",
                "ReturnToStock", locationId, "Unused material returned", "Sealed package", null);
            Assert.True(returned.IsSuccess, returned.Error?.ToString());
            Assert.Equal(1, returned.Value.ReturnedQuantity);

            var wasted = await svc.RecordIssueWasteAsync(ctx, issue.Value.IssueId, 0.5m, "pc",
                "Cutting waste", "Process scrap", null);
            Assert.True(wasted.IsSuccess, wasted.Error?.ToString());
            Assert.Equal(0.5m, wasted.Value.WastedQuantity);
            Assert.Equal(0, wasted.Value.RemainingQuantity);
            Assert.Equal("Closed", wasted.Value.Status);

            var lot = await svc.GetLotAsync(ctx, lotId);
            Assert.True(lot.IsSuccess, lot.Error?.ToString());
            Assert.Equal(7, lot.Value.OnHand);
            Assert.Equal(7, lot.Value.Available);

            var forward = await svc.TraceForwardAsync(ctx, lotId);
            Assert.True(forward.IsSuccess, forward.Error?.ToString());
            Assert.Single(forward.Value.Issues);
            Assert.Contains(forward.Value.CompletenessNotes, n => n.Contains("not proof", StringComparison.OrdinalIgnoreCase));
            var backward = await svc.TraceBackwardAsync(ctx, lotId);
            Assert.True(backward.IsSuccess);
            Assert.Single(backward.Value.Receipts);
            Assert.NotEmpty(backward.Value.CompletenessNotes);
        }
    }

    [Fact]
    public async Task Quarantine_Requires_Quality_Release_And_Blocks_Issue()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "inv33q", "inv33q@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Inventory Quality Lab");
        var ctx = await CtxAsync(root, userId, orgId);
        Guid itemId, locationId, lotId;
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<InventoryService>();
            itemId = (await svc.CreateItemAsync(ctx, "RES-33", "Printing resin", null, "Consumable",
                "ml", null, null, null, null, default, null, "Lot", false, true, "Active")).Value.ItemId;
            locationId = (await svc.CreateLocationFullAsync(ctx, "Resin shelf", "RES-SHELF", null)).Value.LocationId;
        }
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<InventoryIntelligenceService>();
            var received = await svc.ReceiveLotAsync(ctx, itemId, locationId, 500, "ml", "RES-LOT-1",
                null, null, null, null, null, null, null, null, null, "quality test", null);
            Assert.True(received.IsSuccess, received.Error?.ToString());
            lotId = received.Value.Lot.LotId;
            Assert.True((await svc.AcceptLotAsync(ctx, lotId, "accept before quarantine")).IsSuccess);
            var quarantined = await svc.QuarantineLotAsync(ctx, lotId, "Supplier certificate discrepancy");
            Assert.True(quarantined.IsSuccess, quarantined.Error?.ToString());
            Assert.True(quarantined.Value.HasActiveQualityHold);
            Assert.Equal(0, quarantined.Value.Available);

            var issue = await svc.IssueMaterialAsync(ctx, itemId, locationId, 10, "ml", lotId,
                null, null, null, "Q-ISSUE", null, null);
            Assert.Equal("conflict", issue.Error!.Code);

            // Quarantined stock is physically present but not available: balances must
            // report 0 available and a reservation must be refused.
            var inv = scope.ServiceProvider.GetRequiredService<InventoryService>();
            var balances = await inv.BalancesAsync(ctx, itemId, locationId);
            Assert.True(balances.IsSuccess, balances.Error?.ToString());
            var balance = Assert.Single(balances.Value);
            Assert.Equal(500m, balance.OnHand);
            Assert.Equal(0m, balance.Available);
            var reserveBlocked = await inv.ReserveAsync(ctx, itemId, locationId, 10, null, null,
                null, null, "RES-LOT-1");
            Assert.True(reserveBlocked.IsFailure);
            Assert.Equal("conflict", reserveBlocked.Error!.Code);

            var holds = scope.ServiceProvider.GetRequiredService<IQualityHoldStore>();
            var active = await holds.ListActiveForScopeAsync(orgId, HoldScopeKind.InventoryLot, lotId);
            Assert.Single(active);
            var quality = scope.ServiceProvider.GetRequiredService<QualityHoldService>();
            var releasedHold = await quality.ReleaseAsync(ctx, active[0].HoldId, "Quality review completed");
            Assert.True(releasedHold.IsSuccess, releasedHold.Error?.ToString());

            var releasedLot = await svc.ReleaseLotAsync(ctx, lotId, "Quality review completed");
            Assert.True(releasedLot.IsSuccess, releasedLot.Error?.ToString());
            Assert.Equal("Accepted", releasedLot.Value.Status);
            Assert.True(releasedLot.Value.Available > 0);
        }
    }

    [Fact]
    public async Task Unit_Conversion_Is_Explicit_And_Base_Quantity_Is_Authoritative()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "inv33u", "inv33u@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Inventory Unit Lab");
        var ctx = await CtxAsync(root, userId, orgId);
        Guid itemId, locationId;
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<InventoryService>();
            itemId = (await svc.CreateItemAsync(ctx, "BUR-33", "Milling bur", null, "Consumable",
                "pc", null, null, null, null, default, null, "Lot", false, false, "Active")).Value.ItemId;
            locationId = (await svc.CreateLocationFullAsync(ctx, "Bur drawer", "BUR-1", null)).Value.LocationId;
        }
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<InventoryIntelligenceService>();
            var conversion = await svc.CreateConversionAsync(ctx, itemId, "box", "pc", 100,
                DateOnly.FromDateTime(DateTime.UtcNow), null, "Supplier box of 100", true);
            Assert.True(conversion.IsSuccess, conversion.Error?.ToString());
            var received = await svc.ReceiveLotAsync(ctx, itemId, locationId, 2, "box", "BUR-LOT-1",
                null, null, null, null, null, null, null, null, null, "conversion test", null);
            Assert.True(received.IsSuccess, received.Error?.ToString());
            Assert.Equal(200, received.Value.Lot.OnHand); // entered 2 box; ledger stores the 200 pc base quantity

            var invalid = await svc.CreateConversionAsync(ctx, itemId, "kg", "pc", 5,
                DateOnly.FromDateTime(DateTime.UtcNow), null, null, true);
            Assert.True(invalid.IsFailure);
            Assert.Equal("validation", invalid.Error!.Code);
        }
    }

    [Fact]
    public async Task Reservation_Can_Be_Fulfilled_By_Issue_Without_Becoming_Actual_Consumption()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "inv33r", "inv33r@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Inventory Reservation Lab");
        var ctx = await CtxAsync(root, userId, orgId);
        Guid itemId, locationId, lotId, reservationId, issueId;
        using (var scope = root.CreateScope())
        {
            var inv = scope.ServiceProvider.GetRequiredService<InventoryService>();
            var intel = scope.ServiceProvider.GetRequiredService<InventoryIntelligenceService>();
            itemId = (await inv.CreateItemAsync(ctx, "WAX-33", "Wax block", null, "Raw material",
                "pc", null, null, null, null, default, null, "Lot", false, false, "Active")).Value.ItemId;
            locationId = (await inv.CreateLocationFullAsync(ctx, "Wax bin", "WAX-1", null)).Value.LocationId;
            lotId = (await intel.ReceiveLotAsync(ctx, itemId, locationId, 10, "pc", "WAX-LOT-1",
                null, null, null, null, null, null, null, null, null, null, null)).Value.Lot.LotId;
            var reservation = await inv.ReserveAsync(ctx, itemId, locationId, 6, null, null,
                "reserve-33", null, "WAX-LOT-1", null);
            Assert.True(reservation.IsSuccess, reservation.Error?.ToString());
            reservationId = reservation.Value.ReservationId;

            var issue = await intel.IssueMaterialAsync(ctx, itemId, locationId, 6, "pc", null,
                null, null, reservationId, "reservation issue", null, null);
            Assert.True(issue.IsSuccess, issue.Error?.ToString());
            issueId = issue.Value.IssueId;
            Assert.Equal(6, issue.Value.Quantity);
            Assert.Equal(6, issue.Value.RemainingQuantity); // physically issued; not yet actual consumption
            var reservationAfter = await inv.GetReservationAsync(ctx, reservationId);
            Assert.Equal("Fulfilled", reservationAfter.Value.Status);

            var consumed = await intel.RecordIssueConsumptionAsync(ctx, issueId, 2, "pc",
                "actual consumption after issue", null);
            Assert.True(consumed.IsSuccess, consumed.Error?.ToString());
            Assert.Equal(2, consumed.Value.ConsumedQuantity);
            var lot = await intel.GetLotAsync(ctx, lotId);
            Assert.Equal(4, lot.Value.OnHand);
        }
    }

    [Fact]
    public async Task Tenant_Isolation_For_Lots_And_Issues()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userA = await SignupAsync(root, mail, "inv33ta", "inv33ta@lab.test");
        var orgA = await CreateOrgAsync(root, userA, "Inventory Tenant A");
        var ctxA = await CtxAsync(root, userA, orgA);
        var userB = await SignupAsync(root, mail, "inv33tb", "inv33tb@lab.test");
        var orgB = await CreateOrgAsync(root, userB, "Inventory Tenant B");
        var ctxB = await CtxAsync(root, userB, orgB);
        Guid itemId, locationId, lotId;
        using (var scope = root.CreateScope())
        {
            var inv = scope.ServiceProvider.GetRequiredService<InventoryService>();
            var intel = scope.ServiceProvider.GetRequiredService<InventoryIntelligenceService>();
            itemId = (await inv.CreateItemAsync(ctxA, "SEC-33", "Secure material", null, "Raw material",
                "pc", null, null, null, null, default, null, "Lot", false, false, "Active")).Value.ItemId;
            locationId = (await inv.CreateLocationFullAsync(ctxA, "Secure bin", "SEC-1", null)).Value.LocationId;
            lotId = (await intel.ReceiveLotAsync(ctxA, itemId, locationId, 5, "pc", "SEC-LOT",
                null, null, null, null, null, null, null, null, null, null, null)).Value.Lot.LotId;
        }
        using (var scope = root.CreateScope())
        {
            var intel = scope.ServiceProvider.GetRequiredService<InventoryIntelligenceService>();
            Assert.Equal("not-found", (await intel.GetLotAsync(ctxB, lotId)).Error!.Code);
            Assert.Equal("not-found", (await intel.IssueMaterialAsync(ctxB, itemId, locationId, 1, "pc",
                lotId, null, null, null, null, null, null)).Error!.Code);
            var lots = await intel.SearchLotsAsync(ctxB, null, null, null, null, 1, 50);
            Assert.True(lots.IsSuccess);
            Assert.Equal(0, lots.Value.Total);
        }
    }
}
