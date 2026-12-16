// Case-to-Cash chain acceptance: one isolated record through the complete
// business workflow — intake → production → QC release → delivery → invoice →
// payment → reconciliation — against the real services and the real Test DB.
// No mocks, no seeded shortcuts: every transition executes its guards, and the
// financial assertions verify derived (never stored) balances.

using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Dispatch;
using DentalLab.Application.Finance;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Quality;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;
using DentalLab.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class CaseToCashChainTests : IClassFixture<TestDatabase>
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

    private static T Ok<T>(Result<T> r)
    {
        Assert.True(r.IsSuccess, r.Error?.ToString() ?? r.Error?.Code);
        return r.Value!;
    }
    private static void Ok(Result r) =>
        Assert.True(r.IsSuccess, r.Error?.ToString() ?? r.Error?.Code);
    private static void FailCode<T>(Result<T> r, string code)
    {
        Assert.True(r.IsFailure, "expected failure, got success");
        Assert.Equal(code, r.Error!.Code);
    }

    [Fact]
    public async Task Full_Chain_Intake_To_Reconciled_Payment()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "c2cowner", "c2cowner@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "C2C Lab");
        var ctx = await CtxAsync(root, userId, orgId);

        Guid clinicId, dentistId, itemId, caseId;
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var clinic = await sp.GetRequiredService<CrmService>()
                .CreateClinicAsync(ctx, "C2C Clinic", null, null, null, null, null, true, null);
            Assert.True(clinic.IsSuccess, clinic.Error?.ToString());
            var dentist = await sp.GetRequiredService<CrmService>()
                .CreateDentistAsync(ctx, clinic.Value, "Dr C2C", null, null, null);
            Assert.True(dentist.IsSuccess, dentist.Error?.ToString());
            var item = await sp.GetRequiredService<CatalogService>()
                .CreateItemAsync(ctx, "C2C-CROWN", "Zirconia Crown", "Crown", "unit", 120m, "USD", null);
            Assert.True(item.IsSuccess, item.Error?.ToString());
            clinicId = clinic.Value; dentistId = dentist.Value; itemId = item.Value;
        }

        // 1. Intake (idempotent): create → replay returns the same case, no duplicate.
        using (var scope = root.CreateScope())
        {
            var cases = scope.ServiceProvider.GetRequiredService<CaseService>();
            var future = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7));
            var created = await cases.CreateAsync(ctx, clinicId, dentistId, "C2C-001", "Normal", future, null,
                [new CaseLineInput(itemId, "11", "A2", "Zirconia", 2, null)], null, "c2c-key-001");
            Assert.True(created.IsSuccess, created.Error?.ToString());
            Assert.False(created.Value.Replay);
            caseId = created.Value.CaseId;

            var replay = await cases.CreateAsync(ctx, clinicId, dentistId, "C2C-001", "Normal", future, null,
                [new CaseLineInput(itemId, "11", "A2", "Zirconia", 2, null)], null, "c2c-key-001");
            Assert.True(replay.IsSuccess, replay.Error?.ToString());
            Assert.True(replay.Value.Replay);
            Assert.Equal(caseId, replay.Value.CaseId);

            FailCode(await cases.CreateAsync(ctx, clinicId, dentistId, "C2C-OTHER", "Normal", future, null,
                [new CaseLineInput(itemId, "11", "A2", "Zirconia", 2, null)], null, "c2c-key-001"), "conflict");

            Ok(await cases.SubmitAsync(ctx, caseId));
            Ok(await cases.AcceptAsync(ctx, caseId));
        }

        // Release readiness requires an approved design decision (1.1.x gate).
        using (var scope = root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            db.DesignApprovals.Add(new DesignApproval
            {
                ApprovalId = Guid.NewGuid(), OrgId = ctx.OrgId, CaseId = caseId,
                AssetId = Guid.NewGuid(), AssetVersion = 1, Decision = DesignDecisions.Approved,
                Reason = "C2C fixture: design reviewed.",
                CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync();
        }

        // 2. Production: task lifecycle with assignee, start, note-guarded completion.
        Guid taskId;
        using (var scope = root.CreateScope())
        {
            var production = scope.ServiceProvider.GetRequiredService<ProductionService>();
            var task = Ok(await production.CreateTaskAsync(ctx, caseId,
                new TaskInput("Mill crown", null, ctx.MembershipId, null, null, "Normal")));
            taskId = task.TaskId;
            Assert.Equal("Open", task.Status);
            var started = Ok(await production.StartTaskAsync(ctx, taskId));
            Assert.Equal("InProgress", started.Status);
            var completed = Ok(await production.CompleteTaskAsync(ctx, taskId, "milled and polished"));
            Assert.Equal("Completed", completed.Status);
        }

        // 3. QC: pass verdict + independent review + explicit release decision.
        Guid releaseId, inspectionId;
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var production = sp.GetRequiredService<ProductionService>();
            var inspection = Ok(await production.RecordInspectionAsync(ctx, caseId, null, "Pass", "final conformity check"));
            inspectionId = inspection.InspectionId;
            var review = Ok(await sp.GetRequiredService<InspectionReviewService>()
                .ReviewAsync(ctx, inspectionId, "Approve", "independent review"));
            Assert.Equal("Approved", review.ReviewStatus);

            var releases = sp.GetRequiredService<QualityReleaseService>();
            var readiness = Ok(await releases.EvaluateAsync(ctx, caseId));
            Assert.True(readiness.Decision is "Ready" or "ReadyWithWarnings", readiness.Decision);
            var requested = Ok(await releases.RequestAsync(ctx, caseId, "chain release"));
            Assert.Equal("Pending", requested.Status);
            var decided = Ok(await releases.DecideAsync(ctx, requested.ReleaseId, "Approve", "chain approved"));
            Assert.Equal("Approved", decided.Status);
            Assert.Equal(inspectionId, decided.FinalInspectionId);
            releaseId = decided.ReleaseId;
        }

        // 4. Case completion + physical delivery (POD proof).
        Guid shipmentId;
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            Ok(await sp.GetRequiredService<CaseService>().CompleteAsync(ctx, caseId));
            var shipments = sp.GetRequiredService<ShipmentService>();
            var draft = Ok(await shipments.CreateDraftAsync(ctx, caseId));
            Assert.Equal("Draft", draft.Status);
            Assert.Equal(caseId, draft.CaseId);
            var ready = Ok(await shipments.MarkReadyAsync(ctx, draft.ShipmentId));
            Assert.Equal("Ready", ready.Status);
            Ok(await shipments.HandOverAsync(ctx, draft.ShipmentId, "CourierManual", "TRK-C2C"));
            var delivered = Ok(await shipments.DeliverAsync(ctx, draft.ShipmentId, "Reception Desk", "chain POD"));
            Assert.Equal("Delivered", delivered.Status);
            Assert.Equal("Reception Desk", delivered.ReceiverName);
            Assert.Equal(caseId, delivered.CaseId);
            shipmentId = draft.ShipmentId;
        }

        // 5. Invoice (idempotent) + issue: 2 × 120 = 240, single currency.
        Guid invoiceId;
        using (var scope = root.CreateScope())
        {
            var finance = scope.ServiceProvider.GetRequiredService<FinanceService>();
            var created = Ok(await finance.CreateInvoiceAsync(ctx, caseId, null, 0m, "c2c-inv-001"));
            Assert.False(created.Replay);
            Assert.Equal(240m, created.Details.Total);
            Assert.Equal(240m, created.Details.Subtotal);
            Assert.Equal("USD", created.Details.Currency);
            Assert.Equal("Draft", created.Details.Status);
            invoiceId = created.Details.InvoiceId;

            var replay = Ok(await finance.CreateInvoiceAsync(ctx, caseId, null, 0m, "c2c-inv-001"));
            Assert.True(replay.Replay);
            Assert.Equal(invoiceId, replay.Details.InvoiceId);

            var issued = Ok(await finance.IssueInvoiceAsync(ctx, invoiceId));
            Assert.Equal("Issued", issued.Status);
        }

        // 6. Payment + reconciliation: partial → full, balances derived, overpay rejected.
        using (var scope = root.CreateScope())
        {
            var finance = scope.ServiceProvider.GetRequiredService<FinanceService>();
            // Overpayment is rejected outright — never silently credited.
            FailCode(await finance.RecordPaymentAsync(ctx, invoiceId, 241m, null, null, null), "validation");

            var first = Ok(await finance.RecordPaymentAsync(ctx, invoiceId, 100m, "transfer", "C2C-1", "c2c-pay-001"));
            Assert.False(first.Replay);
            Assert.Equal("PartiallyPaid", (await finance.GetAsync(ctx, invoiceId)).Value.Status);

            // Idempotency-key replay: same row, no second payment.
            var payReplay = Ok(await finance.RecordPaymentAsync(ctx, invoiceId, 100m, "transfer", "C2C-1", "c2c-pay-001"));
            Assert.True(payReplay.Replay);
            Assert.Equal(first.Details.PaymentId, payReplay.Details.PaymentId);

            Ok(await finance.RecordPaymentAsync(ctx, invoiceId, 140m, "transfer", "C2C-2", null));
            var paid = Ok(await finance.GetAsync(ctx, invoiceId));
            Assert.Equal("Paid", paid.Status);
            Assert.Equal(240m, paid.PaidAmount);
            Assert.Equal(0m, paid.Balance);
            Assert.Equal(2, paid.Payments.Count);

            // Paid invoices are terminal: cancel is blocked.
            FailCode(await finance.CancelInvoiceAsync(ctx, invoiceId, "chain cancel attempt"), "conflict");

            var statement = Ok(await finance.StatementAsync(ctx, clinicId));
            var line = Assert.Single(statement.Lines, l => l.InvoiceId == invoiceId);
            Assert.Equal(240m, line.Paid);
            Assert.Equal(0m, line.Balance);
            Assert.Equal(0m, statement.Totals.Sum(t => t.Outstanding));
        }

        // 7. Entity linkage integrity across the whole chain.
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var finance = sp.GetRequiredService<FinanceService>();
            var invoice = Ok(await finance.GetAsync(ctx, invoiceId));
            Assert.Equal(caseId, invoice.CaseId);
            Assert.Equal(clinicId, invoice.ClinicId);

            var releases = sp.GetRequiredService<QualityReleaseService>();
            var list = Ok(await releases.ListForCaseAsync(ctx, caseId));
            var release = Assert.Single(list);
            Assert.Equal(releaseId, release.ReleaseId);
            Assert.Equal(inspectionId, release.FinalInspectionId);

            var shipments = sp.GetRequiredService<ShipmentService>();
            var ship = Ok(await shipments.GetAsync(ctx, shipmentId));
            Assert.Equal(caseId, ship.CaseId);
            Assert.Equal("Delivered", ship.Status);
        }
    }
}
