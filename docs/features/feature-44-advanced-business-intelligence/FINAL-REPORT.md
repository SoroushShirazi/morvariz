# Feature 44 — Final Report

## A. Feature identity

- Group 6 — Commercial / Enterprise
- Feature 44 — **Advanced Business Intelligence**
- Identity preserved: no rename, no move, no merge.

## B. Roadmap verification

- Authoritative source: `docs/audits/DENTALLAB-OS-50-PREMIUM-ENTERPRISE-IMPLEMENTATION-AUDIT.md`
  §Feature 44 (line 1573), corroborated by `docs/audits/DENTALLAB-OS-50-FEATURE-BACKLOG.md`
  §P1-08 ("report execution/schedule/server export"; acceptance "scheduled report artifact").
- The repository has **no numbered component list** for Feature 44. The canonical scope is
  the audit's §H remaining work, stated verbatim:
  1. execute/schedule reports
  2. server export
  3. sharing
  4. long-range store/warehouse
  5. metric consistency audit
  6. scheduled alerting
- Source discrepancies: none between the audit and the backlog; the backlog bundles
  Feature 45 (billing/quotas) into the same work item and it was **not** absorbed.
- Out of scope by boundary: Feature 45 billing/trials/quotas/platform admin (Feature 45),
  threshold alerting (Feature 49), commercial pricing (Feature 42), branch administration
  (Feature 43). "No BI/warehouse connector" and "no arbitrary query builder" are current-state
  descriptions in the audit, not §H remaining work; they were not invented as requirements.

## C. Component acceptance matrix

| # | Canonical requirement | Backend | Data | Frontend | UX | Security | Tests | Evidence | Status |
|---|---|---|---|---|---|---|---|---|---|
| 1 | Execute saved definitions | `ReportExecutionService` dispatches to the existing 8 analytics services; filters parsed/validated; branch forced | `ReportRun` artifact stored | Run button, result preview, note, generated-at | Section previews, explicit unavailable sections | owner/shared/manager read; live permissions | Unit + 8 integration (all 8 types) | screenshot `reports-executed-en.png` | **Complete** |
| 2 | Schedule reports → artifact | `ReportSchedule` + monitor + `report.run` job + handler; notification | `ReportSchedules`, `ReportRuns`, 50-row cap | Frequency select, schedule row, next run, enable/disable/remove, history | Fixed UTC hint, localized timestamps, disabled state | `reports.schedule`; owner/manager; live membership at run | Integration schedule + idempotency + revoked actor | screenshot `reports-scheduled-en.png` | **Complete** |
| 3 | Server-side export | `GET …/export?format=csv`, same execution path, audit | artifact kept | "Server CSV export" action | download + notice | `reports.export`, scope match, formula guard, BOM | Unit export rules + integration permission/bytes | E2E download event asserted | **Complete** |
| 4 | Sharing / publication | `IsShared`, visibility rule, share endpoint, audit | `SavedReports.IsShared` | Share/Unshare, Shared pill | list includes shared reports | non-owner cannot share; private stays private; cross-org blind | Integration visibility matrix | screenshot FA + EN shared pill | **Complete** |
| 5 | Long-range store / warehouse | Bounded artifact store + retrieval endpoint | `ReportRuns` (latest 50/report) | History + View result | retention note | scope enforced | Integration cap + retrieval | — | **Partially Complete** |
| 6 | Metric consistency audit | `/analytics/metrics` → `reports.view`; catalog version = `MetricVersions.Current`; KPI labels split | version no longer duplicated | "Active cases (now)" vs "Cases in the last 30 days" in Customers/Branches | metric dictionary | catalog needs permission | Integration + i18n + E2E labels | `analytics-customers-labels-en.png` | **Complete** |
| 7 | Scheduled alerting | — | — | — | — | — | — | — | **Not Started** (Feature 49 boundary; no invented threshold model) |

## D. Metric dictionary

All 17 metrics are documented in [METRIC-DICTIONARY.md](METRIC-DICTIONARY.md) with formula,
source, time basis, aggregation, inclusion/exclusion, null/zero behaviour, permissions,
version and limitations. No formula was duplicated: execution calls the same services the
dashboards call.

Key semantics enforced:

- **Zero vs no data:** percentage metrics with denominator 0 are n/a; missing timestamps are
  excluded and counted; a failed/unavailable section is `{"unavailable":"code"}`, never `0`.
- **Time:** UTC calendar days, `to − from + 1`, clamped 1…366; cycle time is calendar elapsed,
  never business days.
- **Currency:** per-currency buckets, never converted; outstanding is receivables, not revenue.
- **Version:** saved reports pin version 2; executed notes state pinned vs current.

## E. Architecture

- Execution engine → existing analytics services (no duplicate formulas).
- Run/schedule lifecycle service (`ReportRunService`) with artifact store, bounded history,
  scheduling and idempotent background execution.
- Server CSV exporter (pure, testable).
- `ReportScheduleMonitor` (BackgroundService) + `ReportRunJobHandler` on the existing durable
  job queue; no new scheduler platform.
- Reports surface extended inside the existing Analytics workspace; no new route.
- No cache, no warehouse, no read model invented.
- Integration boundaries with Features 42/43/45/46–50 preserved.

## F. Database

- Migration `20261111154502_M121_AdvancedBusinessIntelligence` (additive).
- `analytics.ReportRuns`, `analytics.ReportSchedules`, `SavedReports.IsShared`,
  three indexes.
- Applied only to `DentalLabOs_Test_Mp26` and `DentalLabOs_Test_E2E`.
- No backfill; no production data; no historical migration edited.
- Details: [DATABASE-AND-MIGRATIONS.md](DATABASE-AND-MIGRATIONS.md).

## G. Security

- Permission matrix and isolation rules: [SECURITY-AND-ISOLATION.md](SECURITY-AND-ISOLATION.md).
- Tenant filters on new tables; explicit `OrgId` checks in every service path; blind
  `not-found` across organizations.
- Branch scope is server-forced for scoped members, including scheduled runs.
- Export: permission before execution, same filters/scope, formula guard, audit.
- Negative tests 10/10 scenarios listed in the security document pass (integration).
- Remaining risk: `users.manage` read override (intentional, audited); client-side actions
  are not hidden (server 403 is authoritative), consistent with the product.

## H. UX / UI

- Route `/org/{orgId}/analytics?tab=reports`; card-based execution workspace with result,
  schedule, history and actions.
- All list/fetch surfaces have loading, empty and error branches; run failures are shown and
  retained as failed artifacts; no fake zeroes.
- Persian RTL, English LTR, Arabic and German strings; Jalali presentation of the next run.
- Verified at 390 / 768 / 1280 / 1440.
- Screenshot inventory: [UI-UX-VERIFICATION.md](UI-UX-VERIFICATION.md).

## I. Performance

Measured by `frontend/e2e/mp44-performance.spec.ts` on the local E2E stack: execute
19–25 ms after a 35 ms warm-up; run history 17 ms/1.1 KB; CSV export 25 ms/1.1 KB; report
list 19 ms/336 B. Dataset was small (1 org/clinic/case/report); no production-scale claim
is made and no official target exists. Details in
[TESTING-AND-VERIFICATION.md](TESTING-AND-VERIFICATION.md) §3.

## J. Testing

| Suite | Command | Result |
|---|---|---|
| Unit | `dotnet test tests/DentalLab.UnitTests --no-build` | **558 passed / 0 failed / 0 skipped** |
| Architecture | `dotnet test tests/DentalLab.ArchitectureTests --no-build` | **10 passed / 0 failed / 0 skipped** |
| Integration (SQL Server) | `dotnet test tests/DentalLab.IntegrationTests --no-build` | **797 passed / 0 failed / 0 skipped** |
| Frontend typecheck | `npm run typecheck` | 0 errors |
| i18n coverage | `npm run check:i18n` | 0 problems |
| Frontend build | `npm run build` | success |
| Browser E2E | `npx playwright test e2e/mp44-evidence.spec.ts --project=desktop-1280` | **1 passed / 0 failed** |
| Migration model | `dotnet ef migrations has-pending-model-changes` | no pending changes |

Exact commands, environment and new-test inventory: [TESTING-AND-VERIFICATION.md](TESTING-AND-VERIFICATION.md).

## K. Evidence

- 8 genuine screenshots in `docs/features/feature-44-advanced-business-intelligence/evidence/`.
- Traceability: [TRACEABILITY.md](TRACEABILITY.md).
- Discovery and source comparison: [DISCOVERY.md](DISCOVERY.md).
- Metric dictionary, architecture, contracts, database, security, UX, limitations.
- No mock data, no generated screenshots, no fabricated measurements.

## L. Changed files (Feature 44)

**Backend**

- `src/DentalLab.Domain/Analytics/Analytics.cs` — `IsShared`, `ReportRun`, `ReportSchedule`,
  status/frequency vocabularies.
- `src/DentalLab.Application/Analytics/Ports/AnalyticsStores.cs` — run/schedule ports +
  visible-report query.
- `src/DentalLab.Application/Analytics/ReportExecutionService.cs` — **new** execution engine.
- `src/DentalLab.Application/Analytics/ReportRunService.cs` — **new** artifact/schedule/export lifecycle.
- `src/DentalLab.Application/Analytics/ReportCsvExporter.cs` — **new** pure CSV exporter.
- `src/DentalLab.Application/Analytics/ReportQualityService.cs` — visibility, sharing,
  deletion cleanup, DTO fields.
- `src/DentalLab.Application/Analytics/MetricCatalog.cs` — single version source.
- `src/DentalLab.Application/Notifications/NotificationService.cs` — `report-ready` event,
  `analytics` category.
- `src/DentalLab.Infrastructure/Analytics/Stores/AnalyticsStores.cs` — EF stores.
- `src/DentalLab.Infrastructure/Analytics/ReportRunJobHandler.cs` — **new** job handler.
- `src/DentalLab.Infrastructure/Analytics/ReportScheduleMonitor.cs` — **new** worker.
- `src/DentalLab.Infrastructure/Persistence/Configurations/AnalyticsConfigurations.cs` — table configs.
- `src/DentalLab.Infrastructure/Persistence/OperationsDbContext.cs` — DbSets + tenant filters.
- `src/DentalLab.Infrastructure/DependencyInjection.cs` — registrations.
- `src/DentalLab.Infrastructure/Persistence/Migrations/*M121_AdvancedBusinessIntelligence*` — **new**.
- `src/DentalLab.Api/Endpoints/AnalyticsEndpoints.cs` — execute/runs/artifact/export/share/schedules;
  metrics permission.

**Frontend**

- `frontend/src/pages/Analytics.tsx` — execution workspace, schedule/history UI, KPI labels.
- `frontend/src/i18n/analyticsBiStrings.ts` — **new** 4-locale copy.
- `frontend/src/i18n/strings.ts` — merge the new copy.
- `frontend/src/notifications.ts`, `frontend/src/pages/Notifications.tsx` — `report-ready` copy/category.
- `frontend/src/utils/csv.ts` — `saveBlob`.
- `frontend/e2e/mp44-evidence.spec.ts` — **new** browser evidence.
- `frontend/e2e/mp44-performance.spec.ts` — **new** measurements.

**Tests**

- `tests/DentalLab.UnitTests/AnalyticsExportTests.cs` — **new** (8).
- `tests/DentalLab.IntegrationTests/AnalyticsExecutionTests.cs` — **new** (7).

**Docs**

- `docs/features/feature-44-advanced-business-intelligence/*` — 12 documents + 8 screenshots.

No files were removed.

## M. Outstanding work / limitations

1. **Long-range analytical store / warehouse** — partially complete: bounded 50-run artifacts,
   no warehouse or fabricated historical state. Needs an event/CDC model first.
2. **Scheduled alerting** — not started; owned by Feature 49, no threshold model exists.
3. In-app notification only (no e-mail/PDF report delivery).
4. CSV export only (no XLSX/PDF).
5. Schedule cadence limited to Daily/Weekly at fixed 06:00 UTC; no per-org timezone/monthly.
6. Background execution depends on the API host running the worker.
7. History UI previews 6 rows/columns; full snapshot via artifact endpoint/CSV.
8. Denied-action screens not captured in the browser (owner-only E2E account); integration
   tests prove the denials.
9. No arbitrary query builder / BI connector — not in §H and not invented.
10. Performance measured on a small local dataset only.

## N. Git and environment

- Branch: `master`; HEAD `f856007` (unchanged).
- Working tree: uncommitted (Features 36–43 plus this Feature 44 work); **nothing committed**
  for Feature 44.
- Databases: `DentalLabOs_Test_Mp26` and `DentalLabOs_Test_E2E` migrated to M121 and used for
  tests. `DentalLabOs_Dev` and production were **not** modified.
- No secrets added; no destructive database operations were performed beyond the isolated
  test databases (migration apply/reset used by the test harness).
