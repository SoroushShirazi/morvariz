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
- **Module 02 — Case Collaboration Center:** `COMPLETE` (acceptance gate passed 2026-12-18;
  see `docs/features/feature-02-case-collaboration-center.md`).
- **Next module:** Feature 03 — Smart Prescription Builder (`NOT STARTED`).
- **Rule in force:** Feature 03 begins only after Feature 02 acceptance (now
  satisfied). Sequential gate remains for every following module.

## Master tracker

| # | Feature | Status | Backend | Database | API | Frontend | UI/UX | Mobile | Security | Localization | Tests | Dependencies | Remaining Issues | Acceptance |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| 01 | Clinic Portal | COMPLETE | Granular portal permissions + 6 role presets, team lifecycle, history, profile/contacts, notification preferences, billing reads, dashboard, scoped search, pending-approval worklist, shipment list | M139 `PortalNotificationPreferences`; 6 new read methods; preset backfill | `/portal/{dashboard,approvals/pending,shipments,profile,contacts,notification-preferences,team,team/history,invoices}`; `/portal/cases` `q`/`sort`/`bucket` | `/portal`, `/portal/approvals`, `/portal/shipments`, `/portal/team`, `/portal/profile`, `/portal/invoices`, case invoices, file version badges, breadcrumbs/user chip | Desktop+mobile live browser audit clean across 5 langs, 44px controls, RTL, clickable dashboard cards | Permission-aware nav/tab bar; responsive forms/lists | Cross-clinic, ceiling/anti-escalation, token kill, draft/foreign invoice 404, field redaction, actor/reason redaction, pending-approval clinic isolation | 168 satellite keys ×5, 7 permission labels ×5; 148 scopes | Unit 861; targeted integration 39 (PortalAccountTests 4); frontend 452; live Playwright+axe clean | Existing identity, CRM, finance, delivery/outbox, SaaS quota | Non-blocking boundaries only (roster lab-side, prefs cover outbox in-app, real settings fields, single clinic per membership by existing architecture) | PASS |
| 02 | Case Collaboration Center | COMPLETE | Case-scoped conversation/message domain: immutable Internal vs ClinicVisible, participants, threads/replies, mentions, read cursor, mute, edit revisions, soft withdrawal, idempotency, mutation/query stores | M140 `collab` schema: 6 tables + `MessageSequence`; fail-closed tenant filters; tested migration | `/api/v1/orgs/{orgId}/cases/{caseId}/collaboration/*` + `/api/v1/portal/cases/{caseId}/collaboration/*`: conversations, messages, replies, edit/withdraw, revisions, attachments download/remove, mention candidates, participants, read/mute, search, targeted SSE stream, eligible participants | `CaseCollaborationCenter` shared panel in lab Case 360 (`#case-collaboration`) + portal case page (`#portal-case-collaboration`); notifications and audit labels | Two-pane desktop / mobile list-thread flow; unmistakable audience banner + composer reminder; replies, mentions, attachments, history, withdraw, archive, draft preservation/retry, states | Validated 390x844 in fa/ar/en/de/ru list+thread on both surfaces; back nav, 44px targets, zero overflow | Actor/tenant/case/clinic/participant recheck; blind 404 internal for clinic; immutable visibility; mention audience; attachment revalidation; SSE targeted+revoked; notification prefs/mute; audit body redaction | 126 keys x5 `collaborationCenterStrings`; notification + audit labels x5; satellite parity clean | Unit 868; targeted integration 59 (CaseCollaboration 9) + AuthorizationMatrix 10; frontend verify 460 (35 files); live Playwright+axe 22 audits + functional clean | Existing auth/membership/portal scope, DigitalAsset/FileStore, CaseAssetLink, NotificationService/Preferences, CaseTrackingBroker, Audit outbox | Non-blocking: no email/push provider; single-instance SSE broker; plain-text content; upload busy-state (no byte progress) | PASS |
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

## Feature 02 completion log (2026-12-18)

Baseline: Module 01 complete at `dd6ccd39`. Module 02 discovery reused
`MembershipContext`/portal scope, `Case`/`CaseAssetLink`, hardened
`DigitalAssetService`/`IFileStore`, `NotificationService` + M139 portal
notification preferences, `CaseTrackingBroker` SSE, and `IAuditWriter` outbox.
No parallel file store, notification service, or realtime broker was created.

- **Domain / persistence (M140 `20261217195419_M140_CaseCollaborationCenter`):**
  schema `collab` with `Conversations`, `ConversationParticipants`, `Messages`,
  `MessageRevisions`, `MessageAttachments`, `MessageMentions`, and
  `MessageSequence`; fail-closed tenant filters on every new row; migration
  applied to dev `Morvariz_Platform_Dev` and via EF path in tests.
- **Backend:** `CollaborationService` enforces per-call actor/membership/
  token-version/org/account/portal-scope/case/clinic/participant gates;
  immutable `Internal` vs `ClinicVisible` audience; internal blind 404 to
  clinic; participant-gated internal threads; clinic-visible case-scoped;
  one-level root replies; authorized mentions with clinic staff identity
  redaction; per-membership read cursor + mute; edit within 15 min with
  append-only revisions; soft withdraw; `clientMessageId` idempotency;
  DB-sequence ordering + atomic conversation touch for concurrent sends;
  bounded pagination/search; attachment links to existing assets with
  revalidated downloads and unavailable-history metadata.
- **API:** staff and portal route surfaces under
  `/api/v1/orgs/{orgId}/cases/{caseId}/collaboration` and
  `/api/v1/portal/cases/{caseId}/collaboration`; full contract documented in
  `docs/features/feature-02-case-collaboration-center.md`.
- **Notifications/realtime:** new `collab-message`, `collab-reply`,
  `collab-mention` events in `NotificationEvents.Collaboration`; post-commit
  best-effort delivery with dedupe keys; portal collaboration preference
  enforced; conversation mute suppressed except mentions; targeted opaque SSE
  hints via existing broker with connect/signal/heartbeat authorization recheck
  and `access-revoked`; `CaseTrackingService` verifies clinic-visible scope
  before surfacing portal updates.
- **Frontend:** shared `CaseCollaborationCenter` panel embedded in lab Case 360
  and portal case page; mobile-first list/thread flow; audience banners and
  composer reminders; mention picker (keyboard/touch); attachment upload via
  existing endpoints with honest busy state and preview/download; edit/revision
  history/withdraw dialogs; archive/restore; mute; search/filter; SSE hook with
  reconnect + offline polling; notification/audit labels localized in all five
  locales.
- **Tests executed:** backend unit **868/868**; targeted integration **59/59**
  (new `CaseCollaborationTests` 9/9, existing portal suites, notification
  center, EF migration test); `AuthorizationMatrixTests` **10/10**; frontend
  `npm run verify` **460/460** (35 files), encoding 1932 clean, i18n 5296 base
  + 126 collaboration satellite keys x5 clean, permissions 148 scopes x5; live
  Playwright + axe dev verification: desktop 1440x900 + mobile 390x844 across
  fa/ar/en/de/ru on both surfaces (22 audit states: 0 axe, 0 overflow, 0 sub-44px
  targets), functional create/upload/mention/send/edit/withdraw/search/internal
  isolation/attachment preview/portal reply/SSE realtime all passed, 0 page
  errors or unexpected HTTP responses.
- **Boundaries:** documented in feature doc section 8 (no outbound case-email/
  push provider; single-instance in-process SSE broker; clinic-visible
  participation automatic; clinic mention suggestions omit lab identities;
  plain-text composer; upload busy-state because fetch exposes no byte progress).

## Files added/changed in Module 02

- `src/DentalLab.Domain/Collaboration/CaseCollaboration.cs` (new)
- `src/DentalLab.Application/Collaboration/` (new: contracts, policy, service, ports)
- `src/DentalLab.Infrastructure/Collaboration/CollaborationStore.cs` (new)
- `src/DentalLab.Infrastructure/Persistence/Configurations/CollaborationConfigurations.cs` (new)
- `src/DentalLab.Infrastructure/Persistence/Migrations/20261217195419_M140_CaseCollaborationCenter*.cs` (new)
- `src/DentalLab.Infrastructure/Persistence/OperationsDbContext.cs`, `OperationsDbContextModelSnapshot.cs`
- `src/DentalLab.Infrastructure/DependencyInjection.cs`
- `src/DentalLab.Application/Notifications/NotificationService.cs`
- `src/DentalLab.Application/Portal/CaseTrackingService.cs`
- `src/DentalLab.Api/Endpoints/CollaborationEndpoints.cs` (new), `Program.cs`
- `frontend/src/pages/CaseCollaborationCenter.tsx` (new), `CaseDetail.tsx`, `Portal.tsx`, `PortalUpdates.tsx`
- `frontend/src/components/collaborationUi.ts` (new), `useCollaborationStream.ts` (new), `ui.tsx` (TextArea ref typing)
- `frontend/src/i18n/collaborationCenterStrings.ts` (new), `strings.ts`, `eventLabels.ts`
- `frontend/src/notifications.ts`
- `tests/DentalLab.IntegrationTests/CaseCollaborationTests.cs` (new), `TestInfrastructure.cs` (`collab` reset schema)
- `tests/DentalLab.UnitTests/CollaborationPolicyTests.cs` (new)
- `frontend/src/components/collaborationUi.test.ts` (new), `frontend/src/i18n/collaborationCenterStrings.test.ts` (new)
- `docs/features/feature-02-case-collaboration-center.md` (new), `docs/features/feature-01-clinic-portal.md`, this tracker

## Continuation checklist (next session)

1. Begin **Feature 03 — Smart Prescription Builder** only after reading its full
   directive and inspecting existing intake/prescription/template code.
2. Produce the Section 29 technical plan and gap analysis before implementation;
   reuse existing intake/prescription schema, permission model, file and audit
   infrastructure without duplicating Module 01/02 capabilities.
3. Keep Module 01/02 surfaces functional and all commits local only (no push).

