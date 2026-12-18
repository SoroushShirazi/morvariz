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
- **Module 03 — Smart Prescription Builder:** `COMPLETE` (acceptance gate passed 2026-12-18;
  see `docs/features/feature-03-smart-prescription-builder.md`).
- **Module 04 — Case 360° Workspace:** `COMPLETE` (acceptance gate passed 2026-12-18;
  see `docs/features/feature-04-case-360-workspace.md`).
- **Next module:** Feature 05 — Advanced Production Optimization (`NOT STARTED`).
- **Rule in force:** Feature 05 begins only after Feature 04 acceptance (now
  satisfied). Sequential gate remains for every following module.

## Master tracker

| # | Feature | Status | Backend | Database | API | Frontend | UI/UX | Mobile | Security | Localization | Tests | Dependencies | Remaining Issues | Acceptance |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| 01 | Clinic Portal | COMPLETE | Granular portal permissions + 6 role presets, team lifecycle, history, profile/contacts, notification preferences, billing reads, dashboard, scoped search, pending-approval worklist, shipment list | M139 `PortalNotificationPreferences`; 6 new read methods; preset backfill | `/portal/{dashboard,approvals/pending,shipments,profile,contacts,notification-preferences,team,team/history,invoices}`; `/portal/cases` `q`/`sort`/`bucket` | `/portal`, `/portal/approvals`, `/portal/shipments`, `/portal/team`, `/portal/profile`, `/portal/invoices`, case invoices, file version badges, breadcrumbs/user chip | Desktop+mobile live browser audit clean across 5 langs, 44px controls, RTL, clickable dashboard cards | Permission-aware nav/tab bar; responsive forms/lists | Cross-clinic, ceiling/anti-escalation, token kill, draft/foreign invoice 404, field redaction, actor/reason redaction, pending-approval clinic isolation | 168 satellite keys ×5, 7 permission labels ×5; 148 scopes | Unit 861; targeted integration 39 (PortalAccountTests 4); frontend 452; live Playwright+axe clean | Existing identity, CRM, finance, delivery/outbox, SaaS quota | Non-blocking boundaries only (roster lab-side, prefs cover outbox in-app, real settings fields, single clinic per membership by existing architecture) | PASS |
| 02 | Case Collaboration Center | COMPLETE | Case-scoped conversation/message domain: immutable Internal vs ClinicVisible, participants, threads/replies, mentions, read cursor, mute, edit revisions, soft withdrawal, idempotency, mutation/query stores | M140 `collab` schema: 6 tables + `MessageSequence`; fail-closed tenant filters; tested migration | `/api/v1/orgs/{orgId}/cases/{caseId}/collaboration/*` + `/api/v1/portal/cases/{caseId}/collaboration/*`: conversations, messages, replies, edit/withdraw, revisions, attachments download/remove, mention candidates, participants, read/mute, search, targeted SSE stream, eligible participants | `CaseCollaborationCenter` shared panel in lab Case 360 (`#case-collaboration`) + portal case page (`#portal-case-collaboration`); notifications and audit labels | Two-pane desktop / mobile list-thread flow; unmistakable audience banner + composer reminder; replies, mentions, attachments, history, withdraw, archive, draft preservation/retry, states | Validated 390x844 in fa/ar/en/de/ru list+thread on both surfaces; back nav, 44px targets, zero overflow | Actor/tenant/case/clinic/participant recheck; blind 404 internal for clinic; immutable visibility; mention audience; attachment revalidation; SSE targeted+revoked; notification prefs/mute; audit body redaction | 126 keys x5 `collaborationCenterStrings`; notification + audit labels x5; satellite parity clean | Unit 868; targeted integration 59 (CaseCollaboration 9) + AuthorizationMatrix 10; frontend verify 460 (35 files); live Playwright+axe 22 audits + functional clean | Existing auth/membership/portal scope, DigitalAsset/FileStore, CaseAssetLink, NotificationService/Preferences, CaseTrackingBroker, Audit outbox | Non-blocking: no email/push provider; single-instance SSE broker; plain-text content; upload busy-state (no byte progress) | PASS |
| 03 | Smart Prescription Builder | COMPLETE | Declarative template/schema + closed condition AST + value validator + diff; template/version/lookup/draft/submission/amendment services; idempotent submit/amend using CaseService; org-configurable shade lookups | M141 `prescription` schema: 8 tables + filtered unique indexes (one Published/template, one Open amendment/submission, draft/submission idempotency, lookup kind/code) + fail-closed tenant filters | Staff `/api/v1/orgs/{orgId}/prescriptions/*` (templates/draft/validate/preview/publish/archive/duplicate/versions/compare/lookups/case panel/amendment request) + portal `/api/v1/portal/prescriptions/*` (templates/lookups/drafts/uploads/submissions/amendments) | Admin directory + lookup manager + builder (metadata, sections/fields, safe conditions/rules, preview, validate, publish, versions/compare) `/org/:orgId/prescriptions[/:templateId]`; clinic directory, guided fill/resume, detail, amendment `/portal/prescriptions/*`; staff Case 360 panel | Desktop builder with live desktop/mobile preview + validation report; mobile-first guided form step flow + review checklist + structured 422 jump-to-field + success snapshot; RTL logical layout | Validated 1440x900 + 390x844 in fa/ar/en/de/ru across 5 pages (50 audits): 0 axe, 0 overflow, 0 sub-44px controls, RTL/LTR correct | Creator/clinic/org-scoped drafts + blind 404; staged asset ownership/link validation; stale template 409; immutable published versions/snapshots; forged schema/keys rejected; structured 422; cross-tenant/cross-clinic/unauthorized/injection/double-submit/audit-redaction tests | New 5-locale satellite `prescriptionBuilderStrings` + notification/update labels; UI, validation, upload, tooth status and lookup copy in fa/ar/en/de/ru | Unit 875/875 (new engine 7); targeted integration 46/46 incl. `SmartPrescriptionTests` 5/5 + `AuthorizationMatrixTests` 10/10; frontend verify 472/472 (36 files); live Playwright+axe tag 6RQ86: 32 functional checks, 50 audits clean | Existing MembershipContext/permissions, CaseService, Catalog/Inventory, ToothNumbering, DigitalAssetService/IFileStore, NotificationService, audit outbox, UI/i18n/nav | Non-blocking boundaries: no outbound email/push; flat condition-group editor (nested AST readable in historical viewer); no auto-migration of old documents; lookup list page cap | PASS |
| 04 | Case 360° Workspace | COMPLETE | Read-only composition over Cases/Prescriptions/Collaboration/Files/Production/Quality/Approvals/Delivery/Finance via existing services + bounded read-only EF projection; no new domain entity/table; per-section Available/Forbidden/Unavailable; server-derived explainable attention; allowed-only action descriptors; cursor timeline with server-side visibility filtering | No migration (read-only over existing tables) | Staff `/api/v1/cases/{id}/workspace`, `/timeline`, `/attention` (`cases.read`); portal `/api/v1/portal/cases/{caseId}/workspace`, `/timeline`, `/attention` (`portal.read` + clinic scope) | Staff `/org/:orgId/cases/:caseId/workspace` linked from CaseDetail header + Cases desktop/mobile list; portal `/portal/cases/:caseId/workspace` linked from portal case page; embedded CasePrescriptionsPanel + CaseCollaborationCenter, portal snapshot, files upload/download, timeline load-more | Responsive mobile-first workspace; distinct Forbidden/Unavailable/empty states; 44px targets; logical RTL/LTR; wrapped content | Live 1440x900 + 390x844 in fa/ar/en/de/ru on both surfaces (20 audits): 0 axe, 0 overflow, 0 sub-44px, 0 dir/lang issues | Blind 404 cross-clinic/cross-tenant; branch-scope 404; portal internal data/identities/counts/detail stripped; forbidden financial isolated; allowlisted DTOs | `case360Strings.ts` 299 keys x5 merged into strings.ts; dynamic labels + server-English fallback for unknown/missing attention params | Unit 891/891 (new policy 16); targeted integration 41/41 incl. CaseWorkspaceTests 5/5 (Scenarios A-E); frontend verify 492/492 (38 files, +20) + encoding/i18n/permissions/build clean; live Playwright+axe tag B9BRA 52 checks + 20 audits clean | Existing Modules 01-03 services/panels/endpoints, DigitalAsset/FileStore, Finance/CaseTracking/Collaboration/Production/Quality/Shipment services, UI/i18n/nav | Non-blocking: full ArchitectureTests retain 6 pre-existing failures outside Module 04; workspace file preview bounded to 5 recent; attention fallback English for future codes/missing params; no new outbound provider | PASS |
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

## Feature 03 completion log (2026-12-18)

Baseline: Module 01 complete at `dd6ccd39`; Module 02 complete at `88e90b66`.
Completion increment adds:

- **Domain / persistence (M141 `20261217213124_M141_SmartPrescriptionBuilder`):**
  new `prescription` schema with 8 tables (`Templates`, `TemplateVersions`,
  `LookupOptions`, `Drafts`, `Submissions`, `SubmissionValues`,
  `SubmissionAttachments`, `AmendmentRequests`), filtered unique indexes (one
  Published version per template, one Open amendment per submission,
  idempotency unique scopes, lookup kind/code) and fail-closed tenant query
  filters in `OperationsDbContext`. Applied to `Morvariz_Platform_Dev`; test
  database resets include the `prescription` schema.
- **Declarative engine:** data-only schema and closed condition AST with no JS/
  SQL/eval; 19 field types; visibility/requiredWhen/cross-field rules; strict
  publication checks (sections, required fields, 5-locale translations, options,
  bindings, shade-system references, attachment allowlists/limits, cycles);
  server value validation/normalization with hidden-field dropping, bound case
  extraction, canonical FDI teeth, foreign-option/catalog/material/shade checks;
  schema diff/compatibility; structured field/path issue outcomes mapped to 422.
- **Services/API:** template CRUD lifecycle, draft versions, preview, strict
  validation, publish, archive, duplicate, immutable version history/detail and
  compare; org shade lookup add/update; clinic discovery/drafts/validation/
  discard/idempotent submit; staged upload/download through hardened
  `DigitalAssetService`; immutable submission snapshots returned with exact
  historical schema; staff case panel + amendment request; clinic amendment
  submit through `CaseService.AmendPrescriptionIntakeAsync` (new revision,
  snapshot preservation, case line update, Accepted→Submitted, quality-release
  restriction, case event/audit/notifications). Delivered via
  `PrescriptionEndpoints.cs` on staff `/api/v1/orgs/{orgId}/prescriptions/*` and
  portal `/api/v1/portal/prescriptions/*`.
- **Frontend:** admin directory with search/filter/create/duplicate/archive and
  shade lookup manager; builder with metadata/sections/field library/quick-add,
  per-field inspector (types, localized labels/help/placeholders, bindings,
  options, validation limits, conditions, attachment config, shade link),
  cross-field rule editor, desktop/mobile live preview + server preview run,
  validation report, publish notes, version history/detail/compare; portal
  directory/drafts/submissions, guided mobile-first fill with dynamic renderer,
  FDI/Universal/Palmer tooth display over canonical FDI values, cascading shade,
  material/catalog lookups, uploads/downloads, draft save/resume, validate,
  structured 422 jump-to-field, review checklist, real-case submit success;
  submission detail/amendment screens; staff `CasePrescriptionsPanel` in
  `CaseDetail`; staff/portal navigation entries; notification/update labels.
- **Localization/accessibility:** `prescriptionBuilderStrings.ts` 287 keys ×5
  merged into `strings.ts`; notification/event labels; fa/ar RTL with logical
  layout; en/de/ru LTR; 44px interactive targets; semantic labels/fieldsets/
  alerts/status; tooth chart contained in an LTR horizontal-scroll wrapper.
- **Boundaries:** documented in feature doc section 7 (no outbound email/push;
  flat condition-group builder editor while nested AST stays readable;
  historical docs are never auto-migrated; existing catalog/inventory lookup
  page caps).

### Tests executed

- Backend unit **875/875** passed (`PrescriptionEngineTests` 7/7 new).
- Targeted integration **46/46** passed in the final combined run, including
  new `SmartPrescriptionTests` **5/5** and existing `CaseCollaborationTests`,
  `PortalAccountTests`, `PortalCollaborationTests` and
  `AuthorizationMatrixTests` **10/10**.
- Frontend `npm run verify` **472/472** tests (36 files), encoding clean,
  i18n base 5296 keys ×5 + 287 satellite keys ×5 clean, permissions 148 scopes
  labelled, TypeScript + production build pass.
- Live dev browser (real API + Vite, Playwright + axe, tag `6RQ86`):
  **32 functional checks** passed across clinic fill/upload/save/resume/422/
  validate/submit, staff revision request, clinic amendment revision 2 with new
  upload and snapshot preservation, lookup add, builder draft/validate/preview/
  publish/compare and historical snapshot rendering; **50 audits** (5 pages ×
  fa/ar/en/de/ru × desktop 1440x900 + mobile 390x844) with **0 axe violations,
  0 overflow, 0 sub-44px controls, correct RTL/LTR**; 0 page errors.

## Files added/changed in Module 03

- `src/DentalLab.Domain/Prescriptions/PrescriptionDomain.cs` (new)
- `src/DentalLab.Application/Prescriptions/` (new: `PrescriptionSchema.cs`,
  `PrescriptionConditionEvaluator.cs`, `PrescriptionSchemaValidator.cs`,
  `PrescriptionValueValidator.cs`, `PrescriptionSchemaDiff.cs`,
  `PrescriptionContracts.cs`, `PrescriptionLookupService.cs`,
  `PrescriptionTemplateService.cs`, `PrescriptionSubmissionService.cs`,
  `Ports/PrescriptionStores.cs`)
- `src/DentalLab.Infrastructure/Prescriptions/PrescriptionStore.cs` (new)
- `src/DentalLab.Infrastructure/Persistence/Configurations/PrescriptionConfigurations.cs` (new)
- `src/DentalLab.Infrastructure/Persistence/Migrations/20261217213124_M141_SmartPrescriptionBuilder*.cs` (new)
- `src/DentalLab.Infrastructure/Persistence/OperationsDbContext.cs`, `OperationsDbContextModelSnapshot.cs`
- `src/DentalLab.Infrastructure/DependencyInjection.cs`
- `src/DentalLab.Application/Cases/CaseService.cs` (`AmendPrescriptionIntakeAsync`)
- `src/DentalLab.Application/Files/DigitalAssetService.cs` (prescription staging upload)
- `src/DentalLab.Application/Notifications/NotificationService.cs`
- `src/DentalLab.Api/Endpoints/PrescriptionEndpoints.cs` (new), `Program.cs`
- `frontend/src/components/prescriptions/` (new: `model.ts`, `condition.ts`,
  `helpers.ts`, `PrescriptionFormRenderer.tsx`,
  `PrescriptionTemplateEditors.tsx`, `CasePrescriptionsPanel.tsx`,
  `prescriptions.test.ts`)
- `frontend/src/pages/PrescriptionTemplates.tsx`,
  `PrescriptionTemplateBuilder.tsx`, `PortalPrescriptions.tsx`,
  `PortalPrescriptionFill.tsx` (new)
- `frontend/src/components/studio/ToothSelection/` (`fdi.ts` notation helper,
  `ToothButton.tsx`, `ToothArchMap.tsx`)
- `frontend/src/i18n/prescriptionBuilderStrings.ts` (new), `strings.ts`
- `frontend/src/App.tsx`, `pages/Portal.tsx`, `pages/PortalUpdates.tsx`,
  `pages/CaseDetail.tsx`, `components/layout.tsx`, `components/navMeta.ts`,
  `components/navMeta.test.ts`, `notifications.ts`, `notifications.test.ts`
- `tests/DentalLab.UnitTests/PrescriptionEngineTests.cs` (new)
- `tests/DentalLab.IntegrationTests/SmartPrescriptionTests.cs` (new),
  `TestInfrastructure.cs` (`prescription` reset schema)
- `docs/features/feature-03-smart-prescription-builder.md` (new), this tracker

## Feature 04 completion log (2026-12-18)

Baseline: Module 03 complete at `38b3a27e`; Modules 01/02 complete at
`dd6ccd39` / `88e90b66`. Completion increment adds (no DB migration):

- **Backend composition:** new `CaseWorkspaceContracts`, `CaseWorkspaceService`,
  `CaseWorkspaceStore` port + read-only EF implementation, and
  `CaseWorkspaceEndpoints` mapped at `/api/v1/cases/{id}/workspace*` and
  `/api/v1/portal/cases/{caseId}/workspace*`. Section contract distinguishes
  `Available` (including empty data), `Forbidden`, and `Unavailable`; per-section
  runner isolates failures. Server-side attention policy produces explainable
  priority/code/reason/parameters/links from persisted facts only. Actions are
  allowed-only descriptors linking to existing owning workflows/anchors.
  Cursor timeline sources: case events, prescription submissions + amendment
  requests, collaboration conversations/messages, case notes, portal-visible
  files, approvals, shipment milestones, invoices/payments; portal filtering
  is applied before pagination and strips identities/details/counts/statuses
  not clinic-visible. Portal production/quality are `Forbidden`; portal finance
  requires `portal.invoices.read` and excludes drafts.
- **Frontend:** new `Case360WorkspacePage` + `PortalCaseWorkspacePage` route
  pages; staff route linked from CaseDetail header and Cases desktop/mobile
  rows; portal route linked from portal case page. Reuses `CasePrescriptionsPanel`
  (optional anchor/onChanged) and `CaseCollaborationCenter`, Module 03 portal
  snapshot detail + `PrescriptionSnapshotFields`, existing multipart file
  uploads/downloads and module timeline panels. New pure helpers/parts under
  `frontend/src/components/case360/`. New 5-locale satellite
  `case360Strings.ts` (299 keys x5) merged into `strings.ts`. PortalShell
  breadcrumb links raised to 44px minimum targets.
- **Tests executed:** backend unit **891/891** (new `CaseWorkspacePolicyTests`
  16/16); targeted integration **41/41** including new `CaseWorkspaceTests`
  **5/5** (Scenarios A–E: composition, portal safety/isolation, role/branch/
  tenant permissions, simulated section outage, prescription amendment +
  timeline pagination) with AuthorizationMatrix, SmartPrescription,
  CaseCollaboration, CaseTracking, DesignApproval and CaseFlow regressions;
  frontend `npm run verify` **492/492** (38 files; new 20 tests), encoding 1977
  files clean, i18n base 5296 + satellite 299 keys x5 clean, permissions 148
  scopes labelled, typecheck + build pass.
- **Live dev verification (Playwright + axe, tag `B9BRA`):** 52/52 functional
  checks passed on real API/Vite with staff entry from CaseDetail link and
  portal entry from portal case page link, all module sections populated,
  timeline load-more on both surfaces, portal clinic-safety token checks and
  0 page errors; 20/20 audits clean across 2 pages x 5 locales x desktop
  1440x900 + mobile 390x844 (0 axe violations, 0 overflow, 0 sub-44px,
  0 RTL/LTR/language mismatches).
- **Known pre-existing outside scope:** full ArchitectureTests still has 6
  failures (KnownBoundary allowlist items on existing partner/integration/saas
  endpoints and DI scopes, TokenStorageContract frontend scan, and
  ModuleBoundary pre-existing edges across Collaboration/Dispatch/Finance/
  Identity/Intake/Inventory/Licensing/Portal). Module 04 added only deliberate
  curated `Cases -> Collaboration` and `Cases -> Prescriptions` matrix edges.
- **Boundaries:** see `docs/features/feature-04-case-360-workspace.md`
  section 7 (no new schema/duplicate domains, no future modules, bounded file
  preview, unknown attention code fallback, portal omit internal sections).

## Files added/changed in Module 04

- `src/DentalLab.Application/Cases/CaseWorkspaceContracts.cs` (new)
- `src/DentalLab.Application/Cases/CaseWorkspacePolicies.cs` (new)
- `src/DentalLab.Application/Cases/CaseWorkspaceService.cs` (new)
- `src/DentalLab.Application/Cases/Ports/CaseWorkspaceStore.cs` (new)
- `src/DentalLab.Infrastructure/Cases/CaseWorkspaceStore.cs` (new)
- `src/DentalLab.Api/Endpoints/CaseWorkspaceEndpoints.cs` (new)
- `src/DentalLab.Api/Program.cs`, `src/DentalLab.Infrastructure/DependencyInjection.cs`
- `frontend/src/components/case360/model.ts` (new),
  `Case360Parts.tsx` (new), `case360.test.tsx` (new)
- `frontend/src/pages/Case360Workspace.tsx` (new)
- `frontend/src/i18n/case360Strings.ts` (new), `case360Strings.test.ts` (new)
- `frontend/src/i18n/strings.ts`, `App.tsx`, `pages/CaseDetail.tsx`,
  `pages/Cases.tsx`, `pages/Portal.tsx`,
  `components/prescriptions/CasePrescriptionsPanel.tsx`
- `tests/DentalLab.UnitTests/CaseWorkspacePolicyTests.cs` (new)
- `tests/DentalLab.IntegrationTests/CaseWorkspaceTests.cs` (new)
- `tests/DentalLab.ArchitectureTests/ModuleBoundaryTests.cs` (curated edges)
- `docs/features/feature-04-case-360-workspace.md` (new), this tracker

## Continuation checklist (next session)

1. Begin **Feature 05 — Advanced Production Optimization** only after reading
   its full directive and inspecting existing scheduling/forecasting/production
   code; Module 04 is complete and Feature 05 remains `NOT STARTED`.
2. Preserve Modules 01–04 surfaces and real API/i18n/a11y guarantees; reuse
   existing authorization, scheduling, equipment, quality and audit
   infrastructure without duplicating domains.
3. Keep all commits local only (no push); re-run evidence-backed verification
   before updating tracker status.
4. Treat the 6 pre-existing ArchitectureTests failures as separate baseline
   debt; add Module 05 edges to the curated matrix only when deliberate.

