// Module 10 acceptance tests: real SQL Server, real ledger, goods receipts,
// batch geneaology, quarantine, FEFO/FIFO reservations, production issue/
// consumption/return/waste, costing integration, traceability, recall, counts,
// adjustments, reconciliation, storage deviations and warehouse access scope.

using DentalLab.Application.Cases;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Catalog;
using DentalLab.Application.Costing;
using DentalLab.Application.Crm;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Inventory;
using DentalLab.Application.Inventory.Ports;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;
using DentalLab.Domain.Inventory;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class AdvancedInventoryTests : IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";

    private static readonly string[] ReviewerPermissions =
    [
        "inventory.read", "inventory.receive", "inventory.adjust", "inventory.adjust.approve",
        "inventory.reserve", "inventory.consume", "inventory.receipt.approve", "inventory.batch.manage",
        "inventory.quarantine.manage", "inventory.quarantine.release", "inventory.recall.manage",
        "inventory.recall.close", "inventory.traceability.read", "inventory.replenishment.manage",
        "inventory.storage.record", "inventory.storage.manage", "inventory.valuation.read",
        "inventory.export", "inventory.count.perform", "inventory.count.approve"
    ];

    private sealed record Lab(ServiceProvider Root, TestMailBox Mail, Guid OrgId, MembershipContext Owner, Guid UserId);

    private static async Task<Guid> SignupAsync(ServiceProvider root, TestMailBox mail, string user, string email)
    {
        using var scope = root.CreateScope();
        var auth = scope.ServiceProvider.GetRequiredService<AuthService>();
        var created = await auth.RegisterAsync(user, email, Pw);
        Assert.True(created.IsSuccess, created.Error?.Message ?? created.Error?.Code);
        await auth.RequestEmailConfirmationAsync(email, (id, token) => mail.SendEmailConfirmAsync(email, id, token));
        Assert.True((await auth.ConfirmEmailAsync(created.Value, mail.GetToken("confirm", email))).IsSuccess);
        return created.Value;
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

    private static async Task<Lab> NewLabAsync(string suffix)
    {
        await TestDatabaseSetup.ResetAsync();
        var root = TestServices.Build(new TestOptions());
        var mail = root.GetRequiredService<TestMailBox>();
        var userId = await SignupAsync(root, mail, $"inv{suffix}{Guid.NewGuid():N}"[..16], $"owner-{suffix}-{Guid.NewGuid():N}@inventory.test");
        Guid orgId;
        using (var scope = root.CreateScope())
        {
            var r = await scope.ServiceProvider.GetRequiredService<OrganizationService>().CreateAsync(userId, $"Inventory Lab {suffix}", "UTC");
            Assert.True(r.IsSuccess, r.Error?.Message ?? r.Error?.Code);
            orgId = r.Value;
        }
        var owner = await CtxAsync(root, userId, orgId);
        return new Lab(root, mail, orgId, owner, userId);
    }

    private static async Task<MembershipContext> InviteAsync(ServiceProvider root, TestMailBox mail, Lab lab,
        string suffix, params string[] permissions)
    {
        var email = $"{suffix}-{Guid.NewGuid():N}@inventory.test";
        var user = $"i{suffix}{Guid.NewGuid():N}"[..16];
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var role = await sp.GetRequiredService<RoleService>().CreateAsync(lab.Owner, $"Inv {suffix} {Guid.NewGuid():N}"[..28], permissions);
        Assert.True(role.IsSuccess, role.Error?.Message ?? role.Error?.Code);
        var invited = await sp.GetRequiredService<MembershipService>().InviteAsync(lab.Owner, email, [role.Value]);
        Assert.True(invited.IsSuccess, invited.Error?.Message ?? invited.Error?.Code);
        var accepted = await sp.GetRequiredService<MembershipService>().AcceptAsync(mail.GetToken("invite", email), user, Pw);
        Assert.True(accepted.IsSuccess, accepted.Error?.Message ?? accepted.Error?.Code);
        var account = await sp.GetRequiredService<IUserAccounts>().FindByNameAsync(user);
        Assert.NotNull(account);
        return await CtxAsync(root, account!.UserId, lab.OrgId);
    }

    private static async Task<Guid> CreateItemAsync(ServiceProvider root, MembershipContext ctx, string sku, string unit = "g",
        bool requiresExpiry = true, bool requiresInspection = false, string tracking = "Lot", string category = "Ceramic")
    {
        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<InventoryService>();
        var item = await svc.CreateItemAsync(ctx, sku, $"{sku} material", null, category, unit, null, null,
            null, null, default, null, tracking, requiresExpiry, requiresInspection, "Active");
        Assert.True(item.IsSuccess, item.Error?.Message ?? item.Error?.Code);
        return item.Value.ItemId;
    }

    private static async Task<Guid> CreateLocationAsync(ServiceProvider root, MembershipContext ctx, string name, string? code = null)
    {
        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<InventoryService>();
        var loc = await svc.CreateLocationFullAsync(ctx, name, code ?? name.ToUpperInvariant().Replace(' ', '-'), null);
        Assert.True(loc.IsSuccess, loc.Error?.Message ?? loc.Error?.Code);
        return loc.Value.LocationId;
    }

    private static async Task<(Guid CaseId, Guid TaskId)> AcceptedCaseAsync(ServiceProvider root, MembershipContext ctx,
        string suffix, decimal price = 300m)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var crm = sp.GetRequiredService<CrmService>();
        var catalog = sp.GetRequiredService<CatalogService>();
        var cases = sp.GetRequiredService<CaseService>();
        var production = sp.GetRequiredService<ProductionService>();
        var clinic = await crm.CreateClinicAsync(ctx, $"Inv Clinic {suffix}", null, null, null, null, null, true, null);
        Assert.True(clinic.IsSuccess, clinic.Error?.Message);
        var item = await catalog.CreateItemAsync(ctx, $"CR-{suffix}-{Guid.NewGuid():N}"[..24], "Zirconia Crown", "Crown", "unit", price, "USD", null);
        Assert.True(item.IsSuccess, item.Error?.Message);
        var created = await cases.CreateAsync(ctx, clinic.Value, null, $"PAT-{suffix}", "Normal",
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7)), null, [new CaseLineInput(item.Value, "11", "A2", "Zirconia", 1, null)]);
        Assert.True(created.IsSuccess, created.Error?.Message ?? created.Value.ToString());
        Assert.True((await cases.SubmitAsync(ctx, created.Value.CaseId)).IsSuccess);
        Assert.True((await cases.AcceptAsync(ctx, created.Value.CaseId)).IsSuccess);
        var task = await production.CreateTaskAsync(ctx, created.Value.CaseId, new TaskInput("Fabricate crown", null, ctx.MembershipId, null));
        Assert.True(task.IsSuccess, task.Error?.Message ?? task.Error?.Code);
        return (created.Value.CaseId, task.Value.TaskId);
    }

    private static async Task<GoodsReceiptView> CreateReceiptAsync(ServiceProvider root, MembershipContext ctx,
        Guid locationId, bool submitAndReceive, params GoodsReceiptLineInput[] lines)
    {
        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<GoodsReceiptService>();
        var created = await svc.CreateAsync(ctx, new CreateGoodsReceiptInput(
            null, "Manual", $"SRC-{Guid.NewGuid():N}"[..16], null, "SUP-REF", "DELIV-1", null, locationId,
            DateOnly.FromDateTime(DateTime.UtcNow), "Test receipt", null, lines));
        Assert.True(created.IsSuccess, created.Error?.Message ?? created.Error?.Code);
        if (!submitAndReceive) return created.Value;
        var submitted = await svc.SubmitAsync(ctx, created.Value.ReceiptId);
        Assert.True(submitted.IsSuccess, submitted.Error?.Message ?? submitted.Error?.Code);
        var received = await svc.ReceiveAsync(ctx, created.Value.ReceiptId, new ReceiveGoodsReceiptInput(null));
        Assert.True(received.IsSuccess, received.Error?.Message ?? received.Error?.Code);
        return received.Value;
    }

    private static GoodsReceiptLineInput Line(Guid itemId, decimal qty, string? lot, DateOnly? expiry,
        decimal? cost, string? currency = "USD", bool? inspection = null, string? manufacturerLot = null,
        string? supplierLot = null, string? unit = null) =>
        new(itemId, null, qty, unit, lot, supplierLot, manufacturerLot, null, expiry, cost, currency,
            null, inspection, "Test line");

    private static async Task<Guid> ReceiveSimpleLotAsync(ServiceProvider root, MembershipContext ctx, Guid itemId,
        Guid locationId, decimal qty, string lot, DateOnly expiry, decimal? cost = 2m, string currency = "USD")
    {
        var receipt = await CreateReceiptAsync(root, ctx, locationId, true,
            Line(itemId, qty, lot, expiry, cost, currency, false, $"MFG-{lot}", $"SUP-{lot}"));
        var line = Assert.Single(receipt.Lines);
        Assert.NotNull(line.LotId);
        return line.LotId!.Value;
    }

    private static T Ok<T>(DentalLab.Domain.Common.Result<T> result)
    {
        Assert.True(result.IsSuccess, result.Error?.Message ?? result.Error?.Code ?? "unexpected failure");
        return result.Value!;
    }

    [Fact]
    public async Task Scenario_A_receipt_inspection_reservation_issue_consumption_costing_and_traceability()
    {
        var lab = await NewLabAsync("a");
        var itemId = await CreateItemAsync(lab.Root, lab.Owner, "ZR-A", requiresExpiry: true, requiresInspection: true);
        var locId = await CreateLocationAsync(lab.Root, lab.Owner, "Shelf A");
        using var scope = lab.Root.CreateScope();
        var sp = scope.ServiceProvider;
        var receipts = sp.GetRequiredService<GoodsReceiptService>();
        var batches = sp.GetRequiredService<BatchQuarantineService>();
        var resSvc = sp.GetRequiredService<MaterialReservationService>();
        var intel = sp.GetRequiredService<InventoryIntelligenceService>();
        var inv = sp.GetRequiredService<InventoryService>();
        var trace = sp.GetRequiredService<TraceabilityRecallService>();
        var ledger = sp.GetRequiredService<CostLedgerService>();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        var created = Ok(await receipts.CreateAsync(lab.Owner, new CreateGoodsReceiptInput(
            null, "Manual", "PO-A", null, "SUP-A", "DEL-A", null, locId, today, "Scenario A receipt", null,
            [Line(itemId, 100m, "LOT-A1", today.AddDays(90), 2.5m, "USD", true, "MFG-A1", "SUP-LOT-A1")])));
        Assert.Equal("Draft", created.Status);
        var submitted = Ok(await receipts.SubmitAsync(lab.Owner, created.ReceiptId));
        Assert.Equal("Receiving", submitted.Status);
        var received = Ok(await receipts.ReceiveAsync(lab.Owner, created.ReceiptId, new ReceiveGoodsReceiptInput(null)));
        Assert.Equal("AwaitingInspection", received.Status);
        var line = Assert.Single(received.Lines);
        Assert.Equal("AwaitingInspection", line.InspectionState);
        Assert.NotNull(line.LotId);
        var lotId = line.LotId!.Value;
        var pendingLot = Ok(await batches.GetLotAsync(lab.Owner, lotId));
        Assert.Equal("AwaitingInspection", pendingLot.Status);
        var pendingBalances = Ok(await inv.BalancesAsync(lab.Owner, itemId, locId));
        var pendingBalance = Assert.Single(pendingBalances);
        Assert.Equal(100m, pendingBalance.OnHand);
        Assert.Equal(0m, pendingBalance.Available);
        var beforeAccept = Ok(await resSvc.EvaluateAvailabilityAsync(lab.Owner, new AvailabilityEvaluateInput(itemId, 20m, "g", "Fefo", null, null, null)));
        Assert.False(beforeAccept.CanFulfil);
        Assert.Empty(beforeAccept.Eligible);

        var acceptedReceipt = Ok(await receipts.DecideLineAsync(lab.Owner, created.ReceiptId,
            new ReceiptLineDecisionInput(line.LineId, "Certificate matches lot", "CERT-A1"), true));
        Assert.Equal("Accepted", acceptedReceipt.Status);
        Assert.Equal("Accepted", (await batches.GetLotAsync(lab.Owner, lotId)).Value.Status);

        var evaluation = Ok(await resSvc.EvaluateAvailabilityAsync(lab.Owner, new AvailabilityEvaluateInput(itemId, 20m, "g", "Fefo", null, null, null)));
        Assert.True(evaluation.CanFulfil);
        Assert.Equal(100m, evaluation.OnHand);
        var candidate = Assert.Single(evaluation.Eligible);
        Assert.Equal("LOT-A1", candidate.LotNumber);
        Assert.Equal(20m, candidate.Allocated);

        var (caseId, taskId) = await AcceptedCaseAsync(lab.Root, lab.Owner, "a", 300m);
        var request = Ok(await resSvc.CreateRequestAsync(lab.Owner, new CreateReservationRequestInput(
            "RES-A1", itemId, 20m, "g", caseId, taskId, null, null, "Fefo", null, null, "Scenario A reservation", "res-a1", true)));
        Assert.Equal("Allocated", request.Status);
        Assert.Equal(20m, request.AllocatedQuantity);
        Assert.Equal(0m, request.ShortageQuantity);
        var alloc = Assert.Single(request.Allocations);
        Assert.Equal("LOT-A1", alloc.LotNumber);

        var issue = Ok(await intel.IssueMaterialAsync(lab.Owner, itemId, locId, 20m, "g", lotId, caseId, taskId,
            alloc.ReservationId, "ISSUE-A", "Issue to production", "issue-a"));
        var consumed = Ok(await intel.RecordIssueConsumptionAsync(lab.Owner, issue.IssueId, 15m, "g",
            "Actual consumption 15 g", "consume-a1"));
        Assert.Equal(15m, consumed.ConsumedQuantity);
        Assert.Equal(5m, consumed.RemainingQuantity);
        var afterUse = Ok(await batches.GetLotAsync(lab.Owner, lotId));
        Assert.Equal(80m, afterUse.OnHand);
        Assert.Equal(0m, afterUse.Reserved);

        var caseTrace = Ok(await trace.TraceCaseAsync(lab.Owner, caseId));
        var material = Assert.Single(caseTrace.Materials);
        Assert.Equal("LOT-A1", material.LotNumber);
        Assert.Equal("MFG-A1", material.ManufacturerLot);
        Assert.Equal("SUP-LOT-A1", material.SupplierLot);
        Assert.Equal(15m, material.ConsumedQuantity);
        Assert.Equal("Complete", material.TraceabilityStatus);
        Assert.Equal("Complete", caseTrace.TraceabilityStatus);
        var batchTrace = Ok(await trace.TraceBatchAsync(lab.Owner, lotId));
        var caseRow = Assert.Single(batchTrace.Cases);
        Assert.Equal(caseId, caseRow.CaseId);
        Assert.Equal("Confirmed", caseRow.Confidence);
        Assert.Equal("Complete", batchTrace.TraceabilityStatus);

        var sync = Ok(await ledger.SyncSourcesAsync(lab.Owner, caseId));
        Assert.True(sync.CostEntriesCreated >= 1, sync.Messages.Count > 0 ? string.Join(";", sync.Messages) : "no material cost created");
        var entries = Ok(await ledger.ListEntriesAsync(lab.Owner, caseId, null, null, "Inventory", null, null, null, 1, 50));
        var materialEntry = Assert.Single(entries.Items, e => e.Quantity == 15m);
        Assert.Equal(37.5m, materialEntry.OriginalAmount);
        Assert.Equal(2.5m, materialEntry.UnitRate);
        Assert.Equal("USD", materialEntry.OriginalCurrency);
        Assert.Equal(37.5m, materialEntry.ConvertedAmount);
    }

    [Fact]
    public async Task Scenario_B_FEFO_FIFO_selection_explanation_and_quarantine_exclusion()
    {
        var lab = await NewLabAsync("b");
        var itemId = await CreateItemAsync(lab.Root, lab.Owner, "ZR-B", requiresExpiry: true);
        var locId = await CreateLocationAsync(lab.Root, lab.Owner, "Shelf B");
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        using var scope = lab.Root.CreateScope();
        var sp = scope.ServiceProvider;
        var receipts = sp.GetRequiredService<GoodsReceiptService>();
        var batches = sp.GetRequiredService<BatchQuarantineService>();
        var resSvc = sp.GetRequiredService<MaterialReservationService>();

        var receipt = await CreateReceiptAsync(lab.Root, lab.Owner, locId, true,
            Line(itemId, 5m, "LOT-SOON", today.AddDays(20), 2m, "USD", false, "MFG-S", "SUP-S"),
            Line(itemId, 6m, "LOT-MID", today.AddDays(50), 2.5m, "USD", false, "MFG-M", "SUP-M"),
            Line(itemId, 10m, "LOT-LATER", today.AddDays(100), 3m, "USD", false, "MFG-L", "SUP-L"));
        Assert.Equal("Accepted", receipt.Status);
        var soon = receipt.Lines.Single(l => l.LotNumber == "LOT-SOON");
        var mid = receipt.Lines.Single(l => l.LotNumber == "LOT-MID");
        var later = receipt.Lines.Single(l => l.LotNumber == "LOT-LATER");

        var quarantine = Ok(await batches.CreateQuarantineAsync(lab.Owner, new CreateQuarantineInput(
            itemId, soon.LotId, locId, 5m, "g", "Quality", "Suspected seal failure", "Manual", "QA-B", true)));
        Assert.Equal("Open", quarantine.Status);
        Assert.Equal("Quarantined", (await batches.GetLotAsync(lab.Owner, soon.LotId!.Value)).Value.Status);

        var evaluation = Ok(await resSvc.EvaluateAvailabilityAsync(lab.Owner, new AvailabilityEvaluateInput(
            itemId, 8m, "g", "Fefo", null, null, null)));
        Assert.True(evaluation.CanFulfil);
        Assert.Equal(2, evaluation.Eligible.Count);
        Assert.Equal("LOT-MID", evaluation.Eligible[0].LotNumber);
        Assert.Equal(6m, evaluation.Eligible[0].Allocated);
        Assert.Equal("LOT-LATER", evaluation.Eligible[1].LotNumber);
        Assert.Equal(2m, evaluation.Eligible[1].Allocated);
        Assert.Contains(evaluation.Excluded, e => e.LotNumber == "LOT-SOON" && e.Reason.Contains("Quarantined", StringComparison.OrdinalIgnoreCase));

        var res = Ok(await resSvc.CreateRequestAsync(lab.Owner, new CreateReservationRequestInput(
            "RES-B1", itemId, 8m, "g", null, null, null, null, "Fefo", null, null, "FEFO test", "res-b1", true)));
        Assert.Equal("Allocated", res.Status);
        Assert.Equal(2, res.Allocations.Count);
        Assert.Equal("LOT-MID", res.Allocations[0].LotNumber);
        Assert.Contains("FEFO", res.Allocations[0].SelectionReason);
        Assert.Equal("LOT-LATER", res.Allocations[1].LotNumber);

        var specific = Ok(await resSvc.CreateRequestAsync(lab.Owner, new CreateReservationRequestInput(
            "RES-B2", itemId, 2m, "g", null, null, null, null, "SpecificBatch", later.LotId, "Customer requested batch", "Specific test", "res-b2", true)));
        Assert.Equal("Allocated", specific.Status);
        var specAlloc = Assert.Single(specific.Allocations);
        Assert.Equal("LOT-LATER", specAlloc.LotNumber);
        Assert.Equal("SpecificBatch", specAlloc.AppliedPolicy.ToString());
        Assert.Contains("Customer requested batch", specAlloc.SelectionReason);

        // FIFO with a distinct receipt order (oldest receipt has later expiry).
        var item2 = await CreateItemAsync(lab.Root, lab.Owner, "ZR-B-FIFO", requiresExpiry: true);
        await CreateReceiptAsync(lab.Root, lab.Owner, locId, true, Line(item2, 3m, "LOT-FIRST", today.AddDays(90), 2m, "USD", false, "MFG-F1", "SUP-F1"));
        await CreateReceiptAsync(lab.Root, lab.Owner, locId, true, Line(item2, 3m, "LOT-SECOND", today.AddDays(10), 2m, "USD", false, "MFG-F2", "SUP-F2"));
        var fifo = Ok(await resSvc.EvaluateAvailabilityAsync(lab.Owner, new AvailabilityEvaluateInput(item2, 2m, "g", "Fifo", null, null, null)));
        Assert.Equal("LOT-FIRST", fifo.Eligible[0].LotNumber);
        Assert.Equal(2m, fifo.Eligible[0].Allocated);
        Assert.Contains("FIFO", fifo.Eligible[0].SelectionReason ?? string.Empty);
    }

    [Fact]
    public async Task Scenario_C_partial_consumption_return_waste_and_costing_idempotency()
    {
        var lab = await NewLabAsync("c");
        var itemId = await CreateItemAsync(lab.Root, lab.Owner, "RES-C");
        var locId = await CreateLocationAsync(lab.Root, lab.Owner, "Shelf C");
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var lotId = await ReceiveSimpleLotAsync(lab.Root, lab.Owner, itemId, locId, 100m, "LOT-C", today.AddDays(60), 4m);
        var (caseId, taskId) = await AcceptedCaseAsync(lab.Root, lab.Owner, "c", 300m);
        using var scope = lab.Root.CreateScope();
        var sp = scope.ServiceProvider;
        var intel = sp.GetRequiredService<InventoryIntelligenceService>();
        var batches = sp.GetRequiredService<BatchQuarantineService>();
        var trace = sp.GetRequiredService<TraceabilityRecallService>();
        var ledger = sp.GetRequiredService<CostLedgerService>();

        var issue = Ok(await intel.IssueMaterialAsync(lab.Owner, itemId, locId, 20m, "g", lotId, caseId, taskId, null,
            "ISSUE-C", "Scenario C issue", "issue-c"));
        var consumed = Ok(await intel.RecordIssueConsumptionAsync(lab.Owner, issue.IssueId, 12m, "g", "Consumed 12 g", "consume-c"));
        var returned = Ok(await intel.RecordIssueReturnAsync(lab.Owner, issue.IssueId, 5m, "g", "ReturnToStock", locId,
            "Unused sealed portion returned", "Sealed original pack", "return-c"));
        var wasted = Ok(await intel.RecordIssueWasteAsync(lab.Owner, issue.IssueId, 3m, "g", "Milling scrap", "Process waste", "waste-c"));
        Assert.Equal(12m, wasted.ConsumedQuantity);
        Assert.Equal(5m, wasted.ReturnedQuantity);
        Assert.Equal(3m, wasted.WastedQuantity);
        Assert.Equal(0m, wasted.RemainingQuantity);
        Assert.Equal("Closed", wasted.Status);
        var lot = Ok(await batches.GetLotAsync(lab.Owner, lotId));
        Assert.Equal(85m, lot.OnHand);
        Assert.Equal(0m, lot.Reserved);
        Assert.Equal(85m, lot.Available);

        var caseTrace = Ok(await trace.TraceCaseAsync(lab.Owner, caseId));
        var material = Assert.Single(caseTrace.Materials);
        Assert.Equal(20m, material.IssuedQuantity);
        Assert.Equal(12m, material.ConsumedQuantity);
        Assert.Equal(5m, material.ReturnedQuantity);
        Assert.Equal(3m, material.WastedQuantity);
        Assert.Equal(0m, material.RemainingQuantity);

        var sync1 = Ok(await ledger.SyncSourcesAsync(lab.Owner, caseId));
        Assert.Equal(2, sync1.CostEntriesCreated); // consumption + waste valued from same lot receipt cost
        var entries1 = Ok(await ledger.ListEntriesAsync(lab.Owner, caseId, null, null, "Inventory", null, null, null, 1, 50));
        Assert.Equal(2, entries1.Total);
        Assert.Equal(60m, entries1.Items.Sum(e => e.ConvertedAmount ?? 0m)); // 12*4 + 3*4; return not consumed
        Assert.Contains(entries1.Items, e => e.Quantity == 12m && e.ConvertedAmount == 48m);
        Assert.Contains(entries1.Items, e => e.Quantity == 3m && e.ConvertedAmount == 12m);
        var sync2 = Ok(await ledger.SyncSourcesAsync(lab.Owner, caseId));
        Assert.Equal(0, sync2.CostEntriesCreated);
        var entries2 = Ok(await ledger.ListEntriesAsync(lab.Owner, caseId, null, null, "Inventory", null, null, null, 1, 50));
        Assert.Equal(2, entries2.Total);
    }

    [Fact]
    public async Task Scenario_D_batch_recall_impact_containment_review_and_closure()
    {
        var lab = await NewLabAsync("d");
        var itemId = await CreateItemAsync(lab.Root, lab.Owner, "ZR-D");
        var locId = await CreateLocationAsync(lab.Root, lab.Owner, "Shelf D");
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var lotId = await ReceiveSimpleLotAsync(lab.Root, lab.Owner, itemId, locId, 50m, "LOT-D", today.AddDays(60), 2m);
        var (case1, task1) = await AcceptedCaseAsync(lab.Root, lab.Owner, "d1", 300m);
        var (case2, task2) = await AcceptedCaseAsync(lab.Root, lab.Owner, "d2", 250m);
        using var scope = lab.Root.CreateScope();
        var sp = scope.ServiceProvider;
        var intel = sp.GetRequiredService<InventoryIntelligenceService>();
        var resSvc = sp.GetRequiredService<MaterialReservationService>();
        var trace = sp.GetRequiredService<TraceabilityRecallService>();

        var issue = Ok(await intel.IssueMaterialAsync(lab.Owner, itemId, locId, 20m, "g", lotId, case1, task1, null,
            "ISSUE-D", "Issue for recall scenario", "issue-d"));
        Ok(await intel.RecordIssueConsumptionAsync(lab.Owner, issue.IssueId, 10m, "g", "Consumed 10 g", "consume-d"));
        var reservation = Ok(await resSvc.CreateRequestAsync(lab.Owner, new CreateReservationRequestInput(
            "RES-D2", itemId, 10m, "g", case2, task2, null, null, "Fefo", null, null, "Reserved for case 2", "res-d2", true)));
        Assert.Equal("Allocated", reservation.Status);

        var recall = Ok(await trace.CreateRecallAsync(lab.Owner, new CreateRecallInput(
            "RECALL-D", lotId, "Recall", "SupplierNotice", "SUP-NOTICE-9", "Supplier notified potential contamination",
            "Critical", "Quarantine remaining stock and release reservations", null, null, false)));
        Assert.Equal("Open", recall.Status);
        var impact = Ok(await trace.GetRecallImpactAsync(lab.Owner, recall.RecallId));
        Assert.Equal(30m, impact.OnHand);
        Assert.Equal(10m, impact.Reserved);
        Assert.Equal(10m, impact.IssuedOutstanding);
        Assert.Equal(10m, impact.Consumed);
        Assert.Contains(impact.ConfirmedCases, c => c.CaseId == case1 && c.Confidence == "Confirmed");
        Assert.Contains(impact.PotentialCases, c => c.CaseId == case2 && c.Confidence == "Potential");
        Assert.Single(impact.ActiveReservationIds);

        var contained = Ok(await trace.ContainRecallAsync(lab.Owner, recall.RecallId, new RecallDecisionInput("Contain per supplier notice", null)));
        Assert.Equal("Contained", contained.Status);
        Assert.Contains(contained.Actions, a => a.ActionType == "MarkLotRecalled");
        Assert.Contains(contained.Actions, a => a.ActionType == "QuarantineRemainingStock");
        Assert.Contains(contained.Actions, a => a.ActionType == "ReleaseActiveReservations");
        var lotAfter = sp.GetRequiredService<IInventoryLotStore>().GetAsync(lotId).GetAwaiter().GetResult();
        Assert.Equal(InventoryLotStatus.Recalled, lotAfter!.Status);
        var impactAfter = Ok(await trace.GetRecallImpactAsync(lab.Owner, recall.RecallId));
        Assert.Equal(30m, impactAfter.Quarantined);
        Assert.Equal(0m, impactAfter.Reserved);
        Assert.Equal(0m, impactAfter.Available);
        Assert.Empty(impactAfter.ActiveReservationIds);
        var blocked = await intel.IssueMaterialAsync(lab.Owner, itemId, locId, 1m, "g", lotId, case1, task1, null,
            "ISSUE-D-BLOCKED", null, "issue-d-blocked");
        Assert.True(blocked.IsFailure);
        var closeEarly = await trace.CloseRecallAsync(lab.Owner, recall.RecallId, new RecallDecisionInput("Too early", contained.RowVersion));
        Assert.True(closeEarly.IsFailure);
        var reviewed = Ok(await trace.ReviewRecallAsync(lab.Owner, recall.RecallId, new RecallDecisionInput("Impact reviewed with quality", contained.RowVersion)));
        Assert.Equal("Reviewed", reviewed.Status);
        var closed = Ok(await trace.CloseRecallAsync(lab.Owner, recall.RecallId, new RecallDecisionInput("Recall scope complete; disposition retained", reviewed.RowVersion)));
        Assert.Equal("Closed", closed.Status);
        Assert.NotNull(closed.ImpactJson);
    }

    [Fact]
    public async Task Scenario_E_concurrent_reservations_do_not_overallocate_and_idempotency_holds()
    {
        var lab = await NewLabAsync("e");
        var itemId = await CreateItemAsync(lab.Root, lab.Owner, "ZR-E");
        var locId = await CreateLocationAsync(lab.Root, lab.Owner, "Shelf E");
        var lotId = await ReceiveSimpleLotAsync(lab.Root, lab.Owner, itemId, locId, 10m, "LOT-E", DateOnly.FromDateTime(DateTime.UtcNow).AddDays(60), 2m);
        var (caseId, taskId) = await AcceptedCaseAsync(lab.Root, lab.Owner, "e", 300m);

        var attempts = await Task.WhenAll(
            Task.Run(async () =>
            {
                using var scope = lab.Root.CreateScope();
                return await scope.ServiceProvider.GetRequiredService<MaterialReservationService>()
                    .CreateRequestAsync(lab.Owner, new CreateReservationRequestInput(
                        "RES-E-A", itemId, 8m, "g", caseId, taskId, null, null, "Fefo", null, null, "race A", "race-e-a", true));
            }),
            Task.Run(async () =>
            {
                using var scope = lab.Root.CreateScope();
                return await scope.ServiceProvider.GetRequiredService<MaterialReservationService>()
                    .CreateRequestAsync(lab.Owner, new CreateReservationRequestInput(
                        "RES-E-B", itemId, 8m, "g", caseId, taskId, null, null, "Fefo", null, null, "race B", "race-e-b", true));
            }));
        using (var scope = lab.Root.CreateScope())
        {
            var resStore = scope.ServiceProvider.GetRequiredService<IReservationStore>();
            var reservations = await resStore.SearchAsync(lab.OrgId, itemId, null, null, "Active", 1, 100);
            var allocated = reservations.Items.Sum(r => r.RemainingQty);
            Assert.True(allocated <= 10m + 0.0001m, $"Over-allocated: {allocated}");
            Assert.Contains(attempts, a => a.IsSuccess);
            // The first request wins; the second either gets the remaining quantity partially or conflicts.
            var balances = await scope.ServiceProvider.GetRequiredService<InventoryService>().BalancesAsync(lab.Owner, itemId, locId);
            var balance = Assert.Single(balances.Value);
            Assert.Equal(10m, balance.OnHand);
            Assert.Equal(allocated, balance.Reserved);
            Assert.True(balance.Available >= 0m);
            Assert.Equal(10m - allocated, balance.Available);
        }
        using (var scope = lab.Root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<MaterialReservationService>();
            var again = Ok(await svc.CreateRequestAsync(lab.Owner, new CreateReservationRequestInput(
                "RES-E-A", itemId, 8m, "g", caseId, taskId, null, null, "Fefo", null, null, "race A", "race-e-a", true)));
            var list = Ok(await svc.ListRequestsAsync(lab.Owner, null, 1, 50));
            var stored = Assert.Single(list.Items, i => i.Reference == "RES-E-A");
            // Idempotent replay returns the persisted request with its original allocation outcome,
            // whichever racing request won the first allocation.
            Assert.Equal(stored.ReservationRequestId, again.ReservationRequestId);
            Assert.Equal(stored.Status, again.Status);
            Assert.True(again.Status is "Allocated" or "PartiallyAllocated", again.Status);
            Assert.Equal(stored.AllocatedQuantity, again.AllocatedQuantity);
            var reservations = await scope.ServiceProvider.GetRequiredService<IReservationStore>()
                .SearchAsync(lab.OrgId, itemId, null, null, "Active", 1, 100);
            Assert.True(reservations.Items.Sum(r => r.RemainingQty) <= 10m + 0.0001m);
        }
    }

    [Fact]
    public async Task Scenario_F_stock_count_and_adjustment_workflow_reconciles_and_requires_separation_of_duties()
    {
        var lab = await NewLabAsync("f");
        var reviewer = await InviteAsync(lab.Root, lab.Mail, lab, "rev", ReviewerPermissions);
        var itemId = await CreateItemAsync(lab.Root, lab.Owner, "ZR-F");
        var locId = await CreateLocationAsync(lab.Root, lab.Owner, "Shelf F");
        var lotId = await ReceiveSimpleLotAsync(lab.Root, lab.Owner, itemId, locId, 50m, "LOT-F", DateOnly.FromDateTime(DateTime.UtcNow).AddDays(60), 3m);
        using var scope = lab.Root.CreateScope();
        var sp = scope.ServiceProvider;
        var counts = sp.GetRequiredService<InventoryCountService>();
        var ops = sp.GetRequiredService<StockOperationsService>();
        var insights = sp.GetRequiredService<InventoryInsightsService>();
        var batches = sp.GetRequiredService<BatchQuarantineService>();

        var count = Ok(await counts.CreateCountAsync(lab.Owner, locId, itemId, lotId, false, "Scenario F count"));
        var countLine = Assert.Single(count.Lines);
        Assert.Equal(50m, countLine.ExpectedQuantity);
        Ok(await counts.StartCountAsync(lab.Owner, count.CountId));
        Ok(await counts.RecordLineAsync(lab.Owner, count.CountId, countLine.LineId, 48m, "Two grams unaccounted during physical count"));
        Ok(await counts.SubmitCountAsync(lab.Owner, count.CountId));
        var approvedCount = Ok(await counts.ApproveCountAsync(reviewer, count.CountId, "Variance reviewed"));
        Assert.Equal("Completed", approvedCount.Status);
        Assert.Equal(48m, (await batches.GetLotAsync(lab.Owner, lotId)).Value.OnHand);

        var adj = Ok(await ops.CreateAdjustmentAsync(lab.Owner, new CreateAdjustmentInput(
            "ADJ-F1", itemId, lotId, locId, 50m, "g", "Reconciliation", "Corrected quantity after recount investigation", "EVID-F1", "adj-f1")));
        Assert.Equal("Requested", adj.Status);
        Assert.Equal(48m, adj.PreviousQuantity);
        Assert.Equal(2m, adj.QuantityDifference);
        var selfApprove = await ops.ApproveAdjustmentAsync(lab.Owner, adj.AdjustmentId, new AdjustmentDecisionInput("self", adj.RowVersion));
        Assert.True(selfApprove.IsFailure);
        var approvedAdj = Ok(await ops.ApproveAdjustmentAsync(reviewer, adj.AdjustmentId, new AdjustmentDecisionInput("Approved after count review", adj.RowVersion)));
        Assert.Equal("Approved", approvedAdj.Status);
        var posted = Ok(await ops.PostAdjustmentAsync(reviewer, adj.AdjustmentId));
        Assert.Equal("Posted", posted.Status);
        Assert.NotNull(posted.MovementId);
        Assert.Equal(50m, (await batches.GetLotAsync(lab.Owner, lotId)).Value.OnHand);

        var reconciliation = Ok(await insights.RunReconciliationAsync(lab.Owner));
        Assert.Equal("Passed", reconciliation.OverallStatus);
        Assert.DoesNotContain(reconciliation.Findings, f => f.Severity is "Error" or "Critical");
        Assert.Contains(reconciliation.Checks, c => c.Code == "adjustment_posting" && c.Status == "Passed");
        Assert.Contains(reconciliation.Checks, c => c.Code == "transfer_chain" && c.Status == "Passed");
        var valuation = Ok(await insights.GetValuationAsync(lab.Owner));
        Assert.Equal("Complete", valuation.Status);
        Assert.Equal(150m, valuation.TotalValue);
    }

    [Fact]
    public async Task Scenario_G_legacy_untracked_consumption_and_unvalued_stock_are_disclosed_not_invented()
    {
        var lab = await NewLabAsync("g");
        using var scope = lab.Root.CreateScope();
        var sp = scope.ServiceProvider;
        var itemId = await CreateItemAsync(lab.Root, lab.Owner, "ZR-G");
        var locId = await CreateLocationAsync(lab.Root, lab.Owner, "Shelf G");
        var (caseId, taskId) = await AcceptedCaseAsync(lab.Root, lab.Owner, "g", 200m);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        // Legacy issue row without a lot reference, inserted directly to model historical import.
        var db = sp.GetRequiredService<OperationsDbContext>();
        var legacyIssue = new MaterialIssue
        {
            IssueId = Guid.NewGuid(), OrgId = lab.OrgId, ItemId = itemId, LocationId = locId, CaseId = caseId,
            TaskId = taskId, Reference = "LEGACY-ISSUE-1", Quantity = 5m, Unit = "g",
            Status = MaterialIssueStatus.Issued, IssuedByMembershipId = lab.Owner.MembershipId,
            IssuedAtUtc = DateTimeOffset.UtcNow
        };
        db.MaterialIssues.Add(legacyIssue);
        await db.SaveChangesAsync();
        // Receipt without recorded cost -> valuation must remain unavailable/partial, never invented.
        var receipt = await CreateReceiptAsync(lab.Root, lab.Owner, locId, true,
            Line(itemId, 20m, "LOT-G", today.AddDays(30), null, null, false, null, null));
        var line = Assert.Single(receipt.Lines);
        Assert.Equal("Accepted", receipt.Status);
        Assert.NotNull(line.LotId);

        var trace = sp.GetRequiredService<TraceabilityRecallService>();
        var caseTrace = Ok(await trace.TraceCaseAsync(lab.Owner, caseId));
        Assert.Equal("LegacyData", caseTrace.TraceabilityStatus);
        Assert.Contains(caseTrace.Gaps, g => g.Contains("lot", StringComparison.OrdinalIgnoreCase) || g.Contains("untracked", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(caseTrace.Materials, m => m.LegacyUntracked && m.TraceabilityStatus == "LegacyData");
        var batchTrace = Ok(await trace.TraceBatchAsync(lab.Owner, line.LotId!.Value));
        Assert.Equal("PartiallyTraceable", batchTrace.TraceabilityStatus);
        Assert.Contains(batchTrace.Gaps, g => g.Contains("Manufacturer lot", StringComparison.OrdinalIgnoreCase));

        var insights = sp.GetRequiredService<InventoryInsightsService>();
        var valuation = Ok(await insights.GetValuationAsync(lab.Owner));
        Assert.Null(valuation.TotalValue);
        Assert.Equal("Unavailable", valuation.Status);
        Assert.Contains(valuation.Lines, l => !l.Valued && l.Limitation != null);
        var recon = Ok(await insights.RunReconciliationAsync(lab.Owner));
        Assert.Contains(recon.Findings, f => f.Code == "legacy_untracked_issue" && f.Severity == "Warning");
        Assert.Equal("Passed", recon.OverallStatus); // warnings disclosed, no critical discrepancy
    }

    [Fact]
    public async Task Storage_deviation_auto_quarantine_and_resolution_restore_availability()
    {
        var lab = await NewLabAsync("h");
        var itemId = await CreateItemAsync(lab.Root, lab.Owner, "ZR-H");
        var locId = await CreateLocationAsync(lab.Root, lab.Owner, "Cold Shelf H");
        using var scope = lab.Root.CreateScope();
        var sp = scope.ServiceProvider;
        var catalog = sp.GetRequiredService<AdvancedInventoryCatalogService>();
        var batches = sp.GetRequiredService<BatchQuarantineService>();
        var insights = sp.GetRequiredService<InventoryInsightsService>();
        var resSvc = sp.GetRequiredService<MaterialReservationService>();

        var settings = Ok(await catalog.UpdateSettingsAsync(lab.Owner, new InventorySettingsInput(
            null, null, null, null, null, null, null, true, null, null, null, null, null, null, null)));
        Assert.True(settings.AutoQuarantineOnStorageDeviation);
        Ok(await catalog.UpdateLocationProfileAsync(lab.Owner, locId, new LocationProfileInput(
            null, null, 2m, 8m, 20m, 80m, true, true, 100m, "g", "Cold and dark storage 2-8C", null)));
        Ok(await catalog.UpdateItemProfileAsync(lab.Owner, itemId, new ItemProfileInput(
            "StockItem", "g", "g", null, null, null, null, null, null, null, 2m, 8m, null, null,
            true, true, null, null, "Manufacturer label: store 2-8C", "Manufacturer IFU H", "ReturnToStock",
            "Fefo", 30, false, true, null, null)));
        var lotId = await ReceiveSimpleLotAsync(lab.Root, lab.Owner, itemId, locId, 40m, "LOT-H", DateOnly.FromDateTime(DateTime.UtcNow).AddDays(90), 2m);

        var goodReading = Ok(await catalog.RecordReadingAsync(lab.Owner, new StorageReadingInput(
            locId, "Temperature", 5m, "C", null, "Manual", "Morning check")));
        Assert.Equal("Normal", goodReading.AlertState);
        var badReading = Ok(await catalog.RecordReadingAsync(lab.Owner, new StorageReadingInput(
            locId, "Temperature", 30m, "C", null, "Manual", "Chiller failure check")));
        Assert.Equal("OutOfRange", badReading.AlertState);
        Assert.NotNull(badReading.DeviationId);
        var lot = Ok(await batches.GetLotAsync(lab.Owner, lotId));
        Assert.Equal("Quarantined", lot.Status);
        Assert.Equal(40m, lot.Quarantined);
        Assert.Equal(0m, lot.Available);
        var block = Ok(await resSvc.EvaluateAvailabilityAsync(lab.Owner, new AvailabilityEvaluateInput(itemId, 5m, "g", "Fefo", null, null, null)));
        Assert.False(block.CanFulfil);

        var resolved = Ok(await catalog.DecideDeviationAsync(lab.Owner, badReading.DeviationId!.Value,
            new StorageDeviationDecisionInput("Resolve", "Chiller repaired; stock evaluated as unaffected", null)));
        Assert.Equal("Resolved", resolved.Status);
        var lotAfter = Ok(await batches.GetLotAsync(lab.Owner, lotId));
        Assert.Equal("Accepted", lotAfter.Status);
        Assert.Equal(0m, lotAfter.Quarantined);
        Assert.Equal(40m, lotAfter.Available);
        var okAfter = Ok(await resSvc.EvaluateAvailabilityAsync(lab.Owner, new AvailabilityEvaluateInput(itemId, 5m, "g", "Fefo", null, null, null)));
        Assert.True(okAfter.CanFulfil);
    }

    [Fact]
    public async Task Transfer_workflow_handles_partial_receipt_discrepancy_and_warehouse_membership_scope()
    {
        var lab = await NewLabAsync("i");
        var reviewer = await InviteAsync(lab.Root, lab.Mail, lab, "rev", ReviewerPermissions);
        var reader = await InviteAsync(lab.Root, lab.Mail, lab, "read", "inventory.read", "inventory.reserve");
        var itemId = await CreateItemAsync(lab.Root, lab.Owner, "ZR-I");
        var locA = await CreateLocationAsync(lab.Root, lab.Owner, "Shelf I-A");
        var locB = await CreateLocationAsync(lab.Root, lab.Owner, "Shelf I-B");
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var lotI = await ReceiveSimpleLotAsync(lab.Root, lab.Owner, itemId, locA, 20m, "LOT-I", today.AddDays(60), 2m);
        using var scope = lab.Root.CreateScope();
        var sp = scope.ServiceProvider;
        var catalog = sp.GetRequiredService<AdvancedInventoryCatalogService>();
        var ops = sp.GetRequiredService<StockOperationsService>();
        var batches = sp.GetRequiredService<BatchQuarantineService>();
        var resSvc = sp.GetRequiredService<MaterialReservationService>();
        var inv = sp.GetRequiredService<InventoryService>();

        var transfer = Ok(await ops.CreateTransferAsync(lab.Owner, new CreateTransferInput(
            "TRF-I", locA, locB, itemId, lotI, 10m, "g", "Move to shelf B", "trf-i")));
        Assert.Equal("Requested", transfer.Status);
        var selfApprove = await ops.ApproveTransferAsync(lab.Owner, transfer.TransferId, new TransferDecisionInput("self", transfer.RowVersion));
        Assert.True(selfApprove.IsFailure);
        var approved = Ok(await ops.ApproveTransferAsync(reviewer, transfer.TransferId, new TransferDecisionInput("Approved", transfer.RowVersion)));
        Assert.Equal("Approved", approved.Status);
        var dispatched = Ok(await ops.DispatchTransferAsync(lab.Owner, transfer.TransferId));
        Assert.Equal("InTransit", dispatched.Status);
        var onHandA = Ok(await inv.BalancesAsync(lab.Owner, itemId, locA));
        Assert.Equal(10m, Assert.Single(onHandA).OnHand);
        var partial = Ok(await ops.ReceiveTransferAsync(lab.Owner, transfer.TransferId, new TransferReceiveInput(6m, "g", "Received 6g")));
        Assert.Equal("PartiallyReceived", partial.Status);
        Assert.Equal(6m, partial.ReceivedQuantity);
        var discrepancy = Ok(await ops.ReportTransferDiscrepancyAsync(lab.Owner, transfer.TransferId,
            new TransferDiscrepancyInput(8m, "g", "2 g missing in transit; carrier claim opened")));
        Assert.Equal("Discrepancy", discrepancy.Status);
        Assert.Equal(8m, discrepancy.ReceivedQuantity);
        var finalReceive = Ok(await ops.ReceiveTransferAsync(lab.Owner, transfer.TransferId, new TransferReceiveInput(2m, "g", "Remaining found")));
        Assert.Equal("Received", finalReceive.Status);
        var balanceB = Assert.Single(Ok(await inv.BalancesAsync(lab.Owner, itemId, locB)));
        Assert.Equal(10m, balanceB.OnHand);
        var recon = Ok(await sp.GetRequiredService<InventoryInsightsService>().RunReconciliationAsync(lab.Owner));
        Assert.Equal("Passed", recon.OverallStatus);

        // Warehouse explicit membership: move stock into a restricted warehouse location.
        var wh = Ok(await catalog.CreateWarehouseAsync(lab.Owner, new WarehouseInput(
            "RESTRICTED", "Restricted Vault", "Restricted storage", null, "Active", null, null, null, null, null)));
        var vault = await CreateLocationAsync(lab.Root, lab.Owner, "Vault Shelf");
        Ok(await catalog.UpdateLocationProfileAsync(lab.Owner, vault, new LocationProfileInput(
            wh.WarehouseId, null, null, null, null, null, null, null, null, null, "Vault", null)));
        await CreateReceiptAsync(lab.Root, lab.Owner, vault, true,
            Line(itemId, 5m, "LOT-VAULT", today.AddDays(60), 2m, "USD", false, "MFG-V", "SUP-V"));
        // Add reviewer as the only explicit member (owner bypasses).
        Ok(await catalog.AddWarehouseMemberAsync(lab.Owner, wh.WarehouseId, reviewer.MembershipId));
        var readerDenied = await resSvc.EvaluateAvailabilityAsync(reader, new AvailabilityEvaluateInput(itemId, 1m, "g", "Fefo", wh.WarehouseId, null, null));
        Assert.True(readerDenied.IsFailure);
        Assert.Equal("forbidden", readerDenied.Error!.Code);
        var reviewerEval = Ok(await resSvc.EvaluateAvailabilityAsync(reviewer, new AvailabilityEvaluateInput(itemId, 1m, "g", "Fefo", wh.WarehouseId, null, null)));
        Assert.True(reviewerEval.CanFulfil);
        Ok(await catalog.AddWarehouseMemberAsync(lab.Owner, wh.WarehouseId, reader.MembershipId));
        var readerAfter = Ok(await resSvc.EvaluateAvailabilityAsync(reader, new AvailabilityEvaluateInput(itemId, 1m, "g", "Fefo", wh.WarehouseId, null, null)));
        Assert.True(readerAfter.CanFulfil);
    }
}
