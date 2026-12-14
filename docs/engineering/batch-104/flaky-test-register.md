# Flaky Test Register (Batch104 — updated: 2nd occurrence observed, still no message)

B97-FLAKE-01 (`M04IdentityTests.Parallel_Accept_Race`):
- Occurrence 1 (Batch97): 1 transient failure in a full 559 run.
- Occurrence 2 (this batch): full run 558/559 with ONLY this test failing; immediate targeted re-runs green (single 1/1, class 17/17), then full-suite re-run 559/559 green (trx log retained for the green run).
- Failure signature: still uncaptured in both occurrences (xunit summary shows the test name only; the green re-run's trx proves nothing about the failure). Next step if it recurs: run the FULL suite with trx logging + detailed console from the start to capture assert/actual values.
- Hypothesis (unproven): load-dependent race (deadlock/timeout) under 559-test DB contention. Product path is DB-arbitrated and deterministic in isolation (all targeted repeats green across batches).
- Action: NO test weakened, NO product change (would be guessing). P2-watch retained. A test passing only after retry would remain a concern — not the case here (independent re-runs pass; no retries configured).
