// Finance reporting acceptance: search validation/clamps, undated-vs-overdue
// separation, permission gates, and HTTP auth/tenant rules behind the command
// center, ledger, and aging UI. Synthetic fixtures only, isolated Test DB.

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Finance;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class FinanceReportingTests : IClassFixture<TestDatabase>, IClassFixture<ApiFactory>
{
    private const string Pw = "Str0ngPassw0rd!";
    private readonly ApiFactory _factory;

    public FinanceReportingTests(TestDatabase database, ApiFactory factory)
    {
        _ = database;
        _factory = factory;
    }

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

    private static async Task<(Guid ClinicId, Guid DentistId, Guid ItemId)> FixturesAsync(
        ServiceProvider root, MembershipContext ctx, string suffix, decimal price = 120m)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var clinic = await sp.GetRequiredService<CrmService>()
            .CreateClinicAsync(ctx, $"Rep Clinic {suffix}", null, null, null, null, null, true, null);
        Assert.True(clinic.IsSuccess);
        var dentist = await sp.GetRequiredService<CrmService>()
            .CreateDentistAsync(ctx, clinic.Value, $"Dr Rep {suffix}", null, null, null);
        Assert.True(dentist.IsSuccess);
        var item = await sp.GetRequiredService<CatalogService>()
            .CreateItemAsync(ctx, $"REP-{suffix}", "Zirconia Crown", "Crown", "unit", price, "USD", null);
        Assert.True(item.IsSuccess, item.Error?.ToString());
        return (clinic.Value, dentist.Value, item.Value);
    }

    private static async Task<Guid> AcceptedCaseAsync(
        ServiceProvider root, MembershipContext ctx, Guid clinicId, Guid dentistId, Guid itemId)
    {
        using var scope = root.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<CaseService>();
        var created = await svc.CreateAsync(ctx, clinicId, dentistId, "REP-PAT", "Normal",
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7)), null,
            [new CaseLineInput(itemId, "11", "A2", "Zirconia", 1, null)]);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        Assert.True((await svc.SubmitAsync(ctx, created.Value.CaseId)).IsSuccess);
        Assert.True((await svc.AcceptAsync(ctx, created.Value.CaseId)).IsSuccess);
        return created.Value.CaseId;
    }

    private static async Task<Guid> IssuedInvoiceAsync(
        ServiceProvider root, MembershipContext ctx, Guid caseId, DateOnly? dueDate = null)
    {
        using var scope = root.CreateScope();
        var fin = scope.ServiceProvider.GetRequiredService<FinanceService>();
        var created = await fin.CreateInvoiceAsync(ctx, caseId, dueDate, 0m);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        var issued = await fin.IssueInvoiceAsync(ctx, created.Value.Details.InvoiceId);
        Assert.True(issued.IsSuccess, issued.Error?.ToString());
        return created.Value.Details.InvoiceId;
    }

    [Fact]
    public async Task Search_Validates_Filters_And_Clamps_Paging()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "repown", "repown@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Rep Lab");
        var ctx = await CtxAsync(root, userId, orgId);
        var (clinicId, dentistId, itemId) = await FixturesAsync(root, ctx, "v1");
        var caseId = await AcceptedCaseAsync(root, ctx, clinicId, dentistId, itemId);
        await IssuedInvoiceAsync(root, ctx, caseId);

        using var scope = root.CreateScope();
        var fin = scope.ServiceProvider.GetRequiredService<FinanceService>();

        var bad = await fin.SearchAsync(ctx, null, null, "hacker", 1, 50);
        Assert.True(bad.IsFailure);
        Assert.Equal("validation", bad.Error!.Code);

        // Zero/negative paging degrades to defaults; oversized clamps instead of failing.
        var zero = await fin.SearchAsync(ctx, null, null, null, 0, 0);
        Assert.True(zero.IsSuccess);
        Assert.Equal(1, zero.Value.Total);
        var huge = await fin.SearchAsync(ctx, null, null, null, 1, 500);
        Assert.True(huge.IsSuccess);
        Assert.Equal(1, huge.Value.Total);

        // Foreign case id is a blind 404, never another tenant's rows.
        var foreign = await fin.SearchAsync(ctx, Guid.NewGuid(), null, null, 1, 50);
        Assert.True(foreign.IsFailure);
        Assert.Equal("not-found", foreign.Error!.Code);

        // Permissionless caller is forbidden.
        var pleb = ctx with { IsOwner = false, Permissions = new[] { "cases.read" } };
        Assert.Equal("forbidden", (await fin.SearchAsync(pleb, null, null, null, 1, 50)).Error!.Code);
        Assert.Equal("forbidden", (await fin.StatementAsync(pleb, clinicId)).Error!.Code);
    }

    [Fact]
    public async Task Forecast_Separates_Undated_From_Overdue()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "repown2", "repown2@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Rep Lab 2");
        var ctx = await CtxAsync(root, userId, orgId);
        var (clinicId, dentistId, itemId) = await FixturesAsync(root, ctx, "v2");
        var caseA = await AcceptedCaseAsync(root, ctx, clinicId, dentistId, itemId);
        var caseB = await AcceptedCaseAsync(root, ctx, clinicId, dentistId, itemId);
        await IssuedInvoiceAsync(root, ctx, caseA, dueDate: null);
        await IssuedInvoiceAsync(root, ctx, caseB,
            dueDate: DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-45)));

        using var scope = root.CreateScope();
        var fin = scope.ServiceProvider.GetRequiredService<FinanceService>();
        var from = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-60));
        var to = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(30));
        var forecast = await fin.ForecastAsync(ctx, from, to, null);
        Assert.True(forecast.IsSuccess, forecast.Error?.ToString());
        var totals = Assert.Single(forecast.Value.Totals);
        // Undated invoice lands in undatedOutstanding only; the 45-day-past-due
        // invoice lands in overdue (31–60 bucket on the UI), never double-counted.
        Assert.Equal(120m, totals.UndatedOutstanding);
        Assert.Equal(120m, totals.OverdueOutstanding);
        Assert.Equal(240m, totals.OutstandingTotal);
        Assert.Single(forecast.Value.Overdue);
        Assert.False(forecast.Value.Truncated);

        // Inverted range and over-wide windows are validation, not silent results.
        Assert.Equal("validation", (await fin.ForecastAsync(ctx, to, from, null)).Error!.Code);
        Assert.Equal("validation",
            (await fin.ForecastAsync(ctx, from, from.AddDays(400), null)).Error!.Code);
    }

    [Fact]
    public async Task CancelledInvoice_StaysListed_ButOwesNothing()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "repown4", "repown4@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Rep Lab 4");
        var ctx = await CtxAsync(root, userId, orgId);
        var (clinicId, dentistId, itemId) = await FixturesAsync(root, ctx, "v4");
        var caseId = await AcceptedCaseAsync(root, ctx, clinicId, dentistId, itemId);
        var invoiceId = await IssuedInvoiceAsync(root, ctx, caseId);

        using var scope = root.CreateScope();
        var fin = scope.ServiceProvider.GetRequiredService<FinanceService>();
        var cancelled = await fin.CancelInvoiceAsync(ctx, invoiceId, "Superseded by corrected invoice");
        Assert.True(cancelled.IsSuccess, cancelled.Error?.ToString());

        // Details: history stays visible, money owed is zero.
        var details = await fin.GetAsync(ctx, invoiceId);
        Assert.True(details.IsSuccess);
        Assert.Equal("Cancelled", details.Value.Status);
        Assert.Equal(120m, details.Value.Total);
        Assert.Equal(0m, details.Value.Balance);

        // Still listed (cancelled filter and unfiltered), with balance 0 everywhere.
        var listed = await fin.SearchAsync(ctx, caseId, null, "Cancelled", 1, 50);
        Assert.True(listed.IsSuccess);
        var row = Assert.Single(listed.Value.Items);
        Assert.Equal(invoiceId, row.InvoiceId);
        Assert.Equal(0m, row.Balance);

        var statement = await fin.StatementAsync(ctx, clinicId);
        Assert.True(statement.IsSuccess);
        var statementRow = Assert.Single(statement.Value.Lines);
        Assert.Equal("Cancelled", statementRow.Status);
        Assert.Equal(0m, statementRow.Balance);
        // Cancelled rows never count as outstanding.
        Assert.Empty(statement.Value.Totals);
    }

    [Fact]
    public async Task FourDecimalDiscount_ProducesATotalThatCanBeSettledExactly()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "repown5", "repown5@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Rep Lab 5");
        var ctx = await CtxAsync(root, userId, orgId);
        var (clinicId, dentistId, itemId) = await FixturesAsync(root, ctx, "v5", price: 100m);
        var caseId = await AcceptedCaseAsync(root, ctx, clinicId, dentistId, itemId);

        using var scope = root.CreateScope();
        var fin = scope.ServiceProvider.GetRequiredService<FinanceService>();
        // 100 - 0.004 would store 99.996; money is quantized to the minor unit.
        var created = await fin.CreateInvoiceAsync(ctx, caseId, null, 0.004m);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        Assert.Equal(100m, created.Value.Details.Total);
        Assert.Equal(100m, created.Value.Details.Balance);
        var line = Assert.Single(created.Value.Details.Lines);
        // Data-only composition: no English connectives leak into fa/ar/de UI or PDFs.
        Assert.Equal("Zirconia Crown · 11 · A2", line.Description);
        Assert.DoesNotContain("tooth", line.Description, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("shade", line.Description, StringComparison.OrdinalIgnoreCase);

        var issued = await fin.IssueInvoiceAsync(ctx, created.Value.Details.InvoiceId);
        Assert.True(issued.IsSuccess, issued.Error?.ToString());
        // The displayed total is accepted (it used to be rejected as above the balance).
        var payment = await fin.RecordPaymentAsync(ctx, created.Value.Details.InvoiceId, 100m,
            "bank-transfer", null, null);
        Assert.True(payment.IsSuccess, payment.Error?.ToString());
        var settled = await fin.GetAsync(ctx, created.Value.Details.InvoiceId);
        Assert.Equal("Paid", settled.Value.Status);
        Assert.Equal(0m, settled.Value.Balance);
    }

    [Fact]
    public async Task LegacyFourDecimalInvoice_IsSettledAtTheCurrencyMinorUnit()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "repown6", "repown6@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Rep Lab 6");
        var ctx = await CtxAsync(root, userId, orgId);
        var (clinicId, dentistId, itemId) = await FixturesAsync(root, ctx, "v6", price: 200m);
        var caseId = await AcceptedCaseAsync(root, ctx, clinicId, dentistId, itemId);

        // Seed a historical row exactly as the old code stored it: 200 − 0.004 = 199.996.
        // History is never rewritten; the read model and payments project it at 200.00.
        var invoiceId = Guid.NewGuid();
        using (var scope = root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var now = DateTimeOffset.UtcNow;
            db.Invoices.Add(new DentalLab.Domain.Finance.Invoice
            {
                InvoiceId = invoiceId, OrgId = orgId, InvoiceNumber = "INV-2026-9001",
                CaseId = caseId, ClinicId = clinicId, Currency = "USD",
                Subtotal = 200m, DiscountAmount = 0.004m, Total = 199.996m,
                Status = DentalLab.Domain.Finance.InvoiceStatus.Issued, IssuedAtUtc = now,
                CreatedByMembershipId = ctx.MembershipId, CreatedAtUtc = now, UpdatedAtUtc = now
            });
            await db.SaveChangesAsync();
        }

        using var readScope = root.CreateScope();
        var fin = readScope.ServiceProvider.GetRequiredService<FinanceService>();
        var details = await fin.GetAsync(ctx, invoiceId);
        Assert.True(details.IsSuccess, details.Error?.ToString());
        Assert.Equal(200m, details.Value.Total);
        Assert.Equal(200m, details.Value.Balance);

        // 0.006 USD is below the smallest payable unit and never posts.
        var belowUnit = await fin.RecordPaymentAsync(ctx, invoiceId, 0.006m, null, null, null);
        Assert.True(belowUnit.IsFailure);
        Assert.Equal("validation", belowUnit.Error!.Code);
        Assert.Contains("minimum unit", belowUnit.Error.Message);
        Assert.Equal(0m, (await fin.GetAsync(ctx, invoiceId)).Value.PaidAmount);

        // The displayed 200.00 settles the legacy total exactly.
        var payment = await fin.RecordPaymentAsync(ctx, invoiceId, 200m, "bank-transfer", null, null);
        Assert.True(payment.IsSuccess, payment.Error?.ToString());
        var settled = await fin.GetAsync(ctx, invoiceId);
        Assert.Equal("Paid", settled.Value.Status);
        Assert.Equal(0m, settled.Value.Balance);
        Assert.Equal(0m, (await fin.SearchAsync(ctx, caseId, null, "Paid", 1, 50)).Value.Items[0].Balance);
    }

    [Fact]
    public async Task Endpoints_Enforce_Auth_Tenant_And_Validation()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userA = await SignupAsync(root, mail, "repown3", "repown3@lab.test");
        var orgA = await CreateOrgAsync(root, userA, "Rep Http Lab");
        var ctxA = await CtxAsync(root, userA, orgA);
        var (clinicId, dentistId, itemId) = await FixturesAsync(root, ctxA, "v3");
        var caseId = await AcceptedCaseAsync(root, ctxA, clinicId, dentistId, itemId);
        await IssuedInvoiceAsync(root, ctxA, caseId);

        using var anon = _factory.CreateClient();
        using var anonRes = await anon.GetAsync($"/api/v1/orgs/{orgA}/invoices?page=1&pageSize=25");
        Assert.Equal(HttpStatusCode.Unauthorized, anonRes.StatusCode);
        using var anonStmt = await anon.GetAsync($"/api/v1/orgs/{orgA}/clinics/{clinicId}/statement");
        Assert.Equal(HttpStatusCode.Unauthorized, anonStmt.StatusCode);

        var authed = _factory.CreateClient();
        var login = await authed.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = "repown3@lab.test", password = Pw, organizationId = (Guid?)null });
        login.EnsureSuccessStatusCode();
        var body = await login.Content.ReadFromJsonAsync<JsonElement>();
        authed.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            body.GetProperty("tokens").GetProperty("accessToken").GetString()!);

        using var ok = await authed.GetAsync($"/api/v1/orgs/{orgA}/invoices?status=Issued&page=1&pageSize=25");
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal(1, (await ok.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("total").GetInt32());

        using var bad = await authed.GetAsync($"/api/v1/orgs/{orgA}/invoices?status=hacker&page=1&pageSize=25");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, bad.StatusCode);

        // Foreign org id with a valid token: forbidden, never another tenant's rows.
        using var foreign = await authed.GetAsync($"/api/v1/orgs/{Guid.NewGuid()}/invoices?page=1&pageSize=25");
        Assert.Equal(HttpStatusCode.Forbidden, foreign.StatusCode);

        using var stmt = await authed.GetAsync($"/api/v1/orgs/{orgA}/clinics/{clinicId}/statement");
        Assert.Equal(HttpStatusCode.OK, stmt.StatusCode);
        Assert.Equal(120m, (await stmt.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("totals")[0].GetProperty("outstanding").GetDecimal());
    }
}
