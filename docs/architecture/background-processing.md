# Background Processing (derives from ADR-0010/0011 + INV-012/020)

Substrate: built-in `BackgroundService` workers + DB job rows
(`Queued→Running→Done/Failed/DeadLetter`, lease/heartbeat, priority) behind `IJobQueue`; no Hangfire/Quartz
until evidence demands (new ADR). Every job payload: tenantId + actor + idempotency key; scope re-validated
per step. Flows: outbox relay (ADR-0010), notification fan-out + retries/dead-letter (INV-020 honest states),
SLA/escalation scans, reminders, async exports, retention purges, automation executions (gates per INV-024),
scheduled reports. Retry: bounded exponential backoff + timeout/cancel; poison → dead-letter + alert (visible).
Multi-instance later: leases already in schema. Operability: queue-depth metrics + status endpoints (ADR-0013).
Validation: crash-recovery-once, retry-then-DL, wrong-tenant-never-runs (M08/M17+).
