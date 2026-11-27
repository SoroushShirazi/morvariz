// G48 service-level acceptance: ops health is real state, permission-gated,
// tenant-isolated, and honest about backup (always unverified — 509 NOT_STARTED).

using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Ops;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class OpsTests : IClassFixture<TestDatabase>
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

    private static OpsService Svc(ServiceProvider root)
    {
        var scope = root.CreateScope();
        return scope.ServiceProvider.GetRequiredService<OpsService>();
    }

    [Fact]
    public async Task Health_Reports_Real_State_And_Backup_Stays_Unverified()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "opsowner", "opsowner@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Ops Lab");
        var ctx = await CtxAsync(root, userId, orgId);
        var health = Svc(root);

        var outcome = await health.HealthAsync(ctx);
        Assert.True(outcome.IsSuccess, outcome.Error?.ToString() ?? outcome.Error?.Code);
        var h = outcome.Value!;

        Assert.Equal(orgId, h.OrgId);
        // Real database state: Test DB is migrated, so applied is non-empty and pending is empty.
        Assert.True(h.Database.Connected);
        Assert.NotEmpty(h.Database.Applied);
        Assert.Empty(h.Database.Pending);
        Assert.Equal("available", h.Database.Status);
        // Fresh org: org creation wrote audit outbox rows (relay has not run),
        // so pending is live and non-zero; dead-letters, jobs, failures are empty.
        Assert.True(h.Queues.OutboxPending > 0);
        Assert.Equal(0, h.Queues.OutboxDeadLetter);
        Assert.Equal(0, h.Queues.JobsQueued);
        Assert.Equal(0, h.Queues.JobsDeadLetter);
        Assert.Equal("available", h.Queues.Status);
        Assert.Equal(0, h.Storage.UsedBytes);
        Assert.Equal(0, h.Storage.FileCount);
        Assert.True(h.Storage.MaxBytes > 0);
        Assert.Empty(h.RecentFailures);
        // Real version info, no secrets anywhere in the payload.
        Assert.False(string.IsNullOrWhiteSpace(h.Service.Version));
        Assert.False(string.IsNullOrWhiteSpace(h.Service.Environment));
        var json = System.Text.Json.JsonSerializer.Serialize(h);
        Assert.DoesNotContain("ConnectionString", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("SigningKey", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("password", json, StringComparison.OrdinalIgnoreCase);
        // Backup honesty: no mechanism exists, so it is always unverified.
        Assert.Equal("unverified", h.Backup.Status);
        Assert.Equal("none", h.Backup.Mechanism);
        Assert.Null(h.Backup.LastVerifiedUtc);
        Assert.Contains("509", h.Backup.VerificationPath);
        Assert.Equal("available", h.Overall);
    }

    [Fact]
    public async Task Health_Is_Permission_Gated_And_Tenant_Isolated()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "opsowner2", "opsowner2@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Ops Lab 2");
        var ctx = await CtxAsync(root, userId, orgId);
        var health = Svc(root);

        var reader = ctx with { IsOwner = false, Permissions = ["users.read"] };
        var denied = await health.HealthAsync(reader);
        Assert.True(denied.IsFailure);
        Assert.Equal("forbidden", denied.Error!.Code);

        var auditor = ctx with { IsOwner = false, Permissions = ["audit.read"] };
        var allowed = await health.HealthAsync(auditor);
        Assert.True(allowed.IsSuccess);
        Assert.Equal(orgId, allowed.Value!.OrgId);

        var userB = await SignupAsync(root, mail, "opsowner2b", "opsowner2b@lab.test");
        var orgB = await CreateOrgAsync(root, userB, "Ops Lab 2B");
        var ctxB = await CtxAsync(root, userB, orgB);
        var other = await health.HealthAsync(ctxB);
        Assert.True(other.IsSuccess);
        Assert.Equal(orgB, other.Value!.OrgId);
        Assert.NotEqual(orgId, other.Value.OrgId);
    }
}
