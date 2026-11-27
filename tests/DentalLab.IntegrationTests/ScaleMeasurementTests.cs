// Batch 54: synthetic multi-tenant scale measurements (isolated Test DB only; Dev untouched).
// Deterministic fixture: 5 orgs x (owner, clinic, item, 2 accepted cases, 2 tasks,
// 2 inspections, 2 small STL assets). Asserts CORRECTNESS + ISOLATION only; timings are
// logged measurements (no SLA assertions — sample is synthetic and tiny by design).

using System.Diagnostics;
using DentalLab.Application.Cases;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Crm;
using DentalLab.Application.Files;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Ops.Ports;
using DentalLab.Application.Tenancy;
using DentalLab.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit.Abstractions;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class ScaleMeasurementTests : IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private readonly ITestOutputHelper _out;

    public ScaleMeasurementTests(ITestOutputHelper output) => _out = output;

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

    private static byte[] BinaryStl(int facets = 1)
    {
        var bytes = new byte[84 + 50 * facets];
        BitConverter.GetBytes((uint)facets).CopyTo(bytes, 80);
        for (var i = 0; i < facets; i++)
        {
            var at = 84 + 50 * i;
            float[] values = [0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1, 0];
            for (var v = 0; v < values.Length; v++)
                BitConverter.GetBytes(values[v]).CopyTo(bytes, at + v * 4);
        }
        return bytes;
    }

    private sealed record FixtureOrg(Guid OrgId, MembershipContext Ctx, List<Guid> CaseIds);

    private static async Task<List<FixtureOrg>> SeedFiveOrgsAsync(ServiceProvider root, TestMailBox mail, string tag)
    {
        var orgs = new List<FixtureOrg>();
        for (var i = 0; i < 5; i++)
        {
            var user = await SignupAsync(root, mail, $"scale{tag}o{i}", $"scale{tag}o{i}@lab.test");
            Guid orgId;
            MembershipContext ctx;
            using (var scope = root.CreateScope())
            {
                orgId = (await scope.ServiceProvider.GetRequiredService<OrganizationService>()
                    .CreateAsync(user, $"Scale Lab {tag}-{i}", "UTC")).Value;
                var ms = scope.ServiceProvider.GetRequiredService<IMembershipStore>();
                var m = await ms.FindActiveAsync(user, orgId);
                Assert.NotNull(m);
                ctx = new MembershipContext(m!.UserId, m.MembershipId, m.OrgId, m.BranchId,
                    await ms.IsOwnerAsync(m.MembershipId), await ms.GetPermissionsAsync(m.MembershipId), m.TokenVersion);
            }
            var caseIds = new List<Guid>();
            for (var c = 0; c < 2; c++)
            {
                using var scope = root.CreateScope();
                var sp = scope.ServiceProvider;
                var clinic = await sp.GetRequiredService<CrmService>().CreateClinicAsync(
                    ctx, $"Scale Clinic {tag}-{i}-{c}", null, null, null, null, null, true, null);
                Assert.True(clinic.IsSuccess, clinic.Error?.ToString());
                var item = await sp.GetRequiredService<DentalLab.Application.Catalog.CatalogService>()
                    .CreateItemAsync(ctx, $"SCL-{tag}-{i}-{c}", "Crown", "Crown", "unit", 10m, "USD", null);
                Assert.True(item.IsSuccess, item.Error?.ToString());
                var cases = sp.GetRequiredService<CaseService>();
                var created = await cases.CreateAsync(ctx, clinic.Value, null, $"P-SC-{i}-{c}", "Normal",
                    DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)), null,
                    [new CaseLineInput(item.Value, "11", "A2", null, 1, null)]);
                Assert.True(created.IsSuccess, created.Error?.ToString());
                Assert.True((await cases.SubmitAsync(ctx, created.Value.CaseId)).IsSuccess);
                Assert.True((await cases.AcceptAsync(ctx, created.Value.CaseId)).IsSuccess);
                var prod = sp.GetRequiredService<ProductionService>();
                var task = await prod.CreateTaskAsync(ctx, created.Value.CaseId,
                    new TaskInput($"Scale job {tag}-{i}-{c}", null, null, null));
                Assert.True(task.IsSuccess, task.Error?.ToString());
                var insp = await prod.RecordInspectionAsync(ctx, created.Value.CaseId, null, "Pass", "Scale check ok.");
                Assert.True(insp.IsSuccess, insp.Error?.ToString());
                var files = sp.GetRequiredService<DigitalAssetService>();
                var stl = BinaryStl(2);
                using var content = new MemoryStream(stl);
                var up = await files.UploadAsync(ctx, $"scale{tag}-{i}-{c}.stl", "model/stl", stl.Length, content, created.Value.CaseId);
                Assert.True(up.IsSuccess, up.Error?.ToString());
                caseIds.Add(created.Value.CaseId);
            }
            orgs.Add(new FixtureOrg(orgId, ctx, caseIds));
        }
        return orgs;
    }

    [Fact]
    public async Task MultiOrg_Search_Is_Correct_And_Isolated_Under_Concurrency()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var orgs = await SeedFiveOrgsAsync(root, mail, "cc");

        var sw = Stopwatch.StartNew();
        var results = await Task.WhenAll(orgs.Select(async o =>
        {
            using var scope = root.CreateScope();
            var cases = scope.ServiceProvider.GetRequiredService<CaseService>();
            var page = await cases.SearchAsync(o.Ctx, null, null, null, null, false, "newest", 1, 50);
            Assert.True(page.IsSuccess);
            // Cross-org read of the next org's first case must be blind 404.
            var foreign = orgs[(orgs.IndexOf(o) + 1) % orgs.Count].CaseIds[0];
            var cross = await cases.GetAsync(o.Ctx, foreign);
            Assert.True(cross.IsFailure);
            Assert.Equal("not-found", cross.Error!.Code);
            return page.Value.Total;
        }));
        sw.Stop();
        Assert.All(results, t => Assert.Equal(2, t));
        _out.WriteLine($"CONC-SEARCH 5 orgs x parallel search+cross-probe: {sw.ElapsedMilliseconds}ms total");
    }

    [Fact]
    public async Task Workload_And_Queue_Depths_Are_PerOrg()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var orgs = await SeedFiveOrgsAsync(root, mail, "qd");

        var sw = Stopwatch.StartNew();
        foreach (var o in orgs)
        {
            using var scope = root.CreateScope();
            var store = scope.ServiceProvider.GetRequiredService<IOpsStore>();
            var depths = await store.GetQueueDepthsAsync(o.OrgId);
            var failures = await store.GetRecentFailuresAsync(o.OrgId, 5);
            var storage = await store.GetStorageStateAsync(o.OrgId);
            Assert.True(depths.OutboxPending >= 0);
            Assert.True(storage.UsedBytes > 0); // 2 STL assets per org
            Assert.Equal(2, storage.FileCount);
            _ = failures;
        }
        sw.Stop();
        _out.WriteLine($"PERORG-DEPTHS 5 orgs x (depths+failures+storage): {sw.ElapsedMilliseconds}ms total");
    }

    [Fact]
    public async Task Asset_Upload_Throughput_And_Storage_Accounting()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var orgs = await SeedFiveOrgsAsync(root, mail, "up");

        var sw = Stopwatch.StartNew();
        var stl = BinaryStl(4); // 284 bytes
        foreach (var o in orgs)
        {
            using var scope = root.CreateScope();
            var files = scope.ServiceProvider.GetRequiredService<DigitalAssetService>();
            using var content = new MemoryStream(stl);
            var up = await files.UploadAsync(o.Ctx, $"extra-{o.OrgId:N}.stl", "model/stl", stl.Length, content, o.CaseIds[0]);
            Assert.True(up.IsSuccess, up.Error?.ToString());
        }
        sw.Stop();
        _out.WriteLine($"UPLOAD 5 x 284B STL across 5 orgs: {sw.ElapsedMilliseconds}ms total");

        using (var scope = root.CreateScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<IOpsStore>();
            foreach (var o in orgs)
            {
                var storage = await store.GetStorageStateAsync(o.OrgId);
                Assert.Equal(3, storage.FileCount); // 2 fixture + 1 extra
            }
        }
    }

    [Fact]
    public async Task Direct_DbSet_Reads_Stay_Tenant_Scoped_At_Fixture_Scale()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var orgs = await SeedFiveOrgsAsync(root, mail, "db");

        using var scope = root.CreateScope();
        var tenantScope = scope.ServiceProvider.GetRequiredService<ITenantScope>();
        var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();

        foreach (var o in orgs)
        {
            using (tenantScope.BeginScope(o.OrgId))
            {
                Assert.Equal(2, await db.Cases.CountAsync());
                Assert.Equal(2, await db.ProductionTasks.CountAsync());
                Assert.Equal(2, await db.QualityInspections.CountAsync());
                Assert.Equal(2, await db.DigitalAssets.CountAsync());
            }
        }
        // No scope -> fail closed.
        Assert.Empty(await db.Cases.ToListAsync());
    }
}
