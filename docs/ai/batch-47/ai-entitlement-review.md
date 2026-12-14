# AI Entitlement and Commercial Review

Classification: VERIFIED (absent) | DECISION REQUIRED

## Batch 45 review (actual implementation)

- VERIFIED — No SaaS subscription/entitlement implementation exists. Code grep for `class Subscription|Entitlement|Plan|BillingService|Quota` in `src/` returns zero hits.
- VERIFIED — `permission strings subscription.view / billing.manage` exist (`PermissionCatalog.cs:34`) but are never enforced (`RequireAuthorization`/`ctx.Has` zero hits). `Finance*` is lab A/R (invoices/payments per case, M16_Billing), not SaaS billing.
- VERIFIED — Docs mark SaaS as planned/future (`milestone-status M21 SaaS subscription Planned`; `bounded-contexts` plans/entitlements/trial/renew/grace; `requirements-catalog REQ-PLT-01 Should`; `domain-events subscription.*`).

## Enforcement (nothing to enforce yet)

- No AI plans, quotas, prices, or overage fees invented. `AiOptions` bounds are technical limits, not commercial allowances.
- Server-side entitlement checks for AI are PROPOSED only after Batch 45 lands: verify org scope, usage measurement, behavior on subscription change, and anti-cross-org allowance use.
- Until then: AI usage stays within explicitly approved INTERNAL evaluation scope (local deterministic provider, Test DB, no external calls, no customer-data egress).

## Decision required

Product + commercial must define AI entitlements (if any) before any external activation. See `decisions-required.md`.
