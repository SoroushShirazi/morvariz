# Batch79 — Camera & Navigation (Group C, 3D-11–15)

## 3D-11 Named viewpoints (new)

Save/restore/rename(implicit)/delete camera pose (position + target) via
new `getCameraState`/`setCameraState` handle methods. Browser-local
(`VIEWPOINTS_KEY`), honestly labeled. Verified: mocked save → reload →
restore.

## 3D-12 Three-view inspection (new, honest partial)

No orthographic camera exists in the codebase and adding three independent
renderers would triple GPU cost on mobile; instead: synchronized
front/side/top preset panes + main perspective over the SAME models via
reused `ComparePane` (+preset prop). Labeled "three-view", never
"orthographic". Selection shared (same Studio state).

## 3D-13 Synchronized navigation (new)

Sync toggle propagates preset + fit to split and three-view panes
(`paneHandles`). Independent inspection remains the default (sync off).

## 3D-14 Navigation profiles (new)

Mouse/trackpad/touch profiles (rotate/pan/zoom speeds + damping) applied
to live OrbitControls via `setNavProfile`/navProfile effect, persisted in
prefs. Touch profile keeps one-finger orbit, higher speeds.

## 3D-15 Surface selection & focus (improved)

Hover raycast (rAF-throttled, drag-aware) with marker + model-space point
/ face index / normal readout; click-to-lock probe (3D-19); focus-point
framing; existing click-select + frameModel retained. Pointer mapping,
DPR, resize, touch all reuse the proven paths.

## Verification

- Mocked: viewpoint persistence; hover/probe arming (canvas picking
  covered by pre-existing studio interaction specs).
- i18n: navProfile/navMouse/navTrackpad/navTouch/threeView(+Note)/
  syncCameras/viewpointPanel/saveViewpoint/viewpointName (×4).
