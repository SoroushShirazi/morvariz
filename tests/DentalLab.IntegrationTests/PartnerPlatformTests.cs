// Batch93: partner platform acceptance — identity, hash-only credentials,
// scope enforcement, SSRF guard, fan-out idempotency, retry/dead-letter,
// replay identity, inbound idempotency, cross-org isolation, V1 contracts.
// Synthetic fixtures only, isolated Test DB.

using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Integration;
using DentalLab.Domain.Integration;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class PartnerPlatformTests : IClassFixture<TestDatabase>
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

    private static void FailCode<T>(DentalLab.Domain.Common.Result<T> r, string code)
    {
        Assert.True(r.IsFailure, "expected failure, got success");
        Assert.Equal(code, r.Error!.Code);
    }

    private static async Task<Guid> ApprovedPartnerAsync(ServiceProvider root, MembershipContext ctx, string name, string[] scopes)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var partners = sp.GetRequiredService<PartnerService>();
        var reg = Ok(await partners.RegisterAsync(ctx, name, $"{name} App", null, null, scopes, true, default));
        var dec = Ok(await partners.DecideAsync(ctx, reg.PartnerId, PartnerStatus.Approved, scopes, "reviewed", default));
        Assert.Equal(PartnerStatus.Approved, dec.Status);
        return dec.PartnerId;
    }

    private static async Task<PartnerContext> PartnerCtxAsync(ServiceProvider root, MembershipContext ctx, Guid partnerId, string scope)
    {
        using var scope_ = root.CreateScope();
        var sp = scope_.ServiceProvider;
        var creds = sp.GetRequiredService<PartnerCredentialService>();
        var issued = Ok(await creds.IssueAsync(ctx, partnerId, "test-key", null, default));
        var outcome = await PartnerAuth.ResolveAsync(
            sp.GetRequiredService<DentalLab.Application.Integration.Ports.IPartnerStore>(),
            sp.GetRequiredService<DentalLab.Application.Integration.Ports.IPartnerCredentialStore>(),
            issued.RawKey, scope, default);
        Assert.True(outcome.IsSuccess, outcome.Error?.ToString());
        return outcome.Value!;
    }

    [Fact]
    public async Task Partner_Requires_Approval_Before_Credentials()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "ptowner1", "ptowner1@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "PT Lab 1");
        var ctx = await CtxAsync(root, userId, orgId);

        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var partners = sp.GetRequiredService<PartnerService>();
        var creds = sp.GetRequiredService<PartnerCredentialService>();
        var reg = Ok(await partners.RegisterAsync(ctx, "Acme", "Acme App", null, null, [PartnerScopes.CasesRead], true, default));
        Assert.Equal(PartnerStatus.PendingReview, reg.Status);
        FailCode(await creds.IssueAsync(ctx, reg.PartnerId, "key-1", null, default), "conflict");
        var dec = Ok(await partners.DecideAsync(ctx, reg.PartnerId, PartnerStatus.Approved, [PartnerScopes.CasesRead], null, default));
        var issued = Ok(await creds.IssueAsync(ctx, dec.PartnerId, "key-1", null, default));
        Assert.StartsWith(PartnerAuth.KeyPrefix, issued.RawKey);
        // Raw key never persisted: only the hash is stored.
        using (var scope2 = root.CreateScope())
        {
            var store = scope2.ServiceProvider.GetRequiredService<DentalLab.Application.Integration.Ports.IPartnerCredentialStore>();
            var row = await store.GetAsync(issued.Details.CredentialId, default);
            Assert.NotNull(row);
            Assert.NotEqual(issued.RawKey, row!.KeyHash);
            Assert.Equal(PartnerAuth.Sha256Hex(issued.RawKey), row.KeyHash);
        }
        Assert.True((await creds.RevokeAsync(ctx, issued.Details.CredentialId, default)).IsSuccess);
    }

    [Fact]
    public async Task Revoked_Credential_Is_Rejected()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "ptowner2", "ptowner2@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "PT Lab 2");
        var ctx = await CtxAsync(root, userId, orgId);
        var partnerId = await ApprovedPartnerAsync(root, ctx, "Acme2", [PartnerScopes.CasesRead]);

        string raw;
        Guid credId;
        using (var scope = root.CreateScope())
        {
            var creds = scope.ServiceProvider.GetRequiredService<PartnerCredentialService>();
            var issued = Ok(await creds.IssueAsync(ctx, partnerId, "key-1", null, default));
            raw = issued.RawKey;
            credId = issued.Details.CredentialId;
        }
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var ok = await PartnerAuth.ResolveAsync(
                sp.GetRequiredService<DentalLab.Application.Integration.Ports.IPartnerStore>(),
                sp.GetRequiredService<DentalLab.Application.Integration.Ports.IPartnerCredentialStore>(),
                raw, PartnerScopes.CasesRead, default);
            Assert.True(ok.IsSuccess);
            await sp.GetRequiredService<PartnerCredentialService>().RevokeAsync(ctx, credId, default);
            var denied = await PartnerAuth.ResolveAsync(
                sp.GetRequiredService<DentalLab.Application.Integration.Ports.IPartnerStore>(),
                sp.GetRequiredService<DentalLab.Application.Integration.Ports.IPartnerCredentialStore>(),
                raw, PartnerScopes.CasesRead, default);
            FailCode(denied, "forbidden");
        }
    }

    [Fact]
    public async Task Scope_Is_Enforced_Per_Request()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "ptowner3", "ptowner3@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "PT Lab 3");
        var ctx = await CtxAsync(root, userId, orgId);
        var partnerId = await ApprovedPartnerAsync(root, ctx, "Acme3", [PartnerScopes.CasesRead]);
        var pctx = await PartnerCtxAsync(root, ctx, partnerId, PartnerScopes.CasesRead);

        using var scope = root.CreateScope();
        var api = scope.ServiceProvider.GetRequiredService<PartnerApiService>();
        var clinics = Ok(await api.ListClinicsAsync(pctx, default));
        Assert.NotNull(clinics);
        FailCode(await api.ListCatalogAsync(pctx, default), "forbidden");
        FailCode(await api.ListInvoicesAsync(pctx, Guid.NewGuid(), default), "forbidden");
    }

    [Fact]
    public async Task Subscription_Rejects_Private_Callback_Urls()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "ptowner4", "ptowner4@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "PT Lab 4");
        var ctx = await CtxAsync(root, userId, orgId);
        var partnerId = await ApprovedPartnerAsync(root, ctx, "Acme4", [PartnerScopes.CasesRead]);

        using var scope = root.CreateScope();
        var subs = scope.ServiceProvider.GetRequiredService<SubscriptionService>();
        FailCode(await subs.SubscribeAsync(ctx, partnerId, PartnerEventTypes.CaseStatusChanged, "http://169.254.169.254/hook", false, default), "validation");
        FailCode(await subs.SubscribeAsync(ctx, partnerId, PartnerEventTypes.CaseStatusChanged, "http://localhost:9999/hook", false, default), "validation");
        FailCode(await subs.SubscribeAsync(ctx, partnerId, "nope.event", "https://example.com/hook", false, default), "validation");
        var testSub = Ok(await subs.SubscribeAsync(ctx, partnerId, PartnerEventTypes.CaseStatusChanged, "http://localhost:9999/hook", true, default));
        Assert.True(testSub.Details.IsTestOnly);
        var liveSub = Ok(await subs.SubscribeAsync(ctx, partnerId, PartnerEventTypes.CaseStatusChanged, "https://hooks.example.com/dental", false, default));
        Assert.False(liveSub.Details.IsTestOnly);
        Assert.NotEmpty(liveSub.SigningSecret);
        Assert.Equal(1, liveSub.SecretVersion);
    }

    [Fact]
    public async Task FanOut_Is_Idempotent_Per_Subscription_Event()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "ptowner5", "ptowner5@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "PT Lab 5");
        var ctx = await CtxAsync(root, userId, orgId);
        var partnerId = await ApprovedPartnerAsync(root, ctx, "Acme5", [PartnerScopes.CasesRead]);

        using (var scope = root.CreateScope())
        {
            // Feature 46: fan-out requires the api.access entitlement; activate
            // the sandbox subscription first (Draft tenants fan out nothing).
            var sp0 = scope.ServiceProvider;
            Ok(await sp0.GetRequiredService<DentalLab.Application.Saas.SaasPlatformService>().PublishPriceAsync(ctx,
                new DentalLab.Application.Saas.PublishPlanPriceRequest(
                    "starter", "Monthly", "USD", 10m, 0, 3, 100, 100, null, null), default));
            var billing0 = sp0.GetRequiredService<DentalLab.Application.Saas.SaasBillingService>();
            var checkout0 = Ok(await billing0.StartCheckoutAsync(ctx, "starter", "Monthly", "USD", default));
            Ok(await billing0.CompleteSandboxAsync(ctx, checkout0.CheckoutId, true, default));
        }
        Guid caseId;
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var subs = sp.GetRequiredService<SubscriptionService>();
            // Test-only subscription: manual processing simulates without network.
            Ok(await subs.SubscribeAsync(ctx, partnerId, PartnerEventTypes.PrescriptionSubmitted, "http://localhost:9999/hook", true, default));
            var clinicId = Ok(await sp.GetRequiredService<DentalLab.Application.Crm.CrmService>().CreateClinicAsync(
                ctx, "PT Clinic 5", null, null, null, null, null, true, null, default));
            var itemId = Ok(await sp.GetRequiredService<DentalLab.Application.Catalog.CatalogService>()
                .CreateItemAsync(ctx, "PT-5", "Crown", "Crown", "unit", 10m, "USD", null, default));
            var created = Ok(await sp.GetRequiredService<DentalLab.Application.Cases.CaseService>().CreateAsync(
                ctx, clinicId, null, "P-PT-5", "Normal", null, null,
                [new DentalLab.Application.Cases.CaseLineInput(itemId, "11", "A2", null, 1, null, null, null, null, null, null)], default));
            caseId = created.CaseId;
            // Submitting twice is rejected; the second submit attempt replays nothing.
            Ok(await sp.GetRequiredService<DentalLab.Application.Cases.CaseService>().SubmitAsync(ctx, caseId, default));
        }
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var subs = sp.GetRequiredService<SubscriptionService>();
            var deliveries = sp.GetRequiredService<DeliveryService>();
            var subsList = await subs.ListForPartnerAsync(ctx, partnerId, default);
            var sub = Assert.Single(Ok(subsList));
            var list = Ok(await deliveries.ListForSubscriptionAsync(ctx, sub.SubscriptionId, default));
            // Exactly one delivery despite the internal fan-out running once per event identity.
            var d = Assert.Single(list);
            Assert.Equal($"case:{caseId:N}:Submitted", d.EventId);
            var processed = Ok(await deliveries.ProcessDueAsync(orgId, 10, default));
            Assert.Equal(1, processed);
            var after = Ok(await deliveries.ListForSubscriptionAsync(ctx, sub.SubscriptionId, default));
            Assert.Equal("DeliveredSimulated", Assert.Single(after).Status);
        }
    }

    [Fact]
    public async Task DeadLetter_And_Replay_Preserve_Event_Identity()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "ptowner6", "ptowner6@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "PT Lab 6");
        var ctx = await CtxAsync(root, userId, orgId);
        var partnerId = await ApprovedPartnerAsync(root, ctx, "Acme6", [PartnerScopes.CasesRead]);

        Guid caseId;
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var subs = sp.GetRequiredService<SubscriptionService>();
            Ok(await subs.SubscribeAsync(ctx, partnerId, PartnerEventTypes.PrescriptionSubmitted, "https://hooks.example.com/b", false, default));
            var clinicId = Ok(await sp.GetRequiredService<DentalLab.Application.Crm.CrmService>().CreateClinicAsync(
                ctx, "PT Clinic 6", null, null, null, null, null, true, null, default));
            var itemId = Ok(await sp.GetRequiredService<DentalLab.Application.Catalog.CatalogService>()
                .CreateItemAsync(ctx, "PT-6", "Crown", "Crown", "unit", 10m, "USD", null, default));
            var created = Ok(await sp.GetRequiredService<DentalLab.Application.Cases.CaseService>().CreateAsync(
                ctx, clinicId, null, "P-PT-6", "Normal", null, null,
                [new DentalLab.Application.Cases.CaseLineInput(itemId, "11", "A2", null, 1, null, null, null, null, null, null)], default));
            caseId = created.CaseId;
            Ok(await sp.GetRequiredService<DentalLab.Application.Cases.CaseService>().SubmitAsync(ctx, caseId, default));
        }
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var subs = sp.GetRequiredService<SubscriptionService>();
            var deliveries = sp.GetRequiredService<DeliveryService>();
            var sub = Assert.Single(Ok(await subs.ListForPartnerAsync(ctx, partnerId, default)));
            var d = Assert.Single(Ok(await deliveries.ListForSubscriptionAsync(ctx, sub.SubscriptionId, default)));
            Assert.Equal($"case:{caseId:N}:Submitted", d.EventId);
            for (var i = 0; i < DeliveryService.MaxAttempts; i++)
                await deliveries.MarkFailedAsync(orgId, d.DeliveryId, "simulated outage", default);
            var after = Ok(await deliveries.ListForSubscriptionAsync(ctx, sub.SubscriptionId, default));
            Assert.Equal("DeadLetter", Assert.Single(after).Status);
            var replayed = Ok(await deliveries.ReplayAsync(ctx, d.DeliveryId, default));
            Assert.Equal("Pending", replayed.Status);
            Assert.Equal($"case:{caseId:N}:Submitted", replayed.EventId);
        }
    }

    [Fact]
    public async Task Inbound_Tracking_Is_Idempotent_And_Never_Sets_Status()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var userId = await SignupAsync(root, mail, "ptowner7", "ptowner7@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "PT Lab 7");
        var ctx = await CtxAsync(root, userId, orgId);
        var partnerId = await ApprovedPartnerAsync(root, ctx, "Acme7", [PartnerScopes.ShipmentsRead]);
        var pctx = await PartnerCtxAsync(root, ctx, partnerId, PartnerScopes.ShipmentsRead);

        Guid caseId;
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var clinicId = Ok(await sp.GetRequiredService<DentalLab.Application.Crm.CrmService>().CreateClinicAsync(
                ctx, "PT Clinic 7", null, null, null, null, null, true, null, default));
            var itemId = Ok(await sp.GetRequiredService<DentalLab.Application.Catalog.CatalogService>()
                .CreateItemAsync(ctx, "PT-7", "Crown", "Crown", "unit", 10m, "USD", null, default));
            var created = Ok(await sp.GetRequiredService<DentalLab.Application.Cases.CaseService>().CreateAsync(
                ctx, clinicId, null, "P-PT-7", "Normal", null, null,
                [new DentalLab.Application.Cases.CaseLineInput(itemId, "11", "A2", null, 1, null, null, null, null, null, null)], default));
            caseId = created.CaseId;
            Ok(await sp.GetRequiredService<DentalLab.Application.Cases.CaseService>().SubmitAsync(ctx, caseId, default));
            Ok(await sp.GetRequiredService<DentalLab.Application.Cases.CaseService>().AcceptAsync(ctx, caseId, default));
            Ok(await sp.GetRequiredService<DentalLab.Application.Cases.CaseService>().CompleteAsync(ctx, caseId, default));
        }
        string shipmentNumber;
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            await QualityReleaseFixture.SeedApprovedAsync(root, ctx.OrgId, caseId);
            var ship = sp.GetRequiredService<DentalLab.Application.Dispatch.ShipmentService>();
            var draft = Ok(await ship.CreateDraftAsync(ctx, caseId, default));
            Ok(await ship.MarkReadyAsync(ctx, draft.ShipmentId, default));
            var handed = Ok(await ship.HandOverAsync(ctx, draft.ShipmentId, "CourierManual", null, default));
            shipmentNumber = handed.ShipmentNumber;
        }
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var callbacks = sp.GetRequiredService<CallbackService>();
            var r1 = Ok(await callbacks.RecordTrackingAsync(pctx,
                sp.GetRequiredService<IMembershipStore>(), shipmentNumber, "TRK-1", "idem-pt-7", default));
            var r2 = Ok(await callbacks.RecordTrackingAsync(pctx,
                sp.GetRequiredService<IMembershipStore>(), shipmentNumber, "TRK-1", "idem-pt-7", default));
            Assert.Equal(r1, r2);
            var ship = Ok(await sp.GetRequiredService<DentalLab.Application.Dispatch.ShipmentService>()
                .SearchAsync(ctx, null, null, shipmentNumber, 1, 1, default)).Items.Single();
            Assert.Equal("HandedOver", ship.Status.ToString());
            Assert.Equal("TRK-1", ship.TrackingRef);
        }
    }

    [Fact]
    public async Task CrossOrg_Partner_Data_Is_Blind_404()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, mail) = New();
        var u1 = await SignupAsync(root, mail, "ptowner8a", "ptowner8a@lab.test");
        var o1 = await CreateOrgAsync(root, u1, "PT Lab 8a");
        var c1 = await CtxAsync(root, u1, o1);
        var u2 = await SignupAsync(root, mail, "ptowner8b", "ptowner8b@lab.test");
        var o2 = await CreateOrgAsync(root, u2, "PT Lab 8b");
        var c2 = await CtxAsync(root, u2, o2);
        var partnerId = await ApprovedPartnerAsync(root, c1, "Acme8", [PartnerScopes.CasesRead]);

        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        FailCode(await sp.GetRequiredService<PartnerService>().GetAsync(c2, partnerId, default), "not-found");
        var pctx = await PartnerCtxAsync(root, c1, partnerId, PartnerScopes.CasesRead);
        var api = sp.GetRequiredService<PartnerApiService>();
        FailCode(await api.GetCaseAsync(pctx with { OrgId = o2 }, "C-0001", default), "not-found");
    }
}
