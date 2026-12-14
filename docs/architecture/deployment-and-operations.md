# Deployment & Operations (derives from ADR-0013/0016/0018)

Environments: Development (local, Windows Auth, synthetic seeds) / Test (dedicated DB, prod-like settings,
clean seeds) / Production (hardened, vault/env secrets, no seeds) — exact hosts + CI/remote pending Q8.
Artifact: versioned publish + migration plan; deploy = backup → migrate → deploy → health-verify → (rollback
script ready for destructive changes). Data: SQL full+log backups (PITR) + file-store snapshots + outbox/audit
coverage; per-tenant restore via scoped export (engine restores whole DB). Drills: M23 timed restore to
isolated DB+root with checksums; M25 release gate. Observability: Serilog + OTel + health (liveness/readiness:
SQL, store, relay depth) + metrics (latency, errors, queues, DB failures, provider usage). Incidents: runbook
+ audit trail + dead-letter visibility; on-call/rotation defined with owner in M23. RPO/RTO, schedules, and
redundancy roadmap need owner approval after the first drill. Config: validated options per env (ADR-0014);
feature flags audited (C22); retention calendar owned (ADR-0018).
