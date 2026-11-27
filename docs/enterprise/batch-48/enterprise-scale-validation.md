# Enterprise Scale Validation

Classification: VERIFIED (measured) | ASSUMPTION (workload shape)

## Method

Isolated Test DB (`DentalLabOs_Test`) + Respawn per test. Measured load = test-suite execution, NOT production traffic. No production volumes invented; no new infra.

## Measured (this batch)

- Unit 77/77 (~66ms), Arch 8/8 (~640ms) — no I/O.
- `AiCopilotTests` 6/6 (~1–3s), `EnterpriseTenantIsolationTests` 5/5 (~2s), Outbox/Job/Ops 10/10 (~1s) — real SQL, per-test reset.
- Workload shapes exercised: 2-org isolation, invite→accept→role-bump→remove lifecycle, suspended-org write-block/read-preserved, empty-tenant enqueue rejection, queue/outbox depths, 2000-row export cap path, demand/supplier caps.

## Contention / fairness notes (from code, not load tests)

Tenant selectivity via `OrgId` indexes + filtered indexes; queue FIFO by `CreatedAt` (no per-org fairness scheduler); pooling is ADO.NET defaults; large-org effects unmeasured; caches are per-request (no cross-tenant cache to poison). No Batch 39 perf harness found in-repo (milestone-status reference only) — historical values not re-stated.

## To validate before enterprise rollout (PROPOSED)

Seeded multi-org fixture (N orgs × M users × K cases), concurrent-upload + concurrent-analytics + queue-backlog scenarios on Test infra, p50/p95 + dead-letter + pool-exhaustion signals; stop before Dev/prod. Do not add infra to "demonstrate scale."
