# Feature 04 — Case 360° Workspace

**Status:** `COMPLETE` (acceptance gate passed 2026-12-18)
**Module:** 04 of 20 — Case 360° Workspace
**Migration:** None (read-only composition; no new tables)
**Routes:** staff `/api/v1/cases/{id}/workspace*` and `/org/:orgId/cases/:caseId/workspace`; clinic `/api/v1/portal/cases/{caseId}/workspace*` and `/portal/cases/:caseId/workspace`

## 1. Discovery summary

Prerequisites: Module 01 (`dd6ccd39`), Module 02 (`88e90b66`), and Module 03
(`38b3a27e`) were complete. Discovery inspected the real owning-module services
and stores (not only folders): Cases/CaseService, Portal/PortalService/
CaseTrackingService/PortalBillingService, Prescriptions/PrescriptionSubmissionService,
Collaboration/CollaborationService, Files/DigitalAssetService, Production/
ProductionService/ManufacturingService, Quality/QualityReleaseService/
NonconformanceService/QualityHoldService, DesignApprovalService/
DesignRevisionService, Dispatch/ShipmentService, Finance/FinanceService and
the existing permission catalog (148 scopes).

**Real gaps addressed:** there was no unified, read-only Case 360 composition
across modules; no server-computed explainable attention list; no actionable
role-aware action descriptors; no unified, server-filtered cursor timeline
combining case records with prescriptions, files, collaboration, approvals,
shipment milestones and finance; and no clinic-safe 360 view distinct from
existing single-module panels. Module 04 reuses existing panels and command
endpoints instead of duplicating domains.

## 2. Architecture and read-only composition

- **No new schema/migration/entity.** `CaseWorkspaceStore` (Infrastructure)
  is a read-only EF projection over existing tables; it never writes or owns
  business rows. All commands remain in their owning modules.
- **Application composition:** `CaseWorkspaceService` composes existing module
  services/ports and enforces the primary gate first:
  - Staff: `cases.read` + `CaseService.GetAsync` (organization, branch scope,
    not-found handling).
  - Portal: `portal.read` + `PortalService.GetMyCaseAsync` (clinic scope,
    account/org gate) plus explicit case clinic check.
- **Section contract:** `CaseWorkspaceSection<T>(Status, Data, ErrorCode)`:
  - `Available` — data loaded, including legitimate empty data when no records
    exist.
  - `Forbidden` — caller lacks the owning permission (`forbidden`).
  - `Unavailable` — a section source failed (`section_unavailable`); isolated
    per section by `CaseWorkspaceSectionRunner` so one optional failure never
    breaks the workspace or fabricates empty success.
- **Section gates:** prescription/files/collaboration/production/quality/
  approvals/delivery/financial each enforce their owning permission or service
  gate: `cases.read`, `assets.read`, collaboration actor gate
  (`messages.internal` / `messages.customer` / portal scope), `tasks.read`,
  `quality.read`, `cases.read` for approvals (existing rule), `shipping.read`,
  `finance.read`; portal finance requires `portal.invoices.read` and excludes
  drafts. Portal production/quality are explicitly `Forbidden`.
- **Header/overview:** real Case status/priority/due date/clinic/patient ref,
  assigned member/branch/categories (staff only; null/omitted for portal),
  prescription reference/version/revision, last activity derived from real
  persisted facts. Stage and due-state are derived labels; **no health scores**.
  Portal overview uses the clinic-safe tracking customer status and milestones
  (never internal production/quality-derived stage codes).
- **Attention policy (server-side, explainable):** stable `Code`, `Priority`
  (High/Medium/Low), `Category`, `Section`, English `Reason`, factual
  `Parameters`, optional `RelatedId`/`RelatedType`/`Href`. Sources are real
  persisted/accessible facts only: due overdue/soon, awaiting acceptance,
  accepted unassigned, missing linked source files, open prescription
  amendment, unread accessible conversations, blocked/overdue production tasks,
  active quality hold, failed/review-pending inspection, missing rework,
  open NCR, pending/restricted/rejected latest release, open design revision
  requests, failed/returned shipments, overdue unpaid visible invoices. Portal
  receives only clinic-safe items (no internal task/quality/file/approval
  revision items or internal routes).
- **Actions policy:** server-generated allowed-only descriptors linking to
  owning workflows/anchors (`#workspace-*` / `#portal-workspace-*` or existing
  CaseDetail/portal/prescription routes). No duplicate mutation endpoints were
  added; role/terminal/org-writable gates determine availability.
- **Timeline composition:** unified cursor-paginated rows from:
  - `CaseEvents` (permission filtered; portal explicit clinic-visible allowlist;
    synthesized/duplicate `prescription.*`, `case.design-approved`,
    `case.asset-attached`, `case.asset-link` excluded; task/quality/asset event
    categories require their owning permissions in SQL for staff; portal
    whitelist applied in SQL before paging).
  - `PrescriptionSubmissions` + `PrescriptionAmendmentRequests` (portal clinic
    scoped).
  - `CaseMessages` + `CaseConversations` (portal only `ClinicVisible` +
    `Published`; staff internal requires active participant; clinic-visible
    requires `messages.customer`).
  - `CaseNotes` (portal Message kind only; internal decision/approval notes
    excluded).
  - `CaseAssetLinks` + `DigitalAssets` (portal only `PortalVisible` links;
    version labels).
  - `DesignApprovals` (portal only assets linked portal-visible; exact asset
    version label; staff identities never sent to portal).
  - `Shipments` lifecycle milestones (clinic scoped).
  - `Invoices`/`Payments` (portal clinic scoped and excludes draft invoices;
    requires `portal.invoices.read`; staff requires `finance.read`).
  Cursor is an opaque keyset tuple (`occurredAtUtc` ticks + source key),
  newest-first, deduplicated source keys; invalid cursor returns 422. Portal
  rows are all `CLINIC_VISIBLE`, actor membership ID/name is nulled, case-event
  details are stripped, and actor side is reduced to Clinic/Lab/System.
- **Files detail:** workspace returns bounded recent files (up to 5) with
  version chain/latest marker, role, portal-visibility (staff), uploader
  (staff), size; full download/upload reuse existing owning endpoints.

## 3. API surface

Staff (`perm:cases.read`; branch scope via CaseService):
- `GET /api/v1/cases/{id}/workspace?lang=`
- `GET /api/v1/cases/{id}/workspace/timeline?cursor=&limit=` (limit 1–50,
  default 20)
- `GET /api/v1/cases/{id}/workspace/attention`

Clinic portal (`perm:portal.read`; clinic scope via PortalService):
- `GET /api/v1/portal/cases/{caseId}/workspace?lang=`
- `GET /api/v1/portal/cases/{caseId}/workspace/timeline?cursor=&limit=`
- `GET /api/v1/portal/cases/{caseId}/workspace/attention`

Unknown/foreign-tenant/other-clinic cases return blind 404. All responses use
application DTOs only.

## 4. Frontend and mobile UX

- **Staff route:** `/org/:orgId/cases/:caseId/workspace`
  (`Case360WorkspacePage`); linked from the CaseDetail header action and from
  both desktop and mobile rows of the Cases list. CaseDetail remains intact.
- **Portal route:** `/portal/cases/:caseId/workspace`
  (`PortalCaseWorkspacePage`); linked from the portal case page header action.
- **Composition:** `Page` header with status/priority/prescription chips +
  factual header grid; overview strip (stage, due state, attention count,
  clinic-safe milestones); attention list with localized explainable reasons
  and links; allowed actions bar; embedded existing panels:
  - Staff prescriptions → `CasePrescriptionsPanel` (anchor
    `workspace-prescriptions`, refresh callback).
  - Staff/portal collaboration → `CaseCollaborationCenter` (`lab` / `portal`
    modes, existing permission-gated props, anchors `workspace-collaboration`
    / `portal-workspace-collaboration`).
  - Portal prescription → summary from workspace + immutable snapshot and
    attachments from existing `GET /portal/prescriptions/submissions/{id}`
    via `PrescriptionSnapshotFields`, with open-amendment note/action.
  - Files & versions: bounded list, download buttons (existing staff/portal
    file content endpoints), upload form using existing multipart endpoints
    when the server-allowed action is present.
  - Production / quality (staff): tasks/operations/allocations and
    inspections/observations/releases/NCRs/active holds with real counts.
  - Approvals: exact asset version, pinned marker, portal visibility (staff),
    revision requests with tooth/status/body/resolution.
  - Delivery: persisted shipments, status/method/tracking/address/proof/failure/
    return/receiver and dates.
  - Financial: currency totals, overdue count, invoices and payments formatted
    via existing localization; portal only sees its own issued/partially paid
    invoices (API excludes drafts).
  - Timeline: preview 10 items + cursor "Load more" (`mergeTimelinePages`
    dedupes IDs); localized event labels and detail; staff visibility pill and
    actor name; portal actor side only.
- **Section states:** Available-empty shows honest empty copy; Forbidden and
  Unavailable are visually and semantically distinct (Unavailable includes
  retry); portal omits production/quality sections entirely.
- **Localization:** new satellite `case360Strings.ts` with 299 keys ×5
  (fa/en/ar/de/ru), merged into `strings.ts`; dynamic helpers localize stage,
  due, milestone, priority, status, event, category, action and attention
  reasons with server-English fallback when a factual parameter is missing.
- **Responsive/RTL:** logical spacing utilities, wrapping/min-w-0 layout,
  no fixed-width overflow; 44px minimum targets; semantic headings (h1 from
  Page, h2 sections, h3 subsections); semantic status/alert regions.
  PortalShell breadcrumb links were raised to 44px minimum targets to keep
  nested portal routes compliant.

## 5. Security, roles, and isolation

- Technician-style role (`cases.read` + `tasks.read` only) receives Forbidden
  for files/collaboration/quality/delivery/finance and only allowed actions;
  `cases.read`-only role also gets Forbidden production; role without
  `cases.read` gets 403 from all staff workspace routes.
- Branch-scoped staff get blind 404 for another branch's case and 200 for their
  branch. Cross-organization staff get 404.
- Portal clinic B gets blind 404 for clinic A's case on workspace/timeline/
  attention. Portal users never receive staff identities, assigned/branch
  data, internal messages/notes/files/tasks/quality/revision requests,
  internal counts or case-event detail text.
- Portal without `portal.invoices.read` still loads the workspace, receives
  `Forbidden` financial (not empty success), no finance timeline rows/actions/
  attention; its prescriptions/files/collaboration remain available.
- Cross-clinic/cross-tenant IDs are not echoed in 404s beyond the blind
  request id convention; DTOs are allowlisted application contracts.

## 6. Verification evidence (2026-12-18)

- **Backend unit:** `dotnet test tests/DentalLab.UnitTests` — **891/891**
  passed (new `CaseWorkspacePolicyTests` 16/16 covering section runner,
  derivation, attention explainability/permissions/latest-release logic,
  timeline action visibility and categories).
- **Targeted integration regression:** **41/41** passed across
  `CaseWorkspaceTests` (5/5 Scenarios A–E), `SmartPrescriptionTests`,
  `AuthorizationMatrixTests`, `CaseCollaborationTests`, `CaseTrackingTests`,
  `DesignApprovalTests`, `CaseFlowTests`. Scenarios cover cross-module staff
  composition, portal clinic safety/isolation/denial-vs-empty, role/branch/
  tenant permissions, simulated section outage (`Unavailable` without breaking
  workspace, distinct from `Forbidden`/empty), prescription revision flow and
  cursor pagination/visibility/version accuracy.
- **Frontend:** `npm run verify` exit 0 — **492/492** tests (38 files; new
  `case360.test.tsx` 17 + `case360Strings.test.ts` 3), encoding 1977 files
  clean, i18n base 5296 keys + 299 satellite keys ×5 clean, permissions 148
  scopes labelled, TypeScript and production build pass.
- **Live dev verification (Playwright + axe, tag `B9BRA`):** real API (5199) +
  Vite (5173) + seeded dev case: **52/52 functional checks** passed — staff
  workspace loaded from CaseDetail link, Cases list workspace link present,
  all module sections populated, staff timeline load-more increased items,
  portal workspace loaded from portal case page link, portal clinic-safe
  content verified with internal tokens absent, no internal production/quality
  sections, portal timeline load-more increased items while staying clinic-safe;
  0 page errors. **20/20 audits** clean (2 pages × 5 locales fa/ar/en/de/ru ×
  desktop 1440×900 + mobile 390×844): **0 axe violations, 0 overflow, 0
  sub-44px targets, 0 RTL/LTR/language mismatches**.
- **Pre-existing architecture suite note:** the full ArchitectureTests project
  still has 6 failures unrelated to Module 04 (KnownBoundary allowlist debt on
  partner/integration/saas endpoints and ports, TokenStorageContract frontend
  scan, and pre-existing cross-module edges in Collaboration/Dispatch/Finance/
  Portal etc.). The Module 04 addition updated the curated Application module
  matrix with deliberate `Cases -> Collaboration` and `Cases -> Prescriptions`
  composition edges; no Module 04 file appears in the remaining failures.

## 7. Boundaries and non-goals

- No new database tables/migration; no duplicate domain entities or workflow
  state. No future modules (production optimization, CAPA/advanced quality,
  job costing, advanced delivery, etc.).
- Attention reasons have localized templates in five locales with factual
  parameters; unknown/future codes and missing required parameters fall back to
  the server-authored English reason (never blank/fabricated).
- Portal workspace omits production/quality sections; full module workflows
  remain on their owning pages. Workspace files list is bounded to recent
  entries by design; downloads/uploads use existing owning endpoints.
- Live verification asserts UI/API behavior for the seeded owner and portal
  owner roles plus integration-tested restricted roles; no separate live pass
  was run for every custom role combination because the automated integration
  suite covers those role/isolation scenarios with real HTTP + SQL.
- Outbound email/push and realtime collaboration behavior are inherited from
  Modules 02/03 and not re-implemented here.

## 8. Files added/changed

Backend:
- `src/DentalLab.Application/Cases/CaseWorkspaceContracts.cs` (new)
- `src/DentalLab.Application/Cases/CaseWorkspacePolicies.cs` (new)
- `src/DentalLab.Application/Cases/CaseWorkspaceService.cs` (new)
- `src/DentalLab.Application/Cases/Ports/CaseWorkspaceStore.cs` (new)
- `src/DentalLab.Infrastructure/Cases/CaseWorkspaceStore.cs` (new)
- `src/DentalLab.Api/Endpoints/CaseWorkspaceEndpoints.cs` (new)
- `src/DentalLab.Api/Program.cs`
- `src/DentalLab.Infrastructure/DependencyInjection.cs`

Frontend:
- `frontend/src/components/case360/model.ts` (new)
- `frontend/src/components/case360/Case360Parts.tsx` (new)
- `frontend/src/components/case360/case360.test.tsx` (new)
- `frontend/src/pages/Case360Workspace.tsx` (new)
- `frontend/src/i18n/case360Strings.ts` (new, 299 keys ×5)
- `frontend/src/i18n/case360Strings.test.ts` (new)
- `frontend/src/i18n/strings.ts` (merge satellite)
- `frontend/src/App.tsx` (lazy routes)
- `frontend/src/pages/CaseDetail.tsx` (workspace link)
- `frontend/src/pages/Cases.tsx` (desktop+mobile workspace links)
- `frontend/src/pages/Portal.tsx` (workspace link + 44px breadcrumb link)
- `frontend/src/components/prescriptions/CasePrescriptionsPanel.tsx`
  (optional anchor + onChanged callback for workspace reuse)

Tests/docs:
- `tests/DentalLab.UnitTests/CaseWorkspacePolicyTests.cs` (new)
- `tests/DentalLab.IntegrationTests/CaseWorkspaceTests.cs` (new)
- `tests/DentalLab.ArchitectureTests/ModuleBoundaryTests.cs` (curated
  composition edges)
- `docs/features/feature-04-case-360-workspace.md` (new)
- `docs/product-expansion/implementation-status.md`
