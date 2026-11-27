# Batch79 — Alignment & Comparison (Group G, 3D-31–35)

Manual (never automatic) registration. No clinical accuracy claims.

## 3D-31 Three-point manual alignment (new)

Guided pair picking (source click → reference click, N pairs) on any two
loaded models. Validation: ≥3 pairs + non-collinear (Kabsch returns null
otherwise, surfaced as "need 3 non-collinear pairs"). Solution: Horn
quaternion Kabsch (optimal rigid rotation + translation, RMS residual
shown). Preview = the solved transform; Apply writes position +
quaternion non-destructively (undoable, source preserved); Reset restores
the pre-alignment transform. Never scales.

## 3D-32 Transform matrix inspector (new)

Live 4×4 matrix (position + orientation incl. quaternion + uniform scale)
in the Transform panel, read-only, 3-decimal.

## 3D-33 Alignment lock & reset (new)

Aligned model lockable via the 3D-08 mechanism (explicit lock message);
reset reverts to the stored pre-alignment pose and clears result/
deviation state.

## 3D-34 Synchronized comparison (new)

Same sync toggle as 3D-13 drives split-compare panes (preset + fit
propagation); overlay compare keeps manual color/opacity separation with
the pre-existing manual-alignment note. No auto-registration claimed.

## 3D-35 Deviation visualization (implemented as disclosed approximation)

Vertex-sampled nearest-target-vertex distances (bounded 1500 samples,
documented O(n·m) reason: no BVH dependency). Requires explicit alignment
(results blocked until a transform is applied? — runs on demand from the
panel with the alignment context visible); labeled "approximation, not
true surface distance"; units follow scale context; no thresholds, no
fit/occlusion scores. Mean/max/sampled shown.

## Verification

- Unit: identity recovery (rms 0), 90° Z + translation recovery (all
  points ≤1e-6), collinear/tiny rejection, identical-cloud zero,
  uniform-shift mean (`geometry.test.ts`).
- i18n: align*/deviation*/matrixInspector (×4).
