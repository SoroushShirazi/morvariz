// Batch94: analytics acceptance — deterministic metrics from synthetic
// fixtures, unit integrity, currency separation, branch isolation, saved
// report privacy, data-quality observations. Isolated Test DB only.

using DentalLab.Application.Analytics;
using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Inventory;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class AnalyticsTests : IClassFixture<TestDatabase>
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

    private static void Ok(DentalLab.Domain.Common.Result r)
    {
        Assert.True(r.IsSuccess, r.Error?.ToString() ?? r.Error?.Code);
    }

    private static void FailCode(DentalLab.Domain.Common.Result r, string code)
    {
        Assert.True(r.IsFailure, "expected failure, got success");
        Assert.Equal(code, r.Error!.Code);
    }

    private static void FailCode<T>(DentalLab.Domain.Common.Result<T> r, string code)
    {
        Assert.True(r.IsFailure, "expected failure, got success");
        Assert.Equal(code, r.Error!.Code);
    }

    private static async Task<(Guid ClinicId, Guid CaseId)> SeededCaseAsync(
        ServiceProvider root, MembershipContext ctx, string sku, string suffix, int qty = 1)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var clinicId = Ok(await sp.GetRequiredService<CrmService>().CreateClinicAsync(
            ctx, $"AN Clinic {suffix}", null, null, null, null, null, true, null, default));
        var itemId = Ok(await sp.GetRequiredService<CatalogService>().CreateItemAsync(
            ctx, sku, "Crown", "Crown", "unit", 10m, "USD", null, default));
        var created = Ok(await sp.GetRequiredService<CaseService>().CreateAsync(
            ctx, clinicId, null, $"P-AN-{suffix}", "Normal", null, null,
            [new CaseLineInput(itemId, "11", "A2", null, qty, null, null, null, null, null, null)], default));
        return (clinicId, created.CaseId);
    }

    [Fact]
    public async Task Throughput_Counts_Units_Separately_From_Cases()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "anowner1", "anowner1@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "AN Lab 1");
        var ctx = await CtxAsync(root, userId, orgId);
        await SeededCaseAsync(root, ctx, "AN-1A", "t1a", 2);
        var (_, caseB) = await SeededCaseAsync(root, ctx, "AN-1B", "t1b", 3);

        using (var scope = root.CreateScope())
        {
            var cases = scope.ServiceProvider.GetRequiredService<CaseService>();
            Ok(await cases.SubmitAsync(ctx, caseB, default));
            Ok(await cases.AcceptAsync(ctx, caseB, default));
            Ok(await cases.CompleteAsync(ctx, caseB, default));
        }
        using (var scope = root.CreateScope())
        {
            var analytics = scope.ServiceProvider.GetRequiredService<ProductionAnalyticsService>();
            var tp = Ok(await analytics.ThroughputAsync(ctx, 30, default));
            Assert.Equal(1, tp.CasesCompleted);
            Assert.Equal(3, tp.CompletedUnits);
            Assert.NotEqual(tp.CasesCompleted, tp.CompletedUnits);
        }
    }

    [Fact]
    public async Task Cycle_Time_Is_Elapsed_Not_Business_Days()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "anowner2", "anowner2@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "AN Lab 2");
        var ctx = await CtxAsync(root, userId, orgId);
        var (clinicId, caseId) = await SeededCaseAsync(root, ctx, "AN-2", "t2", 1);

        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var cases = sp.GetRequiredService<CaseService>();
            Ok(await cases.SubmitAsync(ctx, caseId, default));
            Ok(await cases.AcceptAsync(ctx, caseId, default));
            Ok(await cases.CompleteAsync(ctx, caseId, default));
            await QualityReleaseFixture.SeedApprovedAsync(root, ctx.OrgId, caseId);
            var ship = sp.GetRequiredService<DentalLab.Application.Dispatch.ShipmentService>();
            var draft = Ok(await ship.CreateDraftAsync(ctx, caseId, default));
            Ok(await ship.MarkReadyAsync(ctx, draft.ShipmentId, default));
            Ok(await ship.HandOverAsync(ctx, draft.ShipmentId, "CourierManual", null, default));
            Ok(await ship.DeliverAsync(ctx, draft.ShipmentId, "Reception", null, default));
        }
        using (var scope = root.CreateScope())
        {
            var analytics = scope.ServiceProvider.GetRequiredService<ProductionAnalyticsService>();
            var cycles = Ok(await analytics.CycleTimesAsync(ctx, 30, default));
            var c = Assert.Single(cycles);
            Assert.Equal("intake", c.From);
            Assert.Equal("delivery", c.To);
            Assert.True(c.MedianDays >= 0);
            Assert.Contains("calendar", c.Clock);
            Assert.DoesNotContain("business", c.Clock, StringComparison.OrdinalIgnoreCase);
            _ = clinicId;
        }
    }

    [Fact]
    public async Task Finance_Summary_Separates_Currencies_And_Never_Claims_Revenue()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "anowner3", "anowner3@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "AN Lab 3");
        var ctx = await CtxAsync(root, userId, orgId);
        var (_, caseId) = await SeededCaseAsync(root, ctx, "AN-3", "t3", 1);

        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var cases = sp.GetRequiredService<CaseService>();
            Ok(await cases.SubmitAsync(ctx, caseId, default));
            Ok(await cases.AcceptAsync(ctx, caseId, default));
            var fin = sp.GetRequiredService<DentalLab.Application.Finance.FinanceService>();
            var inv = Ok(await fin.CreateInvoiceAsync(ctx, caseId, null, 0m, default));
            Ok(await fin.IssueInvoiceAsync(ctx, inv.Details.InvoiceId, default));
            Ok(await fin.RecordPaymentAsync(ctx, inv.Details.InvoiceId, 5m, null, null, null, default));
        }
        using (var scope = root.CreateScope())
        {
            var analytics = scope.ServiceProvider.GetRequiredService<FinanceAnalyticsService>();
            var summary = Ok(await analytics.SummaryAsync(ctx, null, default));
            Assert.Contains("never revenue", summary.Note);
            Assert.Contains("receivables", summary.Note);
            var usd = Assert.Single(summary.Outstanding.Where(o => o.Currency == "USD"));
            Assert.True(usd.Outstanding > 0);
            var live = summary.ByStatus.Where(b => b.Status == "Issued" || b.Status == "PartiallyPaid").Sum(b => b.Count);
            Assert.True(live >= 1);
        }
    }

    [Fact]
    public async Task Saved_Reports_Are_Private_And_Filters_Validated()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "anowner4", "anowner4@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "AN Lab 4");
        var ctx = await CtxAsync(root, userId, orgId);

        using var scope = root.CreateScope();
        var reports = scope.ServiceProvider.GetRequiredService<ReportService>();
        FailCode(await reports.CreateAsync(ctx, "Bad", "nope", null, "{}", default), "validation");
        FailCode(await reports.CreateAsync(ctx, "Bad", "executive", "orbit", "{}", default), "validation");
        FailCode(await reports.CreateAsync(ctx, "Bad", "executive", null, "{\"drop\":\"x\"}", default), "validation");
        var saved = Ok(await reports.CreateAsync(ctx, "Weekly", "executive", "branch", "{}", default));
        Assert.Equal(2, saved.MetricVersion); // Feature 41: metric catalog v2
        var mine = Ok(await reports.ListMineAsync(ctx, default));
        Assert.Single(mine);
        Assert.True((await reports.DeleteAsync(ctx, saved.ReportId, default)).IsSuccess);
        Assert.Empty(Ok(await reports.ListMineAsync(ctx, default)));
    }

    [Fact]
    public async Task Data_Quality_Finds_Issues_Without_Repairing()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "anowner5", "anowner5@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "AN Lab 5");
        var ctx = await CtxAsync(root, userId, orgId);
        await SeededCaseAsync(root, ctx, "AN-5", "t5", 1);

        using (var scope = root.CreateScope())
        {
            var dq = scope.ServiceProvider.GetRequiredService<DataQualityService>();
            var findings = Ok(await dq.CheckAsync(ctx, default));
            Assert.Contains(findings, f => f.RuleId == "case.missing-branch");
            Assert.All(findings, f => Assert.NotNull(f.Explanation));
        }
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var cases = await sp.GetRequiredService<DentalLab.Application.Cases.Ports.ICaseStore>()
                .SearchAsync(orgId, null, null, null, null, true, "newest", 1, 1, ct: default);
            Assert.True(cases.Total >= 1);
        }
    }

    [Fact]
    public async Task Branch_Comparison_Never_Ranks()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "anowner6", "anowner6@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "AN Lab 6");
        var ctx = await CtxAsync(root, userId, orgId);

        using (var scope = root.CreateScope())
        {
            var orgs = scope.ServiceProvider.GetRequiredService<OrganizationService>();
            Ok(await orgs.CreateBranchAsync(ctx, "North", default));
        }
        using (var scope = root.CreateScope())
        {
            var analytics = scope.ServiceProvider.GetRequiredService<BranchAnalyticsService>();
            var rows = Ok(await analytics.CompareAsync(ctx, default));
            Assert.NotEmpty(rows);
            Assert.All(rows, r => Assert.Contains("no rankings", r.Completeness, StringComparison.OrdinalIgnoreCase));
        }
    }

    [Fact]
    public async Task CrossOrg_Analytics_Is_Blind()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var u1 = await SignupAsync(root, mail, "anowner7a", "anowner7a@lab.test");
        var o1 = await CreateOrgAsync(root, u1, "AN Lab 7a");
        var c1 = await CtxAsync(root, u1, o1);
        var u2 = await SignupAsync(root, mail, "anowner7b", "anowner7b@lab.test");
        var o2 = await CreateOrgAsync(root, u2, "AN Lab 7b");
        var c2 = await CtxAsync(root, u2, o2);

        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var reports = sp.GetRequiredService<ReportService>();
        var saved = Ok(await reports.CreateAsync(c1, "Weekly", "executive", null, "{}", default));
        // Blind cross-org: org2 sees neither the report nor its existence.
        FailCode(await reports.DeleteAsync(c2, saved.ReportId, default), "not-found");
        var mine = Ok(await reports.ListMineAsync(c2, default));
        Assert.Empty(mine);
    }
}
