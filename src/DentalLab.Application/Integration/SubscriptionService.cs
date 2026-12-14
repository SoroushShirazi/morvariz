// Batch93: subscriptions (SSRF-guarded), deliveries (at-least-once bookkeeping,
// simulated dispatch, retry/backoff, dead-letter, replay), inbound callbacks.

using DentalLab.Application.Audit;
using DentalLab.Application.Dispatch.Ports;
using DentalLab.Application.Identity;
using DentalLab.Application.Identity.Ports;
using DentalLab.Application.Integration.Ports;
using DentalLab.Domain.Common;
using DentalLab.Domain.Integration;
using DentalLab.Domain.Organization;
using DentalLab.Domain.Saas;
using Microsoft.Extensions.Options;

namespace DentalLab.Application.Integration;

public sealed record SubscriptionDetails(
    Guid SubscriptionId, Guid PartnerId, string EventType, string SchemaVersion,
    string CallbackUrl, bool IsTestOnly, bool IsActive);

/// <summary>Creation result: the signing secret is shown exactly once and is
/// never returned again (hash-only storage).</summary>
public sealed record SubscriptionCreated(
    SubscriptionDetails Details, string SigningSecret, int SecretVersion);

public sealed class SubscriptionService(
    IPartnerStore partners,
    IWebhookSubscriptionStore subscriptions,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock,
    IOrganizationStore orgs,
    IOptions<PartnerWebhookOptions> options)
{
    private async Task<Result> EnsureWritableAsync(Guid orgId, CancellationToken ct)
    {
        var org = await orgs.GetAsync(orgId, ct);
        return org is null
            ? Result.Fail(Errors.NotFound("organization", orgId.ToString()))
            : org.Status != OrgStatus.Active
                ? Result.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."))
                : Result.Ok();
    }

    public async Task<Result<IReadOnlyList<SubscriptionDetails>>> ListForPartnerAsync(
        MembershipContext ctx, Guid partnerId, CancellationToken ct = default)
    {
        if (!ctx.Has("webhooks.manage") && !ctx.Has("partners.read"))
            return Result<IReadOnlyList<SubscriptionDetails>>.Fail(Errors.Forbidden());
        var app = await partners.GetAsync(partnerId, ct);
        if (app is null || app.OrgId != ctx.OrgId)
            return Result<IReadOnlyList<SubscriptionDetails>>.Fail(Errors.NotFound("partner", partnerId.ToString()));
        var rows = await subscriptions.ListForPartnerAsync(ctx.OrgId, partnerId, ct);
        return Result<IReadOnlyList<SubscriptionDetails>>.Ok(rows.Select(ToDetails).ToList());
    }

    public async Task<Result<SubscriptionCreated>> SubscribeAsync(
        MembershipContext ctx, Guid partnerId, string eventType, string callbackUrl, bool isTestOnly,
        CancellationToken ct = default)
    {
        if (!ctx.Has("webhooks.manage")) return Result<SubscriptionCreated>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<SubscriptionCreated>.Fail(writable.Error);
        var app = await partners.GetAsync(partnerId, ct);
        if (app is null || app.OrgId != ctx.OrgId)
            return Result<SubscriptionCreated>.Fail(Errors.NotFound("partner", partnerId.ToString()));
        if (app.Status != PartnerStatus.Approved)
            return Result<SubscriptionCreated>.Fail(Errors.Conflict("Subscriptions require an approved partner."));
        eventType = (eventType ?? string.Empty).Trim();
        if (!PartnerEventTypes.IsSupported(eventType))
            return Result<SubscriptionCreated>.Fail(Errors.Validation("Unknown event type."));
        var urlError = CallbackUrlValidator.Validate(callbackUrl, isTestOnly);
        if (urlError is not null)
            return Result<SubscriptionCreated>.Fail(Errors.Validation(urlError));
        // Fail closed: a live subscription without a configured signing master
        // secret could never be delivered. Test-only subscriptions simulate.
        var master = options.Value.MasterSecret();
        if (!isTestOnly && string.IsNullOrWhiteSpace(master))
            return Result<SubscriptionCreated>.Fail(Errors.DependencyUnavailable(
                "Webhook signing is not configured; live subscriptions are unavailable."));
        var row = new WebhookSubscription
        {
            SubscriptionId = Guid.NewGuid(),
            OrgId = ctx.OrgId,
            PartnerId = partnerId,
            EventType = eventType,
            SchemaVersion = PartnerEventTypes.SchemaVersion,
            CallbackUrl = callbackUrl.Trim(),
            IsTestOnly = isTestOnly,
            IsActive = true,
            SecretVersion = 1,
            SecretCreatedAtUtc = clock.UtcNow,
            CreatedByMembershipId = ctx.MembershipId,
            CreatedAtUtc = clock.UtcNow,
            UpdatedAtUtc = clock.UtcNow
        };
        // Derived per (subscription, version): nothing recoverable is stored.
        var (secret, _) = WebhookSigner.NewSecret(master ?? string.Empty, row.SubscriptionId, 1);
        await subscriptions.AddAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<SubscriptionCreated>.Fail(Errors.Conflict("Subscription changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "partner.subscribed",
            "subscription", row.SubscriptionId.ToString(), "success", detail: eventType, ct: ct);
        return Result<SubscriptionCreated>.Ok(new SubscriptionCreated(ToDetails(row), secret, row.SecretVersion));
    }

    /// <summary>Signing-secret rotation: issues a new secret and bumps the
    /// version in the same unit of work. The old secret stops working
    /// immediately; the new secret is shown exactly once.</summary>
    public async Task<Result<SubscriptionCreated>> RotateSecretAsync(
        MembershipContext ctx, Guid subscriptionId, CancellationToken ct = default)
    {
        if (!ctx.Has("webhooks.manage")) return Result<SubscriptionCreated>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<SubscriptionCreated>.Fail(writable.Error);
        var row = await subscriptions.GetAsync(subscriptionId, ct);
        if (row is null || row.OrgId != ctx.OrgId)
            return Result<SubscriptionCreated>.Fail(Errors.NotFound("subscription", subscriptionId.ToString()));
        var (secret, _) = WebhookSigner.NewSecret(
            options.Value.MasterSecret() ?? string.Empty, row.SubscriptionId, row.SecretVersion + 1);
        row.SecretVersion++;
        row.SecretCreatedAtUtc = clock.UtcNow;
        row.UpdatedAtUtc = clock.UtcNow;
        await subscriptions.UpdateAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<SubscriptionCreated>.Fail(Errors.Conflict("Subscription changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "partner.secret.rotated",
            "subscription", row.SubscriptionId.ToString(), "success",
            detail: $"v{row.SecretVersion}", ct: ct);
        return Result<SubscriptionCreated>.Ok(new SubscriptionCreated(ToDetails(row), secret, row.SecretVersion));
    }

    public async Task<Result<SubscriptionDetails>> SetActiveAsync(
        MembershipContext ctx, Guid subscriptionId, bool active, CancellationToken ct = default)
    {
        if (!ctx.Has("webhooks.manage")) return Result<SubscriptionDetails>.Fail(Errors.Forbidden());
        var writable = await EnsureWritableAsync(ctx.OrgId, ct);
        if (writable.IsFailure) return Result<SubscriptionDetails>.Fail(writable.Error);
        var row = await subscriptions.GetAsync(subscriptionId, ct);
        if (row is null || row.OrgId != ctx.OrgId)
            return Result<SubscriptionDetails>.Fail(Errors.NotFound("subscription", subscriptionId.ToString()));
        row.IsActive = active;
        row.UpdatedAtUtc = clock.UtcNow;
        await subscriptions.UpdateAsync(row, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<SubscriptionDetails>.Fail(Errors.Conflict("Subscription changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(),
            active ? "partner.subscription.activated" : "partner.subscription.deactivated",
            "subscription", row.SubscriptionId.ToString(), "success", ct: ct);
        return Result<SubscriptionDetails>.Ok(ToDetails(row));
    }

    private static SubscriptionDetails ToDetails(WebhookSubscription r) => new(
        r.SubscriptionId, r.PartnerId, r.EventType, r.SchemaVersion, r.CallbackUrl, r.IsTestOnly, r.IsActive);
}

public sealed record DeliveryDetails(
    Guid DeliveryId, Guid SubscriptionId, string EventId, string EventType, string Status,
    int AttemptCount, DateTimeOffset? NextAttemptUtc, string? LastError);

public sealed record DeliveryAttemptDetails(
    Guid AttemptId, int AttemptNumber, string Outcome, int? HttpStatus, long DurationMs,
    string? FailureCategory, string? Error, DateTimeOffset StartedAtUtc, DateTimeOffset? FinishedAtUtc);

public sealed record DeliveryDetail(
    DeliveryDetails Delivery, IReadOnlyList<DeliveryAttemptDetails> Attempts);

public sealed class DeliveryService(
    IWebhookSubscriptionStore subscriptions,
    IWebhookDeliveryStore deliveries,
    IWebhookDeliveryAttemptStore attempts,
    IWebhookDispatcher dispatcher,
    Saas.SaasEntitlementService entitlements,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock,
    IOrganizationStore orgs,
    IOptions<PartnerWebhookOptions> options)
{
    public const int MaxAttempts = 8;
    public static readonly TimeSpan MaxDelay = TimeSpan.FromMinutes(30);

    /// <summary>Fan-out: one delivery row per active subscription of the event.
    /// Same-UoW with the business change; duplicate business events replay to
    /// the existing row (idempotent, never a second business event). Orgs
    /// without the <c>api.access</c> entitlement fan out nothing.</summary>
    public async Task FanOutAsync(
        Guid orgId, string eventType, string eventId, string resourceRef, string payloadJson,
        CancellationToken ct = default)
    {
        if (!PartnerEventTypes.IsSupported(eventType)) return;
        var entitled = await entitlements.EvaluateAsync(orgId, SaasFeatureKeys.ApiAccess, ct);
        if (!entitled.Allowed) return;
        foreach (var sub in await subscriptions.ListForEventAsync(orgId, eventType, ct))
        {
            if (!sub.IsActive) continue;
            if (await deliveries.FindByEventAsync(orgId, sub.SubscriptionId, eventId, ct) is not null) continue;
            await deliveries.AddAsync(new WebhookDelivery
            {
                DeliveryId = Guid.NewGuid(),
                OrgId = orgId,
                SubscriptionId = sub.SubscriptionId,
                PartnerId = sub.PartnerId,
                EventId = eventId,
                EventType = eventType,
                SchemaVersion = sub.SchemaVersion,
                ResourceRef = resourceRef,
                PayloadJson = payloadJson,
                Status = DeliveryStatus.Pending,
                AttemptCount = 0,
                NextAttemptUtc = clock.UtcNow,
                CreatedAtUtc = clock.UtcNow,
                UpdatedAtUtc = clock.UtcNow
            }, ct);
        }
    }

    public async Task<Result<IReadOnlyList<DeliveryDetails>>> ListForSubscriptionAsync(
        MembershipContext ctx, Guid subscriptionId, CancellationToken ct = default)
    {
        if (!ctx.Has("webhooks.manage") && !ctx.Has("partners.read"))
            return Result<IReadOnlyList<DeliveryDetails>>.Fail(Errors.Forbidden());
        var sub = await subscriptions.GetAsync(subscriptionId, ct);
        if (sub is null || sub.OrgId != ctx.OrgId)
            return Result<IReadOnlyList<DeliveryDetails>>.Fail(Errors.NotFound("subscription", subscriptionId.ToString()));
        var rows = await deliveries.ListForSubscriptionAsync(ctx.OrgId, subscriptionId, 50, ct);
        return Result<IReadOnlyList<DeliveryDetails>>.Ok(rows.Select(ToDetails).ToList());
    }

    public async Task<Result<DeliveryDetail>> GetDetailAsync(
        MembershipContext ctx, Guid deliveryId, CancellationToken ct = default)
    {
        if (!ctx.Has("webhooks.manage") && !ctx.Has("partners.read"))
            return Result<DeliveryDetail>.Fail(Errors.Forbidden());
        var d = await deliveries.GetAsync(deliveryId, ct);
        if (d is null || d.OrgId != ctx.OrgId)
            return Result<DeliveryDetail>.Fail(Errors.NotFound("delivery", deliveryId.ToString()));
        var rows = await attempts.ListForDeliveryAsync(ctx.OrgId, deliveryId, 100, ct);
        return Result<DeliveryDetail>.Ok(new DeliveryDetail(ToDetails(d),
            rows.Select(a => new DeliveryAttemptDetails(a.AttemptId, a.AttemptNumber, a.Outcome,
                a.HttpStatus, a.DurationMs, a.FailureCategory, a.Error,
                a.StartedAtUtc, a.FinishedAtUtc)).ToList()));
    }

    /// <summary>Processes due deliveries (manual endpoint + worker share it).
    /// Test-only subscriptions simulate (no network, ever); live subscriptions
    /// are dispatched for real with HMAC signing. Attempt history is appended
    /// for every attempt and never rewritten.</summary>
    public async Task<Result<int>> ProcessDueAsync(Guid orgId, int cap, CancellationToken ct = default)
    {
        var due = await deliveries.ListDueAsync(orgId, Math.Clamp(cap, 1, 100), ct);
        var now = clock.UtcNow;
        var processed = 0;
        foreach (var d in due.Where(d => d.Status is DeliveryStatus.Pending or DeliveryStatus.Failed
            && (d.NextAttemptUtc == null || d.NextAttemptUtc <= now)))
        {
            ct.ThrowIfCancellationRequested();
            if (await ProcessOneAsync(d, now, ct)) processed++;
        }
        return Result<int>.Ok(processed);
    }

    /// <summary>Worker entry point: due deliveries across tenants. Each row is
    /// claimed via its RowVersion so concurrent workers cannot double-process.</summary>
    public async Task<Result<int>> ProcessDueGlobalAsync(int cap, CancellationToken ct = default)
    {
        var due = await deliveries.ListDueAcrossOrgsAsync(Math.Clamp(cap, 1, 500), ct);
        var now = clock.UtcNow;
        var processed = 0;
        foreach (var d in due.Where(d => d.Status is DeliveryStatus.Pending or DeliveryStatus.Failed
            && (d.NextAttemptUtc == null || d.NextAttemptUtc <= now)))
        {
            ct.ThrowIfCancellationRequested();
            if (await ProcessOneAsync(d, now, ct)) processed++;
        }
        return Result<int>.Ok(processed);
    }

    private async Task<bool> ProcessOneAsync(WebhookDelivery d, DateTimeOffset now, CancellationToken ct)
    {
        // Claim first: a concurrent worker loses the RowVersion race and skips.
        d.Status = DeliveryStatus.Processing;
        await deliveries.UpdateAsync(d, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { return false; }

        var sub = await subscriptions.GetAsync(d.SubscriptionId, ct);
        if (sub is null || sub.OrgId != d.OrgId || !sub.IsActive)
        {
            await FailAsync(d, "disabled", "Subscription is missing or inactive.", now, recordAttempt: false, ct);
            return true;
        }

        if (sub.IsTestOnly)
        {
            d.AttemptCount++;
            d.Status = DeliveryStatus.DeliveredSimulated;
            d.LastError = null;
            d.NextAttemptUtc = null;
            d.UpdatedAtUtc = now;
            await deliveries.UpdateAsync(d, ct);
            await attempts.AddAsync(new WebhookDeliveryAttempt
            {
                AttemptId = Guid.NewGuid(),
                DeliveryId = d.DeliveryId,
                OrgId = d.OrgId,
                AttemptNumber = d.AttemptCount,
                Outcome = AttemptOutcomes.Simulated,
                StartedAtUtc = now,
                FinishedAtUtc = now
            }, ct);
            try { await uow.SaveChangesAsync(ct); }
            catch (ConcurrencyConflictException) { return false; }
            return true;
        }

        // Live delivery requires the derived signing secret. Without a
        // configured master secret nothing can be signed: fail with a clear
        // configuration error (a replay after configuration recovers it).
        var master = options.Value.MasterSecret();
        if (string.IsNullOrWhiteSpace(master))
        {
            await FailAsync(d, "disabled", "Webhook signing is not configured.", now, recordAttempt: true, ct);
            return true;
        }

        var secret = WebhookSigner.NewSecret(master, d.SubscriptionId, sub.SecretVersion).Raw;
        var outcome = await dispatcher.DispatchAsync(new WebhookDispatchRequest(
            d.OrgId, d.SubscriptionId, d.EventId, d.EventType, d.SchemaVersion, d.ResourceRef,
            d.PayloadJson, sub.CallbackUrl, secret, sub.SecretVersion, now), ct);
        if (outcome.Delivered)
        {
            d.AttemptCount++;
            d.Status = DeliveryStatus.Delivered;
            d.LastError = null;
            d.NextAttemptUtc = null;
            d.UpdatedAtUtc = now;
            await deliveries.UpdateAsync(d, ct);
            await attempts.AddAsync(new WebhookDeliveryAttempt
            {
                AttemptId = Guid.NewGuid(),
                DeliveryId = d.DeliveryId,
                OrgId = d.OrgId,
                AttemptNumber = d.AttemptCount,
                Outcome = AttemptOutcomes.Delivered,
                HttpStatus = outcome.HttpStatus,
                DurationMs = outcome.DurationMs,
                StartedAtUtc = now,
                FinishedAtUtc = clock.UtcNow
            }, ct);
            try { await uow.SaveChangesAsync(ct); }
            catch (ConcurrencyConflictException) { return false; }
            return true;
        }

        var retryable = WebhookFailureCategories.IsRetryable(outcome.FailureCategory ?? string.Empty, outcome.HttpStatus);
        await FailAsync(d, outcome.FailureCategory ?? WebhookFailureCategories.InvalidResponse,
            outcome.Error ?? "Delivery failed.", now, recordAttempt: true, ct, forceDeadLetter: !retryable);
        return true;
    }

    private async Task FailAsync(
        WebhookDelivery d, string category, string error, DateTimeOffset now,
        bool recordAttempt, CancellationToken ct, bool forceDeadLetter = false)
    {
        d.AttemptCount++;
        d.LastError = error.Length > 500 ? error[..500] : error;
        if (forceDeadLetter || d.AttemptCount >= MaxAttempts)
        {
            d.Status = DeliveryStatus.DeadLetter;
            d.NextAttemptUtc = null;
        }
        else
        {
            d.Status = DeliveryStatus.Failed;
            d.NextAttemptUtc = now.Add(DeliveryBackoff.Compute(d.AttemptCount, MaxDelay));
        }
        d.UpdatedAtUtc = now;
        await deliveries.UpdateAsync(d, ct);
        if (recordAttempt)
            await attempts.AddAsync(new WebhookDeliveryAttempt
            {
                AttemptId = Guid.NewGuid(),
                DeliveryId = d.DeliveryId,
                OrgId = d.OrgId,
                AttemptNumber = d.AttemptCount,
                Outcome = AttemptOutcomes.Failed,
                FailureCategory = category,
                Error = d.LastError,
                StartedAtUtc = now,
                FinishedAtUtc = clock.UtcNow
            }, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException) { /* lost race; attempt history stays consistent */ }
    }

    public async Task<Result<DeliveryDetails>> MarkFailedAsync(
        Guid orgId, Guid deliveryId, string error, CancellationToken ct = default)
    {
        var d = await deliveries.GetAsync(deliveryId, ct);
        if (d is null || d.OrgId != orgId)
            return Result<DeliveryDetails>.Fail(Errors.NotFound("delivery", deliveryId.ToString()));
        d.AttemptCount++;
        d.LastError = error.Length > 500 ? error[..500] : error;
        if (d.AttemptCount >= MaxAttempts)
        {
            d.Status = DeliveryStatus.DeadLetter;
            d.NextAttemptUtc = null;
        }
        else
        {
            d.Status = DeliveryStatus.Failed;
            d.NextAttemptUtc = clock.UtcNow.Add(DeliveryBackoff.Compute(d.AttemptCount, MaxDelay));
        }
        d.UpdatedAtUtc = clock.UtcNow;
        await deliveries.UpdateAsync(d, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<DeliveryDetails>.Fail(Errors.Conflict("Delivery changed concurrently; refresh and retry.")); }
        return Result<DeliveryDetails>.Ok(ToDetails(d));
    }

    /// <summary>Manual replay: resets to Pending with the ORIGINAL event
    /// identity. Never generates a new business event.</summary>
    public async Task<Result<DeliveryDetails>> ReplayAsync(
        MembershipContext ctx, Guid deliveryId, CancellationToken ct = default)
    {
        if (!ctx.Has("webhooks.manage")) return Result<DeliveryDetails>.Fail(Errors.Forbidden());
        var org = await orgs.GetAsync(ctx.OrgId, ct);
        if (org is null) return Result<DeliveryDetails>.Fail(Errors.NotFound("organization", ctx.OrgId.ToString()));
        if (org.Status != OrgStatus.Active)
            return Result<DeliveryDetails>.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."));
        var d = await deliveries.GetAsync(deliveryId, ct);
        if (d is null || d.OrgId != ctx.OrgId)
            return Result<DeliveryDetails>.Fail(Errors.NotFound("delivery", deliveryId.ToString()));
        d.Status = DeliveryStatus.Pending;
        d.AttemptCount = 0;
        d.LastError = null;
        d.NextAttemptUtc = clock.UtcNow;
        d.UpdatedAtUtc = clock.UtcNow;
        await deliveries.UpdateAsync(d, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<DeliveryDetails>.Fail(Errors.Conflict("Delivery changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(ctx.OrgId, "membership", ctx.MembershipId.ToString(), "partner.delivery.replayed",
            "delivery", d.DeliveryId.ToString(), "success", detail: d.EventId, ct: ct);
        return Result<DeliveryDetails>.Ok(ToDetails(d));
    }

    private static DeliveryDetails ToDetails(WebhookDelivery d) => new(
        d.DeliveryId, d.SubscriptionId, d.EventId, d.EventType, d.Status,
        d.AttemptCount, d.NextAttemptUtc, d.LastError);
}

public sealed class CallbackService(
    IPartnerStore partners,
    IShipmentStore shipments,
    IPartnerCallbackStore callbacks,
    IAuditWriter audit,
    IUnitOfWork uow,
    IClock clock,
    IOrganizationStore orgs)
{
    /// <summary>Inbound tracking references. Validated partner + idempotency +
    /// schema; records the reference as operator-style metadata with partner
    /// attribution. Never transitions shipment status.</summary>
    public async Task<Result<string>> RecordTrackingAsync(
        PartnerContext pctx, IMembershipStore memberships,
        string shipmentNumber, string trackingRef, string idempotencyKey,
        CancellationToken ct = default)
    {
        var org = await orgs.GetAsync(pctx.OrgId, ct);
        if (org is null) return Result<string>.Fail(Errors.NotFound("organization", pctx.OrgId.ToString()));
        if (org.Status != OrgStatus.Active)
            return Result<string>.Fail(Errors.Forbidden("This organization is suspended; writes are blocked."));
        shipmentNumber = (shipmentNumber ?? string.Empty).Trim();
        trackingRef = (trackingRef ?? string.Empty).Trim();
        idempotencyKey = (idempotencyKey ?? string.Empty).Trim();
        if (shipmentNumber.Length is < 1 or > 64)
            return Result<string>.Fail(Errors.Validation("Shipment reference is required (1-64 characters)."));
        if (trackingRef.Length is < 1 or > 100)
            return Result<string>.Fail(Errors.Validation("Tracking reference is required (1-100 characters)."));
        if (idempotencyKey.Length is < 8 or > 100)
            return Result<string>.Fail(Errors.Validation("Idempotency key is required (8-100 characters)."));
        if (await callbacks.FindByKeyAsync(pctx.OrgId, pctx.PartnerId, idempotencyKey, ct) is { } dup)
            return Result<string>.Ok(dup.Action ?? "duplicate");
        var shipment = await shipments.FindByNumberAsync(pctx.OrgId, shipmentNumber, ct);
        if (shipment is null)
        {
            await callbacks.AddAsync(new PartnerCallbackLog
            {
                CallbackId = Guid.NewGuid(),
                OrgId = pctx.OrgId,
                PartnerId = pctx.PartnerId,
                Kind = "shipment-tracking",
                IdempotencyKey = idempotencyKey,
                ValidationResult = "rejected:unknown-shipment",
                CreatedByMembershipId = Guid.Empty,
                CreatedAtUtc = clock.UtcNow
            }, ct);
            try { await uow.SaveChangesAsync(ct); } catch (ConcurrencyConflictException) { }
            return Result<string>.Fail(Errors.NotFound("shipment", shipmentNumber));
        }
        if (shipment.Status is not Domain.Dispatch.ShipmentStatus.HandedOver)
        {
            await callbacks.AddAsync(new PartnerCallbackLog
            {
                CallbackId = Guid.NewGuid(),
                OrgId = pctx.OrgId,
                PartnerId = pctx.PartnerId,
                Kind = "shipment-tracking",
                IdempotencyKey = idempotencyKey,
                ValidationResult = "rejected:bad-state",
                CreatedByMembershipId = Guid.Empty,
                CreatedAtUtc = clock.UtcNow
            }, ct);
            try { await uow.SaveChangesAsync(ct); } catch (ConcurrencyConflictException) { }
            return Result<string>.Fail(Errors.Conflict("Tracking references record only on handed-over shipments."));
        }
        shipment.TrackingRef = trackingRef;
        await shipments.UpdateAsync(shipment, ct);
        await callbacks.AddAsync(new PartnerCallbackLog
        {
            CallbackId = Guid.NewGuid(),
            OrgId = pctx.OrgId,
            PartnerId = pctx.PartnerId,
            Kind = "shipment-tracking",
            IdempotencyKey = idempotencyKey,
            ValidationResult = "accepted",
            Action = $"tracking-recorded:{shipment.ShipmentId:N}",
            CreatedByMembershipId = Guid.Empty,
            CreatedAtUtc = clock.UtcNow
        }, ct);
        try { await uow.SaveChangesAsync(ct); }
        catch (ConcurrencyConflictException)
        { return Result<string>.Fail(Errors.Conflict("Shipment changed concurrently; refresh and retry.")); }
        await audit.WriteAsync(pctx.OrgId, "partner", pctx.PartnerId.ToString(), "partner.callback.tracking",
            "shipment", shipment.ShipmentId.ToString(), "success", detail: trackingRef, ct: ct);
        _ = memberships;
        return Result<string>.Ok($"tracking-recorded:{shipment.ShipmentId:N}");
    }
}
