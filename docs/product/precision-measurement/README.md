# Precision Measurement & Analysis (MP15) — README

## What existed and what was reused

MP15 extends the existing case-scoped measurement subsystem rather than creating a second measurement system:

- `DentalLab.Domain.Studio.CaseMeasurement` — persisted measurement rows (previously distance-only)
- `StudioService` / `IMeasurementStore` / `MeasurementStore`
- `ModelViewport` real mesh raycasting (`measureMode`, `onSurfacePoint`, model-space points, overlay segments/markers)
- `modelParser.ts` / `parseModelGeometry`
- MP14 server mesh parsing (`MeshFormatParser`, `MeshData`, limits)
- MP13 Restoration Design Workspace and the existing case/asset/version relationships
- Existing `design.read` / `design.upload` permissions, tenant filters, suspended-org rules and audit writer

No duplicate asset, version, case, tooth-numbering, or annotation systems were introduced.

## Trust model

Every persisted result carries:

- exact `AssetId`, `AssetVersion` and source `Sha256`
- measurement `Type` and `Method`
- mesh-local coordinate anchors
- `UnitState` + `UnitLabel`
- `AlgorithmVersion` (`mp15.2`; existing records retain the version they were calculated with)
- author, timestamp, optional note/feature key/FDI tooth

The browser may show a live preview, but the trusted server re-opens the stored bytes, verifies SHA-256, re-parses the mesh and recalculates the result. A client cannot submit a numeric result at all; it submits references only.

### Units

Server-supported STL/OBJ/PLY-ASCII do not declare trustworthy physical units. The default state is:

- `UnitState = unknown`
- `UnitLabel = coordinate units`

An authorized user may explicitly **declare millimetres** for one exact asset version and SHA. This is recorded with membership, time and source hash and applies only to measurements created after the declaration; existing measurements keep their original unit state. Section and surface-path responses for that exact version/SHA carry the declared state; records created earlier remain raw. The UI calls this `Operator-declared millimetres` and explicitly states that it is not independent physical verification. No automatic mm inference or repeated conversion is performed.

### Coordinates

All anchors and results are in **mesh-local coordinates** — the coordinates returned by the existing viewer's raycast after converting the world hit back into the overlay model's local space, with the viewer model at identity transform. Camera, orbit, visual scale and display transforms are never persisted. RTL locale does not mirror axes, angle direction, or geometry.

## Supported methods

| Type | Method | Input | Calculation | Output |
|---|---|---|---|---|
| `distance` | `euclidean-3d` | 2 surface anchors | `sqrt((ax-bx)² + (ay-by)² + (az-bz)²)` | straight-line distance in coordinate units |
| `angle` | `three-point-angle` | 3 surface anchors (first, vertex, second) | `acos(clamp((A-B)·(C-B)/(|A-B||C-B|), -1, 1))` in degrees | unsigned 0–180° angle |
| `bounds` | `local-aabb` | full parsed mesh | min/max of every vertex on X/Y/Z | X/Y/Z extents + diagonal |
| `surface-distance` | `surface-edge-dijkstra` | 2 surface anchors | anchors projected to nearest welded vertices; Dijkstra over triangle-edge graph | path length + decimated path points |
| section | real triangle–plane intersection | AABB axis plane or 3 selected points | segment per crossing triangle edge; coplanar triangles skipped; duplicate segments removed | segments, total length, 2D profile |

### Distance

The line is Euclidean. It is **not** surface-following or geodesic. The two references must be finite, supported-range values and must produce a non-zero result.

### Angle

Unsigned angle at the middle reference. Rejects coincident/near-zero rays with a validation error; never fabricates a value.

### Surface distance

The mesh vertex graph is built from real triangle edges (welded coordinates). Each anchor is projected to the nearest welded vertex; the length is the shortest graph path between those vertices (Dijkstra). The response preserves the original anchor coordinates and flags which endpoint(s) were projected. This is **not** a continuous geodesic, surface-following spline, or a claim about the original physical surface; it depends on mesh resolution and triangle topology.

### Bounds

AABB of the parsed mesh in local coordinates. `local-aabb` is a technical axis-aligned extent; it is never labelled as tooth width, anatomical height, margin length or clearance.

### Cross-section

- `section` — plane through three selected points (origin = first point, normal = cross of the two rays); rejects collinear points.
- `section-axis` — plane through the bounding-box centre on X, Y or Z; no anatomical orientation is claimed.
- Coplanar triangles produce no unique curve and are skipped.
- Duplicate triangle intersections are removed.
- The response includes real segments, total polyline length, extents, truncation flag, and the client draws a 2D profile from the same segments. Section responses use the exact version's unit state, including operator-declared millimetres. The same segments are supplied to the 3D overlay; interior curves may be partly occluded, so the profile is the primary inspectable section evidence.

## Deliberately unavailable

- Continuous/geodesic surface distance (the implemented mesh-edge path is a graph approximation)
- Point-to-line / point-to-plane distance
- Circle/radius fitting
- Curvature
- Geometric registration or deviation maps
- Any clinical diagnosis, treatment recommendation, margin/occlusion conclusion, or manufacturing tolerance

These are not shown as active tools; the workspace states they are unimplemented. No straight line is ever relabelled as a surface path.

## Persistence

Migration `M94_PrecisionCompleteness` (after M93) adds `PathJson` for surface-path records and the `studio.MeasurementUnitDeclarations` table. Migrations are additive; Test DB applied; Dev untouched. M93 added:

- `Type`, `Method`, `AssetVersion`, `SourceSha256`, `CoordinateSpace`, `UnitState`, `UnitLabel`
- `AnchorsJson`, `ResultDetailJson`, `ResultValue`, `AlgorithmVersion`
- `FeatureKey`, `Note`, `ArchivedAtUtc`

Legacy columns (`AX..BZ`, `DistanceModelUnits`, `ScaleIsMillimetres`, `Tooth`) remain for the existing Studio flow. Archive hides a record from active use; it does not delete history. Historical results are never recalculated or changed by a new asset version. Rename/edit changes descriptive fields only.

## Stale and superseded

- **Stale** — the stored source SHA/version no longer matches the asset row; result is historical and is not rebound to new geometry.
- **Superseded** — a newer asset version exists in the chain. The record remains exact for the version it references; anchors are never silently remapped.

## Comparison

Comparison requires:

- same case
- same type, method, unit label and coordinate space
- a non-empty, identical **feature key** on both records

Records may reference different asset versions. In that case the response and UI state `Different source versions`, and the note explicitly says the correspondence is user-declared, anchors were not remapped, and no geometric registration was performed.

The feature key is an explicit user declaration of correspondence. The system never infers that two measurements describe the same feature. Cross-version comparison is therefore allowed only after the user declares the correspondence; no registration transform is applied. Difference is `later − earlier`; relative difference is omitted when the earlier value is zero or near zero. The response states whether both records share the same source SHA and that no geometric registration was performed.

## API

| Operation | Route | Permission |
|---|---|---|
| Workspace + history | `GET /api/v1/cases/{caseId}/precision-measurements?assetId=` | `design.read` |
| Measurement detail | `GET /api/v1/cases/{caseId}/precision-measurements/{id}` | `design.read` |
| Create (server-recalculated) | `POST /api/v1/cases/{caseId}/precision-measurements` | `design.upload` |
| Edit descriptive fields | `PATCH /api/v1/cases/{caseId}/precision-measurements/{id}` | `design.upload` |
| Archive | `POST /api/v1/cases/{caseId}/precision-measurements/{id}/archive` | `design.upload` |
| Compare | `POST /api/v1/cases/{caseId}/precision-measurements/compare` | `design.read` |
| 3-point section | `POST /api/v1/cases/{caseId}/precision-measurements/section` | `design.read` |
| Axis section | `POST /api/v1/cases/{caseId}/precision-measurements/section-axis` | `design.read` |
| Surface path preview | `POST /api/v1/cases/{caseId}/precision-measurements/surface-path` | `design.read` |
| Declare units for exact version | `POST /api/v1/cases/{caseId}/precision-measurements/unit-declaration` | `design.upload` |

The asset must be explicitly attached to the case. Cross-org, foreign-case and unlinked-asset IDs are blind 404s. Suspended organizations cannot create/edit/archive. Audit actions: `precision-measurement.created`, `.metadata-updated`, `.archived`, `.compared`.

## UI

Route: `/org/:orgId/cases/:caseId/measure/:assetId`

- Real `ModelViewport` geometry, fit/presets/wireframe/grid/bounding box
- Tool rail: point-to-point distance, three-point angle, surface path, bounding dimensions, cross-section
- Click (not drag) raycast picks; Enter/Space places a point through the view centre
- Live result, point list, undo/clear
- Explicit discard confirmation when switching tools or leaving with unsaved picks, plus a reload/close guard; no silent loss of selected points
- Save only after the backend confirms persistence
- History with stale/superseded/archived badges
- Provenance: method, algorithm, coordinate space, unit state, asset version, SHA-256, anchors, author/time
- Metadata editing and archive confirmation
- Comparison panel with explicit feature-key requirement
- Surface-path preview on the real mesh vertex graph, persisted path points and projected-anchor notice
- Cross-section result, total length, and computed 2D profile
- Version-scoped operator unit declaration with confirmation, audit provenance and historical-raw preservation
- Desktop/tablet canvas-first layout; mobile switches to a review-oriented history/details layout with an explicit precision-picking limitation
- English, Persian, Arabic, German strings; Persian RTL inspected; values remain LTR numeric islands

Entry points:

- Digital Studio measurement panel → “Precision measurement”
- Restoration Design Workspace → Design canvas → Saved measurements → “Precision measurement”

## Known limitations

- Surface distance is a shortest path on the mesh vertex graph, not a continuous geodesic; it depends on mesh resolution.
- No point-to-line/plane, circle fit, curvature, registration, or deviation.
- Units default to raw coordinate units; millimetres require a traceable operator declaration and are not independently verified.
- No face-index/barycentric anchor identity is stored; anchors are exact mesh-local coordinates tied to the exact source SHA/version.
- Selecting a surface point is limited by mesh resolution, camera angle and occlusion; pixel precision is not physical accuracy.
- Section segments are computed through the mesh; a 2D profile is always shown, while the 3D line overlay depends on depth/visibility. No clipping-plane result is presented as a computed curve.
- Measurement comparison is user-correspondence based, not geometric registration.
- No clinical, manufacturing or quality conclusions are produced.
