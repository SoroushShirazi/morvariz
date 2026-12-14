# Batch79 — Geometry Measurement Suite (Group F, 3D-26–30)

All tools use model-space points and the active unit context (assumed-mm
radios or calibrated scale); labels never claim validated dimensions.

## 3D-26 Multi-point distance (improved)

Chain tool existed; now per-segment lengths listed with per-point removal
(last + individual) and segment count. Cumulative total retained.

## 3D-27 Polyline (improved)

Segments drawn as children of the overlay mesh (transform-anchored);
pending chain now shows the same segment list UI as saved output.

## 3D-28 Angle (improved)

Existing three-point tool; added vertex coordinates + arm readouts and
last-point removal (re-pick without restarting). Calculation unchanged
(clamped acos, verified in unit tests).

## 3D-29 Circle (new)

Three-point circumcircle (`circumcircle`: barycentric solution, null on
collinear/near-degenerate with scale-relative guard). UI shows center is
not rendered as geometry — radius/diameter displayed; invalid triples
produce an explicit error, never a fallback radius. Local-only (no
server save; angles precedent).

## 3D-30 Selected-area (new)

Face-pick mode (raycast `faceIndex` on overlay model, toggle select).
Sum via shared `faceArea` over the stats geometry; count + total shown;
labeled "sum of selected triangle areas in model space (not a
projection)". No mm² unless scale confirmed (unit label follows the
same assumeMm context). Reset included.

## Verification

- Unit: right/equilateral/degenerate angles, chain sums, unit-triangle
  area, collinear rejection, unit-circle recovery (`geometry.test.ts`).
- Mocked: mode arming + hints for circle/probe/area.
- i18n: circleTool/circleHint/circleInvalid/areaTool/areaHint/
  areaSelected/areaFaces/areaHonestNote/removePoint/removeLast/
  angleVertex (×4).
