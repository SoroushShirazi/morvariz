# Feature 45 — UI/UX Verification

Route: `/org/{orgId}/subscription` (existing route, existing page). Tabs:
**Subscription · Plans · Billing · Entitlements · Usage · Exports · Platform admin**.

The Platform tab is rendered only when `/platform/saas/access` resolves the caller as a
configured operator.

## 1. Screens

- **Subscription** — plan, status, revision, price; interval, period end, trial end,
  grace end, dunning attempts; cancel-at-period-end / immediate / resume; plan-change
  request history with status and cancel action; contracted/collected revenue summary.
- **Plans** — cards from the API catalog with real prices, intervals, member/branch
  limits and trial days; per-plan request form (effective mode + reason).
- **Billing** — current plan/status/price; checkout form (plan, interval, price from the
  price book); sandbox completion (only when enabled); payment history (kind, amount,
  status, timestamp); checkout intents. Honest “provider not configured” and “no price”
  states.
- **Entitlements** — all 12 features with allow/deny, source and reason code.
- **Usage** — live meters merged with quota snapshot: limit, remaining, progress bar and
  status (`Approaching limit`, `Limit reached`, `Subscription inactive`, `No limit`).
  Unknown/limitless data is shown without a fabricated zero.
- **Exports** — existing manifest workflow, unchanged.
- **Platform admin** — tenant overview, pending approvals (approve/reject per request;
  each row shows the tenant org id and the buttons carry tenant-scoped `aria-label`s),
  price publishing form, billing-event inbox, contracted revenue.

## 2. States handled

loading skeletons; no subscription; Draft/Pending/Active/Trialing/PastDue/Suspended/
CancellationPending/Cancelled; no price; provider unavailable; checkout pending;
checkout completed; checkout failed; sandbox success/failure; plan request pending/
approved/rejected/applied/cancelled; quota ok/approaching/limit-reached/inactive/
unlimited; no payments; no tenants; no pending approvals; API errors (subscription,
revision, revenue, catalog and quota errors each surface with retry); permission denied
(403 surfaces through `ErrorBox`); empty lists. A failed sandbox payment shows a failure
result with retry instead of a success note, and a refresh-safe pending checkout is
derived from the server intents. No fake success is shown before server
confirmation.

## 3. Genuine screenshots

Captured from the running app (`DentalLabOs_Test_E2E`) by
`frontend/e2e/mp45-evidence.spec.ts`:

| File | Viewport | Locale | Scenario |
|---|---|---|---|
| `saas-empty-en.png` | 1280 | EN | New tenant, no registry — provision action |
| `saas-subscription-active-en.png` | 1280 | EN | Active starter subscription, price, period, actions |
| `saas-billing-en.png` | 1280 | EN | Completed sandbox checkout, payment history |
| `saas-platform-en.png` | 1280 | EN | Operator overview, pending approval, price form, events |
| `saas-usage-en.png` | 1280 | EN | Real limits/usage after upgrade |
| `saas-fa.png` | 1280 | FA RTL | Billing tab, translated labels, localized money/date |
| `saas-wide-en.png` | 1440 | EN | Wide desktop plans |
| `saas-tablet-en.png` | 768 | EN | Tablet subscription |
| `saas-mobile-en.png` | 390 | EN | Mobile subscription (tabs wrap, cards stack) |

## 4. Localization

- New copy in `frontend/src/i18n/saasBillingStrings.ts` for **fa/en/ar/de**; i18n check
  passes with 0 missing keys.
- Persian RTL mirrors the layout; money uses `Intl.NumberFormat` with the active locale
  and the currency from the API (the value itself is unchanged).
- Payment kind (`Proration`, `Subscription`) and plan codes remain identifiers; status
  labels render through the shared status components.
- Notification copy for `billing-update` and the `billing` category exists in all four
  locales.

## 5. Accessibility / responsive

- Tabs use the shared `tablist`/`tab` component with arrow/Home/End keyboard support.
- Tables have `scope="col"` headers and horizontal containers with a minimum width.
- Status is always text + pill, not color alone; progress bars are `aria-hidden` with
  textual limit/remaining next to them.
- Buttons are disabled during mutations; destructive cancellation explains that data is
  not deleted.
- 390px: tabs wrap, cards stack, checkout fields stack; no page-level horizontal overflow
  observed (tables scroll inside their container). 768/1280/1440 verified.
- Platform tab is absent for non-operators; a direct API call returns 403.
