# Outbox reliability

> Workstream: Outbox reliability + idempotency (INITIATIVE 4). Scope: `OutboxWriter`,
> `OutboxRelay`, the `platform.OutboxMessages` row, retry/dead-letter policy, and recovery.

## State machine

```
              enqueue (writer, same UoW as business change)
                 |
                 v
              PENDING  (DispatchedAtUtc IS NULL, not dead, NextAttemptUtc IS NULL or past)
                 |
                 +-- claim (atomic UPDATE of NextAttemptUtc = now + ClaimLeaseSeconds,
                 |         guarded by RowVersion; loser gets DbUpdateConcurrencyException
                 |         and skips BEFORE any handler runs)
                 |
                 v
           CLAIMED (leased; invisible to other relays until the lease expires)
            /       \
     success         handler throws / shutdown
      /                   \
DISPATCHED            attempt++ → NextAttemptUtc = now + backoff±20%
(DispatchedAtUtc      attempts >= MaxAttempts → DEAD-LETTER
 set, lease cleared)  poison (unknown type/handler/bad payload) → DEAD-LETTER immediately
```

At-least-once: a crash between claim and outcome only delays redelivery until the lease
(default 300s) expires. Consumers MUST be idempotent on `EventId` (writer dedupes on the
unique `EventId` index, INV-012 — including under concurrent writers via check-then-insert
plus a unique-violation fallback that returns the winner's row).

## Retry table

| Attempt | Base delay (`5s × 2^attempts`) | Actual (base ±20% jitter) |
|--------:|-------------------------------:|---------------------------|
| 1 | 10s | 8–12s |
| 2 | 20s | 16–24s |
| 3 | 40s | 32–48s |
| … | doubles | … |
| cap | `MaxDelayMinutes` (default 15min) | never exceeds the cap |

Defaults: poll 5s, batch 50, `MaxAttempts` 10, `MaxDelayMinutes` 15, `ClaimLeaseSeconds` 300.
After `MaxAttempts` the row is dead-lettered with `LastError` naming the real handler cause
(reflection wrappers are unwrapped at dispatch). Shutdown releases the claim lease immediately
so a restart redelivers without waiting out the lease; if the release write itself is
interrupted, the lease expiry is the fallback — redelivery still happens, at most late.

## Recovery runbook

1. **Inspect.** Query `platform.OutboxMessages`:
   `SELECT EventName, IsDeadLetter, DispatchAttempts, NextAttemptUtc, LastError, CreatedAtUtc
   FROM platform.OutboxMessages WHERE DispatchedAtUtc IS NULL ORDER BY CreatedAtUtc;`
2. **Triage dead-letters** (`IsDeadLetter = 1`): `LastError` starting with `No handler` /
   `No handler implementation` / `Payload` = poison — fix the registration or payload shape,
   never just requeue. Handler business errors = fix the consumer or the data, then requeue.
3. **Requeue a fixed row** (only after the cause is fixed):
   `UPDATE platform.OutboxMessages SET IsDeadLetter = 0, DispatchAttempts = 0,
   NextAttemptUtc = NULL, LastError = NULL WHERE Id = '…';`
   The next relay poll reclaims it. Requeueing poison without a fix recreates the dead-letter.
4. **Stuck pending, no dead-letters:** check the relay host is running (poll loop logs
   `Outbox relay batch failed` on batch errors), then check depth/age metrics below.
5. **Two hosts disputing rows** is normal: the loser logs at Debug
   (`claimed by another relay`) and skips. A sudden storm of these means overlapping
   deployments or clock skew — verify NTP and rollout sequencing.

## Metrics to alert on

| Signal | Source | Suggested alert |
|---|---|---|
| Queue depth (pending rows) | `SELECT COUNT(*) … WHERE DispatchedAtUtc IS NULL AND IsDeadLetter = 0` (see `OpsStore`) | > 1000 for > 10 min, or monotonic growth over 3 polls |
| Oldest pending age | `MIN(CreatedAtUtc)` over pending | > 15 min (exceeds worst-case backoff headroom) |
| Dead-letter count | `OutboxDeadLettered` counter + dead-letter row count | any increase (dead-letter is always actionable) |
| Dispatch rate drop | `dentalab.outbox.dispatched` counter rate | rate → 0 while depth > 0 (relay stalled) |
| Retry storm | repeated `attempt {n} failed; retry at` warnings for one `EventId` | same row failing ≥ 5× in 10 min (consumer down) |
| Claim contention | Debug `claimed by another relay` rate | sharp rise outside deployments (split-brain/overlap) |

`HealthChecks` already fails readiness when overdue outbox rows exceed
`MaxOverdueOutboxMessages` (default 100) — wire that into the load-balancer probe.
