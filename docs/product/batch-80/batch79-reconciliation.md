# Batch80 — Batch79 Reconciliation (3D-01..3D-40 vs source)

Verified by direct source inspection (Studio.tsx ~2900 lines,
ModelViewport.tsx ~1150, alignment.ts, meshAnalysis.ts, geometry.test.ts).

| ID | Status | Evidence |
|---|---|---|
| 01 queue | ✅ verified | importJobs state machine, per-file status/retry/cancel; mocked 3-file flow |
| 02 preflight | ✅ | preflight{} on every import (tri/verts/dims/degenerate/boundary + warnings) |
| 03 scale wizard | ✅ | unit select + custom ref→factor math; scene-only scale; confirmed flag |
| 04 provenance | ✅ | asset/version/case/file/format/size/timestamp/SHA-256/“Unavailable” |
| 05 duplicates | ✅ | sha256 exact + same-name warnings; mocked repeat refusal |
| 06 collections | ✅ | create/rename/delete/move; mocked lifecycle |
| 07 scene tree | ✅ | grouped expandable hierarchy + merged-mesh notes |
| 08 lock | ✅ | gizmo/numeric/commit/retarget guards + explanation; mocked |
| 09 multiselect | ✅ | bulk bar (show/hide/isolate/restore/move/clear); mocked bulk hide |
| 10 inspector | ✅ | scale input + reset + 4×4 matrix; position/yaw/pitch kept |
| 11 viewpoints | ✅ | save/restore/delete, localStorage; mocked reload persistence |
| 12 three-view | ✅ | front/side/top preset panes, same scene; labeled (not ortho) |
| 13 sync | ✅ | preset+fit propagation toggle |
| 14 nav profiles | ✅ | mouse/trackpad/touch speeds + damping, persisted |
| 15 hover/focus | ✅ | throttled hover marker + readout + focusProbe |
| 16 multi-plane | ✅ | N planes UI + pooled implementation |
| 17 presets | ✅ | front/side/horizontal one-click |
| 18 contour | 🚫 blocked | no three.js-core algorithm; honest clipping only |
| 19 probe | ✅ | point/face/normal + focus/dismiss + units note |
| 20 profile | 🚫 blocked | depends on 18 |
| 21 boundary viz | ✅ | red segments overlay + toggle |
| 22 degenerate viz | ✅ | centroid points + documented threshold |
| 23 components | ✅ | union-find count + sizes; no auto-removal |
| 24 normals | ✅ | MeshNormalMaterial mode + flag context |
| 25 density | ✅ | owned-clone vertex colors + relative legend |
| 26 multi-edit | ✅ | per-segment list + individual/last removal |
| 27 polyline | 🔼 | anchored segments + segment list UI |
| 28 angle+ | 🔼 | vertex coords + arm readouts + re-pick removal |
| 29 circle | ✅ | validated circumcircle + r/d display + invalid error |
| 30 area | ✅ | face toggle + shared-formula sum + honest labeling |
| 31 alignment | ✅ | guided pairs + Kabsch + rms + preview/apply/reset |
| 32 matrix | ✅ | live 4×4 read-only |
| 33 align lock | ✅ | lock reuse + pre-pose restore |
| 34 sync compare | ✅ | same toggle for split panes |
| 35 deviation | ✅* | *disclosed vertex-sampled approximation, capped |
| 36 layers | ✅ | show/hide/rename/move/delete-fallback; lists filtered |
| 37 lines | ⏳ partial | lines full; cone arrowheads cut (documented) |
| 38 snapshots | ✅ | camera + visibility + section + annotations |
| 39 sessions | ✅ | rendering/navigation bundles, local-only labeled |
| 40 export | ✅ | manifest JSON + guarded CSV + PNG; mocked download |

Two Batch79 close-out fixes re-verified in tree: cached `webglAvailable`
probe, `forceContextLoss()` on unmount, plain distance labels.

P0 gaps found (this batch): no HTTP auth matrix for measurement routes
(added `StudioEndpointsTests`); deep-link unknown asset was silent
(now explicit error); Studio had no back navigation (added); no
compareId deep link (added); review comments had no asset-anchored path
(added via case notes); JobPack linked non-parsable files (guarded).
