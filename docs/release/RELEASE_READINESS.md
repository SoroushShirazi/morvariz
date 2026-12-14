# Morvariz — Release Readiness Checklist

Date: 2026-10-24. Status: **NOT release-ready** (see failures below).

| Check | Status | Evidence |
|---|---|---|
| Reproducible backend build (0 warnings) | ✅ | `dotnet build DentalLab.slnx` |
| Backend suite green | ✅ | 258/258 (224 integration + 30 unit + 4 architecture; incl. new PLY sniff test, re-verified 2026-10-24) |
| Frontend typecheck + production build | ✅ | tsc + vite build (re-verified 2026-10-24) |
| E2E both viewports, zero pageerrors | ✅ | 280 passed + 8 skipped in 16.3m; 8 teardown-trace flakes, each re-run solo green (effective 288/288), zero pageerrors |
| i18n parity + prose audit | ✅ | 1011×4 PASS (re-verified 2026-10-24; was 1007, +4 keys jawBoth/jawUpper/jawLower/sampleCredit) |
| Roadmap integrity | ✅ | VALID |
| Migrations Test+Dev at M17 | 🟡 | Code latest M34; Test DB applied latest M34 (29 history rows, read-only check 2026-10-24); Dev DB status unknown, untouched |
| Versioned API (`/api/v1`) + problem+json | ✅ | OpenAPI (dev), contract tests |
| Health gates (live/ready) | ✅ | `/health/live`, `/health/ready` |
| Windows installer artifact | 🟡 | Scripts + API support implemented; publish/migrate/hosting verified, service round-trip needs admin (see DEPLOYMENT_AND_INSTALLATION.md) |
| PWA installable + offline honesty | ✅ | Manifest + versioned SW + icons; pwa.spec 8/8 vs preview; real-device install NOT performed (desktop emulation only) |
| Secure first-run bootstrap (no default creds) | 🟡 | Documented flow; installer must enforce |
| Backup/restore procedure + drill | 🟡 | Procedure + drill RECORDED 2026-10-22 (docs/operations/backup-restore.md, TEST_EVIDENCE 509); drill NOT re-run this session, RPO/RTO still unrecorded |
| CI/CD pipeline | ❌ | No files |
| Load/performance evidence | ❌ | Not measured |
| Monitoring/alerting | ❌ | Console exporter (dev) only |
| Secrets management for deploy | 🟡 | Env-based; needs installer wiring |
| Upgrade/rollback procedure | 🟡 | This mission (Track D/E) |
| Known-limitations statement | ✅ | `KNOWN_GAPS_AND_DECISIONS.md` |

Release requires every row ✅/documented-🟡 and zero ❌.
