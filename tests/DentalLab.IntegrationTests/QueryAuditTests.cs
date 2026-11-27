// INITIATIVE 6 (Engineer #12): EF query audit -- runtime evidence.
// Seeds one representative org (20 cases, 100 tasks, 50 movements, 20 invoices)
// and counts EF commands per request-path workflow via a test-only
// DbCommandInterceptor. No production code is touched.
//
// Each assertion pins the CURRENT count as an upper bound (with headroom), so
// any future N+1 or unbounded-result regression fails. Measured counts are
// written to test output as [query-audit] lines. Isolated Test DB only.

using System.Data.Common;
using DentalLab.Application.Analytics;
using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Finance;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Inventory;
using DentalLab.Domain.Analytics;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Xunit.Abstractions;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class QueryAuditTests : IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private readonly ITestOutputHelper _output;

    public QueryAuditTests(ITestOutputHelper output)
    {
        _output = output;
    }

    // Counts EF Core commands executed through the SQL Server provider. Registered
    // only on this test host's OperationsDbContext; no production code is touched.
    // A reset immediately before a workflow isolates its command count. The
    // database collection disables parallelization, and the raw provider starts no
    // hosted workers, so no unrelated command can enter the measured interval.
    private sealed class EfCommandCounter : DbCommandInterceptor
    {
        private int _count;
        public int Count => Volatile.Read(ref _count);
        public void Reset() => Volatile.Write(ref _count, 0);
        private void Record() => Interlocked.Increment(ref _count);

        public override ValueTask<DbDataReader?> ReaderExecutedAsync(
            DbCommand command, CommandExecutedEventData eventData, DbDataReader? result,
            CancellationToken cancellationToken = default)
        {
            Record();
            return ValueTask.FromResult(result);
        }

        public override ValueTask<int> NonQueryExecutedAsync(
            DbCommand command, CommandExecutedEventData eventData, int result,
            CancellationToken cancellationToken = default)
        {
            Record();
            return ValueTask.FromResult(result);
        }

        public override ValueTask<object?> ScalarExecutedAsync(
            DbCommand command, CommandExecutedEventData eventData, object? result,
            CancellationToken cancellationToken = default)
        {
            Record();
            return ValueTask.FromResult(result);
        }

        public override DbDataReader? ReaderExecuted(
            DbCommand command, CommandExecutedEventData eventData, DbDataReader? result)
        {
            Record();
            return result;
        }

        public override int NonQueryExecuted(
            DbCommand command, CommandExecutedEventData eventData, int result)
        {
            Record();
            return result;
        }

        public override object? ScalarExecuted(
            DbCommand command, CommandExecutedEventData eventData, object? result)
        {
            Record();
            return result;
        }
    }

    private static (ServiceProvider Root, TestMailBox Mail, EfCommandCounter Counter) New()
    {
        var counter = new EfCommandCounter();
        var root = TestServices.Build(new TestOptions(), counter);
        return (root, root.GetRequiredService<TestMailBox>(), counter);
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

    private sealed record AuditSeed(
        ServiceProvider Root, MembershipContext Ctx, EfCommandCounter Counter,
        List<Guid> CaseIds, Guid ReportId);

    // Representative org: 20 cases (submitted+accepted), 100 tasks (5/case),
    // 50 stock movements (5 items x 2 locations x 5 receipts), 20 invoices.
    private static async Task<AuditSeed> SeedAsync(string tag)
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail, counter) = New();
        var userId = await SignupAsync(root, mail, $"qa{tag}", $"qa{tag}@lab.test");
        var orgId = await CreateOrgAsync(root, userId, $"Query Audit {tag}");
        var ctx = await CtxAsync(root, userId, orgId);

        Guid clinicId;
        Guid catalogItemId;
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            clinicId = AssertOk(await sp.GetRequiredService<CrmService>()
                .CreateClinicAsync(ctx, $"QA Clinic {tag}", null, null, null, null, null, true, null));
            catalogItemId = AssertOk(await sp.GetRequiredService<CatalogService>()
                .CreateItemAsync(ctx, $"QA-{tag}", $"QA Crown {tag}", "Crown", "unit", 100m, "USD", null));
        }

        var caseIds = new List<Guid>();
        for (var c = 0; c < 20; c++)
        {
            using var scope = root.CreateScope();
            var sp = scope.ServiceProvider;
            var cases = sp.GetRequiredService<CaseService>();
            var created = AssertOk(await cases.CreateAsync(ctx, clinicId, null,
                $"QA-PATIENT-{tag}-{c:D2}", "Normal",
                DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7 + c)), null,
                [new CaseLineInput(catalogItemId, "11", "A2", "Zirconia", 1, null)]));
            AssertOk(await cases.SubmitAsync(ctx, created.CaseId));
            AssertOk(await cases.AcceptAsync(ctx, created.CaseId));
            caseIds.Add(created.CaseId);

            var production = sp.GetRequiredService<ProductionService>();
            for (var t = 0; t < 5; t++)
                AssertOk(await production.CreateTaskAsync(ctx, created.CaseId,
                    new TaskInput($"QA task {c:D2}-{t}", null, null, null)));
        }

        var locationIds = new List<Guid>();
        var itemIds = new List<Guid>();
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var inventory = sp.GetRequiredService<InventoryService>();
            for (var l = 0; l < 2; l++)
                locationIds.Add(AssertOk(await inventory.CreateLocationAsync(
                    ctx, $"QA Stock {tag}-{l}")).LocationId);
            for (var i = 0; i < 5; i++)
                itemIds.Add(AssertOk(await inventory.CreateItemAsync(
                    ctx, $"QAS-{tag}-{i}", $"QA Block {tag} {i}", null, "Material",
                    "pc", null, 5m, null, null, CancellationToken.None, null, "None", false, false)).ItemId);
            var n = 0;
            foreach (var itemId in itemIds)
                foreach (var locationId in locationIds)
                    for (var r = 0; r < 5; r++, n++)
                        AssertOk(await inventory.ReceiveAsync(
                            ctx, itemId, locationId, 10m, "pc", null, null, null, $"qa-{tag}-{n}", null));
        }

        using (var scope = root.CreateScope())
        {
            var fin = scope.ServiceProvider.GetRequiredService<FinanceService>();
            foreach (var caseId in caseIds)
                AssertOk(await fin.CreateInvoiceAsync(ctx, caseId, null, 0m));
        }

        Guid reportId;
        using (var scope = root.CreateScope())
        {
            reportId = AssertOk(await scope.ServiceProvider.GetRequiredService<ReportService>()
                .CreateAsync(ctx, $"QA Weekly {tag}", ReportTypes.Executive, null, "{}", default)).ReportId;
        }

        return new AuditSeed(root, ctx, counter, caseIds, reportId);
    }

    private static T AssertOk<T>(DentalLab.Domain.Common.Result<T> result)
    {
        Assert.True(result.IsSuccess, result.Error?.ToString() ?? result.Error?.Code);
        return result.Value!;
    }

    private static void AssertOk(DentalLab.Domain.Common.Result result) =>
        Assert.True(result.IsSuccess, result.Error?.ToString() ?? result.Error?.Code);

    private static async Task<int> MeasureAsync(EfCommandCounter counter, Func<Task> work)
    {
        counter.Reset();
        await work();
        // Every awaited EF operation has completed; the interceptor fires before
        // its command task returns, so no delay or cross-request sampling is used.
        return counter.Count;
    }

    [Fact]
    public async Task CaseListPage_CommandCount_IsBounded()
    {
        var seed = await SeedAsync("list");
        var (root, ctx) = (seed.Root, seed.Ctx);
        int total = 0, items = 0;
        var commands = await MeasureAsync(seed.Counter, async () =>
        {
            using var scope = root.CreateScope();
            var page = AssertOk(await scope.ServiceProvider.GetRequiredService<CaseService>()
                .SearchAsync(ctx, null, null, null, null, false, "due", 1, 50));
            total = page.Total;
            items = page.Items.Count;
        });
        _output.WriteLine($"[query-audit] case-list: {commands} EF commands, total={total}, items={items}");
        Assert.Equal(20, total);
        Assert.Equal(20, items); // one page holds the whole seed; pageSize=50 bounds it
        Assert.True(commands <= 75, $"case list took {commands} EF commands (bound 75)");
    }

    [Fact]
    public async Task CaseDetail_CommandCount_IsBounded()
    {
        var seed = await SeedAsync("detail");
        var (root, ctx) = (seed.Root, seed.Ctx);
        var commands = await MeasureAsync(seed.Counter, async () =>
        {
            using var scope = root.CreateScope();
            var details = AssertOk(await scope.ServiceProvider.GetRequiredService<CaseService>()
                .GetAsync(ctx, seed.CaseIds[0]));
            Assert.Equal(seed.CaseIds[0], details.CaseId);
        });
        _output.WriteLine($"[query-audit] case-detail: {commands} EF commands");
        Assert.True(commands <= 6, $"case detail took {commands} EF commands (bound 6)");
    }

    [Fact]
    public async Task CaseFlow_CommandCount_IsBounded()
    {
        var seed = await SeedAsync("flow");
        var (root, ctx) = (seed.Root, seed.Ctx);
        int days = 0;
        var commands = await MeasureAsync(seed.Counter, async () =>
        {
            using var scope = root.CreateScope();
            var flow = AssertOk(await scope.ServiceProvider.GetRequiredService<CaseService>()
                .CaseFlowAsync(ctx, 30));
            days = flow.Days.Count;
        });
        _output.WriteLine($"[query-audit] case-flow: {commands} EF commands, days={days}");
        Assert.Equal(30, days);
        Assert.True(commands <= 3, $"case flow took {commands} EF commands (bound 3)");
    }

    [Fact]
    public async Task InventoryBalances_CommandCount_IsBounded()
    {
        var seed = await SeedAsync("bal");
        var (root, ctx) = (seed.Root, seed.Ctx);
        int rows = 0;
        var commands = await MeasureAsync(seed.Counter, async () =>
        {
            using var scope = root.CreateScope();
            var balances = AssertOk(await scope.ServiceProvider.GetRequiredService<InventoryService>()
                .BalancesAsync(ctx, null, null));
            rows = balances.Count;
        });
        _output.WriteLine($"[query-audit] inventory-balances: {commands} EF commands, rows={rows}");
        Assert.Equal(10, rows); // 5 items x 2 locations, zero-balance cells skipped
        Assert.True(commands <= 30, $"inventory balances took {commands} EF commands (bound 30)");
    }

    [Fact]
    public async Task InvoiceList_CommandCount_IsBounded()
    {
        var seed = await SeedAsync("inv");
        var (root, ctx) = (seed.Root, seed.Ctx);
        int total = 0, items = 0;
        var commands = await MeasureAsync(seed.Counter, async () =>
        {
            using var scope = root.CreateScope();
            var (list, invTotal) = AssertOk(await scope.ServiceProvider.GetRequiredService<FinanceService>()
                .SearchAsync(ctx, null, null, null, 1, 50));
            total = invTotal;
            items = list.Count;
        });
        _output.WriteLine($"[query-audit] invoice-list: {commands} EF commands, total={total}, items={items}");
        Assert.Equal(20, total);
        Assert.Equal(20, items);
        Assert.True(commands <= 75, $"invoice list took {commands} EF commands (bound 75)");
    }

    [Fact]
    public async Task ReportRun_CommandCount_IsBounded()
    {
        var seed = await SeedAsync("rpt");
        var (root, ctx) = (seed.Root, seed.Ctx);
        var commands = await MeasureAsync(seed.Counter, async () =>
        {
            using var scope = root.CreateScope();
            var outcome = AssertOk(await scope.ServiceProvider.GetRequiredService<ReportRunService>()
                .ExecuteNowAsync(ctx, seed.ReportId));
            Assert.NotEmpty(outcome.Report.Sections);
        });
        _output.WriteLine($"[query-audit] report-run: {commands} EF commands");
        Assert.True(commands <= 160, $"report run took {commands} EF commands (bound 160)");
    }
}
