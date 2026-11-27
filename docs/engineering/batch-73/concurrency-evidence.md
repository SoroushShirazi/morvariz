# Batch73 — Concurrency Evidence (T5)

Harness: serial xUnit collection, Respawn reset per test, Test DB, separate
request scopes per racer (`root.CreateScope()`), genuine overlap via
`Barrier(2)` + `Task.WhenAll(Task.Run, Task.Run)` unless noted.

## Pre-existing (reused, all green in this batch's full run)
- `Concurrent_Payments_Cannot_Overpay` — 1 success / 1 fail, balances exact.
- `Concurrent_Reservations_Cannot_Overallocate` — 1 ok / 1 conflict|validation.
- `Concurrent_Task_Start_Allows_Exactly_One_Winner` + 10-race repeat
  (guard-path vs rowversion-path counted).
- `Parallel_Accept_Race_Yields_Single_Membership` (4 racers).
- `Concurrent_Refresh_Exactly_One_Wins`, `Concurrent_Verify_SingleConsume_Holds`.
- `Concurrent_Same_Key_Creates_Exactly_One_Row` (overlapping scopes, sequential saves).

## New (this batch)
- `TaskCompleteConcurrencyTests.Concurrent_Task_Complete_Allows_Exactly_One_Winner`:
  Barrier(2) `CompleteTaskAsync` race on an Open task → exactly 1 winner
  (`Completed`), loser `conflict|Only active tasks can complete…` (guard) or
  `changed concurrently` (rowversion). Row verified `Completed`.
- `NotificationParallelDedupTests.Concurrent_Duplicate_Delivery_Yields_Exactly_One_Row`:
  true-parallel `SaveChangesAsync` race on the same dedupe key (staged first,
  barrier, then concurrent saves) → exactly 1 winner, loser
  `ConcurrencyConflictException(uniqueness)`, `CountUnread == 1`.

## Paths observed
Losers fail closed through exactly two paths: domain guard (`conflict|Only …`)
or RowVersion (`changed concurrently` / `uniqueness`). No silent success, no
partial writes, no 500s in any race.

## Not proven (honest limits)
- Races run on one machine against one SQL Server; multi-instance interleavings
  beyond two racers, and cross-process races, are covered by code-review
  (`Detach+skip`, RowVersion claims) + the dual-relay/runner tests (T6), not by
  live multi-node fault injection.
- Bulk-transition races (`POST /tasks/bulk` under concurrency) are not
  race-tested; per-item results already report partial failures honestly.
