// H1 regression: retention.manage is the retention/privacy/review authority.
// users.manage is a user-administration grant and must never authorize legal
// hold, privacy intake, or internal reviews. Synthetic fixtures, isolated Test DB.

using DentalLab.Application.Governance;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Domain.Common;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class GovernanceRetentionPermTests : IClassFixture<TestDatabase>, IClassFixture<ApiFactory>
{
    private const string Pw = "Str0ngPassw0rd!";
    private readonly ApiFactory _factory;

    public GovernanceRetentionPermTests(TestDatabase database, ApiFactory factory)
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

    private static T Ok<T>(Result<T> r)
    {
        Assert.True(r.IsSuccess, r.Error?.ToString() ?? r.Error?.Code);
        return r.Value!;
    }

    private static void FailCode<T>(Result<T> r, string code)
    {
        Assert.True(r.IsFailure, "expected failure, got success");
        Assert.Equal(code, r.Error!.Code);
    }

    private static void FailCode(Result r, string code)
    {
        Assert.True(r.IsFailure, "expected failure, got success");
        Assert.Equal(code, r.Error!.Code);
    }

    private static void Ok(Result r)
    {
        Assert.True(r.IsSuccess, r.Error?.ToString() ?? r.Error?.Code);
    }

    [Fact]
    public async Task Retention_Paths_Require_Retention_Manage_Not_Users_Manage()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "h1owner", "h1owner@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "H1 Retention Lab");
        var owner = await CtxAsync(root, userId, orgId);

        // One DI scope per operation mirrors one HTTP request per operation:
        // a single scope would keep the same tracked RetentionPolicy instance
        // alive across two upserts (production never shares a scope that way).
        async Task<Result<RetentionPolicyDetails>> SetPolicy(MembershipContext c, string retention)
        {
            using var scope = root.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<PrivacyService>()
                .SetPolicyAsync(c, "case-records", retention, legalHold: true);
        }

        async Task<Result<DataRequestDetails>> Intake(MembershipContext c)
        {
            using var scope = root.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<PrivacyService>()
                .IntakeRequestAsync(c, "erasure", "Patient case records");
        }

        async Task<Result<ReviewDetails>> OpenReview(MembershipContext c)
        {
            using var scope = root.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<ReviewService>()
                .OpenAsync(c, "retention", "Quarterly retention review", owner.MembershipId);
        }

        async Task<IReadOnlyList<RetentionPolicyDetails>> ListPolicies(MembershipContext c)
        {
            using var scope = root.CreateScope();
            return Ok(await scope.ServiceProvider.GetRequiredService<PrivacyService>().ListPoliciesAsync(c));
        }

        async Task<IReadOnlyList<DataRequestDetails>> ListRequests(MembershipContext c)
        {
            using var scope = root.CreateScope();
            return Ok(await scope.ServiceProvider.GetRequiredService<PrivacyService>().ListRequestsAsync(c, null));
        }

        async Task<IReadOnlyList<ReviewDetails>> ListReviews(MembershipContext c)
        {
            using var scope = root.CreateScope();
            return Ok(await scope.ServiceProvider.GetRequiredService<ReviewService>().ListAsync(c, null));
        }

        // The owner bypasses the catalog by design and keeps full access.
        Ok(await SetPolicy(owner, "7 years"));

        // users.manage is user administration — it must not confer legal hold,
        // privacy intake, or review authority.
        var userAdmin = owner with { IsOwner = false, Permissions = ["users.read", "users.manage"] };
        FailCode(await SetPolicy(userAdmin, "7 years"), "forbidden");
        FailCode(await Intake(userAdmin), "forbidden");
        FailCode(await OpenReview(userAdmin), "forbidden");

        // The dedicated grant authorizes all three without widening user admin.
        var retention = owner with { IsOwner = false, Permissions = ["users.read", "retention.manage"] };
        Ok(await SetPolicy(retention, "8 years"));
        Ok(await Intake(retention));
        Ok(await OpenReview(retention));

        // A read-only viewer keeps list access but never mutations.
        var viewer = owner with { IsOwner = false, Permissions = ["users.read"] };
        Assert.NotEmpty(await ListPolicies(viewer));
        Assert.NotEmpty(await ListRequests(viewer));
        Assert.NotEmpty(await ListReviews(viewer));
        FailCode(await SetPolicy(viewer, "1 year"), "forbidden");
    }

    [Fact]
    public async Task Retention_Is_Tenant_Scoped()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerA = await SignupAsync(root, mail, "h1a", "h1a@lab.test");
        var orgA = await CreateOrgAsync(root, ownerA, "H1 Tenant A");
        var ownerB = await SignupAsync(root, mail, "h1b", "h1b@lab.test");
        var orgB = await CreateOrgAsync(root, ownerB, "H1 Tenant B");

        var ctxA = await CtxAsync(root, ownerA, orgA);
        var ctxB = await CtxAsync(root, ownerB, orgB);

        using var scope = root.CreateScope();
        var privacy = scope.ServiceProvider.GetRequiredService<PrivacyService>();
        Ok(await privacy.SetPolicyAsync(ctxA, "case-records", "7 years", legalHold: true));
        Ok(await privacy.IntakeRequestAsync(ctxA, "erasure", "Tenant A records"));

        // Tenant B sees only its own (empty) governance state.
        Assert.Empty(Ok(await privacy.ListPoliciesAsync(ctxB)));
        Assert.Empty(Ok(await privacy.ListRequestsAsync(ctxB, null)));
    }

    [Fact]
    public async Task Administrator_Seed_Includes_Retention_And_Reports_Manage()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "h1seed", "h1seed@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "H1 Seed Lab");

        using var scope = root.CreateScope();
        var roles = scope.ServiceProvider.GetRequiredService<IRoleStore>();
        var admin = (await roles.ListByOrgAsync(orgId, default))
            .Single(r => r.Name == OrganizationService.AdministratorRoleName);
        var grants = await roles.GetPermissionsAsync(admin.RoleId, default);

        // New orgs must match the catalog: an Administrator keeps every
        // governance capability the H1/H3 gates now require, so the backfill
        // and the seed agree for existing and new organizations alike.
        Assert.Contains("retention.manage", grants);
        Assert.Contains("reports.manage", grants);
        Assert.Contains("reports.view", grants);
        Assert.DoesNotContain("retention.manage", PermissionCatalog.PortalCeiling);
        Assert.DoesNotContain("reports.manage", PermissionCatalog.PortalCeiling);
    }

    [Fact]
    public async Task Retention_Endpoint_Returns_403_Without_Retention_Manage_And_200_With_It()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var ownerId = await SignupAsync(root, mail, "h1http", "h1http@lab.test");
        var orgId = await CreateOrgAsync(root, ownerId, "H1 Http Lab");
        var ownerCtx = await CtxAsync(root, ownerId, orgId);

        Guid roleId;
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            roleId = Ok(await sp.GetRequiredService<RoleService>().CreateAsync(ownerCtx, "User Admin",
                ["users.read", "users.manage"], default));
            var members = sp.GetRequiredService<MembershipService>();
            Ok(await members.InviteAsync(ownerCtx, "h1admin@lab.test", [roleId], default));
            Assert.True((await members.AcceptAsync(
                mail.GetToken("invite", "h1admin@lab.test"), "h1admin", Pw)).IsSuccess);
        }

        var admin = _factory.CreateClient();
        var login = await admin.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = "h1admin@lab.test", password = Pw, organizationId = (Guid?)orgId });
        login.EnsureSuccessStatusCode();
        var body = await login.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        admin.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            body.GetProperty("tokens").GetProperty("accessToken").GetString()!);

        // Direct API call, no UI: users.manage alone is refused (H1).
        using var denied = await admin.PostAsJsonAsync($"/api/v1/orgs/{orgId}/governance/retention",
            new { recordKind = "case-records", businessRetention = (string?)null, legalHold = true });
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);

        // Grants are read from live membership state per request, so adding the
        // dedicated permission to the held role takes effect without re-login.
        using (var scope = root.CreateScope())
            Ok(await scope.ServiceProvider.GetRequiredService<RoleService>()
                .SetPermissionsAsync(ownerCtx, roleId,
                    ["users.read", "users.manage", "retention.manage"], default));

        // Permission edits bump the membership token version so stale claims
        // cannot keep old grants; the member signs in again. The stale bearer
        // must be removed first: membership middleware rejects it before the
        // anonymous login handler runs (same pitfall the web client documents).
        admin.DefaultRequestHeaders.Authorization = null;
        var relogin = await admin.PostAsJsonAsync("/api/v1/auth/login",
            new { userOrEmail = "h1admin@lab.test", password = Pw, organizationId = (Guid?)orgId });
        relogin.EnsureSuccessStatusCode();
        var reloginBody = await relogin.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        admin.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            reloginBody.GetProperty("tokens").GetProperty("accessToken").GetString()!);

        using var allowed = await admin.PostAsJsonAsync($"/api/v1/orgs/{orgId}/governance/retention",
            new { recordKind = "case-records", businessRetention = (string?)null, legalHold = true });
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);

        // Read stays on users.read for the same member.
        using var read = await admin.GetAsync($"/api/v1/orgs/{orgId}/governance/retention");
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);

        // A foreign tenant id is refused even for the authorized member.
        using var foreign = await admin.PostAsJsonAsync($"/api/v1/orgs/{Guid.NewGuid()}/governance/retention",
            new { recordKind = "case-records", businessRetention = (string?)null, legalHold = true });
        Assert.Equal(HttpStatusCode.Forbidden, foreign.StatusCode);
    }
}
