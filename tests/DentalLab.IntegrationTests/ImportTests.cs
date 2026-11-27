// G44 service-level acceptance: catalog CSV import lifecycle — upload validation,
// preview without persistence, execute with row-level outcomes, idempotent retry
// and re-upload, duplicate handling, tenant isolation, permissions, audit.

using DentalLab.Application.Catalog;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Import;
using DentalLab.Infrastructure.Processing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class ImportTests : IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";

    private const string Mapping =
        """{"code":0,"name":1,"category":2,"unit":3,"basePrice":4,"currency":5,"description":6}""";

    private const string SampleCsv =
        "code,name,category,unit,basePrice,currency,description\n" +
        "IMP-1,Crown A,Crown,unit,10,USD,First\n" +
        "IMP-2,Bridge B,Bridge,unit,20.5,USD,\n" +
        "BAD,,Crown,unit,5,USD,Missing name\n" +
        "IMP-1,Crown Dup,Crown,unit,10,USD,Internal dup\n";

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

    private static ImportService Svc(ServiceProvider root)
    {
        var scope = root.CreateScope();
        return scope.ServiceProvider.GetRequiredService<ImportService>();
    }

    private static T Need<T>(DentalLab.Domain.Common.Result<T> r)
    {
        Assert.True(r.IsSuccess, r.Error?.ToString() ?? r.Error?.Code);
        return r.Value!;
    }

    private static void FailCode<T>(DentalLab.Domain.Common.Result<T> r, string code)
    {
        Assert.True(r.IsFailure, "expected failure, got success");
        Assert.Equal(code, r.Error!.Code);
    }

    private static async Task<int> CatalogCountAsync(ServiceProvider root, MembershipContext ctx)
    {
        using var scope = root.CreateScope();
        var catalog = scope.ServiceProvider.GetRequiredService<CatalogService>();
        var found = await catalog.SearchItemsAsync(ctx, null, null, true, 1, 200);
        Assert.True(found.IsSuccess);
        return found.Value.Total;
    }

    [Fact]
    public async Task Upload_Previews_Without_Persisting_Then_Executes_With_Row_Outcomes()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "impowner", "impowner@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Imp Lab");
        var ctx = await CtxAsync(root, userId, orgId);
        var svc = Svc(root);
        var bytes = System.Text.Encoding.UTF8.GetBytes(SampleCsv);

        var uploaded = Need(await svc.UploadAsync(ctx, "items.csv", bytes, Mapping));
        Assert.Equal("Previewed", uploaded.Status);
        Assert.Equal(4, uploaded.TotalRows);
        Assert.Equal(2, uploaded.ValidRows);
        Assert.Equal(1, uploaded.InvalidRows);
        Assert.Equal(1, uploaded.DuplicateRows);
        Assert.Equal(4, uploaded.Preview.Count);
        Assert.Contains(uploaded.Preview, r => r.Outcome == "valid" && r.Code == "IMP-1");
        Assert.Contains(uploaded.Preview, r => r.Outcome == "invalid" && r.Code == "BAD");
        Assert.Contains(uploaded.Preview, r => r.Outcome == "duplicate" && r.Code == "IMP-1");

        // Dry run persists nothing (job row excluded from the catalog count).
        Assert.Equal(0, await CatalogCountAsync(root, ctx));

        // Review survives reload: the job carries its preview.
        var reloaded = Need(await svc.GetAsync(ctx, uploaded.JobId));
        Assert.Equal(4, reloaded.Preview.Count);

        var executed = Need(await svc.ExecuteAsync(ctx, uploaded.JobId));
        Assert.Equal("Executed", executed.Status);
        Assert.Equal(2, executed.CreatedCount);
        Assert.Equal(0, executed.SkippedCount);
        Assert.Equal(0, executed.FailedCount);
        Assert.Equal(2, executed.Results.Count);
        Assert.All(executed.Results, r => Assert.Equal("created", r.Outcome));
        Assert.Equal(2, await CatalogCountAsync(root, ctx));

        // Re-execution is idempotent: same recorded summary, no new rows.
        var replay = Need(await svc.ExecuteAsync(ctx, uploaded.JobId));
        Assert.Equal("Executed", replay.Status);
        Assert.Equal(2, replay.CreatedCount);
        Assert.Equal(2, await CatalogCountAsync(root, ctx));

        // Re-upload of the same file is safe: everything is duplicate or invalid.
        var reupload = Need(await svc.UploadAsync(ctx, "items.csv", bytes, Mapping));
        Assert.Equal(0, reupload.ValidRows);
        Assert.Equal(1, reupload.InvalidRows);
        Assert.Equal(3, reupload.DuplicateRows);
        var reExecuted = Need(await svc.ExecuteAsync(ctx, reupload.JobId));
        Assert.Equal(0, reExecuted.CreatedCount);
        Assert.Equal(0, reExecuted.FailedCount);
        Assert.Equal(2, await CatalogCountAsync(root, ctx));
    }

    [Fact]
    public async Task Upload_Rejects_Bad_Files_Mappings_And_Enforces_Boundaries()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "impowner2", "impowner2@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Imp Lab 2");
        var ctx = await CtxAsync(root, userId, orgId);
        var svc = Svc(root);
        var good = System.Text.Encoding.UTF8.GetBytes("code,name,category,unit,basePrice\nIMP-9,Item Nine,Crown,unit,5\n");

        FailCode(await svc.UploadAsync(ctx, "items.txt", good, """{"code":0,"name":1,"category":2,"unit":3,"basePrice":4}"""), "validation");
        FailCode(await svc.UploadAsync(ctx, "empty.csv", [], Mapping), "validation");
        // ZIP magic (an .xlsx renamed to .csv) is rejected with Save-As guidance.
        FailCode(await svc.UploadAsync(ctx, "items.csv", [0x50, 0x4B, 0x03, 0x04, 0x00], Mapping), "validation");
        // Binary content is rejected.
        FailCode(await svc.UploadAsync(ctx, "items.csv", [0x41, 0x00, 0x42], Mapping), "validation");
        // Unbalanced quotes are rejected, not silently misparsed.
        FailCode(await svc.UploadAsync(ctx, "items.csv",
            System.Text.Encoding.UTF8.GetBytes("code,name,category,unit,basePrice\n\"IMP-9,Item Nine,Crown,unit,5\n"), Mapping), "validation");
        // Mapping problems: missing field, unknown field, out-of-range, doubled column.
        FailCode(await svc.UploadAsync(ctx, "items.csv", good, """{"code":0,"name":1,"category":2,"unit":3}"""), "validation");
        FailCode(await svc.UploadAsync(ctx, "items.csv", good, """{"code":0,"name":1,"category":2,"unit":3,"basePrice":4,"color":5}"""), "validation");
        FailCode(await svc.UploadAsync(ctx, "items.csv", good, """{"code":0,"name":1,"category":2,"unit":3,"basePrice":9}"""), "validation");
        FailCode(await svc.UploadAsync(ctx, "items.csv", good, """{"code":0,"name":0,"category":2,"unit":3,"basePrice":4}"""), "validation");
        FailCode(await svc.UploadAsync(ctx, "items.csv", good, "not-json"), "validation");
        // Row cap: 1001 data rows are refused before any work happens.
        var big = new System.Text.StringBuilder("code,name,category,unit,basePrice\n");
        for (var i = 0; i < 1001; i++) big.AppendLine($"BIG-{i},Item {i},Crown,unit,1");
        FailCode(await svc.UploadAsync(ctx, "big.csv",
            System.Text.Encoding.UTF8.GetBytes(big.ToString()),
            """{"code":0,"name":1,"category":2,"unit":3,"basePrice":4}"""), "validation");
        Assert.Equal(0, await CatalogCountAsync(root, ctx));
    }

    [Fact]
    public async Task Import_Is_Tenant_Isolated_Permission_Gated_And_Audited()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "impowner3", "impowner3@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Imp Lab 3");
        var ctx = await CtxAsync(root, userId, orgId);
        var svc = Svc(root);
        var bytes = System.Text.Encoding.UTF8.GetBytes("code,name,category,unit,basePrice\nIMP-7,Item Seven,Crown,unit,5\n");
        var mapping = """{"code":0,"name":1,"category":2,"unit":3,"basePrice":4}""";
        var uploaded = Need(await svc.UploadAsync(ctx, "items.csv", bytes, mapping));

        var userB = await SignupAsync(root, mail, "impowner3b", "impowner3b@lab.test");
        var orgB = await CreateOrgAsync(root, userB, "Imp Lab 3B");
        var ctxB = await CtxAsync(root, userB, orgB);
        // Same codes are valid in another org (isolation is by org, not code).
        var other = Need(await svc.UploadAsync(ctxB, "items.csv", bytes, mapping));
        Assert.Equal(1, other.ValidRows);
        FailCode(await svc.GetAsync(ctxB, uploaded.JobId), "not-found");
        FailCode(await svc.ExecuteAsync(ctxB, uploaded.JobId), "not-found");

        // Permissions: readers may review and list, only managers may upload/execute.
        var reader = ctx with { IsOwner = false, Permissions = ["catalog.read", "users.read"] };
        var seen = Need(await svc.GetAsync(reader, uploaded.JobId));
        Assert.Equal(1, seen.ValidRows);
        var listed = await svc.ListAsync(reader, 1, 50);
        Assert.True(listed.IsSuccess);
        FailCode(await svc.UploadAsync(reader, "items.csv", bytes, mapping), "forbidden");
        FailCode(await svc.ExecuteAsync(reader, uploaded.JobId), "forbidden");
        var stranger = ctx with { IsOwner = false, Permissions = ["users.read"] };
        FailCode(await svc.GetAsync(stranger, uploaded.JobId), "forbidden");

        // Audit trail records the upload and the execution.
        Need(await svc.ExecuteAsync(ctx, uploaded.JobId));
        using (var scope = root.CreateScope())
            await scope.ServiceProvider.GetRequiredService<OutboxRelay>().DispatchDueBatchAsync(CancellationToken.None);
        using (var scope = root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<DentalLab.Infrastructure.Persistence.OperationsDbContext>();
            var actions = await db.AuditEvents.IgnoreQueryFilters()
                .Where(a => a.TenantId == orgId && a.ResourceKind == "import-job")
                .Select(a => a.Action).ToListAsync();
            Assert.Contains("import.uploaded", actions);
            Assert.Contains("import.executed", actions);
        }
    }
}
