// G12-S1+S2 acceptance: skill catalog + member skills (free-text levels, never
// scores) + credentials with expiry facts. Reads need users.read; writes need
// users.manage; foreign/unknown ids are blind 404s; structural changes audited.
// S2 (E-510-14): RequiredSkillId gates task assignment/start; revocation never
// auto-unassigns. Equipment authorizations remain a later slice (see G12 note).

using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Infrastructure.Persistence;
using DentalLab.Infrastructure.Processing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class SkillTests : IClassFixture<TestDatabase>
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

    private static T Ok<T>(DentalLab.Domain.Common.Result<T> r)
    {
        Assert.True(r.IsSuccess, r.Error?.ToString() ?? r.Error?.Code);
        return r.Value!;
    }

    private static void Ok(DentalLab.Domain.Common.Result r)
    {
        Assert.True(r.IsSuccess, r.Error?.ToString() ?? r.Error?.Code);
    }

    private static void FailCode<T>(DentalLab.Domain.Common.Result<T> r, string code)
    {
        Assert.True(r.IsFailure, "expected failure, got success");
        Assert.Equal(code, r.Error!.Code);
    }

    private static void FailCode(DentalLab.Domain.Common.Result r, string code)
    {
        Assert.True(r.IsFailure, "expected failure, got success");
        Assert.Equal(code, r.Error!.Code);
    }

    [Fact]
    public async Task Skills_Grants_Credentials_With_Expiry_Facts()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "skillowner", "skillowner@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Skill Lab");
        var ctx = await CtxAsync(root, userId, orgId);

        SkillService Svc(IServiceScope scope) =>
            scope.ServiceProvider.GetRequiredService<SkillService>();

        using (var scope = root.CreateScope())
        {
            // Catalog validation + uniqueness.
            FailCode(await Svc(scope).CreateSkillAsync(ctx, "  "), "validation");
            var milling = Ok(await Svc(scope).CreateSkillAsync(ctx, "Zirconia milling"));
            FailCode(await Svc(scope).CreateSkillAsync(ctx, "Zirconia milling"), "conflict");
            var stain = Ok(await Svc(scope).CreateSkillAsync(ctx, "Stain and glaze"));
            Assert.Equal(2, Ok(await Svc(scope).ListSkillsAsync(ctx)).Count);

            // Grant with a free-text level; duplicates rejected.
            var grant = Ok(await Svc(scope).GrantSkillAsync(ctx, ctx.MembershipId, milling.SkillId, "advanced"));
            Assert.Equal("advanced", grant.Level);
            FailCode(await Svc(scope).GrantSkillAsync(ctx, ctx.MembershipId, milling.SkillId, null), "conflict");
            FailCode(await Svc(scope).GrantSkillAsync(ctx, ctx.MembershipId, Guid.NewGuid(), null), "not-found");

            // Credentials with expiry facts (expired / expiring / valid / none).
            var today = DateOnly.FromDateTime(DateTime.UtcNow.Date);
            var expired = Ok(await Svc(scope).AddCredentialAsync(ctx, ctx.MembershipId, "Hygiene cert", today.AddDays(-1)));
            var expiring = Ok(await Svc(scope).AddCredentialAsync(ctx, ctx.MembershipId, "X-ray cert", today.AddDays(10)));
            var valid = Ok(await Svc(scope).AddCredentialAsync(ctx, ctx.MembershipId, "First aid", today.AddDays(300)));
            var timeless = Ok(await Svc(scope).AddCredentialAsync(ctx, ctx.MembershipId, "Mentor", null));
            Assert.Equal("expired", expired.Expiry);
            Assert.Equal("expiring", expiring.Expiry);
            Assert.Equal("valid", valid.Expiry);
            Assert.Equal("none", timeless.Expiry);
            FailCode(await Svc(scope).AddCredentialAsync(ctx, ctx.MembershipId, "  ", null), "validation");

            // Capabilities shape the roster matrix.
            var caps = Ok(await Svc(scope).CapabilitiesAsync(ctx, ctx.MembershipId));
            Assert.Single(caps.Skills);
            Assert.Equal(4, caps.Credentials.Count);

            // Revoke + remove round-trip.
            Ok(await Svc(scope).RevokeSkillAsync(ctx, ctx.MembershipId, milling.SkillId));
            FailCode(await Svc(scope).RevokeSkillAsync(ctx, ctx.MembershipId, milling.SkillId), "not-found");
            Ok(await Svc(scope).RemoveCredentialAsync(ctx, expired.CredentialId));
            Assert.Equal(3, Ok(await Svc(scope).CapabilitiesAsync(ctx, ctx.MembershipId)).Credentials.Count);
            FailCode(await Svc(scope).GrantSkillAsync(ctx, ctx.MembershipId, stain.SkillId,
                new string('x', 51)), "validation");
        }

        // Structural changes were audited (drain the relay first).
        using (var scope = root.CreateScope())
            await scope.ServiceProvider.GetRequiredService<OutboxRelay>()
                .DispatchDueBatchAsync(CancellationToken.None);
        using (var scope = root.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OperationsDbContext>();
            var actions = await db.AuditEvents.IgnoreQueryFilters()
                .Where(a => a.TenantId == orgId
                    && (a.ResourceKind == "skill" || a.ResourceKind == "membership"))
                .Select(a => a.Action).ToListAsync();
            Assert.Contains("skill.created", actions);
            Assert.Contains("skill.granted", actions);
            Assert.Contains("credential.recorded", actions);
        }
    }

    [Fact]
    public async Task Skills_Are_Gated_And_Tenant_Isolated()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "skillowner2", "skillowner2@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "Skill Lab 2");
        var ctx = await CtxAsync(root, userId, orgId);

        SkillService Svc(IServiceScope scope) =>
            scope.ServiceProvider.GetRequiredService<SkillService>();

        var reader = ctx with { IsOwner = false, Permissions = ["users.read"] };
        using (var scope = root.CreateScope())
        {
            // Reads pass on users.read; every write needs users.manage.
            Assert.Empty(Ok(await Svc(scope).ListSkillsAsync(reader)));
            Assert.Empty(Ok(await Svc(scope).CapabilitiesAsync(reader, ctx.MembershipId)).Skills);
            FailCode(await Svc(scope).CreateSkillAsync(reader, "Nope"), "forbidden");
            FailCode(await Svc(scope).GrantSkillAsync(reader, ctx.MembershipId, Guid.NewGuid(), null), "forbidden");
            FailCode(await Svc(scope).RevokeSkillAsync(reader, ctx.MembershipId, Guid.NewGuid()), "forbidden");
            FailCode(await Svc(scope).AddCredentialAsync(reader, ctx.MembershipId, "Nope", null), "forbidden");
            FailCode(await Svc(scope).RemoveCredentialAsync(reader, Guid.NewGuid()), "forbidden");
            FailCode(await Svc(scope).CapabilitiesAsync(reader, Guid.NewGuid()), "not-found");
        }

        var userB = await SignupAsync(root, mail, "skillowner2b", "skillowner2b@lab.test");
        var orgB = await CreateOrgAsync(root, userB, "Skill Lab 2B");
        var ctxB = await CtxAsync(root, userB, orgB);
        using (var scope = root.CreateScope())
        {
            Assert.Empty(Ok(await Svc(scope).ListSkillsAsync(ctxB)));
            FailCode(await Svc(scope).CapabilitiesAsync(ctxB, ctx.MembershipId), "not-found");
            FailCode(await Svc(scope).GrantSkillAsync(ctxB, ctx.MembershipId, Guid.NewGuid(), null), "not-found");
        }
    }
}
