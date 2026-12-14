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
