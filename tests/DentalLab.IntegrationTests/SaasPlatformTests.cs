// Batch96: SaaS productization acceptance — tenant registry identity,
// idempotent provisioning, subscription revision history, entitlement
// evaluation + enforcement on the partner surface, live usage meters,
// suspension/reactivation on OrgStatus, scoped export/offboarding, isolation.
// Synthetic fixtures only, isolated Test DB.

using DentalLab.Application.Cases;
using DentalLab.Application.Catalog;
using DentalLab.Application.Crm;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Integration;
using DentalLab.Application.Saas;
using DentalLab.Domain.Integration;
using DentalLab.Domain.Saas;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class SaasPlatformTests : IClassFixture<TestDatabase>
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

    private static void FailCode<T>(DentalLab.Domain.Common.Result<T> r, string code)
    {
        Assert.True(r.IsFailure, "expected failure, got success");
        Assert.Equal(code, r.Error!.Code);
    }

    [Fact]
    public async Task Provisioning_Is_Idempotent_And_References_OrgId()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "saasowner1", "saasowner1@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "SaaS Lab 1");
        var ctx = await CtxAsync(root, userId, orgId);

        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var tenants = sp.GetRequiredService<SaasTenantService>();
        var first = Ok(await tenants.EnsureProvisionedAsync(ctx, "SaaS Lab 1", default));
        Assert.Equal(orgId, first.OrgId);
        Assert.Equal("SaaS Lab 1", first.DisplayName);
        var second = Ok(await tenants.EnsureProvisionedAsync(ctx, "SaaS Lab 1", default));
        Assert.Equal(first.OrgId, second.OrgId);
        Assert.Equal(first.ConfigRevision, second.ConfigRevision);
        var subs = sp.GetRequiredService<SaasSubscriptionService>();
        var history = Ok(await subs.ListAsync(ctx, default));
        Assert.Single(history);
        Assert.Equal(1, history[0].Revision);
        Assert.Equal("starter", history[0].PlanCode);
    }

    [Fact]
    public async Task Subscription_Change_Appends_Revision_History()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "saasowner2", "saasowner2@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "SaaS Lab 2");
        var ctx = await CtxAsync(root, userId, orgId);

        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        Ok(await sp.GetRequiredService<SaasTenantService>().EnsureProvisionedAsync(ctx, null, default));
        var subs = sp.GetRequiredService<SaasSubscriptionService>();
        var active = Ok(await subs.ChangeAsync(ctx, "growth", SaasSubscriptionStatus.Active, "upgrade", default));
        Assert.Equal(2, active.Revision);
        Assert.Equal("growth", active.PlanCode);
        var suspended = Ok(await subs.ChangeAsync(ctx, "growth", SaasSubscriptionStatus.Suspended, "contract", default));
        Assert.Equal(3, suspended.Revision);
        var history = Ok(await subs.ListAsync(ctx, default));
        Assert.Equal(3, history.Count);
        Assert.Equal([1, 2, 3], history.Select(h => h.Revision).ToArray());
        FailCode(await subs.ChangeAsync(ctx, "growth", SaasSubscriptionStatus.PastDue, null, default), "conflict");
    }

    [Fact]
    public async Task Entitlement_Override_Beats_Plan_And_Gates_Partner_Api()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "saasowner3", "saasowner3@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "SaaS Lab 3");
        var ctx = await CtxAsync(root, userId, orgId);

        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            Ok(await sp.GetRequiredService<SaasTenantService>().EnsureProvisionedAsync(ctx, null, default));
            // Feature 45: Draft is no longer a free legacy tier; activate the
            // provisioned starter subscription before evaluating features.
            Ok(await sp.GetRequiredService<SaasSubscriptionService>()
                .ChangeAsync(ctx, "starter", SaasSubscriptionStatus.Active, "test-activation", default));
            var ent = sp.GetRequiredService<SaasEntitlementService>();
            var eval = await ent.EvaluateAsync(orgId, SaasFeatureKeys.ApiAccess, default);
            Assert.True(eval.Allowed);
            Ok(await ent.SetOverrideAsync(ctx, SaasFeatureKeys.ApiAccess, false, "commercial hold", null, default));
            var denied = await ent.EvaluateAsync(orgId, SaasFeatureKeys.ApiAccess, default);
            Assert.False(denied.Allowed);
            Assert.Equal("override", denied.Source);
        }

        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var partners = sp.GetRequiredService<PartnerService>();
            var api = sp.GetRequiredService<PartnerApiService>();
            var reg = Ok(await partners.RegisterAsync(ctx, "SaaSCo", "SaaS App", null, null,
                [PartnerScopes.CasesRead], true, default));
            var dec = Ok(await partners.DecideAsync(ctx, reg.PartnerId, PartnerStatus.Approved,
                [PartnerScopes.CasesRead], "ok", default));
            var creds = sp.GetRequiredService<PartnerCredentialService>();
            var issued = Ok(await creds.IssueAsync(ctx, dec.PartnerId, "saas-key", null, default));
            var pctx = await PartnerAuth.ResolveAsync(
                sp.GetRequiredService<DentalLab.Application.Integration.Ports.IPartnerStore>(),
                sp.GetRequiredService<DentalLab.Application.Integration.Ports.IPartnerCredentialStore>(),
                issued.RawKey, PartnerScopes.CasesRead, default);
            Assert.True(pctx.IsSuccess);
            FailCode(await api.ListClinicsAsync(pctx.Value!, default), "forbidden");
        }
    }

    [Fact]
    public async Task Usage_Meters_Are_Live_And_Precisely_Defined()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "saasowner4", "saasowner4@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "SaaS Lab 4");
        var ctx = await CtxAsync(root, userId, orgId);

        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var usage = sp.GetRequiredService<SaasUsageService>();
        var probe = sp.GetRequiredService<IUsageProbe>();
        var meters = Ok(await usage.GetAsync(ctx, probe, default));
        var byKey = meters.ToDictionary(m => m.MeterKey);
        Assert.Equal(1, byKey["members.active"].Value);
        Assert.Equal("members", byKey["members.active"].Unit);
        Assert.Equal(0, byKey["branches.total"].Value);
        Assert.Equal("bytes", byKey["storage.used-bytes"].Unit);
        Assert.DoesNotContain(meters, m => string.IsNullOrWhiteSpace(m.Source) || string.IsNullOrWhiteSpace(m.CountingRule));
    }

    [Fact]
    public async Task Suspension_Blocks_Writes_But_Preserves_Reads_And_Data()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "saasowner5", "saasowner5@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "SaaS Lab 5");
        var ctx = await CtxAsync(root, userId, orgId);

        Guid clinicId;
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            Ok(await sp.GetRequiredService<SaasTenantService>().EnsureProvisionedAsync(ctx, null, default));
            clinicId = Ok(await sp.GetRequiredService<CrmService>().CreateClinicAsync(
                ctx, "SaaS Clinic 5", null, null, null, null, null, true, null, default));
        }
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var tenants = sp.GetRequiredService<SaasTenantService>();
            FailCode(await tenants.SuspendAsync(ctx, "", default), "validation");
            var suspended = Ok(await tenants.SuspendAsync(ctx, "contractual hold", default));
            Assert.Equal("Suspended", suspended.LifecycleState);
        }
        var ctx2 = await CtxAsync(root, userId, orgId);
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var crm = sp.GetRequiredService<CrmService>();
            var read = await crm.GetClinicAsync(ctx2, clinicId, default);
            Assert.True(read.IsSuccess);
            FailCode(await crm.CreateClinicAsync(ctx2, "Blocked Clinic", null, null, null, null, null, true, null, default), "forbidden");
            var tenants = sp.GetRequiredService<SaasTenantService>();
            var reactivated = Ok(await tenants.ReactivateAsync(ctx2, default));
            Assert.Equal("Active", reactivated.LifecycleState);
        }
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var ctx3 = await CtxAsync(root, userId, orgId);
            var created = Ok(await sp.GetRequiredService<CrmService>().CreateClinicAsync(
                ctx3, "After Reactivation", null, null, null, null, null, true, null, default));
            Assert.NotEqual(Guid.Empty, created);
        }
    }

    [Fact]
    public async Task Export_Is_Scoped_And_Never_Deletes()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "saasowner6", "saasowner6@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "SaaS Lab 6");
        var ctx = await CtxAsync(root, userId, orgId);

        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var exports = sp.GetRequiredService<SaasExportService>();
        FailCode(await exports.RequestAsync(ctx, "nope", "json", default), "validation");
        var manifest = Ok(await exports.RequestAsync(ctx, "cases", "json", default));
        Assert.Equal("Requested", manifest.Status);
        var ready = Ok(await exports.MarkReadyAsync(ctx, manifest.ExportId, "42 rows", "abc123", default));
        Assert.Equal("Ready", ready.Status);
        Assert.Equal("abc123", ready.IntegrityHash);
        var listed = Ok(await exports.ListAsync(ctx, default));
        Assert.Single(listed);
    }

    [Fact]
    public async Task CrossOrg_Saas_Data_Is_Blind_404()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var u1 = await SignupAsync(root, mail, "saasowner7a", "saasowner7a@lab.test");
        var o1 = await CreateOrgAsync(root, u1, "SaaS Lab 7a");
        var c1 = await CtxAsync(root, u1, o1);
        var u2 = await SignupAsync(root, mail, "saasowner7b", "saasowner7b@lab.test");
        var o2 = await CreateOrgAsync(root, u2, "SaaS Lab 7b");
        var c2 = await CtxAsync(root, u2, o2);

        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        Ok(await sp.GetRequiredService<SaasTenantService>().EnsureProvisionedAsync(c1, null, default));
        Ok(await sp.GetRequiredService<SaasTenantService>().EnsureProvisionedAsync(c2, null, default));
        var subStore = sp.GetRequiredService<DentalLab.Application.Saas.Ports.ISaasSubscriptionStore>();
        var o1Subs = await subStore.ListByOrgAsync(o1, default);
        Assert.DoesNotContain(o1Subs, s => s.OrgId == o2);
        var expStore = sp.GetRequiredService<DentalLab.Application.Saas.Ports.IExportManifestStore>();
        var o2Exports = await expStore.ListByOrgAsync(o2, default);
        Assert.Empty(o2Exports);
        // Entitlements follow the subscription lifecycle: provisioning records a
        // Draft subscription, and Draft means "not activated yet" (activation happens
        // through the billing checkout — see SaasBillingTests). The cross-tenant
        // blindness above is what this test protects; the gate is asserted here so a
        // Draft tenant can never silently read as entitled.
        var ent = sp.GetRequiredService<SaasEntitlementService>();
        var eval = await ent.EvaluateAsync(o2, SaasFeatureKeys.ApiAccess, default);
        Assert.False(eval.Allowed);
        Assert.Equal("subscription-inactive", eval.Code);
    }
}
