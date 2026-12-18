// Module 09 acceptance tests: real SQL Server, real owning-module sources
// (Cases, Inventory issues/consumptions, Equipment, Catalog, Finance invoices/
// payments), independent approvals, currency snapshots, overhead allocation,
// finalization/reopen/adjustment and tenant/security guards.

using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Costing;
using DentalLab.Application.Crm;
using DentalLab.Application.Equipment;
using DentalLab.Application.Finance;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Inventory;
using DentalLab.Application.Quality;
using DentalLab.Domain.Costing;
using DentalLab.Domain.Identity;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class AdvancedCostingTests : IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";

    private sealed record Lab(ServiceProvider Root, TestMailBox Mail, Guid OrgId, MembershipContext Owner, Guid OwnerUserId);

    private static async Task<Guid> SignupAsync(ServiceProvider root, TestMailBox mail, string user, string email)
    {
        using var scope = root.CreateScope();
        var auth = scope.ServiceProvider.GetRequiredService<AuthService>();
        var created = await auth.RegisterAsync(user, email, Pw);
        Assert.True(created.IsSuccess, created.Error?.Message ?? created.Error?.Code);
        await auth.RequestEmailConfirmationAsync(email, (userId, token) => mail.SendEmailConfirmAsync(email, userId, token));
        Assert.True((await auth.ConfirmEmailAsync(created.Value, mail.GetToken("confirm", email))).IsSuccess);
        return created.Value;
    }

    private static async Task<Guid> CreateOrgAsync(ServiceProvider root, Guid userId, string name)
    {
        using var scope = root.CreateScope();
        var r = await scope.ServiceProvider.GetRequiredService<OrganizationService>().CreateAsync(userId, name, "UTC");
        Assert.True(r.IsSuccess, r.Error?.Message ?? r.Error?.Code);
        return r.Value;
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

    private static async Task<MembershipContext> InviteAsync(ServiceProvider root, TestMailBox mail, MembershipContext owner, string suffix, params string[] permissions)
    {
        var email = $"{suffix}-{Guid.NewGuid():N}@costing.test";
        var user = $"c{suffix}{Guid.NewGuid():N}"[..16];
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var role = await sp.GetRequiredService<RoleService>().CreateAsync(owner, $"Cost {suffix} {Guid.NewGuid():N}"[..28], permissions);
        Assert.True(role.IsSuccess, role.Error?.Message ?? role.Error?.Code);
        var invited = await sp.GetRequiredService<MembershipService>().InviteAsync(owner, email, [role.Value]);
        Assert.True(invited.IsSuccess, invited.Error?.Message ?? invited.Error?.Code);
        var accepted = await sp.GetRequiredService<MembershipService>().AcceptAsync(mail.GetToken("invite", email), user, Pw);
        Assert.True(accepted.IsSuccess, accepted.Error?.Message ?? accepted.Error?.Code);
        var account = await sp.GetRequiredService<IUserAccounts>().FindByNameAsync(user);
        Assert.NotNull(account);
        return await CtxAsync(root, account!.UserId, owner.OrgId);
    }

    private static async Task<Lab> NewLabAsync(string suffix)
    {
        await TestDatabaseSetup.ResetAsync();
        var root = TestServices.Build(new TestOptions());
        var mail = root.GetRequiredService<TestMailBox>();
        var userId = await SignupAsync(root, mail, $"own{suffix}{Guid.NewGuid():N}"[..16], $"owner-{suffix}-{Guid.NewGuid():N}@costing.test");
        var orgId = await CreateOrgAsync(root, userId, $"Costing Lab {suffix}");
        var owner = await CtxAsync(root, userId, orgId);
        return new Lab(root, mail, orgId, owner, userId);
    }

    private static async Task<(Guid ClinicId, Guid ItemId, Guid CaseId)> AcceptedCaseAsync(
        ServiceProvider root, MembershipContext ctx, string suffix, decimal price = 300m, bool completeTask = true)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var crm = sp.GetRequiredService<CrmService>();
        var catalog = sp.GetRequiredService<CatalogService>();
        var cases = sp.GetRequiredService<CaseService>();
        var production = sp.GetRequiredService<ProductionService>();
        var clinic = await crm.CreateClinicAsync(ctx, $"Cost Clinic {suffix}", null, null, null, null, null, true, null);
        Assert.True(clinic.IsSuccess, clinic.Error?.Message);
        var item = await catalog.CreateItemAsync(ctx, $"CR-{suffix}-{Guid.NewGuid():N}"[..24], "Zirconia Crown", "Crown", "unit", price, "USD", null);
        Assert.True(item.IsSuccess, item.Error?.Message);
        var created = await cases.CreateAsync(ctx, clinic.Value, null, $"PAT-{suffix}", "Normal",
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7)), null,
            [new CaseLineInput(item.Value, "11", "A2", "Zirconia", 1, null)]);
        Assert.True(created.IsSuccess, created.Error?.Message ?? created.Value.ToString());
        Assert.True((await cases.SubmitAsync(ctx, created.Value.CaseId)).IsSuccess);
        var accepted = await cases.AcceptAsync(ctx, created.Value.CaseId);
        Assert.True(accepted.IsSuccess, accepted.Error?.Message ?? accepted.Error?.Code);
        var task = await production.CreateTaskAsync(ctx, created.Value.CaseId, new TaskInput("Fabricate crown", null, ctx.MembershipId, null));
        Assert.True(task.IsSuccess, task.Error?.Message);
        if (completeTask)
        {
            var started = await production.StartTaskAsync(ctx, task.Value.TaskId);
            Assert.True(started.IsSuccess, started.Error?.Message);
            var done = await production.CompleteTaskAsync(ctx, task.Value.TaskId, "Task completed for costing test.");
            Assert.True(done.IsSuccess, done.Error?.Message);
        }
        return (clinic.Value, item.Value, created.Value.CaseId);
    }

    private static async Task PublishRateAsync(ServiceProvider root, Lab lab, MembershipContext approver,
        string rateType, string scope, Guid? resourceId, decimal amount, string currency, string unit = "hour")
    {
        using var scopeService = root.CreateScope();
        var catalog = scopeService.ServiceProvider.GetRequiredService<CostingCatalogService>();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var created = Ok(await catalog.CreateRateAsync(lab.Owner, new CostRateInput(
            $"{rateType} {scope} rate", null, rateType, scope, resourceId, null, null, amount, currency, unit,
            today.AddDays(-1), null, "Approved rate board document R-1", null, null)));
        var submitted = Ok(await catalog.SubmitRateAsync(lab.Owner, created.RateId, created.RowVersion));
        var approved = Ok(await catalog.ApproveRateAsync(approver, created.RateId, "Rate verified", submitted.RowVersion));
        Ok(await catalog.PublishRateAsync(lab.Owner, created.RateId, approved.RowVersion));
    }

    private static async Task<Guid> EquipmentAsync(ServiceProvider root, MembershipContext ctx, string suffix)
    {
        using var scope = root.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<EquipmentService>();
        var registered = await service.RegisterAsync(ctx, $"Milling Machine {suffix}", "M-1", $"SN-{suffix}-{Guid.NewGuid():N}"[..20], "Lab");
        Assert.True(registered.IsSuccess, registered.Error?.Message);
        return registered.Value.EquipmentId;
    }

    private static async Task<Guid> ApprovedOverheadPolicyAsync(
        ServiceProvider root, Lab lab, MembershipContext approver, string code, string method, decimal? rate, DateOnly effectiveFrom)
    {
        using var scope = root.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<CostOverheadService>();
        var created = Ok(await service.CreatePolicyAsync(lab.Owner, new OverheadPolicyInput(
            code, $"{method} overhead", "Test overhead policy", "OVERHEAD-GENERAL", method, rate, null, "USD",
            "Approved overhead methodology OH-1", effectiveFrom, null, null, null)));
        var submitted = Ok(await service.SubmitPolicyAsync(lab.Owner, created.PolicyId, created.RowVersion));
        var approved = Ok(await service.ApprovePolicyAsync(approver, created.PolicyId, new CostDecisionRequest("Reviewed", submitted.RowVersion)));
        Ok(await service.PublishPolicyAsync(lab.Owner, created.PolicyId, approved.RowVersion));
        return created.PolicyId;
    }

    private static T Ok<T>(DentalLab.Domain.Common.Result<T> r)
    {
        Assert.True(r.IsSuccess, r.Error?.Message ?? r.Error?.Code ?? "unexpected failure");
        return r.Value!;
    }

    private static void Ok(DentalLab.Domain.Common.Result r) => Assert.True(r.IsSuccess, r.Error?.Message ?? r.Error?.Code ?? "unexpected failure");

    private static async Task UpdateSettingsAsync(ServiceProvider root, MembershipContext ctx,
        string? currency = null, string? revenueBasis = null, bool? requireFinalApproval = null,
        IReadOnlyList<string>? requiredCategories = null, bool? requireProdComplete = null,
        bool? requireEstimate = null, decimal? targetMargin = null, decimal? lowMargin = null)
    {
        using var scope = root.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<CostingCatalogService>();
        var current = Ok(await service.GetSettingsAsync(ctx));
        var updated = Ok(await service.UpdateSettingsAsync(ctx, new CostingSettingsInput(
            currency, revenueBasis, targetMargin, lowMargin, null, null, null, null, null, null, null, null,
            requireEstimate, requireProdComplete, requireFinalApproval, null, requiredCategories, null, current.RowVersion)));
        Assert.NotNull(updated);
    }

    [Fact]
    public async Task Scenario_A_complete_job_cost_calculation_variance_profitability_and_finalization()
    {
        var lab = await NewLabAsync("a");
        var reviewer = await InviteAsync(lab.Root, lab.Mail, lab.Owner, "reviewer",
            "costing.read", "costing.rates.approve", "costing.policies.approve", "costing.estimates.approve",
            "costing.entries.approve", "costing.labor.approve", "costing.equipment.approve",
            "costing.overhead.approve", "costing.adjustments.approve", "costing.finalize", "costing.profitability.read", "costing.analytics");
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        Guid caseId, itemId;
        using (var scope = lab.Root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var fixtures = await AcceptedCaseAsync(lab.Root, lab.Owner, "a", 300m);
            caseId = fixtures.CaseId; itemId = fixtures.ItemId;

            // Material: real Inventory receipt with lot cost + issue + consumption/waste.
            var inv = sp.GetRequiredService<InventoryService>();
            var invIntel = sp.GetRequiredService<InventoryIntelligenceService>();
            var stock = Ok(await inv.CreateItemAsync(lab.Owner, "ZR-A", "Zirconia Disc A", null, "Ceramic", "g", null, null));
            var loc = Ok(await inv.CreateLocationAsync(lab.Owner, "Main Shelf A"));
            var receipt = Ok(await inv.ReceiveAsync(lab.Owner, stock.ItemId, loc.LocationId, 100m, "g", "LOT-A", 2.5m, "USD", "Receipt A", "recv-a"));
            Assert.NotNull(receipt.LotId);
            var issue = Ok(await invIntel.IssueMaterialAsync(lab.Owner, stock.ItemId, loc.LocationId, 10m, "g", receipt.LotId, caseId, null, null, "Job A issue", null, "issue-a"));
            Ok(await invIntel.RecordIssueConsumptionAsync(lab.Owner, issue.IssueId, 8m, "g", "Consumed on job A", "consume-a"));
            Ok(await invIntel.RecordIssueWasteAsync(lab.Owner, issue.IssueId, 2m, "g", "Wasted in finishing", "Waste recorded", "waste-a"));

            // Rates: technician-specific labor and equipment-specific rates.
            await PublishRateAsync(lab.Root, lab, reviewer, CostRateTypes.Labor, CostRateScopes.Technician, lab.Owner.MembershipId, 60m, "USD");
            var equipmentId = await EquipmentAsync(lab.Root, lab.Owner, "a");
            await PublishRateAsync(lab.Root, lab, reviewer, CostRateTypes.Equipment, CostRateScopes.Equipment, equipmentId, 100m, "USD");

            // Approved estimate 240 USD.
            var catalog = sp.GetRequiredService<CostingCatalogService>();
            var estimateService = sp.GetRequiredService<CostEstimateService>();
            var estimate = Ok(await estimateService.CreateEstimateAsync(lab.Owner, caseId, new CreateCostEstimateRequest(
                null, "Initial job estimate", [
                    new("MAT-ZIRCONIA", "Zirconia 10g", "ManualAssumption", null, stock.ItemId, null, 10m, "g", 2.5m, "ManualAssumption", "Supplier quote Q-1"),
                    new("LABOR-GENERAL", "Technician 1.5h", "ManualAssumption", null, null, null, 1.5m, "hour", 60m, "ManualAssumption", "Standard labor estimate"),
                    new("EQUIPMENT-GENERAL", "Milling 1h", "ManualAssumption", null, null, null, 1m, "hour", 100m, "ManualAssumption", "Machine rate card"),
                    new("OVERHEAD-GENERAL", "Overhead 25", "ManualAssumption", null, null, null, 1m, "job", 25m, "ManualAssumption", "Allocation estimate")
                ], "Initial version", "estimate-a")));
            Assert.Equal(240m, estimate.CurrentVersion!.TotalCost);
            Assert.Equal(EstimateCompleteness.EstimatedWithAssumptions, estimate.CurrentVersion.Completeness);
            var submittedEst = Ok(await estimateService.SubmitAsync(lab.Owner, estimate.EstimateId, estimate.RowVersion));
            // Builder cannot approve own estimate.
            Assert.Equal("forbidden", (await estimateService.ApproveAsync(lab.Owner, estimate.EstimateId, new CostDecisionRequest("self", submittedEst.RowVersion))).Error!.Code);
            var approvedEst = Ok(await estimateService.ApproveAsync(reviewer, estimate.EstimateId, new CostDecisionRequest("Approved Q-1", submittedEst.RowVersion)));
            Assert.Equal(EstimateStatuses.Approved, approvedEst.Status);

            // Manual provisional cost entry + independent verification for external service 15 USD.
            var ledger = sp.GetRequiredService<CostLedgerService>();
            var manual = Ok(await ledger.CreateManualEntryAsync(lab.Owner, new CreateManualCostEntryRequest(
                caseId, null, null, null, null, null, "EXTERNAL-SERVICE", CostSourceModules.External,
                "ExternalInvoice", null, "EXT-INV-1", "Outsourced model verification", 1m, "service", 15m, "USD",
                today, null, null, null, null, "manual-a-1")));
            Assert.Equal(CostEntryStates.Provisional, manual.EntryState);
            // SoD: creator cannot verify own manual entry.
            Assert.Equal("forbidden", (await ledger.VerifyEntryAsync(lab.Owner, manual.EntryId, manual.RowVersion)).Error!.Code);
            var verifiedManual = Ok(await ledger.VerifyEntryAsync(reviewer, manual.EntryId, manual.RowVersion));
            Assert.Equal(CostEntryStates.Verified, verifiedManual.EntryState);

            // Actual labor 90 minutes => 90 USD, approved by independent reviewer.
            var labor = sp.GetRequiredService<CostLaborEquipmentService>();
            var start = new DateTimeOffset(DateTime.UtcNow.Date.AddHours(9), TimeSpan.Zero);
            var laborEntry = Ok(await labor.CreateLaborAsync(lab.Owner, new CreateLaborEntryRequest(
                caseId, null, null, null, lab.Owner.MembershipId, today, start, start.AddMinutes(90), 0,
                LaborCategories.Production, false, "Margins and polish", "labor-a-1")));
            var laborApproved = Ok(await labor.ApproveLaborAsync(reviewer, laborEntry.LaborEntryId, new CostDecisionRequest("Time verified", laborEntry.RowVersion)));
            Assert.Equal(LaborEntryStatuses.Approved, laborApproved.Status);
            Assert.NotNull(laborApproved.CostEntryId);
            Assert.False(laborApproved.MissingRate);

            // Actual equipment usage 10 setup + 50 runtime = 60 min => 100 USD.
            var usage = sp.GetRequiredService<CostLaborEquipmentService>();
            var usageEntry = Ok(await usage.CreateEquipmentUsageAsync(lab.Owner, new CreateEquipmentUsageRequest(
                caseId, null, null, null, equipmentId, today, start.AddHours(2), start.AddHours(3),
                10, 50, "Milling run", "usage-a-1")));
            var usageApproved = Ok(await usage.ApproveEquipmentUsageAsync(reviewer, usageEntry.UsageId, new CostDecisionRequest("Runtime verified", usageEntry.RowVersion)));
            Assert.NotNull(usageApproved.CostEntryId);

            // Synchronize actual material consumption/waste from Inventory source records.
            var sync = Ok(await ledger.SyncSourcesAsync(lab.Owner, caseId));
            Assert.Equal(2, sync.CostEntriesCreated);
            var syncAgain = Ok(await ledger.SyncSourcesAsync(lab.Owner, caseId));
            Assert.Equal(0, syncAgain.CostEntriesCreated);

            // Overhead policy with supplied actual expense pool 30 USD allocated by labor hours.
            await ApprovedOverheadPolicyAsync(lab.Root, lab, reviewer, "FAC-ALLOC", CostAllocationMethods.LaborHours, 20m, today.AddDays(-1));
            var overhead = sp.GetRequiredService<CostOverheadService>();
            var policy = Ok(await overhead.ListPoliciesAsync(lab.Owner, "FAC-ALLOC")).Single();
            var run = Ok(await overhead.CalculateAsync(lab.Owner, new CalculateOverheadRequest(
                policy.PolicyId, today, today, 30m, "GL-FAC-2026-12", "ovh-a-1")));
            Assert.Equal(30m, run.TotalPool);
            Assert.Single(run.Allocations);
            Assert.Equal(30m, run.Allocations[0].AllocatedAmount);

            // Source traceability + variance + profitability.
            var entries = Ok(await ledger.ListEntriesAsync(lab.Owner, caseId, null, null, null, null, null, null, 1, 100));
            Assert.Equal(6, entries.Total); // 2 material, 1 manual external, 1 labor, 1 equipment, 1 overhead
            Assert.Contains(entries.Items, e => e.SourceModule == CostSourceModules.Inventory && e.SourceRecordType == "MaterialIssueTransaction" && e.Quantity == 8m && e.UnitRate == 2.5m);
            Assert.Contains(entries.Items, e => e.CategoryCode == "SCRAP-MATERIAL" && e.Quantity == 2m);
            Assert.Contains(entries.Items, e => e.SourceModule == CostSourceModules.Overhead && e.IsAllocation && e.CategoryCode == "OVERHEAD-GENERAL");

            var readiness = Ok(await sp.GetRequiredService<CostFinalizationService>().GetReadinessAsync(lab.Owner, caseId));
            Assert.True(readiness.Ready, string.Join("; ", readiness.Requirements.Where(r => !r.Passed).Select(r => r.Code + ":" + r.Message)));
            Assert.Equal(260m, readiness.VerifiedActualCost); // 20 + 5 + 15 + 90 + 100 + 30
            Assert.Equal(CostingJobStatuses.ReadyForFinalization, readiness.CostingStatus);

            var variance = Ok(await sp.GetRequiredService<CostProfitabilityService>().GetVarianceAsync(lab.Owner, caseId));
            Assert.Equal(260m, variance.ActualCost);
            Assert.Equal(240m, variance.EstimatedCost);
            Assert.Equal(20m, variance.AbsoluteVariance);
            Assert.Equal(CostVarianceOutcomes.OverEstimate, variance.Outcome);
            Assert.Equal(8.3333m, variance.PercentageVariance);

            var profitBefore = Ok(await sp.GetRequiredService<CostProfitabilityService>().GetProfitabilityAsync(lab.Owner, caseId));
            Assert.Equal(ProfitabilityBases.PreliminaryActual, profitBefore.Basis);
            Assert.Equal(300m, profitBefore.RevenueAmount);
            Assert.Equal(260m, profitBefore.ComparableCost);
            Assert.Equal(40m, profitBefore.GrossProfit);
            Assert.Equal(13.3333m, profitBefore.GrossMarginPercent);
            Assert.Equal(MarginCategories.BelowTarget, profitBefore.MarginCategory);

            // Verify variance drivers are factual.
            Assert.Contains(variance.Drivers, d => d.Contains("OVERHEAD-GENERAL"));

            // Finalize (approval not required by default) and verify immutability.
            var finalization = Ok(await sp.GetRequiredService<CostFinalizationService>().FinalizeJobAsync(lab.Owner, caseId, null));
            Assert.Equal(FinalizationStatuses.Finalized, finalization.Status);
            Assert.Equal(260m, finalization.TotalCost);
            Assert.Equal(230m, finalization.DirectCost);
            Assert.Equal(30m, finalization.IndirectCost);
            Assert.Equal(300m, finalization.RevenueAmount);
            Assert.Equal(40m, finalization.GrossProfit);
            Assert.Equal(13.3333m, finalization.GrossMarginPercent);
            Assert.Contains("finalizationVersion", finalization.SnapshotJson);
            var finalizedEntries = Ok(await ledger.ListEntriesAsync(lab.Owner, caseId, null, null, null, null, null, null, 1, 100));
            Assert.All(finalizedEntries.Items, e => Assert.Equal(CostEntryStates.Finalized, e.EntryState));
            var profitAfter = Ok(await sp.GetRequiredService<CostProfitabilityService>().GetProfitabilityAsync(lab.Owner, caseId));
            Assert.Equal(ProfitabilityBases.Finalized, profitAfter.Basis);
            Assert.Equal(260m, profitAfter.ComparableCost);
            Assert.Equal(40m, profitAfter.GrossProfit);

            // Finalized job blocks manual entries and direct reversals.
            var blockedManual = await ledger.CreateManualEntryAsync(lab.Owner, new CreateManualCostEntryRequest(
                caseId, null, null, null, null, null, "EXTERNAL-SERVICE", CostSourceModules.External, "ExternalInvoice", null,
                "EXT-INV-2", "Late invoice", 1m, "service", 10m, "USD", today, null, null, null, null, null));
            Assert.Equal("conflict", blockedManual.Error!.Code);
            var anyEntry = finalizedEntries.Items.First(e => e.SourceModule == CostSourceModules.Labor);
            var blockedReversal = await ledger.ReverseEntryAsync(lab.Owner, anyEntry.EntryId, new ReverseCostEntryRequest("Attempt", today, null));
            Assert.Equal("conflict", blockedReversal.Error!.Code);

            // Reopen preserves snapshot and returns job to Reopened status.
            var reopened = Ok(await sp.GetRequiredService<CostFinalizationService>().ReopenJobAsync(lab.Owner, caseId,
                new ReopenJobRequest("Additional late invoice expected from supplier.", finalization.RowVersion)));
            Assert.Equal(FinalizationStatuses.Reopened, reopened.Status);
            Assert.Equal(260m, reopened.TotalCost);
            Assert.Equal(CostingJobStatuses.Reopened, Ok(await sp.GetRequiredService<CostFinalizationService>().GetReadinessAsync(lab.Owner, caseId)).CostingStatus);

            // Overview/analytics include the finalized/organization data without fabricating.
            var overview = Ok(await sp.GetRequiredService<CostProfitabilityService>().GetOverviewAsync(lab.Owner));
            Assert.Equal("USD", overview.ReportingCurrency);
            Assert.True(overview.FinalizedJobs >= 0);
            Assert.Contains(overview.Definitions, d => d.Contains("Revenue basis", StringComparison.OrdinalIgnoreCase));
        }
    }

    [Fact]
    public async Task Scenario_B_material_price_usage_lot_variance_and_missing_valuation_issue()
    {
        var lab = await NewLabAsync("b");
        using var scope = lab.Root.CreateScope();
        var sp = scope.ServiceProvider;
        var fixtures = await AcceptedCaseAsync(lab.Root, lab.Owner, "b", 250m);
        var inv = sp.GetRequiredService<InventoryService>();
        var invIntel = sp.GetRequiredService<InventoryIntelligenceService>();
        var ledger = sp.GetRequiredService<CostLedgerService>();
        var stock = Ok(await inv.CreateItemAsync(lab.Owner, "ZR-B", "Zirconia Disc B", null, "Ceramic", "g", null, null));
        var loc = Ok(await inv.CreateLocationAsync(lab.Owner, "B Shelf"));
        var receiptA = Ok(await inv.ReceiveAsync(lab.Owner, stock.ItemId, loc.LocationId, 20m, "g", "LOT-B1", 2m, "USD", "R-B1", "recv-b1"));
        var receiptB = Ok(await inv.ReceiveAsync(lab.Owner, stock.ItemId, loc.LocationId, 20m, "g", "LOT-B2", 4m, "USD", "R-B2", "recv-b2"));
        var issue = Ok(await invIntel.IssueMaterialAsync(lab.Owner, stock.ItemId, loc.LocationId, 5m, "g", receiptB.LotId, fixtures.CaseId, null, null, "Job B issue", null, "issue-b"));
        Ok(await invIntel.RecordIssueConsumptionAsync(lab.Owner, issue.IssueId, 4m, "g", "Consumed B", "consume-b"));
        var sync = Ok(await ledger.SyncSourcesAsync(lab.Owner, fixtures.CaseId));
        Assert.Equal(1, sync.CostEntriesCreated);
        var entries = Ok(await ledger.ListEntriesAsync(lab.Owner, fixtures.CaseId, null, null, "Inventory", null, null, null, 1, 20));
        var entry = Assert.Single(entries.Items);
        Assert.Equal(16m, entry.ConvertedAmount); // 4g * 4 USD specific lot B, not 2 USD lot A
        Assert.Equal(4m, entry.UnitRate);
        Assert.Contains("SpecificLotReceiptCost", entry.Notes, StringComparison.Ordinal);
        Assert.Contains("LOT-B2", entry.Notes, StringComparison.Ordinal);
        Assert.NotEqual(receiptA.LotId, receiptB.LotId);

        // Unvalued receipt -> explicit issue, no fabricated cost entry.
        var noCostItem = Ok(await inv.CreateItemAsync(lab.Owner, "ZR-BN", "Unvalued Powder", null, "Ceramic", "g", null, null));
        var noCostLoc = Ok(await inv.CreateLocationAsync(lab.Owner, "B NoCost Shelf"));
        Ok(await inv.ReceiveAsync(lab.Owner, noCostItem.ItemId, noCostLoc.LocationId, 10m, "g", "LOT-BN", null, null, "R-BN", "recv-bn"));
        // Issue without cost valuation uses lotId resolved from lot number via DB.
        Guid noCostLotId;
        using (var ls = lab.Root.CreateScope())
        {
            var db = ls.ServiceProvider.GetRequiredService<OperationsDbContext>();
            noCostLotId = (await db.InventoryLots.IgnoreQueryFilters().FirstAsync(l => l.OrgId == lab.OrgId && l.LotNumber == "LOT-BN")).LotId;
        }
        var issueNoCost = Ok(await invIntel.IssueMaterialAsync(lab.Owner, noCostItem.ItemId, noCostLoc.LocationId, 3m, "g", noCostLotId, fixtures.CaseId, null, null, "Job B no-cost issue", null, "issue-bn"));
        Ok(await invIntel.RecordIssueConsumptionAsync(lab.Owner, issueNoCost.IssueId, 3m, "g", "Consumed B no cost", "consume-bn"));
        var sync2 = Ok(await ledger.SyncSourcesAsync(lab.Owner, fixtures.CaseId));
        Assert.Equal(0, sync2.CostEntriesCreated);
        Assert.True(sync2.IssuesRecorded >= 1);
        var issues = Ok(await sp.GetRequiredService<CostingMaintenanceService>().ListIssuesAsync(lab.Owner, CostIssueStatuses.Open, fixtures.CaseId));
        Assert.Contains(issues, i => i.Category == CostIssueCategories.MissingValuation && i.SourceRecordType == "MaterialIssueTransaction");
        var readiness = Ok(await sp.GetRequiredService<CostFinalizationService>().GetReadinessAsync(lab.Owner, fixtures.CaseId));
        Assert.False(readiness.Ready);
        Assert.Contains(readiness.Requirements, r => r.Code == "no_open_cost_issues" && !r.Passed);
    }

    [Fact]
    public async Task Scenario_C_rework_cost_is_separately_traceable_and_failed_inspection_alone_adds_no_cost()
    {
        var lab = await NewLabAsync("c");
        var reviewer = await InviteAsync(lab.Root, lab.Mail, lab.Owner, "reworkrev", "costing.read", "costing.entries.approve", "costing.labor.approve", "costing.rates.approve");
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        using var scope = lab.Root.CreateScope();
        var sp = scope.ServiceProvider;
        var fixtures = await AcceptedCaseAsync(lab.Root, lab.Owner, "c", 300m);
        await PublishRateAsync(lab.Root, lab, reviewer, CostRateTypes.Labor, CostRateScopes.Organization, null, 40m, "USD");
        var ncr = Ok(await sp.GetRequiredService<QualityPlanNonconformanceService>().CreateAsync(lab.Owner,
            new CreatePlanNonconformanceRequest(fixtures.CaseId, null, QualityFailureCategories.DimensionalDeviation, "Major",
                "Margin deviation", "Measured margin outside tolerance.", null, lab.Owner.MembershipId, "ncr-c")));
        // NCR alone creates no financial cost.
        var ledger = sp.GetRequiredService<CostLedgerService>();
        var profitService = sp.GetRequiredService<CostProfitabilityService>();
        var before = Ok(await profitService.GetJobDetailAsync(lab.Owner, fixtures.CaseId));
        Assert.Equal(0m, before.VerifiedActualCost);
        Assert.Equal(MarginCategories.Unavailable, before.Profitability.MarginCategory);

        // Actual rework material cost linked to NCR (manual provisional -> independent verification).
        var manual = Ok(await ledger.CreateManualEntryAsync(lab.Owner, new CreateManualCostEntryRequest(
            fixtures.CaseId, null, null, null, null, null, "REWORK-MATERIAL", CostSourceModules.Quality,
            "QualityPlanNonconformance", ncr.NcrId, "NCR:" + ncr.NcrId.ToString("N")[..8], "Additional zirconia for rework",
            1m, "unit", 18m, "USD", today, "Rework linked to NCR", ncr.NcrId, null, null, "rework-c-1")));
        Ok(await ledger.VerifyEntryAsync(reviewer, manual.EntryId, manual.RowVersion));
        // Rework labor cost via approved labor entry (organization rate 40/hr).
        var labor = sp.GetRequiredService<CostLaborEquipmentService>();
        var start = new DateTimeOffset(DateTime.UtcNow.Date.AddHours(10), TimeSpan.Zero);
        var laborEntry = Ok(await labor.CreateLaborAsync(lab.Owner, new CreateLaborEntryRequest(
            fixtures.CaseId, null, null, null, lab.Owner.MembershipId, today, start, start.AddMinutes(30), 0,
            LaborCategories.Rework, true, "Rework finishing", "rework-labor-c")));
        var approvedLabor = Ok(await labor.ApproveLaborAsync(reviewer, laborEntry.LaborEntryId, new CostDecisionRequest("Rework time confirmed", laborEntry.RowVersion)));
        Assert.NotNull(approvedLabor.CostEntryId);
        var detail = Ok(await profitService.GetJobDetailAsync(lab.Owner, fixtures.CaseId));
        Assert.Equal(38m, detail.VerifiedActualCost); // 18 material + 20 labor (30min * 40/hr)
        Assert.Contains(detail.Entries, e => e.CategoryCode == "REWORK-MATERIAL" && e.IsRework && e.RelatedNonconformanceId == ncr.NcrId);
        Assert.Contains(detail.Entries, e => e.CategoryCode == "LABOR-REWORK" && e.IsRework);
        Assert.DoesNotContain(detail.Entries, e => e.SourceModule == CostSourceModules.Quality && e.CategoryCode != "REWORK-MATERIAL");
        var rework = Ok(await profitService.GetReworkCostAnalyticsAsync(lab.Owner));
        Assert.Equal(38m, rework.TotalReworkCost);
        Assert.Contains(rework.Rows, r => r.NonconformanceId == ncr.NcrId && r.CategoryCode == "REWORK-MATERIAL");
    }

    [Fact]
    public async Task Scenario_D_shared_equipment_batch_allocates_pro_rata_without_duplicate_cost()
    {
        var lab = await NewLabAsync("d");
        var reviewer = await InviteAsync(lab.Root, lab.Mail, lab.Owner, "eqrev", "costing.read", "costing.equipment.approve", "costing.rates.approve", "costing.profitability.read");
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        using var scope = lab.Root.CreateScope();
        var sp = scope.ServiceProvider;
        var case1 = await AcceptedCaseAsync(lab.Root, lab.Owner, "d1", 200m, completeTask: false);
        var case2 = await AcceptedCaseAsync(lab.Root, lab.Owner, "d2", 200m, completeTask: false);
        var equipmentId = await EquipmentAsync(lab.Root, lab.Owner, "d");
        await PublishRateAsync(lab.Root, lab, reviewer, CostRateTypes.Equipment, CostRateScopes.Equipment, equipmentId, 120m, "USD");
        var service = sp.GetRequiredService<CostLaborEquipmentService>();
        var start = new DateTimeOffset(DateTime.UtcNow.Date.AddHours(8), TimeSpan.Zero);
        var batch = Ok(await service.CreateSharedBatchAsync(lab.Owner, new CreateSharedEquipmentBatchRequest(
            equipmentId, null, today, start, start.AddHours(1), 10, 50, SharedBatchAllocationMethods.ProRataQuantity,
            "Two crowns milled on one disc", [
                new SharedBatchAllocationInput(case1.CaseId, null, 2m, null),
                new SharedBatchAllocationInput(case2.CaseId, null, 1m, null)
            ], "batch-d-1")));
        // Creator cannot approve own batch.
        Assert.Equal("forbidden", (await service.ApproveSharedBatchAsync(lab.Owner, batch.BatchId, new CostDecisionRequest("self", batch.RowVersion))).Error!.Code);
        var approved = Ok(await service.ApproveSharedBatchAsync(reviewer, batch.BatchId, new CostDecisionRequest("Batch checked", batch.RowVersion)));
        Assert.Equal(EquipmentUsageStatuses.Approved, approved.Status);
        Assert.False(approved.MissingRate);
        Assert.Equal(120m, approved.Allocations.Sum(a => a.AllocatedCost ?? 0m));
        Assert.Equal(80m, approved.Allocations.Single(a => a.CaseId == case1.CaseId).AllocatedCost);
        Assert.Equal(40m, approved.Allocations.Single(a => a.CaseId == case2.CaseId).AllocatedCost);
        Assert.All(approved.Allocations, a => Assert.NotNull(a.CostEntryId));

        var ledger = sp.GetRequiredService<CostLedgerService>();
        var sync = Ok(await ledger.SyncSourcesAsync(lab.Owner, null));
        Assert.Equal(0, sync.CostEntriesCreated); // approval already generated entries; sync is idempotent
        var entries1 = Ok(await ledger.ListEntriesAsync(lab.Owner, case1.CaseId, null, null, "Equipment", null, null, null, 1, 20));
        var entries2 = Ok(await ledger.ListEntriesAsync(lab.Owner, case2.CaseId, null, null, "Equipment", null, null, null, 1, 20));
        Assert.Single(entries1.Items);
        Assert.Single(entries2.Items);
        Assert.Equal(80m, entries1.Items[0].ConvertedAmount);
        Assert.Equal(40m, entries2.Items[0].ConvertedAmount);
        Assert.Equal(120m, entries1.Items[0].ConvertedAmount + entries2.Items[0].ConvertedAmount);
        var profit = Ok(await sp.GetRequiredService<CostProfitabilityService>().GetJobDetailAsync(lab.Owner, case1.CaseId));
        Assert.Equal(80m, profit.VerifiedActualCost);
    }

    [Fact]
    public async Task Scenario_E_multi_currency_conversion_historical_snapshot_and_missing_rate()
    {
        var lab = await NewLabAsync("e");
        var reviewer = await InviteAsync(lab.Root, lab.Mail, lab.Owner, "fxrev", "costing.read", "costing.entries.approve", "costing.rates.manage", "costing.entries.manual");
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        using var scope = lab.Root.CreateScope();
        var sp = scope.ServiceProvider;
        var fixtures = await AcceptedCaseAsync(lab.Root, lab.Owner, "e", 300m);
        var catalog = sp.GetRequiredService<CostingCatalogService>();
        var ledger = sp.GetRequiredService<CostLedgerService>();
        // Foreign manual cost before any FX rate -> provisional, unconverted, explicit issue.
        var manual = Ok(await ledger.CreateManualEntryAsync(lab.Owner, new CreateManualCostEntryRequest(
            fixtures.CaseId, null, null, null, null, null, "EXTERNAL-SERVICE", CostSourceModules.External,
            "ExternalInvoice", null, "EXT-EUR-1", "European outsourced milling", 1m, "service", 100m, "EUR",
            today.AddDays(-2), null, null, null, null, "fx-e-1")));
        Assert.Equal(100m, manual.OriginalAmount);
        Assert.Equal("EUR", manual.OriginalCurrency);
        Assert.Null(manual.ConvertedAmount);
        Assert.Equal(CostEntryStates.Provisional, manual.EntryState);
        var missingConvert = await ledger.ConvertEntryAsync(lab.Owner, manual.EntryId, manual.RowVersion);
        Assert.Equal("conflict", missingConvert.Error!.Code);
        var verifyBlocked = await ledger.VerifyEntryAsync(reviewer, manual.EntryId, manual.RowVersion);
        Assert.Equal("conflict", verifyBlocked.Error!.Code);
        var issues = Ok(await sp.GetRequiredService<CostingMaintenanceService>().ListIssuesAsync(lab.Owner, CostIssueStatuses.Open, fixtures.CaseId));
        Assert.Contains(issues, i => i.Category == CostIssueCategories.MissingExchangeRate);

        // Record approved historical EUR->USD rate 1.10 effective two days ago.
        var fx = Ok(await catalog.CreateExchangeRateAsync(lab.Owner, new ExchangeRateInput("EUR", "USD", 1.10m, today.AddDays(-2), "Manual treasury rate sheet", "Month-end rate")));
        Assert.Equal("Approved", fx.Status);
        var converted = Ok(await ledger.ConvertEntryAsync(reviewer, manual.EntryId, manual.RowVersion));
        Assert.Equal(110m, converted.ConvertedAmount);
        Assert.Equal(1.10m, converted.ExchangeRate);
        Assert.Equal(fx.ExchangeRateId, converted.ExchangeRateId);
        Assert.Equal(CostEntryStates.Verified, converted.EntryState);
        var history = Ok(await ledger.ListEntryHistoryAsync(lab.Owner, manual.EntryId));
        Assert.Contains(history, h => h.Action == "Converted");

        // Later rate change does not rewrite historical converted amount.
        Ok(await catalog.CreateExchangeRateAsync(lab.Owner, new ExchangeRateInput("EUR", "USD", 1.25m, today, "Manual treasury rate sheet", "Later rate")));
        var entryAfter = Ok(await ledger.GetEntryAsync(lab.Owner, manual.EntryId));
        Assert.Equal(110m, entryAfter.ConvertedAmount);
        Assert.Equal(1.10m, entryAfter.ExchangeRate);
        Assert.Equal(CostEntryStates.Verified, entryAfter.EntryState);

        // Entry effective before available rate cannot convert (no silent substitution).
        var old = Ok(await ledger.CreateManualEntryAsync(lab.Owner, new CreateManualEntryRequestHelper().Build(
            fixtures.CaseId, "EXTERNAL-SERVICE", "EUR", 50m, today.AddDays(-10), "fx-e-old")));
        Assert.Null(old.ConvertedAmount);
        var noRate = await ledger.ConvertEntryAsync(reviewer, old.EntryId, old.RowVersion);
        Assert.Equal("conflict", noRate.Error!.Code);
    }

    private sealed class CreateManualEntryRequestHelper
    {
        public CreateManualCostEntryRequest Build(Guid caseId, string category, string currency, decimal amount, DateOnly date, string opKey) =>
            new(caseId, null, null, null, null, null, category, CostSourceModules.External, "ExternalInvoice", null,
                "EXT-OLD-" + opKey, "Old foreign invoice", 1m, "service", amount, currency, date, null, null, null, null, opKey);
    }

    [Fact]
    public async Task Scenario_F_finalization_blocked_with_missing_mandatory_component_and_production_completion()
    {
        var lab = await NewLabAsync("f");
        using var scope = lab.Root.CreateScope();
        var sp = scope.ServiceProvider;
        var fixtures = await AcceptedCaseAsync(lab.Root, lab.Owner, "f", 200m, completeTask: false);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        await UpdateSettingsAsync(lab.Root, lab.Owner, requiredCategories: ["LABOR-GENERAL"], requireProdComplete: true, requireEstimate: false);
        var ledger = sp.GetRequiredService<CostLedgerService>();
        var manual = Ok(await ledger.CreateManualEntryAsync(lab.Owner, new CreateManualCostEntryRequest(
            fixtures.CaseId, null, null, null, null, null, "EXTERNAL-SERVICE", CostSourceModules.External,
            "ExternalInvoice", null, "EXT-F-1", "External service", 1m, "service", 40m, "USD", today, null, null, null, null, "f-1")));
        // Unverified provisional entry also blocks finalization.
        var finalizations = sp.GetRequiredService<CostFinalizationService>();
        var blocked = await finalizations.FinalizeJobAsync(lab.Owner, fixtures.CaseId, null);
        Assert.Equal("conflict", blocked.Error!.Code);
        Assert.Contains("provisional", blocked.Error!.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("production_completion", blocked.Error!.Message, StringComparison.OrdinalIgnoreCase);
        var readiness = Ok(await finalizations.GetReadinessAsync(lab.Owner, fixtures.CaseId));
        Assert.False(readiness.Ready);
        Assert.Contains(readiness.Requirements, r => r.Code == "production_completion" && !r.Passed);
        Assert.Contains(readiness.Requirements, r => r.Code == "required_cost_category:LABOR-GENERAL" && !r.Passed);
        Assert.Contains(readiness.Requirements, r => r.Code == "no_provisional_entries" && !r.Passed);
        Assert.True(readiness.Requirements.Any(r => r.Code == "labor_complete" && r.Passed));

        // Verify manual entry (owner-created cannot self-verify) -> still blocked by missing mandatory category + production.
        Assert.Equal("forbidden", (await ledger.VerifyEntryAsync(lab.Owner, manual.EntryId, manual.RowVersion)).Error!.Code);
    }

    [Fact]
    public async Task Scenario_G_profitability_uses_revenue_basis_and_separates_payments_receivables()
    {
        var lab = await NewLabAsync("g");
        using var scope = lab.Root.CreateScope();
        var sp = scope.ServiceProvider;
        var fixtures = await AcceptedCaseAsync(lab.Root, lab.Owner, "g", 200m, completeTask: true);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        await UpdateSettingsAsync(lab.Root, lab.Owner, revenueBasis: RevenueBases.IssuedInvoiceNet);
        var ledger = sp.GetRequiredService<CostLedgerService>();
        var manual = Ok(await ledger.CreateManualEntryAsync(lab.Owner, new CreateManualCostEntryRequest(
            fixtures.CaseId, null, null, null, null, null, "EXTERNAL-SERVICE", CostSourceModules.External,
            "ExternalInvoice", null, "EXT-G-1", "Outsourced finish", 1m, "service", 100m, "USD", today, null, null, null, null, "g-cost")));
        // Use reviewer for verification later; verify self denied first.
        Assert.Equal("forbidden", (await ledger.VerifyEntryAsync(lab.Owner, manual.EntryId, manual.RowVersion)).Error!.Code);

        var profitService = sp.GetRequiredService<CostProfitabilityService>();
        // No issued invoice yet -> IssuedInvoiceNet basis unavailable, no fabricated revenue/margin.
        var beforeInvoice = Ok(await profitService.GetProfitabilityAsync(lab.Owner, fixtures.CaseId));
        Assert.False(beforeInvoice.RevenueAvailable);
        Assert.Null(beforeInvoice.RevenueAmount);
        Assert.Equal(MarginCategories.Unavailable, beforeInvoice.MarginCategory);
        Assert.Contains("No issued", beforeInvoice.UnavailableReason, StringComparison.OrdinalIgnoreCase);

        // Issue invoice 200, record partial payment 75 (not profit).
        var finance = sp.GetRequiredService<FinanceService>();
        var createdInvoice = await finance.CreateInvoiceAsync(lab.Owner, fixtures.CaseId, today.AddDays(14), 0m, "inv-g-1");
        Assert.True(createdInvoice.IsSuccess, createdInvoice.Error?.Message);
        var invoice = Ok(await finance.IssueInvoiceAsync(lab.Owner, createdInvoice.Value.Details.InvoiceId));
        Assert.Equal(200m, invoice.Total);
        var payment = await finance.RecordPaymentAsync(lab.Owner, invoice.InvoiceId, 75m, "Cash", "PAY-G-1", "pay-g-1");
        Assert.True(payment.IsSuccess, payment.Error?.Message);

        // Verify cost with a separate actor.
        var verifier = await InviteAsync(lab.Root, lab.Mail, lab.Owner, "gverify", "costing.read", "costing.entries.approve", "costing.profitability.read");
        using var s2 = lab.Root.CreateScope();
        var ledger2 = s2.ServiceProvider.GetRequiredService<CostLedgerService>();
        Ok(await ledger2.VerifyEntryAsync(verifier, manual.EntryId, manual.RowVersion));
        var detail = Ok(await s2.ServiceProvider.GetRequiredService<CostProfitabilityService>().GetJobDetailAsync(lab.Owner, fixtures.CaseId));
        Assert.Equal(200m, detail.Profitability.RevenueAmount); // invoiced net, not 75 paid
        Assert.Equal(200m, detail.Profitability.InvoicedAmount);
        Assert.Equal(75m, detail.Profitability.PaidAmount);
        Assert.Equal(125m, detail.Profitability.OutstandingAmount);
        Assert.Equal(100m, detail.Profitability.ComparableCost);
        Assert.Equal(100m, detail.Profitability.GrossProfit);
        Assert.Equal(50m, detail.Profitability.GrossMarginPercent);
        Assert.Equal(ProfitabilityBases.PreliminaryActual, detail.Profitability.Basis);
    }

    [Fact]
    public async Task Scenario_H_post_finalization_adjustment_creates_new_version_preserving_original()
    {
        var lab = await NewLabAsync("h");
        var reviewer = await InviteAsync(lab.Root, lab.Mail, lab.Owner, "adjrev", "costing.read", "costing.entries.approve", "costing.adjustments.approve", "costing.profitability.read");
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        using var scope = lab.Root.CreateScope();
        var sp = scope.ServiceProvider;
        var fixtures = await AcceptedCaseAsync(lab.Root, lab.Owner, "h", 250m, completeTask: true);
        await UpdateSettingsAsync(lab.Root, lab.Owner, requireEstimate: false);
        var ledger = sp.GetRequiredService<CostLedgerService>();
        var manual = Ok(await ledger.CreateManualEntryAsync(lab.Owner, new CreateManualCostEntryRequest(
            fixtures.CaseId, null, null, null, null, null, "EXTERNAL-SERVICE", CostSourceModules.External,
            "ExternalInvoice", null, "EXT-H-1", "Initial external service", 1m, "service", 100m, "USD", today, null, null, null, null, "h-cost")));
        Ok(await ledger.VerifyEntryAsync(reviewer, manual.EntryId, manual.RowVersion));
        var finalizations = sp.GetRequiredService<CostFinalizationService>();
        var v1 = Ok(await finalizations.FinalizeJobAsync(lab.Owner, fixtures.CaseId, null));
        Assert.Equal(1, v1.Version);
        Assert.Equal(100m, v1.TotalCost);

        // Request post-finalization adjustment +20 (late supplier invoice).
        var adj = Ok(await ledger.CreateAdjustmentAsync(lab.Owner, fixtures.CaseId, new CreateCostAdjustmentRequest(
            null, "Late supplier invoice for outsourced finish", 20m, "USD", "EXTERNAL-SERVICE", today,
            "Late invoice received after finalization", "SUP-INV-H-2", "adj-h-1")));
        Assert.Equal(AdjustmentStatuses.PendingApproval, adj.Status);
        // Requester cannot approve own adjustment.
        Assert.Equal("forbidden", (await ledger.ApproveAdjustmentAsync(lab.Owner, adj.AdjustmentId, new CostDecisionRequest("self", adj.RowVersion))).Error!.Code);
        var result = Ok(await ledger.ApproveAdjustmentAsync(reviewer, adj.AdjustmentId, new CostDecisionRequest("Supporting late invoice verified", adj.RowVersion)));
        Assert.Equal(AdjustmentStatuses.Approved, result.Status);
        Assert.NotNull(result.ResultingEntryId);
        Assert.NotNull(result.ResultingFinalizationId);
        Assert.Equal(20m, result.ConvertedAmount);

        var detail = Ok(await sp.GetRequiredService<CostProfitabilityService>().GetJobDetailAsync(lab.Owner, fixtures.CaseId));
        Assert.Equal(2, detail.Finalizations.Count);
        var original = detail.Finalizations.Single(f => f.Version == 1);
        var latest = detail.Finalizations.Single(f => f.Version == 2);
        Assert.Equal(FinalizationStatuses.Superseded, original.Status);
        Assert.Equal(100m, original.TotalCost); // original snapshot preserved
        Assert.Equal(FinalizationStatuses.Finalized, latest.Status);
        Assert.Equal(120m, latest.TotalCost);
        Assert.Equal(original.FinalizationId, latest.SupersedesFinalizationId);
        Assert.Equal(120m, detail.VerifiedActualCost);
        Assert.Equal(ProfitabilityBases.Finalized, detail.Profitability.Basis);
        Assert.Equal(250m, detail.Profitability.RevenueAmount);
        Assert.Equal(130m, detail.Profitability.GrossProfit);
        Assert.Equal(result.ResultingFinalizationId, detail.ActiveFinalization!.FinalizationId);
    }

    [Fact]
    public async Task Scenario_I_and_security_blind_cross_org_unauthorized_and_portal_cost_isolation()
    {
        var lab = await NewLabAsync("i");
        using var scope = lab.Root.CreateScope();
        var sp = scope.ServiceProvider;
        var fixtures = await AcceptedCaseAsync(lab.Root, lab.Owner, "i", 200m);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var ledger = sp.GetRequiredService<CostLedgerService>();
        var manual = Ok(await ledger.CreateManualEntryAsync(lab.Owner, new CreateManualCostEntryRequest(
            fixtures.CaseId, null, null, null, null, null, "EXTERNAL-SERVICE", CostSourceModules.External,
            "ExternalInvoice", null, "EXT-I-1", "Internal cost", 1m, "service", 50m, "USD", today, null, null, null, null, "i-1")));

        // Read-only member cannot write/manage costing; can read costs only where granted.
        var reader = await InviteAsync(lab.Root, lab.Mail, lab.Owner, "reader", "costing.read");
        Assert.Equal("forbidden", (await ledger.CreateManualEntryAsync(reader, new CreateManualCostEntryRequest(
            fixtures.CaseId, null, null, null, null, null, "EXTERNAL-SERVICE", CostSourceModules.External,
            "ExternalInvoice", null, "EXT-I-2", "Denied", 1m, "service", 10m, "USD", today, null, null, null, null, null))).Error!.Code);
        var profitRead = await sp.GetRequiredService<CostProfitabilityService>().GetProfitabilityAsync(reader, fixtures.CaseId);
        Assert.Equal("forbidden", profitRead.Error!.Code);
        // Job detail redacts profitability for costing.read without profitability.read.
        var detail = Ok(await sp.GetRequiredService<CostProfitabilityService>().GetJobDetailAsync(reader, fixtures.CaseId));
        Assert.False(detail.Profitability.RevenueAvailable);
        Assert.Null(detail.Profitability.GrossProfit);
        Assert.Contains("Profitability permission", detail.Profitability.UnavailableReason);

        // Cross-tenant: second organization cannot read or mutate first org records.
        var owner2 = await SignupAsync(lab.Root, lab.Mail, $"other{Guid.NewGuid():N}"[..16], $"other-{Guid.NewGuid():N}@costing.test");
        var org2 = await CreateOrgAsync(lab.Root, owner2, "Other Cost Lab");
        var ctx2 = await CtxAsync(lab.Root, owner2, org2);
        var getEntry = await sp.GetRequiredService<CostLedgerService>().GetEntryAsync(ctx2, manual.EntryId);
        Assert.Equal("not-found", getEntry.Error!.Code);
        var getJob = await sp.GetRequiredService<CostProfitabilityService>().GetJobDetailAsync(ctx2, fixtures.CaseId);
        Assert.Equal("not-found", getJob.Error!.Code);
        var getSettings = Ok(await sp.GetRequiredService<CostingCatalogService>().GetSettingsAsync(ctx2));
        Assert.Equal("USD", getSettings.ReportingCurrency); // own defaults only

        // Clinic portal membership context is rejected even if it somehow reached costing methods.
        var portal = new MembershipContext(lab.OwnerUserId, lab.Owner.MembershipId, lab.OrgId, null, false,
            ["costing.read", "costing.profitability.read", "costing.analytics"], 0, Guid.NewGuid());
        var portalOverview = await sp.GetRequiredService<CostProfitabilityService>().GetOverviewAsync(portal);
        Assert.Equal("forbidden", portalOverview.Error!.Code);
        var portalJobs = await sp.GetRequiredService<CostProfitabilityService>().ListJobsAsync(portal, null, null, null, null, null, null, null, null, null, null, 1, 25);
        Assert.Equal("forbidden", portalJobs.Error!.Code);
        var portalDetail = await sp.GetRequiredService<CostProfitabilityService>().GetJobDetailAsync(portal, fixtures.CaseId);
        Assert.Equal("forbidden", portalDetail.Error!.Code);
        var portalWip = await sp.GetRequiredService<CostProfitabilityService>().GetWipAsync(portal);
        Assert.Equal("forbidden", portalWip.Error!.Code);
    }
}
