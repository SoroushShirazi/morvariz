# Feature 45 — Architecture

## 1. Ownership and domain

```
Organization (authoritative tenant, org schema)
   └── TenantRegistry (saas schema, OrgId = tenant)
   └── SaasSubscription revisions (append-only; terms snapshot per revision)
   └── SaasPlanChangeRequest
   └── SaasBillingIntent → SaasPaymentRecord
   └── SaasBillingEvent (provider inbox, global, no tenant data)
   └── TenantEntitlementOverride
SaasPlanPrice (global price book, published by platform operators)
```

A subscription is organization-level; there is exactly one billing actor (the requesting
or scheduling membership) and one current revision per organization. History is never
mutated: every plan/status/payment-driven change appends `Revision = max + 1`.

## 2. Plan, price and versioning

- Code-defined plan catalog keeps **feature composition** (starter/growth/enterprise).
- Commercial terms live in `saas.PlanPrices` rows: plan, interval, currency, amount,
  trial days, grace days, member/branch/storage limits, effective-from/to.
- Publishing creates an immutable row; a later row with a newer effective instant wins.
  Existing subscriptions keep their snapshot; only new purchases/approved changes read
  the new row.
- Subscription revisions snapshot amount, currency, interval, trial end, period, grace
  days, limits and provider reference. Editing the catalog or price book cannot rewrite
  an existing contract.

## 3. Lifecycle

```
Draft ──checkout──► PendingActivation ──verified checkout.completed──► Trialing
                                                     │                   │ (no trial)
                                                     └──────────────────► Active
Trialing ──trial end──► PastDue(grace) ──paid──► Active
Active ──renewal unpaid──► PastDue(grace) ──paid──► Active
PastDue ──grace end, retries remain──► PastDue(next grace)
PastDue ──dunning cap / grace end──► Suspended
Active/Trialing ──cancel end-of-period──► CancellationPending ──period end──► Cancelled
Any usable ──immediate cancel──► Cancelled
Suspended ──payment/recovery──► Active
Cancelled/Expired ──new checkout──► Trialing/Active
```

Validation lives in one transition table (`SaasSubscriptionService.Allows`); generic
status updates are not exposed. Billing/monitor paths use the same append method as
operator changes, with their own authority checks.

## 4. Entitlement evaluation

```
override (tenant, unexpired)                    → allow/deny  (platform-set only)
   ↓
subscription status gate
   Trialing (before end)        → continue
   Active                       → continue
   PastDue (before grace end)   → continue
   CancellationPending (before period end) → continue
   PendingActivation / other    → deny (subscription-inactive)
Trial ended                     → deny (trial-expired)
Grace ended                     → deny (grace-expired)
   ↓
plan feature list                → entitled / not-in-plan
no subscription or Draft         → legacy grandfather (allowed, reason recorded)
```

The evaluator is stateless (no cache), so revocation/expiry cannot be masked by stale
results. Every denial carries a stable code plus a human reason. Authorization remains
separate: a feature entitlement never replaces a permission.

Enforced feature/limit integrations:

| Capability | Gate |
|---|---|
| Partner API (`api.access`) | entitlement (pre-existing) |
| Member invitation | seat quota (`members.active`, active + pending) |
| Branch creation | branch quota (`branches.total`) |
| Storage | measured and displayed; not hard-enforced (see limitations) |
| Plan changes | platform approval workflow |
| Commercial overrides, suspension, reactivation | platform operator only |

## 5. Quota enforcement (concurrency-safe)

```
GuardAsync(orgId, meter, increment, action):
  quick decision (no limit → run action, legacy/unlimited fast path)
  BEGIN TRANSACTION (Serializable)
  sp_getapplock @Resource='saas-quota:{orgId}' @LockOwner='Transaction'
  re-count current usage + increment vs snapshot limit
  denied → rollback/return conflict
  allowed → run create + SaveChanges
  COMMIT (lock released)
```

The lock is per organization and transaction-owned, so a crash/rollback releases it.
Counting rules are stable API: active members + pending invitations for seats; all branch
rows for branches; stored asset bytes for storage.

## 6. Billing and webhook flow

```
UI/API StartCheckout
  → validate plan, effective price, org status, no usable subscription
  → provider.CreateCheckout (sandbox: deterministic session)
  → BillingIntent(Pending) persisted
  → returns checkoutId (no activation)

Provider (sandbox endpoint or real provider)
  → POST /api/v1/saas/billing/webhook with raw body + HMAC header
  → provider verifies signature (constant time)
  → event claimed by (provider, providerEventId) unique key
  → dispatch inside one transaction:
       checkout.completed → snapshot terms → append Active/Trialing revision
                            + Payment(Succeeded) + notification + audit
       payment.failed     → intent Failed; PastDue+grace or Suspended at cap
       payment.succeeded  → extend period; Active; payment recorded (deduped)
       subscription.canceled → CancellationPending/Cancelled
  → event marked Processed; failed processing keeps the row retryable
```

The browser return URL is never an activation signal. Duplicate/replayed events are
ignored by provider event id; duplicate payments are deduped by provider payment id
(unique index backstop). No card data or provider secret is stored or returned.

## 7. Background monitor

`SaasBillingMonitor` (existing `BackgroundService` pattern) runs every
`Saas:Billing:MonitorIntervalSeconds` (30–3600, default 300, 20s initial delay).
Each pass applies approved period-end plan changes **first**, then advances billing
states, so an approved change wins over renewing the old plan:

- approved period-end change due → applied (only for `Active` tenants whose plan still
  matches; upgrades settle only in explicit sandbox auto-settle mode)
- trial ended → PastDue (grace) or sandbox auto-settle (test mode)
- active period ended → cancellation, PastDue, or sandbox renewal
- past-due grace ended → retry (extend grace) until dunning cap → Suspended
- cancellation-pending period ended → Cancelled

Each transition appends a revision and advances dates, so a repeated pass is a no-op.
Monitor advances count only on success. No critical transition depends on a user
visiting the app.

## 8. Boundaries

| Feature | Boundary |
|---|---|
| 42 Commercial intelligence | Pricing/margin analytics unchanged; this feature provides subscription source data only |
| 43 Multi-branch | Branch creation is quota-guarded (+ `enterprise.branches` entitlement check pending — see limitations); branch administration remains Feature 43 |
| 44 BI | Report execution/scheduling remains Feature 44; no duplicate analytics |
| 46 Partner API | `api.access` gate retained; no new integration platform |
| 47 Audit/Governance | Uses the existing `IAuditWriter`; no parallel audit store. Vendor actions are audited under the target tenant |
| 48 Identity | Uses existing memberships/permissions; operator plane is config-based, not a new identity system. Seat quota covers invite/accept/reactivate |
| 49/50 Ops/Release | Monitor logs and failures follow existing host/observability conventions |

## 9. Freshness

Entitlements and quotas are evaluated live (no cache). Revenue is a read of current
price snapshots and succeeded payment rows; it is not a materialized ledger and is
labelled as contracted/collected, never recognized revenue.
