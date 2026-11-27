# Event Architecture and Outbox (Verified From Source)

## What exists
- `IIntegrationEvent` + `IIntegrationEventHandler<T>` + `IntegrationEventGuard`
  (`src/DentalLab.Application/Events/IntegrationEvents.cs`): envelope (EventId, EventName,
  Version, TenantId, CorrelationId); tenantless allowed ONLY for `AuditRecorded`.
- `OutboxWriter` (`Infrastructure/Outbox`): serializes + validates, returns the existing row
  on duplicate EventId (INV-012), own `SaveChangesAsync`.
- `OutboxRelay` (`Infrastructure/Processing`): BackgroundService, at-least-once dispatch to
  in-process handlers via `IntegrationEventRegistry`, exp-backoff retry (`DispatchAttempts`,
  `NextAttemptUtc`, `LastError`), dead-letter (`IsDeadLetter`), RowVersion concurrency
  (loser detaches — multi-instance safe).
- `JobRunner`/`IJobQueue`: separate job system (not used here).
- Health: `OutboxLagHealthCheck` + `OpsStore` pending/overdue/dead counts.

## Answers (batch §3 questions)
1. Outbox writes are transactional per call; business services share one DbContext + `IUnitOfWork.SaveChangesAsync`, so a same-UoW notification insert is atomic with the business change.
2. A dispatcher exists (`OutboxRelay`) — reused conceptually, not extended.
3/4. Events may process more than once; retries and failures are recorded; poison is dead-lettered, never dropped silently.
5. Multi-instance safety proven for the relay (RowVersion); notifications add no worker, so no new multi-instance surface.
6. Notification persistence happens inside the triggering transaction (no separate commit).
7. Recipients resolve via `IMembershipStore.GetAsync` (UserId, OrgId, Active status re-checked per policy).
8. Global `OrgId` filters + explicit per-query `(OrgId, RecipientUserId)` pins; recipient always from `ctx.UserId`.
9. Reliable source events: case/task/ticket assignment, QC fail, rework creation, review request/resolution — each with stable ids and a legitimate human recipient (see `workflow-event-integrations.md`).

## Decision: no second event bus, no new worker
Only audit records + jobs flow through the outbox today — no business-event stream exists to
subscribe to. Building one (new event types + relay handlers + async fan-out) for 10
notification policies would add an entire delivery subsystem for zero product gain. Direct
same-UoW creation is smaller, atomic, and idempotent; the relay stays untouched.
Rationale and duplicate-safety in `idempotency-and-delivery.md`.
