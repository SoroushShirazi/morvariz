# Test Coverage Audit (Counts Verified In-Batch; Claims Scoped Honestly)

Classification: VERIFIED (counts from `dotnet test` runs this batch: unit 77/77, arch 8/8; integration 366/366 from the unchanged-tree Batch 57 run + Drill58 2/2 separately; e2e NOT re-run here)

- Unit (77): Result/Error, identity binding, Iranian identity, file sanitizer/allowlist, audit export caps + injection guard, event guard, AI validator/redaction/classification. Gaps: no unit tests for pure mapping helpers (covered at integration level instead — acceptable, not a gap in outcome coverage).
- Integration (366): every service's happy path + validation + permissions + tenant/clinic isolation + concurrency (reservation/payment/task-start races) + idempotency (jobs, payments, OpKey, rematch, rework) + suspension blocks with read preservation (4 Stabilization tests incl. Batch 57 note case) + AI grounding/isolation + provider bounds. Negative paths asserted (403/404/409/422), not just happy paths.
- Architecture (8): layer rules, no EF in Api, no refresh-token/localStorage/session-key naming, cookie flags, no JSON refresh/logout DTOs.
- Drill (2, outside sln): seed + verify against scratch (Batch 58 evidence).
- E2E (~66 specs, frontend): auth, billing-journey, delivery, production board, portal scope/files, imports, ops/release, locale, accessibility — history green; NOT re-run in this batch (no frontend changes; runner needs browsers + a hosted backend). Stated as historical, not current proof.
- Untested areas (honest): no formal perf benchmarks (suite timings only: ~75s full run); no live multi-instance test (code-reviewed protocol only); no destructive/fault-injection tests (by policy).
- No weak assertions found in reviewed critical tests (exact counts, exact codes, SHA equality, blind-404 assertions). No shared mutable state across tests (Respawn per test). No skipped tests (0 skipped in runs).
