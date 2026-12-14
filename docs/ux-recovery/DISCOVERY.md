# Discovery — what the repository actually contains (2026-11-14)

## Solution layout

- `DentalLab.slnx` → `src/DentalLab.{Domain,Application,Infrastructure,Api}` (net10.0,
  Clean Architecture) + `tests/DentalLab.{UnitTests,ArchitectureTests,IntegrationTests,DrillTests}`
  + `frontend/` (React 19 + React Router 7 + Tailwind 4 + motion + radix-ui).
- Backend entry: `src/DentalLab.Api/Program.cs` (JWT bearer, membership scope,
  permission policies, `/api/v1` groups, health gates, SPA fallback).
- Persistence: single `OperationsDbContext` (schemas incl. `identity`, `org`,
  `workflow`, `cases`, `crm` …), fail-closed `OrgId == CurrentTenantId` filters
  (INV-001), Outbox + Audit, 124 migrations after M124.
- Auth: username/email/mobile login, rotating HttpOnly refresh, CSRF, OTP,
  invite accept, suspend; `MembershipContext.Has(permission)`, owner bypass.

## Frontend

- Router: `frontend/src/App.tsx` — lazy per-page chunks, `RequireSession` gate,
  `/org/:orgId` workspace under `AppShell` (`components/layout.tsx`).
- Shell: brand sidebar with section groups (`NAV_GROUPS`), collapsed rail,
  mobile bottom nav + drawer, command palette (Ctrl+K, real destinations +
  record search), `TopBar` breadcrumbs, `NotificationBell`, `ShellControls`
  (language, theme, font, profile), active role-context selector (new).
- Design system: `components/ui.tsx` (Page, Section, Pill, Field, TextInput,
  Select, TextArea, Button, SecondaryButton, SegmentedControl, Dialog, Popover,
  Pager, Empty, Skeleton, Loading, ErrorBox, Confirm/ReasonDialog, Timeline,
  `useMutation`), theme tokens via CSS vars, Vazirmatn, `lang.tsx` (fa/en/ar/de,
  `dirOf`, `tx`, `tmLabel`), `format.ts` (Jalali fa / Gregorian ar,en,de).
- i18n governance: `scripts/check-i18n.mjs` (key parity fa=source, no empty
  values, placeholder consistency) — 4409 base keys × 4 locales, 0 problems.

## Domain coverage (pre-existing, preserved)

CRM (Clinic/Dentist/CustomerAccount + timeline), Cases (Case/Line/Revision/Event,
snapshot immunity), Production tasks + Workbench, Quality (inspections, NC/CAPA,
Quality Center), Inventory + Equipment Centers, Finance, Shipping, Notifications
(inbox + dedupe + channel prefs), Academy (tour + learn journal), Automation
graphs (advisory, never executes cases), Scheduling, SaaS billing, portal/digital
prescription, document intelligence, forecasting. No module was removed.

## True gaps found (all fixed in this cycle unless noted)

1. No configurable workflow engine (only `WorkflowInsightReview` + advisory
   Automation). → Implemented: Definition/Version/Stage/Transition +
   Instance/StageInstance/Task/Assignment/TransitionHistory.
2. No org structure (only Organization/Branch). → Implemented: OrgUnit
   (Unit/Department/Team) + members + JobPosition + MembershipPosition.
3. No role-context selector. → Implemented (display-only, server authoritative).
4. No cross-entity global search. → Implemented (cases/customers/members,
   permission-aware).
5. Onboarding checklist was 4 items over totals. → Implemented 7-item
   real-state checklist endpoint + page.
6. TOTP 2FA absent (OTP-SMS exists). → Out of scope, reported honestly.
