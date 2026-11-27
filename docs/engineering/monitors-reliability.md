# Monitors Reliability Contract

Owner: workstream W2-monitors (INITIATIVE 4 + SRE). Workstream database:
`Morvariz_W2_4_Monitors`. Evidence: `MonitorReliabilityTests` (15 tests, all
passing 2026-11-24) plus the pre-existing `WorkerConcurrencyTests`,
`AnalyticsExecutionTests`, `SaasBillingTests`, `CaseTrackingTests`,
`AutomationBuilderTests` (60 passing, same run).

Shared kernel: `src/DentalLab.Infrastructure/Health/MonitorReliability.cs`
(`MonitorTickGate`, `MonitorBatch`, `MonitorHeartbeat`, `MonitorHealthCheck`,
`MonitorTenantGuard`).

## Findings (audit, 2026-11-24)

1. **Cross-host single-flight was uneven.** Report enqueue had a real claim
   (M133: re-read + concurrency token, loser skips) — proven by the new
   concurrent-duel test. Automation relies on the execution idempotency key:
   two hosts racing the same due row compute the same key, the loser finds the
   existing execution and runs nothing twice (fail-safe direction), but both
   hosts may advance `NextRunUtc`, skipping one occurrence instead of
   duplicating it. SaaS renewals are idempotent via `externalRef`/payment
   lookup; other transitions rely on state advancement. Case tracking is
   read-only evaluation with deduped notifications.
2. **A real race in new code was caught by the new tests:**
   `ConcurrentDictionary.GetOrAdd` may invoke the factory concurrently and hand
   different `SemaphoreSlim` instances to racers. `MonitorTickGate` therefore
   takes a lock around gate creation (comment in code, proven by
   `TickGate_Allows_Exactly_One_Concurrent_Entrant`).
3. **Missed-fire semantics differ per monitor** (verified against
   implementation, not assumed):
   - automation: gradual catch-up — each advance moves exactly one occurrence
     forward, so a long outage drains one fire per 15 s poll, never a burst;
   - report: skip — `NextRunAtUtc` jumps to the next occurrence from now,
     missed cycles are not backfilled;
   - case tracking: stateless — no backlog concept, next pass converges;
   - SaaS: collapse — overdue state transitions once, renewals anchor on the
     stored period end (no retroactive billing burst).
4. **Tenant posture (W1-tenant):** monitors are multi-tenant fan-out and must
   run scope-free; every store on the monitor path uses
   `IgnoreQueryFilters()` + explicit `OrgId` predicates (verified in the
   Automation/Analytics/Cases/SaaS stores), so a null ambient tenant is the
   correct state. Single-tenant job handlers are the opposite: they must open
   an explicit scope for the queued tenant. `ReportRunJobHandler` did not —
   fixed (mirrors `DocumentProcessingJobHandler`).
5. **Silent phases:** `SaasBillingMonitor` called plan-change apply and billing
   advance in one try block (a plan-change throw blocked billing) and
   `SaasBillingService.ProcessDueAsync` swallows per-subscription exceptions
   without logging. The monitor now isolates the two phases; the service-level
   swallow is Application-owned and flagged below.
6. **Health gap:** `/health/ready` covers sql/filestore/outbox-lag only.
   Monitor failures were invisible. Added `MonitorHealthCheck` + heartbeat
   ledger (see readiness decision).

## Fixes applied (all in owned files)

- In-process single-flight on all four monitors (`MonitorTickGate`; skipped
  ticks are logged and counted, never overlap).
- Per-item isolation where the monitor owns the loop: case-tracking items via
  `MonitorBatch.ForEachIsolatedAsync` (warn + continue, cancellation still
  immediate); SaaS phase isolation (plan-change failure no longer blocks
  billing advance).
- `ReportRunJobHandler` now opens `ITenantScope.BeginScope(tenantId)` before
  executing (was scope-free despite single-tenant data access).
- Ambient-tenant leak guard (`MonitorTenantGuard`) at every batch start:
  warns if a monitor ever inherits a tenant.
- Structured tick logs on every monitor: name, outcome counts, duration ms;
  success/failure/skip recorded to `MonitorHeartbeat`.
- Shutdown: all delays and service calls observe the stopping token; prompt
  stop proven by test. Initial stagger delays kept (15–20 s) to avoid boot
  stampedes.

## Per-monitor contract

| Monitor | Trigger | Single-flight | Retry | Catch-up | Metrics (logs + heartbeat) |
|---|---|---|---|---|---|
| `automation-scheduler` (15 s poll) | `RunDueSchedulesAsync` | in-process gate; cross-host via execution idempotency key (duplicate run impossible; double-advance may skip one occurrence — see residual R1) | batch throw → logged, next poll | gradual: one missed occurrence per poll | ran count, duration ms |
| `report-schedule` (5 min, `Analytics:*`) | `EnqueueDueAsync(100)` | in-process gate + M133 re-read/concurrency claim (proven: 2 racers → 1 job) | per-row skip, batch throw → next interval | skip: advance from now, no backfill | enqueued count, duration ms |
| `case-tracking` (5 min, `Tracking:*`, cap 200) | stateless `EvaluateDelayNotificationsAsync(org, case)` | in-process gate; cross-host safe by idempotent deduped notifications | per-item warn+continue, batch throw → next interval | none needed (converges) | (succeeded, failed, listed), duration ms |
| `saas-billing` (5 min, `Saas:Billing:*`) | `ApplyDueAsync(100)` then `ProcessDueAsync(200)` | in-process gate; cross-host via externalRef/payment idempotency + state advancement | phase-isolated; per-subscription skip inside service | collapse: one transition per missed period | (applied, advanced), degraded flag, duration ms |

All monitors: disabled via config flags (`Analytics:SchedulerEnabled`,
`Tracking:MonitorEnabled`, `Saas:Billing:MonitorEnabled`); intervals clamped
to 30–3600 s; tenant-explicit, never `BeginScope`; cancellation honoured
before every item and in every delay.

## Readiness decision (required)

`MonitorHealthCheck` reports **Degraded (never Unhealthy)** when a monitor is
stale (> `MonitorHeartbeat.StaleAfter`, default 15 min = 3× longest interval)
or has ≥ 3 consecutive failures, and **Healthy** with per-monitor data
otherwise. It is deliberately **not wired into the `/health/ready` gate**:
monitors are background workers, not request-path dependencies — failing
readiness would remove a healthy API from rotation. Wire it as its own
endpoint (owner: API/program workstream):

```csharp
services.AddHealthChecks().AddCheck<MonitorHealthCheck>("monitors", tags: ["monitors"]);
// + MapHealthChecks("/health/monitors") with the "monitors" predicate.
```

## Residuals / follow-ups (not in this workstream's files)

- **R1 (Application):** `AutomationRuntimeService.RunDueSchedulesAsync` has no
  per-schedule try/catch and no atomic claim — a DB throw mid-loop aborts the
  remaining schedules until the next poll, and concurrent hosts can
  double-advance (skip one fire). Recommended: conditional advance
  (`UPDATE … WHERE NextRunUtc = @seen`) or a `RowVersion` on
  `AutomationSchedule`, plus per-schedule isolation in the service loop.
- **R2 (Application):** `SaasBillingService.ProcessDueAsync` swallows
  per-subscription exceptions silently; add a log (or surfaced count) so poison
  subscriptions are visible before the monitor-level failure threshold trips.
- **R3 (Program/API):** wire `MonitorHealthCheck` + `/health/monitors`
  endpoint (snippet above); consider paging/alerting on Degraded.
- **R4 (follow-up test):** full redelivery test through `ReportRunJobHandler`
  with the new scope (existing `AnalyticsExecutionTests` covers the handler
  path functionally; explicit scope-assertion test blocked on nothing — small).
