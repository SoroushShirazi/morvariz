# Batch79 — Baseline & 3D Studio Inventory (Phase 0)

## Starting state

HEAD `bacb410` (detached), 233 dirty entries. Only foreign `:5173`
(PID 17168, calm-wolf) occupied. `docs/product/batch-65/` (Studio origin)
and `docs/product/batch-76/` (mobile + 3D program) present; no batch-79 dir
yet. No Batch79 code.

## Existing Studio (verified by full file reads, not assumed)

**`src/studio/formats.ts`** (34 lines): extension registry only
(stl/obj/ply/glb/gltf parseable; pdf/png listed unsupported). No parsing,
no hashing, no units.

**`src/studio/meshAnalysis.ts`** (133 lines, pure, tested-by-reading):
`analyzeMesh` (tri/vertex counts, scale-relative degenerate test
`area2 ≤ 1e-12·scale²`, boundary edges via Cantor pairing with 2M-vertex
cap, hasNormals/hasUV/hasColor flags), `angleAt` (clamped acos, 0–180°),
`chainLength` (hypot sum, model units). NO components, NO area, NO
normals computation, NO density, NO hashing. Explicit model-units policy.

**`src/studio/ModelViewport.tsx`** (1102 lines): single PerspectiveCamera,
OrbitControls (touch orbit/pinch), presets (iso/front/back/side/left/
right/top/bottom), fit/frame/focus, single Y-axis clipping plane (any
axis via setClipEx), raycast picking (4px threshold, DPR-aware), overlay
lines/markers as mesh children, TransformControls (translate/rotate,
yaw+pitch only), undo-excluded camera, PNG capture, full disposal
(caller-owned geometry preserved), RAF suspend on hide, context-loss
fallback. NO ortho mode, NO orientation cube, NO multi-plane, NO hover.

**`src/pages/Studio.tsx`** (1887 lines): CASE/SAMPLE/LOCAL sources;
multi-model; render modes solid/wireframe/points; materials/opacity;
grid/axes/bbox/lighting; split + overlay compare (manual alignment note);
measurements distance/chain(24)/angle + server save (distance/chain) +
local angles + surface pins (browser-local, scope-keyed); transform
numeric XYZ + yaw/pitch + 50-step undo; screenshot PNG; prefs + annotations
in localStorage (honestly labeled local-only); mobile drawer, 44px
targets, canvas-only touchAction. NO import queue (parallel fire-and-
forget), NO collections/tree, NO lock, NO multiselect, NO viewpoints,
NO profiles, NO probe, NO presets for sections, NO components/density/
normals-viz, NO circle/area, NO alignment, NO layers/snapshots/sessions/
export-package, NO duplicate detection, NO scale wizard (only mm-assume
radios), NO contour extraction.

## Capability matrix result

Existing-fully-functional (reuse, don't recount): format parsing 5,
multi-model, presets, orbit/touch, distance/chain/angle + server save,
pins, single-plane section, degenerate/boundary counts, transform +
undo/redo, split/overlay, prefs/annotations persistence, screenshot,
cleanup, mobile drawer.

Gaps → 40 IDs: queue(01), preflight(02), scale wizard(03), provenance
(04), dup-hash(05), collections(06), tree(07), lock(08), multiselect(09),
inspector+(10), viewpoints(11), three-view(12)*, sync-nav(13), profiles
(14), hover/focus(15), multi-plane(16), section presets(17), contour
(18 BLOCKED candidate), probe(19), profile-measure (20 BLOCKED if 18),
boundary viz(21), degenerate viz(22), components(23), normals viz(24),
density viz(25), multipoint-edit(26), polyline-segments(27), angle+(28),
circle(29), area-select(30), alignment(31), matrix(32), align-lock(33),
sync-compare(34), deviation(35 approx-disclosed), layers(36), markup
lines/arrows(37), snapshots(38), sessions(39), export-pack(40).

\*12: no ortho camera exists; synchronized preset panes (front/side/top)
via reused single-scene panes — honest partial, labeled as such.
