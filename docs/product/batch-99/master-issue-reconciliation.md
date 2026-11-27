# Master Issue Reconciliation (Batch99 — IDs preserved)

| ID | Sev | Report | Status | Evidence | Pilot effect | Action / verification |
|---|---|---|---|---|---|---|
| B95 scratch-pair | — | B95 | Confirmed, left in place | DBs online | None | None |
| B97-FLAKE-01 (Parallel_Accept_Race) | P2-watch | Re-verified green (single-test rerun this batch + 559 suite green, no recurrence) | Targeted pass + full suite | None (test-infra watch) | Keep watch; capture message if it ever recurs |
| String-typed status sites | Obs | Confirmed guarded (typed enums/allowlist/private callers) | Batch97 audit + source | None | None |
| ProductionService 28 methods | Watch | Unchanged, cohesive | Source | None | Split only on need |
| i18n literals (Studio/Finance/Governance) | P3 | Unchanged | check-i18n | None this batch | Opportunistic |
| SaaS grandfathering | P2 | Unchanged, labeled | Tests | Pilot commercial gating | Backfill decision (human) |
| Staging/prod/CI/vault/monitoring/TLS/scan/billing/support | External | Still absent (verified) | Env checks | Block C/D phases | Owner decisions |
| HR-01..08 | Human | All open | Register | Block B/D | Named humans |

No P0/P1 in any register. No issue renamed or deleted.
