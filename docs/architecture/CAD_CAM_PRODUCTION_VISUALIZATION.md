# CAD/CAM Production Visualization

Status: implemented and verified. Read-only composition; no new tables and no
schema migration.

## Route and navigation

- URL: `/org/:orgId/cadcam`
- Navigation: **Production → CAD/CAM** (same production group as Production,
  Equipment, Shipments, Inventory and Procurement)
- The existing Production board remains the write/transition surface. This
  workspace never moves task or operation state.

## What it reads

| Concept | Authoritative source |
|---|---|
| Production job | `cases.ProductionTasks` |
| Case / restoration / tooth | `cases.Cases`, `cases.CaseLines`, catalog snapshots |
| Recorded manufacturing operations | `cases.ProductionOperations` |
| Design source revision | `cases.DesignHandoffs` (exact asset version + optional source revision) |
| Manufacturing files | `files.DigitalAssets` through `files.CaseAssetLinks` |
| Workcell | `equipment.Workcells` + `equipment.WorkcellEquipmentLinks` |
| Equipment | `equipment.Equipment` registry (manual, not telemetry) |
| Material traceability | `inventory.StockMovements` + `inventory.InventoryItems` |
| Quality evidence | `cases.QualityInspections`, `quality.QualityHolds` |
| History | `cases.CaseEvents` (canonical when present) |

The store (`ProductionVisualizationStore`) batches related rows by page/task and
always filters by `OrgId`; there is no per-job query loop.

## API

### `GET /api/v1/orgs/{orgId}/production/visualization`

Query: `q`, `status`, `kind`, `priority`, `assignedTo`, `workcellId`,
`equipmentId`, `sort` (`status`, `due`, `created`, `priority`, `title`),
`page`, `pageSize` (max 100).

Returns:

- `overview` — total/open/in-progress/blocked/completed/cancelled/rework counts
  from persisted task statuses.
- `items` — production job summaries with case/restoration/tooth, active design
  pin, operation counts/current operation, equipment/workcell, quality and
  material summaries, localized blocker codes and last recorded activity.
- `unavailable` — permission-scoped sections that were removed.

### `GET /api/v1/orgs/{orgId}/production/visualization/jobs/{taskId}`

Returns the same summary plus case lines, full recorded operations, all case
handoffs, case assets (with SHA-256 metadata), inspections, active holds,
material movements and a chronological timeline.

Both endpoints require `tasks.read` at the route and re-check the session's
organization. Related sections require their own permission:

| Section | Permission |
|---|---|
| Case / restoration / history | `cases.read` |
| Design file metadata | `assets.read` |
| Inspections / holds | `quality.read` |
| Material movements | `inventory.read` |
| Equipment / workcell | `equipment.read` |

A caller without a section permission receives no rows for it and sees it in
`unavailable`; the task core remains visible.

## Presentation rules

- Job status is the persisted task status. No frontend-only completion.
- Operations are the recorded traveler rows, not a mandatory workflow.
- The active design pin is the handoff linked to the task, otherwise the latest
  active case handoff. A newer case asset produces `handoff.newer-version`
  without rewriting the pin.
- Blockers are emitted only from verified data:
  - `task.blocked`
  - `organization.suspended`
  - `quality.hold-active`
  - `quality.failed-without-rework`
  - `handoff.missing`
  - `handoff.newer-version`
  - `equipment.out-of-service`
  - `assets.missing`
- The visible workcell allocation strip groups the jobs on the current page by
  their recorded workcell/equipment; it is explicitly labelled as visible-page
  scope, never an organization-wide capacity claim.
- Equipment status is the manual registry value (`Active`, `OutOfService`,
  `Retired`). No live machine status, spindle speed, temperature, print
  progress or utilization is displayed or inferred.
- Asset rows show recorded provenance (uploader, version, content type, size,
  SHA-256 prefix and source label); mesh validation/processing status is not
  fabricated where the domain has no such record.
- When case events exist, they are the canonical timeline. Materials and holds
  are appended as additional evidence.

## 3D preview

The asset panel can open a lazy-loaded preview using the existing
`ModelViewport` and Three.js loader stack. It parses only self-contained
STL/OBJ/PLY/GLB/glTF buffers downloaded through the authorized asset-content
route. The preview is labelled as a browser preview, not a validated
manufacturing output. Geometry is disposed on unmount; no second renderer was
introduced.

## Tests and verification

- `tests/DentalLab.IntegrationTests/ProductionVisualizationTests.cs` (4 tests)
  covers real case/design/operation/equipment/workcell/material/quality joins,
  permission-scoped omissions, search/status filters, tenant isolation, stale
  pins and out-of-service equipment.
- Full backend regression: 357 unit, 10 architecture, 609 integration tests.
- Frontend: strict TypeScript, production build, 27 unit tests.
- Visual verification: authenticated desktop (1440 px) and mobile (390 px)
  screenshots against an isolated test database; RTL (`dir=rtl`) and no
  horizontal overflow at both widths.
  - `docs/evidence/cadcam/desktop-rtl.png`
  - `docs/evidence/cadcam/mobile-rtl.png`

## Known limitations

- No real CAD/CAM machine connector, job submission, completion callback or
  device telemetry is used. The repository's integration connectors remain a
  separate capability and are not represented as live machine state here.
- 3MF is not supported by the existing parser and is not offered as a preview.
- Material compatibility is never inferred from restoration type; only recorded
  movements and lots are shown.
- No write operations are added to this workspace. Status changes remain on the
  existing case/task flows, with their own validation and audit.
- Production evidence is bounded per page/response (page size 100; detail
  timeline 100; material rows 100). Truncation is not presented as complete.
