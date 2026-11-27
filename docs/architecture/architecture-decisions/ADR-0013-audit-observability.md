# ADR-0013 — Audit Log, Logging, Tracing, Metrics & Health

- **Status:** Accepted (scoped: Serilog + OpenTelemetry + health checks in scaffold, console/file dev sinks) · **Date:** 2026-10-19 · **Approved:** owner A4-logging (M03 gate). Still open: production sinks, per-path fail-safe strictness, retention windows.
- **Context/Problem:** INV-004 (audit everything sensitive) + ops visibility (health/latency/errors/queues/DB)
  need distinct pipelines: tamper-evident audit in SQL vs diagnostic logs/traces/metrics vs liveness probes.

## Options
1. Audit = SQL append-only table (same DB, tenant+time partitioned, no update API) + Serilog structured logs +
   OpenTelemetry traces/metrics + ASP.NET health checks (proposal). 2. Audit in log files. 3. Vendor APM now.

## Pros/Cons
- Opt1: + audit queryable + transactional with business writes, + OTel vendor-neutral, + Serilog sinks swappable;
  − sink choices (file/dev vs collector/prod) still needed.
- Opt2: − unqueryable, rotatable away, weak tenant partition; rejected for audit (fine as a log sink).
- Opt3: − cost/lock-in before need; rejected.

## Decision (proposal)
Opt1. Audit row = actor/scope/action/resource/time/correlation/outcome (+redacted before/after only when
needed); write failure = fail-safe path (block the write AND alert — never silent loss; exact behavior per
sensitive path, reviewed M23). Logs: Serilog, correlation ID everywhere, NO case/file/message/secret bodies
by default. Metrics: latency/error-rate/queue-depth/DB-failures/provider-usage. Health: liveness/readiness
(SQL + store + relay depth probes).

## Rationale
Separates evidence (audit) from diagnostics (logs) from signals (metrics/traces) with the cheapest
swappable stack on current infra.

## Consequences
+ M23/M25 evidence ready. − Audit table growth → retention partitioning (ADR-0018); − log volume needs caps.

## Impact on contexts & M01
All contexts emit audit per INV-004 list; C21 owns the sink; C22 surfaces health.

## Risks & mitigations
PII/secret in logs → redaction rules + contract tests. Audit loss on DB outage → fail-safe (defined per path) + alert.

## Validation
M03: health endpoints + correlation propagation tests; M23: tamper-attempt + redaction + failover tests.

## Needs owner approval
Serilog + OpenTelemetry adoption; log sinks per environment; audit fail-safe strictness per path; retention windows (ADR-0018).
