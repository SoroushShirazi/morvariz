# JobRunner Reliability (INITIATIVE 4)

> Owner: Engineer #8 · Workstream: w2-jobs · Branch: `w2-jobs`
> Scope: leased claims, crash reclaim, retry with jittered backoff, dead-letter,
> batch isolation, graceful shutdown. Migration `M135_JobLeases`.

## 1. Findings (audit of the pre-existing runner)

| # | Finding | Severity | Disposition |
|---|---|---|---|
| F-1 | No lease ownership: a `Running` row recorded neither *who* claimed it nor *until when*. A worker that crashed mid-run left the row `Running` forever — never retried, invisible to monitoring. | P0 | Fixed: `LockedBy` + `LockedUntilUtc` |
| F-2 | No reclaim path: the due query only selected `Queued` rows. | P0 | Fixed: expired leases are due |
| F-3 | Concurrent claim relied on `RowVersion` alone with no expiry, so a slow (not dead) worker could never be fenced. | P1 | Fixed: 120s lease + heartbeat renewal |
| F-4 | Deterministic backoff (`5·2ⁿ`, no jitter): a fleet of runners retries a failing dependency in lockstep. | P1 | Fixed: ±20% jitter |
| F-5 | Pure priority-ordered batches: a flood of one job type starves all other handlers. | P1 | Fixed: round-robin interleave by job type |
| F-6 | An unexpected throw inside `RunOneAsync` (e.g. claim-time DB error) aborted the whole batch loop. | P1 | Fixed: per-job try/catch, batch continues |
| F-7 | Shutdown was honoured *between* jobs but `RunDueBatchAsync` did not check the token before the due query. | P2 | Fixed: throw-before-query |
| F-8 | `Failed` enum value exists but is never written (terminal states are `Done`/`DeadLetter`, retries go back to `Queued`). Left as-is: no state-machine change, documented here. | P2 | Accepted |
| F-9 | One batch = one scope for the due query, then one scope per job. Handler business writes and job-completion writes share a scope but not a transaction: execution stays **at-least-once**, handlers must be idempotent (INV-012, unchanged). | — | Documented |

Out of scope (other workstreams): composite index on `(State, LockedUntilUtc)` for the
reclaim scan (index workstream), `JobQueueOptions.LeaseSeconds` configurability
(`OutboxOptions.cs` is owned by another workstream — the lease is a `const` until then),
dashboard/alert plumbing (observability workstream).

## 2. Job lifecycle

```
                  enqueue (idempotent per tenant+key)
                         │
                         ▼
                      ┌──────┐  claim: State=Running, LockedBy=runner-id,
                      │Queued│◄──────── LockedUntilUtc=now+120s ──────────┐
                      └──┬───┘                                            │
             ┌───────────┴────────────┐          ┌────────────────┐        │
             │ success                │ failure  │Running, lease  │ reclaim (Attempts++,
             ▼                        ▼          │expired = crash │ counts the lost attempt)
        ┌────────┐  ┌──────────┐  ┌──────┐        │suspected       │        │
        │  Done  │  │DeadLetter│  │Queued│        └────────────────┘        │
        │(lease  │  │(Attempts │  │retry │                 │               │
        │released│  │>= max)   │  │at now│                 └───────────────┘
        └────────┘  └──────────┘  │+5·2ⁿ ±20%                            │
                                  └─────► (re-enters Queued)              │
                                                                          │
            shutdown: token checked before query AND between jobs; a      │
            cancelled handler rethrows without counting an attempt ───────┘
```

Heartbeat: while a handler runs, the owner renews `LockedUntilUtc` every 40s from a
dedicated scope, and only while it still owns the lease (`LockedBy` match). A lost
race ends the heartbeat silently; the lease then expires and the row is reclaimable.
Terminal states clear `LockedUntilUtc`; `LockedBy` stays as last-owner audit.

## 3. Lease table (`platform.JobQueueItems`, M135)

| Column | Type | Null | Meaning |
|---|---|---|---|
| `LockedBy` | nvarchar(max) | yes | Lease owner: `runner-<guid>` per process. Set on claim/reclaim, kept on terminal rows as last-owner audit. |
| `LockedUntilUtc` | datetimeoffset | yes | Lease expiry. Non-null only while `Running`. Live lease ⇒ only the owner may touch the row; expired ⇒ any runner may reclaim. |
| `StartedAtUtc` | datetimeoffset | yes | First `Running` transition of the current execution chain. `Running` + old `StartedAtUtc` + live lease = long job; + expired lease = crash recovered. |

Claim/reclaim arbitration is the guarded `SaveChanges` on the `RowVersion`
concurrency token: concurrent claimants collide and exactly one wins; the loser
returns `false` and emits no side effects (no handler run, no metrics, no delivery
state change). Re-verified on completion: if a lease expired mid-run and another
runner reclaimed the row, our terminal save throws `DbUpdateConcurrencyException`
and we skip — the new owner's outcome stands.

## 4. Crash / poison recovery procedure (operator)

1. **Suspect stuck jobs**: `Running` with `LockedUntilUtc < SYSUTCDATETIME()`.
   These are reclaimed automatically on the next poll (≤ `PollIntervalSeconds`, 5s default).
2. **Long but live**: `Running` with `LockedUntilUtc > now` and fresh heartbeats
   (`LockedUntilUtc` keeps moving). Do nothing — the owner is alive.
3. **Poison**: `DeadLetter` rows keep `Attempts`, `LastError` (truncated, PII-free for
   delivery jobs), and `LockedBy` (which runner gave up). Fix the cause, then requeue
   manually: `UPDATE … SET State=0, Attempts=0, NextAttemptUtc=NULL WHERE Id=…`.
   Delivery payloads were redacted to `{}` on dead-letter — re-enqueue from the source intent.
4. **Shutdown**: runners check the token before the due query and between jobs; in-flight
   handlers receive the token and must honour it. No claim is taken after cancellation.

## 5. Monitoring (queries)

```sql
-- Pending backlog by type (queue depth)
SELECT JobType, COUNT(*) AS Pending
FROM platform.JobQueueItems
WHERE State = 0 AND (NextAttemptUtc IS NULL OR NextAttemptUtc <= SYSUTCDATETIME())
GROUP BY JobType;

-- Stuck: crashed or stalled owners awaiting reclaim
SELECT Id, JobType, LockedBy, LockedUntilUtc, StartedAtUtc, Attempts
FROM platform.JobQueueItems
WHERE State = 1 AND LockedUntilUtc IS NOT NULL AND LockedUntilUtc < SYSUTCDATETIME();

-- Long-running but alive (verify LockedUntilUtc keeps advancing)
SELECT Id, JobType, LockedBy, LockedUntilUtc, StartedAtUtc
FROM platform.JobQueueItems
WHERE State = 1 AND (LockedUntilUtc IS NULL OR LockedUntilUtc >= SYSUTCDATETIME());

-- Dead-letter triage
SELECT JobType, COUNT(*) AS Dead, MAX(Attempts) AS MaxAttempts
FROM platform.JobQueueItems WHERE State = 4 GROUP BY JobType;
```

Alert thresholds (for the observability workstream): stuck > 0 for > 2 polls;
`DeadLetter` growth > 0 over 15 min; pending backlog growth per type.

## 6. Verification

- New: `tests/DentalLab.IntegrationTests/JobRunnerReliabilityTests.cs` — 7 tests
  (parallel claim-once, crash reclaim, live-lease fence, poison dead-letter + batch
  survival, shutdown-between-jobs, backoff bounds, planner interleave).
- Existing `JobTests` (4 tests) still green — retry/dead-letter contract unchanged.
- Known pre-existing failure, unrelated: `NotificationParallelDedupTests` fails on the
  base commit too (verified via `git stash`).
