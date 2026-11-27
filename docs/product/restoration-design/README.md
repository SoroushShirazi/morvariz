# Restoration Design Workspace (MP13) — README

## What existed (verified before changes)

- Cases/prescriptions: `Case` + `CaseLine` already own tooth (canonical FDI), shade,
  material, quantity, implant fields, `ProsthesisGroupId`, `UnitRole`, status, notes.
- MP12: `ToothNumbering` (52 FDI positions, Universal/Palmer display), `CaseChartService`,
  chart route, shared `Odontogram` + `ToothDetailPanel`.
- Assets: `DigitalAsset` version chain (`SupersedesAssetId`, `Version`), `CaseAssetLink`
  with controlled scan roles, authorized download via `GET /files/{id}/content`
  (`assets.download`), case attachments (`assets.read`).
- Studio: `ModelViewport` (three.js lifecycle: dispose, visibility, DPR, reduced motion,
  clipping, capture), in-browser STL/OBJ/PLY/GLB parsing, measurements (server-recomputed,
  unit asserted only by operator).
- Design workflow: immutable `DesignApproval` pinned by `CaseDesignPin` (exact asset
  version), version-anchored `DesignRevisionRequest` (Open→Resolved/Rejected), durable
  `DesignHandoff` (Accepted case, exact asset version, optional task/supersede).
- Auth/tenancy/audit/concurrency: org filters + explicit checks, blind 404s, org suspension
  gates, case events + audit, `RowVersion` optimistic concurrency.

## What MP13 adds

1. **Design brief** (one per case): objective, constraints, handoff notes, optional working
   source asset/version. Technician-owned; never duplicates prescription fields.
2. **Immutable specification revisions**: snapshots of the brief plus optional source asset
   version and required change summary. File history remains the asset version chain.
3. **Tooth context on observations**: `DesignRevisionRequests.Tooth` (nullable FDI, validated
   by `ToothNumbering`). Existing Open→Resolved/Rejected lifecycle, audit, notifications,
   and concurrency are reused unchanged.
4. **One composed workspace projection**: `GET /cases/{id}/design-workspace` returns case,
   lines with catalog names, assets + scan roles, measurements, brief, revisions,
   observations, approvals/pin, handoffs, permissions. Reads require `cases.read`; assets
   only with `assets.read`, measurements with `design.read`, handoffs with `tasks.read`.
5. **Workspace UI** at `/org/:orgId/design/:caseId` (lazy three.js route) with eight task
   areas: Overview, Design canvas, Specifications, Anatomy, Observations, Revisions, Review,
   Handoff. Entry from the case chart section; deep links preserve case identity.
6. **Real canvas**: reuses `ModelViewport` + the real loaders. Select a case asset, inspect
   actual geometry, fit/front/top/side/iso, wireframe, grid, fullscreen, measured triangle/
   vertex/bounding dimensions (model units, never claimed as millimetres). Non-model assets,
   missing assets, missing download permission, and WebGL failure have honest states.
7. **Persisted commands**: `PUT /cases/{id}/design` (brief, expected row version),
   `POST /cases/{id}/design/revisions` (3–500 char summary). Both require `design.upload`,
   active org, non-closed case. Annotations/approvals/handoffs use their existing endpoints.
8. **Comparison**: specification + linked asset-version before/after only; explicitly not
   geometric deviation analysis.

## Data ownership

| Data | Owner | Workspace behavior |
|---|---|---|
| Tooth/shade/material/unit role | `CaseLine` (case prescription) | read-only table |
| File history | `DigitalAsset` version chain | picker, exact versions shown |
| Current design intent | `RestorationDesign` | editable brief |
| Specification history | `RestorationDesignRevision` | immutable snapshots |
| Observations | `DesignRevisionRequest` (+`Tooth`) | version-anchored, resolvable |
| Decisions/pin | `DesignApproval` / `CaseDesignPin` | exact version, explicit pin |
| Production handoff | `DesignHandoff` | Accepted case only, server gates |
| Measurements | `CaseMeasurement` | read-only here; edit in Studio |
| Chart | `CaseChartService` (derived) | Anatomy tab, no 2D↔3D claim |

## Boundaries (no invented capability)

- **Level B only**: specification, visual review, revisions, collaboration, handoff. No CAD
  kernel, mesh editing, vertex/topology changes, boolean operations, or manufacturing export.
- No tooth-to-mesh mapping; selecting a tooth never highlights a mesh region.
- No clinical diagnosis, suitability, preparation approval, implant compatibility, or
  manufacturing tolerance claims.
- No surfaces: not stored in the domain.
- Handoff does not copy bytes and is not a CAM instruction; the server still requires an
  Accepted case and valid version.
- Camera pose is view state only; no design revision is created by rotating the model.
- Browser-local Studio annotations are not surfaced here (they are local, not server data).

## Permissions

- Workspace read: `cases.read` (gated sub-sections by `assets.read`, `design.read`,
  `tasks.read`).
- Brief/revision write: `design.upload` + active organization + non-terminal case.
- Observation create/resolve, decisions/pin: `cases.update` (existing).
- Handoff create: `tasks.create` + Accepted case; cancel uses `tasks.cancel`.
- Asset download: `assets.download` (existing `GET /files/{id}/content`).

## API

- `GET /api/v1/cases/{caseId}/design-workspace` — composed projection.
- `PUT /api/v1/cases/{caseId}/design` — `{ objective, constraints, handoffNotes,
  sourceAssetId, expectedRowVersion }`.
- `POST /api/v1/cases/{caseId}/design/revisions` — `{ changeSummary, sourceAssetId }`.
- Existing reused: `/cases/{id}/revision-requests` (+`Tooth`), `/approvals`, `/approvals/pin`,
  `/approvals/unpin`, `/handoffs`, `/measurements`, `/chart`, `/files/{id}/content`.

Stable error codes follow the existing problem contract: `validation`, `forbidden`,
`not-found`, `conflict`, `dependency-unavailable`.

## Database

Additive migration `M90_RestorationDesign` (Test DB applied, Dev untouched):

- `cases.RestorationDesigns` (one per org+case, `RowVersion`).
- `cases.RestorationDesignRevisions` (unique org+design+revision number).
- `cases.DesignRevisionRequests.Tooth` (`nvarchar(8)`, nullable) — no data rewrite.

Reversible `Down` drops only the new objects/column. No existing row is altered.

## Known limitations

- No native geometry authoring or CAD import/export.
- No mixed-dentition view and no surfaces.
- No 2D↔3D mapping; chart and viewer are independent.
- Handoff eligibility requires the case to be Accepted (existing rule).
- Browser-local Studio markup is not part of server design history.
- Full real E2E gate was not run; focused design/chart suites + full mocked suite were.
