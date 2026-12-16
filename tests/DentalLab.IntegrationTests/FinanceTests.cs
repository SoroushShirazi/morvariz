// FIN-1 service-level acceptance: invoice lifecycle from snapshots, totals, payments,
// balances, idempotency, concurrency, transitions, tenant isolation, audit.
// Every test starts reset. HTTP particle behavior is covered by the finance E2E (Journey E).

using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Finance;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Organization;
using DentalLab.Domain.Finance;
using DentalLab.Infrastructure.Persistence;
using DentalLab.Infrastructure.Processing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class FinanceTests : IClassFixture<TestDatabase>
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

    private static async Task<(Guid ClinicId, Guid DentistId, Guid ItemId)> FixturesAsync(
        ServiceProvider root, MembershipContext ctx, string suffix, decimal price = 120m)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var crm = sp.GetRequiredService<CrmService>();
        var catalog = sp.GetRequiredService<CatalogService>();
        var clinic = await crm.CreateClinicAsync(ctx, $"Fin Clinic {suffix}", null, null, null, null, null, true, null);
        Assert.True(clinic.IsSuccess);
        var dentist = await crm.CreateDentistAsync(ctx, clinic.Value, $"Dr Fin {suffix}", null, null, null);
        Assert.True(dentist.IsSuccess);
        var item = await catalog.CreateItemAsync(ctx, $"FIN-{suffix}", "Zirconia Crown", "Crown",
            "unit", price, "USD", null);
        Assert.True(item.IsSuccess, item.Error?.ToString());
        return (clinic.Value, dentist.Value, item.Value);
    }

    private static CaseLineInput Line(Guid itemId, string tooth = "11", string shade = "A2", int qty = 1) =>
        new(itemId, tooth, shade, "Zirconia", qty, null);

    private static async Task<Guid> AcceptedCaseAsync(
        ServiceProvider root, MembershipContext ctx, Guid clinicId, Guid dentistId, Guid itemId,
        string patient = "FIN-PAT-1")
    {
        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<CaseService>();
        var created = await svc.CreateAsync(ctx, clinicId, dentistId, patient, "Normal",
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7)), null, [Line(itemId)]);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        var caseId = created.Value.CaseId;
        Assert.True((await svc.SubmitAsync(ctx, caseId)).IsSuccess);
        var accepted = await svc.AcceptAsync(ctx, caseId);
        Assert.True(accepted.IsSuccess, accepted.Error?.ToString());
        return caseId;
    }

    private static async Task RunRelayAsync(ServiceProvider root)
    {
        using var scope = root.CreateScope();
        await scope.ServiceProvider.GetRequiredService<OutboxRelay>().DispatchDueBatchAsync(CancellationToken.None);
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

    private static FinanceService Fin(ServiceProvider root)
    {
        var scope = root.CreateScope();
        return scope.ServiceProvider.GetRequiredService<FinanceService>();
    }

    [Fact]
    public async Task CreateInvoice_FromAcceptedCase_WritesSnapshotLines()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "finowner1", "finowner1@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Fin Lab 1");
        var ctx = await CtxAsync(root, userId, orgId);
        var (clinicId, dentistId, itemId) = await FixturesAsync(root, ctx, "i1");
        var caseId = await AcceptedCaseAsync(root, ctx, clinicId, dentistId, itemId);

        var invoice = Ok(await Fin(root).CreateInvoiceAsync(ctx, caseId, null, 0m));
        Assert.Equal("Draft", invoice.Details.Status);
        Assert.StartsWith("INV-", invoice.Details.InvoiceNumber);
        Assert.Equal("USD", invoice.Details.Currency);
        Assert.Equal(120m, invoice.Details.Subtotal);
        Assert.Equal(120m, invoice.Details.Total);
        Assert.Equal(0m, invoice.Details.PaidAmount);
        Assert.Equal(120m, invoice.Details.Balance);
        var line = Assert.Single(invoice.Details.Lines);
        Assert.Equal(120m, line.UnitPrice);
        Assert.Equal(1, line.Quantity);
        Assert.Empty(invoice.Details.Payments);
    }

    [Fact]
    public async Task Invoice_UsesHistoricalSnapshot_NotCurrentCatalog()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "finowner2", "finowner2@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Fin Lab 2");
        var ctx = await CtxAsync(root, userId, orgId);
        var (clinicId, dentistId, itemId) = await FixturesAsync(root, ctx, "i2", price: 120m);
        var caseId = await AcceptedCaseAsync(root, ctx, clinicId, dentistId, itemId);

        // Catalog moves AFTER accept: the invoice must still bill the snapshot.
        using (var scope = root.CreateScope())
        {
            var catalog = scope.ServiceProvider.GetRequiredService<CatalogService>();
            Ok(await catalog.UpdateItemAsync(ctx, itemId, "Zirconia Crown v2", "Crown", "unit", 999m, "USD", null));
        }

        var invoice = Ok(await Fin(root).CreateInvoiceAsync(ctx, caseId, null, 0m));
        Assert.Equal(120m, invoice.Details.Subtotal);
        Assert.Equal(120m, invoice.Details.Total);
        Assert.Equal(120m, Assert.Single(invoice.Details.Lines).UnitPrice);
    }

    [Fact]
    public async Task CreateInvoice_RejectsIneligibleCases()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "finowner3", "finowner3@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Fin Lab 3");
        var ctx = await CtxAsync(root, userId, orgId);
        var (clinicId, dentistId, itemId) = await FixturesAsync(root, ctx, "i3");

        // Unknown case: blind not-found.
        FailCode(await Fin(root).CreateInvoiceAsync(ctx, Guid.NewGuid(), null, 0m), "not-found");

        Guid draftId;
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<CaseService>();
            var created = await svc.CreateAsync(ctx, clinicId, dentistId, "DRAFT-1", "Normal",
                DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7)), null, [Line(itemId)]);
            Assert.True(created.IsSuccess);
            draftId = created.Value.CaseId;
        }
        // Draft and submitted cases carry no snapshots and cannot be billed.
        FailCode(await Fin(root).CreateInvoiceAsync(ctx, draftId, null, 0m), "conflict");
        using (var scope = root.CreateScope())
            Ok(await scope.ServiceProvider.GetRequiredService<CaseService>().SubmitAsync(ctx, draftId));
        FailCode(await Fin(root).CreateInvoiceAsync(ctx, draftId, null, 0m), "conflict");
        // Negative discount is rejected.
        var acceptedId = await AcceptedCaseAsync(root, ctx, clinicId, dentistId, itemId, "ACC-3");
        FailCode(await Fin(root).CreateInvoiceAsync(ctx, acceptedId, null, -5m), "validation");
    }

    [Fact]
    public async Task Invoice_Totals_Subtotal_Discount()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "finowner4", "finowner4@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Fin Lab 4");
        var ctx = await CtxAsync(root, userId, orgId);
        var (clinicId, dentistId, itemId) = await FixturesAsync(root, ctx, "i4", price: 100m);

        Guid caseId;
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<CaseService>();
            var created = await svc.CreateAsync(ctx, clinicId, dentistId, "TOT-1", "Normal",
                DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7)), null,
                [Line(itemId, "11", "A2", 2), Line(itemId, "21", "A3", 1)]);
            Assert.True(created.IsSuccess);
            caseId = created.Value.CaseId;
            Ok(await svc.SubmitAsync(ctx, caseId));
            Ok(await svc.AcceptAsync(ctx, caseId));
        }

        var invoice = Ok(await Fin(root).CreateInvoiceAsync(ctx, caseId, null, 30m));
        Assert.Equal(300m, invoice.Details.Subtotal);
        Assert.Equal(30m, invoice.Details.DiscountAmount);
        Assert.Equal(270m, invoice.Details.Total);
        Assert.Equal(270m, invoice.Details.Balance);
        Assert.Equal(2, invoice.Details.Lines.Count);

        // Discount beyond the subtotal is rejected.
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<CaseService>();
            var created = await svc.CreateAsync(ctx, clinicId, dentistId, "TOT-2", "Normal",
                DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7)), null, [Line(itemId, "31", "A2", 1)]);
            Assert.True(created.IsSuccess);
            Ok(await svc.SubmitAsync(ctx, created.Value.CaseId));
            Ok(await svc.AcceptAsync(ctx, created.Value.CaseId));
            FailCode(await Fin(root).CreateInvoiceAsync(ctx, created.Value.CaseId, null, 500m), "validation");
        }
    }

    [Fact]
    public async Task DuplicateInvoice_ForSameCase_IsRejected_UntilCancelled()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "finowner5", "finowner5@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Fin Lab 5");
        var ctx = await CtxAsync(root, userId, orgId);
        var (clinicId, dentistId, itemId) = await FixturesAsync(root, ctx, "i5");
        var caseId = await AcceptedCaseAsync(root, ctx, clinicId, dentistId, itemId);

        var fin = Fin(root);
        var first = Ok(await fin.CreateInvoiceAsync(ctx, caseId, null, 0m));
        // Retry/double-click while live: no second invoice, with a stable code the
        // client can map to actionable copy (the detail names the blocking invoice).
        FailCode(await fin.CreateInvoiceAsync(ctx, caseId, null, 0m), "invoice.exists");
        // Cancel (void) then re-issue: allowed, and the old number is history.
        Ok(await fin.CancelInvoiceAsync(ctx, first.Details.InvoiceId, "billed wrong case"));
        var second = Ok(await fin.CreateInvoiceAsync(ctx, caseId, null, 0m));
        Assert.NotEqual(first.Details.InvoiceId, second.Details.InvoiceId);
        Assert.Equal("Draft", second.Details.Status);
    }

    private static async Task<Guid> IssuedInvoiceAsync(
        ServiceProvider root, MembershipContext ctx, Guid caseId, decimal discount = 0m)
    {
        var fin = Fin(root);
        var invoice = Ok(await fin.CreateInvoiceAsync(ctx, caseId, null, discount));
        var issued = Ok(await fin.IssueInvoiceAsync(ctx, invoice.Details.InvoiceId));
        Assert.Equal("Issued", issued.Status);
        return invoice.Details.InvoiceId;
    }

    [Fact]
    public async Task Partial_And_Full_Payments_Drive_Status_And_Balance()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "finowner6", "finowner6@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Fin Lab 6");
        var ctx = await CtxAsync(root, userId, orgId);
        var (clinicId, dentistId, itemId) = await FixturesAsync(root, ctx, "i6", price: 200m);
        var caseId = await AcceptedCaseAsync(root, ctx, clinicId, dentistId, itemId);
        var invoiceId = await IssuedInvoiceAsync(root, ctx, caseId);

        var fin = Fin(root);
        var first = Ok(await fin.RecordPaymentAsync(ctx, invoiceId, 80m, "transfer", "REF-1", null));
        Assert.False(first.Replay);
        Assert.Equal(80m, first.Details.Amount);
        Assert.Equal("USD", first.Details.Currency);

        var afterFirst = Ok(await fin.GetAsync(ctx, invoiceId));
        Assert.Equal("PartiallyPaid", afterFirst.Status);
        Assert.Equal(80m, afterFirst.PaidAmount);
        Assert.Equal(120m, afterFirst.Balance);
        Assert.Single(afterFirst.Payments);

        Ok(await fin.RecordPaymentAsync(ctx, invoiceId, 120m, "transfer", "REF-2", null));
        var paid = Ok(await fin.GetAsync(ctx, invoiceId));
        Assert.Equal("Paid", paid.Status);
        Assert.Equal(200m, paid.PaidAmount);
        Assert.Equal(0m, paid.Balance);
        Assert.Equal(2, paid.Payments.Count);
    }

    [Fact]
    public async Task Invalid_Payments_AreRejected()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "finowner7", "finowner7@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Fin Lab 7");
        var ctx = await CtxAsync(root, userId, orgId);
        var (clinicId, dentistId, itemId) = await FixturesAsync(root, ctx, "i7", price: 100m);
        var caseId = await AcceptedCaseAsync(root, ctx, clinicId, dentistId, itemId);
        var invoiceId = await IssuedInvoiceAsync(root, ctx, caseId);

        var fin = Fin(root);
        FailCode(await fin.RecordPaymentAsync(ctx, invoiceId, 0m, null, null, null), "validation");
        FailCode(await fin.RecordPaymentAsync(ctx, invoiceId, -10m, null, null, null), "validation");
        // A4: overpayment is rejected outright.
        FailCode(await fin.RecordPaymentAsync(ctx, invoiceId, 100.01m, null, null, null), "validation");
        // Unknown invoice: blind not-found.
        FailCode(await fin.RecordPaymentAsync(ctx, Guid.NewGuid(), 10m, null, null, null), "not-found");
        // Draft invoices cannot take payments.
        var draftCase = await AcceptedCaseAsync(root, ctx, clinicId, dentistId, itemId, "DRAFT-7");
        var draft = Ok(await fin.CreateInvoiceAsync(ctx, draftCase, null, 0m));
        FailCode(await fin.RecordPaymentAsync(ctx, draft.Details.InvoiceId, 10m, null, null, null), "conflict");
    }

    [Fact]
    public async Task Idempotent_Payment_Replay_Returns_Original()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "finowner8", "finowner8@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Fin Lab 8");
        var ctx = await CtxAsync(root, userId, orgId);
        var (clinicId, dentistId, itemId) = await FixturesAsync(root, ctx, "i8", price: 100m);
        var caseId = await AcceptedCaseAsync(root, ctx, clinicId, dentistId, itemId);
        var invoiceId = await IssuedInvoiceAsync(root, ctx, caseId);

        var fin = Fin(root);
        const string key = "pay-key-001";
        var first = Ok(await fin.RecordPaymentAsync(ctx, invoiceId, 40m, "cash", null, key));
        Assert.False(first.Replay);
        // Retry with the same key: same row, no second payment, balance unchanged.
        var replay = Ok(await fin.RecordPaymentAsync(ctx, invoiceId, 40m, "cash", null, key));
        Assert.True(replay.Replay);
        Assert.Equal(first.Details.PaymentId, replay.Details.PaymentId);

        var details = Ok(await fin.GetAsync(ctx, invoiceId));
        Assert.Single(details.Payments);
        Assert.Equal(40m, details.PaidAmount);
        Assert.Equal(60m, details.Balance);
    }

    [Fact]
    public async Task Idempotent_Invoice_Create_Replay_Returns_Original()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "finowneridem", "finowneridem@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Fin Idem Lab");
        var ctx = await CtxAsync(root, userId, orgId);
        var (clinicId, dentistId, itemId) = await FixturesAsync(root, ctx, "idem", price: 100m);
        var caseId = await AcceptedCaseAsync(root, ctx, clinicId, dentistId, itemId);

        var fin = Fin(root);
        const string key = "inv-key-001";
        var first = Ok(await fin.CreateInvoiceAsync(ctx, caseId, null, 0m, key));
        Assert.False(first.Replay);
        // Retry with the same key and same billing content: same invoice, no duplicate.
        var replay = Ok(await fin.CreateInvoiceAsync(ctx, caseId, null, 0m, key));
        Assert.True(replay.Replay);
        Assert.Equal(first.Details.InvoiceId, replay.Details.InvoiceId);
        // Same key with different billing content: crossed request, never a silent replay.
        FailCode(await fin.CreateInvoiceAsync(ctx, caseId, null, 5m, key), "conflict");
    }

    [Fact]
    public async Task Concurrent_Payments_Cannot_Overpay()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "finowner9", "finowner9@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Fin Lab 9");
        var ctx = await CtxAsync(root, userId, orgId);
        var (clinicId, dentistId, itemId) = await FixturesAsync(root, ctx, "i9", price: 100m);
        var caseId = await AcceptedCaseAsync(root, ctx, clinicId, dentistId, itemId);
        var invoiceId = await IssuedInvoiceAsync(root, ctx, caseId);

        // Two payments of 60 against a 100 balance race: at most one may land.
        var attempts = await Task.WhenAll(
            Task.Run(async () =>
            {
                using var scope = root.CreateScope();
                return await scope.ServiceProvider.GetRequiredService<FinanceService>()
                    .RecordPaymentAsync(ctx, invoiceId, 60m, null, "race-a", null);
            }),
            Task.Run(async () =>
            {
                using var scope = root.CreateScope();
                return await scope.ServiceProvider.GetRequiredService<FinanceService>()
                    .RecordPaymentAsync(ctx, invoiceId, 60m, null, "race-b", null);
            }));

        Assert.Equal(1, attempts.Count(a => a.IsSuccess));
        Assert.Equal(1, attempts.Count(a => a.IsFailure));
        var loser = attempts.Single(a => a.IsFailure);
        Assert.True(loser.Error!.Code is "conflict" or "validation", loser.Error.ToString());

        var details = Ok(await Fin(root).GetAsync(ctx, invoiceId));
        Assert.Equal(60m, details.PaidAmount);
        Assert.Equal(40m, details.Balance);
        var single = Assert.Single(details.Payments);
        Assert.True(single.Reference is "race-a" or "race-b");
    }

    [Fact]
    public async Task Invalid_Invoice_Transitions_AreRejected()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "finowner10", "finowner10@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Fin Lab 10");
        var ctx = await CtxAsync(root, userId, orgId);
        var (clinicId, dentistId, itemId) = await FixturesAsync(root, ctx, "i10", price: 100m);
        var caseId = await AcceptedCaseAsync(root, ctx, clinicId, dentistId, itemId);

        var fin = Fin(root);
        var draft = Ok(await fin.CreateInvoiceAsync(ctx, caseId, null, 0m));
        Ok(await fin.IssueInvoiceAsync(ctx, draft.Details.InvoiceId));
        // Double issue is rejected.
        FailCode(await fin.IssueInvoiceAsync(ctx, draft.Details.InvoiceId), "conflict");
        // Full payment then cancel is rejected (refunds out of scope, A6).
        Ok(await fin.RecordPaymentAsync(ctx, draft.Details.InvoiceId, 100m, null, null, null));
        FailCode(await fin.CancelInvoiceAsync(ctx, draft.Details.InvoiceId, "changed mind"), "conflict");
        // Cancel without a reason is rejected.
        var case2 = await AcceptedCaseAsync(root, ctx, clinicId, dentistId, itemId, "TR-2");
        var draft2 = Ok(await fin.CreateInvoiceAsync(ctx, case2, null, 0m));
        FailCode(await fin.CancelInvoiceAsync(ctx, draft2.Details.InvoiceId, "x"), "validation");
        // Cancelled invoices take no payments and issue no more.
        Ok(await fin.CancelInvoiceAsync(ctx, draft2.Details.InvoiceId, "duplicate billing"));
        var cancelled = Ok(await fin.GetAsync(ctx, draft2.Details.InvoiceId));
        Assert.Equal("Cancelled", cancelled.Status);
        FailCode(await fin.RecordPaymentAsync(ctx, draft2.Details.InvoiceId, 10m, null, null, null), "conflict");
        FailCode(await fin.IssueInvoiceAsync(ctx, draft2.Details.InvoiceId), "conflict");
        FailCode(await fin.CancelInvoiceAsync(ctx, draft2.Details.InvoiceId, "again"), "conflict");
    }

    private static async Task<MembershipContext> ClerkCtxAsync(
        ServiceProvider root, TestMailBox mail, MembershipContext ownerCtx, Guid orgId, string email)
    {
        using (var scope = root.CreateScope())
        {
            var roles = scope.ServiceProvider.GetRequiredService<IRoleStore>();
            var memberRole = (await roles.ListByOrgAsync(orgId)).Single(r => r.Name == "Member");
            var memberships = scope.ServiceProvider.GetRequiredService<MembershipService>();
            var invited = await memberships.InviteAsync(ownerCtx, email, [memberRole.RoleId]);
            Assert.True(invited.IsSuccess, invited.Error?.ToString());
        }
        using (var scope = root.CreateScope())
        {
            var memberships = scope.ServiceProvider.GetRequiredService<MembershipService>();
            var accepted = await memberships.AcceptAsync(mail.GetToken("invite", email), "clerk", Pw);
            Assert.True(accepted.IsSuccess, accepted.Error?.ToString());
        }
        using var userScope = root.CreateScope();
        var ms = userScope.ServiceProvider.GetRequiredService<IMembershipStore>();
        var user = await userScope.ServiceProvider.GetRequiredService<IUserAccounts>().FindByEmailAsync(email);
        Assert.NotNull(user);
        var m = await ms.FindActiveAsync(user!.UserId, orgId);
        Assert.NotNull(m);
        return new MembershipContext(m!.UserId, m.MembershipId, m.OrgId, m.BranchId,
            await ms.IsOwnerAsync(m.MembershipId), await ms.GetPermissionsAsync(m.MembershipId), m.TokenVersion);
    }

    [Fact]
    public async Task Member_Without_Finance_Permissions_IsForbidden()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "finowner11", "finowner11@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Fin Lab 11");
        var owner = await CtxAsync(root, userId, orgId);
        var (clinicId, dentistId, itemId) = await FixturesAsync(root, owner, "i11");
        var caseId = await AcceptedCaseAsync(root, owner, clinicId, dentistId, itemId);
        var invoiceId = await IssuedInvoiceAsync(root, owner, caseId);

        var clerk = await ClerkCtxAsync(root, mail, owner, orgId, "clerk11@lab.test");
        Assert.False(clerk.IsOwner);
        var fin = Fin(root);
        FailCode(await fin.CreateInvoiceAsync(clerk, caseId, null, 0m), "forbidden");
        FailCode(await fin.IssueInvoiceAsync(clerk, invoiceId), "forbidden");
        FailCode(await fin.CancelInvoiceAsync(clerk, invoiceId, "nope nope"), "forbidden");
        FailCode(await fin.RecordPaymentAsync(clerk, invoiceId, 10m, null, null, null), "forbidden");
        FailCode(await fin.GetAsync(clerk, invoiceId), "forbidden");
        FailCode(await fin.SearchAsync(clerk, null, null, null, 1, 50), "forbidden");
    }

    [Fact]
    public async Task CrossOrganization_Access_IsBlind_NotFound()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userA = await SignupAsync(root, mail, "finownerA", "finownerA@lab.test");
        var orgA = await CreateOrgAsync(root, userA, "Fin Lab A");
        var ctxA = await CtxAsync(root, userA, orgA);
        var (clinicA, dentistA, itemA) = await FixturesAsync(root, ctxA, "iA");
        var caseA = await AcceptedCaseAsync(root, ctxA, clinicA, dentistA, itemA);
        var invoiceA = await IssuedInvoiceAsync(root, ctxA, caseA);

        var userB = await SignupAsync(root, mail, "finownerB", "finownerB@lab.test");
        var orgB = await CreateOrgAsync(root, userB, "Fin Lab B");
        var ctxB = await CtxAsync(root, userB, orgB);

        var fin = Fin(root);
        // Existence never leaks across orgs: reads, writes, and foreign references are all 404.
        FailCode(await fin.GetAsync(ctxB, invoiceA), "not-found");
        FailCode(await fin.RecordPaymentAsync(ctxB, invoiceA, 10m, null, null, null), "not-found");
        FailCode(await fin.CancelInvoiceAsync(ctxB, invoiceA, "hostile void"), "not-found");
        FailCode(await fin.CreateInvoiceAsync(ctxB, caseA, null, 0m), "not-found");
        var search = Ok(await fin.SearchAsync(ctxB, null, null, null, 1, 50));
        Assert.Equal(0, search.Total);
        Assert.Empty(search.Items);
    }

    [Fact]
    public async Task Financial_Operations_Are_Audited_And_Persisted()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "finowner12", "finowner12@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Fin Lab 12");
        var ctx = await CtxAsync(root, userId, orgId);
        var (clinicId, dentistId, itemId) = await FixturesAsync(root, ctx, "i12", price: 150m);
        var caseId = await AcceptedCaseAsync(root, ctx, clinicId, dentistId, itemId);
        var invoiceId = await IssuedInvoiceAsync(root, ctx, caseId);

        var fin = Fin(root);
        Ok(await fin.RecordPaymentAsync(ctx, invoiceId, 150m, "transfer", "AUD-1", null));

        await RunRelayAsync(root);
        using (var scope = root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var financeActions = await db.AuditEvents.IgnoreQueryFilters()
                .Where(a => a.TenantId == orgId && a.ResourceKind == "invoice")
                .Select(a => a.Action).ToListAsync();
            Assert.Contains("invoice.created", financeActions);
            Assert.Contains("invoice.issued", financeActions);
            var paymentActions = await db.AuditEvents.IgnoreQueryFilters()
                .Where(a => a.TenantId == orgId && a.ResourceKind == "payment")
                .Select(a => a.Action).ToListAsync();
            Assert.Contains("payment.recorded", paymentActions);

            // Persistence: rows survive a fresh scope with derived balance intact.
            var invoice = await db.Invoices.IgnoreQueryFilters()
                .SingleAsync(i => i.InvoiceId == invoiceId);
            Assert.Equal("Paid", invoice.Status.ToString());
            var paid = await db.Payments.IgnoreQueryFilters()
                .Where(p => p.InvoiceId == invoiceId).SumAsync(p => p.Amount);
            Assert.Equal(150m, paid);
            Assert.Equal(0m, invoice.Total - paid);
        }
    }

    [Fact]
    public async Task Clinic_Statement_Aggregates_Live_Receivables_Only()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "finowner13", "finowner13@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Fin Lab 13");
        var ctx = await CtxAsync(root, userId, orgId);
        var (clinicId, dentistId, itemId) = await FixturesAsync(root, ctx, "i13", price: 150m);
        var caseA = await AcceptedCaseAsync(root, ctx, clinicId, dentistId, itemId);
        var caseB = await AcceptedCaseAsync(root, ctx, clinicId, dentistId, itemId);
        var fin = Fin(root);
        var invA = await IssuedInvoiceAsync(root, ctx, caseA);
        var invB = await IssuedInvoiceAsync(root, ctx, caseB);
        Ok(await fin.RecordPaymentAsync(ctx, invA, 50m, "transfer", "STMT-1", null));

        var stmt = Ok(await fin.StatementAsync(ctx, clinicId));
        Assert.Equal(2, stmt.Lines.Count);
        var lineA = Assert.Single(stmt.Lines, l => l.InvoiceId == invA);
        Assert.Equal(150m, lineA.Total);
        Assert.Equal(50m, lineA.Paid);
        Assert.Equal(100m, lineA.Balance);
        var total = Assert.Single(stmt.Totals);
        Assert.Equal("USD", total.Currency);
        Assert.Equal(300m, total.Total);
        Assert.Equal(50m, total.Paid);
        Assert.Equal(250m, total.Outstanding);
        Assert.False(stmt.Truncated);

        // Paid invoices settle out of outstanding but stay listed as history.
        var invoiceB = Ok(await fin.GetAsync(ctx, invB));
        Ok(await fin.RecordPaymentAsync(ctx, invB, invoiceB.Total - invoiceB.PaidAmount, "transfer", "STMT-2", null));
        var settled = Ok(await fin.StatementAsync(ctx, clinicId));
        Assert.Equal(100m, Assert.Single(settled.Totals).Outstanding);
        Assert.Equal(2, settled.Lines.Count);

        // Another org's statement call for this clinic is blind.
        var other = await SignupAsync(root, mail, "finowner13b", "finowner13b@lab.test");
        var orgB = await CreateOrgAsync(root, other, "Fin Lab 13B");
        var ctxB = await CtxAsync(root, other, orgB);
        var denied = await fin.StatementAsync(ctxB, clinicId);
        Assert.True(denied.IsFailure);
        Assert.Equal("not-found", denied.Error!.Code);
    }

    [Fact]
    public async Task Cash_Forecast_Buckets_Overdue_Collected_And_Guards()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "finowner14", "finowner14@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Fin Lab 14");
        var ctx = await CtxAsync(root, userId, orgId);
        var (clinicId, dentistId, itemId) = await FixturesAsync(root, ctx, "i14", price: 100m);
        var fin = Fin(root);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        async Task<Guid> IssuedAsync(string patient, DateOnly? due)
        {
            var caseId = await AcceptedCaseAsync(root, ctx, clinicId, dentistId, itemId, patient);
            var invoice = Ok(await fin.CreateInvoiceAsync(ctx, caseId, due, 0m));
            Ok(await fin.IssueInvoiceAsync(ctx, invoice.Details.InvoiceId));
            return invoice.Details.InvoiceId;
        }

        // Expected in period (due +10d, balance 100).
        var futureId = await IssuedAsync("FIN-FC-1", today.AddDays(10));
        // Overdue (due -5d) with a 30 partial payment recorded now.
        var overdueId = await IssuedAsync("FIN-FC-2", today.AddDays(-5));
        Ok(await fin.RecordPaymentAsync(ctx, overdueId, 30m, "transfer", "FC-1", null));
        // Undated eligible (no due date, balance 100).
        var undatedId = await IssuedAsync("FIN-FC-3", null);
        // Draft invoice: never owed, excluded everywhere.
        var draftCase = await AcceptedCaseAsync(root, ctx, clinicId, dentistId, itemId, "FIN-FC-4");
        var draft = Ok(await fin.CreateInvoiceAsync(ctx, draftCase, today.AddDays(10), 0m));
        // Fully paid in-period invoice: settled out of eligible, payment counts as collected.
        var paidId = await IssuedAsync("FIN-FC-5", today.AddDays(10));
        var paidDetail = Ok(await fin.GetAsync(ctx, paidId));
        Ok(await fin.RecordPaymentAsync(ctx, paidId, paidDetail.Total, "transfer", "FC-2", null));

        var fc = Ok(await fin.ForecastAsync(ctx, today, today.AddDays(30), null));
        Assert.Equal(today, fc.From);
        Assert.Equal(today.AddDays(30), fc.To);
        Assert.False(fc.Truncated);
        var total = Assert.Single(fc.Totals);
        Assert.Equal("USD", total.Currency);
        Assert.Equal(130m, total.CollectedInPeriod);
        Assert.Equal(70m, total.OverdueOutstanding);
        Assert.Equal(100m, total.ExpectedInPeriod);
        Assert.Equal(100m, total.UndatedOutstanding);
        Assert.Equal(270m, total.OutstandingTotal);
        var bucket = Assert.Single(fc.Buckets);
        Assert.Equal(100m, bucket.Expected);
        Assert.Equal(futureId, Assert.Single(bucket.Lines).InvoiceId);
        var overdue = Assert.Single(fc.Overdue);
        Assert.Equal(overdueId, overdue.InvoiceId);
        Assert.Equal(70m, overdue.Balance);
        // Draft/paid/undated invoices never appear in buckets or overdue.
        Assert.DoesNotContain(fc.Buckets.SelectMany(b => b.Lines), l => l.InvoiceId == draft.Details.InvoiceId);
        Assert.DoesNotContain(fc.Buckets.SelectMany(b => b.Lines), l => l.InvoiceId == paidId);
        Assert.DoesNotContain(fc.Buckets.SelectMany(b => b.Lines), l => l.InvoiceId == undatedId);
        Assert.DoesNotContain(fc.Overdue, l => l.InvoiceId == undatedId);

        // Clinic filter narrows to the same single-clinic picture.
        var scoped = Ok(await fin.ForecastAsync(ctx, today, today.AddDays(30), clinicId));
        Assert.Equal(clinicId, scoped.ClinicId);
        Assert.Equal(270m, Assert.Single(scoped.Totals).OutstandingTotal);

        // Guards: inverted window, oversized window, unknown clinic, tenant, permission.
        FailCode(await fin.ForecastAsync(ctx, today.AddDays(30), today, null), "validation");
        FailCode(await fin.ForecastAsync(ctx, today, today.AddDays(367), null), "validation");
        FailCode(await fin.ForecastAsync(ctx, today, today.AddDays(30), Guid.NewGuid()), "not-found");
        var other = await SignupAsync(root, mail, "finowner14b", "finowner14b@lab.test");
        var orgB = await CreateOrgAsync(root, other, "Fin Lab 14B");
        var ctxB = await CtxAsync(root, other, orgB);
        FailCode(await fin.ForecastAsync(ctxB, today, today.AddDays(30), clinicId), "not-found");
        var pleb = ctx with { IsOwner = false, Permissions = ["users.read"] };
        FailCode(await fin.ForecastAsync(pleb, today, today.AddDays(30), null), "forbidden");
    }

    [Fact]
    public async Task Amounts_With_More_Than_4DP_AreRejected()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "finowner15", "finowner15@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Fin Lab 15");
        var ctx = await CtxAsync(root, userId, orgId);
        var (clinicId, dentistId, itemId) = await FixturesAsync(root, ctx, "i15", price: 100m);
        var caseId = await AcceptedCaseAsync(root, ctx, clinicId, dentistId, itemId);

        var fin = Fin(root);
        // Storage is decimal(19,4): sub-tick precision is rejected, never rounded.
        FailCode(await fin.CreateInvoiceAsync(ctx, caseId, null, 0.12345m), "validation");
        var invoiceId = await IssuedInvoiceAsync(root, ctx, caseId);
        FailCode(await fin.RecordPaymentAsync(ctx, invoiceId, 10.12345m, null, null, null), "validation");
    }

    [Fact]
    public async Task Forecast_Groups_MixedCase_Currency_Into_Single_Bucket()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "finowner16", "finowner16@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Fin Lab 16");
        var ctx = await CtxAsync(root, userId, orgId);
        var (clinicId, dentistId, itemId) = await FixturesAsync(root, ctx, "i16", price: 100m);
        var fin = Fin(root);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var due = today.AddDays(10);

        var caseA = await AcceptedCaseAsync(root, ctx, clinicId, dentistId, itemId, "MIX-1");
        var invA = Ok(await fin.CreateInvoiceAsync(ctx, caseA, due, 0m));
        Ok(await fin.IssueInvoiceAsync(ctx, invA.Details.InvoiceId));
        var caseB = await AcceptedCaseAsync(root, ctx, clinicId, dentistId, itemId, "MIX-2");
        var invB = Ok(await fin.CreateInvoiceAsync(ctx, caseB, due, 0m));
        Ok(await fin.IssueInvoiceAsync(ctx, invB.Details.InvoiceId));

        // Simulate a mixed-case legacy row: lowercase the second invoice currency.
        using (var scope = root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var row = await db.Invoices.IgnoreQueryFilters()
                .SingleAsync(i => i.InvoiceId == invB.Details.InvoiceId);
            row.Currency = "usd";
            await db.SaveChangesAsync();
        }

        var fc = Ok(await fin.ForecastAsync(ctx, today, today.AddDays(30), null));
        var total = Assert.Single(fc.Totals);
        Assert.Equal("USD", total.Currency);
        Assert.Equal(200m, total.OutstandingTotal);
        var bucket = Assert.Single(fc.Buckets);
        Assert.Equal("USD", bucket.Currency);
        Assert.Equal(2, bucket.Lines.Count);
        Assert.All(bucket.Lines, l => Assert.Equal("USD", l.Currency));
    }

    [Fact]
    public async Task IdempotencyKey_With_Different_Reference_IsConflict()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "finowner17", "finowner17@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Fin Lab 17");
        var ctx = await CtxAsync(root, userId, orgId);
        var (clinicId, dentistId, itemId) = await FixturesAsync(root, ctx, "i17", price: 100m);
        var caseId = await AcceptedCaseAsync(root, ctx, clinicId, dentistId, itemId);
        var invoiceId = await IssuedInvoiceAsync(root, ctx, caseId);

        var fin = Fin(root);
        const string key = "pay-key-ref-001";
        var first = Ok(await fin.RecordPaymentAsync(ctx, invoiceId, 40m, "cash", "REF-1", key));
        Assert.False(first.Replay);
        // Same key with identical details replays the original row.
        var replay = Ok(await fin.RecordPaymentAsync(ctx, invoiceId, 40m, "cash", "REF-1", key));
        Assert.True(replay.Replay);
        Assert.Equal(first.Details.PaymentId, replay.Details.PaymentId);
        // Same key with a different reference is a 409 conflict, never a replay.
        FailCode(await fin.RecordPaymentAsync(ctx, invoiceId, 40m, "cash", "REF-2", key), "conflict");
        // Same key with a different method is also a 409.
        FailCode(await fin.RecordPaymentAsync(ctx, invoiceId, 40m, "card", "REF-1", key), "conflict");

        var details = Ok(await fin.GetAsync(ctx, invoiceId));
        Assert.Single(details.Payments);
        Assert.Equal(40m, details.PaidAmount);
    }

    [Fact]
    public async Task PartialPay_Blocks_Cancel_And_Outstanding_Unchanged()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "finowner18", "finowner18@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Fin Lab 18");
        var ctx = await CtxAsync(root, userId, orgId);
        var (clinicId, dentistId, itemId) = await FixturesAsync(root, ctx, "i18", price: 100m);
        var caseId = await AcceptedCaseAsync(root, ctx, clinicId, dentistId, itemId);
        var invoiceId = await IssuedInvoiceAsync(root, ctx, caseId);

        var fin = Fin(root);
        Ok(await fin.RecordPaymentAsync(ctx, invoiceId, 40m, "transfer", "PART-1", null));

        // Any recorded payment blocks the void path (refunds/credits are out of
        // scope, A6) — a partial payment counts, not just a full one.
        FailCode(await fin.CancelInvoiceAsync(ctx, invoiceId, "changed mind"), "conflict");

        // The failed cancel changed nothing: status, paid, and balance are intact.
        var after = Ok(await fin.GetAsync(ctx, invoiceId));
        Assert.Equal("PartiallyPaid", after.Status);
        Assert.Equal(40m, after.PaidAmount);
        Assert.Equal(60m, after.Balance);
        Assert.Single(after.Payments);

        // The statement still carries the invoice as a live 60 receivable.
        var stmt = Ok(await fin.StatementAsync(ctx, clinicId));
        Assert.Equal(60m, Assert.Single(stmt.Totals).Outstanding);
        Assert.Equal(60m, Assert.Single(stmt.Lines, l => l.InvoiceId == invoiceId).Balance);
    }

    [Fact]
    public async Task Sub_Minor_Unit_Payments_Are_Rejected_Not_Absorbed()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "finowner19", "finowner19@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Fin Lab 19");
        var ctx = await CtxAsync(root, userId, orgId);
        var (clinicId, dentistId, itemId) = await FixturesAsync(root, ctx, "i19", price: 100m);
        var caseId = await AcceptedCaseAsync(root, ctx, clinicId, dentistId, itemId);
        var invoiceId = await IssuedInvoiceAsync(root, ctx, caseId);

        var fin = Fin(root);
        // Money lives on the currency's minor-unit grid: sub-unit amounts and amounts
        // that are not whole multiples of 0.01 are rejected, never silently rounded.
        FailCode(await fin.RecordPaymentAsync(ctx, invoiceId, 0.006m, null, null, null), "validation");
        FailCode(await fin.RecordPaymentAsync(ctx, invoiceId, 0.0001m, null, null, null), "validation");
        FailCode(await fin.RecordPaymentAsync(ctx, invoiceId, 100.001m, null, null, null), "validation");

        // The remainder is a real one-cent receivable (no auto write-off).
        Ok(await fin.RecordPaymentAsync(ctx, invoiceId, 99.99m, "transfer", "CENT-1", null));
        var dusty = Ok(await fin.GetAsync(ctx, invoiceId));
        Assert.Equal("PartiallyPaid", dusty.Status);
        Assert.Equal(0.01m, dusty.Balance);
        var stmt = Ok(await fin.StatementAsync(ctx, clinicId));
        Assert.Equal(0.01m, Assert.Single(stmt.Totals).Outstanding);

        // Overpaying is rejected outright (A4); the exact cent settles it.
        FailCode(await fin.RecordPaymentAsync(ctx, invoiceId, 0.02m, null, null, null), "validation");
        Ok(await fin.RecordPaymentAsync(ctx, invoiceId, 0.01m, "transfer", "CENT-2", null));
        var paid = Ok(await fin.GetAsync(ctx, invoiceId));
        Assert.Equal("Paid", paid.Status);
        Assert.Equal(0m, paid.Balance);
    }

    [Fact]
    public void Billing_Schema_Uses_Money_And_Filtered_Uniques()
    {
        // Model-level pin: money stays decimal(19,4) and the filtered uniques keep
        // their T-SQL filters (SQL-Server-only — see FinanceConfigurations).
        var (root, _) = New();
        using var scope = root.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
        var model = db.Model;

        var invoice = model.FindEntityType(typeof(Invoice))!;
        Assert.NotNull(invoice);
        Assert.Equal("decimal(19,4)", invoice.FindProperty(nameof(Invoice.Subtotal))!.GetColumnType());
        Assert.Equal("decimal(19,4)", invoice.FindProperty(nameof(Invoice.DiscountAmount))!.GetColumnType());
        Assert.Equal("decimal(19,4)", invoice.FindProperty(nameof(Invoice.Total))!.GetColumnType());

        var line = model.FindEntityType(typeof(InvoiceLine))!;
        Assert.NotNull(line);
        Assert.Equal("decimal(19,4)", line.FindProperty(nameof(InvoiceLine.UnitPrice))!.GetColumnType());
        Assert.Equal("decimal(19,4)", line.FindProperty(nameof(InvoiceLine.LineTotal))!.GetColumnType());

        var payment = model.FindEntityType(typeof(Payment))!;
        Assert.NotNull(payment);
        Assert.Equal("decimal(19,4)", payment.FindProperty(nameof(Payment.Amount))!.GetColumnType());

        var numberIdx = Assert.Single(invoice.GetIndexes(),
            i => i.GetDatabaseName() == "UX_Invoice_Org_Number");
        Assert.True(numberIdx.IsUnique);
        var activeIdx = Assert.Single(invoice.GetIndexes(),
            i => i.GetDatabaseName() == "UX_Invoice_Org_Case_Active");
        Assert.True(activeIdx.IsUnique);
        Assert.Contains("Cancelled", activeIdx.GetFilter()!);
        var keyIdx = Assert.Single(payment.GetIndexes(),
            i => i.GetDatabaseName() == "UX_Payment_Org_Key");
        Assert.True(keyIdx.IsUnique);
        Assert.Contains("IdempotencyKey", keyIdx.GetFilter()!);
    }
}
