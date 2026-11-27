# Batch73 — Worker Reliability (T6)

Mechanism recap (code, not re-verified here): outbox at-least-once dispatch
with `RowVersion` lost-race skip; job claim-then-execute with `RowVersion`
optimistic claim; retry `min(5·2^attempts, MaxDelay)`; dead-letter at
`MaxAttempts`; idempotent enqueue keys (`EventId` / `(Tenant,IdempotencyKey)`).

## New proofs (this batch, Test DB)
- `WorkerConcurrencyTests.Dual_Relays_Dispatch_The_Same_Event_Exactly_Once`:
  two relays `Task.WhenAll` over one pending row → return counts sum to **1**
  (single OWNER — no double-mark, no poison, no loss). Handler invocations
  measured **≥1**: both racers can execute before either marks, i.e.
  at-least-once EXECUTION is real and consumer idempotency is load-bearing
  (covered by `Audit_Sink_Is_Idempotent_For_Duplicate_EventIds`). The test
  asserts ownership (sum==1, one dispatched row, not dead-letter), not
  exactly-once execution — asserting that would contradict the documented contract.
- `WorkerConcurrencyTests.Dual_Runners_Claim_The_Same_Job_Exactly_Once`:
  two runners over one queued job → counts sum to 1, probe `job:ping == 1`,
  row `Done`. The claim precedes execution, so jobs (unlike outbox events)
  execute exactly once.
- `WorkerConcurrencyTests.Failed_Payment_Leaves_No_Orphan_Outbox_Or_Payment_Rows`:
  over-balance payment rejected → outbox row count UNCHANGED (delta assertion:
  fixture setup audits its own successful mutations), zero payment rows.
  Validation failures never reach any writer.

## Pre-existing (reused, green)
Outbox: idempotent enqueue, exactly-once effect + redelivery skip,
unroutable immediate dead-letter, retry-then-dead-letter at MaxAttempts=2.
Jobs: idempotent enqueue, once-only, flaky-retry-succeeds, always-fail
dead-letters. Audit sink duplicate-`EventId` idempotent.

## Honest limits
- No second relay/runner PROCESS was spawned: overlap is proven at the
  `Task.WhenAll` level against one SQL Server, which exercises the exact
  arbitration primitive (RowVersion) a second process would hit — but process
  crash mid-dispatch and multi-node clock skew are not fault-injected.
- Backoff delays are forced via `NextAttemptUtc` time-travel in tests, not
  wall-clock waits.
