# Feature 45 — Entitlements and Quotas

## 1. Feature keys

`SaasFeatureKeys`: `studio`, `asset.library`, `studio.3d.advanced`, `enterprise.branches`,
`inventory.multiwarehouse`, `analytics.advanced`, `connectors.cadcam`, `api.access`,
`webhooks`, `quality`, `workforce`, `reporting.advanced`.

Unknown keys return `{allowed:false, code:"unknown-feature"}`.

## 2. Evaluation result

`EntitlementEvaluation { featureKey, allowed, source, reason, code }`

Sources: `override`, `legacy`, `plan`, `trial`, `grace`, `cancellation-pending`,
`subscription`.

Codes: `entitled`, `override-allow`, `override-deny`, `legacy`, `not-in-plan`,
`trial-expired`, `grace-expired`, `subscription-inactive`, `unknown-plan`,
`unknown-feature`.

These codes let the UI explain a denial without exposing billing details.

## 3. Precedence

1. **Subscription status gate** (fail-closed; see table). Overrides never resurrect a
   suspended/cancelled/expired tenant.
2. **Active tenant override** (platform operator only) — widens or narrows the feature
   set within a usable subscription; reason and optional expiry.
3. **Plan feature composition** (code-defined).
4. **Legacy grandfather** when no subscription exists. `Draft` is **not** legacy: a
   provisioned-but-unpurchased tenant is denied until checkout activates it.

No lower-priority source can bypass a denial from a higher one. Overrides are explicit,
audited (`entitlement.override-set/cleared`) and expire automatically.

| Status | Entitled? | Code when denied |
|---|---|---|
| none / Draft | yes (legacy) | — |
| PendingActivation | no | subscription-inactive |
| Trialing before `TrialEndsAtUtc` | yes | trial-expired after |
| Active | yes | — |
| PastDue before `GraceEndsAtUtc` | yes | grace-expired after |
| CancellationPending before period end | yes | subscription-inactive after |
| Suspended | no | subscription-inactive |
| Cancelled / Expired | no | subscription-inactive |

Entitlement is **commercial access**, never authorization: the caller still needs the
permission for the operation.

## 4. Limits and counting rules

Limits come from the current subscription revision, snapshotted from the price row:

| Meter key | Unit | Counting rule | Enforcement |
|---|---|---|---|
| `members.active` | seats | active memberships + **pending unexpired** invitations, each once | Invitation creation **and reactivation** (block); acceptance re-checked (0 increment) |
| `branches.total` | branches | all branch rows (inactive included) | Branch creation (block) |
| `storage.used-bytes` | bytes | stored asset bytes (`IUsageProbe`) | Reported; not hard-enforced |

No limit = unlimited. `Draft`/missing-row handling: a missing subscription keeps legacy
access; `Draft` is denied (fail-closed, not a free tier). A subscription that is not
usable (trial/grace ended, suspended…) denies quota operations with
`subscription-inactive`. Missing governing timestamps (`TrialEndsAtUtc`,
`CurrentPeriodEndUtc`) are treated as expired, never as forever-valid. Expired
invitations never consume seats.

## 5. Concurrency

`SaasQuotaService.GuardAsync` opens a `Serializable` transaction, takes
`sp_getapplock @Resource='saas-quota:{orgId}', @LockOwner='Transaction'`, re-counts, then
runs the create and commits. Lock acquisition is fail-closed: a negative return code
throws instead of proceeding unserialized. Concurrent requests for the same organization
serialize; the integration test fires six simultaneous branch creations against a limit
of one and asserts exactly one success.

Limits are checked **server-side**; frontend counters are presentation only.

## 6. Usage visibility

- `GET /orgs/{id}/saas/usage` returns the existing live meters with unit, window, source
  and counting rule.
- `GET /orgs/{id}/saas/quota` returns subscription status, gate reason and per-meter
  current/limit/remaining/status (`ok|approaching|limit-reached|unlimited|inactive`).
- The UI merges them: a meter without quota data is shown without a limit (never as zero
  remaining); an inactive subscription says so explicitly.

## 7. Data after downgrade/expiry

Entitlements gate **new commercial operations** and reported feature availability.
Existing records remain readable; cancellation and downgrade never delete data. The
quota guard only blocks creation at the limit; it does not remove branches, members or
files. No background cleanup runs on subscription state.

## 8. Cache

There is deliberately **no entitlement cache** in this implementation. Evaluation reads
the latest subscription revision and overrides from indexed tables. This avoids stale
entitlements after revocation, plan change, payment failure or override expiry. If a cache
is added later, the key must include organization, subscription revision and override
stamp, and every mutating path must invalidate it.
