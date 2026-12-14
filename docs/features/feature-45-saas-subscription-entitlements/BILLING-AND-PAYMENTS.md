# Feature 45 — Billing and Payments

## 1. Provider boundary

`IBillingProvider` (Application):

- `Key`
- `CreateCheckoutAsync(BillingCheckoutRequest) → BillingCheckoutSession`
- `VerifyAndParseAsync(rawBody, signature) → BillingWebhookEvent`

Only **SandboxBillingProvider** ships. It signs the raw body with
HMAC-SHA256(secret) and verifies with `CryptographicOperations.FixedTimeEquals`.
No real payment network, card data, token or provider credential is stored. A live
provider requires a new adapter and credentials (documented blocker, not simulated as
live).

Checkout is unavailable (honest `dependency-unavailable`) when the configured provider is
not the shipped adapter, the webhook secret is empty, or the provider rejects the session.

## 2. Checkout sequence

```
POST /orgs/{id}/saas/billing/checkout { planCode, interval, currency }
  → org active? operator-independent but `saas.manage` required
  → no usable subscription
  → effective price exists (else conflict: “no price configured”)
  → provider checkout session
  → BillingIntent(Pending) stored
  → 200 { checkoutId, amount, currency, simulated }

Provider event → POST /api/v1/saas/billing/webhook
X-Billing-Signature: <hex hmac>
  → verify signature (invalid = validation, nothing changes)
  → claim provider event id (unique; replay ignored)
  → checkout.completed:
       append Trialing (trialDays > 0) or Active
       snapshot price/currency/interval/period/limits/providerRef
       Payment(Succeeded)        (deduped by provider payment id)
       in-app `billing-update` notification + audit
```

The frontend additionally exposes a **sandbox completion** action that only builds a
signed event and feeds it through the same webhook service. It is disabled unless
`Saas:Billing:AllowSandboxCompletion=true` **and** the provider is sandbox. It is a test
transport, not a state shortcut.

> Real payments were **not** performed or verified. Any live-provider behaviour remains
> an external integration task.

## 3. Payment states and money records

- Intent: `Pending → Completed | Failed | Expired`.
- Payment: `Pending | Succeeded | Failed | Refunded` (only `Succeeded` rows are created by
  verified events in this implementation; refunds are not implemented).
- Payment kinds: `Subscription`, `Renewal`, `Proration`.
- Amounts are `decimal(18,4)`; arithmetic is decimal only. Currency is a 3-letter code;
  currencies are never mixed or converted.
- Provider payment ids are unique per provider (filtered unique index) and are the
  deduplication key for settlement.

Not implemented (out of canonical scope / impossible without jurisdiction/provider
rules): tax, invoices/PDF documents, refunds, partial payments, dunning payment retries
against a live gateway, reconciliation job.

## 4. Trials, grace and dunning

- Trial: `PlanPrice.TrialDays` is snapshotted; checkout produces `Trialing` with
  `TrialEndsAtUtc`. Entitlements remain available during the trial.
- Trial end: monitor moves to `PastDue` with `GraceEndsAtUtc = now + GraceDays`
  (sandbox test mode may auto-settle instead).
- Payment failure webhook: increments dunning attempts; at `MaxDunningAttempts`
  (default 3, configurable) the subscription is `Suspended`.
- Grace expiry: each due pass retries (extends grace) until the cap; then Suspended.
- Recovery (`payment.succeeded`): Active, new period, dunning reset, payment recorded.
- Cancellation: end-of-period → `CancellationPending` until period end, then `Cancelled`;
  immediate → `Cancelled` now. Resume reverses a pending cancellation before period end.
- No invented grace/retry values beyond configured price/system settings.

## 5. Proration

`SaasProration.Calculate(oldAmount, newAmount, periodStart, periodEnd, now)`:

```
remainingSeconds = clamp(periodEnd - now, 0, periodLength)
fraction         = remainingSeconds / periodLength
due              = round((newAmount - oldAmount) × fraction, 4, AwayFromZero)
```

- Upgrade → positive charge; downgrade → negative credit.
- Applied only on **immediate** approved changes. An immediate upgrade requires a
  settled proration; without a live provider and outside explicit sandbox auto-settle,
  the approval is blocked with `dependency-unavailable` (no unpaid capability grant).
- Period-end changes apply when the period ends; upgrades wait for the renewal
  settlement, downgrades carry no charge.
- Tests cover numeric results, zero/out-of-period, rounding, month-end and leap year.

## 6. Renewal and monitor

`SaasBillingMonitor` (BackgroundService) calls `ApplyDueAsync` (approved period-end
plan changes) **before** `ProcessDueAsync` (renewals/trials/grace), so an approved
change is applied instead of renewing the old plan. It is idempotent: a transition
changes status/dates, so the next pass does not repeat it. `ApplyDueAsync` requires an
`Active` subscription whose plan still matches the request; downgrades carry no charge.
Renewal periods anchor on the old period end with a `ren:{subscription}:{ticks}` marker.
Duplicate jobs/events cannot duplicate payments because of provider-id dedupe plus
`ExternalRef` convergence (`checkout:`, `fail:`, `pay:`, `ren:`, `plan-change:`).
`AutoSettleRenewals` is a **test/demo flag** and must be false wherever a real provider
is used.

Failure handling: the webhook claim and business effects share one transaction — a
failed `AppendRevisionAsync` throws and rolls everything back, so provider redelivery
replays from a clean state. Unknown event types are marked `Ignored`, never retried
forever. A failed checkout may still complete on a later success event; two concurrent
pending checkouts cannot double-activate (the loser is failed, the winner converges on
its `ExternalRef`). `payment.succeeded` never reopens `Cancelled`/`Expired` and never
extends a period twice for one charge.

## 7. Revenue reporting

`SaasRevenueService`:

- **Contracted monthly** = current usable subscription snapshot normalized to monthly
  (`Yearly ÷ 12`), grouped by currency.
- **Collected** = sum of `Succeeded` payment rows, grouped by currency.
- Also returns counts by status. Note explicitly states: contracted value is **not
  recognized revenue**; currencies are separate; no conversion.
- Organization scope: only its own snapshot/payments. Platform scope: configured operator
  only.

## 8. Audit events

`billing.checkout-started`, `billing.checkout-completed`, `subscription.changed`,
`plan-change.requested|approved|rejected|applied|cancelled`,
`platform.price-published`, `entitlement.override-set|cleared`,
`tenant.suspended|reactivated|provisioned`. Webhook events themselves are recorded in the
billing-event inbox with payload hash (never the raw payload).
