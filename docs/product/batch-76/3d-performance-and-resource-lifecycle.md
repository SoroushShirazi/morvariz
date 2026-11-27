# Batch76 — 3D Performance & Resource Lifecycle (Pillar B)

- Shadows: confirmed absent (no shadow maps/lights anywhere) — correct for an
  inspection viewer; nothing to tune.
- Suspend-on-hidden (new): tab hidden or viewport off-screen stops the RAF
  loop without teardown; resumes on visible. Route unmount remains the full
  stop. No frame-rate claim (not measured; structural improvement only).
- Pixel ratio: coarse pointers capped at 1.5x (was flat 2x); re-evaluated on
  resize. Detail preserved (no geometry simplification).
- Disposal: unmount now frees Line/Grid/Axes geometries+materials (leaked
  before); model removal/replacement disposes overlay groups (was bare
  clear); per-redraw cleanup unchanged. No shared-resource disposal: parsed
  mesh buffers still belong to the caller by contract.
- No `visibilitychange` metrics, no memory benchmarks — deliberately not
  claimed. Multi-viewport compare still runs 3 loops while open (documented
  cost, unchanged).
