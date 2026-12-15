# 13 — Final Integration & E2E Evidence

All results below were produced on the final Phase 2 build in this session.
Earlier runs are named only where they explain a fix and are explicitly marked
superseded; they are not added to any final count.

## Build identity

| Component | Identity |
|---|---|
| Branch / HEAD | `main` @ `ca9edab08a16b9f010e7e4b549a88acfe9a38646` |
| Product version | `1.1.5+ca9edab08a16b9f010e7e4b549a88acfe9a38646` (`GET /api/v1/info`) |
| Backend build | `dotnet build DentalLab.slnx -v q --nologo` from repo root → 0 errors, 68 warnings, 26.45 s (API stopped during build to release `bin/`) |
| Test assembly rebuild | `dotnet build tests/DentalLab.IntegrationTests/DentalLab.IntegrationTests.csproj -v q --nologo` → 0 errors, 60 warnings, 15.68 s (after the H3 endpoint test fixture fix) |
| Frontend verify | `cd frontend; npm run verify` → exit 0 |
| Encoding | `encoding: 3791 text files are valid UTF-8 (0 oversized file(s) skipped), 0 problems.` (re-run after writing reports 13–15: 3794 files, 0 problems, exit 0) |
| i18n | `i18n: 4980 base keys + assistant/automation keys x 4 locales checked, 0 problem(s).` + satellites 0 |
| Permissions | `permissions: 141 scopes labelled in all locales (fa 141/141, en 141/141, ar 141/141, de 141/141).` |
| Frontend unit | 28 test files passed, 420 tests passed (vitest) |
| Frontend build | `vite build` 13.91 s, exit 0 |
| Final dist entry | `index-Bm7fPIi5.js` 1,817.41 kB (gzip 547.16 kB); `vendor-react-DSWFm6zg.js` 262.33 kB (gzip 83.50 kB); `ModelViewport-DO2Jzm0U.js` 692.93 kB (gzip 176.68 kB); `3MFLoader-Bzo-H6aD.js` 83.40 kB (gzip 26.39 kB) |
| `dist/index.html` refs | `assets/index-Bm7fPIi5.js`, `assets/vendor-react-DSWFm6zg.js`, `assets/index-BFLOq4F_.css` |

The frontend build ran after the last product-file edit. The two subsequent E2E
test-only edits (`frontend/e2e/nav-scope.spec.ts`, `frontend/e2e/app-shell.spec.ts`)
are outside `tsconfig.json`'s `include: ["src"]` and do not affect the product
bundle; they were verified by the Playwright runs below.

## Isolated E2E stack (verified, single stack)

| Role | Value |
|---|---|
| API | PID 8148, `http://127.0.0.1:5499`, `ASPNETCORE_ENVIRONMENT=Development`, working dir `src\DentalLab.Api\bin\Debug\net10.0`, log `%TEMP%\opencode\api-5499.log` |
| Database | `DentalLabOs_Test_E2E_phase2` (run-private catalog at M138) |
| WEB | Vite dev PID 27620, `http://127.0.0.1:5490` |
| Preview | `vite preview` PID 27464, `http://127.0.0.1:4173`, serving final `frontend/dist` (`/` → 200) |
| Foreign stacks untouched | `:5199/:5173` (installed app), `:5299/:5290` (other repo, still attached to legacy `DentalLabOs_Test_E2E`) |

API start command:

```powershell
$env:ASPNETCORE_ENVIRONMENT='Development'
$env:ConnectionStrings__Default='Server=localhost;Database=DentalLabOs_Test_E2E_phase2;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True;'
$exe='src\DentalLab.Api\bin\Debug\net10.0\DentalLab.Api.exe'
Start-Process -FilePath $exe -ArgumentList '--urls','http://127.0.0.1:5499' -WorkingDirectory (Split-Path $exe)
```

Guard (`node frontend/scripts/e2e-db-guard.mjs`, with the three E2E env vars):

```text
API          : DentalLab.Api 1.1.5+ca9edab08a16b9f010e7e4b549a88acfe9a38646 environment=Development
readiness    : 200 Healthy
observed DB  : DentalLabOs_Test_E2E_phase2 — sys.dm_exec_sessions.host_process_id = 8148 on "localhost"
result       : verified isolated database — safe to run
```

Every Playwright batch below ran with:

```powershell
cd frontend
$env:E2E_API_URL='http://127.0.0.1:5499/api/v1'
$env:E2E_WEB_URL='http://127.0.0.1:5490'
$env:E2E_DB_NAME='DentalLabOs_Test_E2E_phase2'
npx playwright test <specs> --project=desktop-1280 --workers=1 --reporter=list
```

## Final E2E — required Phase 2 regression batches (all current)

These five batches were run sequentially against the single isolated stack
after the final frontend build; the batches do not overlap.

| Batch | Specs | Tests | Passed | Failed | Skipped | Duration | Exit | Log |
|---|---|---|---|---|---|---|---|---|
| A | `studio.spec.ts`, `studio-home.spec.ts`, `inventory-paging.spec.ts`, `precision-measurement.spec.ts`, `mesh-intelligence.spec.ts` | 19 | 19 | 0 | 0 | 3.8 m | 0 | `%TEMP%\opencode\e2e-final-A.log` |
| B | `cases.spec.ts`, `analytics.spec.ts` | 24 | 24 | 0 | 0 | 3.3 m | 0 | `%TEMP%\opencode\e2e-final-B.log` |
| C | `pwa.spec.ts` (real `vite preview` build on `:4173`) | 4 | 4 | 0 | 0 | 8.2 s | 0 | `%TEMP%\opencode\e2e-final-C.log` |
| D | `locale.spec.ts` (fa / en / ar / de) | 6 | 6 | 0 | 0 | 42.7 s | 0 | `%TEMP%\opencode\e2e-final-D.log` |
| E | `persian-gate.spec.ts`, `errors-i18n.spec.ts`, `equipment.spec.ts`, `reports.spec.ts`, `governance.spec.ts` | 15 | 15 | 0 | 0 | 1.8 m | 0 | `%TEMP%\opencode\e2e-final-E.log` |
| **Total** | | **68** | **68** | **0** | **0** | **~9.95 m** | **0** | |

Highlights:

* Studio core: `studio.spec.ts` 11/11 (plus `mesh-intelligence` 3/3 and
  `precision-measurement` 3/3 touching the bounded mesh-read paths).
* Studio Home: `studio-home.spec.ts` 1/1; Inventory paging 1/1.
* Cases: 23/23; Analytics: 1/1.
* PWA: 4/4 including offline reload served from the cached shell while API
  responses are never served stale, against real `vite preview :4173`.
* Locale: 6/6 covering all four languages, raw-key leak scan, and a German →
  Arabic switch that survives reload.
* Governance: 4/4 after the async inbox helper fix (see below).

## Backend test results on final binaries

| Suite | Command | Result | Exit | Log |
|---|---|---|---|---|
| Full integration | `$env:DentalLab_TestConnection='Server=localhost;Database=DentalLabOs_Test;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True.'; dotnet test tests/DentalLab.IntegrationTests --no-build --nologo -v q` | Passed 1030, Failed 0, Skipped 0, Total 1030 (12 m 17 s) | 0 | `%TEMP%\opencode\backend-final-2.log` |
| Targeted H1/H3/P1-1/P1-2 | `dotnet test tests/DentalLab.IntegrationTests --no-build --nologo -v q --filter 'FullyQualifiedName~ReportsManageEndpointTests|FullyQualifiedName~GovernanceRetentionPermTests|FullyQualifiedName~AnalyticsExecutionTests|FullyQualifiedName~PagedMetadataTests|FullyQualifiedName~RateLimiterWiringTests'` | Passed 86, Failed 0, Skipped 0, Total 86 (27 s) | 0 | `%TEMP%\opencode\backend-targeted-h1h3-final.log` |
| Unit full | `dotnet test tests/DentalLab.UnitTests --no-build --nologo -v q` | Passed 632, Failed 0, Skipped 0, Total 632 (316 ms) | 0 | `%TEMP%\opencode\unit-final.log` |
| Mesh bounds | `dotnet test tests/DentalLab.UnitTests --no-build --nologo -v q --filter 'FullyQualifiedName~MeshIoBoundedReadTests'` | Passed 5, Failed 0, Skipped 0, Total 5 (40 ms) | 0 | this session |
| Architecture | `dotnet test tests/DentalLab.ArchitectureTests --no-build --nologo -v q` | Passed 10, Failed 0, Skipped 0, Total 10 (6 s) | 0 | `%TEMP%\opencode\arch-final.log` |

Full-suite integration tests include the existing `RateLimitTests` and the new
H1/H3/P1-1/P1-2/P1-3 test classes in the same 1030-test binary; the targeted
run above isolates the Phase 2 classes. PagedMetadataTests executes 42 theory
rows from 13 facts; RateLimiterWiringTests executes 24 rows from 3 facts.

## Failures found and their resolution (current work)

1. `ReportsManageEndpointTests.Report_Mutations_Reject_View_Only_Members_And_Accept_Reports_Manage`
   failed on first targeted run at line 135 (`runs` GET returned 403, expected
   200). Root cause was the **test fixture**, not the product: the owner's saved
   report was private, and `ReportExecutionService.LoadReadableAsync` documents
   that a viewer without `users.manage` only reads a report that is shared. Fix
   (test only): the owner shares the report before the viewer requests history.
   Re-run: 1/1 pass; targeted 86/86; full final suite recorded above.
2. `governance.spec.ts` ownership transfer failed with a missing dev-inbox
   token because the local helper read the directory once while delivery is
   asynchronous. Fix (test only): poll via shared
   `waitForInboxFileMatching`. Final batch E: 4/4 pass.
3. `analytics.spec.ts` pinned `metricVersion` to 1 while the committed catalog
   is version 2. Fix (test only): expect 2 with the rationale comment. Final
   batch B: 1/1 pass.
4. `nav-scope.spec.ts` had the same single-read inbox helper race. Fix (test
   only): shared polling helper. Final result below: 1 passed, 1 skipped
   (mobile-only test skipped under `desktop-1280` by its viewport gate).
5. `app-shell.spec.ts` sidebar count pin was 49; the owner nav contains 58
   links. P1-6 added exactly one (`studioHome`), so the baseline tree already
   had 57 vs the stale pin. Updated the pin to 58 (geometry assertions intact).

## Additional non-Phase-2 regression probes (honest separation)

These specs were not in the Phase 2 required list; they were run as extra smoke
checks and their failures are **pre-existing stale expectations outside Phase 2
scope** (no product file they test was changed by Phase 2 except the
`studioHome` link addition already covered above):

| Spec | Result | Triage |
|---|---|---|
| `nav-scope.spec.ts` (desktop-1280) | 1 passed, 1 skipped, exit 0 (30.3 s) | Skipped test is mobile-only (`test.skip` on viewport). Test-only inbox race fixed. |
| `app-shell.spec.ts` (desktop-1280) | 3 passed, 2 failed, exit 1 (1.3 m) | Failing assertions at `app-shell.spec.ts:125` and `:140`: current `App.tsx` (unchanged by Phase 2) renders `OrgNotFound` for unknown nested route/unknown org id instead of the old redirect/access-wall copy. Test expects pre-existing behavior that does not exist in HEAD. Log `%TEMP%\opencode\e2e-final-F3.log`. |
| `crm.spec.ts` (desktop-1280) | 1 passed, 2 failed, exit 1 (2.5 m combined run) | Failing assertions at `crm.spec.ts:33` (`getByLabel(/کلینیک|Clinic/).first()` matches the sidebar pin button, an ambiguity already in HEAD) and `:110` (Create button is disabled for missing required fields; test expects a server 422 click). Phase 2's only change to `Commercial.tsx` is 4 option labels at lines 1643-1646; neither selector nor form validation changed. Log `%TEMP%\opencode\e2e-final-F.log`. |

These four stale failures are recorded in Reports 14/15; they are not counted
in the Phase 2 68/68 required E2E result and were not "fixed" by weakening
assertions or changing unrelated product behavior.

## Superseded earlier runs (not counted as final)

* Earlier full integration run on the product build before the
  `ReportsManageEndpointTests` fixture edit: 1029 passed / 0 failed / exit 0
  (`%TEMP%\opencode\backend-final.log`). Superseded by the final full run above.
* Earlier E2E runs used the same isolated stack before the final consolidated
  batches; only the final batches in this report are cited as current results.
