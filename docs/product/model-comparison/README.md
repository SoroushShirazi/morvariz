# Model Comparison & Revision Intelligence (MP16) — README

## Scope and reuse

MP16 adds a comparison and revision-intelligence workspace over the existing digital asset
version chain. It does not introduce a second asset, version, revision, annotation, or
measurement system.

Reused authorities:

- `DigitalAsset` + `SupersedesAssetId` chain (`IAssetStore.ListVersionChainAsync`)
- exact-version file bytes and SHA-256 (`IAssetStore`, `IFileStore`)
- MP14 parsers and inspection (`MeshFormatParser`, `MeshInspector`, `MeshData`)
- MP15 unit declarations and measurement records (`IMeasurementStore`)
- MP13 restoration design brief and immutable revisions (`IRestorationDesignStore`)
- existing case ↔ asset links
- existing organization, branch, permission, audit, and suspended-organization rules
- existing `ModelViewport` for real Three.js rendering and camera control

New surface:

- `src/DentalLab.Domain/Files/MeshComparison.cs`
- `src/DentalLab.Application/Comparison/ModelComparisonGeometry.cs`
- `src/DentalLab.Application/Comparison/ModelComparisonService.cs`
- `src/DentalLab.Application/Comparison/Ports/IModelComparisonStore.cs`
- `src/DentalLab.Infrastructure/Files/ModelComparisonStore.cs`
- `src/DentalLab.Api/Endpoints/ModelComparisonEndpoints.cs`
- `src/DentalLab.Infrastructure/Persistence/Migrations/*_M95_ModelComparison.cs`
- `frontend/src/pages/ModelComparison.tsx`
- route `/org/:orgId/assets/:assetId/compare`

## Identity model

| Concept | Meaning in MP16 | Never treated as |
|---|---|---|
| File identity | stored bytes, SHA-256, size, extension, detected format | geometry identity |
| Asset identity | `AssetId` + organization ownership | file hash |
| Asset version | immutable `AssetId` row in the existing supersedes chain | latest-by-default |
| Geometry representation | parsed vertices/triangles for supported server formats | clinical surface truth |
| Design revision | existing `RestorationDesignRevision` | an upload or a comparison |
| Comparison execution | one persisted `MeshComparison` row with exact sources + algorithm/config | latest comparison values on an asset |
| Human review | existing approval/review actions, not created by MP16 | computed difference |

A comparison always names both exact source assets and both SHA-256 values. A newer upload
never changes an older comparison row.

## Comparison levels

### A. File identity

- reference/target SHA-256 and byte size
- declared content type
- extension
- server-detected format

SHA-256 equality is reported as byte identity only. Different bytes are explicitly described
as potentially metadata, serialization, format, or geometry — not automatically a geometric
difference.

### B. Metadata

- file name, content type, extension, detected format
- declared parser units
- object and material names
- parser metadata keys (added/removed/changed)

Every value keeps its reference/target provenance. Unchanged metadata is counted, not turned
into a fabricated change card.

### C. Structure

From MP14 `MeshMetrics`:

- vertex, triangle, edge counts
- connected components
- boundary and non-manifold edges
- duplicate vertices/faces
- degenerate triangles
- winding-inconsistent edges
- object count
- raw axis extents and surface area

A structural difference is labelled as structural evidence, not automatically as a defect or
as proof of a changed surface.

### D. Units and coordinates

Only two unit contexts are accepted:

- both versions `unknown` → `coordinate units`, geometry may be compared in raw coordinates
- both versions operator-declared millimetres → declared millimetre label

Mixed contexts produce `CompletedWithLimitations` / `unit-mismatch` and no geometry result.
No automatic millimetre inference, unit conversion, scaling, or silent normalization exists.
All calculations use mesh-local coordinates; no scene transform is applied.

### E. Geometry

Implemented algorithm: **deterministic sampled unsigned nearest-surface distance**.

- sample set: real mesh vertices selected by `stride = ceil(n / 1200)`, plus the last vertex
- distance: unsigned nearest point-to-triangle distance, accelerated by a deterministic BVH
- directions: reference→target and target→reference (bidirectional), reported separately
- metrics: mean, RMS, maximum for each direction, plus the combined symmetric mean/RMS/max
- heatmap: up to 4000 deterministic target vertices coloured by real unsigned distance to the
  reference surface
- result records method, algorithm version `mp16.1`, configuration hash, coordinate space and
  alignment `none`

Not implemented and not claimed:

- exact Hausdorff distance (the maximum is a sampled maximum)
- signed distance (ambiguous/open surfaces are not assigned inside/outside)
- registration, ICP, landmark alignment, or transform estimation
- scale normalization or unit conversion
- corresponding-vertex comparison (topology correspondence is not proven)
- non-rigid deformation

The UI states these limits beside the numbers and never colours unavailable data as zero.

### F. Revision intelligence

The workspace reads the existing MP13 revision lineage for every case linked to the target
asset. Each row shows the authoritative revision number, change summary, exact source asset
version, timestamp, and a link to the design workspace. When an existing MP17 review session
is pinned to that revision, its localized status and title are shown. MP16 does not create,
close, or transfer revisions or approvals.

Two revisions from the same design can be compared structurally. The comparison shows the
persisted `Objective`, `Constraints`, `HandoffNotes`, `SourceAssetVersion`, and
`ChangeSummary` with unchanged/added/removed/changed status. Values are read-only and are
never rewritten. A cross-design diff is refused with an explicit message; no heuristic
mapping between different designs is invented.

The domain currently supports chronological revisions only. No branch/merge engine or
automatic conflict resolution is invented.

## Measurement and annotation continuity

Measurement rows are read from the existing MP15 subsystem for every asset in the comparison
chain, not only the target. Continuity is reported as:

- `exact-target-source` when the measurement source SHA-256 equals the target SHA-256
- `historical-not-remapped` otherwise

Old values are shown unchanged with their original asset version. No anchors are remapped and
no delta is calculated for a new version. Existing annotations stay attached to their original
version; MP16 does not move them.

## API

All routes require an authenticated membership and derive ownership from the asset, never from
a client-supplied organization id.

| Method | Route | Permission | Purpose |
|---|---|---|---|
| GET | `/api/v1/assets/{assetId}/mesh-comparisons` | `assets.read` | workspace: chain versions, history, revisions, measurements, default reference |
| GET | `/api/v1/assets/{assetId}/mesh-comparisons/{comparisonId}` | `assets.read` | persisted comparison for that exact target asset |
| POST | `/api/v1/assets/{assetId}/mesh-comparisons` | `design.upload` | run/reuse a comparison against `{ referenceAssetId }` |

Both assets must belong to the caller's organization, must not be deleted, and must be in the
same existing version chain. Unknown and cross-organization ids are blind 404s. Suspended
organizations cannot execute comparisons.

## Persistence and reuse

Table: `files.MeshComparisons` (migration `M95_ModelComparison`).

Persisted fields include exact source ids/versions/SHA-256, status, compatibility, algorithm
version, configuration JSON + hash, file/metadata/structure/geometry/findings JSON, author,
timestamps, and `RowVersion`. Rows are immutable in normal use; a new algorithm or
configuration creates a new row.

A run is reused only when all of the following match:

- exact reference asset id
- exact target asset id
- reference SHA-256
- target SHA-256
- algorithm version
- configuration hash

History is queried by the current version chain and read-only.

## Failure behavior

| Condition | Result |
|---|---|
| unsupported source format | persisted `Incompatible` / `unsupported`, file evidence only, geometry unavailable |
| parser failure or invalid geometry | typed validation/conflict error; source assets untouched |
| different version chain | conflict / not found, no comparison row |
| mixed unit contexts | `CompletedWithLimitations` / `unit-mismatch`, structure available, geometry unavailable |
| stored hash mismatch | conflict; no comparison row |
| cross-organization access | blind not-found |
| missing permission | forbidden |

No failure path is converted into “zero difference”.

## Security and immutability

- tenant filters plus explicit organization checks
- case/asset access through existing services
- no storage path or external URL exposure
- no mesh mutation; only parsed copies are measured
- audit events: `mesh.comparison-completed`, `mesh.comparison-incompatible`
- large geometry payloads stay in the comparison row, not in audit logs
- comparison results do not confer clinical approval, manufacturing readiness, or production
  eligibility

## Frontend workspace

`ModelComparisonPage` provides:

- exact reference/target selection and visible SHA-256/version identity
- dual `ModelViewport` with synchronized cameras, fit, and optional camera sync
- real sampled difference points (blue→cyan→yellow, no red/green pass-fail palette)
- tabs: Overview, Geometry, Structure, Metadata, Revisions, History
- compatibility and limitation panels
- revision lineage, review-session status/title, and measurement continuity
- structured same-design revision diff over persisted design fields
- persisted-history reopening
- responsive layout: dual viewport on desktop, sequential/compact on mobile
- Persian RTL and English LTR, with numeric and hash values kept LTR
- localized status, compatibility, metadata-change, measurement-type, severity, method, unit,
  coordinate-space, alignment, unavailable-reason, and finding labels; the original backend
  finding detail is retained as small LTR technical evidence outside English

Entry points exist on the Assets list/detail, the Restoration Design canvas, and the Digital Studio header for the active case asset.

## Known limitations

1. Server parsing covers binary/ASCII STL, OBJ (v/f), and ASCII PLY. GLB/glTF/3MF are detected
   but unsupported for geometry comparison.
2. Geometry sampling is an approximation with a 1200-vertex budget per direction and a
   4000-point heatmap budget.
3. No registration: a rigid translation appears as geometric difference everywhere. This is
   honest but may not answer “same anatomy after alignment”.
4. No signed deviation, no exact Hausdorff distance, no corresponding-vertex metric.
5. No automatic measurement/anchor remapping.
6. No parallel revision branches or merge workflow because the domain does not support them.
7. Unsupported formats are persisted as incompatible with file-only evidence.
8. Degenerate/collinear triangles use an edge-distance fallback; non-finite source geometry is
   reported as unavailable instead of persisting NaN/Infinity metrics.
9. Object/material name lists are compared order-insensitively; export order alone is not
   reported as a metadata change.
10. Review state is read from existing MP17 sessions; MP16 does not create, close, or approve
    reviews. Cross-design revision comparison is refused rather than heuristically mapped.
