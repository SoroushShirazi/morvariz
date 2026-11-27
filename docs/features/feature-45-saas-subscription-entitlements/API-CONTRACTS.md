# Feature 45 — API Contracts

All org routes require authentication + membership context; `ctx.OrgId` must equal the
route `orgId`. Errors are the shared Problem Details factory (`validation`, `forbidden`,
`not-found`, `conflict`, `dependency-unavailable`).

## Organization subscription (existing + extended)

| Method | Route | Auth | Notes |
|---|---|---|---|
| GET | `/orgs/{id}/saas/tenant` | `saas.read` | Registry + org status |
| POST | `/orgs/{id}/saas/tenant/provision` | `saas.manage` | Idempotent; creates Draft starter revision if missing |
| POST | `/orgs/{id}/saas/suspend` | `saas.manage` + **platform operator** | Requires reason; blocks writes via org status |
| POST | `/orgs/{id}/saas/reactivate` | `saas.manage` + **platform operator** | |
| GET | `/orgs/{id}/saas/subscription/current` | `saas.read` | Current revision incl. price/period/trial/grace/limits |
| GET | `/orgs/{id}/saas/subscriptions` | `saas.read` | Full revision history |
| POST | `/orgs/{id}/saas/subscriptions` | **platform operator** | Direct plan/status change; validated transitions |
| POST | `/orgs/{id}/saas/cancel` | `saas.manage` | `{ immediate, reason }`; no data deletion |
| POST | `/orgs/{id}/saas/resume` | `saas.manage` | Reverses CancellationPending before period end |
| GET | `/orgs/{id}/saas/plans` | `saas.read` | Code-defined feature catalog |
| GET | `/orgs/{id}/saas/catalog` | `saas.read` | Plans + effective price rows + limits |
| GET | `/orgs/{id}/saas/entitlements` | `saas.read` | 12 feature evaluations with codes |
| POST | `/orgs/{id}/saas/entitlements/overrides` | **platform operator** | Explicit reason + optional expiry |
| DELETE | `/orgs/{id}/saas/entitlements/overrides/{feature}` | **platform operator** | |
| GET | `/orgs/{id}/saas/usage` | `saas.read` | Live meters |
| GET | `/orgs/{id}/saas/quota` | `saas.read` | Status + per-meter limit/remaining/status |
| GET | `/orgs/{id}/saas/revenue` | `saas.read` | Contracted/collected per currency + disclaimer |
| GET/POST | `/orgs/{id}/saas/exports` | `saas.read` / `saas.manage` | Existing manifest flow |

### Billing

| Method | Route | Auth | Body / response |
|---|---|---|---|
| GET | `/orgs/{id}/saas/billing` | `saas.read` | `{ subscription, checkouts[], payments[], providerConfigured, sandboxCompletionAvailable }` |
| POST | `/orgs/{id}/saas/billing/checkout` | `saas.manage` | `{ planCode, interval, currency? }` → `{ checkoutId, amount, currency, status, simulated }` |
| POST | `/orgs/{id}/saas/billing/checkout/{checkoutId}/sandbox-complete` | `saas.manage` + sandbox enabled | `{ success }` → same verified webhook path |

Checkout validation: plan exists; interval Monthly/Yearly; org active; no usable
subscription; an effective price exists for plan/interval/currency (multiple currencies
require explicit selection); provider configured.

## Plan changes

| Method | Route | Auth | Notes |
|---|---|---|---|
| POST | `/orgs/{id}/saas/plan-change-requests` | `saas.manage` | `{ toPlanCode, effectiveMode: Immediate|PeriodEnd, reason (3–500) }`; no duplicate pending; usable subscription; price must exist |
| GET | `/orgs/{id}/saas/plan-change-requests` | `saas.read` | Org history |
| POST | `/orgs/{id}/saas/plan-change-requests/{requestId}/cancel` | `saas.manage` | Only Pending |

Immediate approval requires settled proration; without a live provider the approval
returns `dependency-unavailable` unless sandbox auto-settle is explicitly enabled.
Period-end approvals are applied by the monitor.

## Platform operator plane

Group `/api/v1/platform/saas`, authenticated; every service method additionally requires a
**configured operator** (owner permission bypass is not used).

| Method | Route | Notes |
|---|---|---|
| GET | `/access` | `{ isPlatformAdmin, reason, email }` (used by the UI to show/hide the tab) |
| GET | `/tenants?cap=` | Registry + current commercial snapshot; revenue summary |
| GET | `/tenants/{orgId}` | Registry, revisions, payments, plan changes, quota decisions |
| POST | `/tenants/{orgId}/suspend` | `{ reason }`; no target membership required |
| POST | `/tenants/{orgId}/reactivate` | No target membership required |
| POST | `/tenants/{orgId}/subscription` | Direct plan/status change with price snapshot |
| POST | `/tenants/{orgId}/overrides` | Set commercial override for the target tenant |
| DELETE | `/tenants/{orgId}/overrides/{featureKey}` | Clear override |
| GET | `/plan-change-requests` | Pending approvals (with tenant org ids) |
| POST | `/plan-change-requests/{requestId}/decision` | `{ approve, note }`; immediate applies proration |
| POST | `/prices` | Publish price (amount ≥ 0, trial/grace 0–365, limits ≥ 0); closes the previous open window for the same plan/interval/currency |
| GET | `/prices` | Full price book |
| GET | `/revenue` | Platform contracted/collected per currency |
| GET | `/billing-events?cap=` | Provider event inbox (type, status, hash, received, error) |

## Webhook

`POST /api/v1/saas/billing/webhook` — unauthenticated; HMAC signature header
`X-Billing-Signature` is the credential. Body ≤ 64 KB (enforced via
`IHttpMaxRequestBodySizeFeature`, `Content-Length` check and buffered-length check).
Raw payload is verified before parsing. Event ids are unique; replays return success
without side effects. Unknown event types are marked `Ignored`, never retried forever.

## Concurrency and idempotency

- Subscription changes append revisions; row versions and unique `(OrgId, Revision)`
  prevent accidental overwrite.
- Quota creates are serialized per organization (serializable + app lock).
- Checkout completion is idempotent by provider event id; payments by provider payment id.
- Plan approval decisions are one-shot (`Pending` only).
