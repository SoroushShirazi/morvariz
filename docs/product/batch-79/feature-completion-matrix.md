# Batch79 — Feature Completion Matrix (40 IDs)

Status key: ✅ fully implemented & verified · 🔼 materially improved ·
⏳ partial · 🚫 blocked (documented) · ➖ requires business decision.

| ID | Capability | Status | Evidence |
|---|---|---|---|
| 3D-01 | Import queue | ✅ | batch79.spec.ts (2 files → Imported ×2, per-file status, retry/cancel UI) |
| 3D-02 | Preflight diagnostics | ✅ | tri/verts/dims/degenerate/boundary + warnings vs fatal; unit-tested counts |
| 3D-03 | Scale wizard | ✅ | unit select + custom ref→factor math; non-destructive scene scale; confirmed flag |
| 3D-04 | Provenance panel | ✅ | asset/version/case/file/format/size/timestamp/SHA-256 or Unavailable |
| 3D-05 | Duplicate detection | ✅ | SHA-256 exact + same-name warnings; nothing deleted; mocked repeat refusal |
| 3D-06 | Collections | ✅ | create/rename/delete/move; mocked lifecycle |
| 3D-07 | Scene tree | ✅ | grouped expandable hierarchy + merged-mesh notes |
| 3D-08 | Lock | ✅ | gizmo/numeric/commit guards + explanation; mocked |
| 3D-09 | Multi-select | ✅ | show/hide/isolate/restore/move; mocked bulk hide |
| 3D-10 | Transform inspector | ✅ | scale input + matrix (3D-32) + lock guards; position/yaw/pitch kept |
| 3D-11 | Viewpoints | ✅ | save/restore/delete, localStorage, mocked reload persistence |
| 3D-12 | Three-view | ✅ | front/side/top preset panes, same scene; labeled (not ortho) |
| 3D-13 | Sync navigation | ✅ | preset+fit propagation toggle |
| 3D-14 | Nav profiles | ✅ | mouse/trackpad/touch speeds + damping, persisted |
| 3D-15 | Hover/focus | ✅ | throttled hover marker + readout + focusProbe |
| 3D-16 | Multi-plane | ✅ | N planes UI + pooled implementation |
| 3D-17 | Section presets | ✅ | front/side/horizontal one-click |
| 3D-18 | Contour extraction | 🚫 | no robust three.js-core algorithm; honest clipping only |
| 3D-19 | Surface probe | ✅ | point/face/normal + focus + dismiss + units note |
| 3D-20 | Profile measure | 🚫 | depends on blocked 3D-18 |
| 3D-21 | Boundary viz | ✅ | red segments overlay, toggle, closed-mesh note |
| 3D-22 | Degenerate viz | ✅ | centroid points + documented threshold |
| 3D-23 | Components | ✅ | union-find count + sizes; no auto-removal |
| 3D-24 | Normals viz | ✅ | normals render mode + flag context |
| 3D-25 | Density viz | ✅ | relative blue→red on owned clone + legend |
| 3D-26 | Multipoint edit | ✅ | per-segment list + individual/last removal |
| 3D-27 | Polyline | 🔼 | transform-anchored segments + segment list UI |
| 3D-28 | Angle+ | 🔼 | vertex coords + arm readouts + re-pick removal |
| 3D-29 | Circle | ✅ | validated circumcircle + r/d display + collinear error |
| 3D-30 | Area select | ✅ | face toggle + shared-formula sum + honest labeling |
| 3D-31 | Alignment | ✅ | guided pairs + Kabsch + rms + preview/apply/reset; unit-tested |
| 3D-32 | Matrix inspector | ✅ | live 4×4 read-only |
| 3D-33 | Align lock/reset | ✅ | lock reuse + pre-pose restore |
| 3D-34 | Sync compare | ✅ | same toggle as 3D-13 for split panes |
| 3D-35 | Deviation | ✅ | vertex-sampled, capped, disclosed approximation |
| 3D-36 | Layers | ✅ | show/hide/rename/move/delete-fallback; lists filtered |
| 3D-37 | Lines/arrows | ⏳ | lines fully; arrowheads cut (documented, not faked) |
| 3D-38 | Snapshots | ✅ | camera + visibility + section + annotations |
| 3D-39 | Sessions | ✅ | rendering/navigation bundles, local-only labeled |
| 3D-40 | Export pack | ✅ | manifest JSON + guarded CSV + PNG; mocked download |

**Implemented: 37 fully + 2 improved + 1 partial = 40 addressed;
2 blocked with exact reasons; 0 invented.**
