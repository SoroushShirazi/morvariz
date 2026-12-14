// Feature 45 acceptance: sandbox billing lifecycle, verified/idempotent
// webhooks, trial/grace/dunning, quota enforcement (incl. concurrency),
// platform-only plan changes with approval, revenue reporting, cancellation
// and cross-org isolation. Isolated Test DB; no real payment network.

using System.Text.Json;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Saas;
using DentalLab.Application.Saas.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Saas;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class SaasBillingTests : IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";

    private static (ServiceProvider Root, TestMailBox Mail) New(TestOptions? options = null)
    {
        var root = TestServices.Build(options ?? new TestOptions());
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

    private static async Task<(ServiceProvider Root, MembershipContext Ctx, Guid OrgId)> ProvisionedAsync(
        TestOptions? options = null, string suffix = "1")
    {
        var root = TestServices.Build(options ?? new TestOptions());
        var mail = root.GetRequiredService<TestMailBox>();
        var userId = await SignupAsync(root, mail, "saasb" + suffix, $"saasb{suffix}@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "SaaS Billing " + suffix);
        var ctx = await CtxAsync(root, userId, orgId);
        using var scope = root.CreateScope();
        var tenants = scope.ServiceProvider.GetRequiredService<SaasTenantService>();
        Assert.True((await tenants.EnsureProvisionedAsync(ctx, null, default)).IsSuccess);
        return (root, ctx, orgId);
    }

    private static T Ok<T>(Result<T> r)
    {
        Assert.True(r.IsSuccess, r.Error?.ToString() ?? r.Error?.Code);
        return r.Value!;
    }

    private static void Ok(Result r) => Assert.True(r.IsSuccess, r.Error?.ToString() ?? r.Error?.Code);

    private static void FailCode(Result r, string code)
    {
        Assert.True(r.IsFailure, "expected failure, got success");
        Assert.Equal(code, r.Error!.Code);
    }

    private static void FailCode<T>(Result<T> r, string code)
    {
        Assert.True(r.IsFailure, "expected failure, got success");
        Assert.Equal(code, r.Error!.Code);
    }

    private static async Task PublishAsync(
        ServiceProvider root, MembershipContext ctx, string plan,
        decimal amount = 120m, int trial = 0, int grace = 3,
        int? members = 10, int? branches = 5, string interval = "Monthly", string currency = "USD")
    {
        using var scope = root.CreateScope();
        var platform = scope.ServiceProvider.GetRequiredService<SaasPlatformService>();
        Ok(await platform.PublishPriceAsync(ctx, new PublishPlanPriceRequest(
            plan, interval, currency, amount, trial, grace, members, branches, null, null), default));
    }

    private static async Task<CheckoutDetails> ActivateAsync(
        ServiceProvider root, MembershipContext ctx, string plan = "starter",
        bool success = true, string interval = "Monthly", string currency = "USD")
    {
        using var scope = root.CreateScope();
        var billing = scope.ServiceProvider.GetRequiredService<SaasBillingService>();
        var checkout = Ok(await billing.StartCheckoutAsync(ctx, plan, interval, currency, default));
        Assert.True(checkout.Simulated);
        Ok(await billing.CompleteSandboxAsync(ctx, checkout.CheckoutId, success, default));
        return checkout;
    }

    [Fact]
    public async Task Checkout_Activates_Only_On_Verified_Webhook_And_Is_Idempotent()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, ctx, _) = await ProvisionedAsync(suffix: "1");
        await PublishAsync(root, ctx, "starter", amount: 120m, grace: 5);

        CheckoutDetails checkout;
        using (var scope = root.CreateScope())
        {
            var billing = scope.ServiceProvider.GetRequiredService<SaasBillingService>();
            checkout = Ok(await billing.StartCheckoutAsync(ctx, "starter", "Monthly", "USD", default));
            Assert.Equal(120m, checkout.Amount);
            var current = Ok(await scope.ServiceProvider.GetRequiredService<SaasSubscriptionService>()
                .CurrentAsync(ctx, default));
            Assert.Equal(SaasSubscriptionStatus.Draft, current.Status);

            // Invalid signature never activates anything.
            FailCode(await billing.ProcessWebhookAsync(
                "{\"id\":\"evt_bad\",\"type\":\"checkout.completed\",\"data\":{}}", "deadbeef", default),
                "validation");
            current = Ok(await scope.ServiceProvider.GetRequiredService<SaasSubscriptionService>()
                .CurrentAsync(ctx, default));
            Assert.Equal(SaasSubscriptionStatus.Draft, current.Status);
        }

        using (var scope = root.CreateScope())
        {
            var billing = scope.ServiceProvider.GetRequiredService<SaasBillingService>();
            Ok(await billing.CompleteSandboxAsync(ctx, checkout.CheckoutId, true, default));
            var overview = Ok(await billing.GetAsync(ctx, default));
            Assert.Equal(SaasSubscriptionStatus.Active, overview.Subscription!.Status);
            Assert.Equal(120m, overview.Subscription.PriceAmount);
            Assert.Equal("USD", overview.Subscription.Currency);
            Assert.Equal("Monthly", overview.Subscription.BillingInterval);
            Assert.NotNull(overview.Subscription.CurrentPeriodEndUtc);
            Assert.Single(overview.Payments.Where(p => p.Status == SaasPaymentStatus.Succeeded));

            // Replayed completion (same provider event id) changes nothing.
            Ok(await billing.CompleteSandboxAsync(ctx, checkout.CheckoutId, true, default));
            var after = Ok(await billing.GetAsync(ctx, default));
            Assert.Equal(overview.Subscription.SubscriptionId, after.Subscription!.SubscriptionId);
            Assert.Single(after.Payments);
            var history = Ok(await scope.ServiceProvider.GetRequiredService<SaasSubscriptionService>()
                .ListAsync(ctx, default));
            Assert.Equal(2, history.Count); // Draft + Active
        }
    }

    [Fact]
    public async Task Trial_Grace_And_Dunning_Are_Honest_And_Entitlements_Follow()
    {
        await TestDatabaseSetup.ResetAsync();
        var options = new TestOptions { BillingAutoSettle = false, BillingMaxDunning = 3 };
        var (root, ctx, _) = await ProvisionedAsync(options, "2");
        await PublishAsync(root, ctx, "starter", amount: 90m, trial: 14, grace: 2);

        await ActivateAsync(root, ctx);
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var ent = sp.GetRequiredService<SaasEntitlementService>();
            var eval = await ent.EvaluateAsync(ctx.OrgId, SaasFeatureKeys.ApiAccess, default);
            Assert.True(eval.Allowed);
            Assert.Equal("trial", eval.Source);

            // Force trial end: enters PastDue with grace, entitlement still allowed.
            var store = sp.GetRequiredService<ISaasSubscriptionStore>();
            var row = (await store.ListByOrgAsync(ctx.OrgId, default)).OrderByDescending(s => s.Revision).First();
            row.TrialEndsAtUtc = DateTimeOffset.UtcNow.AddMinutes(-1);
            await store.UpdateAsync(row);
            await sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync();

            var billing = sp.GetRequiredService<SaasBillingService>();
            Assert.Equal(1, await billing.ProcessDueAsync(20, default));
            var current = Ok(await sp.GetRequiredService<SaasSubscriptionService>().CurrentAsync(ctx, default));
            Assert.Equal(SaasSubscriptionStatus.PastDue, current.Status);
            Assert.NotNull(current.GraceEndsAtUtc);
            eval = await ent.EvaluateAsync(ctx.OrgId, SaasFeatureKeys.ApiAccess, default);
            Assert.True(eval.Allowed);
            Assert.Equal("grace", eval.Source);

            // Grace expiry → retry, then suspension at the configured attempt cap.
            row = (await store.ListByOrgAsync(ctx.OrgId, default)).OrderByDescending(s => s.Revision).First();
            row.GraceEndsAtUtc = DateTimeOffset.UtcNow.AddMinutes(-1);
            await store.UpdateAsync(row);
            await sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
            await billing.ProcessDueAsync(20, default);
            current = Ok(await sp.GetRequiredService<SaasSubscriptionService>().CurrentAsync(ctx, default));
            Assert.Equal(SaasSubscriptionStatus.PastDue, current.Status);
            Assert.Equal(2, current.DunningAttempts);

            row = (await store.ListByOrgAsync(ctx.OrgId, default)).OrderByDescending(s => s.Revision).First();
            row.GraceEndsAtUtc = DateTimeOffset.UtcNow.AddMinutes(-1);
            await store.UpdateAsync(row);
            await sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
            await billing.ProcessDueAsync(20, default);
            current = Ok(await sp.GetRequiredService<SaasSubscriptionService>().CurrentAsync(ctx, default));
            Assert.Equal(SaasSubscriptionStatus.Suspended, current.Status);
            eval = await ent.EvaluateAsync(ctx.OrgId, SaasFeatureKeys.ApiAccess, default);
            Assert.False(eval.Allowed);
            Assert.Equal("subscription-inactive", eval.Code);
        }
    }

    [Fact]
    public async Task Quotas_Block_Branches_And_Seats_And_Concurrent_Branches_Cannot_Exceed()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, ctx, _) = await ProvisionedAsync(suffix: "3");
        await PublishAsync(root, ctx, "starter", amount: 10m, members: 2, branches: 1);
        await ActivateAsync(root, ctx);

        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var orgs = sp.GetRequiredService<OrganizationService>();
            Ok(await orgs.CreateBranchAsync(ctx, "First", default));
            FailCode(await orgs.CreateBranchAsync(ctx, "Second", default), "conflict");
            var members = sp.GetRequiredService<MembershipService>();
            Ok(await members.InviteAsync(ctx, "seat1@lab.test", [], null, default));
            FailCode(await members.InviteAsync(ctx, "seat2@lab.test", [], null, default), "conflict");
        }

        // Concurrency: another tenant with a hard branch limit of 1; simultaneous
        // creates must yield exactly one success.
        var (root2, ctx2, _) = await ProvisionedAsync(suffix: "3b");
        await PublishAsync(root2, ctx2, "starter", amount: 10m, members: 10, branches: 1);
        await ActivateAsync(root2, ctx2);
        var tasks = Enumerable.Range(0, 6).Select(async i =>
        {
            using var scope = root2.CreateScope();
            var orgs = scope.ServiceProvider.GetRequiredService<OrganizationService>();
            return await orgs.CreateBranchAsync(ctx2, $"Concurrent {i}", default);
        }).ToList();
        var results = await Task.WhenAll(tasks);
        Assert.Equal(1, results.Count(r => r.IsSuccess));
        Assert.Equal(5, results.Count(r => r.IsFailure));
    }

    [Fact]
    public async Task Plan_Changes_Require_Platform_Approval_And_Apply_Explicitly()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, ctx, _) = await ProvisionedAsync(suffix: "4");
        await PublishAsync(root, ctx, "starter", amount: 100m);
        await PublishAsync(root, ctx, "growth", amount: 200m);
        await ActivateAsync(root, ctx, "starter");

        using (var scope = root.CreateScope())
        {
            var changes = scope.ServiceProvider.GetRequiredService<SaasPlanChangeService>();
            var request = Ok(await changes.RequestAsync(ctx, "growth",
                SaasPlanChangeEffective.Immediate, "Need branch analytics", default));
            Assert.Equal(SaasPlanChangeStatus.Pending, request.Status);

            var approved = Ok(await changes.DecideAsync(ctx, request.RequestId, true, "approved", default));
            Assert.Equal(SaasPlanChangeStatus.Approved, approved.Status);
            Assert.NotNull(approved.AppliedRevision);

            var current = Ok(await scope.ServiceProvider.GetRequiredService<SaasSubscriptionService>()
                .CurrentAsync(ctx, default));
            Assert.Equal("growth", current.PlanCode);
            Assert.Equal(200m, current.PriceAmount);
            var billing = Ok(await scope.ServiceProvider.GetRequiredService<SaasBillingService>().GetAsync(ctx, default));
            Assert.Contains(billing.Payments, p => p.Kind == SaasPaymentKind.Proration);
        }

        // A non-operator cannot use the platform plane or change plans directly.
        await PublishAsync(root, ctx, "growth", amount: 200m);
        var strict = new TestOptions { PlatformAdminDomain = null };
        var (root2, ctx2, _) = await ProvisionedAsync(strict, "4b");
        await ActivateAsync(root2, ctx2, "starter");
        using (var scope = root2.CreateScope())
        {
            var subs = scope.ServiceProvider.GetRequiredService<SaasSubscriptionService>();
            FailCode(await subs.ChangeAsync(ctx2, "growth", SaasSubscriptionStatus.Active, "self", default), "forbidden");
            var changes = scope.ServiceProvider.GetRequiredService<SaasPlanChangeService>();
            var pending = Ok(await changes.RequestAsync(ctx2, "growth",
                SaasPlanChangeEffective.PeriodEnd, "request only", default));
            FailCode(await changes.DecideAsync(ctx2, pending.RequestId, true, null, default), "forbidden");
            var platform = scope.ServiceProvider.GetRequiredService<SaasPlatformService>();
            FailCode(await platform.OverviewAsync(ctx2, 10, default), "forbidden");
        }
    }

    [Fact]
    public async Task Revenue_Is_Per_Currency_And_Never_Called_Recognized()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, ctx, _) = await ProvisionedAsync(suffix: "5");
        await PublishAsync(root, ctx, "starter", amount: 120m, currency: "USD");
        await ActivateAsync(root, ctx);
        using var scope = root.CreateScope();
        var revenue = Ok(await scope.ServiceProvider.GetRequiredService<SaasRevenueService>()
            .OrgAsync(ctx, default));
        Assert.Contains(revenue.ContractedMonthly, c => c.Currency == "USD" && c.Amount == 120m);
        Assert.Contains(revenue.Collected, c => c.Currency == "USD" && c.Amount == 120m);
        Assert.Contains("not recognized revenue", revenue.Note, StringComparison.OrdinalIgnoreCase);
        var platform = Ok(await scope.ServiceProvider.GetRequiredService<SaasRevenueService>()
            .PlatformAsync(ctx, default));
        Assert.Contains(platform.ContractedMonthly, c => c.Currency == "USD" && c.Amount >= 120m);
    }

    [Fact]
    public async Task Cancellation_At_Period_End_Keeps_Access_Until_The_Period_Ends()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, ctx, _) = await ProvisionedAsync(suffix: "6");
        await PublishAsync(root, ctx, "starter", amount: 100m);
        await ActivateAsync(root, ctx);

        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var subs = sp.GetRequiredService<SaasSubscriptionService>();
            var pending = Ok(await subs.CancelAsync(ctx, false, "budget", default));
            Assert.Equal(SaasSubscriptionStatus.CancellationPending, pending.Status);
            var ent = sp.GetRequiredService<SaasEntitlementService>();
            var eval = await ent.EvaluateAsync(ctx.OrgId, SaasFeatureKeys.ApiAccess, default);
            Assert.True(eval.Allowed);
            Assert.Equal("cancellation-pending", eval.Source);

            var resumed = Ok(await subs.ResumeAsync(ctx, default));
            Assert.Equal(SaasSubscriptionStatus.Active, resumed.Status);
            Assert.False(resumed.CancelAtPeriodEnd);

            Ok(await subs.CancelAsync(ctx, false, "budget again", default));
            var store = sp.GetRequiredService<ISaasSubscriptionStore>();
            var row = (await store.ListByOrgAsync(ctx.OrgId, default)).OrderByDescending(s => s.Revision).First();
            row.CurrentPeriodEndUtc = DateTimeOffset.UtcNow.AddMinutes(-1);
            await store.UpdateAsync(row);
            await sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
            await sp.GetRequiredService<SaasBillingService>().ProcessDueAsync(20, default);
            var cancelled = Ok(await subs.CurrentAsync(ctx, default));
            Assert.Equal(SaasSubscriptionStatus.Cancelled, cancelled.Status);
            eval = await ent.EvaluateAsync(ctx.OrgId, SaasFeatureKeys.ApiAccess, default);
            Assert.False(eval.Allowed);
        }
    }

    [Fact]
    public async Task CrossOrg_Commercial_Data_Is_Not_Visible()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, ctxA, orgA) = await ProvisionedAsync(suffix: "7a");
        await PublishAsync(root, ctxA, "starter", amount: 50m);
        await ActivateAsync(root, ctxA);
        var (_, ctxB, orgB) = await ProvisionedAsync(suffix: "7b");

        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var billingB = Ok(await sp.GetRequiredService<SaasBillingService>().GetAsync(ctxB, default));
        Assert.Equal(SaasSubscriptionStatus.Draft, billingB.Subscription?.Status);
        Assert.Empty(billingB.Payments);
        var revenueB = Ok(await sp.GetRequiredService<SaasRevenueService>().OrgAsync(ctxB, default));
        Assert.Empty(revenueB.Collected);
        var payments = sp.GetRequiredService<ISaasPaymentStore>();
        Assert.Empty(await payments.ListByOrgAsync(orgB, 50));
        Assert.NotEmpty(await payments.ListByOrgAsync(orgA, 50));
        var subsStore = sp.GetRequiredService<ISaasSubscriptionStore>();
        Assert.DoesNotContain(await subsStore.ListByOrgAsync(orgB, default), s => s.OrgId == orgA);
    }

    [Fact]
    public async Task Platform_Operator_Can_Act_On_Foreign_Tenant_Without_Membership()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, ctxOwner, orgA) = await ProvisionedAsync(suffix: "8a");
        await PublishAsync(root, ctxOwner, "starter", amount: 50m);
        await ActivateAsync(root, ctxOwner);
        // A second organization whose owner is also a configured operator
        // (lab.test domain) but holds no membership in orgA.
        var (_, ctxOperator, _) = await ProvisionedAsync(suffix: "8b");

        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var platform = sp.GetRequiredService<SaasPlatformService>();
        var detail = Ok(await platform.DetailAsync(ctxOperator, orgA, default));
        Assert.Equal(orgA, detail.OrgId);

        var suspended = Ok(await platform.SuspendTenantAsync(ctxOperator, orgA, "platform hold", default));
        Assert.Equal("Suspended", suspended.LifecycleState);
        // Tenant suspension blocks writes at the organization level while the
        // subscription revision itself is untouched.
        var subs = sp.GetRequiredService<SaasSubscriptionService>();
        FailCode(await subs.ChangeForOrgAsync(ctxOperator, orgA, "starter",
            SaasSubscriptionStatus.Active, "while suspended", default), "forbidden");

        var reactivated = Ok(await platform.ReactivateTenantAsync(ctxOperator, orgA, default));
        Assert.Equal("Active", reactivated.LifecycleState);

        var overridden = Ok(await platform.SetOverrideAsync(ctxOperator, orgA,
            SaasFeatureKeys.AnalyticsAdvanced, true, "platform grant", null, default));
        Assert.True(overridden.Allowed);
        var ent = sp.GetRequiredService<SaasEntitlementService>();
        var allowed = await ent.EvaluateAsync(orgA, SaasFeatureKeys.AnalyticsAdvanced, default);
        Assert.True(allowed.Allowed);
        Assert.Equal("override", allowed.Source);
        Ok(await platform.ClearOverrideAsync(ctxOperator, orgA, SaasFeatureKeys.AnalyticsAdvanced, default));

        var changed = Ok(await sp.GetRequiredService<SaasSubscriptionService>()
            .ChangeForOrgAsync(ctxOperator, orgA, "starter", SaasSubscriptionStatus.Suspended, "platform change", default));
        Assert.Equal(SaasSubscriptionStatus.Suspended, changed.Status);
    }

    [Fact]
    public async Task NonOperator_Cannot_Use_Commercial_Overrides_Or_Platform_Tenant_Actions()
    {
        await TestDatabaseSetup.ResetAsync();
        var strict = new TestOptions { PlatformAdminDomain = null };
        var (root, ctx, orgId) = await ProvisionedAsync(strict, "9");
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var ent = sp.GetRequiredService<SaasEntitlementService>();
        FailCode(await ent.SetOverrideAsync(ctx, SaasFeatureKeys.ApiAccess, false, "self deal", null, default), "forbidden");
        FailCode(await ent.ClearOverrideAsync(ctx, SaasFeatureKeys.ApiAccess, default), "forbidden");
        var tenants = sp.GetRequiredService<SaasTenantService>();
        FailCode(await tenants.SuspendAsync(ctx, "self suspend", default), "forbidden");
        FailCode(await tenants.ReactivateAsync(ctx, default), "forbidden");
        var platform = sp.GetRequiredService<SaasPlatformService>();
        FailCode(await platform.DetailAsync(ctx, orgId, default), "forbidden");
        FailCode(await platform.SuspendTenantAsync(ctx, orgId, "x", default), "forbidden");
        FailCode(await platform.SetOverrideAsync(ctx, orgId, SaasFeatureKeys.ApiAccess, true, "x", null, default), "forbidden");
        FailCode(await platform.PublishPriceAsync(ctx, new PublishPlanPriceRequest(
            "starter", "Monthly", "USD", 10m, 0, 1, 1, 1, null, null), default), "forbidden");
        _ = orgId;
    }

    [Fact]
    public async Task Reactivation_Is_Blocked_At_Seat_Limit_And_Expired_Invites_Free_Seats()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, ctx, _) = await ProvisionedAsync(suffix: "10");
        await PublishAsync(root, ctx, "starter", amount: 10m, members: 2, branches: 10);
        await ActivateAsync(root, ctx);
        var mail = root.GetRequiredService<TestMailBox>();

        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var members = sp.GetRequiredService<MembershipService>();
            Ok(await members.InviteAsync(ctx, "seat1@lab.test", [], null, default));
            var accepted = await members.AcceptAsync(
                mail.GetToken("invite", "seat1@lab.test"), "seatuser1", Pw, default);
            Assert.True(accepted.IsSuccess, accepted.Error?.ToString());

            var memberships = sp.GetRequiredService<IMembershipStore>();
            var seat1 = await memberships.FindActiveAsync(
                (await sp.GetRequiredService<IUserAccounts>().FindByEmailAsync("seat1@lab.test", default))!.UserId,
                ctx.OrgId, default);
            Assert.NotNull(seat1);
            Ok(await members.SuspendAsync(ctx, seat1!.MembershipId, "seat test", default));
            Ok(await members.InviteAsync(ctx, "seat2@lab.test", [], null, default));
            FailCode(await members.InviteAsync(ctx, "seat3@lab.test", [], null, default), "conflict");
            // Reactivation at the limit must fail.
            FailCode(await members.ReactivateAsync(ctx, seat1.MembershipId, default), "conflict");
        }

        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var invitations = sp.GetRequiredService<IInvitationStore>();
            var uow = sp.GetRequiredService<IUnitOfWork>();
            // Expire the pending invitation: the seat must be freed.
            var pending = await invitations.ListPendingByOrgAsync(ctx.OrgId, default);
            var invite = Assert.Single(pending.Where(i => i.ExpiresAtUtc > DateTimeOffset.UtcNow));
            invite.ExpiresAtUtc = DateTimeOffset.UtcNow.AddMinutes(-1);
            await invitations.UpdateAsync(invite, default);
            await uow.SaveChangesAsync(default);
            var members = sp.GetRequiredService<MembershipService>();
            Ok(await members.InviteAsync(ctx, "seat3@lab.test", [], null, default));
        }
    }

    [Fact]
    public async Task Failed_Checkout_Can_Still_Complete_On_Retry_And_Duplicate_Checkouts_Activate_Once()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, ctx, _) = await ProvisionedAsync(suffix: "11");
        await PublishAsync(root, ctx, "starter", amount: 80m);
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var billing = sp.GetRequiredService<SaasBillingService>();
            var first = Ok(await billing.StartCheckoutAsync(ctx, "starter", "Monthly", "USD", default));
            Ok(await billing.CompleteSandboxAsync(ctx, first.CheckoutId, false, default));
            var afterFail = Ok(await billing.GetAsync(ctx, default));
            // No usable subscription existed, so the failure only fails the
            // intent; the tenant stays Draft and may retry the same checkout.
            Assert.Equal(SaasSubscriptionStatus.Draft, afterFail.Subscription!.Status);
            Assert.Empty(afterFail.Payments.Where(p => p.Status == SaasPaymentStatus.Succeeded));

            var second = Ok(await billing.StartCheckoutAsync(ctx, "starter", "Monthly", "USD", default));
            Ok(await billing.CompleteSandboxAsync(ctx, second.CheckoutId, true, default));
            var afterSuccess = Ok(await billing.GetAsync(ctx, default));
            Assert.Equal(SaasSubscriptionStatus.Active, afterSuccess.Subscription!.Status);
            Assert.Equal(1, afterSuccess.Payments.Count(p => p.Status == SaasPaymentStatus.Succeeded));
            // The failed intent stayed Failed; the retry created the activation.
        }

        // Duplicate pending checkouts: only the first completion may activate.
        await TestDatabaseSetup.ResetAsync();
        var (root2, ctx2, _) = await ProvisionedAsync(suffix: "11b");
        await PublishAsync(root2, ctx2, "starter", amount: 80m);
        using (var scope = root2.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var billing = sp.GetRequiredService<SaasBillingService>();
            var a = Ok(await billing.StartCheckoutAsync(ctx2, "starter", "Monthly", "USD", default));
            var b = Ok(await billing.StartCheckoutAsync(ctx2, "starter", "Monthly", "USD", default));
            Ok(await billing.CompleteSandboxAsync(ctx2, a.CheckoutId, true, default));
            Ok(await billing.CompleteSandboxAsync(ctx2, b.CheckoutId, true, default));
            var overview = Ok(await billing.GetAsync(ctx2, default));
            Assert.Equal(SaasSubscriptionStatus.Active, overview.Subscription!.Status);
            Assert.Single(overview.Payments.Where(p => p.Status == SaasPaymentStatus.Succeeded));
            var subs = Ok(await sp.GetRequiredService<SaasSubscriptionService>().ListAsync(ctx2, default));
            Assert.Equal(2, subs.Count); // Draft + single Active activation, no double activation
        }
    }

    [Fact]
    public async Task Direct_Plan_Change_Snapshots_New_Price_Terms()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, ctx, _) = await ProvisionedAsync(suffix: "12");
        await PublishAsync(root, ctx, "starter", amount: 100m, members: 3, branches: 1);
        await PublishAsync(root, ctx, "growth", amount: 250m, members: 30, branches: 9);
        await ActivateAsync(root, ctx, "starter");
        using var scope = root.CreateScope();
        var subs = scope.ServiceProvider.GetRequiredService<SaasSubscriptionService>();
        var changed = Ok(await subs.ChangeAsync(ctx, "growth", SaasSubscriptionStatus.Active, "operator move", default));
        Assert.Equal("growth", changed.PlanCode);
        Assert.Equal(250m, changed.PriceAmount);
        Assert.Equal(30, changed.MemberLimit);
        Assert.Equal(9, changed.BranchLimit);
    }

    [Fact]
    public async Task Branch_Creation_Requires_Entitlement_When_No_Limit_Is_Configured()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, ctx, _) = await ProvisionedAsync(suffix: "14");
        // Starter without a branch limit: the enterprise.branches feature gate applies.
        await PublishAsync(root, ctx, "starter", amount: 10m, members: 10, branches: null);
        await ActivateAsync(root, ctx, "starter");
        using (var scope = root.CreateScope())
        {
            var orgs = scope.ServiceProvider.GetRequiredService<OrganizationService>();
            FailCode(await orgs.CreateBranchAsync(ctx, "Nope", default), "forbidden");
        }

        // Same plan with an explicit limit of 1: the limit governs instead.
        await PublishAsync(root, ctx, "starter", amount: 10m, members: 10, branches: 1);
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var orgs = sp.GetRequiredService<OrganizationService>();
            // The new price row applies to new purchases; the current snapshot
            // still carries a null limit, so this stays forbidden until the next
            // purchase or approved change re-snapshots the terms.
            FailCode(await orgs.CreateBranchAsync(ctx, "StillNope", default), "forbidden");
        }
    }

    [Fact]
    public async Task PeriodEnd_PlanChange_Does_Not_Apply_To_Suspended_Tenant()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, ctx, _) = await ProvisionedAsync(suffix: "13");
        await PublishAsync(root, ctx, "starter", amount: 100m);
        await PublishAsync(root, ctx, "growth", amount: 200m);
        await ActivateAsync(root, ctx, "starter");
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var changes = sp.GetRequiredService<SaasPlanChangeService>();
            var request = Ok(await changes.RequestAsync(ctx, "growth",
                SaasPlanChangeEffective.PeriodEnd, "later upgrade", default));
            Ok(await changes.DecideAsync(ctx, request.RequestId, true, "ok", default));
            // Suspend before the period ends: the monitor must skip the change.
            var subs = sp.GetRequiredService<SaasSubscriptionService>();
            Ok(await subs.ChangeAsync(ctx, "starter", SaasSubscriptionStatus.Suspended, "hold", default));
            var applied = await changes.ApplyDueAsync(10, default);
            Assert.Equal(0, applied);
            var current = Ok(await subs.CurrentAsync(ctx, default));
            Assert.Equal(SaasSubscriptionStatus.Suspended, current.Status);
            Assert.Equal("starter", current.PlanCode);
        }
    }

    [Fact]
    public async Task Webhook_With_Expired_Created_Timestamp_Is_Rejected()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, ctx, _) = await ProvisionedAsync(suffix: "20");
        await PublishAsync(root, ctx, "starter", amount: 80m);
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var billing = sp.GetRequiredService<SaasBillingService>();
        var transport = sp.GetRequiredService<ISandboxBillingTransport>();
        var data = JsonSerializer.Serialize(new
        {
            checkoutId = Guid.NewGuid(),
            providerPaymentId = "sbxpay_expired_20",
            amount = 80m,
            currency = "USD",
            paid = true
        });
        var raw = JsonSerializer.Serialize(new
        {
            id = "evt_expired_created_20",
            type = BillingEventTypes.CheckoutCompleted,
            created = DateTimeOffset.UtcNow.AddMinutes(-30).ToUnixTimeSeconds(),
            data = JsonDocument.Parse(data).RootElement
        });
        FailCode(await billing.ProcessWebhookAsync(raw, transport.Sign(raw), default), "validation");
        Assert.Null(await sp.GetRequiredService<ISaasBillingEventStore>()
            .GetAsync("sandbox", "evt_expired_created_20", default));
    }

    [Fact]
    public async Task Webhook_With_Tampered_Payload_Is_Rejected()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, ctx, _) = await ProvisionedAsync(suffix: "21");
        await PublishAsync(root, ctx, "starter", amount: 80m);
        CheckoutDetails checkout;
        using (var scope = root.CreateScope())
        {
            checkout = Ok(await scope.ServiceProvider.GetRequiredService<SaasBillingService>()
                .StartCheckoutAsync(ctx, "starter", "Monthly", "USD", default));
        }
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var billing = sp.GetRequiredService<SaasBillingService>();
            var transport = sp.GetRequiredService<ISandboxBillingTransport>();
            var data = JsonSerializer.Serialize(new
            {
                checkoutId = checkout.CheckoutId,
                providerPaymentId = "sbxpay_tamper_21",
                amount = 80m,
                currency = "USD",
                paid = true
            });
            var raw = transport.BuildEvent(BillingEventTypes.CheckoutCompleted, data, "evt_tampered_21");
            var tampered = raw.Replace("\"paid\":true", "\"paid\":false");
            Assert.NotEqual(raw, tampered);
            FailCode(await billing.ProcessWebhookAsync(tampered, transport.Sign(raw), default), "validation");
            Assert.Null(await sp.GetRequiredService<ISaasBillingEventStore>()
                .GetAsync("sandbox", "evt_tampered_21", default));
            var current = Ok(await sp.GetRequiredService<SaasSubscriptionService>()
                .CurrentAsync(ctx, default));
            Assert.Equal(SaasSubscriptionStatus.Draft, current.Status);
            var intent = await sp.GetRequiredService<ISaasBillingIntentStore>()
                .GetAsync(checkout.CheckoutId, default);
            Assert.NotNull(intent);
            Assert.Equal(SaasBillingIntentStatus.Pending, intent!.Status);
        }
    }

    [Fact]
    public async Task Webhook_Handler_Failure_Stays_Visible_And_Retry_Flips_To_Processed()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, ctx, _) = await ProvisionedAsync(suffix: "22");
        var checkoutId = Guid.NewGuid();
        const string eventId = "evt_retry_22";
        string raw;
        string sig;
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var transport = sp.GetRequiredService<ISandboxBillingTransport>();
            var data = JsonSerializer.Serialize(new
            {
                checkoutId,
                providerPaymentId = "sbxpay_retry_22",
                amount = 80m,
                currency = "USD",
                paid = true
            });
            raw = transport.BuildEvent(BillingEventTypes.CheckoutCompleted, data, eventId);
            sig = transport.Sign(raw);
            // Unknown checkout: the handler throws, the transaction rolls back,
            // and a Failed row stays visible for reconciliation.
            FailCode(await sp.GetRequiredService<SaasBillingService>()
                .ProcessWebhookAsync(raw, sig, default), "dependency-unavailable");
            var failed = await sp.GetRequiredService<ISaasBillingEventStore>()
                .GetAsync("sandbox", eventId, default);
            Assert.NotNull(failed);
            Assert.Equal(SaasBillingEventStatus.Failed, failed!.Status);
            Assert.False(string.IsNullOrWhiteSpace(failed.Error));
        }
        // The checkout the event refers to is created after the failure, so
        // provider redelivery of the SAME event now processes exactly once.
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            await sp.GetRequiredService<ISaasBillingIntentStore>().AddAsync(new SaasBillingIntent
            {
                CheckoutId = checkoutId,
                OrgId = ctx.OrgId,
                MembershipId = ctx.MembershipId,
                PlanCode = "starter",
                Interval = SaasBillingIntervals.Monthly,
                Currency = "USD",
                Amount = 80m,
                Status = SaasBillingIntentStatus.Pending,
                Provider = "sandbox",
                TrialDays = 0,
                GraceDays = 3,
                CreatedAtUtc = DateTimeOffset.UtcNow
            }, default);
            await sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync(default);
        }
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            Ok(await sp.GetRequiredService<SaasBillingService>()
                .ProcessWebhookAsync(raw, sig, default));
            var row = await sp.GetRequiredService<ISaasBillingEventStore>()
                .GetAsync("sandbox", eventId, default);
            Assert.NotNull(row);
            Assert.Equal(SaasBillingEventStatus.Processed, row!.Status);
            var overview = Ok(await sp.GetRequiredService<SaasBillingService>().GetAsync(ctx, default));
            Assert.Equal(SaasSubscriptionStatus.Active, overview.Subscription!.Status);
            Assert.Equal(80m, overview.Subscription.PriceAmount);
            Assert.Single(overview.Payments, p => p.Status == SaasPaymentStatus.Succeeded);
        }
    }

    [Fact]
    public async Task PublishPrice_With_Backdated_EffectiveDate_Is_Rejected()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, ctx, _) = await ProvisionedAsync(suffix: "23");
        await PublishAsync(root, ctx, "starter", amount: 100m);
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        FailCode(await sp.GetRequiredService<SaasPlatformService>().PublishPriceAsync(ctx,
            new PublishPlanPriceRequest("starter", "Monthly", "USD", 90m, 0, 3, 10, 5, null,
                DateTimeOffset.UtcNow.AddDays(-1)), default), "validation");
        var prices = sp.GetRequiredService<IPlanPriceStore>();
        var rows = (await prices.ListByPlanAsync("starter", default))
            .Where(p => p.Interval == "Monthly" && p.Currency == "USD").ToList();
        var single = Assert.Single(rows);
        Assert.Null(single.EffectiveToUtc);
        var effective = await prices.FindEffectiveAsync(
            "starter", "Monthly", "USD", DateTimeOffset.UtcNow, default);
        Assert.NotNull(effective);
        Assert.Equal(100m, effective!.Amount);
    }

    [Fact]
    public async Task Concurrent_Publish_Keeps_A_Single_Effective_Window()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, ctx, _) = await ProvisionedAsync(suffix: "24");
        await PublishAsync(root, ctx, "starter", amount: 100m);
        var tasks = Enumerable.Range(0, 6).Select(async i =>
        {
            using var scope = root.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<SaasPlatformService>()
                .PublishPriceAsync(ctx, new PublishPlanPriceRequest(
                    "starter", "Monthly", "USD", 100m + i + 1, 0, 3, 10, 5, null, null), default);
        }).ToList();
        var results = await Task.WhenAll(tasks);
        Assert.All(results, r => Assert.True(r.IsSuccess, r.Error?.ToString()));
        using var verify = root.CreateScope();
        var prices = verify.ServiceProvider.GetRequiredService<IPlanPriceStore>();
        var now = DateTimeOffset.UtcNow;
        var rows = (await prices.ListByPlanAsync("starter", default))
            .Where(p => p.Interval == "Monthly" && p.Currency == "USD").ToList();
        var live = rows.Where(p => p.EffectiveFromUtc <= now
            && (p.EffectiveToUtc == null || p.EffectiveToUtc > now)).ToList();
        Assert.Single(live);
        Assert.Single(rows, p => p.EffectiveToUtc == null);
        var effective = await prices.FindEffectiveAsync("starter", "Monthly", "USD", now, default);
        Assert.NotNull(effective);
        Assert.Equal(live[0].PriceId, effective!.PriceId);
    }

    [Fact]
    public async Task Checkout_Snapshots_Price_Terms_At_Purchase()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, ctx, _) = await ProvisionedAsync(suffix: "25");
        await PublishAsync(root, ctx, "starter", amount: 100m, members: 7, branches: 2);
        CheckoutDetails checkout;
        using (var scope = root.CreateScope())
        {
            checkout = Ok(await scope.ServiceProvider.GetRequiredService<SaasBillingService>()
                .StartCheckoutAsync(ctx, "starter", "Monthly", "USD", default));
            Assert.Equal(100m, checkout.Amount);
        }
        // Commercial terms change after the customer accepted them; activation
        // must still use the snapshotted intent terms, not the new price row.
        await PublishAsync(root, ctx, "starter", amount: 250m, members: 30, branches: 9);
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var billing = sp.GetRequiredService<SaasBillingService>();
            Ok(await billing.CompleteSandboxAsync(ctx, checkout.CheckoutId, true, default));
            var intent = await sp.GetRequiredService<ISaasBillingIntentStore>()
                .GetAsync(checkout.CheckoutId, default);
            Assert.NotNull(intent);
            var allPrices = await sp.GetRequiredService<IPlanPriceStore>().ListAsync(default);
            var v1 = Assert.Single(allPrices, p => p.PlanCode == "starter" && p.Interval == "Monthly"
                && p.Currency == "USD" && p.Amount == 100m);
            Assert.Equal(v1.PriceId, intent!.PriceId!.Value);
            var overview = Ok(await billing.GetAsync(ctx, default));
            Assert.Equal(SaasSubscriptionStatus.Active, overview.Subscription!.Status);
            Assert.Equal(100m, overview.Subscription.PriceAmount);
            Assert.Equal(7, overview.Subscription.MemberLimit);
            Assert.Equal(2, overview.Subscription.BranchLimit);
        }
    }

    [Fact]
    public async Task Concurrent_Duplicate_Webhook_Deliveries_Activate_Only_Once()
    {
        await TestDatabaseSetup.ResetAsync();
        var (root, ctx, _) = await ProvisionedAsync(suffix: "26");
        await PublishAsync(root, ctx, "starter", amount: 80m);
        CheckoutDetails checkout;
        using (var scope = root.CreateScope())
        {
            checkout = Ok(await scope.ServiceProvider.GetRequiredService<SaasBillingService>()
                .StartCheckoutAsync(ctx, "starter", "Monthly", "USD", default));
        }
        string raw;
        string sig;
        using (var scope = root.CreateScope())
        {
            var transport = scope.ServiceProvider.GetRequiredService<ISandboxBillingTransport>();
            var data = JsonSerializer.Serialize(new
            {
                checkoutId = checkout.CheckoutId,
                providerPaymentId = "sbxpay_conc_26",
                amount = 80m,
                currency = "USD",
                paid = true
            });
            raw = transport.BuildEvent(BillingEventTypes.CheckoutCompleted, data, "evt_conc_26");
            sig = transport.Sign(raw);
        }
        var tasks = Enumerable.Range(0, 2).Select(async _ =>
        {
            using var scope = root.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<SaasBillingService>()
                .ProcessWebhookAsync(raw, sig, default);
        }).ToList();
        var results = await Task.WhenAll(tasks);
        Assert.All(results, r => Assert.True(r.IsSuccess, r.Error?.ToString() ?? r.Error?.Code));
        using var verify = root.CreateScope();
        var sp = verify.ServiceProvider;
        var overview = Ok(await sp.GetRequiredService<SaasBillingService>().GetAsync(ctx, default));
        Assert.Equal(SaasSubscriptionStatus.Active, overview.Subscription!.Status);
        Assert.Single(overview.Payments, p => p.Status == SaasPaymentStatus.Succeeded);
        var history = Ok(await sp.GetRequiredService<SaasSubscriptionService>().ListAsync(ctx, default));
        Assert.Equal(2, history.Count); // Draft + single Active activation, no double activation
    }
}
