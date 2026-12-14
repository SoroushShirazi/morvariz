# Feature 45 — DISCOVERY

## Authoritative source

| Source | Location | What it defines |
|---|---|---|
| 50-feature audit | `docs/audits/DENTALLAB-OS-50-PREMIUM-ENTERPRISE-IMPLEMENTATION-AUDIT.md` §Feature 45 (line 1599) | Current implementation + **G. Problems** + **H. Remaining work** |
| Official backlog | `docs/audits/DENTALLAB-OS-50-FEATURE-BACKLOG.md` §P1-08 (Feature IDs 44, 45) | SaaS half: billing adapter/contracts; quotas/enforcement; platform admin; revenue reporting; acceptance “billing lifecycle; entitlements enforced on chosen features; cross-org tests” |

There is **no numbered component list** for Feature 45. The canonical scope is the audit §H remaining work (6 items), consistent with the backlog:

1. Billing provider adapter/contracts
2. Prices / trials / grace / proration / dunning
3. Quota enforcement across features
4. Platform-admin plane
5. Plan-change approvals
6. Revenue reporting

Audit §G also names “entitlement enforcement almost absent” and “any org Administrator can change its own plan”; both are addressed under items 3 and 5. Feature 44 (reporting execution) was completed separately and is not absorbed. The backlog does not require invoices/tax/VAT/provider-specific checkout, and no provider credentials exist in the repository — the billing adapter is therefore a **deterministic sandbox**, clearly labelled, with no real charges.

## Existing implementation (reused, not duplicated)

| Capability | Files |
|---|---|
| Tenant registry, lifecycle, provisioning/suspend/reactivate | `Domain/Saas/SaasDomain.cs`, `SaasTenantService`, `TenantRegistries` (M88) |
| Append-only subscription revisions + allowed transitions | `SaasSubscription`, `SaasSubscriptionService` |
| Entitlement engine (override → plan → legacy grandfather) + partner API enforcement | `SaasEntitlementService`, `PartnerApiService` |
| Live usage meters (members, invitations, branches, storage) | `SaasUsageService`, `SaasUsageProbe` |
| Scoped export manifests + offboarding | `SaasExportService`, `ExportManifests` |
| Org SaaS UI + tabs | `frontend/src/pages/Saas.tsx`, route `/org/{orgId}/subscription` |
| Audit, notifications, job runner, BackgroundService precedent | existing infrastructure (`IAuditWriter`, `NotificationService`, `JobRunner`, `CaseTrackingMonitor`) |
| SaaS acceptance tests | `tests/DentalLab.IntegrationTests/SaasPlatformTests.cs` (7), `saas.spec.ts` |

## Gaps verified in code (not assumed)

- `SaasPlanCatalog` had features only: no price, currency, interval, trial or limits.
- `SaasSubscriptionService.ChangeAsync` accepted any `saas.manage` holder; owners bypass permissions, so **any org owner could change its own plan**. `PastDue`/`CancellationPending` were explicitly blocked as “needs a billing provider”.
- `SaasEntitlementService` only checked cancelled/expired; `PastDue`, `Trialing`, grace and cancellation-at-period-end semantics did not exist.
- No checkout intent, payment record, webhook inbox, signature verification or provider boundary.
- Usage meters were read-only: no limits, no quota guard, no concurrency protection. Enforcement existed only for `api.access` in the partner API.
- No platform-admin routes existed (`platform.admin` was an unused permission; owner bypass would have made it unsafe).
- No plan-change requests/approvals and no revenue view.

## Scope decisions

- **Ownership:** subscription belongs to the organization (`OrgId == tenant`), consistent with the existing registry. Billing actor is the membership; payment records are organization-scoped.
- **Plans:** the existing three code-defined plans keep their features. Commercial terms (price, interval, trial, grace, limits) are **admin-published price-book rows** — never hardcoded, never invented by the implementation.
- **Provider:** `IBillingProvider` contract + `SandboxBillingProvider` (HMAC-SHA256). Only `sandbox` ships; a live adapter requires a separate implementation and credentials. No card data is stored.
- **Platform operators:** configured centrally (`Saas:Platform:AdminUserIds/AdminEmails`, plus a documented dev-only e-mail domain). Owner permission bypass is deliberately **not** used for the vendor plane.
- **Chosen enforcement points:** partner API (`api.access`, pre-existing), member seats (active members + pending invitations), branch creation, and storage limit reporting. Existing data remains readable after downgrade/expiry; nothing is deleted.
- **Revenue:** only “contracted monthly value” from price snapshots and “collected” from succeeded payment rows, per currency; explicitly not recognized revenue.
- **No invoices/tax/proration invoices:** out of canonical scope and impossible to do truthfully without a live provider/jurisdiction rules.
