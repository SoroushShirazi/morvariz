# Feature 45 — Final Report

## A. Feature identity

- Group 6 — Commercial / Enterprise
- Feature 45 — **SaaS Subscription & Entitlements**
- Identity preserved; no rename/move/merge.

## B. Roadmap verification

- Authoritative: `docs/audits/DENTALLAB-OS-50-PREMIUM-ENTERPRISE-IMPLEMENTATION-AUDIT.md`
  §Feature 45 (line 1599) + `docs/audits/DENTALLAB-OS-50-FEATURE-BACKLOG.md` §P1-08.
- Canonical §H list (6): billing provider adapter/contracts; prices/trials/grace/
  proration/dunning; quota enforcement across features; platform-admin plane; plan-change
  approvals; revenue reporting.
- No numbered component list exists in the repository; no component was invented.
- Discrepancy: the backlog bundles Feature 44 reporting with Feature 45; Feature 44 was
  handled separately and is not absorbed here. Invoices/tax/refunds are neither in §H nor
  in the backlog work list and were not invented.

## C. Component acceptance matrix

| # | Requirement | Backend | Database | Frontend | Security | Tests | Evidence | Status |
|---|---|---|---|---|---|---|---|---|
| 1 | Billing provider adapter/contracts | `IBillingProvider`, sandbox adapter (HMAC, constant-time), checkout intents, verified webhook processing, payment records | PlanPrices, BillingIntents, Payments, BillingEvents | Billing tab: checkout, sandbox settle, payments, checkouts | Signature/replay/payment-id idempotency; no card data | Unit + integration (invalid signature, replay) | `saas-billing-en.png` | **Complete** (sandbox; live provider external) |
| 2 | Prices/trials/grace/proration/dunning | Price book, subscription snapshots, trial/grace monitor, decimal proration, dunning cap, renewal, cancellation/resume | New snapshot columns + M122 | Plans/prices, trial/grace dates, cancellation controls | Limits/snapshot immutable; no invented terms | Unit proration/period; integration trial→grace→suspend | `saas-plans` (wide), `saas-subscription-active-en.png` | **Complete** |
| 3 | Quota enforcement across features | Seat/branch hard limits (seats = active + unexpired pending; invite/accept/reactivate guarded) with serializable tx + fail-closed app lock; branch feature gate when no numeric limit; storage measured; partner API gate retained | Reads snapshot limits; `ExternalRef` idempotency index | Usage limits/remaining/status; failed-checkout result branch; pending-checkout resume | Server-only; concurrency proven | Integration limit + 6-parallel test + reactivation/expiry/branch-gate | `saas-usage-en.png` | **Complete** (storage enforced = reported only; documented) |
| 4 | Platform-admin plane | Operator resolution from config; tenant overview/detail, **per-tenant suspend/reactivate/subscription/overrides (no target membership required)**, price publishing (auto-closes previous window), approvals, billing events, revenue | Reads all SaaS tables cross-tenant by explicit target | Platform tab (access-gated) with tenant-identified approval queue | Owner bypass not used; non-operator 403 | Integration non-operator forbidden + foreign-tenant operator flows; E2E approve | `saas-platform-en.png` | **Complete** |
| 5 | Plan-change approvals | Request/decide/apply in serializable tx + quota lock; immediate proration settlement only in sandbox auto-settle (deterministic payment id); period-end monitor (Active-only, plan-match), plan changes applied before renewals; direct change operator-only with price re-snapshot | PlanChangeRequests; `AppliedRevision` | Per-plan request form; history; pending-checkout resume | Non-operator cannot decide/change; one-shot decisions | Integration request→approve→apply; forbidden paths; duplicate-pending convergence | E2E flow + `saas-subscription-active-en.png` | **Complete** |
| 6 | Revenue reporting | Contracted monthly (Yearly/12) + collected per currency, explicit disclaimer | Reads snapshots/payments; `IX_SaasPayment_OccurredAt` | Subscription + platform revenue tiles | Org scope; platform operator only | Integration per-currency + note | `saas-platform-en.png` | **Complete** |
| 7 | Cross-org isolation (acceptance) | Org-pinned stores + filters; platform explicit target | Tenant query filters | — | Blind cross-org | Integration cross-org test | — | **Complete** |
| 8 | Entitlement enforcement beyond partner API (audit §G) | Status-aware evaluator with codes; seat/branch gates; overrides operator-only | Snapshot limits | Entitlements/Usage tabs | Live evaluation, no cache | Integration trial/grace/quota | `saas-usage-en.png` | **Complete** |

## D. Subscription domain

- **Ownership:** organization (OrgId = tenant); billing actor is a membership; one current
  revision per organization.
- **Plan model:** code-defined features; commercial terms from immutable price rows.
- **Versioning:** append-only subscription revisions snapshot price/currency/interval/
  trial/period/grace/limits/providerRef. Historical terms are never rewritten.
- **Lifecycle:** Draft → PendingActivation → Trialing/Active → PastDue → Suspended →
  CancellationPending/Cancelled/Expired, with a single validated transition table.
- **Preservation:** no status update overwrites history; deletes never touch org data.

## E. Entitlements

- One evaluator; precedence **status gate → override → plan → legacy** (overrides never
  resurrect inactive tenants; `Draft` is denied, not grandfathered; missing timestamps fail
  closed).
- Codes distinguish entitled, not-in-plan, trial-expired, grace-expired,
  subscription-inactive, unknown feature/plan and overrides.
- Overrides require a configured operator, a reason and optional expiry; audited.
- No cache; revocation applies on the next request.
- Enforcement: partner API (`api.access`), member invitations **and reactivation**
  (expired invitations excluded), branch creation (numeric limit governs, else
  `enterprise.branches` feature), storage limit displayed. UI explains denials; it never
  grants access.

## F. Usage

- Meters: active members, pending **unexpired** invitations, branches, stored bytes/files.
- Counting: active memberships + pending unexpired invitations for seats; all branch rows;
  stored asset bytes.
- Limits from the subscription snapshot; “approaching” at ≥80%, “limit-reached” at 100%.
- Reset/period: limits are snapshot values, not monthly counters; usage is current-state.
- Concurrency: serializable + per-org fail-closed app lock; integration proves no overrun.
- History: latest state only (no usage ledger), documented.

## G. Billing and payments

- Provider: sandbox only; no real charge or live verification. Signature-verified,
  idempotent webhook processing in a single transaction (rollback on failure, `Ignored`
  for unknown events). Checkout snapshots commercial terms; amount/currency verified;
  single activation across duplicate pending checkouts; failed intents retryable.
  Browser return is never trusted.
- States: intent Pending/Completed/Failed/Expired; payment Pending/Succeeded/Failed/
  Refunded (refunds not created); subscription states above.
- Financial rules: `decimal(18,4)`, no conversion, per-currency; proration 4dp away-from-
  zero; trial/grace from the published price.
- Invoices/tax/refunds/partial payments: not implemented (not canonical, no safe basis).
- Revenue is contracted/collected, not recognized.

## H. Database

M122 (tables + snapshot columns) + M123 (intent commercial snapshot, `decimal(18,4)`,
length fixes, status/received indexes) + M125 (`IX_SaasSubscription_ExternalRef`,
`IX_SaasPayment_OccurredAt`). M124 (concurrent Workflow/OrgStructure work) applied
alongside to keep model ↔ DB consistent; M125 was trimmed to SaaS-only. No backfill;
immutable price rows (auto-close previous window) and unique provider event/payment ids.
Applied to `DentalLabOs_Test_Mp26` and `DentalLabOs_Test_E2E`; model snapshot clean.
Details in [DATABASE-AND-MIGRATIONS.md](DATABASE-AND-MIGRATIONS.md).

## I. Security

- Tenant filters and explicit org checks; cross-org test passes; vendor operators need
  no target membership.
- Vendor plane is config-operator-only; owner bypass deliberately unused.
- Quota race proven closed (fail-closed lock); entitlements uncached.
- HMAC webhook verification, unique replay/payment ids + `ExternalRef` convergence,
  enforced 64 KB body cap, no card data or secrets in storage/logs/API.
- Negative tests (13 scenarios): invalid signature, replay, non-operator plan/override/
  approval/suspend/publish, foreign-tenant operator actions, cross-org, quota overrun,
  reactivation at limit, retry/duplicate checkout convergence, branch-gate, suspended
  period-end skip. Remaining risks documented in
  [SECURITY-AND-ISOLATION.md](SECURITY-AND-ISOLATION.md).

## J. Frontend and UX/UI

Route `/org/{orgId}/subscription`, tabs Subscription, Plans, Billing, Entitlements, Usage,
Exports, Platform admin (operator-only). Loading/empty/error/no-price/provider-unavailable/
pending/failed/limit states are explicit; no fake success. Persian RTL and English LTR;
responsive at 390/768/1280/1440. Nine genuine screenshots in `evidence/`.

## K. Testing (actual)

| Gate | Command | Result |
|---|---|---|
| Unit | `dotnet test tests/DentalLab.UnitTests -c Release --no-build` | **564 passed / 0 failed** |
| Architecture | `dotnet test tests/DentalLab.ArchitectureTests -c Release --no-build` | **9 passed / 1 failed** — failing test is unrelated (`client.ts`/`session.tsx` changed concurrently); reported, not hidden |
| Integration | `dotnet test tests/DentalLab.IntegrationTests -c Release --no-build` | **810 passed / 0 failed** (6m06s; 14 SaaS billing + 7 SaaS platform) |
| Frontend typecheck | `npm run typecheck` | 0 errors |
| i18n | `npm run check:i18n` | 0 problems (4409 base keys × 4 locales) |
| Build | `npm run build` | success |
| E2E | `npx playwright test e2e/mp45-evidence.spec.ts --project=desktop-1280` | **1 passed** (14.1s; ports 5399/5390, Release `--no-build` stack) |
| Performance E2E | `mp45-performance.spec.ts` | **1 passed** (1.3s); entitlements 20 ms, subscription 25 ms, catalog 27 ms, quota 19 ms, platform 28 ms, checkout 20 ms, webhook 24 ms |
| Migration | `dotnet ef migrations has-pending-model-changes -c Release` | clean |

## L. Evidence

- 12 documents + 9 screenshots in `docs/features/feature-45-saas-subscription-entitlements/`.
- Traceability: [TRACEABILITY.md](TRACEABILITY.md); discovery: [DISCOVERY.md](DISCOVERY.md).
- Screenshots: subscription, billing, platform, usage, empty, FA RTL, 1440/768/390.

## M. Changed files

**Backend:** `Domain/Saas/SaasDomain.cs` (intent/subscription commercial snapshots,
billing/proration vocabularies); `Application/Saas/{SaasOptions, SaasPlatformAccess,
SaasQuotaService, SaasCatalogService, SaasBillingService, SaasPlanChangeService,
SaasRevenueService, SaasPlatformService, SaasEntitlementService, SaasSubscriptionService,
SaasTenantService}`; `Application/Saas/Ports/{SaasStores, SaasBillingPorts}`;
`Application/Identity/{OrganizationService (quota + branch-feature gate),
MembershipService (quota-guarded invite/accept/reactivate)}`;
`Application/Notifications/NotificationService` (`billing-update` event + category);
`Infrastructure/Saas/{Billing/SandboxBillingProvider, Stores/SaasBillingStores
(fail-closed app lock), Stores/SaasStores (true-current query), SaasBillingMonitor
(plan-changes-first)}`; `Infrastructure/Persistence/
{Configurations/SaasConfigurations (precision, lengths, ExternalRef/OccurredAt indexes),
OperationsDbContext (DbSets + filters), Migrations/*M122*, *M123*, *M125*}`;
`Infrastructure/DependencyInjection.cs`; `Api/Endpoints/SaasEndpoints.cs` (billing,
plan-change, per-tenant platform routes, measured webhook cap).

**Frontend:** `pages/Saas.tsx` (exact status tones, failure/result branches,
pending-checkout resume, tenant-identified approvals, error states);
`i18n/saasBillingStrings.ts` (new keys incl. `sa_pageHint`, `sa_kind`); `i18n/strings.ts`;
`notifications.ts`; `pages/Notifications.tsx`; `e2e/mp45-evidence.spec.ts`
(amount-aware seeding, API quota assertions), `e2e/mp45-performance.spec.ts` (new).

**Tests/tooling:** `tests/DentalLab.UnitTests/SaasBillingRulesTests.cs`;
`tests/DentalLab.IntegrationTests/{SaasBillingTests.cs (14), SaasPlatformTests.cs (7),
TestInfrastructure.cs}`; `scripts/start-e2e-stack.ps1` (test-only SaaS env values);
`frontend/e2e/helpers.ts` (`E2E_INBOX_DIR` override for non-Debug API hosts).

**Docs:** 12 files + 9 screenshots. No files removed.

Note: `M124_WorkflowEngineAndOrgStructure` plus the `org`/`workflow` tables, configs and
endpoints in the tree belong to concurrent Workflow/OrgStructure work (untracked files,
not authored here); M125 was trimmed to SaaS-only and the test DBs apply the full chain
for model consistency.

## N. Remaining work

1. Live payment provider adapter + real payment/webhook verification (external
   dependency; not claimed).
2. Storage hard-enforcement in the file upload path.
3. Invoices/tax/refunds/partial payments (not canonical; needs legal/provider rules).
4. Platform tenant suspend/reactivate UI (API exists with per-tenant operator routes)
   and price retirement without replacement.
5. Live dunning retry against a provider; reconciliation job.
6. Billing/payment retention policy and production-scale projections (global payments
   list now has an `OccurredAtUtc` index, but paging is still outstanding).
7. Unrelated architecture test failure in concurrently modified session-storage files.
8. Operator dev e-mail domain must be empty in production; secrets from a secret store.
9. `dotnet run` (not raw-DLL launch) for E2E stacks so the content root resolves
   `appsettings.*`; Debug outputs are currently locked by a stale process.

## O. Git and environment

- Branch `master`; HEAD `d853a84` (plus uncommitted Feature 45 work); **nothing committed**
  for Feature 45 in this pass (prior Feature 45 work was consolidated onto master by
  `68dbde9` along with Features 36–44).
- Working tree uncommitted (Feature 45 hardening + unrelated concurrent edits, including
  Workflow/OrgStructure migrations `M124`, `frontend/src/api/client.ts`,
  `auth/session.tsx`, landing files; unrelated changes were not touched).
- Databases: `DentalLabOs_Test_Mp26` and `DentalLabOs_Test_E2E` at **M125** (chain
  M122→M123→M124→M125); `DentalLabOs_Dev` and production untouched.
- **No real payment was performed**; sandbox only. No secrets were added to the repository.
