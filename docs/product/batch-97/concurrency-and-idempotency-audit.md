# Concurrency & Idempotency Audit (Batch97)

- Every consequential write carries: idempotency key or unique business key (outbox EventId, delivery org+sub+event, callbacks org+partner+key, invitation token hash, refresh_token hash + RowVersion), RowVersion on mutable aggregates, single-UoW transaction, retry-safe handlers (relay backoff `min(5*2^n)`, dead-letter on poison/exhaustion), 409 on conflict with refresh-and-retry guidance.
- Deterministic tests (existing, all green in 559): dual-relay/dual-runner exact-once, flaky-retry recovery, poison dead-letter, no-orphan payment, invitation accept single-use, refresh rotation single-use.
- Sequenced-submit ≠ concurrency proof — the above are genuine multi-instance races (TestScope + parallel runners), not sequential replays.
- No external physical operation is retried blindly (dispatch is manual/sandbox; webhook dispatch is labeled-simulated). No new concurrency defect found; no change made.
