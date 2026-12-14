# API Scale Performance (Laboratory Measurements — No SLAs)

Classification: MEASURED (lab hardware, Test DB, tiny synthetic fixture) | ASSUMPTION (profiles)

Environment: local SQL Server, single host, 5-org fixture (§4 micro-scale). Timings are lab observations, not capacity claims.

| Endpoint group | Measurement | Result |
|---|---|---|
| Case search + cross-probe, 5 parallel org sessions | Stopwatch over parallel tasks | 42ms total, 0 errors, all cross reads `not-found` |
| Per-org ops reads (depths + failures + storage) × 5 | Sequential loop | 65ms total |
| Asset upload × 5 orgs (284B STL each) | Sequential uploads | 43ms total (+2s incl. fixture seeding for that test) |
| Fixture seeding (5 orgs × full workflow incl. auth, uploads, inspections) | Suite setup | seconds per test (4–13s per measurement test incl. Respawn reset) |
| Full integration suite (361 tests) | Regression wall-clock | ~75s (flat vs 74s pre-change) |

Single-org vs multi-org: per-org counts exact (2/2/2/2) with no cross-talk at fixture scale; no organization disproportionately affects others (no shared mutable state beyond indexed tables + FIFO queues). Error/timeout rates: 0 in all lab runs; response sizes trivial (counts + truncated labels); DB command counts: per-request handful of indexed reads (verified by design, not profiled per query — profiler-gated follow-up if volume grows 100×).

Low vs elevated vs sustained: only low-concurrency lab bursts measured (5 parallel). Elevated/sustained load: UNMEASURED (needs staging + load driver — DECISION REQUIRED infra). No production SLA invented; noisy-tenant behavior unmeasured beyond FIFO observation (see §7).
