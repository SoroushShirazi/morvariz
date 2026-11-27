# ADR-0011 — Background Jobs: Retry, Idempotency & Recovery

- **Status:** Accepted (built-in `BackgroundService` + DB rows; Hangfire/Quartz excluded unless a new ADR with evidence) · **Date:** 2026-10-19 · **Approved:** owner A7 (M03 gate).
- **Context/Problem:** Outbox relay, notifications fan-out, SLA escalations, reminders, exports, retention, and
  automation executions need durable execution with tenant context, bounded retries, and safe recovery — on one
  host, no external queue.

## Options
1. Built-in `BackgroundService` workers + DB-backed job rows (state machine: Queued→Running→Done/Failed/DeadLetter)
   behind an `IJobQueue` port (proposal). 2. Hangfire/Quartz now. 3. Fire-and-forget `Task.Run`.

## Pros/Cons
- Opt1: + zero new deps, + explicit tenant/actor payload, + testable, + matches "no fashion tech";
  − we write the (small) scheduler/lease logic once.
- Opt2: + dashboards/retries built-in; − new package + storage schema + dashboard auth surface before need is proven.
- Opt3: − lost on recycle, no retry/visibility; rejected.

## Decision (proposal)
Opt1. Rules per job: explicit tenantId + system-actor + idempotency key in payload; lease/heartbeat for
multi-instance safety later; bounded exponential backoff + timeout/cancel; dead-letter + alert; jobs re-validate
membership/scope before each step (never bypass authZ); evaluation gate: adopt Hangfire/Quartz ONLY if M18/M22
needs exceed this (dashboard, cron scale) — decided by evidence, new ADR.

## Rationale
Smallest sufficient mechanism; keeps failure behavior (INV-012/020) uniform across relay, notifications,
automation, and exports.

## Consequences
+ Full visibility in our own tables/API. − We own ~200 lines of scheduler; − no fancy dashboard day one
(status endpoints + logs cover it).

## Impact on contexts & M01
Serves C7(relay/SLA), C15, C16, C18, C20, C22; M01 job-related failure modes become job-state tests.

## Risks & mitigations
Duplicate execution after crash → idempotency keys + lease. Starvation → per-queue priorities + depth metrics.

## Validation
M08/M17: crash-recovery (job resumes once), retry-then-dead-letter, wrong-tenant-job-never-runs tests.

## Needs owner approval
Built-in-first approach; any Hangfire/Quartz adoption (new ADR + justification).
