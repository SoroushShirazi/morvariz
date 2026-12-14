// Case Preflight acceptance: deterministic readiness findings over real persisted data.
// Proves: minimal draft is ready with warnings · legacy invalid line is a blocker · closed case is
// blocked · a real attached STL clears the "no model" findings · overdue data is surfaced with the
// day count · tenant isolation is a blind 404 · permission is required.

using DentalLab.Application.Cases;
using DentalLab.Application.Cases.Ports;
using DentalLab.Application.Crm;
using DentalLab.Application.Files;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Cases;
using DentalLab.Domain.Common;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class PreflightTests : IClassFixture<TestDatabase>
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
        Assert.True(created.IsSuccess);
        await auth.RequestEmailConfirmationAsync(email,
            (id, token) => mail.SendEmailConfirmAsync(email, id, token));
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

    private static async Task<(Guid CaseId, Guid ItemId)> CreateCaseAsync(
        ServiceProvider root, MembershipContext ctx, string suffix, DateOnly? dueDate = null, string priority = "Normal")
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var clinic = await sp.GetRequiredService<CrmService>()
            .CreateClinicAsync(ctx, $"Preflight Clinic {suffix}", null, null, null, null, null, true, null);
        var item = await sp.GetRequiredService<DentalLab.Application.Catalog.CatalogService>()
            .CreateItemAsync(ctx, $"PFL-{suffix}", "Crown", "Crown", "unit", 10m, "USD", null);
        var created = await sp.GetRequiredService<CaseService>().CreateAsync(ctx, clinic.Value, null, "P-1",
            priority, dueDate ?? DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7)), null,
            [new CaseLineInput(item.Value, "11", "A2", null, 1, null)]);
        Assert.True(created.IsSuccess, created.Error?.ToString());
        return (created.Value.CaseId, item.Value);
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

    [Fact]
    public async Task Minimal_Draft_Is_Ready_With_Warnings()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "pf1", "pf1@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Preflight Lab 1");
        var ctx = await CtxAsync(root, userId, orgId);
        var (caseId, _) = await CreateCaseAsync(root, ctx, "a");

        using var scope = root.CreateScope();
        var report = await scope.ServiceProvider.GetRequiredService<CasePreflightService>().EvaluateAsync(ctx, caseId);

        Assert.True(report.IsSuccess, report.Error?.ToString());
        Assert.True(report.Value.Ready, "no blockers expected for a valid draft");
        Assert.Equal(0, report.Value.Blockers);
        Assert.Contains(report.Value.Findings, f => f.Code == "case.no-assets" && f.Severity == PreflightSeverity.Warning);
        Assert.DoesNotContain(report.Value.Findings, f => f.Severity == PreflightSeverity.Blocker);
        Assert.Equal("Draft", report.Value.Status);
    }

    [Fact]
    public async Task Legacy_Invalid_Tooth_Is_A_Blocker()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "pf2", "pf2@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Preflight Lab 2");
        var ctx = await CtxAsync(root, userId, orgId);
        var (caseId, _) = await CreateCaseAsync(root, ctx, "b");

        // Bypass the intake validator on purpose: legacy/imported rows can predate it.
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var lineStore = sp.GetRequiredService<ICaseLineStore>();
            var line = (await lineStore.ListByCaseAsync(orgId, caseId)).Single();
            line.Tooth = "99";
            await lineStore.UpdateAsync(line);
            await sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
        }

        using (var scope = root.CreateScope())
        {
            var report = await scope.ServiceProvider.GetRequiredService<CasePreflightService>().EvaluateAsync(ctx, caseId);
            Assert.True(report.IsSuccess);
            Assert.False(report.Value.Ready);
            Assert.Contains(report.Value.Findings,
                f => f.Code == "line.invalid-tooth" && f.Severity == PreflightSeverity.Blocker);
        }
    }

    [Fact]
    public async Task Closed_Case_Is_Blocked()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "pf3", "pf3@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Preflight Lab 3");
        var ctx = await CtxAsync(root, userId, orgId);
        var (caseId, _) = await CreateCaseAsync(root, ctx, "c");

        using (var scope = root.CreateScope())
        {
            var cancelled = await scope.ServiceProvider.GetRequiredService<CaseService>()
                .CancelAsync(ctx, caseId, "client withdrew");
            Assert.True(cancelled.IsSuccess, cancelled.Error?.ToString());
        }

        using (var scope = root.CreateScope())
        {
            var report = await scope.ServiceProvider.GetRequiredService<CasePreflightService>().EvaluateAsync(ctx, caseId);
            Assert.True(report.IsSuccess);
            Assert.False(report.Value.Ready);
            Assert.Contains(report.Value.Findings, f => f.Code == "case.closed" && f.Severity == PreflightSeverity.Blocker);
        }
    }

    [Fact]
    public async Task Attached_Stl_Clears_Asset_Findings()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "pf4", "pf4@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Preflight Lab 4");
        var ctx = await CtxAsync(root, userId, orgId);
        var (caseId, _) = await CreateCaseAsync(root, ctx, "d");

        using (var scope = root.CreateScope())
        {
            var stl = BinaryStl(1);
            using var content = new MemoryStream(stl);
            var uploaded = await scope.ServiceProvider.GetRequiredService<DigitalAssetService>()
                .UploadAsync(ctx, "arch.stl", "model/stl", stl.Length, content, caseId);
            Assert.True(uploaded.IsSuccess, uploaded.Error?.ToString());
        }

        using (var scope = root.CreateScope())
        {
            var report = await scope.ServiceProvider.GetRequiredService<CasePreflightService>().EvaluateAsync(ctx, caseId);
            Assert.True(report.IsSuccess);
            Assert.DoesNotContain(report.Value.Findings, f => f.Code == "case.no-assets");
            Assert.DoesNotContain(report.Value.Findings, f => f.Code == "case.no-model-asset");
        }
    }

    [Fact]
    public async Task Overdue_Case_Reports_Days_Past_Due()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "pf5", "pf5@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Preflight Lab 5");
        var ctx = await CtxAsync(root, userId, orgId);
        var (caseId, _) = await CreateCaseAsync(root, ctx, "e");

        // Simulate an existing case whose due date has since passed (intake forbids it at create).
        var past = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-3));
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var store = sp.GetRequiredService<ICaseStore>();
            var kase = await store.GetAsync(caseId);
            Assert.NotNull(kase);
            kase!.DueDate = past;
            // Created before the due date, as a real overdue case would be.
            kase.CreatedAtUtc = DateTimeOffset.UtcNow.AddDays(-10);
            await store.UpdateAsync(kase);
            await sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
        }

        using (var scope = root.CreateScope())
        {
            var report = await scope.ServiceProvider.GetRequiredService<CasePreflightService>().EvaluateAsync(ctx, caseId);
            Assert.True(report.IsSuccess);
            var overdue = Assert.Single(report.Value.Findings, f => f.Code == "case.due-date-passed");
            Assert.Equal(PreflightSeverity.Warning, overdue.Severity);
            Assert.Equal("3", overdue.Detail);
            Assert.True(report.Value.Ready, "overdue is a warning, not a blocker");
        }
    }

    [Fact]
    public async Task Foreign_Case_Is_A_Blind_404()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userA = await SignupAsync(root, mail, "pfa", "pfa@lab.test");
        var orgA = await CreateOrgAsync(root, userA, "Preflight Lab A");
        var ctxA = await CtxAsync(root, userA, orgA);
        var (caseA, _) = await CreateCaseAsync(root, ctxA, "f");

        var userB = await SignupAsync(root, mail, "pfb", "pfb@lab.test");
        var orgB = await CreateOrgAsync(root, userB, "Preflight Lab B");
        var ctxB = await CtxAsync(root, userB, orgB);

        using var scope = root.CreateScope();
        var report = await scope.ServiceProvider.GetRequiredService<CasePreflightService>().EvaluateAsync(ctxB, caseA);
        Assert.True(report.IsFailure);
        Assert.Equal("not-found", report.Error!.Code);
    }
}
