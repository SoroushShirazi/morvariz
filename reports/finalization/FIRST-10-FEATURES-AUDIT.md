# First-10 Features Audit — Evidence-Based Statuses

Legend: VERIFIED / PARTIAL / UI ONLY / MOCKED / BROKEN / MISSING / BLOCKED / NOT VERIFIED / NOT APPLICABLE.
Counts: unit tests are `npm run verify` scope (frontend `vitest run src/studio src/landing src/i18n src/api
src/components src/notifications.ts src/utils`), 418 total on this tree.

## Item 01 — Command Center: PARTIAL
- Purpose: cross-case Studio entry (available work, attention, resume, blocked/waiting, next action).
- Frontend: VERIFIED (exists): `frontend/src/pages/StudioCommandCenter.tsx` + `components/studio/CommandCenter/`
  (types, OverviewCards, ContinueRail, QueuePanel, FilesPanel, ActivityPanel); route `App.tsx:349`
  `/org/:orgId/studio-home`. No second renderer (zero three imports — verified by grep).
- Backend: VERIFIED (reuse, no new endpoint): existing `cases/tasks/exceptions/members/attachments/audit/notes/handoffs`
  + `operations/overview` composition. Decision reviewed: no aggregate endpoint justified.
- Data/integration: PARTIAL — client aggregation works; queue deep-links `?caseId=` + files `?caseId=&assetId=`
  reversible; OverviewCards 9× `pageSize=1` fan-out (works, wasteful).
- Tests: smoke only — `e2e/studio-home.spec.ts` 1/1 (h1 + queue heading + zero pageerror). No data/totals/deep-link/
  empty/error/permission assertions.
- UX: PARTIAL — five states per panel, 44px, RTL logical, reduced-motion; but orphan nav (no `layout/navMeta` entry,
  active state lost), title collision (`t.overview` shared with Overview page), stale header comment fixed.
- Known issues: nav orphan; title collision; OverviewCards fan-out; smoke-only spec.
- Remaining: nav/meta entries + unique titles + cross-links; aggregate endpoint (optional perf); extended spec
  (empty/error/permission/deep-link); useApi abort.

## Item 02 — Tooth Selection: PARTIAL
- Purpose: FDI-based 2D/3D selection foundation (single/multi, case-aware, reversible, keyboard-first).
- Frontend: VERIFIED (exists): `components/studio/ToothSelection/` (fdi/store/sync/ToothButton/ToothArchMap/
  ToothInfoPanel/labels/index + 20 tests) + host `pages/ToothSelection.tsx` + route `/org/:orgId/tooth-map`.
- Domain: VERIFIED (reuse): `ToothNumbering.cs` 52-catalog (11–48 + 51–85) + `isValidFdiTooth`; no new entity;
  `CaseLine.Tooth` + optional `DesignRevisionRequest.Tooth?`/`CaseMeasurement.Tooth?` as context.
- 3D sync: PARTIAL by design — 2D map↔panel full sync; 2D→3D model-level only (whole-arch single mesh, no clinical
  segmentation; marketing mapping never imported). Smallest compatible addition documented (server-tagged segments).
- Tests: `tooth-map.spec.ts` 1/1 (`data-tooth=11` + `aria-pressed`). No Studio integration (0 references in Studio.tsx).
- UX: VERIFIED (2D): roving tabindex, Enter/Space/arrows/Home/End, 44px, SR labels, LTR islands, no color-only states.
- Known issues: orphan nav; title shares `t.studio`; debug line removed; no write-back to case lines.
- Remaining: Studio wiring (useToothSelection + map + panel via barrel contract), nav/meta, write-back decision, E2E
  (multi-select, dentition switch, invalid tooth, case switch, RTL).

## Item 03 — Exploded View: NOT VERIFIED (product) / unit logic VERIFIED
- Files: `components/studio/ExplodedView/` (types/layout/snapshots/store/hook/guides/integration/copy/panel/tests: 32).
- Algorithm: VERIFIED (unit): assembly-mean radial + golden-angle fallback (≤1e-9 arm), id-sorted axis stack,
  base = 0.75×max extent; deterministic; never `+=` (recompute from snapshots).
- Reversibility: VERIFIED (unit): exact snapshot/restore incl. quaternion/scale/visible; enter→exit→enter identical.
- Eligibility: whole loaded files only (visible+unlocked); locked stay; no clinical segmentation (honest).
- Product: NOT VERIFIED — never wired (0 call sites of integration helpers in Studio), no route/pane/spec/browser proof.
- Remaining: Studio wiring (merge positions into every ViewportModel list + guides as mesh children + scope wipe +
  renderOnce) + E2E (enter/exit/amount/direction/isolate/restore/repeat/case-switch) + undo decision (temporary-only).

## Item 04 — Clipping / Section: NOT VERIFIED (product) / unit logic VERIFIED
- Files: `components/studio/Clipping/` (types/planeMath/store/presets/integration/copy/panel/tests: 24).
- Math: VERIFIED (unit): n·p+d=0, unit normals, %↔world round-trip, multi-plane intersection order-independent.
- Renderer: existing world-space `THREE.Plane` pool + `localClippingEnabled` only; single-plane first, multi via
  `setClipPlanes`; cleanup = `setClipPlanes(null)`. No cap/contour (never faked); server section (mesh-local) untouched.
- Product: NOT VERIFIED — panel never mounted, no viewport proof, no Playwright.
- Remaining: mount with real `ViewportHandle` + per-material re-apply proof + plane-helper viz + E2E (activate/move/
  invert/disable/reset/case-switch/RTL) + undo policy (single host entry per drag vs temporary-only).

## Item 05 — Mesh Modes: NOT VERIFIED (product) / unit logic VERIFIED
- Files: `components/studio/MeshModes/` (types/modeState/metadata/integration/copy/selector/readout/index/tests: 39).
- Modes: VERIFIED (unit): solid restore bit-for-bit; wireframe in-place; points clone; normals passthrough;
  density relative-only; transparent via opacity (no X-ray claim). Unsupported documented + disabled (solid+wireframe
  overlay needs 2nd pass; flat shading unset; sampled arrows/markers; face-orientation switch).
- Metadata: VERIFIED (unit): triangles/vertices defs, unique ±1e-6, diagnostics passthrough, volume only when watertight.
- Product: NOT VERIFIED — host patch path (`onCommitVisuals`) never wired; no browser/mode-switch proof.
- Remaining: Studio wiring + per-mode rendering proof (z-fight, sorting, clipping interplay) + dense-mesh perf + E2E.

## Item 06 — Multi-Layer: NOT VERIFIED (product) / unit logic VERIFIED
- Files: `components/studio/MultiLayer/` (types/layerIds/store/alignmentWorkflow/comparison/integration/copy/panel/tests: 24).
- Model: ephemeral ids (`case:/local:/sample:`), closed 13-role taxonomy + null, reference-vs-moving explicit,
  provenance read-only, scope wipe per case/model-set. Alignment: manual Kabsch rigid (≥3 pairs, never scale,
  degenerate→invalid); ICP ABSENT by design (requirements documented). Comparison: overlay/before-after(host split)/
  sampled-deviation honest labels. Persistence: browser-local only (no endpoint invented).
- Product: NOT VERIFIED — panel unmounted; no layer E2E.
- Remaining: Studio wiring (layer→LoadedModel bridge + gizmo + visibility) + transform-move adapter + E2E (A–G scenarios).

## Item 07 — Measurements: NOT VERIFIED (product) / unit logic VERIFIED
- Files: `components/studio/Measurements/` (types/math/store/copy/integration/overlays/toolbar/labels/panel/tests: 28).
- Math: VERIFIED (unit): Euclidean, unsigned 3-pt angle (null degenerate), straight-segment polyline (NOT geodesic),
  AABB + diagonal, Σ faceArea; section/surface-path reuse server endpoints (asserted, never reimplemented).
  point-surface/surface-surface/dihedral/radius/curvature/volume: ABSENT + disabled, never faked.
- Frames/units: mesh-local authoritative; world/workspace/exploded-display via composed matrix; unknown default,
  mm only if declared; display-only rounding; anchors stale-on-version (no silent remap); camera never changes values.
- Backend: reuse only (Studio + Precision 8 routes). NO_NEW_ENDPOINT asserted.
- Product: NOT VERIFIED — toolbar/panel unmounted in Studio/Precision; no E2E.
- Remaining: mount + anchor picking via `onSurfacePoint` + E2E workflows (persist/reload/camera-invariance/stale).

## Item 08 — Surface Analysis: NOT VERIFIED (product) / unit logic VERIFIED
- Files: `components/studio/SurfaceAnalysis/` (types/engine/metricConfigs/heatmap/regions/store/integration/copy/
  panel/heatmap/legend/region/results/tests: 37).
- Engine: VERIFIED (unit): integrity codes (invalid-coords/degenerate/boundary/non-manifold/winding/components/
  isolated-verts) with deterministic element samples; normals (normalized cross + one-ring + face-vertex angle gate);
  area (Σ faceArea, projected nullable on closed); volume divergence-theorem gated watertight-only.
- Unsupported (kept): curvature, roughness, smoothness, self-intersection, auto-repair, quality scores, clinical claims.
- Viz: heatmaps from real values only (minmax/p99-winsorized, neutral midpoint, invalid gray) + legend + table;
  clone-owned heat, restore = drop clone.
- Product: NOT VERIFIED — panel unmounted; no heatmap browser proof; no persistence (by design).
- Remaining: mount + region picking + E2E + optional versioned persistence decision.

## Item 09 — Transform / Alignment: NOT VERIFIED (product) / unit logic VERIFIED
- Files: `components/studio/TransformAlignment/` (types/transformMath/pivot/validation/store/integration/copy/
  toolbar/numeric/pivot-control/alignment/registration-status/tests: 35).
- Math: VERIFIED (unit): T=[R t;0 1], column vector, outer∘inner; inversion guards; quaternion internal, Euler
  display R=Ry·Rx with gimbal flag; normal matrix; AABB over 8 corners; recompute-from-state (bit-identical).
- Alignment: manual rigid via existing kabsch (≥3 non-collinear pairs; failed runs never overwrite; preview+residuals);
  pivot modes without jumps; scale uniform-first (non-uniform/zero/negative rejected, no auto-fit). ICP ABSENT.
- History: host-commit model (grouped drags); persistence browser-local only (no transform endpoint invented).
- Product: NOT VERIFIED — `mergeTransformModels/staleModelIds` helpers never called in Studio; gizmo mount absent.
- Remaining: Studio mount + gizmo + numeric + pivot + E2E (apply/cancel/reset/undo/stale/measurement-frame honesty).

## Item 10 — Multi-Viewport: NOT VERIFIED (product) / unit logic VERIFIED
- Files: `components/studio/MultiViewport/` (types/layout/cameras/sync/pointer/persistence/integration/copy/
  MultiViewport/tests: 55).
- Model: viewportId-keyed slots (positional forbidden); layouts single/dual-H/dual-V/quad + responsive
  (tablet quad→dual-V, narrow single+fast-switch); cameras independent default + opt-in sync (source-of-truth +
  single-flight guard, ModelComparison pattern); per-pane pointer NDC (DPR cancels, coords never mirrored);
  persistence v1 localStorage (layout/camera/sync only).
- Rendering: one ModelViewport per pane, SAME geometry refs (per-pane materials/programs, per-pane disposal never
  kills shared buffers); scissor N/A (separate canvases, documented); orthographic unsupported (documented).
- Integration adapters for 02–09 present, never called.
- Product: NOT VERIFIED — no multi-pane rendering run, no FPS claim, no spec.
- Remaining: host mount + camera sync wiring + E2E (layouts/independence/sync/resize/maximize/raycast/regression) + perf.

## Integrated workflows (A–E): NOT VERIFIED
A (case→scan→Studio→tooth→layout): 01/02 routed only, 10 unmounted — cannot run.
B (multilayer→visibility→clip→measure): 06/04/07 unmounted — cannot run.
C (surface→mesh-mode→camera): 08/05/10 unmounted — cannot run.
D (align→views→undo→save): 09/10 unmounted, no durable transforms — cannot run.
E (saved case→restore workspace): measurements/attachments persist; exploded/clip/mode/transform/viewport states
browser-local or unmounted — partial restore only.

## Counts
- New product files: 01:7, 02:8+host page, 03:11, 04:9, 05:9, 06:11, 07:11, 08:13, 09:12, 10:16 (+2 smoke specs).
- New unit tests: 32+24+39+24+28+37+35+55 = 274 (total suite 418 with pre-existing).
- Wired routes/specs: 01 (`studio-home` 1/1), 02 (`tooth-map` 1/1). 03–10: 0 routes, 0 specs.
