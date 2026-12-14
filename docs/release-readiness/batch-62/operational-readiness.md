# Operational Readiness (Batch 58 + 59 Reconciliation — Design vs Capability)

## Batch 58 (Historical, Environment Verified on scratch — not re-executed)
- Backup: script exit 0, 585,728-byte artifact + SHA, HEADERONLY/FILELISTONLY/VERIFYONLY + re-hash pass. Restore: separate scratch DB, WITH RECOVERY+MOVE, CHECKDB clean, 38=38 migrations ONLINE, row-count match (9 tables) + sentinel/link/ownership + SHA-equal assets + service download — executed TWICE (initial + post-wipe). Failure-safety 5/5 (missing file/params, existing target incl. Dev name refusal, corrupt copy — all exit 1, no side effects). Dev/Test verified untouched. Classification: Historical Test Evidence + Environment Verified (scratch only).
- NOT proven: routine/scheduled recovery (no scheduler), RPO/RTO (unmeasured), full DR (single-asset scope), witnessed acceptance (record absent), standalone smoke (PARTIAL — boot/login/in-process reads green; authed 401 unexplained).
- Retained (do not delete/touch): 2 scratch DBs, 1 .bak, filestore trees, scoped TEMP logs. Cleanup requires explicit approval.

## Batch 59 (Design only unless noted)
- Staging host: PROPOSED, unprovisioned — blocks all staging execution (External Dependency).
- Deployment automation: Publish+Install+Verify pattern PROPOSED; runbook DRAFT (preconditions incl. green gates + human authorization; procedure unexecuted).
- Database-target verification: DESIGN ONLY — 8 verification requirements + fail-closed refuses + 8 defense layers (only pre-existing layers are real: no-Dev-defaults, harness isolation). Implementation (Confirm-DatabaseTarget + scratch tests) is Not Implemented.
- Migrations: historical chain only; no migration executed in Batch 62; Dev-ban + explicit `--migrate` patterns cited as existing, not re-proven here.
- SQL Server compat: Historical via EfMigrationTests + Batch 58 scratch runs; no fresh compat proof in-batch.
- Secrets: env-only + user-secrets (dev) / test constants (harness) / scratch env (drill) — all Historical; vault/rotation is an open decision.
- TLS/DNS/proxy: app serves plain HTTP; no HSTS/forwarded-headers (documented gap, not silently enforced); proxy decision open.
- Backup scheduling/ownership + retention + RPO/RTO: all OPEN (no scheduler, no policy, unmeasured).
- Monitoring/alerting: none (no exporter/dashboard/on-call) — BLOCKED.
- Restore verification: one-off drill only (above); no routine restore testing.
- Rollback: backup-first rule + guidance documented; rollback-with-data needs per-release human approval (not granted).
- Install/uninstall safety: Install.ps1 per-install RNG + ACL pattern PROPOSED; safety tests not executed.

Rule honored: a documented design is not claimed as an implemented capability anywhere above.
