# Product Expansion — Implementation Tracker

Program: 20-module enterprise product expansion (Sections 0–33).
Persistent tracker per Section 2.5. Only the main agent updates this file after
evidence-backed verification.

## Status legend

`NOT STARTED` · `IN DISCOVERY` · `IN DESIGN` · `IN DEVELOPMENT` · `IN TESTING` ·
`BLOCKED` · `COMPLETE`

## Current position

- **Module 01 — Clinic Portal:** `COMPLETE` (acceptance gate passed 2026-12-17;
  see `docs/features/feature-01-clinic-portal.md`).
- **Next module:** Feature 02 — Case Collaboration Center (`NOT STARTED`).
- **Rule in force:** Feature 02 begins only after Feature 01 acceptance (now
  satisfied). Sequential gate remains for every following module.

## Master tracker

| # | Feature | Status | Backend | Database | API | Frontend | UI/UX | Mobile | Security | Localization | Tests | Dependencies | Remaining Issues | Acceptance |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| 01 | Clinic Portal | COMPLETE | Granular portal permissions + 6 role presets, team lifecycle, history, profile/contacts, notification preferences, billing reads, dashboard, scoped search, pending-approval worklist, shipment list | M139 `PortalNotificationPreferences`; 6 new read methods; preset backfill | `/portal/{dashboard,approvals/pending,shipments,profile,contacts,notification-preferences,team,team/history,invoices}`; `/portal/cases` `q`/`sort`/`bucket` | `/portal`, `/portal/approvals`, `/portal/shipments`, `/portal/team`, `/portal/profile`, `/portal/invoices`, case invoices, file version badges, breadcrumbs/user chip | Desktop+mobile live browser audit clean across 5 langs, 44px controls, RTL, clickable dashboard cards | Permission-aware nav/tab bar; responsive forms/lists | Cross-clinic, ceiling/anti-escalation, token kill, draft/foreign invoice 404, field redaction, actor/reason redaction, pending-approval clinic isolation | 168 satellite keys ×5, 7 permission labels ×5; 148 scopes | Unit 861; targeted integration 39 (PortalAccountTests 4); frontend 452; live Playwright+axe clean | Existing identity, CRM, finance, delivery/outbox, SaaS quota | Non-blocking boundaries only (roster lab-side, prefs cover outbox in-app, real settings fields, single clinic per membership by existing architecture) | PASS |
| 02 | Case Collaboration Center | NOT STARTED | Existing PortalCollaboration/reviews/SupportDesk code observed; formal discovery not started | — | — | — | — | — | — | — | — | Feature 01 gate (passed) | Start with Section 29 technical plan + gap analysis | — |
| 03 | Smart Prescription Builder | NOT STARTED | Existing intake/prescription code noted; not assessed | — | — | — | — | — | — | — | — | Feature 02 gate | — | — |
| 04 | Case 360° Workspace | NOT STARTED | — | — | — | — | — | — | — | — | — | Feature 03 gate | — | — |
| 05 | Advanced Production Optimization | NOT STARTED | Existing scheduling/forecasting code noted; not assessed | — | — | — | — | — | — | — | — | Feature 04 gate | — | — |
| 06 | Workforce & Skills Management | NOT STARTED | Existing workforce/skills code noted; not assessed | — | — | — | — | — | — | — | — | Feature 05 gate | — | — |
| 07 | Advanced Quality Plans | NOT STARTED | Existing quality/template code noted; not assessed | — | — | — | — | — | — | — | — | Feature 06 gate | — | — |
| 08 | CAPA & Root Cause Analysis | NOT STARTED | Existing nonconformance code noted; not assessed | — | — | — | — | — | — | — | — | Feature 07 gate | — | — |
| 09 | Job Costing & Profitability | NOT STARTED | — | — | — | — | — | — | — | — | — | Feature 08 gate | — | — |
| 10 | Advanced Inventory & Traceability | NOT STARTED | Existing inventory/lot code noted; not assessed | — | — | — | — | — | — | — | — | Feature 09 gate | — | — |
| 11 | Procurement & Supplier Management | NOT STARTED | Existing supply/procurement code noted; not assessed | — | — | — | — | — | — | — | — | Feature 10 gate | — | — |
| 12 | Equipment Lifecycle Management | NOT STARTED | Existing equipment code noted; not assessed | — | — | — | — | — | — | — | — | Feature 11 gate | — | — |
| 13 | Smart Dispatch & Delivery Tracking | NOT STARTED | Existing shipment/dispatch code noted; not assessed | — | — | — | — | — | — | — | — | Feature 12 gate | — | — |
| 14 | Quotation & Pricing Workflow | NOT STARTED | Existing commercial/pricing code noted; not assessed | — | — | — | — | — | — | — | — | Feature 13 gate | — | — |
| 15 | Advanced Financial Operations | NOT STARTED | Existing finance code noted; not assessed | — | — | — | — | — | — | — | — | Feature 14 gate | — | — |
| 16 | Rules & SLA Automation Engine | NOT STARTED | Existing automation code noted; not assessed | — | — | — | — | — | — | — | — | Feature 15 gate | — | — |
| 17 | Global Search & Smart Workspaces | NOT STARTED | Existing global search/saved views code noted; not assessed | — | — | — | — | — | — | — | — | Feature 16 gate | — | — |
| 18 | Advanced Business Intelligence | NOT STARTED | Existing analytics/reporting code noted; not assessed | — | — | — | — | — | — | — | — | Feature 17 gate | — | — |
| 19 | SaaS Control Plane | NOT STARTED | Existing SaaS/billing code noted; not assessed | — | — | — | — | — | — | — | — | Feature 18 gate | — | — |
| 20 | Mobile PWA & Offline Operations | NOT STARTED | — | — | — | — | — | — | — | — | — | Feature 19 gate | — | — |

## Feature 01 completion log (2026-12-17)

Baseline commit: `1da8d9cb` (portal account/team/profile/billing/account surfaces).
Completion increment adds:
- `GET /api/v1/portal/team/history` + team history UI (audit-derived, clinic
  scoped; staff identities/reasons redacted, portal reasons visible).
- Dashboard: `pendingApprovals` + `recentMessages` (five latest clinic-visible
  messages) backed by new store queries; dashboard UI cards/list.
- Persisted notification preferences: `identity.PortalNotificationPreferences`
  table via migration `20261217183757_M139_PortalNotificationPreferences`,
  `GET/PUT /portal/notification-preferences`, profile UI checkboxes, dispatcher
  enforcement for outbox in-app portal notices, unit tests for mapping.
- Tests: backend unit **861/861**, targeted portal integration **39/39**
  (incl. `PortalAccountTests` 4), frontend `npm run verify` **452/452** (33
  files), encoding 1908 clean, i18n 5296 keys + satellites clean, permissions
  148 scopes labelled.
- Live dev browser (real API + Vite, Playwright + axe): `/portal`,
  `/portal/team`, `/portal/profile` at 1440×900 and 390×844 across fa/ar/en/de/ru
  — zero axe violations, zero overflow, zero sub-44px controls, history and
  recent-message panels populated, notification preference save+reload
  persisted, zero unexpected 4xx/5xx or page errors.
- Dev database: `identity.PortalNotificationPreferences` applied manually in
  `Morvariz_Platform_Dev` (matches M139). Test DB applies M139 through normal
  EF migration path.

## Files added/changed in completion increment

- `src/DentalLab.Domain/Identity/PortalNotificationPreference.cs` (new)
- `src/DentalLab.Application/Identity/PortalNotificationPreferences.cs` (new)
- `src/DentalLab.Application/Identity/Ports/Stores.cs`
- `src/DentalLab.Application/Identity/PortalTeamContracts.cs`
- `src/DentalLab.Application/Identity/MembershipService.cs`
- `src/DentalLab.Application/Portal/PortalNotificationPreferenceService.cs` (new)
- `src/DentalLab.Application/Portal/PortalDashboardService.cs`
- `src/DentalLab.Application/Delivery/DeliveryDispatcher.cs`
- `src/DentalLab.Application/Cases/Ports/CaseStores.cs`
- `src/DentalLab.Application/Files/Ports/AssetStores.cs`
- `src/DentalLab.Infrastructure/Cases/Stores/CaseStores.cs`
- `src/DentalLab.Infrastructure/Files/AssetStores.cs`
- `src/DentalLab.Infrastructure/Identity/Stores/Stores.cs`
- `src/DentalLab.Infrastructure/Persistence/OperationsDbContext.cs`
- `src/DentalLab.Infrastructure/Persistence/Configurations/IdentityConfigurations.cs`
- `src/DentalLab.Infrastructure/Persistence/Migrations/20261217183757_M139_PortalNotificationPreferences*.cs` (new)
- `src/DentalLab.Infrastructure/DependencyInjection.cs`
- `src/DentalLab.Api/Endpoints/PortalAccountEndpoints.cs`
- `frontend/src/pages/Portal.tsx`, `PortalTeam.tsx`, `PortalProfile.tsx`
- `frontend/src/i18n/portalAccountStrings.ts` (+28 keys ×5)
- `tests/DentalLab.IntegrationTests/PortalAccountTests.cs`
- `tests/DentalLab.UnitTests/PortalNotificationPreferencesTests.cs` (new)
- `docs/features/feature-01-clinic-portal.md`, this tracker

## Module 01 final directive pass (2026-12-17, after d4660770)

- Added pending-approval worklist (`GET /api/v1/portal/approvals/pending`,
  `/portal/approvals` page) with deep link to case `?tab=approvals`.
- Added clinic shipment list (`GET /api/v1/portal/shipments`,
  `/portal/shipments` page) used by the dashboard "Open shipments" card.
- Dashboard cards/outstanding metric are now links to meaningfully filtered
  records (`?bucket=active`, `?status=Draft|Accepted|Completed`, approvals
  worklist, shipments list, `invoices?status=outstanding`).
- Added portal case filter `bucket=active` and invoice filter
  `status=outstanding`.
- Portal files now expose immutable `version`; UI shows `v{n}` badges.
- Portal shell: user identity chip from `/me/overview`, breadcrumbs on all
  non-home routes, permission-aware navigation; mobile tab bar preserved.
- Localization additions: +5 keys ×5 locales (168 keys per locale total).
- Tests extended: pending-approval positive/negative isolation, shipments,
  outstanding invoice filter, active bucket filter, file version metadata.
- Full inventory: `docs/product-expansion/module-01-implementation-inventory.md`.

## Files added/changed in final directive pass

- `src/DentalLab.Application/Portal/PortalApprovalService.cs` (new)
- `src/DentalLab.Application/Portal/PortalDeliveryService.cs` (new)
- `src/DentalLab.Application/Portal/PortalService.cs`, `PortalBillingService.cs`
- `src/DentalLab.Application/Cases/Ports/CaseStores.cs`
- `src/DentalLab.Application/Files/Ports/AssetStores.cs`
- `src/DentalLab.Infrastructure/Cases/Stores/CaseStores.cs`
- `src/DentalLab.Infrastructure/Files/AssetStores.cs`
- `src/DentalLab.Infrastructure/Finance/Stores/FinanceStores.cs`
- `src/DentalLab.Infrastructure/DependencyInjection.cs`
- `src/DentalLab.Api/Endpoints/PortalEndpoints.cs`, `PortalAccountEndpoints.cs`
- `frontend/src/App.tsx`, `pages/Portal.tsx`, `PortalApprovals.tsx` (new),
  `PortalShipments.tsx` (new), `PortalInvoices.tsx`, `PortalOrder.tsx`,
  `PortalCollaboration.tsx`, `i18n/portalAccountStrings.ts`
- `tests/DentalLab.IntegrationTests/PortalAccountTests.cs`, `DentistPortalTests.cs`
- `docs/features/feature-01-clinic-portal.md`,
  `docs/product-expansion/module-01-implementation-inventory.md` (new), this tracker

## Continuation checklist (next session)

1. Begin **Feature 02 — Case Collaboration Center**: inspect existing
   `PortalCollaboration` endpoints/services, `ReviewService`, `SupportDesk`,
   `DesignApproval`, case notes and notification integrations; produce the
   Section 29 technical plan (visibility `INTERNAL` vs `CLINIC_VISIBLE`,
   threads/replies, mentions, version-linked comments, attachments, read state,
   search within case, notifications, mobile UX).
2. Compare existing behavior to Module 02 requirements and implement only real
   gaps, keeping backward compatibility with existing portal collaboration
   tests.
3. Keep commits local only; do not push to GitHub.
