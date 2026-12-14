# Performance (MP01)

No new perf work (nothing regressed — no heavy deps added; Wave 1 is string-only). Standing architecture: route-lazy Studio (`Suspense` + dynamic import; 3D never loads on unrelated routes), paged lists (≤200), GPU-resident geometry, debounced searches, no remounting nav shell, transform-free transitions. Baselines (Batch109, same machine): dashboard <3.5s cold nav in E2E, cases <2.5s, 1.9MB STL <4s to first render, mocked suite ~4min, real shell trio ~3min. No invented targets; no fidelity reductions; no skeleton-masked slowness found.
