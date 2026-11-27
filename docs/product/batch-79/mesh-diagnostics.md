# Batch79 — Mesh Diagnostics (Group E, 3D-21–25)

All tools report mathematical properties of the actual mesh. No clinical
scores, no quality labels.

## 3D-21 Boundary edges (improved)

Count existed; now visualized as red line segments on the stats model
(local-space overlay, shared diagnostic layer with measurement-safe
cleanup tagging). Disabled state labeled when mesh is closed.

## 3D-22 Degenerate faces (improved)

Count existed; threshold documented in code (`area² ≤ 1e-12·scale²`,
scale-relative, float-noise tolerant); flagged face indices returned by
`analyzeMesh` and visualized as centroid points. Toggle disabled at zero.

## 3D-23 Connected components (new)

Union-find over shared vertices (`connectedComponents` + face sizes,
descending). UI: count + top sizes; no auto-removal, no healing.

## 3D-24 Normal inspection (new)

`normals` render mode (MeshNormalMaterial, geometry unrewritten) +
existing hasNormals flag + degenerate context. Consistency note: normals
rendering vs boundary/degenerate findings stay side by side.

## 3D-25 Density visualization (new)

Relative triangle-density heat (blue sparse → red dense) via per-vertex
incident-face counts normalized per mesh, vertex colors on a viewport-
owned clone (source buffer never rewritten; clone disposed on
mode-change/removal/unmount). Legend states "relative, not quality".

## Verification

- Unit: tetrahedron closed (0 boundary), open triangle (3 boundary +
  1 degenerate), component splits/joins (`geometry.test.ts`).
- i18n: showBoundary/showDegenerate/diagOverlayNote/analyzeComponents/
  componentCount/renderNormals/renderDensity (×4).
