# Multi-Instance Readiness (Code Review — No Live 2-Instance Test)

Classification: VERIFIED (design) | DECISION REQUIRED (live validation on staging)

- Shared JobQueue: `UQ(TenantId,IdempotencyKey)` + RowVersion optimistic claim (`State=Running` loser drops) → safe across instances (loser detaches, no double execution beyond at-least-once contract).
- OutboxRelay concurrency: `DbUpdateConcurrencyException → detach+skip`; unknown type/handler → dead-letter; EventId UQ dedupe → exactly-once effect per event.
- Duplicate events/notifications: handler idempotency contract documented; only `AuditRecorded` in production.
- Distributed claims/sessions/caches/config: refresh rotation race fails closed (family revoke on reuse); JWT stateless; no caches to cohere; config from environment per instance (must be kept identical by deployment — operator checklist item).
- Shutdown/recovery: `BackgroundService` cancellation honored; in-flight items resume or dead-letter; no distributed locks exist (none needed — no concrete consistency requirement beyond row-level claims).
- Live 2-instance validation (parallel runners against one Test DB) NOT executed — needs staging topology; recorded as the prerequisite before any multi-instance rollout.
