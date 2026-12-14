# Background & Event Infrastructure Audit

Classification: VERIFIED (all guarantees hold; 366 green)

Outbox (same-UoW enqueue + immediate save, EventId UQ, ClrType registry, multi-handler, unknown→dead-letter), relay (claim/dispatch/backoff/dead-letter, concurrency detach/skip), consumers (`AuditLogHandler` insert-only + duplicate-detach), JobQueue/Runner (UQ dedupe, single-handler resolution, exp backoff, dead-letter, at-least-once + idempotent-handler contract), no schedulers, no notification dispatch (nothing to dispatch), no automation execution (no engine), retry/dead-letter admin via explicit operator actions, cancellation honored, shutdown via host tokens. No duplicate infrastructure; retention/governance protections preserved (append-only audit, no purge paths). No swallowed unexpected failures; no unbounded retries.
