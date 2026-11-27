# Feature 44 — Testing and Verification

Environment: Windows, .NET 10, SQL Server local instance, Node/Vite. All integration and
browser runs used the dedicated test databases; `DentalLabOs_Dev` and production were not
touched.

## 1. Automated tests executed

Commands were run from the repository root (tests) / `frontend` (browser, typecheck).

### Unit tests

```powershell
dotnet test tests/DentalLab.UnitTests/DentalLab.UnitTests.csproj --no-build -v q
```

| Result | Count |
|---|---|
| Passed | **558** |
| Failed | 0 |
| Skipped | 0 |

Includes the 8 new Feature 44 tests (`AnalyticsExportTests`): BOM + header, formula guard
vs preserved numbers, nested flattening + explicit empty section, RFC-4180 escaping,
filename determinism, daily/weekly occurrence (fixed UTC, DST-safe), filter parsing
(inverted range rejected, approved keys accepted).

### Architecture tests

```powershell
dotnet test tests/DentalLab.ArchitectureTests/DentalLab.ArchitectureTests.csproj --no-build -v q
```

| Result | Count |
|---|---|
| Passed | **10** |
| Failed | 0 |
| Skipped | 0 |

### Integration tests (SQL Server, isolated Test DB)

```powershell
$env:DentalLab_TestConnection="Server=localhost;Database=DentalLabOs_Test_Mp26;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True;"
dotnet test tests/DentalLab.IntegrationTests/DentalLab.IntegrationTests.csproj --no-build -v q
```

| Result | Count |
|---|---|
| Passed | **797** |
| Failed | 0 |
| Skipped | 0 |
| Duration | ~5 min 40 s |

New Feature 44 suite `AnalyticsExecutionTests` (8/8):

1. `Execution_Persists_Artifact_And_History_Is_Bounded` — execute, retrieve stored
   `resultJson`, seed 55 stale artifacts, verify the 50-row cap.
2. `Every_Supported_Report_Type_Executes_Through_Its_Real_Sections` — all 8 report types
   execute through the dispatch table and expose their expected section.
3. `Execution_Applies_Saved_Filters_And_Forces_Branch_Scope` — saved window/filter flows
   through; a branch-scoped context overrides a conflicting saved branch; inverted range
   fails `validation` and keeps a failed artifact.
4. `Export_Requires_Permission_And_Matches_Executed_Data` — BOM, header, report name row,
   filename; `reports.view` without `reports.export` → `forbidden`.
5. `Sharing_Controls_Visibility_And_Execution` — private stays forbidden for a colleague,
   non-owner cannot share, shared becomes listable/executable, cross-org blind.
6. `Schedule_Produces_Artifact_And_Notification_Idempotently` — schedule → forced due →
   enqueue → handler → `ScheduledRun` artifact + `report-ready` notification + next run
   advanced; redelivery does not duplicate.
7. `Schedule_Requires_Permission_And_Deletion_Cleans_Up` — permission + frequency
   validation; delete removes schedules and runs and history becomes `not-found`.
8. `Scheduled_Run_Stops_When_Member_Is_No_Longer_Active` — revoked actor → `conflict`,
   no run.

### Frontend gates

```powershell
cd frontend
npm run typecheck     # tsc --noEmit — 0 errors
npm run check:i18n    # 4351 base keys × 4 locales — 0 problems
npm run build         # tsc + vite build — success
```

### Browser E2E (real stack, real DB)

```powershell
powershell -ExecutionPolicy Bypass -File scripts/start-e2e-stack.ps1 -Db E2E -ApiPort 5299 -WebPort 5290
$env:E2E_API_URL='http://127.0.0.1:5299/api/v1'
$env:E2E_WEB_URL='http://127.0.0.1:5290'
$env:E2E_DB_NAME='DentalLabOs_Test_E2E'
cd frontend
npx playwright test e2e/mp44-evidence.spec.ts --project=desktop-1280 --reporter=line
```

| Result | Count |
|---|---|
| Passed | **1** |
| Failed | 0 |

The spec is not a mock: it seeds a real organization, clinic, catalog item and case via
the API, saves a production report, executes it through the UI, exports CSV through the
server (Playwright download event, filename asserted), shares it, schedules it, verifies
the next-run row and history, then captures Persian RTL and 390/768/1280/1440 viewports.

Performance measurement spec (below) runs against the same stack:

```powershell
npx playwright test e2e/mp44-performance.spec.ts --project=desktop-1280 --reporter=line
```

Result: **1 passed (1.7 s)**; measurements in §3.

### Migration verification

```powershell
$env:DENTALLAB_DESIGN_CONNECTION="Server=localhost;Database=DentalLabOs_Test_Mp26;Trusted_Connection=True;TrustServerCertificate=True;Encrypt=False"
dotnet ef migrations has-pending-model-changes --project src/DentalLab.Infrastructure --startup-project src/DentalLab.Api --no-build
```

Result: **"No changes have been made to the model since the last migration."**
M121 applied to `DentalLabOs_Test_Mp26` and `DentalLabOs_Test_E2E`.

## 2. Regression coverage

The full integration suite includes the Feature 36–43 suites (clinic portal, tracking,
prescription, collaboration, branding, customer success, commercial intelligence,
multi-branch) plus shared auth/tenant/notification/audit/jobs tests. 797/797 passed.

## 3. Performance measurements

Measured by `frontend/e2e/mp44-performance.spec.ts` against the local E2E API
(`DentalLabOs_Test_E2E`), one warm-up + three measured executions, production report over
a 365-day window.

Dataset: 1 organization, 1 clinic, 1 catalog item, 1 case, 1 saved report, a handful of
run artifacts. This is **not** a production-scale benchmark.

| Operation | Observed |
|---|---|
| Execute report (production, 365d) | warm-up 35 ms; measured 25 / 19 / 20 ms |
| GET run history (5 artifacts) | 17 ms / 1100 bytes |
| GET server CSV export | 25 ms / 1073 bytes |
| GET saved report list | 19 ms / 336 bytes |

All responses were HTTP 200. The warm-up includes first-query EF/JIT cost. These numbers
describe a small local dataset; they do not predict production behaviour and no SLA is
claimed.

## 4. Test isolation notes

- Integration runs set `DentalLab_TestConnection` explicitly; the default shared
  `DentalLabOs_Test` is never used.
- E2E runs assert `E2E_DB_NAME` matches `/test/i` before touching data.
- Hosted workers (`JobRunner`, `ReportScheduleMonitor`) are not started by the
  service-provider-based integration harness; the schedule test drives the queue and the
  handler explicitly, which makes the result deterministic and still exercises the real
  persistence and job code.
- A stale `DentalLab.Api` process was terminated before the final build (file lock), then
  the stack was restarted for browser evidence.
