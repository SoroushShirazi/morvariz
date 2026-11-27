# 3D Studio Implementation Details

Files: `frontend/src/studio/ModelViewport.tsx` (rewritten ~830 lines; additive handle: `frameModel`, `setGridVisible/AxesVisible/Lighting/Gizmo/Capture`, `setClipEx`; legacy single-geometry path preserved and delegates to the multi path as id `main`), `frontend/src/pages/Studio.tsx` (rewritten ~1500 lines; all prior server flows kept byte-for-behavior: sample/local/case load, measurement CRUD, case banner, attachments, credit link), `frontend/src/studio/meshAnalysis.ts` (new pure module: `analyzeMesh`, `angleAt`, `chainLength`), `frontend/src/studio/formats.ts` (+`.gltf`, `isParsableModel`, local-only registry note).

Key design decisions (all reversible UI state; no backend/schema changes; no new packages — TransformControls/GLTFLoader from existing three):
- Overlays are CHILDREN of the measured mesh (local coords), so gizmo transforms can never detach annotations; measurement still reports mesh-local points, server recomputes distance as before.
- Points mode clones the position buffer (parsed asset untouched; clone disposed with the mesh).
- Section is a single world-space clip plane applied to all visible mesh materials (unchanged semantics + axis/flip).
- Undo snapshots are serializable visual slices; camera/measurements/add-remove/compare excluded and labeled in UI-adjacent docs.
- Pins/angles/prefs are `localStorage` (`dl.studio.annotations.v1` scoped per case:asset, `dl.studio.prefs.v1`) with try/catch and explicit `t.localOnlyNote` labeling — never represented as server data.
- Chain save posts consecutive pairs to the EXISTING measurement endpoint with indexed labels; partial failure surfaces the first error after refreshing (no silent loss).
- `.gltf` parses ONLY self-contained JSON (loader throws on external refs → surfaced message); case-asset uploads unchanged (server allowlist is sniff-verified types; `.glb` accept added to CaseDetail, `.gltf` deliberately not).
- Units: model units everywhere unless operator asserts mm (pre-existing rule, extended to chain/angle displays; angles additionally in degrees).
