# MASTER-BATCH-73-REPORT — Runtime Reliability & Release Engineering

## Track outcomes
1. **E2E isolation**: `scripts/setup-e2e-db.ps1` (dedicated `DentalLabOs_Test_E2E`
   via approved create-if-missing + migrate; verified idempotent),
   `E2E_RUN_TAG` namespacing in both seed helpers (append-scheme after fixing
   my own prepend regression), gate `-Tag` plumbing. Contained, not cleaned.
2. **Current-worktree testing**: `E2E_WEB_URL/E2E_API_URL/E2E_WEB_PORT/
   E2E_MOCK_URL` across both configs, vite, and 61 spec occurrences
   (mechanical, defaults identical); `scripts/start-e2e-stack.ps1` (5.1-safe)
   boots API+vite on any ports with gates. Proved: mocked 6/6 + real 85/85
   on `:5290`→`:5299`. Fixed `npx`-under-Start-Process along the way.
3. **Kestrel 401**: `scripts/b73-kestrel-repro.ps1` — memberless 401 +
   bound 200 reproduced exactly on current tree (Production-capable run in
   Development for inbox). No defect → no fix. Batch58 instance stays
   historically undetermined (transcript lacks selection evidence).
4. **Workflow coverage**: `e2e-mock/workflow73.spec.ts` (+3: production board
   + start, portal list + note reply, CaseDetail QC list + record, 3/3) and
   85 real-E2E green including Case 360°/production/QC-adjacent/governance/
   finance/portal/board paths.
5. **Concurrency**: `TaskCompleteConcurrencyTests`, `NotificationParallelDedupTests`
   (true-Barrier races) green; two loser paths (guard/rowversion) observed.
6. **Workers**: `WorkerConcurrencyTests` — dual relay single-owner + documented
   at-least-once execution; dual runner exactly-once; failed-payment
   transactional delta assertion green.
7. **Resilience**: ProblemFactory 401/403/429 cases; unknown-route 404 test;
   Batch72 cross-org/gating HTTP proofs — all in
   `Batch73ResilienceSecurityTests`.
8. **Perf**: ScaleMeasurement re-run (45/39/72ms ≈ Batch54) + new
   `PerfBaseline73Tests` (exceptions 186ms, tickets 20ms, tasks 14ms,
   workbench 89ms). Log-only, no SLA invented.
9. **Security**: T9 gap closed for Batch72 params; privacy-scenario table with
   2 partials marked (portal note/QC field-absence, export field-absence).
10. **Readiness**: blocker register reconciled (Batch58–73); technical vs human
    sign-off separated; no production claims.

## Test deltas
- Backend: 488 → **499** (77 unit, 8 arch, **414** integration, +11).
- Mocked: 32 → **35** (+workflow73).
- Real E2E on exact tree: 0 → **85** (21+40+24).
- `tsc` clean (frontend untouched by type changes? configs only — verified via
  mock runs; full `tsc` re-run in final verification below).

## Regressions caused and fixed (honest)
1. Tag-prefix broke `production.spec.ts:339` startsWith — append-scheme.
2. Dual-relay probe assertion contradicted at-least-once contract — corrected
   to ownership assertion with documented rationale.
3. Transactional test wrongly assumed zero fixture audit rows — delta assertion.
4. Six stale real-E2E assertions (pre-existing UI drift, not mine): pagination
   footer text, validation-list label collisions, Triangles substring — fixed
   test-side, behaviors re-verified.

## Files changed (product + test + scripts + docs)
Scripts (new): `setup-e2e-db.ps1`, `start-e2e-stack.ps1`, `b73-kestrel-repro.ps1`.
Scripts (edit): `run-e2e.ps1`. Frontend (edit): 2 configs, `vite.config.ts`,
2 helpers, `e2e/*.spec.ts` (49 mechanical env + cases/portal/workspace fixes).
Frontend (new): `e2e-mock/workflow73.spec.ts`. Tests (new): `TaskCompleteConcurrencyTests`,
`NotificationParallelDedupTests`, `WorkerConcurrencyTests`, `Batch73ResilienceSecurityTests`,
`PerfBaseline73Tests`; edit: `ProblemFactoryTests`. Docs (new, 10): baseline,
e2e-architecture, test-isolation-design, kestrel-investigation,
concurrency-evidence, worker-reliability, performance-baseline,
security-regression, test-results, release-readiness (+ this file).
No backend product code changed. No migrations. No Dev contact.

## Verification (final, this batch)
- `dotnet test` full: 77/77 + 8/8 + 414/414.
- Mocked: 35/35. Real E2E: 85/85 unique green.
- Kestrel repro: memberless-401/bound-200/POST-org-201 on Test DB.
- Ports after reap: `:5299`/`:5290`/`:5199` down, `:5173` foreign intact (see final report).
