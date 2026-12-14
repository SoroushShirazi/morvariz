// Feature 45: billing lifecycle. A checkout becomes a subscription only after
// a signature-verified provider event is processed; the browser return URL is
// never trusted. Events are claimed by their provider id (unique), so retries
// and replays cannot double-activate or double-charge. Sandbox transport is
// deterministic and never contacts a payment network.

using System.Text.Json;
using DentalLab.Application.Audit;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Notifications;
using DentalLab.Application.Saas.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Organization;
using DentalLab.Domain.Saas;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace DentalLab.Application.Saas;

public sealed record CheckoutDetails(
    Guid CheckoutId, string PlanCode, string Interval, string Currency, decimal Amount,
    string Status, string Provider, bool Simulated, DateTimeOffset CreatedAtUtc,
    DateTimeOffset? CompletedAtUtc, string? FailureReason);

public sealed record PaymentDetails(
    Guid PaymentId, string Kind, decimal Amount, string Currency, string Status,
    string Provider, string? ProviderPaymentId, DateTimeOffset OccurredAtUtc);

public sealed record BillingOverview(
    SaasSubscriptionDetails? Subscription,
    IReadOnlyList<CheckoutDetails> Checkouts,
    IReadOnlyList<PaymentDetails> Payments,
    bool ProviderConfigured, bool SandboxCompletionAvailable);

public sealed class SaasBillingService(
    ISaasBillingIntentStore intents,
    ISaasPaymentStore payments,
    ISaasBillingEventStore events,
    IPlanPriceStore prices,
    ISaasSubscriptionStore subscriptions,
    SaasSubscriptionService subscriptionService,
    IMembershipStore memberships,
    IOrganizationStore orgs,
    NotificationService notifications,
    IBillingProvider provider,
    ISandboxBillingTransport sandbox,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock,
    IOptions<SaasBillingOptions> options,
    IServiceScopeFactory scopes)
{
    public const int HistoryCap = 100;

    private SaasBillingOptions Options => options.Value;

    // ------------------------------------------------------------- checkout

    public async Task<Result<CheckoutDetails>> StartCheckoutAsync(
        MembershipContext ctx, string planCode, string interval, string? currency,
        CancellationToken ct = default)
    {
        if (!ctx.Has("saas.manage")) return Result<CheckoutDetails>.Fail(Errors.Forbidden());
        if (!string.Equals(Options.Provider, provider.Key, StringComparison.OrdinalIgnoreCase))
            return Result<CheckoutDetails>.Fail(Errors.DependencyUnavailable(
                $"billing provider '{Options.Provider}' (only the sandbox adapter is present)"));
        var org = await orgs.GetAsync(ctx.OrgId, ct);
        if (org is null) return Result<CheckoutDetails>.Fail(Errors.NotFound("organization", ctx.OrgId.ToString()));
        if (org.Status != OrgStatus.Active)
            return Result<CheckoutDetails>.Fail(Errors.Forbidden("This organization is not active."));
        if (SaasPlanCatalog.Find(planCode) is not { } plan)
            return Result<CheckoutDetails>.Fail(Errors.Validation($"Unknown plan '{planCode}'."));
        if (!SaasBillingIntervals.IsSupported(interval))
            return Result<CheckoutDetails>.Fail(Errors.Validation("Interval must be Monthly or Yearly."));

        var current = (await subscriptions.ListByOrgAsync(ctx.OrgId, ct))
            .OrderByDescending(s => s.Revision).FirstOrDefault();
        if (current is not null && SaasSubscriptionStatus.IsUsable(current.Status))
            return Result<CheckoutDetails>.Fail(Errors.Conflict(
                "The organization already has a usable subscription; use a plan-change request."));

        var price = await ResolvePriceAsync(plan.Code, interval, currency, ct);
        if (price.IsFailure) return Result<CheckoutDetails>.Fail(price.Error);
        var p = price.Value;

        var intent = new SaasBillingIntent
        {
            CheckoutId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            MembershipId = ctx.MembershipId,
            PlanCode = p.PlanCode,
            Interval = p.Interval,
            Currency = p.Currency,
            Amount = p.Amount,
            Status = SaasBillingIntentStatus.Pending,
            Provider = provider.Key,
            PriceId = p.PriceId,
            TrialDays = p.TrialDays,
            GraceDays = p.GraceDays,
            MemberLimit = p.MemberLimit,
            BranchLimit = p.BranchLimit,
            StorageLimitBytes = p.StorageLimitBytes,
            CreatedAtUtc = clock.UtcNow
        };
        var session = await provider.CreateCheckoutAsync(new BillingCheckoutRequest(
            ctx.OrgId, intent.CheckoutId, p.PlanCode, p.Interval, p.Currency, p.Amount,
            p.TrialDays, ctx.MembershipId.ToString()), ct);
        if (session.IsFailure) return Result<CheckoutDetails>.Fail(session.Error);
        intent.ProviderSessionRef = session.Value.ProviderSessionRef;
        await intents.AddAsync(intent, ct);
        await uow.SaveChangesAsync(ct);
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "billing.checkout-started",
            "checkout", intent.CheckoutId.ToString(), "success",
            detail: $"{p.PlanCode} {p.Interval} {p.Amount} {p.Currency}", ct: ct);
        return Result<CheckoutDetails>.Ok(ToDetails(intent, session.Value.Simulated));
    }

    /// <summary>Sandbox-only: emits a signed provider event through the same
    /// verified webhook path. Never changes state directly.</summary>
    public async Task<Result> CompleteSandboxAsync(
        MembershipContext ctx, Guid checkoutId, bool success, CancellationToken ct = default)
    {
        if (!ctx.Has("saas.manage")) return Result.Fail(Errors.Forbidden());
        if (!Options.IsSandboxCompletionAllowed(provider.Key))
            return Result.Fail(Errors.DependencyUnavailable("sandbox billing completion"));
        var intent = await intents.GetAsync(checkoutId, ct);
        if (intent is null || intent.OrgId != ctx.OrgId)
            return Result.Fail(Errors.NotFound("checkout", checkoutId.ToString()));
        var eventType = success ? BillingEventTypes.CheckoutCompleted : BillingEventTypes.PaymentFailed;
        var data = JsonSerializer.Serialize(new
        {
            checkoutId = intent.CheckoutId,
            providerPaymentId = success ? $"sbxpay_{intent.CheckoutId:N}" : (string?)null,
            amount = intent.Amount,
            currency = intent.Currency,
            paid = success
        });
        var raw = sandbox.BuildEvent(eventType, data, $"evt_checkout_{intent.CheckoutId:N}_{(success ? "ok" : "fail")}");
        var processed = await ProcessWebhookAsync(raw, sandbox.Sign(raw), ct);
        if (processed.IsFailure) return processed;
        return Result.Ok();
    }

    // -------------------------------------------------------------- webhook

    public Task<Result> ProcessWebhookAsync(
        string rawBody, string? signature, CancellationToken ct = default)
        => ProcessWebhookAsync(rawBody, signature, 1, ct);

    private async Task<Result> ProcessWebhookAsync(
        string rawBody, string? signature, int contentionBudget, CancellationToken ct)
    {
        var verified = await provider.VerifyAndParseAsync(rawBody, signature, ct);
        if (verified.IsFailure) return Result.Fail(verified.Error);
        var incoming = verified.Value;

        // The claim transaction is fully disposed (committed or rolled back)
        // before anything below runs: the Failed marker and the contention
        // retry both use fresh scopes, so they can never block on this
        // transaction's own locks.
        var (outcome, dispatchError) = await ClaimAndDispatchAsync(incoming, rawBody, ct);
        switch (outcome)
        {
            case WebhookOutcome.Duplicate:
            case WebhookOutcome.Handled:
                return Result.Ok();
            case WebhookOutcome.DispatchFailed:
                await PersistFailureAsync(incoming, rawBody, dispatchError!, ct);
                return Result.Fail(Errors.DependencyUnavailable("billing event processing"));
            default:
            {
                if (contentionBudget <= 0)
                    return Result.Fail(Errors.DependencyUnavailable("billing event processing"));
                // Serializable loser on the claim range: retry in a fresh
                // scope so the retry observes the winner's committed row
                // (fresh tracker, and the re-read blocks on the winner's
                // locks until it commits).
                using var contentionScope = scopes.CreateScope();
                return await contentionScope.ServiceProvider.GetRequiredService<SaasBillingService>()
                    .ProcessWebhookAsync(rawBody, signature, contentionBudget - 1, ct);
            }
        }
    }

    private enum WebhookOutcome { Duplicate, Handled, Contention, DispatchFailed }

    private async Task<(WebhookOutcome Outcome, Exception? DispatchError)> ClaimAndDispatchAsync(
        BillingWebhookEvent incoming, string rawBody, CancellationToken ct)
    {
        await using var tx = await uow.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var existing = await events.GetAsync(provider.Key, incoming.ProviderEventId, ct);
        if (existing is { Status: not SaasBillingEventStatus.Failed })
            return (WebhookOutcome.Duplicate, null); // duplicate/replay: already applied or explicitly ignored

        var row = existing ?? new SaasBillingEvent
        {
            EventId = Guid.NewGuid(),
            Provider = provider.Key,
            ProviderEventId = incoming.ProviderEventId,
            ReceivedAtUtc = clock.UtcNow,
            Status = SaasBillingEventStatus.Failed
        };
        row.EventType = incoming.Type;
        row.PayloadHash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(rawBody))).ToLowerInvariant();
        row.Error = null;
        if (existing is null) await events.AddAsync(row, ct);
        try
        {
            await uow.SaveChangesAsync(ct);
        }
        catch (UniqueIndexConflictException ex) when (ex.IndexName == "UX_BillingEvent_Provider_Event")
        {
            return (WebhookOutcome.Duplicate, null); // concurrent redelivery won the inbox claim
        }
        catch (ConcurrencyConflictException)
        {
            return (WebhookOutcome.Contention, null);
        }

        if (!IsSupported(incoming.Type))
        {
            row.Status = SaasBillingEventStatus.Ignored;
            row.ProcessedAtUtc = clock.UtcNow;
            try
            {
                await uow.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
            }
            catch (ConcurrencyConflictException)
            {
                return (WebhookOutcome.Contention, null);
            }
            return (WebhookOutcome.Handled, null);
        }

        try
        {
            await DispatchAsync(incoming, ct);
            row.Status = SaasBillingEventStatus.Processed;
            row.ProcessedAtUtc = clock.UtcNow;
            await uow.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return (WebhookOutcome.Handled, null);
        }
        catch (ConcurrencyConflictException)
        {
            // Contention with a concurrent revision (not a business rejection):
            // roll back and let the retry observe the winner. Handlers stay
            // idempotent by intent status and subscription ExternalRef.
            return (WebhookOutcome.Contention, null);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            // Do NOT commit partial effects. The inbox claim rolls back with the
            // business changes (tx disposes uncommitted on return), and the
            // caller persists the Failed marker in a FRESH scope, so provider
            // redelivery retries from a clean state.
            return (WebhookOutcome.DispatchFailed, ex);
        }
    }

    private async Task PersistFailureAsync(
        BillingWebhookEvent incoming, string rawBody, Exception ex, CancellationToken ct)
    {
        try
        {
            using var scope = scopes.CreateScope();
            var failureEvents = scope.ServiceProvider.GetRequiredService<ISaasBillingEventStore>();
            var failureUow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes(rawBody))).ToLowerInvariant();
            var message = ex.Message ?? "billing event processing failed.";
            if (message.Length > 1000) message = message[..1000];
            var now = clock.UtcNow;
            var failed = await failureEvents.GetAsync(provider.Key, incoming.ProviderEventId, ct);
            if (failed is null)
            {
                await failureEvents.AddAsync(new SaasBillingEvent
                {
                    EventId = Guid.NewGuid(),
                    Provider = provider.Key,
                    ProviderEventId = incoming.ProviderEventId,
                    EventType = incoming.Type,
                    PayloadHash = hash,
                    Status = SaasBillingEventStatus.Failed,
                    Error = message,
                    ReceivedAtUtc = now,
                    ProcessedAtUtc = now
                }, ct);
            }
            else
            {
                failed.EventType = incoming.Type;
                failed.PayloadHash = hash;
                failed.Status = SaasBillingEventStatus.Failed;
                failed.Error = message;
                failed.ProcessedAtUtc = now;
                await failureEvents.UpdateAsync(failed, ct);
            }
            await failureUow.SaveChangesAsync(ct);
        }
        catch (Exception) { /* failure marker is best-effort; the original error stands */ }
    }

    private static bool IsSupported(string type) => type is
        BillingEventTypes.CheckoutCompleted or BillingEventTypes.PaymentFailed
        or BillingEventTypes.PaymentSucceeded or BillingEventTypes.SubscriptionCanceled;

    private async Task DispatchAsync(BillingWebhookEvent incoming, CancellationToken ct)
    {
        using var doc = JsonDocument.Parse(incoming.DataJson);
        switch (incoming.Type)
        {
            case BillingEventTypes.CheckoutCompleted:
                await CheckoutCompletedAsync(doc.RootElement, ct);
                break;
            case BillingEventTypes.PaymentFailed:
                await PaymentFailedAsync(doc.RootElement, ct);
                break;
            case BillingEventTypes.PaymentSucceeded:
                await PaymentSucceededAsync(doc.RootElement, ct);
                break;
            case BillingEventTypes.SubscriptionCanceled:
                await ProviderCanceledAsync(doc.RootElement, ct);
                break;
            default:
                throw new InvalidOperationException($"Unsupported event type '{incoming.Type}'.");
        }
    }

    private static Guid? GuidOrNull(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String
            && Guid.TryParse(v.GetString(), out var g) ? g : null;

    private static string? StrOrNull(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static decimal? DecimalOrNull(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDecimal() : null;

    private async Task CheckoutCompletedAsync(JsonElement data, CancellationToken ct)
    {
        var checkoutId = GuidOrNull(data, "checkoutId")
            ?? throw new InvalidOperationException("checkout.completed without checkoutId.");
        var intent = await intents.GetAsync(checkoutId, ct)
            ?? throw new InvalidOperationException("Checkout intent not found.");
        if (intent.Status is SaasBillingIntentStatus.Completed or SaasBillingIntentStatus.Expired)
            return; // idempotent / superseded checkout
        if (data.TryGetProperty("paid", out var paid) && paid.ValueKind == JsonValueKind.False)
            throw new InvalidOperationException("checkout.completed marked unpaid.");
        if (data.TryGetProperty("amount", out var amountEl) && amountEl.ValueKind == JsonValueKind.Number
            && amountEl.GetDecimal() != intent.Amount)
            throw new InvalidOperationException("Payment amount does not match the checkout intent.");
        if (data.TryGetProperty("currency", out var currencyEl) && currencyEl.ValueKind == JsonValueKind.String
            && !string.Equals(currencyEl.GetString(), intent.Currency, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Payment currency does not match the checkout intent.");

        var externalRef = $"checkout:{intent.CheckoutId:N}";
        if (await subscriptions.FindByExternalRefAsync(externalRef, ct) is not null)
        {
            // A previous attempt activated the subscription but the intent/event
            // did not commit; converge without a second revision or payment.
            intent.Status = SaasBillingIntentStatus.Completed;
            intent.CompletedAtUtc ??= clock.UtcNow;
            await intents.UpdateAsync(intent, ct);
            await uow.SaveChangesAsync(ct);
            return;
        }

        var current = (await subscriptions.ListByOrgAsync(intent.OrgId, ct))
            .OrderByDescending(s => s.Revision).FirstOrDefault();
        if (current is not null && SaasSubscriptionStatus.IsUsable(current.Status))
        {
            // Two checkouts can be pending at once; only the first may activate.
            intent.Status = SaasBillingIntentStatus.Failed;
            intent.FailureReason = "A usable subscription already exists.";
            intent.CompletedAtUtc = clock.UtcNow;
            await intents.UpdateAsync(intent, ct);
            await uow.SaveChangesAsync(ct);
            return;
        }

        var now = clock.UtcNow;
        var trial = intent.TrialDays > 0;
        var mutation = new Action<SaasSubscription>(s =>
        {
            s.PriceAmount = intent.Amount;
            s.Currency = intent.Currency;
            s.BillingInterval = intent.Interval;
            s.TrialEndsAtUtc = trial ? now.AddDays(intent.TrialDays) : null;
            s.CurrentPeriodStartUtc = now;
            s.CurrentPeriodEndUtc = SaasBillingIntervals.AddPeriod(now, intent.Interval);
            s.GraceDays = intent.GraceDays;
            s.GraceEndsAtUtc = null;
            s.DunningAttempts = 0;
            s.MemberLimit = intent.MemberLimit;
            s.BranchLimit = intent.BranchLimit;
            s.StorageLimitBytes = intent.StorageLimitBytes;
            s.ProviderRef = intent.ProviderSessionRef;
            s.ExternalRef = externalRef;
            s.CancelAtPeriodEnd = false;
        });
        var appended = await subscriptionService.AppendRevisionAsync(intent.OrgId, intent.MembershipId, intent.PlanCode,
            trial ? SaasSubscriptionStatus.Trialing : SaasSubscriptionStatus.Active,
            trial ? "trial-started" : "checkout-completed", mutation, ct);
        if (appended.IsFailure) throw new InvalidOperationException(
            $"Subscription activation failed: {appended.Error.Code}");

        intent.Status = SaasBillingIntentStatus.Completed;
        intent.CompletedAtUtc = now;
        await intents.UpdateAsync(intent, ct);

        var providerPaymentId = StrOrNull(data, "providerPaymentId") ?? $"sbxpay_{intent.CheckoutId:N}";
        await RecordPaymentAsync(intent.OrgId, intent.CheckoutId, appended.Value.SubscriptionId, providerPaymentId,
            SaasPaymentKind.Subscription, intent.Amount, intent.Currency,
            SaasPaymentStatus.Succeeded, now, ct);
        await NotifyOwnerAsync(intent.OrgId, intent.MembershipId, "billing-update", appended.Value.SubscriptionId, ct);
        await audit.WriteAsync(intent.OrgId, "membership", intent.MembershipId.ToString(),
            "billing.checkout-completed", "subscription", intent.PlanCode, "success", ct: ct);
    }

    private async Task PaymentFailedAsync(JsonElement data, CancellationToken ct)
    {
        var checkoutId = GuidOrNull(data, "checkoutId");
        SaasBillingIntent? intent = checkoutId is null ? null : await intents.GetAsync(checkoutId.Value, ct);
        if (intent is null) return;
        if (intent.Status is SaasBillingIntentStatus.Failed or SaasBillingIntentStatus.Completed
            or SaasBillingIntentStatus.Expired)
            return; // already decided or superseded; never downgrade a success
        var now = clock.UtcNow;
        var rows = await subscriptions.ListByOrgAsync(intent.OrgId, ct);
        var current = rows.OrderByDescending(s => s.Revision).FirstOrDefault();
        intent.Status = SaasBillingIntentStatus.Failed;
        intent.FailureReason = "Provider reported a failed payment.";
        intent.CompletedAtUtc = now;
        await intents.UpdateAsync(intent, ct);
        if (current is null || !SaasSubscriptionStatus.IsUsable(current.Status))
        {
            await uow.SaveChangesAsync(ct);
            return;
        }
        var attempts = current.DunningAttempts + 1;
        // MaxDunningAttempts is live-read from options (not snapshotted);
        // DunningAttempts is carried on the revision snapshot.
        var suspend = attempts >= Math.Max(1, Options.MaxDunningAttempts);
        var externalRef = $"fail:{intent.CheckoutId:N}:{attempts}";
        if (await subscriptions.FindByExternalRefAsync(externalRef, ct) is not null)
        {
            await uow.SaveChangesAsync(ct);
            return;
        }
        var appended = await subscriptionService.AppendRevisionAsync(intent.OrgId, intent.MembershipId, current.PlanCode,
            suspend ? SaasSubscriptionStatus.Suspended : SaasSubscriptionStatus.PastDue,
            suspend ? "dunning-exhausted" : "payment-failed",
            s =>
            {
                s.DunningAttempts = attempts;
                s.GraceEndsAtUtc = suspend ? null : now.AddDays(Math.Max(1, current.GraceDays));
                s.ExternalRef = externalRef;
            }, ct);
        if (appended.IsFailure) throw new InvalidOperationException(
            $"Payment-failure transition failed: {appended.Error.Code}");
        await NotifyOwnerAsync(intent.OrgId, intent.MembershipId, "billing-update", appended.Value.SubscriptionId, ct);
    }

    private async Task PaymentSucceededAsync(JsonElement data, CancellationToken ct)
    {
        var providerRef = StrOrNull(data, "providerRef");
        if (providerRef is null) throw new InvalidOperationException("payment.succeeded without providerRef.");
        var subscription = await subscriptions.FindByProviderRefAsync(providerRef, ct)
            ?? throw new InvalidOperationException("Subscription for providerRef not found.");
        if (subscription.Status is SaasSubscriptionStatus.Cancelled or SaasSubscriptionStatus.Expired)
            return; // out-of-order success after termination must not reopen
        var now = clock.UtcNow;
        var interval = subscription.BillingInterval ?? SaasBillingIntervals.Monthly;
        var providerPaymentId = StrOrNull(data, "providerPaymentId");
        if (providerPaymentId is not null
            && await payments.FindByProviderPaymentIdAsync(provider.Key, providerPaymentId, ct) is not null)
            return; // this charge was already settled; never extend twice
        var externalRef = providerPaymentId is null ? null : $"pay:{providerPaymentId}";
        if (externalRef is not null && await subscriptions.FindByExternalRefAsync(externalRef, ct) is not null)
            return;
        var amount = DecimalOrNull(data, "amount") ?? subscription.PriceAmount ?? 0m;
        var currency = StrOrNull(data, "currency") ?? subscription.Currency ?? "USD";
        // Early renewal extends from the old period end; late renewal starts now.
        var start = subscription.CurrentPeriodEndUtc is { } end && end > now ? end : now;
        var appended = await subscriptionService.AppendRevisionAsync(subscription.OrgId,
            subscription.CreatedByMembershipId, subscription.PlanCode, SaasSubscriptionStatus.Active,
            "payment-recovered",
            s =>
            {
                s.CurrentPeriodStartUtc = start;
                s.CurrentPeriodEndUtc = SaasBillingIntervals.AddPeriod(start, interval);
                s.GraceEndsAtUtc = null;
                s.DunningAttempts = 0;
                s.ExternalRef = externalRef;
            }, ct);
        if (appended.IsFailure) throw new InvalidOperationException(
            $"Payment recovery transition failed: {appended.Error.Code}");
        await RecordPaymentAsync(subscription.OrgId, null, appended.Value.SubscriptionId, providerPaymentId,
            SaasPaymentKind.Renewal, amount, currency, SaasPaymentStatus.Succeeded, now, ct);
        await NotifyOwnerAsync(subscription.OrgId, subscription.CreatedByMembershipId, "billing-update", appended.Value.SubscriptionId, ct);
    }

    private async Task ProviderCanceledAsync(JsonElement data, CancellationToken ct)
    {
        var providerRef = StrOrNull(data, "providerRef");
        if (providerRef is null) return;
        var subscription = await subscriptions.FindByProviderRefAsync(providerRef, ct);
        if (subscription is null) return;
        if (subscription.Status is SaasSubscriptionStatus.Cancelled or SaasSubscriptionStatus.Expired) return;
        var immediate = data.TryGetProperty("immediate", out var i) && i.ValueKind == JsonValueKind.True;
        var appended = await subscriptionService.AppendRevisionAsync(subscription.OrgId,
            subscription.CreatedByMembershipId, subscription.PlanCode,
            immediate ? SaasSubscriptionStatus.Cancelled : SaasSubscriptionStatus.CancellationPending,
            "provider-cancellation", s => s.CancelAtPeriodEnd = !immediate, ct);
        if (appended.IsFailure) throw new InvalidOperationException(
            $"Provider cancellation transition failed: {appended.Error.Code}");
    }

    // ----------------------------------------------------------- read / jobs

    public async Task<Result<BillingOverview>> GetAsync(MembershipContext ctx, CancellationToken ct = default)
    {
        if (!ctx.Has("saas.read")) return Result<BillingOverview>.Fail(Errors.Forbidden());
        var rows = await subscriptions.ListByOrgAsync(ctx.OrgId, ct);
        var current = rows.OrderByDescending(s => s.Revision).FirstOrDefault();
        var intentRows = await intents.ListByOrgAsync(ctx.OrgId, HistoryCap, ct);
        var paymentRows = await payments.ListByOrgAsync(ctx.OrgId, HistoryCap, ct);
        return Result<BillingOverview>.Ok(new BillingOverview(
            current is null ? null : new SaasSubscriptionDetails(
                current.SubscriptionId, current.OrgId, current.Revision, current.PlanCode, current.Status,
                current.StartedAtUtc, current.EndedAtUtc, current.ExternalRef, current.Reason, current.CreatedAtUtc,
                current.PriceAmount, current.Currency, current.BillingInterval, current.TrialEndsAtUtc,
                current.CurrentPeriodStartUtc, current.CurrentPeriodEndUtc, current.CancelAtPeriodEnd,
                current.GraceEndsAtUtc, current.DunningAttempts, current.MemberLimit, current.BranchLimit,
                current.StorageLimitBytes, current.ProviderRef),
            intentRows.Select(i => ToDetails(i, false)).ToList(),
            paymentRows.Select(p => new PaymentDetails(p.PaymentId, p.Kind, p.Amount, p.Currency,
                p.Status, p.Provider, p.ProviderPaymentId, p.OccurredAtUtc)).ToList(),
            ProviderConfigured: !string.IsNullOrWhiteSpace(Options.WebhookSecret),
            SandboxCompletionAvailable: Options.IsSandboxCompletionAllowed(provider.Key)));
    }

    /// <summary>Monitor entry point. Idempotent: every transition advances the
    /// stored dates/status, so a second pass finds nothing due.</summary>
    public async Task<int> ProcessDueAsync(int cap = 200, CancellationToken ct = default)
    {
        var now = clock.UtcNow;
        var rows = await subscriptions.ListCurrentAsync(cap, ct);
        var processed = 0;
        foreach (var s in rows)
        {
            ct.ThrowIfCancellationRequested();
            var due = s.Status switch
            {
                SaasSubscriptionStatus.Trialing => s.TrialEndsAtUtc is { } t && t <= now,
                SaasSubscriptionStatus.Active => s.CurrentPeriodEndUtc is { } e && e <= now,
                SaasSubscriptionStatus.PastDue => s.GraceEndsAtUtc is { } g && g <= now,
                SaasSubscriptionStatus.Suspended => s.CreatedAtUtc.AddDays(
                    Math.Max(1, Options.SuspendedToExpiredDays)) <= now,
                SaasSubscriptionStatus.CancellationPending => s.CurrentPeriodEndUtc is { } c && c <= now,
                _ => false
            };
            if (!due) continue;
            try
            {
                if (await AdvanceAsync(s, now, ct)) processed++;
            }
            catch (Exception) { /* monitor isolation: next pass retries */ }
        }
        return processed;
    }

    private async Task<bool> AdvanceAsync(SaasSubscription s, DateTimeOffset now, CancellationToken ct)
    {
        switch (s.Status)
        {
            case SaasSubscriptionStatus.Trialing:
                return Options.IsSandboxSettle(provider.Key)
                    ? await SettleRenewalAsync(s, now, ct)
                    : await StartPastDueAsync(s, now, "trial-ended", ct);
            case SaasSubscriptionStatus.Active when s.CancelAtPeriodEnd:
                return (await subscriptionService.AppendRevisionAsync(s.OrgId, s.CreatedByMembershipId, s.PlanCode,
                    SaasSubscriptionStatus.Cancelled, "period-ended-cancellation", null, ct)).IsSuccess;
            case SaasSubscriptionStatus.Active:
                return Options.IsSandboxSettle(provider.Key)
                    ? await SettleRenewalAsync(s, now, ct)
                    : await StartPastDueAsync(s, now, "renewal-unpaid", ct);
            case SaasSubscriptionStatus.PastDue:
                // MaxDunningAttempts is a live operator setting (not snapshotted per
                // revision); DunningAttempts rides the revision snapshot. The grace
                // floor Math.Max(1, ...) keeps a zero-day price row honest.
                var attempts = s.DunningAttempts + 1;
                if (attempts >= Math.Max(1, Options.MaxDunningAttempts))
                    return (await subscriptionService.AppendRevisionAsync(s.OrgId, s.CreatedByMembershipId, s.PlanCode,
                        SaasSubscriptionStatus.Suspended, "dunning-exhausted", x => x.DunningAttempts = attempts, ct)).IsSuccess;
                return (await subscriptionService.AppendRevisionAsync(s.OrgId, s.CreatedByMembershipId, s.PlanCode,
                    SaasSubscriptionStatus.PastDue, "dunning-retry",
                    x => { x.DunningAttempts = attempts; x.GraceEndsAtUtc = now.AddDays(Math.Max(1, s.GraceDays)); }, ct)).IsSuccess;
            case SaasSubscriptionStatus.Suspended:
                return (await subscriptionService.AppendRevisionAsync(s.OrgId, s.CreatedByMembershipId, s.PlanCode,
                    SaasSubscriptionStatus.Expired, "suspended-expired", null, ct)).IsSuccess;
            case SaasSubscriptionStatus.CancellationPending:
                return (await subscriptionService.AppendRevisionAsync(s.OrgId, s.CreatedByMembershipId, s.PlanCode,
                    SaasSubscriptionStatus.Cancelled, "period-ended-cancellation", null, ct)).IsSuccess;
            default:
                return false;
        }
    }

    private async Task<bool> StartPastDueAsync(SaasSubscription s, DateTimeOffset now, string reason, CancellationToken ct)
    {
        var appended = await subscriptionService.AppendRevisionAsync(s.OrgId, s.CreatedByMembershipId, s.PlanCode,
            SaasSubscriptionStatus.PastDue, reason,
            x => { x.DunningAttempts = s.DunningAttempts + 1; x.GraceEndsAtUtc = now.AddDays(Math.Max(1, s.GraceDays)); }, ct);
        if (appended.IsFailure) return false;
        await NotifyOwnerAsync(s.OrgId, s.CreatedByMembershipId, "billing-update", appended.Value.SubscriptionId, ct);
        return true;
    }

    private async Task<bool> SettleRenewalAsync(SaasSubscription s, DateTimeOffset now, CancellationToken ct)
    {
        var interval = s.BillingInterval ?? SaasBillingIntervals.Monthly;
        var anchor = s.CurrentPeriodEndUtc ?? now;
        var externalRef = $"ren:{s.SubscriptionId:N}:{anchor.UtcTicks}";
        if (await subscriptions.FindByExternalRefAsync(externalRef, ct) is not null)
            return true; // already renewed for this period
        var providerPaymentId = $"sbxren_{s.SubscriptionId:N}_{anchor.UtcTicks}";
        if (await payments.FindByProviderPaymentIdAsync(provider.Key, providerPaymentId, ct) is not null)
            return true;

        await using var tx = await uow.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var appended = await subscriptionService.AppendRevisionAsync(s.OrgId, s.CreatedByMembershipId, s.PlanCode,
            SaasSubscriptionStatus.Active, "renewal-settled-sandbox",
            x =>
            {
                x.CurrentPeriodStartUtc = anchor;
                x.CurrentPeriodEndUtc = SaasBillingIntervals.AddPeriod(anchor, interval);
                x.TrialEndsAtUtc = null;
                x.GraceEndsAtUtc = null;
                x.DunningAttempts = 0;
                x.ExternalRef = externalRef;
            }, ct);
        if (appended.IsFailure) return false;
        await RecordPaymentAsync(s.OrgId, null, appended.Value.SubscriptionId, providerPaymentId,
            SaasPaymentKind.Renewal, s.PriceAmount ?? 0m, s.Currency ?? "USD",
            SaasPaymentStatus.Succeeded, now, ct);
        await tx.CommitAsync(ct);
        await NotifyOwnerAsync(s.OrgId, s.CreatedByMembershipId, "billing-update", appended.Value.SubscriptionId, ct);
        return true;
    }

    private async Task RecordPaymentAsync(
        Guid orgId, Guid? checkoutId, Guid? subscriptionId, string? providerPaymentId,
        string kind, decimal amount, string currency, string status,
        DateTimeOffset occurredAtUtc, CancellationToken ct)
    {
        if (providerPaymentId is not null)
        {
            var existing = await payments.FindByProviderPaymentIdAsync(provider.Key, providerPaymentId, ct);
            if (existing is not null) return;
        }
        await payments.AddAsync(new SaasPaymentRecord
        {
            PaymentId = Guid.NewGuid(),
            OrgId = orgId,
            SubscriptionId = subscriptionId,
            CheckoutId = checkoutId,
            Provider = provider.Key,
            ProviderPaymentId = providerPaymentId,
            Kind = kind,
            Amount = amount,
            Currency = currency,
            Status = status,
            OccurredAtUtc = occurredAtUtc,
            CreatedAtUtc = clock.UtcNow
        }, ct);
        await uow.SaveChangesAsync(ct);
    }

    private async Task NotifyOwnerAsync(Guid orgId, Guid membershipId, string eventType, Guid subscriptionId, CancellationToken ct)
    {
        var member = await memberships.GetAsync(membershipId, ct);
        if (member is null) return;
        var result = await notifications.CreateAsync(orgId, member.UserId, eventType, "billing",
            "subscription", subscriptionId, null, membershipId, ct,
            dedupeKey: $"{eventType}:subscription:{subscriptionId:N}:{member.UserId:N}");
        if (result.IsSuccess) await uow.SaveChangesAsync(ct);
    }

    private async Task<Result<SaasPlanPrice>> ResolvePriceAsync(
        string planCode, string interval, string? currency, CancellationToken ct)
    {
        var rows = await prices.ListByPlanAsync(planCode, ct);
        // Deterministic pick: the newest effective row wins (CreatedAtUtc breaks
        // same-instant ties) so overlapping reads always resolve identically.
        var effective = rows.Where(p => p.Interval == interval
                && p.EffectiveFromUtc <= clock.UtcNow
                && (p.EffectiveToUtc == null || p.EffectiveToUtc > clock.UtcNow))
            .OrderByDescending(p => p.EffectiveFromUtc)
            .ThenByDescending(p => p.CreatedAtUtc)
            .ToList();
        if (effective.Count == 0)
            return Result<SaasPlanPrice>.Fail(Errors.Conflict(
                "No price is configured for this plan/interval; billing is unavailable until a platform operator publishes one."));
        if (!string.IsNullOrWhiteSpace(currency))
        {
            var match = effective.FirstOrDefault(p => string.Equals(p.Currency, currency, StringComparison.OrdinalIgnoreCase));
            return match is null
                ? Result<SaasPlanPrice>.Fail(Errors.Validation($"No price in currency '{currency}'."))
                : Result<SaasPlanPrice>.Ok(match);
        }
        var currencies = effective.Select(p => p.Currency).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (currencies.Count > 1)
            return Result<SaasPlanPrice>.Fail(Errors.Validation(
                "Multiple currencies are configured; choose one explicitly."));
        return Result<SaasPlanPrice>.Ok(effective[0]);
    }

    private static CheckoutDetails ToDetails(SaasBillingIntent i, bool simulated) => new(
        i.CheckoutId, i.PlanCode, i.Interval, i.Currency, i.Amount, i.Status, i.Provider,
        simulated, i.CreatedAtUtc, i.CompletedAtUtc, i.FailureReason);
}
