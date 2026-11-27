# Frontend Performance Baseline (Batch103 — measured, loopback/dev)

`vite build` ~3–5 s; main chunk 1636.80 kB (gzip 431.82) / ModelViewport 690.47 kB (gzip 175.90) / Studio 164.36 kB (gzip 44.20); pre-existing chunk-size warning documented. Real spec durations: batch97 ~1–3.5 s, portal ~2–3 s, saas ~1.7 s per test (device variance noted). No memoization spam; palette debounced+aborted; server paging; lazy Studio. No optimization performed (no demonstrated bottleneck); no before/after invented (nothing changed). Reproduction: build + `E2E_*` runs on isolated stacks.
