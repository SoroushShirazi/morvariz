# Transaction, Concurrency & Idempotency Audit

Classification: VERIFIED (all guarantees hold; full suite green)

- SaveChanges boundaries: stores track-only; flush exclusively via `IUnitOfWork.SaveChangesAsync` per mutating method; serializable tx only for receipt-match (with commit + concurrency mapping). `OutboxWriter/DbJobQueue.EnqueueAsync` save immediately (same-DbContext atomicity with the calling UoW scope; audit-loss disproved by relay-drain tests).
- RowVersion: AR tables carry it; concurrent writes conflict via `ConcurrencyConflictException` → 409 (proven: `Concurrent_writes_conflict_via_rowversion`, task-start conflict, chart parallel-race, payment/reservation race tests).
- UQs as concurrency arbiters: active membership, tooth/item, live shipment, receipt movement, idempotency keys, case numbers (409 paths tested).
- Idempotency: `(TenantId,IdempotencyKey)` jobs (replay returns id), payment keys + race re-read, inventory OpKey + filtered UQ, receipt `FindByMovement` guard, rework per-inspection, portal submit idempotent retry. No duplicate business effects (suite-proven).
- Outbox: at-least-once delivery, exactly-once effect (EventId dedupe); relay/Runner poison → dead-letter, never silent; retries bounded (`MaxAttempts/MaxDelay`); no unbounded loops; no swallowed unexpected failures (mapped, never hidden).
- Automation/notifications/subscriptions: no engines — corresponding guarantees vacuous (correctly absent, not unimplemented).
