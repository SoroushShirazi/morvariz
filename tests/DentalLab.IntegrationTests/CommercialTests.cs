// Feature 42 service-level acceptance: pricing precedence, negotiated pricing,
// contracts, discounts, price changes, approvals, history, cross-org isolation,
// invoicing provenance, preview estimates, and concurrency. Every test starts reset.

using System.Text.Json;
using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Commercial;
using DentalLab.Application.Commercial.Ports;
using DentalLab.Application.Crm;
using DentalLab.Application.Finance;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class CommercialTests : IClassFixture<TestDatabase>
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

    private static async Task<MembershipContext> InviteWithPermissionsAsync(
        ServiceProvider root, TestMailBox mail, MembershipContext ownerCtx,
        string user, string email, string[] permissions)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var role = await sp.GetRequiredService<RoleService>()
            .CreateAsync(ownerCtx, $"Commercial {user}", permissions);
        Assert.True(role.IsSuccess, role.Error?.ToString());
        Assert.True((await sp.GetRequiredService<MembershipService>()
            .InviteAsync(ownerCtx, email, [role.Value])).IsSuccess);
        Assert.True((await sp.GetRequiredService<MembershipService>().AcceptAsync(
            mail.GetToken("invite", email), user, Pw)).IsSuccess);
        var memberUser = (await sp.GetRequiredService<IUserAccounts>().FindByNameAsync(user))!.UserId;
        return await CtxAsync(root, memberUser, ownerCtx.OrgId);
    }

    private static async Task<(Guid ClinicId, Guid DentistId, Guid ItemId)> FixturesAsync(
        ServiceProvider root, MembershipContext ctx, string suffix, decimal price = 120m)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var crm = sp.GetRequiredService<CrmService>();
        var catalog = sp.GetRequiredService<CatalogService>();
        var clinic = await crm.CreateClinicAsync(ctx, $"Com Clinic {suffix}", null, null, null, null, null, true, null);
        Assert.True(clinic.IsSuccess, clinic.Error?.ToString());
        var dentist = await crm.CreateDentistAsync(ctx, clinic.Value, $"Dr Com {suffix}", null, null, null);
        Assert.True(dentist.IsSuccess);
        var item = await catalog.CreateItemAsync(ctx, $"COM-{suffix}", "Zirconia Crown", "Crown",
            "unit", price, "USD", null);
        Assert.True(item.IsSuccess, item.Error?.ToString());
        return (clinic.Value, dentist.Value, item.Value);
    }

    private static async Task<Guid> ListAsync(
        ServiceProvider root, MembershipContext ctx, string name, decimal price, Guid itemId,
        bool allowOverlap = false)
    {
        using var scope = root.CreateScope();
        var pricing = scope.ServiceProvider.GetRequiredService<PricingService>();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var from = allowOverlap ? today : today.AddDays(-1);
        var list = await pricing.CreateListAsync(ctx, name, "USD", from, today.AddDays(365), allowOverlap);
        Assert.True(list.IsSuccess, list.Error?.ToString());
        Assert.True((await pricing.SetListPriceAsync(ctx, list.Value, itemId, price)).IsSuccess);
        return list.Value;
    }

    private static CommercialService Com(ServiceProvider root)
    {
        var scope = root.CreateScope();
        return scope.ServiceProvider.GetRequiredService<CommercialService>();
    }

    private static void Ok(DentalLab.Domain.Common.Result r) =>
        Assert.True(r.IsSuccess, r.Error?.ToString() ?? r.Error?.Code);
    private static T Ok<T>(DentalLab.Domain.Common.Result<T> r)
    {
        Assert.True(r.IsSuccess, r.Error?.ToString() ?? r.Error?.Code);
        return r.Value!;
    }
    private static void FailCode(DentalLab.Domain.Common.Result r, string code)
    {
        Assert.True(r.IsFailure);
        Assert.Equal(code, r.Error!.Code);
    }
    private static void FailCode<T>(DentalLab.Domain.Common.Result<T> r, string code)
    {
        Assert.True(r.IsFailure);
        Assert.Equal(code, r.Error!.Code);
    }

    // Scenario A — standard price-list pricing + explainability.
    [Fact]
    public async Task Evaluate_StandardPriceList_ReturnsExplainableQuote()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "comA", "comA@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Com A Lab");
        var ctx = await CtxAsync(root, ownerId, orgId);
        var (_, _, itemId) = await FixturesAsync(root, ctx, "A", price: 120m);
        await ListAsync(root, ctx, "Standard 2026", 150m, itemId);

        var svc = Com(root);
        var quote = Ok(await svc.EvaluateAsync(ctx, itemId, null, 1, null));
        Assert.Equal(150m, quote.UnitPrice);
        Assert.Equal("price-list", quote.Source);
        Assert.Contains(quote.Breakdown, s => s.Kind == "base");
        Assert.Contains(quote.Breakdown, s => s.Kind == "total");
    }

    // Scenario B — org-specific assignment beats the general list.
    [Fact]
    public async Task OrgSpecificAssignment_OverridesGeneralList()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "comB", "comB@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Com B Lab");
        var ctx = await CtxAsync(root, ownerId, orgId);
        var (clinicId, _, itemId) = await FixturesAsync(root, ctx, "B", price: 120m);
        await ListAsync(root, ctx, "General 2026", 150m, itemId);
        // Clinic-scoped list: starts today (later than the general list) so the
        // org-wide covering fallback deterministically prefers the general list.
        var clinicList = await ListAsync(root, ctx, "Clinic-specific 2026", 180m, itemId, allowOverlap: true);

        var svc = Com(root);
        var assignment = Ok(await svc.AssignPriceListAsync(ctx, clinicId, clinicList,
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1)), null));

        var forClinic = Ok(await svc.EvaluateAsync(ctx, itemId, clinicId, 1, null));
        Assert.Equal(180m, forClinic.UnitPrice);
        Assert.Equal("org-price-list", forClinic.Source);

        var general = Ok(await svc.EvaluateAsync(ctx, itemId, null, 1, null));
        Assert.Equal(150m, general.UnitPrice);
        Assert.Equal("price-list", general.Source);

        Ok(await svc.EndAssignmentAsync(ctx, assignment));
        var afterEnd = Ok(await svc.EvaluateAsync(ctx, itemId, clinicId, 1, null));
        Assert.Equal(150m, afterEnd.UnitPrice); // falls back to the covering general list
    }

    // Scenario C — negotiated proposal auto-approved below threshold takes precedence.
    [Fact]
    public async Task Negotiated_AutoApproved_TakesPrecedence_AndWritesHistory()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "comC", "comC@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Com C Lab");
        var ctx = await CtxAsync(root, ownerId, orgId);
        var (clinicId, _, itemId) = await FixturesAsync(root, ctx, "C", price: 120m);
        await ListAsync(root, ctx, "Standard 2026", 150m, itemId);

        var svc = Com(root);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var proposal = Ok(await svc.ProposeNegotiationAsync(ctx, clinicId, itemId, 95m, "USD",
            today.AddDays(-1), today.AddDays(180), null, "Volume agreement"));
        var submit = Ok(await svc.SubmitNegotiationAsync(ctx, proposal));
        Assert.Equal("Approved", submit.Status);
        Assert.False(submit.ApprovalRequired);

        var quote = Ok(await svc.EvaluateAsync(ctx, itemId, clinicId, 1, null));
        Assert.Equal(95m, quote.UnitPrice);
        Assert.Equal("negotiated-price", quote.Source);

        var history = Ok(await svc.ListHistoryAsync(ctx, itemId, clinicId));
        Assert.Contains(history, h => h.Source == "negotiated-price" && h.UnitPrice == 95m);
    }

    // Scenario C (approval path) — above-threshold negotiation needs a non-requesting approver.
    [Fact]
    public async Task Negotiated_AboveThreshold_RequiresApproval_AndBlocksSelfApproval()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "comC2", "comC2@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Com C2 Lab");
        var ctx = await CtxAsync(root, ownerId, orgId);
        var (clinicId, _, itemId) = await FixturesAsync(root, ctx, "C2", price: 120m);

        var svc = Com(root);
        var policy = Ok(await svc.CreatePolicyAsync(ctx, "negotiated-deviation-percent", 5m));
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var proposal = Ok(await svc.ProposeNegotiationAsync(ctx, clinicId, itemId, 200m, "USD",
            today, today.AddDays(180), null, "Premium agreement"));
        var submit = Ok(await svc.SubmitNegotiationAsync(ctx, proposal));
        Assert.Equal("PendingApproval", submit.Status);
        Assert.True(submit.ApprovalRequired);
        Assert.NotNull(submit.ApprovalId);

        // Self-approval is blocked (separation of duties).
        FailCode(await svc.ApproveNegotiationAsync(ctx, proposal), "forbidden");
        // Rejection also requires an approver that is not the requester… policy-wise
        // rejection by another approver is required; the owner cannot approve.
        var approver = await InviteWithPermissionsAsync(root, mail, ctx, "comc2approver",
            "comc2approver@lab.test", ["pricing.approve", "pricing.read"]);
        Ok(await svc.ApproveNegotiationAsync(approver, proposal));

        var quote = Ok(await svc.EvaluateAsync(ctx, itemId, clinicId, 1, null));
        Assert.Equal(200m, quote.UnitPrice);
    }

    // Scenario D — contract pricing + versioning.
    [Fact]
    public async Task Contract_Pricing_And_Amendment_Versioning()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "comD", "comD@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Com D Lab");
        var ctx = await CtxAsync(root, ownerId, orgId);
        var (clinicId, _, itemId) = await FixturesAsync(root, ctx, "D", price: 120m);

        var svc = Com(root);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var contract = Ok(await svc.CreateContractAsync(ctx, clinicId, "CT-2026-01", "Annual Crown Supply",
            "USD", today.AddDays(-1), today.AddDays(365), null));
        Ok(await svc.UpsertContractLineAsync(ctx, contract, itemId, 130m, null));
        Ok(await svc.SetContractStatusAsync(ctx, contract, "Active"));

        var quote = Ok(await svc.EvaluateAsync(ctx, itemId, clinicId, 1, null));
        Assert.Equal(130m, quote.UnitPrice);
        Assert.Equal("contract", quote.Source);

        Ok(await svc.AmendContractAsync(ctx, contract, "Price review clause"));
        var details = Ok(await svc.GetContractAsync(ctx, contract));
        Assert.Equal(2, details.Version);
        Assert.Equal(2, details.Versions.Count);

        Ok(await svc.SetContractStatusAsync(ctx, contract, "Terminated"));
        var after = Ok(await svc.EvaluateAsync(ctx, itemId, clinicId, 1, null));
        Assert.Equal(120m, after.UnitPrice); // falls back to base
    }

    // Scenario H — overlapping active contracts → deterministic conflict at
    // activation time, never an arbitrary pricing choice later.
    [Fact]
    public async Task Contract_Overlap_ReturnsConflict()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "comH", "comH@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Com H Lab");
        var ctx = await CtxAsync(root, ownerId, orgId);
        var (clinicId, _, itemId) = await FixturesAsync(root, ctx, "H", price: 120m);

        var svc = Com(root);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var c1 = Ok(await svc.CreateContractAsync(ctx, clinicId, "CT-H-01", "Overlap One",
            "USD", today.AddDays(-10), today.AddDays(100), null));
        var c2 = Ok(await svc.CreateContractAsync(ctx, clinicId, "CT-H-02", "Overlap Two",
            "USD", today.AddDays(-5), today.AddDays(200), null));
        Ok(await svc.SetContractStatusAsync(ctx, c1, "Active"));
        // The second activation would overlap the first: rejected up front so
        // pricing can never see two covering active contracts.
        FailCode(await svc.SetContractStatusAsync(ctx, c2, "Active"), "conflict");
        Assert.Equal("Draft", Ok(await svc.GetContractAsync(ctx, c2)).Status);

        // Pricing stays deterministic via the single active contract (no lines →
        // falls through to the base price).
        var quote = Ok(await svc.EvaluateAsync(ctx, itemId, clinicId, 1, null));
        Assert.Equal(120m, quote.UnitPrice);
        Assert.Equal("base-price", quote.Source);
    }

    // Hardening 1 — concurrent creates with the same contract number: exactly
    // one wins (unique index IX_CommercialContract_Org_Number), every loser
    // surfaces a conflict, never an exception or a duplicate row.
    [Fact]
    public async Task Concurrent_ContractCreate_SameNumber_OneWins_OneConflicts()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "comN1", "comN1@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Com N1 Lab");
        var ctx = await CtxAsync(root, ownerId, orgId);
        var (clinicId, _, _) = await FixturesAsync(root, ctx, "N1", price: 120m);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        async Task<string> Attempt()
        {
            var outcome = await Com(root).CreateContractAsync(ctx, clinicId, "CT-RACE-01", "Race contract",
                "USD", today.AddDays(-1), today.AddDays(365), null);
            return outcome.IsSuccess ? "ok" : outcome.Error!.Code;
        }
        var results = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => Task.Run(Attempt)));
        Assert.Equal(1, results.Count(r => r == "ok"));
        Assert.All(results.Where(r => r != "ok"), code => Assert.Equal("conflict", code));

        using var scope = root.CreateScope();
        var stored = await scope.ServiceProvider.GetRequiredService<ICommercialStore>()
            .ListContractsAsync(orgId, clinicId);
        Assert.Single(stored.Where(c => c.Number == "CT-RACE-01"));
    }

    // Hardening 2 — duplicate contract lines: sequential re-set of the same
    // item is an idempotent in-place update, but concurrent inserts race on the
    // unique index IX_ContractLine_Contract_Item and every loser conflicts —
    // a term is never duplicated. Also pins the line XOR (price xor discount).
    [Fact]
    public async Task Duplicate_ContractLine_Race_Conflicts_Without_Duplicate_Rows()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "comN2", "comN2@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Com N2 Lab");
        var ctx = await CtxAsync(root, ownerId, orgId);
        var (clinicId, _, itemId) = await FixturesAsync(root, ctx, "N2", price: 120m);

        var svc = Com(root);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var contract = Ok(await svc.CreateContractAsync(ctx, clinicId, "CT-N2-01", "Lines race",
            "USD", today.AddDays(-1), today.AddDays(365), null));

        // XOR: exactly one of unit price / discount percent.
        FailCode(await svc.UpsertContractLineAsync(ctx, contract, itemId, 130m, 5m), "validation");
        FailCode(await svc.UpsertContractLineAsync(ctx, contract, itemId, null, null), "validation");

        async Task<string> Attempt()
        {
            var outcome = await Com(root).UpsertContractLineAsync(ctx, contract, itemId, 130m, null);
            return outcome.IsSuccess ? "ok" : outcome.Error!.Code;
        }
        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(Attempt)));
        Assert.Contains("ok", results);
        Assert.All(results.Where(r => r != "ok"), code => Assert.Equal("conflict", code));

        using var scope = root.CreateScope();
        var lines = await scope.ServiceProvider.GetRequiredService<ICommercialStore>()
            .ListContractLinesAsync(contract);
        var single = Assert.Single(lines);
        Assert.Equal(itemId, single.ItemId);
        Assert.Equal(130m, single.UnitPrice);
    }

    // Hardening 3 — amendment snapshots embed the live lines: v1 (created
    // before any line existed) carries an empty lines array, v2 carries the
    // Draft lines, and the lines themselves survive the amendment.
    [Fact]
    public async Task Amend_Preserves_Lines_In_Snapshot()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "comN3", "comN3@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Com N3 Lab");
        var ctx = await CtxAsync(root, ownerId, orgId);
        var (clinicId, _, itemId) = await FixturesAsync(root, ctx, "N3", price: 120m);

        var svc = Com(root);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var contract = Ok(await svc.CreateContractAsync(ctx, clinicId, "CT-N3-01", "Snapshot lines",
            "USD", today.AddDays(-1), today.AddDays(365), null));
        Ok(await svc.UpsertContractLineAsync(ctx, contract, itemId, 130m, null));
        Ok(await svc.AmendContractAsync(ctx, contract, "Price review clause"));

        var details = Ok(await svc.GetContractAsync(ctx, contract));
        Assert.Equal(2, details.Version);
        var line = Assert.Single(details.Lines);
        Assert.Equal(itemId, line.ItemId);
        Assert.Equal(130m, line.UnitPrice);

        using var scope = root.CreateScope();
        var versions = await scope.ServiceProvider.GetRequiredService<ICommercialStore>()
            .ListContractVersionsAsync(contract);
        Assert.Equal(2, versions.Count);
        using var v1 = JsonDocument.Parse(versions.Single(v => v.Version == 1).SnapshotJson);
        Assert.True(v1.RootElement.TryGetProperty("lines", out var v1Lines));
        Assert.Equal(0, v1Lines.GetArrayLength());
        using var v2 = JsonDocument.Parse(versions.Single(v => v.Version == 2).SnapshotJson);
        Assert.True(v2.RootElement.TryGetProperty("lines", out var v2Lines));
        var snap = Assert.Single(v2Lines.EnumerateArray());
        Assert.Equal(itemId.ToString(), snap.GetProperty("ItemId").GetString());
        Assert.Equal(130m, snap.GetProperty("UnitPrice").GetDecimal());
    }

    // Hardening 4 — activating a contract whose window overlaps an already
    // active contract for the same clinic is a conflict (serializable
    // check-then-act); the loser keeps its status and pricing stays single-sourced.
    [Fact]
    public async Task SetStatus_OverlappingActivation_Conflicts()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "comN4", "comN4@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Com N4 Lab");
        var ctx = await CtxAsync(root, ownerId, orgId);
        var (clinicId, _, itemId) = await FixturesAsync(root, ctx, "N4", price: 120m);

        var svc = Com(root);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var c1 = Ok(await svc.CreateContractAsync(ctx, clinicId, "CT-N4-01", "First active",
            "USD", today.AddDays(-10), today.AddDays(100), null));
        var c2 = Ok(await svc.CreateContractAsync(ctx, clinicId, "CT-N4-02", "Overlapping challenger",
            "USD", today.AddDays(-5), today.AddDays(200), null));
        var c3 = Ok(await svc.CreateContractAsync(ctx, clinicId, "CT-N4-03", "Later window",
            "USD", today.AddDays(101), today.AddDays(200), null));
        Ok(await svc.UpsertContractLineAsync(ctx, c1, itemId, 130m, null));
        Ok(await svc.UpsertContractLineAsync(ctx, c2, itemId, 140m, null));
        Ok(await svc.SetContractStatusAsync(ctx, c1, "Active"));

        FailCode(await svc.SetContractStatusAsync(ctx, c2, "Active"), "conflict");
        Assert.Equal("Draft", Ok(await svc.GetContractAsync(ctx, c2)).Status);

        // A disjoint later window activates cleanly: the guard is overlap-specific.
        Ok(await svc.SetContractStatusAsync(ctx, c3, "Active"));

        // Pricing is single-sourced via the covering active contract.
        var quote = Ok(await svc.EvaluateAsync(ctx, itemId, clinicId, 1, null));
        Assert.Equal(130m, quote.UnitPrice);
        Assert.Equal("contract", quote.Source);
    }

    // Scenario E — discount eligibility + stacking through the real service.
    [Fact]
    public async Task Discount_Eligibility_And_Application()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "comE", "comE@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Com E Lab");
        var ctx = await CtxAsync(root, ownerId, orgId);
        var (clinicId, _, itemId) = await FixturesAsync(root, ctx, "E", price: 100m);

        var svc = Com(root);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var discount = Ok(await svc.CreateDiscountAsync(ctx, "Volume 10%", "Percentage", 10m,
            0m, 3, "[]", "[]", "[]", "All", today.AddDays(-1), today.AddDays(365)));

        var belowMin = Ok(await svc.EvaluateAsync(ctx, itemId, clinicId, 1, null));
        Assert.Equal(100m, belowMin.LineTotal);
        Assert.Contains(belowMin.Breakdown, s => s.Kind == "excluded" && s.Excluded);

        var eligible = Ok(await svc.EvaluateAsync(ctx, itemId, clinicId, 4, null));
        Assert.Equal(360m, eligible.LineTotal); // 400 − 10%
        Assert.Contains(eligible.Breakdown, s => s.Kind == "discount");

        Ok(await svc.SetDiscountStatusAsync(ctx, discount, "Archived"));
        var archived = Ok(await svc.EvaluateAsync(ctx, itemId, clinicId, 4, null));
        Assert.Equal(400m, archived.LineTotal);
    }

    // Scenario F — price increase: submit → approve → apply → history.
    [Fact]
    public async Task PriceChange_Submit_Approve_Apply_UpdatesListAndHistory()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "comF", "comF@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Com F Lab");
        var ctx = await CtxAsync(root, ownerId, orgId);
        var (_, _, itemId) = await FixturesAsync(root, ctx, "F", price: 120m);
        var listId = await ListAsync(root, ctx, "F Standard", 150m, itemId);

        var svc = Com(root);
        var policy = Ok(await svc.CreatePolicyAsync(ctx, "price-change-percent", 10m));
        var change = Ok(await svc.CreateChangeRequestAsync(ctx, listId,
            DateOnly.FromDateTime(DateTime.UtcNow), "Material cost increase", [(itemId, 180m)]));
        var submit = Ok(await svc.SubmitChangeRequestAsync(ctx, change));
        Assert.Equal("Submitted", submit.Status);
        Assert.True(submit.ApprovalRequired);

        // Owner cannot self-approve.
        FailCode(await svc.ApproveChangeRequestAsync(ctx, change), "forbidden");
        var approver = await InviteWithPermissionsAsync(root, mail, ctx, "comfapprover",
            "comfapprover@lab.test", ["pricing.approve", "pricing.read"]);
        Ok(await svc.ApproveChangeRequestAsync(approver, change));
        Ok(await svc.ApplyChangeRequestAsync(ctx, change));

        var quote = Ok(await svc.EvaluateAsync(ctx, itemId, null, 1, null));
        Assert.Equal(180m, quote.UnitPrice);

        var history = Ok(await svc.ListHistoryAsync(ctx, itemId, null));
        Assert.Contains(history, h => h.Source == "price-change" && h.UnitPrice == 180m);

        // Idempotent re-apply: no second application, no error.
        Ok(await svc.ApplyChangeRequestAsync(ctx, change));
        Assert.Equal(180m, Ok(await svc.EvaluateAsync(ctx, itemId, null, 1, null)).UnitPrice);
    }

    // Scenario F (below threshold) — policy auto-approves.
    [Fact]
    public async Task PriceChange_BelowThreshold_AutoApproves_AndApplies()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "comF2", "comF2@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Com F2 Lab");
        var ctx = await CtxAsync(root, ownerId, orgId);
        var (_, _, itemId) = await FixturesAsync(root, ctx, "F2", price: 120m);
        var listId = await ListAsync(root, ctx, "F2 Standard", 150m, itemId);

        var svc = Com(root);
        Ok(await svc.CreatePolicyAsync(ctx, "price-change-percent", 50m));
        var change = Ok(await svc.CreateChangeRequestAsync(ctx, listId,
            DateOnly.FromDateTime(DateTime.UtcNow), "Small adjustment", [(itemId, 154.5m)]));
        var submit = Ok(await svc.SubmitChangeRequestAsync(ctx, change));
        Assert.Equal("Approved", submit.Status);
        Assert.False(submit.ApprovalRequired);

        Ok(await svc.ApplyChangeRequestAsync(ctx, change));
        Assert.Equal(154.5m, Ok(await svc.EvaluateAsync(ctx, itemId, null, 1, null)).UnitPrice);
    }

    // Scenario G — rejected change changes nothing.
    [Fact]
    public async Task PriceChange_Rejected_NothingChanges()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "comG", "comG@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Com G Lab");
        var ctx = await CtxAsync(root, ownerId, orgId);
        var (_, _, itemId) = await FixturesAsync(root, ctx, "G", price: 120m);
        var listId = await ListAsync(root, ctx, "G Standard", 150m, itemId);

        var svc = Com(root);
        Ok(await svc.CreatePolicyAsync(ctx, "price-change-percent", 10m));
        var change = Ok(await svc.CreateChangeRequestAsync(ctx, listId,
            DateOnly.FromDateTime(DateTime.UtcNow), "Proposed increase", [(itemId, 300m)]));
        Ok(await svc.SubmitChangeRequestAsync(ctx, change));

        var approver = await InviteWithPermissionsAsync(root, mail, ctx, "comgapprover",
            "comgapprover@lab.test", ["pricing.approve", "pricing.read"]);
        Ok(await svc.RejectChangeRequestAsync(approver, change, "Too aggressive"));

        Assert.Equal(150m, Ok(await svc.EvaluateAsync(ctx, itemId, null, 1, null)).UnitPrice);
        FailCode(await svc.ApplyChangeRequestAsync(ctx, change), "conflict");
        var approvals = Ok(await svc.ListApprovalsAsync(ctx, "Rejected"));
        Assert.Contains(approvals, a => a.TargetId == change && a.DecisionReason == "Too aggressive");
    }

    // Scenario I — cross-organization isolation (direct id manipulation).
    [Fact]
    public async Task CrossOrg_Isolation_ReturnsNotFound_ForForeignRecords()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var aId = await SignupAsync(root, mail, "comI1", "comI1@lab.test");
        var orgA = await CreateOrgAsync(root, aId, "Com I Lab A");
        var ctxA = await CtxAsync(root, aId, orgA);
        var (clinicA, _, itemA) = await FixturesAsync(root, ctxA, "I1", price: 100m);

        var bId = await SignupAsync(root, mail, "comI2", "comI2@lab.test");
        var orgB = await CreateOrgAsync(root, bId, "Com I Lab B");
        var ctxB = await CtxAsync(root, bId, orgB);
        var (_, _, itemB) = await FixturesAsync(root, ctxB, "I2", price: 200m);

        var svcA = Com(root);
        var contractA = Ok(await svcA.CreateContractAsync(ctxA, clinicA, "CT-I-01", "A's contract",
            "USD", DateOnly.FromDateTime(DateTime.UtcNow), DateOnly.FromDateTime(DateTime.UtcNow.AddDays(100)), null));
        var svcB = Com(root);

        // B probing A's resources: item, clinic, contract — all answer not-found.
        FailCode(await svcB.EvaluateAsync(ctxB, itemA, null, 1, null), "not-found");
        FailCode(await svcB.GetContractAsync(ctxB, contractA), "not-found");
        FailCode(await svcB.AssignPriceListAsync(ctxB, clinicA, Guid.NewGuid(),
            DateOnly.FromDateTime(DateTime.UtcNow), null), "not-found");
        FailCode(await svcB.ListHistoryAsync(ctxB, itemA, null), "not-found");
        FailCode(await svcB.ListContractsAsync(ctxB, clinicA), "not-found");

        // A evaluating B's item: not-found as well.
        FailCode(await svcA.EvaluateAsync(ctxA, itemB, null, 1, null), "not-found");
    }

    // Scenario J — historical correctness: issued invoice amounts never change,
    // and the invoice line keeps the commercial terms that were in force when
    // the price was frozen (source + rule + discount), even after later changes.
    [Fact]
    public async Task History_Preserves_IssuedInvoiceAmounts()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "comJ", "comJ@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Com J Lab");
        var ctx = await CtxAsync(root, ownerId, orgId);
        var (clinicId, dentistId, itemId) = await FixturesAsync(root, ctx, "J", price: 120m);
        var listId = await ListAsync(root, ctx, "J Standard", 150m, itemId);

        // Commercial terms in force before acceptance: a +10% rule and a 5% discount.
        var com = Com(root);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var rule = Ok(await com.CreateRuleAsync(ctx, "J Surcharge 10%", "Percentage", 10m, "All",
            "[]", "[]", 10, today.AddDays(-1), today.AddDays(365)));
        var discount = Ok(await com.CreateDiscountAsync(ctx, "J Discount 5%", "Percentage", 5m,
            0m, 0, "[]", "[]", "[]", "All", today.AddDays(-1), today.AddDays(365)));

        // Accepted case + invoice at 150 (A1 snapshot from the list price).
        Guid caseId;
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var svc = sp.GetRequiredService<CaseService>();
            var created = await svc.CreateAsync(ctx, clinicId, dentistId, "COM-PAT-J", "Normal",
                DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7)), null,
                [new CaseLineInput(itemId, "11", "A2", "Zirconia", 1, null)]);
            Assert.True(created.IsSuccess, created.Error?.ToString());
            caseId = created.Value.CaseId;
            Assert.True((await svc.SubmitAsync(ctx, caseId)).IsSuccess);
            Assert.True((await svc.AcceptAsync(ctx, caseId)).IsSuccess);
        }
        var fin = root.GetRequiredService<FinanceService>();
        var invoice = Ok(await fin.CreateInvoiceAsync(ctx, caseId, null, 0m));

        // Price change applied afterwards (the 10% rule + 5% discount stay valid).
        var change = Ok(await com.CreateChangeRequestAsync(ctx, listId,
            today, "Post-invoice increase", [(itemId, 200m)]));
        var submit = Ok(await com.SubmitChangeRequestAsync(ctx, change));
        if (submit.ApprovalRequired)
        {
            var approver = await InviteWithPermissionsAsync(root, mail, ctx, "comjapprover",
                "comjapprover@lab.test", ["pricing.approve", "pricing.read"]);
            Ok(await com.ApproveChangeRequestAsync(approver, change));
        }
        Ok(await com.ApplyChangeRequestAsync(ctx, change));

        // Live price is now 200 + 10% = 220 unit; line total 220 − 5% = 209.
        // The issued invoice keeps its 150 snapshot.
        var live = Ok(await com.EvaluateAsync(ctx, itemId, null, 1, null));
        Assert.Equal(220m, live.UnitPrice);
        Assert.Equal(209m, live.LineTotal);
        var after = Ok(await fin.GetAsync(ctx, invoice.Details.InvoiceId));
        Assert.Equal(150m, after.Lines.Single().UnitPrice);

        // Provenance on the issued line: the charged amount AND the commercial
        // terms in force at issuance (price-list source + the rule + the
        // discount). Nothing later can rewrite it.
        using (var scope = root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var line = await db.InvoiceLines.IgnoreQueryFilters()
                .SingleAsync(l => l.OrgId == orgId && l.InvoiceId == invoice.Details.InvoiceId);
            var json = line.CommercialSnapshotJson!;
            Assert.Contains("accept-time-case-snapshot", json);
            Assert.Contains("price-list", json);          // the source that produced 150
            Assert.Contains("J Surcharge 10%", json);     // rule in force at issuance
            Assert.Contains("J Discount 5%", json);       // discount in force at issuance
            // Assert the charged value structurally: a bare "does not contain 200"
            // substring also matches random GUIDs/timestamps in sourceId and was
            // intermittently red in a full-suite run.
            using var snapshot = JsonDocument.Parse(json);
            Assert.Equal(150m, snapshot.RootElement.GetProperty("unitPrice").GetDecimal());
        }
    }

    // Scenario K — concurrent apply cannot double-apply.
    [Fact]
    public async Task Concurrent_Apply_Is_Idempotent()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "comK", "comK@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Com K Lab");
        var ctx = await CtxAsync(root, ownerId, orgId);
        var (_, _, itemId) = await FixturesAsync(root, ctx, "K", price: 120m);
        var listId = await ListAsync(root, ctx, "K Standard", 150m, itemId);

        var com = Com(root);
        var change = Ok(await com.CreateChangeRequestAsync(ctx, listId,
            DateOnly.FromDateTime(DateTime.UtcNow), "Concurrent apply", [(itemId, 165m)]));
        var submit = Ok(await com.SubmitChangeRequestAsync(ctx, change));
        Assert.False(submit.ApprovalRequired);

        // Separate scoped services per task (a DbContext is never shared across threads).
        var t1 = Task.Run(() => Com(root).ApplyChangeRequestAsync(ctx, change));
        var t2 = Task.Run(() => Com(root).ApplyChangeRequestAsync(ctx, change));
        var results = await Task.WhenAll(t1, t2);
        // At least one succeeds; the other is either a clean replay or a concurrency conflict.
        Assert.Contains(results, r => r.IsSuccess);
        Assert.All(results, r => Assert.True(r.IsSuccess || r.Error?.Code == "conflict"));

        // Fresh contexts (identity resolution: the original DbContext still tracks
        // the pre-apply list price).
        var fresh = Com(root);
        Assert.Equal(165m, Ok(await fresh.EvaluateAsync(ctx, itemId, null, 1, null)).UnitPrice);
        var history = Ok(await fresh.ListHistoryAsync(ctx, itemId, null));
        Assert.Single(history.Where(h => h.Source == "price-change" && h.UnitPrice == 165m));
    }

    // Invoicing integration — case preview is a labelled estimate.
    [Fact]
    public async Task CaseCommercialPreview_ReturnsEstimateLines()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "comP", "comP@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Com P Lab");
        var ctx = await CtxAsync(root, ownerId, orgId);
        var (clinicId, dentistId, itemId) = await FixturesAsync(root, ctx, "P", price: 120m);
        await ListAsync(root, ctx, "P Standard", 150m, itemId);

        Guid caseId;
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var svc = sp.GetRequiredService<CaseService>();
            var created = await svc.CreateAsync(ctx, clinicId, dentistId, "COM-PAT-P", "Normal",
                DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7)), null,
                [new CaseLineInput(itemId, "21", "A3", "Zirconia", 2, null)]);
            Assert.True(created.IsSuccess, created.Error?.ToString());
            caseId = created.Value.CaseId;
            Assert.True((await svc.SubmitAsync(ctx, caseId)).IsSuccess);
            Assert.True((await svc.AcceptAsync(ctx, caseId)).IsSuccess);
        }

        var preview = Ok(await Com(root).PreviewCaseInvoiceAsync(ctx, caseId));
        Assert.True(preview.IsEstimate);
        Assert.Equal(300m, preview.Subtotal); // 2 × 150
        Assert.Single(preview.Lines);
        Assert.Equal("price-list", preview.Lines[0].Source);
    }

    // Simulation never persists.
    [Fact]
    public async Task Simulate_NeverPersists()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "comS", "comS@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Com S Lab");
        var ctx = await CtxAsync(root, ownerId, orgId);
        var (clinicId, _, itemId) = await FixturesAsync(root, ctx, "S", price: 120m);

        var svc = Com(root);
        var simulated = Ok(await svc.SimulateAsync(ctx, itemId, clinicId, 1, null, 90m, 10m, null));
        Assert.Equal(81m, simulated.LineTotal); // 90 − 10%

        var real = Ok(await svc.EvaluateAsync(ctx, itemId, clinicId, 1, null));
        Assert.Equal(120m, real.LineTotal);
        Assert.Empty(Ok(await svc.ListNegotiationsAsync(ctx, clinicId)));
    }

    // Permissions: plain member without pricing rights is denied.
    [Fact]
    public async Task Permissions_MemberWithoutPricingRights_IsDenied()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "comX", "comX@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "Com X Lab");
        var ctx = await CtxAsync(root, ownerId, orgId);
        var (_, _, itemId) = await FixturesAsync(root, ctx, "X", price: 120m);

        var pleb = await InviteWithPermissionsAsync(root, mail, ctx, "comxpleb",
            "comxpleb@lab.test", ["tasks.read"]);

        var svc = Com(root);
        FailCode(await svc.EvaluateAsync(pleb, itemId, null, 1, null), "forbidden");
        FailCode(await svc.CreateDiscountAsync(pleb, "Nope", "Percentage", 10m, 0m, 0,
            "[]", "[]", "[]", "All", DateOnly.FromDateTime(DateTime.UtcNow),
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(30))), "forbidden");
        FailCode(await svc.CreatePolicyAsync(pleb, "price-change-percent", 10m), "forbidden");
    }
}
