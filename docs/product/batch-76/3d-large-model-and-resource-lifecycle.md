# Batch76 — 3D Large-Model & Resource Lifecycle (B9/B10)

## Large synthetic model (mocked browser, real three.js parsing)
`studio76.spec.ts` generates a 20,000-triangle binary STL (~1 MiB) in-test,
uploads it through the real file picker, and asserts real stats paint
(`Triangles` + `20,000`). Measured on this machine (headless system Chrome,
localhost): **1.13s wall to first stats paint** (`PERF76` console line).
Feasibility evidence, not a benchmark: no assertion on duration, no SLA.

## Resource lifecycle (verified by code + tests)
- Unmount disposes: RAF, ResizeObserver, visibility/Intersection listeners,
  pointer/key/dblclick listeners, gizmo, box helpers, controls, line
  geometries/materials (grid/axes/overlays — fixed this batch), mesh
  materials (parsed buffers stay with caller by contract), renderer, DOM node.
- Removal/swap disposes overlay groups (fixed this batch).
- Context loss: `webglcontextlost` → preventDefault + localized reload UI
  (new; previously a silent freeze). Not fault-injected (no harness for
  forcing real context loss in this environment) — code path reviewed, wiring
  covered by mount/unmount suite (no throw, no leak of the listener).
- Multi-model and split views: three concurrent RAF loops while open
  (documented cost); route unmount stops all.
