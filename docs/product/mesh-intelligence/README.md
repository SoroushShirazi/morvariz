# Advanced Mesh Intelligence (MP14) — README

## What existed

- `DigitalAsset` (immutable bytes + SHA-256 + version chain via `SupersedesAssetId` + `RowVersion`), `CaseAssetLink` (case scan roles), authorized content download (`/files/{id}/content`, `assets.download`).
- Frontend viewer `ModelViewport` (orbit/fit/presets/wireframe/grid/box/dispose/reduced-motion), client parsers for STL/OBJ/PLY/GLB/glTF (`modelParser.ts`), MP13 Restoration Design Workspace reusing the viewer.
- No server-side geometry parsing, no analysis persistence, no finding model.

## Implemented

### 1. Server-side analysis pipeline

```
authorize asset (org) -> exact version + SHA -> size cap -> open via IFileStore
-> content-first format detection -> parse -> geometry inspection -> findings
-> immutable MeshAnalysis + MeshAnalysisFinding rows -> audit -> API
```

- Reuse is keyed to **assetId + version + analyzer version + source SHA-256**; a repeated request returns the same result. A new asset version or analyzer version creates a new record; old records are never rewritten.
- Synchronous with a 64 MB / 2M triangle / 4M vertex cap. Analysis is read-only against source bytes; SHA mismatch is recorded as `source-integrity` failure.
- Statuses: `Completed`, `Unsupported`, `Failed` (with stable `ErrorCode`).
- Audit actions: `mesh.analysis-completed`, `mesh.analysis-unsupported`, `mesh.analysis-failed`, `mesh.finding-reviewed`.

### 2. Supported format matrix

| Format | Detection | Server analysis | Viewer | Notes |
|---|---|---|---|---|
| STL binary | 80-byte header + exact 84+50n size | Full metrics/topology | Yes | Units unknown; normals not trusted for orientation |
| STL ASCII | `solid` + `facet` | Full metrics/topology | Yes | Vertex regex, complete triangles required |
| OBJ | `v` + `f` records | Vertices/faces, fan triangulation, object/material names | Yes | External MTL textures never fetched |
| PLY ASCII | `ply` + `format ascii 1.0` | Vertices/faces from x/y/z + face lists | Yes | Other properties retained in metadata names only |
| PLY binary | `ply` header | **Unsupported** (explicit) | Yes | No partial parsing claim |
| GLB/glTF | `glTF` magic | **Unsupported** (explicit) | Yes | Viewer support is separate from analysis |
| 3MF/ZIP | `PK` | **Unsupported** (explicit) | No | Package analysis not implemented |

No broad "CAD file" support is claimed.

### 3. Geometry checks (real algorithms)

| Check | Rule | Assumption/limit |
|---|---|---|
| Vertex/triangle count | Raw parsed vertices and triangles | OBJ/PLY polygons fanned into triangles; STL already triangular |
| Duplicate vertices | Exact coordinate tuples (double bits) | STL per-facet corners make this non-zero by design |
| Duplicate faces | Same welded vertex set | Exact topological equality |
| Degenerate triangles | Repeated welded vertex or area ≤ `max(1e-12, extent²·1e-10)` | Tolerance is algorithmic, not a dental/manufacturing standard |
| Edge count | Unique undirected welded edges | Exact coordinate weld |
| Boundary edges | Incidence exactly 1 | Open surfaces are common; informational, not invalid |
| Non-manifold edges | Incidence > 2 | Documented rule; boundary is separate |
| Winding inconsistency | Two manifold faces traverse the shared edge in the same direction | Only meaningful for 2-incidence edges |
| Connected components | DSU over welded vertices; evidence stores exact triangle counts per final component root | Component count is neutral; multiple components may be intentional |
| Bounding box / extents | Min/max raw coordinates | Units unknown for all supported server formats |
| Surface area | Triangle cross-product sum in double precision | Raw coordinate units when units unknown |
| Volume | **Unsupported** | Requires verified units + closed consistent mesh |
| Self-intersection | **Unsupported** | No robust triangle-intersection engine implemented |

A skipped/unsupported check is never counted as passed. No global mesh-quality percentage exists.

### 4. Units and coordinates

- STL/OBJ/PLY do not declare trustworthy units; extents are displayed as **coordinate units**, never millimetres.
- Bounds are local/raw; no transforms are applied or inferred.
- No coordinate normalization, rotation, smoothing, welding, boolean operations, or inferred repairs are implemented.

### 4a. Safe derived geometry (conservative)

One closed-allowlist operation exists: **`drop-degenerate-triangles`** (`mp14.derive.1`).

- The source must be STL and have a completed analysis of that exact version; the source must not already have a successor version.
- The engine re-parses the stored bytes, verifies the recorded SHA-256, and removes only triangles whose three corners collapse (repeated welded vertex) or whose area is ≤ the same tolerance used by the inspector. It keeps every other triangle, vertex, coordinate, and surviving-face normal calculation unchanged; it does not weld, smooth, decimate, or close holes.
- Output is a new **binary STL** asset version that supersedes the source through the existing `DigitalAsset` version chain. The source row/bytes/analyses are never modified and the new version is **not** auto-attached to any case.
- The operation is rejected when no degenerate triangle exists, when the analysis is not `Completed`, when the source is not STL, or when a successor already exists.
- Provenance is stored in `files.MeshDerivedAssets` (source asset/version, analysis, derived asset/version, operation, algorithm version, removed/remaining counts, actor, time). Audit action: `mesh.derived-created`.

### 5. Persistence

Migration `M91_MeshIntelligence` (Test DB applied; Dev untouched):

- `files.MeshAnalyses` — immutable analysis identity/result; JSON metrics/checks/metadata; filtered unique index on `(OrgId, AssetId, AssetVersion, AnalyzerVersion, SourceSha256)` for Completed/Unsupported.
- `files.MeshAnalysisFindings` — finding rows with severity/category/evidence and human disposition (`Open`/`Acknowledged`/`NotApplicable`), reviewer/time, `RowVersion`.
- Finding review changes only disposition/note; severity/detail/evidence remain the algorithm result.

Migration `M92_MeshDerivedAssets` (Test DB applied; additive, Dev untouched):

- `files.MeshDerivedAssets` — immutable derived-geometry provenance; the derived output itself is a normal `DigitalAsset` row (no duplicate asset/version system).

### 6. API and permissions

| Operation | Route | Permission |
|---|---|---|
| Asset analysis history + version chain | `GET /api/v1/assets/{id}/mesh-analysis` | `assets.read` |
| Analysis detail + findings | `GET /api/v1/assets/{id}/mesh-analysis/{analysisId}` | `assets.read` |
| Run analysis | `POST /api/v1/assets/{id}/mesh-analysis` | `design.upload` + active org |
| Review finding | `PATCH /api/v1/assets/{id}/mesh-analysis/{analysisId}/findings/{findingId}` | `design.upload` + active org |
| Create derived geometry | `POST /api/v1/assets/{id}/mesh-analysis/{analysisId}/derived` | `assets.upload` + active org |

Asset org ownership is checked in the service; cross-org/unknown ids are blind 404s. Source bytes are opened via `IFileStore` using the stored `StorageKey`; no path is accepted from the client and no external resource is fetched.

### 7. UI

- Route `/org/:orgId/assets/:assetId/intelligence` (lazy three.js route).
- Entry from the asset library row/detail for model files.
- Tabs: Overview (summary + real viewer + history), Geometry (metrics/checks + derived geometry), Findings (severity/disposition/review), Metadata (provenance-labelled key/value), Versions (chain + analysis-state + structural comparison).
- Derived geometry: the Geometry tab offers “Remove degenerate triangles” only when the selected completed, non-stale STL analysis actually contains degenerate triangles. A non-destructive confirmation explains that the source stays unchanged, then the new version link is shown. The dialog uses a primary action, not a destructive style.
- Unsupported/failed states show no metrics; unit uncertainty is explicit; no fake quality score.
- Viewer reuses `ModelViewport`; real authorized load, fit/presets/wireframe/box, disposed on switch/unmount.
- MP13 Design canvas now shows a compact “Mesh intelligence — status · findings · stale” card with a link for the selected source asset; design source versions are never auto-replaced.

### 8. Known limitations

- The only derived operation is degenerate-triangle removal for STL. No smoothing, hole filling, decimation, remeshing, boolean union/subtraction, or automatic repair is available; results are not validated for clinical or manufacturing use.
- No geometric deviation comparison. Version comparison is structural/metadata only; no distance values or colour maps are produced.
- No background job: analysis and derived export are synchronous under measured limits. Progress is not fabricated.
- No object-level hierarchy visualization: OBJ/PLY objects are counted/named in metadata; viewer geometry is merged.
- No per-finding spatial overlay: findings reference stable codes/counts, not face indices, so no marker is placed in guessed locations.
- PLY binary and GLB/3MF server analysis are explicitly unsupported.
