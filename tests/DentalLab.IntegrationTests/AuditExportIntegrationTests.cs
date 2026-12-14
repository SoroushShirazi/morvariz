// G45 integration acceptance: server-side full-history audit export reads
// the REAL audit store (outbox relay drained first) through the real reader.
// Permission-gated (audit.export), org-scoped, CSV-shaped with the stable
// header. Cap/truncation/formula-guard unit behavior lives in
// AuditExportServiceTests (UnitTests).

using DentalLab.Application.Audit;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Infrastructure.Processing;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class AuditExportIntegrationTests : IClassFixture<TestDatabase>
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

    private static async Task RunRelayAsync(ServiceProvider root)
    {
        using var scope = root.CreateScope();
        await scope.ServiceProvider.GetRequiredService<OutboxRelay>().DispatchDueBatchAsync(CancellationToken.None);
    }

    [Fact]
    public async Task Export_Returns_Real_History_As_Guarded_Csv()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "exportowner", "exportowner@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Export Lab");
        var ctx = await CtxAsync(root, userId, orgId);
        // Org creation itself emits no audit event; invitations do (proven in
        // M04IdentityTests), so invite + relay to seed real history.
        using (var scope = root.CreateScope())
        {
            var ms = scope.ServiceProvider.GetRequiredService<MembershipService>();
            Assert.True((await ms.InviteAsync(ctx, "export-audited@lab.test", [])).IsSuccess);
        }
        await RunRelayAsync(root);

        AuditExport export;
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<AuditExportService>();
            var result = await svc.ExportAsync(ctx, null, null, null);
            Assert.True(result.IsSuccess, result.Error?.ToString() ?? result.Error?.Code);
            export = result.Value!;
        }

        // Real rows (org creation is audited), stable header, no truncation.
        Assert.True(export.Total > 0);
        Assert.Equal(export.Total, export.RowCount);
        Assert.False(export.Truncated);
        var lines = export.Csv.Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(l => l.TrimEnd('\r')).ToArray();
        Assert.Equal("time,action,actorKind,actorId,resourceKind,resourceId,outcome,detail,reason,correlationId", lines[0]);
        Assert.True(lines.Length > 1);
    }

    [Fact]
    public async Task Export_Is_Permission_Gated_And_Org_Scoped()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "exportowner2", "exportowner2@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Export Lab 2");
        var ctx = await CtxAsync(root, userId, orgId);
        await RunRelayAsync(root);

        // audit.read alone is not enough.
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<AuditExportService>();
            var bare = ctx with { IsOwner = false, Permissions = ["audit.read"] };
            var denied = await svc.ExportAsync(bare, null, null, null);
            Assert.True(denied.IsFailure);
            Assert.Equal("forbidden", denied.Error!.Code);
        }

        // A caller from another org only ever sees their own org's rows.
        var userB = await SignupAsync(root, mail, "exportowner2b", "exportowner2b@lab.test");
        var orgB = await CreateOrgAsync(root, userB, "Export Lab 2B");
        var ctxB = await CtxAsync(root, userB, orgB);
        await RunRelayAsync(root);
        using (var scope = root.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<AuditExportService>();
            var other = await svc.ExportAsync(ctxB, null, null, null);
            Assert.True(other.IsSuccess);
            Assert.DoesNotContain(orgId.ToString(), other.Value!.Csv);
        }
    }
}
