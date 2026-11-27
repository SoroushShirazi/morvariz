# QA Master Plan — Morvariz Ecosystem

> Execution order per directive §20: Inspect → Reproduce → Diagnose → Fix → Test → Verify → Regression → Continue. Current gate: FULL SUITE RUNNING (frozen product code until it lands).

## Pass status (honest)

| Pass | Scope | Status |
|---|---|---|
| 1. Inventory | routes/modules/endpoints/workflows/roles/screens | VERIFIED (docs/product/FEATURE_INVENTORY.md + ROUTE_AND_SCREEN_MATRIX.md) |
| 2. Static + automated | build, tsc, i18n, unit (571), integration (843) | VERIFIED 2026-11-15 |
| 3. Real-app testing | installed build smoke + authenticated browser walkthrough | VERIFIED (subset: entry, workspace, copilot-ollama, cases; 0 console errors) |
| 4. Desktop visual | all important screens @1280–1920 | IN_PROGRESS (e2e desktop-1280 running = automated part; manual spot-checks pending) |
| 5. Mobile visual | 320–430 widths + tablet | IN_PROGRESS (e2e includes mobile assertions; dedicated pass pending suite landing) |
| 6. RTL/LTR + 4 locales | key journeys × fa/en/ar/de | IN_PROGRESS (verify+i18n green; journey matrix pending) |
| 7. Backend/API | endpoint-by-endpoint contract + permission + tenant checks | IN_PROGRESS (static audit agent running; live probes on isolated stack next) |
| 8. Fix loop | P0→P3 per BUG_FIX_REGISTER.md | READY (starts at suite landing) |
| 9. Regression | affected specs + critical suites re-run | READY |
| 10. Final review | fresh-eyes pass for fix-introduced defects | READY |

## Rules (from directive, enforced)

- No weakening tests; no mocks for real behavior; no invented metrics/vendors.
- Every VERIFIED needs implementation + green tests + evidence link.
- New files only until the suite lands; product edits start after triage.
