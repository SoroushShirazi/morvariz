# Batch80 — Performance & Resource Management

## Lifecycle fixes shipped in Batch80 scope

1. **WebGL probe leak fixed**: `webglAvailable()` allocated a GL context
   per render; cached after first probe. Previously it exhausted the
   context budget under re-renders and killed the live viewport (the
   `glLost` overlay appeared on a healthy page).
2. **Forced context release on unmount**: `renderer.forceContextLoss()`
   (guarded) in the viewport cleanup, so repeated Studio visits in one
   browser session no longer accumulate dead contexts. Verified: 5
   studio-heavy mocked files in one run now pass (previously
   cross-file context exhaustion).
3. Disposal preserved: caller-owned parsed buffers never disposed by
   the viewer; owned clones (density/points), overlay artefacts,
   gizmo, box helpers, materials, hover marker all released; RAF +
   observers + listeners torn down.

## Measurement approach (honest)

- Unit math: 18/18 in ~130ms (vitest).
- Perf76 evidence reused: 20k-triangle synthetic STL parses with
  real stats paint timing (~1s wall, recorded in-suite).
- No invented FPS or improvement percentages. Large-model profiling
  and multi-viewport GPU cost remain unmeasured (stated limitation).

## Resource rules (unchanged, re-verified)

- No duplicate geometry retention (density/points use owned clones,
  disposed on mode change/removal/unmount; WeakMap cache shares one
  attribute per geometry, no copies).
- No eager loading: models parse on explicit user action; panes share
  the same buffers (no per-pane copies).
- Main-thread parsing is synchronous three.js work; the import queue
  serializes it (one model at a time) so a batch never compounds jank.
