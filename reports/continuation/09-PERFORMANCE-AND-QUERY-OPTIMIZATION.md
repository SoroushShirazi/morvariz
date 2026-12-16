# 09 — Performance + Query Optimization (Delta; base in finalization PERFORMANCE report)

No optimization applied this phase (deliberate: measure-first rule). Conditions re-confirmed read-only; acceptance
requires before/after numbers that do not exist yet.

## Targets with baselines to capture (representative data, isolated stack)
1. OverviewCards 9× + Home ~20× fan-outs: per-mount request count + p95 latency + DB query count (EF logging).
   Action: `cases/summary` + `tasks/summary` + dashboard overview aggregates (1–2 reqs; totals identical).
2. EquipmentCenter `LoadFactsAsync` ~8 parallel queries (~22k rows): row counts + durations + plans; push-down + ceilings.
3. Measure/compare buffering (64MB STL; 2× compare): peak Gen2/LOH + GC pause via dotnet counters; stream/span target ≤ ~1.2× file.
4. Serializable contention: concurrent allocation test; user-visible 409 rate; narrow scope + retry contract.
5. Pollers (7 + 4 frontend): idle DB QPS per worker; jitter/backoff + index confirmation.
6. `useApi` abort: completed-vs-issued server queries during rapid filter typing; wire `AbortController`.
7. Bundle: stats-based three duplication proof; single-chunk accept; route-transfer on throttled network.

## Guardrails
No caching of fresh-critical data without invalidation rules; no single-tiny-dataset claims; every item: before/after
query count + p50/p95 + dataset characteristics + code change + regression test + remaining limits. Fabrication = fail.
