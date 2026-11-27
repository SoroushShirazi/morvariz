# Batch79 — Performance & Resource Lifecycle

- New allocations and their disposal: hover marker (scene-owned,
  disposed on unmount); diagnostic LineSegments/Points (tagged
  `userData.diag`, removed on rebuild/unmount, geometries/materials
  disposed); density color clones (ownedGeometry pattern, disposed on
  mode change/removal/unmount; cached attribute shared, not duplicated);
  normals materials (standard material disposal path).
- No new animation loops, no new observers; hover raycast is
  rAF-throttled and skipped while dragging; RAF suspend preserved.
- Multi-plane pool mutated in place (no per-drag recompile).
- Measured evidence: unit suite 18/18 in ~130ms; no invented FPS/memory
  claims. Import of the 4-face synthetic STL is instant; large-model
  profiling remains future work (stated, not claimed).
- Cleanup verified by existing unmount paths (traverse disposes owned
  artefacts; caller-owned parsed buffers never disposed by the viewer).
