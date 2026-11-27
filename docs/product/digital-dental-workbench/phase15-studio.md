# Phase 15 slice — Studio capability matrix + verified additions

Verified against the repo on 2026-11-17/18 (frontend `src/studio/*`, `pages/Studio.tsx`,
`StudioEndpoints` + `StudioService`/`PrecisionMeasurementService`, M10 tests, studio E2E).

## Capability matrix (before → after this slice)

| Capability | Status | Evidence |
|---|---|---|
| Viewport (perspective, orbit/pan/zoom, fit/frame, grid/axes, lighting presets, render modes solid/wireframe/points/normals/density, clipping sections, isolate/scene tree) | IMPLEMENTED_AND_VERIFIED (pre-existing) | studio.spec 11/11 |
| STL/OBJ/PLY/GLB local + case-asset parse, corrupt/truncated rejection, duplicate detection (sha256), 100 MiB local cap | IMPLEMENTED_AND_VERIFIED (pre-existing) | M10 + studio.spec |
| **3MF parse + sniff + persist (NEW)** | IMPLEMENTED_AND_VERIFIED | M10 `Threemould_Upload_Is_Sniffed` + studio.spec minimal-3MF + matrix row |
| Mesh inspection (triangles/verts/degenerate/boundary/normals/UV/color, boundary + degenerate visualization) | IMPLEMENTED_AND_VERIFIED (pre-existing) | geometry.test.ts 30/30, diagnostics panel |
| **Surface area / closed-volume / shell count (NEW)** | IMPLEMENTED_AND_VERIFIED | geometry.test.ts (unit cube 6/1/1, disjoint pair, open triangle) + diagnostics panel + `shells:N` preflight warning |
| FDI tooth labels on measurements + annotation features (server-validated `11-48`/`51-85`) | IMPLEMENTED_AND_VERIFIED (pre-existing) | M10 + Studio UI tooth field |
| Measurement persist/rename/delete per case asset, tenant + asset scoping, cross-org blind 404s | IMPLEMENTED_AND_VERIFIED (pre-existing) | studio.spec + M10 |
| Version chains, handoff pinning, compare/overlay, Kabsch alignment, deviation analysis | IMPLEMENTED_AND_VERIFIED (pre-existing) | studio.spec 11/11 |
| Tooth segmentation (brush/lasso/region, boundary editing) | NOT_STARTED | No algorithm exists; `connectedComponents` is topology grouping only (used for shell warnings). No fake tools built. |
| Restoration design (crown/bridge/veneer generation, margins as geometry) | NOT_STARTED | No geometry pipeline exists; margin work is annotation-only. No decorative fake crowns built. |
| CAD/CAM manufacturing (milling/printing prep, external kernels) | NOT_STARTED | Integration boundary documented here; human approval remains required by design. Not attempted. |
| STEP/IGES/DICOM/Draco | NOT_STARTED (correctly absent) | Matrix updated; no loader, no false claims. |
| Scale honesty | BY DESIGN | Model units everywhere; `unitNote` + explicit mm assertion per measurement. Volume shows only for watertight meshes. |

## Files changed (this slice)

- `src/DentalLab.Infrastructure/Files/{FileStorageOptions,LocalFileStore}.cs` — `model/3mf` allowlist + `Sniff3mf` (PK + entry names, ≤64 entries, no extraction).
- `src/DentalLab.Api/appsettings.json` — prod allowlist parity (guarded by `FileStorageAllowlistTests`).
- `tests/.../M10StudioTests.cs` + `tests/.../FileStorageAllowlistTests.cs` — 3MF sniff/accept/reject.
- `frontend/src/studio/{formats,parseModelBuffer,meshAnalysis}.ts` — 3MF registry + parse branch (empty-geometry guard) + `totalArea`/`closedVolume`/`shellCount`.
- `frontend/src/studio/geometry.test.ts` — 3 new describes (cube/pair/open-triangle).
- `frontend/src/pages/Studio.tsx` — inline 3MF parse branch (the actual Studio path; `parseModelBuffer` is the manufacturing-preview path), diagnostics rows, `shells:N` warning.
- `frontend/src/i18n/strings.ts` — `surfaceArea`/`meshVolume`/`shellCount` ×4 locales.
- `frontend/e2e/studio.spec.ts` — minimal-3MF loads (canvas), renamed non-zip fails; `dt + dd` scoping for triangle counts.
- `docs/product/digital-dental-workbench/format-matrix.md` — 3MF row.
