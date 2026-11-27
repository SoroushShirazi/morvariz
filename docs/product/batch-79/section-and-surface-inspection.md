# Batch79 — Section & Surface Inspection (Group D, 3D-16–20)

## 3D-16 Multiple clipping planes (new)

`setClipPlanes` handle + pooled `THREE.Plane` array shared by all
materials (mutated in place; no per-drag recompile). Primary plane (axis/
flip/offset slider) + N extra planes each with axis/offset/flip/enable/
delete. World-space, visual-only; geometry untouched. Single-plane setters
map to one-element lists (backward compatible).

## 3D-17 Section presets (new)

Front (z/50), side (x/50), horizontal (y/50) one-click configurations
using the same offset math as the slider. Custom setups remain.

## 3D-18 Contour extraction — BLOCKED (documented)

No robust contour algorithm exists in three.js core; marching-sections
over indexed BufferGeometry with correct hole handling is out of scope
for a safe implementation here. The section shows the true clipped
surface (honest clipping, no fabricated outlines). Marked blocked with
this exact reason.

## 3D-19 Surface probe (new)

Hover readout (point/face/normal) + click-to-lock probe card with model-
space coordinates, face index, normal, focus button, dismiss, and an
explicit units note. Normals are geometry-space (= model space).

## 3D-20 Section profile measurement — BLOCKED (depends on 18)

No contours → no contour measurements. Documented; not faked.

## Verification

- Mocked: presets/planes UI present (interaction covered by section
  specs where pre-existing).
- i18n: extraPlanes/addPlane/sectionPresets/sectionPreset_{front,side,
  horizontal}/probe*/focusProbe/hover readout (×4).
