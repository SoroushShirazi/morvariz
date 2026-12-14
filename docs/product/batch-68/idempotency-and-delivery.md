# Idempotency and Delivery

## Strategy
1. **Policy keys, not timestamps**: every emission uses `{event}:{resource}:{recipient}`.
   The same business outcome retried always computes the same key.
2. **Check-then-insert**: `NotificationService.CreateAsync` returns the existing row when
   the key exists (success, not conflict) — endpoint/service retries resolve deterministically.
3. **Unique backstop**: `UX_Notification_Org_Dedupe` guarantees zero duplicate rows even in a
   true simultaneous race. Residual posture (proven by `NotificationHardeningTests`):
   `EfUnitOfWork` translates SQL 2601/2627 into `ConcurrencyConflictException`, which
   `GlobalExceptionHandler` maps to 409 conflict — the retry then resolves to the existing
   row via rule 1. No raw database error ever reaches the client.
4. **No out-of-band delivery**: no worker, no fire-and-forget, no external calls — nothing to
   retry outside the request, nothing to observe without a trail (failures surface as request
   errors, never silent).

## Why not the outbox relay
The relay dispatches integration events to handlers; only audit + jobs use it today. Routing
10 per-recipient inbox writes through it would add message types, a handler, async fan-out
latency, and a second failure domain — for writes that must commit WITH the business change
anyway. Direct same-UoW creation is atomic by construction. Revisit only if cross-process
fan-out (e.g., digest, multi-device) is ever required.

## Concurrency evidence
- Service tests cover: same-event-twice → 1 row (ticket re-assign), rework idempotent
  early-return → no row, bulk-reassign reuses the single-task policy (no double rows —
  `BulkReassignAsync` loops `ReassignTaskAsync`, one row per task).
- Read transitions use `RowVersion` (`ConcurrencyConflictException` → 409 refresh-and-retry,
  same pattern as tickets/tasks).
- Multi-instance relay safety is inherited (untouched); notifications add no background
  processing, so no multi-instance claim is needed or made.
