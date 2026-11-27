# Multi-Tenant Observability

Classification: VERIFIED (reuse, no new subsystem)

Authorized operators can identify, using existing `OpsService` + audit + diagnostics counters (no new subsystem built): unhealthy orgs (health sections per org), high consumption (per-org storage accounting; request volume: not metered — gap noted), backlogs (queue depths/overdue/dead-letter per org), failed jobs/retries (recent-failures + counters), outbox problems (lag health check + depths), storage growth (per-org bytes vs global cap), DB contention (not instrumented beyond health — staging-gated), provider failures (n/a — none live), regressions (suite timings + counters, no APM exporter — operator decision).

Privacy preserved: per-org reads require `audit.read` in that org's session (no platform-wide customer-data view exists — by design; organization drill-down needs that org's authorization). Platform-wide statistics limited to counts/statuses, never case detail/patient content/asset bytes. Existing audit + correlation IDs carry incident trails.
