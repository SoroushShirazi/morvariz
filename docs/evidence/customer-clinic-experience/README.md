# Phase 36 — Customer & Clinic Relationship Management, Partner Portal & Service Experience

Status: **first vertical slice delivered; Phase 36 is not complete.**

Delivered in this slice:

- A customer-account lifecycle/profile layered over the authoritative `Clinic`
  master (`crm.CustomerAccounts`), including customer code, account type,
  verification, relationship owner and append-only history.
- Conservative duplicate detection (exact normalized name, verified-looking
  email/phone matches, customer code) with review links, never auto-merge.
- Explicit lifecycle transitions with server-side authorization, verification
  prerequisites, reason requirements and concurrency handling.
- Internal CRM workspace: account list/search/filter, account detail, owner
  assignment, verification, lifecycle actions, duplicates and history.
- Four-locale UI (fa/en/ar/de), RTL-ready components, real API data.
- Unit, integration, security, tenant-isolation and browser tests.
- Genuine screenshots from the running application.

Reused and audited, not duplicated:

- Organization, identity, membership, invitations and portal scopes.
- `Clinic`, `Dentist`, `ClinicContact`, `ClinicNote`, `ClinicAgreement`,
  onboarding, relationship intelligence and customer timeline.
- Existing dentist portal (`/portal`), case visibility, case notes/files/orders.
- Case-owned support tickets, case feedback, shipments, documents, notifications,
  pricing/invoices/payments.

Known high-level gaps: account merge/split, account hierarchy behavior,
individual-dentist accounts, portal gating by account lifecycle, account-level
service requests, conversations/providers, QMS referral, and account analytics.
See `LIMITATIONS.md` and `CONTINUATION.md`.

## Verification (exact)

- Unit **456 passed**.
- Integration **728 passed**.
- Architecture **10 passed**.
- Browser E2E **11 passed** (Phase 33/34/35 regression + 2 Phase 36).
- Frontend i18n check passed; Phase 36 UI type-clean and Vite production build
  passed. The full `tsc` run is currently blocked only by unrelated uncommitted
  `Landing.tsx` TS18046 errors (preserved external work).

## Documents

- `DISCOVERY.md` — actual baseline and reuse decisions.
- `ARCHITECTURE.md`, `ACCOUNT-AND-ACCESS-GOVERNANCE.md`.
- `PORTAL.md`, `COMMUNICATION.md`, `SERVICE-REQUESTS.md`,
  `COMMERCIAL-INTEGRATION.md`.
- `API.md`, `DATABASE.md`, `PRIVACY-SECURITY.md`, `OPERATIONS.md`.
- `TEST-REPORT.md`, `SCREENSHOTS.md`, `REQUIREMENT-MATRIX.md`,
  `LIMITATIONS.md`, `CONTINUATION.md`, `FINAL-REPORT.md`.
