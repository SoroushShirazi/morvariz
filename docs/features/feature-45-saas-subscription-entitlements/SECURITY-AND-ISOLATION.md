# Feature 45 — Security and Isolation

## 1. Tenant and ownership isolation

- Subscription, billing intents, payments and plan-change requests carry `OrgId` with
  fail-closed EF query filters; stores also filter explicitly and use
  `IgnoreQueryFilters` only for platform/administrative reads.
- Every org endpoint checks `ctx.OrgId == orgId`; cross-org ids are blind `not-found`.
- Platform endpoints take an explicit target `orgId` and never “switch” the caller’s
  tenant; the actor remains the operator’s own membership for audit.
- Integration test `CrossOrg_Commercial_Data_Is_Not_Visible` proves payments, revenue and
  subscriptions do not leak between organizations.

## 2. Platform operator boundary

`SaasPlatformAccess` resolves operators from configuration only:

- `Saas:Platform:AdminUserIds`
- `Saas:Platform:AdminEmails`
- `Saas:Platform:DevEmailDomain` — **test/development only**, must be empty in production
  (the E2E stack sets `lab.test`).

Organization ownership does **not** grant the vendor plane: the implementation checks the
resolved operator identity, not `ctx.Has("platform.admin")` (which owner bypass would
make true). Tenant administrators cannot grant themselves the operator plane through role
management.

Platform-only operations: plan/status changes, commercial overrides, tenant
suspend/reactivate, price publishing, plan-change decisions, revenue, billing-event
inbox. Organization operations: provisioning, checkout, cancel/resume, reading own data.

A vendor operator needs no membership in the target tenant: true platform routes
(`POST /platform/saas/tenants/{orgId}/suspend|reactivate|subscription|overrides`)
take an explicit target and audit under it. The legacy org-scoped suspend/reactivate and
override endpoints remain operator-gated for the caller’s own tenant.

## 3. Entitlement and quota safety

- Entitlements are evaluated live (no cache); revocation/expiry applies on the next
  request. No stale cache can preserve access.
- Commercial access never replaces authorization: permissions are still required.
- Quota checks and the create operation are inside a serializable transaction plus a
  transaction-owned `sp_getapplock` per organization; acquisition is fail-closed (a
  negative return code throws instead of proceeding unserialized). Driver: six parallel
  branch creations against limit 1 → exactly one success.
- Limits cannot be supplied by the client; they come from the subscription snapshot.
- Existing data is never deleted on downgrade, cancellation or expiry.

## 4. Billing and webhook security

- Webhook verification: HMAC-SHA256 over the raw body, constant-time comparison. Missing or
  invalid signature → `validation`; nothing is processed.
- Provider event ids are unique; replays/duplicates are ignored before any side effect.
- Provider payment ids are unique; duplicate settlement is prevented.
- The body is capped at 64 KB: the endpoint sets `IHttpMaxRequestBodySizeFeature` to
  64 KB when the host allows it, rejects a larger `Content-Length`, and re-checks the
  buffered length — chunked/lengthless bodies cannot bypass the cap.
- Event inbox stores only provider, event id/type, SHA-256 payload hash, status, timestamps
  and error — never the raw payload, card data or secrets.
- The browser return URL is never trusted; only verified server events activate a
  subscription.
- Checkout requires a configured provider secret; otherwise the API returns an honest
  dependency error.
- Sandbox completion is disabled unless explicitly enabled **and** the provider is the
  sandbox adapter; it emits a signed event through the same verified path.

## 5. Financial privacy

- No card numbers, CVV, bank data or provider credentials are stored or logged.
- No real payment network is contacted. Payments are sandbox records; amounts are
  `decimal(18,4)` and per currency.
- Revenue output is labelled contracted/collected, never recognized revenue.

## 6. Audit

Subscription changes, plan actions, price publication, overrides, tenant
suspend/reactivate/provision, checkout start/completion and exports are written through
the existing audit writer with actor and target. Webhook processing additionally leaves
the provider-event inbox record.

## 7. Negative tests (executed)

`tests/DentalLab.IntegrationTests/SaasBillingTests.cs`:

1. Invalid webhook signature → `validation`, subscription stays `Draft`.
2. Replayed checkout completion → success returned, no duplicate revision/payment.
3. Non-operator `ChangeAsync`/`ChangeForOrgAsync` → `forbidden`.
4. Non-operator plan approval/decision → `forbidden`.
5. Non-operator platform overview/detail/prices → `forbidden`.
6. Non-operator override set/clear, tenant suspend/reactivate → `forbidden`.
7. Quota limit blocks second branch/seat → `conflict`; reactivation at limit → `conflict`.
8. Six concurrent branch creations with limit 1 → exactly one success.
9. Cross-org billing/payments/revenue isolation; platform operator acts on foreign tenant.
10. Trial/grace expiry → entitlements denied with explicit codes (`trial-expired`,
    `grace-expired`); `Draft` denied; missing timestamps fail closed.
11. Failed checkout completes on retry; duplicate pending checkouts activate once.
12. Branch creation without numeric limit requires `enterprise.branches`; explicit limit
    governs instead.
13. Suspended tenant skips approved period-end plan changes.

## 8. Remaining risks

- The sandbox adapter is not a live payment integration; production requires a real
  adapter, idempotency at the provider, TLS webhook endpoints and secret rotation.
- The dev operator e-mail domain is configuration; it must be empty in production. This is
  called out in README/KNOWN-LIMITATIONS.
- No webhook rate limiting (signature is mandatory, body capped). A public deployment should
  add edge rate limiting.
- Publishing a price auto-closes the previous open window for the same
  (plan, interval, currency); concurrent publishes serialize on the price-book read.
- Billing-intent/payment tables have no retention policy yet.
- Organization owners still hold `saas.manage` for provisioning/cancellation (not plan
  changes, overrides, or the vendor plane).
