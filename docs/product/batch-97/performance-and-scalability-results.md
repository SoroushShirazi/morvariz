# Performance & Scalability Results (Batch97 — measured, loopback, single samples)

Environment: repo API (Debug) + Test_E2E DB on localhost, 2026-11-05. Indicative only — not benchmarks, no targets set (business decision open).

| Probe | Result |
|---|---|
| `GET /api/v1/info` | ~39 ms |
| `GET /health/live` | ~34 ms |
| `GET /health/ready` (DB+storage probes) | ~42 ms |
| `dotnet build` API | ~15 s, 0 errors (35 pre-existing warnings) |
| `tsc --noEmit` | clean (~20 s) |
| `vite build` | green (~4 s) |
| Backend integration suite | 559 passed, 2 m 38 s |
| Mocked browser suite | 97 passed, ~3.3 min |
| Real specs (batch97+saas+portal+billing+dental-chart) | 20 passed, seconds each |

Design notes: paginated lists with caps, bounded scans (Cap 200 analytics), no N+1 found in audited paths (counts via `CountBy*`/aggregates), Studio three.js lazy-loaded, GPU cleanup on unmount (pre-existing). No bottleneck demonstrated; no optimization performed. Outbox/backlog depth is queried live (Ops), not shipped anywhere.
