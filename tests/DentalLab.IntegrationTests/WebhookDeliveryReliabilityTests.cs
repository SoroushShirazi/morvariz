// Webhook delivery reliability: proves the at-least-once contract end to end.
// - retry-then-success delivers once logically (idempotent consumer, stable
//   Idempotency-Key across attempts, fresh signature per attempt)
// - permanent failure dead-letters after MaxAttempts with durable attempt rows
// - tampered payload / wrong secret / stale or future timestamp are rejected
// - a suppressed recipient never reaches a provider (no job row, no send)
// - the jittered retry policy stays inside its backoff envelope
//
// Real services, real SQL (isolated Test DB), real HTTP only against loopback.

using System.Net;
using System.Text.Json;
using DentalLab.Application.Delivery;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Integration;
using DentalLab.Application.Integration.Ports;
using DentalLab.Application.Queue;
using DentalLab.Application.Saas;
using DentalLab.Domain.Common;
using DentalLab.Domain.Integration;
using DentalLab.Domain.Saas;
using DentalLab.Infrastructure.Delivery;
using DentalLab.Infrastructure.Integration.Dispatch;
using DentalLab.Infrastructure.Outbox;
using DentalLab.Infrastructure.Persistence;
using DentalLab.Infrastructure.Persistence.Entities;
using DentalLab.Infrastructure.Processing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using DentalLab.Application.Delivery.Ports;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class WebhookDeliveryReliabilityTests : IClassFixture<ApiFactory>, IClassFixture<TestDatabase>
{
    private const string Pw = "Str0ngPassw0rd!";
    private const string HmacMaster = "test-only-webhook-master-secret-0123456789abcdef";

    private readonly ApiFactory _factory;

    public WebhookDeliveryReliabilityTests(ApiFactory factory, TestDatabase database)
    {
        _factory = factory;
        _ = database;
    }

    private static ServiceProvider New() => TestServices.Build(new TestOptions());

    private static async Task<Guid> SignupAsync(ServiceProvider root, string user, string email)
    {
        var mail = root.GetRequiredService<TestMailBox>();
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

    private static async Task ActivateSubscriptionAsync(ServiceProvider root, MembershipContext ctx, string plan = "starter")
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var platform = sp.GetRequiredService<SaasPlatformService>();
        var published = await platform.PublishPriceAsync(ctx, new PublishPlanPriceRequest(
            plan, "Monthly", "USD", 10m, 0, 3, 100, 100, null, null), default);
        if (published.IsFailure && published.Error!.Code != "conflict")
            Assert.True(false, "PublishPriceAsync: " + published.Error);
        var billing = sp.GetRequiredService<SaasBillingService>();
        var checkout = await billing.StartCheckoutAsync(ctx, plan, "Monthly", "USD", default);
        if (checkout.IsFailure) Assert.True(false, "StartCheckoutAsync: " + checkout.Error);
        var completed = await billing.CompleteSandboxAsync(ctx, checkout.Value.CheckoutId, true, default);
        if (completed.IsFailure) Assert.True(false, "CompleteSandboxAsync: " + completed.Error);
    }

    private static async Task<(ServiceProvider Root, MembershipContext Ctx, Guid PartnerId)> SeededAsync(string suffix)
    {
        await TestDatabaseSetup.ResetAsync();
        var root = New();
        var userId = await SignupAsync(root, "whr" + suffix, $"whr{suffix}@lab.test");
        var orgId = await CreateOrgAsync(root, userId, "WH Reliability " + suffix);
        var ctx = await CtxAsync(root, userId, orgId);
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var reg = Ok(await sp.GetRequiredService<PartnerService>().RegisterAsync(
                ctx, "HookCo", "HookApp", null, null, [PartnerScopes.CasesRead], true, default));
            var dec = Ok(await sp.GetRequiredService<PartnerService>().DecideAsync(
                ctx, reg.PartnerId, PartnerStatus.Approved, [PartnerScopes.CasesRead], "ok", default));
            return (root, ctx, dec.PartnerId);
        }
    }

    private sealed record ReceivedAttempt(
        string? IdempotencyKey, string? Signature, string? Timestamp, string? EventId, string Body);

    /// <summary>Loopback partner that fails the first <paramref name="failFirst"/> hits
    /// with 500 and answers 200 afterwards. Records every request header/body and
    /// applies the business effect idempotently (first EventId wins).</summary>
    private sealed class ScriptedPartner(int failFirst) : IDisposable
    {
        private readonly HttpListener _listener = new();
        private readonly List<ReceivedAttempt> _requests = [];
        private readonly HashSet<string> _applied = new(StringComparer.Ordinal);
        private int _hits;

        public int Port { get; } = new Random().Next(20000, 30000);
        public IReadOnlyList<ReceivedAttempt> Requests { get { lock (_requests) return _requests.ToList(); } }
        public int AppliedCount { get { lock (_requests) return _applied.Count; } }
        public int Hits => Volatile.Read(ref _hits);

        public void Start()
        {
            _listener.Prefixes.Add($"http://127.0.0.1:{Port}/hook/");
            _listener.Start();
        }

        public Task ServeAsync(int expectedHits, TimeSpan timeout)
        {
            return Task.Run(async () =>
            {
                for (var i = 0; i < expectedHits; i++)
                {
                    var context = await _listener.GetContextAsync();
                    string body;
                    using (var reader = new StreamReader(context.Request.InputStream))
                        body = await reader.ReadToEndAsync();
                    var attempt = new ReceivedAttempt(
                        context.Request.Headers["Idempotency-Key"],
                        context.Request.Headers[WebhookSigner.SignatureHeader],
                        context.Request.Headers[WebhookSigner.TimestampHeader],
                        context.Request.Headers[WebhookSigner.EventIdHeader],
                        body);
                    lock (_requests)
                    {
                        _requests.Add(attempt);
                        // Idempotent consumer: the business effect applies once per EventId.
                        if (attempt.EventId is not null) _applied.Add(attempt.EventId);
                    }
                    context.Response.StatusCode = _requests.Count <= failFirst ? 500 : 200;
                    context.Response.Close();
                }
            }).WaitAsync(timeout);
        }

        public void Dispose()
        {
            try { _listener.Stop(); } catch { }
            _listener.Close();
        }
    }

    private static async Task<Guid> SeedLiveLoopbackSubscriptionAsync(
        ServiceProvider root, MembershipContext ctx, Guid partnerId, string callbackUrl)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var store = sp.GetRequiredService<IWebhookSubscriptionStore>();
        var row = new WebhookSubscription
        {
            SubscriptionId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            PartnerId = partnerId,
            EventType = PartnerEventTypes.CaseStatusChanged,
            SchemaVersion = PartnerEventTypes.SchemaVersion,
            CallbackUrl = callbackUrl,
            IsTestOnly = false,
            IsActive = true,
            SecretVersion = 1,
            SecretCreatedAtUtc = DateTimeOffset.UtcNow,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = DateTimeOffset.UtcNow,
            UpdatedAtUtc = DateTimeOffset.UtcNow
        };
        await store.AddAsync(row, default);
        await sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync(default);
        return row.SubscriptionId;
    }

    private static async Task ResetNextAttemptAsync(
        ServiceProvider root, Guid deliveryId, DateTimeOffset now)
    {
        using var scope = root.CreateScope();
        var sp = scope.ServiceProvider;
        var store = sp.GetRequiredService<IWebhookDeliveryStore>();
        var row = await store.GetAsync(deliveryId);
        Assert.NotNull(row);
        row!.NextAttemptUtc = now;
        await store.UpdateAsync(row);
        await sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
    }

    [Fact]
    public async Task Retry_Then_Success_Delivers_Once_Logically()
    {
        var (root, ctx, partnerId) = await SeededAsync("rel1");
        await ActivateSubscriptionAsync(root, ctx);
        using var partner = new ScriptedPartner(failFirst: 1);
        partner.Start();
        var subscriptionId = await SeedLiveLoopbackSubscriptionAsync(
            root, ctx, partnerId, $"http://127.0.0.1:{partner.Port}/hook/");
        var serve = partner.ServeAsync(2, TimeSpan.FromSeconds(30));

        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var deliveries = sp.GetRequiredService<DeliveryService>();
            await deliveries.FanOutAsync(ctx.OrgId, PartnerEventTypes.CaseStatusChanged,
                "evt-rel-1", "case:1", "{\"caseNumber\":\"C-1\"}", default);
            await sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync(default);
            Assert.Equal(1, Ok(await deliveries.ProcessDueAsync(ctx.OrgId, 10, default)));

            var list = Ok(await deliveries.ListForSubscriptionAsync(ctx, subscriptionId, default));
            var failed = Assert.Single(list);
            Assert.Equal(DeliveryStatus.Failed, failed.Status);
            Assert.Equal(1, failed.AttemptCount);
            Assert.NotNull(failed.NextAttemptUtc); // jitter-free legacy schedule parks it in the future
        }

        await ResetNextAttemptAsync(root, (await GetDeliveryAsync(root, ctx, subscriptionId)).DeliveryId, DateTimeOffset.UtcNow);

        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var deliveries = sp.GetRequiredService<DeliveryService>();
            Assert.Equal(1, Ok(await deliveries.ProcessDueAsync(ctx.OrgId, 10, default)));
            Assert.Equal(0, Ok(await deliveries.ProcessDueAsync(ctx.OrgId, 10, default))); // terminal: never reprocessed
        }

        await serve;
        Assert.Equal(2, partner.Requests.Count); // one retry at the transport
        Assert.Equal(1, partner.AppliedCount); // ...exactly one logical effect

        // Both attempts carry the SAME stable idempotency key, and both
        // signatures verify against the derived per-subscription secret.
        var derived = WebhookSigner.NewSecret(HmacMaster, subscriptionId, 1).Raw;
        var signer = new WebhookSigner();
        var keys = partner.Requests.Select(r => r.IdempotencyKey).Distinct().ToList();
        Assert.Equal([HttpWebhookDispatcher.IdempotencyKeyFor(
            new WebhookDispatchRequest(ctx.OrgId, subscriptionId, "evt-rel-1",
                PartnerEventTypes.CaseStatusChanged, "v1", "case:1", "{}", "u", "s", 1, DateTimeOffset.UtcNow))], keys);
        foreach (var attempt in partner.Requests)
        {
            Assert.False(string.IsNullOrWhiteSpace(attempt.Signature));
            Assert.True(long.TryParse(attempt.Timestamp, out var unix));
            Assert.True(signer.Verify(derived, attempt.Timestamp!, "evt-rel-1", attempt.Body,
                attempt.Signature!, TimeSpan.FromSeconds(300),
                DateTimeOffset.FromUnixTimeSeconds(unix), out var failure), failure);
            Assert.Equal("{\"caseNumber\":\"C-1\"}", attempt.Body);
        }

        // Attempt outcomes are durable: Failed then Delivered, none anonymous.
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var deliveries = sp.GetRequiredService<DeliveryService>();
            var detail = Ok(await deliveries.GetDetailAsync(
                ctx, (await GetDeliveryAsync(root, ctx, subscriptionId)).DeliveryId, default));
            Assert.Equal(DeliveryStatus.Delivered, detail.Delivery.Status);
            Assert.Equal(2, detail.Delivery.AttemptCount);
            Assert.Null(detail.Delivery.LastError);
            Assert.Equal(2, detail.Attempts.Count);
            Assert.Equal(AttemptOutcomes.Failed, detail.Attempts[0].Outcome);
            Assert.Equal(WebhookFailureCategories.Http5xx, detail.Attempts[0].FailureCategory);
            Assert.Equal(AttemptOutcomes.Delivered, detail.Attempts[1].Outcome);
            Assert.Equal(200, detail.Attempts[1].HttpStatus);
            foreach (var row in detail.Attempts)
            {
                Assert.DoesNotContain(HmacMaster, row.Error ?? string.Empty);
                Assert.DoesNotContain(derived, row.Error ?? string.Empty);
            }
        }
    }

    [Fact]
    public async Task Permanent_Failure_DeadLetters_After_Max_Attempts()
    {
        var (root, ctx, partnerId) = await SeededAsync("rel2");
        await ActivateSubscriptionAsync(root, ctx);
        using var partner = new ScriptedPartner(failFirst: int.MaxValue); // always 500
        partner.Start();
        var subscriptionId = await SeedLiveLoopbackSubscriptionAsync(
            root, ctx, partnerId, $"http://127.0.0.1:{partner.Port}/hook/");
        var serve = partner.ServeAsync(DeliveryService.MaxAttempts, TimeSpan.FromSeconds(60));

        Guid deliveryId;
        using (var scope = root.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var deliveries = sp.GetRequiredService<DeliveryService>();
            await deliveries.FanOutAsync(ctx.OrgId, PartnerEventTypes.CaseStatusChanged,
                "evt-rel-2", "case:2", "{}", default);
            await sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync(default);
            deliveryId = (await GetDeliveryAsync(root, ctx, subscriptionId)).DeliveryId;
        }

        for (var i = 0; i < DeliveryService.MaxAttempts; i++)
        {
            if (i > 0) await ResetNextAttemptAsync(root, deliveryId, DateTimeOffset.UtcNow);
            using var scope = root.CreateScope();
            var deliveries = scope.ServiceProvider.GetRequiredService<DeliveryService>();
            Assert.Equal(1, Ok(await deliveries.ProcessDueAsync(ctx.OrgId, 10, default)));
        }

        using (var scope = root.CreateScope())
        {
            var deliveries = scope.ServiceProvider.GetRequiredService<DeliveryService>();
            Assert.Equal(0, Ok(await deliveries.ProcessDueAsync(ctx.OrgId, 10, default))); // dead letter is terminal
        }

        await serve;
        Assert.Equal(DeliveryService.MaxAttempts, partner.Requests.Count);

        // Durable history survives in a fresh scope: 8 failed attempts, then DeadLetter.
        using (var scope = root.CreateScope())
        {
            var deliveries = scope.ServiceProvider.GetRequiredService<DeliveryService>();
            var detail = Ok(await deliveries.GetDetailAsync(ctx, deliveryId, default));
            Assert.Equal(DeliveryStatus.DeadLetter, detail.Delivery.Status);
            Assert.Equal(DeliveryService.MaxAttempts, detail.Delivery.AttemptCount);
            Assert.Null(detail.Delivery.NextAttemptUtc);
            Assert.Equal(DeliveryService.MaxAttempts, detail.Attempts.Count);
            Assert.All(detail.Attempts, a =>
            {
                Assert.Equal(AttemptOutcomes.Failed, a.Outcome);
                Assert.Equal(WebhookFailureCategories.Http5xx, a.FailureCategory);
                Assert.DoesNotContain(HmacMaster, a.Error ?? string.Empty);
            });
            // Operator recovery: replay resets to Pending with the SAME event identity.
            var replayed = Ok(await deliveries.ReplayAsync(ctx, deliveryId, default));
            Assert.Equal(DeliveryStatus.Pending, replayed.Status);
            Assert.Equal("evt-rel-2", replayed.EventId);
            Assert.Equal(0, replayed.AttemptCount);
        }
    }

    [Fact]
    public void Tampered_Signature_Rejected_And_Skew_Enforced()
    {
        var signer = new WebhookSigner();
        var now = DateTimeOffset.FromUnixTimeSeconds(1_700_000_000);
        const string body = "{\"caseNumber\":\"C-9\"}";
        var sig = signer.Sign("s3cret", "1700000000", "evt-t", body);

        Assert.True(signer.Verify("s3cret", "1700000000", "evt-t", body, sig,
            TimeSpan.FromSeconds(300), now, out _));
        // Tampered payload, wrong secret, wrong event: all mismatch, never a detail leak.
        Assert.False(signer.Verify("s3cret", "1700000000", "evt-t", "{\"caseNumber\":\"C-X\"}", sig,
            TimeSpan.FromSeconds(300), now, out var tampered));
        Assert.Equal("signature-mismatch", tampered);
        Assert.False(signer.Verify("other", "1700000000", "evt-t", body, sig,
            TimeSpan.FromSeconds(300), now, out var wrongSecret));
        Assert.Equal("signature-mismatch", wrongSecret);
        Assert.False(signer.Verify("s3cret", "1700000000", "evt-other", body, sig,
            TimeSpan.FromSeconds(300), now, out var wrongEvent));
        Assert.Equal("signature-mismatch", wrongEvent);
        // Skew: older than the window and more than 5 minutes in the future both fail.
        Assert.False(signer.Verify("s3cret", "1699999000", "evt-t", body,
            signer.Sign("s3cret", "1699999000", "evt-t", body),
            TimeSpan.FromSeconds(300), now, out var stale));
        Assert.Equal("stale-timestamp", stale);
        Assert.False(signer.Verify("s3cret", "1700000600", "evt-t", body,
            signer.Sign("s3cret", "1700000600", "evt-t", body),
            TimeSpan.FromSeconds(300), now, out var future));
        Assert.Equal("stale-timestamp", future);
        Assert.False(signer.Verify("s3cret", "not-a-time", "evt-t", body, sig,
            TimeSpan.FromSeconds(300), now, out var badTime));
        Assert.Equal("invalid-timestamp", badTime);
        // Case-insensitive hex still verifies (partner formatting tolerance).
        Assert.True(signer.Verify("s3cret", "1700000000", "evt-t", body, sig.ToUpperInvariant(),
            TimeSpan.FromSeconds(300), now, out _));
    }

    [Fact]
    public void Jittered_Backoff_Stays_Inside_Envelope_And_Varies()
    {
        var rng = new Random(42);
        // Envelope: [delay/2, delay] of the legacy 5*2^attempt curve, capped at 30 minutes.
        for (var attempt = 1; attempt <= 10; attempt++)
        {
            var legacy = Math.Min(5 * Math.Pow(2, attempt), TimeSpan.FromMinutes(30).TotalSeconds);
            for (var i = 0; i < 200; i++)
            {
                var delay = WebhookRetryPolicy.ComputeDelay(attempt, WebhookRetryPolicy.MaxDelay, rng);
                Assert.InRange(delay.TotalSeconds, legacy / 2, legacy);
            }
        }
        // Cap honored for extreme attempts.
        Assert.InRange(WebhookRetryPolicy.ComputeDelay(100, WebhookRetryPolicy.MaxDelay, new Random(1)).TotalSeconds,
            900, 1800);
        // Jitter actually spreads (a mass outage must not retry in lockstep).
        var samples = new HashSet<double>();
        var spread = new Random(7);
        for (var i = 0; i < 50; i++)
            samples.Add(WebhookRetryPolicy.ComputeDelay(3, WebhookRetryPolicy.MaxDelay, spread).TotalSeconds);
        Assert.True(samples.Count > 10);
        // Seeded sequences are reproducible for tests.
        var a = WebhookRetryPolicy.ComputeDelay(3, WebhookRetryPolicy.MaxDelay, new Random(99));
        var b = WebhookRetryPolicy.ComputeDelay(3, WebhookRetryPolicy.MaxDelay, new Random(99));
        Assert.Equal(a, b);
        // Next-attempt helper anchors on the provided clock.
        var now = new DateTimeOffset(2026, 11, 23, 12, 0, 0, TimeSpan.Zero);
        var next = WebhookRetryPolicy.ComputeNextAttempt(1, now, WebhookRetryPolicy.MaxDelay, new Random(5));
        Assert.InRange((next - now).TotalSeconds, 5, 10);
    }

    [Fact]
    public async Task Suppressed_Endpoint_Never_Called()
    {
        await TestDatabaseSetup.ResetAsync();
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<OperationsDbContext>();
        var clock = sp.GetRequiredService<IClock>();
        const string mobile = "+989120000099";
        var messageId = Guid.NewGuid();
        var tenantId = Guid.Empty;

        // Arrange a live bounce-equivalent suppression BEFORE enqueue.
        var suppressions = new EfDeliverySuppressionStore(db, clock);
        await suppressions.AddAsync(tenantId, DeliveryChannel.Sms,
            DeliveryRecipient.HashNormalized(DeliveryChannel.Sms, mobile),
            "recipient_bounced", expiresAtUtc: null);
        Assert.True(await suppressions.IsSuppressedAsync(
            DeliveryChannel.Sms,
            DeliveryRecipient.HashNormalized(DeliveryChannel.Sms, mobile),
            clock.UtcNow));

        var queued = await RealEnqueueAsync(db, clock, new DeliveryRequest(
            messageId, DeliveryChannel.Sms, DeliveryPriority.Normal, DeliveryTemplate.OtpSms, "fa",
            mobile, JsonSerializer.Serialize(new { to = mobile, code = "123456" }),
            clock.UtcNow.AddMinutes(5)), tenantId);
        Assert.True(queued.IsSuccess, queued.Error?.ToString());

        // No job row was created: there is nothing for the runner to send.
        Assert.Equal(0, await db.JobQueueItems.IgnoreQueryFilters()
            .CountAsync(j => j.IdempotencyKey == messageId.ToString("N")));
        // Business response shape is preserved (no enumeration of the suppression).
        Assert.Equal(messageId, queued.Value);

        using var verify = _factory.Services.CreateScope();
        var state = await verify.ServiceProvider.GetRequiredService<IDeliveryMessageStore>()
            .GetAsync(messageId);
        Assert.NotNull(state);
        Assert.Equal(DeliveryState.Suppressed, state!.State);

        Assert.Null(_factory.Sms.LastCodeFor(mobile));
        var runner = _factory.Services.GetRequiredService<JobRunner>();
        await runner.RunDueBatchAsync(CancellationToken.None);
        Assert.Null(_factory.Sms.LastCodeFor(mobile)); // provider never invoked
    }

    private static async Task<DeliveryDetails> GetDeliveryAsync(
        ServiceProvider root, MembershipContext ctx, Guid subscriptionId)
    {
        using var scope = root.CreateScope();
        var deliveries = scope.ServiceProvider.GetRequiredService<DeliveryService>();
        return Assert.Single(Ok(await deliveries.ListForSubscriptionAsync(ctx, subscriptionId, default)));
    }

    private static DbDeliveryQueue RealQueue(OperationsDbContext db, IClock clock) =>
        new(new DbJobQueue(db, clock, Options.Create(new JobQueueOptions())),
            db,
            new EfDeliveryMessageStore(db, clock),
            new EfDeliverySuppressionStore(db, clock),
            clock);

    private static async Task<Result<Guid>> RealEnqueueAsync(
        OperationsDbContext db, IClock clock, DeliveryRequest request, Guid tenantId)
    {
        var queued = await RealQueue(db, clock).EnqueueAsync(
            request, tenantId, request.MessageId.ToString("N"));
        if (queued.IsFailure) return queued;
        await db.SaveChangesAsync();
        return queued;
    }
}
