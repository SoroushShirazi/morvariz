# Product Expansion — Implementation Tracker

Program: 20-module enterprise product expansion (Sections 0–33).
Persistent tracker per Section 2.5. Only the main agent updates this file after
evidence-backed verification.

## Status legend

`NOT STARTED` · `IN DISCOVERY` · `IN DESIGN` · `IN DEVELOPMENT` · `IN TESTING` ·
`BLOCKED` · `COMPLETE`

## Current position

- **Active module:** Feature 01 — Clinic Portal.
- **Status:** `IN TESTING` (core implementation + verification complete; residual
  items documented in `docs/features/feature-01-clinic-portal.md` §8).
- **Rule in force:** Feature 02 has NOT begun; Section 2.4/29 gate holds until
  Feature 01 residual items are closed and accepted.

## Master tracker

| # | Feature | Status | Backend | Database | API | Frontend | UI/UX | Security | Localization | Tests | Dependencies | Remaining Issues | Acceptance |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| 01 | Clinic Portal | IN TESTING | Done: granular portal permissions, role presets, team lifecycle, profile/contacts, billing reads, dashboard, scoped search | No migration; existing tables + 4 new store read methods; preset roles backfilled | New `/portal/{dashboard,profile,contacts,team,invoices}` routes; extended `/portal/cases` with `q`/`sort` | `/portal` dashboard+search/sort, `/portal/team`, `/portal/profile`, `/portal/invoices`, case invoice section, shell nav/tab bar | Desktop+mobile+5 langs live browser audit clean; 44px controls; RTL | Cross-clinic tests, ceiling/anti-escalation, token kill, draft/foreign invoice 404, internal field redaction | 123 keys ×5 locales + 7 permission labels ×5 | Unit 858; targeted integration 39 (incl. new PortalAccountTests 4); frontend 452; live Playwright/axe | Existing Membership/DentistPortalScope, Clinic, Finance, SaaS quota, Delivery | Membership history UI; dashboard approval/recent-message counters; default-ordering settings model; portal-side roster admin intentionally not enabled | PARTIAL — core criteria pass; residual items §8 |
| 02 | Case Collaboration Center | NOT STARTED | Existing code noted (PortalCollaboration/reviews); discovery not started for program | — | — | — | — | — | — | — | Feature 01 gate | Do not start before 01 acceptance | — |
| 03 | Smart Prescription Builder | NOT STARTED | Existing intake/prescription code noted; not assessed | — | — | — | — | — | — | — | Feature 02 gate | — | — |
| 04 | Case 360° Workspace | NOT STARTED | — | — | — | — | — | — | — | — | Feature 03 gate | — | — |
| 05 | Advanced Production Optimization | NOT STARTED | Existing scheduling/forecasting code noted; not assessed | — | — | — | — | — | — | — | Feature 04 gate | — | — |
| 06 | Workforce & Skills Management | NOT STARTED | Existing workforce/skills code noted; not assessed | — | — | — | — | — | — | — | Feature 05 gate | — | — |
| 07 | Advanced Quality Plans | NOT STARTED | Existing quality/template code noted; not assessed | — | — | — | — | — | — | — | Feature 06 gate | — | — |
| 08 | CAPA & Root Cause Analysis | NOT STARTED | Existing nonconformance code noted; not assessed | — | — | — | — | — | — | — | Feature 07 gate | — | — |
| 09 | Job Costing & Profitability | NOT STARTED | — | — | — | — | — | — | — | — | Feature 08 gate | — | — |
| 10 | Advanced Inventory & Traceability | NOT STARTED | Existing inventory/lot code noted; not assessed | — | — | — | — | — | — | — | Feature 09 gate | — | — |
| 11 | Procurement & Supplier Management | NOT STARTED | Existing supply/procurement code noted; not assessed | — | — | — | — | — | — | — | Feature 10 gate | — | — |
| 12 | Equipment Lifecycle Management | NOT STARTED | Existing equipment code noted; not assessed | — | — | — | — | — | — | — | Feature 11 gate | — | — |
| 13 | Smart Dispatch & Delivery Tracking | NOT STARTED | Existing shipment/dispatch code noted; not assessed | — | — | — | — | — | — | — | Feature 12 gate | — | — |
| 14 | Quotation & Pricing Workflow | NOT STARTED | Existing commercial/pricing code noted; not assessed | — | — | — | — | — | — | — | Feature 13 gate | — | — |
| 15 | Advanced Financial Operations | NOT STARTED | Existing finance code noted; not assessed | — | — | — | — | — | — | — | Feature 14 gate | — | — |
| 16 | Rules & SLA Automation Engine | NOT STARTED | Existing automation code noted; not assessed | — | — | — | — | — | — | — | Feature 15 gate | — | — |
| 17 | Global Search & Smart Workspaces | NOT STARTED | Existing global search/saved views code noted; not assessed | — | — | — | — | — | — | — | Feature 16 gate | — | — |
| 18 | Advanced Business Intelligence | NOT STARTED | Existing analytics/reporting code noted; not assessed | — | — | — | — | — | — | — | Feature 17 gate | — | — |
| 19 | SaaS Control Plane | NOT STARTED | Existing SaaS/billing code noted; not assessed | — | — | — | — | — | — | — | Feature 18 gate | — | — |
| 20 | Mobile PWA & Offline Operations | NOT STARTED | — | — | — | — | — | — | — | — | Feature 19 gate | — | — |

## Feature 01 evidence log (2026-12-17)

- Discovery: audited existing portal endpoints/services/pages, membership and
  scope model, role catalogue, invitation flow, billing and shipment stores,
  and existing portal tests.
- Implementation: see commit `feat(portal)` for this increment and
  `docs/features/feature-01-clinic-portal.md`.
- Files changed:
  - `src/DentalLab.Application/Identity/PermissionCatalog.cs`
  - `src/DentalLab.Application/Identity/PortalRolePresets.cs` (new)
  - `src/DentalLab.Application/Identity/PortalTeamContracts.cs` (new)
  - `src/DentalLab.Application/Identity/MembershipService.cs`
  - `src/DentalLab.Application/Identity/RoleService.cs`
  - `src/DentalLab.Application/Identity/OrganizationService.cs`
  - `src/DentalLab.Application/Portal/PortalService.cs`
  - `src/DentalLab.Application/Portal/PortalProfileService.cs` (new)
  - `src/DentalLab.Application/Portal/PortalBillingService.cs` (new)
  - `src/DentalLab.Application/Portal/PortalDashboardService.cs` (new)
  - `src/DentalLab.Application/Portal/PortalCommercialService.cs`
  - `src/DentalLab.Application/Enterprise/ClinicAgreementService.cs`
  - `src/DentalLab.Application/Cases/Ports/CaseStores.cs`
  - `src/DentalLab.Infrastructure/Cases/Stores/CaseStores.cs`
  - `src/DentalLab.Application/Finance/Ports/FinanceStores.cs`
  - `src/DentalLab.Infrastructure/Finance/Stores/FinanceStores.cs`
  - `src/DentalLab.Infrastructure/DependencyInjection.cs`
  - `src/DentalLab.Api/Program.cs`
  - `src/DentalLab.Api/Endpoints/PortalEndpoints.cs`
  - `src/DentalLab.Api/Endpoints/PortalAccountEndpoints.cs` (new)
  - `frontend/src/pages/Portal.tsx`, `PortalTeam.tsx` (new),
    `PortalProfile.tsx` (new), `PortalInvoices.tsx` (new), `App.tsx`
  - `frontend/src/i18n/portalAccountStrings.ts` (+123 keys ×5),
    `portalAccountStrings.test.ts` (new), `strings.ts` (7 permission labels ×5)
  - `frontend/src/lib/permissionLabels.ts`
  - `tests/DentalLab.IntegrationTests/PortalAccountTests.cs` (new)
  - `tests/DentalLab.IntegrationTests/DentistPortalScopeTests.cs` (updated
    Dentist baseline expectation)
- Tests:
  - `dotnet test tests/DentalLab.UnitTests` → 858 passed.
  - Targeted integration (PortalAccount, DentistPortalScope, DentistPortal,
    PortalCollaboration, PortalPrescription) → 39 passed.
  - `npm run verify` (frontend) → encoding, i18n, permissions, tsc, 452 unit
    tests, build all pass.
  - Live dev browser smoke (Playwright + axe) on new portal surfaces across
    fa/ar/en/de/ru at 1440 and 390 → no violations/overflow.

## Continuation checklist (next session)

1. Close Feature 01 residual items (§8 of the feature doc), re-run evidence and
   mark Feature 01 `COMPLETE` only when all Section 4.6 criteria are evidenced.
2. Start Feature 02 — Case Collaboration Center with discovery against existing
   `PortalCollaboration` / reviews code; do not duplicate implemented pieces.
3. Keep commits local only; do not push to GitHub.
