# Operations and Support Readiness

Classification: VERIFIED (primitives) | DECISION REQUIRED (ownership/monitoring)

- Health: `/health/live` (self) + `/health/ready` (SQL/can-connect, filestore probe, outbox-lag with `OverdueMinutes=30/MaxOverdue=100` bounds) — VERIFIED wiring; `Install.ps1` polls ready for 120s.
- Logs: Serilog console + 14-day files, `{CorrelationId}` everywhere, problem+json carries `correlationId` — VERIFIED. No log-based alerting exists (operator-owned).
- Monitoring gaps (DECISION REQUIRED): no OTLP/Prometheus/AppInsights exporter (console dev-only), no error-monitoring service, no on-call/support agreement assumed. Custom diagnostics counters exist (`outbox.dispatched/deadlettered`, `jobs.executed/failed/deadlettered`) for any scraper.
- Runbooks (procedures exist in-batch docs; owners unassigned): queue/outbox depth review (`Ops` screen, `audit.read`), dead-letter recovery (explicit operator retry in workspace), asset-failure triage (re-upload/version; sniff errors are 422 with reason), provider outage (fail-closed 503 + `dependency-unavailable`; no providers live), DB errors (409/503 mapping; `CHECKDB` in restore script), incident playbooks (§17 Batch 49), credential rotation (env re-issue + refresh revoke), backup verification (`Restore-Verify.ps1` — P1 prerequisite drill), suspension (`EnsureWritableAsync` semantics), revocation (`TokenVersion` flows).
- Launch requires named owners for: monitoring, backups/restores, credential rotation, incident command, support queue. Do not assume any of these exist today.
