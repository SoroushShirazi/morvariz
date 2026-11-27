# Interactive Dental Case Presentation

Status: implemented and verified. Read-only composition over existing case,
chart, asset, design, production, quality, inventory, shipment and portal
services. No new tables, no schema migration, no artifact storage.

## Route and entry points

| Audience | Route | Entry |
|---|---|---|
| Laboratory staff | `/org/:orgId/cases/:caseId/presentation` | **Case presentation** in the case detail header |
| Clinic user | `/portal/cases/:caseId/presentation` | **Case presentation** in the portal case detail header |

The presentation does not replace the case detail, chart, studio, production or
portal surfaces. It composes their authorized data for review and discussion.

## Audience model (backend-enforced)

The two audiences have separate endpoints with separate policies. There is no
audience toggle in the UI that could widen access.

| Audience | Endpoint | Policy | Scope |
|---|---|---|---|
| Internal | `GET /api/v1/orgs/{orgId}/cases/{caseId}/presentation` | `cases.read` | caller's organization membership |
| Clinic | `GET /api/v1/portal/cases/{caseId}/presentation` | `portal.read` | server-forced `PortalClinicId` must equal the case clinic |

Additional internal sections are gated inside the service:

| Section | Permission |
|---|---|
| Assets / media / models / documents | `assets.read` |
| Design handoffs / production | `tasks.read` |
| Quality inspections and holds | `quality.read` |
| Material movements | `inventory.read` |
| Shipments | `shipping.read` |

A missing permission removes the rows **and** records the section in
`unavailable`; the core case and chart remain visible. A clinic membership has
no internal section permissions, so production, quality, materials, design
approvals and revision requests are `null` in the clinic response by
construction. The clinic response also drops internal case notes, line notes,
asset SHA-256/version metadata and exposes assets only through
`/portal/cases/{caseId}/files/{assetId}/content`.

Patient-facing/public presentation is intentionally **not** implemented. The
product has no verified patient identity, consent or patient-portal foundation,
so exposing patient-scoped content would be unsafe.

## What it reads

| Concept | Authoritative source |
|---|---|
| Case identity, status, clinic, patient reference, notes | `cases.Cases` |
| Tooth / restoration lines | `cases.CaseLines` + `CaseChartService` (FDI-derived, no invented findings) |
| Case assets and versions | `files.DigitalAssets` + `files.CaseAssetLinks` |
| Design handoffs | `cases.DesignHandoffs` (exact asset version, optional source revision) |
| Design approvals / revision requests | `cases.DesignApprovals`, `cases.DesignRevisionRequests` |
| Production tasks / operations | `cases.ProductionTasks`, `cases.ProductionOperations` |
| Quality evidence | `cases.QualityInspections`, `quality.QualityHolds` |
| Material traceability | `inventory.StockMovements` + `inventory.InventoryItems` |
| Shipments | `dispatch.Shipments` (internal) / portal shipment projection (clinic) |
| History | `cases.CaseEvents` (internal) / case lifecycle timestamps (clinic) |
| Clinic conversation | `cases.CaseNotes` where `Kind = Message` |

## API response shape

`CasePresentation` (application read model, not a database entity):

- `caseId`, `caseNumber`, `status`, `priority`, `dueDate`, `createdAtUtc`,
  `generatedAtUtc`
- `audience` (`internal` | `clinic`) and `isLive = true`
- `clinicName`, `dentistName`, `patientRef`, optional `objective`
  (internal only), `restorationSummary`
- `chart` (the existing chart contract) and flattened `lines`
- `assets` with a ready-to-use authorized `contentPath`
- `design` (`activeHandoff`, `handoffs`, `approvals`, `revisions`)
- `production` (tasks with recorded operations, workcell/equipment names,
  blocker codes) — internal only
- `quality` (inspections, active holds) — internal only
- `materials` — internal only
- `shipments`
- `timeline` (event action, detail, timestamp, category)
- `messages` (clinic conversation) — clinic only
- `permissions` (`canDownloadAssets`, `canOpenStudio`, `canComment`, `canUse3D`)
- `unavailable` (permission-scoped sections that were omitted)

## Presentation sections

Overview · Dental chart · Restorations · Clinical media · Digital models ·
Design and revisions · Production · Quality · Documents · Timeline ·
Discussion (clinic) · Shipments.

Sections are only listed when their data exists. Empty sections are not shown
just to fill navigation. The selected section is stored in `?section=` so the
state survives reload and browser back/forward.

The dental chart reuses `Odontogram`, `ToothTable`, `ChartToolbar`,
`ChartLegend` and `ToothDetailPanel` from the existing chart page. Tooth
selection drives the shared inspector. No filename- or geometry-based
tooth-to-asset association is performed.

The media gallery fetches every thumbnail through the authorized content
endpoint (`apiDownload`) and never exposes a storage URL. The full preview uses
the same authorized bytes in a dialog with metadata (type, size, version,
timestamp, SHA-256 where available).

The digital model viewer reuses `CadCamPreview` → `ModelViewport` (the single
Three.js lifecycle) and loads the mesh only when the models section is opened.
Model preview is explicitly labelled technical visualization, not clinical or
manufacturing validation.

## Live-data semantics

`isLive = true` and the response carries `generatedAtUtc`. The presentation is
composed from current records on every request; it is **not** an immutable
snapshot. The UI states this in the footer. Consequently:

- a newer asset version is visible immediately; the pinned design handoff still
  records the exact version that production references;
- a revoked permission removes the section on the next request;
- the page never claims that viewing equals clinical approval.

## 3D viewer fixes included

The shared preview component had two defects that affected both the CAD/CAM page
and the presentation:

1. the loaded mesh was never framed, so a real clinical model could sit outside
   the default camera (only the grid was visible);
2. the inline `models` array caused the viewport reconciliation and the stats
   callback to form a permanent render loop while the section was open.

Both are fixed in `frontend/src/studio/CadCamPreview.tsx`: a stable memoized
model list and a one-frame-deferred `fit()` after parsing. Geometry disposal is
unchanged and still runs on unmount.

## Security and privacy

- Organization isolation: the internal endpoint re-checks `ctx.OrgId == orgId`;
  the service checks the loaded case `OrgId`. Cross-org ids are blind `404`s.
- Clinic isolation: the clinic endpoint forces `PortalClinicId`; a membership
  scoped to another clinic gets a blind `404`.
- Clinic token against internal routes/assets: `403` (no `cases.read` /
  `assets.read`).
- Direct asset access still goes through the existing internal or portal
  content endpoints, which re-check org/case ownership.
- Clinic responses contain no internal notes, line notes, prices, quality,
  production, materials, approvals or revision requests.
- No logging of tokens, asset bytes or sensitive document content is added.

## Localization, RTL and responsive behavior

All new copy is present in `fa`, `en`, `ar` and `de`
(`frontend/src/i18n/strings.ts`). The i18n gate reports 3,284 keys × 4 locales,
0 problems.

- Desktop keeps the section navigation in a sticky side rail.
- Below `2xl` the dental chart and inspector stack, so the odontogram keeps a
  usable width at laptop sizes.
- Small screens use a horizontally scrollable section rail.
- RTL was verified in Persian at 1280 px and 390 px. The section rail needed
  `min-w-0` on mobile: without it the grid track grew to the rail's max-content
  width (825 px on a 390 px viewport) and, in RTL, the document's visible area
  was blank. The document now measures exactly 390 px and the rail scrolls
  internally.
- Section buttons have visible selected state, `aria-current="page"`, minimum
  40 px targets and keyboard focus styles. Dialogs close on Escape and restore
  focus.

## Tests and evidence

Automated:

- `tests/DentalLab.IntegrationTests/CasePresentationTests.cs` — internal
  composition, clinic omission/portal asset delivery, unauthorized/wrong-clinic/
  cross-org denial, permission-scoped internal sections (4 tests).
- `frontend/e2e/mp20-evidence.spec.ts` — real seeded case with image/STL/PDF,
  handoff, production task, inspection, hold; internal section walk, clinic
  walk with a real persisted reply, API security assertions, mobile and Persian
  RTL captures.

Gate results at the time of writing: 357 unit, 10 architecture, 613 integration,
27 frontend unit; typecheck and production build clean; i18n clean.

Screenshots: `docs/evidence/case-presentation/` (18 images). Fixtures are
synthetic and isolated in `DentalLabOs_Test`; the image is the repository's
`og-cover.png`, the model is the repository's `bodyParts3D-teeth.stl`, and the
PDF is a minimal generated file.

## Known limitations

- No saved presentation builder/template/snapshot. A presentation is always
  live; there is no pinned revision set beyond the existing design handoff.
- No PDF/print export beyond the browser print action. There is no document
  generation engine in this slice, so no "certified export" is claimed.
- No patient/public audience (see above).
- No 3D annotations in the presentation; the existing annotation/review
  infrastructure is version- and asset-specific and was not extended here.
- The internal presentation does not embed the case notes thread; clinic
  feedback remains in the existing case detail discussion, which the internal
  header links back to ("Back to case").
- Case assets are case-level in the domain. The presentation never attributes a
  file to a tooth unless such a link exists; the UI states this explicitly.
- Equipment/workcell values are registry data, not live machine telemetry.
- Missing records are never rendered as a pass, approval or readiness claim.
- Pre-existing E2E selector drift in `cases.spec.ts`, `chart-navigation.spec.ts`
  and `files.spec.ts` is unrelated to this feature: the failing locators match
  sidebar pin buttons, the duplicated "Case files" region and the updated chart
  toolbar copy. They are recorded in the final report rather than silently
  fixed here.

## Where presentation orchestration lives

- Application composition: `src/DentalLab.Application/Cases/CasePresentation.cs`
  (`CasePresentationService`).
- HTTP contracts/policies: `src/DentalLab.Api/Endpoints/CasePresentationEndpoints.cs`.
- Chart reuse: `src/DentalLab.Application/Cases/CaseChartService.cs`
  (`GetAsync` for internal, `GetPortalAsync` for clinic; shared private builder).
- UI: `frontend/src/pages/CasePresentation.tsx`.
- 3D reuse: `frontend/src/studio/CadCamPreview.tsx`.

The service composes read models; it never writes, never changes case state and
never turns a comment into an approval.
