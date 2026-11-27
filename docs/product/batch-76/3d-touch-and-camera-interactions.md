# Batch76 — 3D Touch & Camera Interactions (Pillar B)

Verified against the audit; no behavior invented:
- One-finger orbit / pinch-zoom / two-finger dolly+pan now deterministic
  (explicit mapping + canvas-owned touch-action). Tap = select/measure point
  (≤4px rule unchanged); keyboard Enter/Space = center raycast (unchanged).
- Camera presets reposition for real (7 buttons); fit/frame/selection unchanged.
- No orthographic mode exists — NOT added (would be a new projection system;
  documented as absent, not implied anywhere in UI).
- No orientation cube — active-preset indicator (dot + aria-pressed) makes the
  current orientation explicit instead.
- Measurement/angle/pin touch: same tap path as mouse (pointer events), now
  reliable on mobile viewports thanks to gesture ownership.
- Transform gizmo unchanged (desktop-precision tool; touch-drag works through
  the same pointer path, no separate handle invented).
