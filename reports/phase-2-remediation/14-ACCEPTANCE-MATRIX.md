# 14 — Phase 2 Acceptance Matrix

Status vocabulary (exactly one per Phase 2 item):

* **PASS** — verified with current evidence.
* **PARTIAL** — implemented but incompletely verified.
* **BLOCKED** — unable to verify because of a documented blocker.
* **FAILED** — verified defect remains.

Current evidence means tests/builds run on the final Phase 2 tree; exact
commands and counts are in Report 13, with per-defect details in Reports
00–12.

## Phase 2 defect matrix

| ID | Item | Status | Evidence (paths, tests, code) |
|---|---|---|---|
| P0-1 | H1: `retention.manage` authority for retention/privacy/review | **PASS** | `PermissionCatalog.cs:46`; `OrganizationService.cs:38` Administrator seed; `M138` additive/idempotent backfill; endpoint gates `GovernanceRecordsEndpoints.cs:249,273,297` (`perm:retention.manage`) and service gates `GovernanceInsights.cs:257,315,376`; `GovernanceRetentionPermTests` (4 facts: `Retention_Paths_Require_Retention_Manage_Not_Users_Manage`, `Retention_Is_Tenant_Scoped`, `Administrator_Seed_Includes_Retention_And_Reports_Manage`, `Retention_Endpoint_Returns_403_Without_Retention_Manage_And_200_With_It`) — includes direct HTTP 403 for `users.manage`-only, 200 after dedicated grant, non-owner path; targeted run 86/86 (Report 13). M138 present in both isolated test catalogs; 193/193 Administrator roles in `DentalLabOs_Test_E2E_phase2` hold the grant, 0 duplicate pairs, re-run inserts 0 rows. |
| P0-2 | H3: `reports.manage` for report create/delete/execute/share | **PASS** | `PermissionCatalog.cs:38` adds `reports.manage`; `OrganizationService.cs:38` seed; M138 backfills `reports.view`+`reports.manage`; endpoint gates `AnalyticsEndpoints.cs:184,195,206,255`; service gates `ReportQualityService.cs:97,120,159`, `ReportRunService.cs:60`; `AnalyticsExecutionTests` (`Delete_Requires_Reports_Manage`, `Mutations_Require_Reports_Manage_Viewers_Keep_Read`, `Sharing_Controls_Visibility_And_Execution`, export tests) + HTTP-boundary `ReportsManageEndpointTests` proving view-only 403 on all four mutations, reads/history 200, manager 201/200 after grant; `Analytics.tsx:26-40,777,795,887,944` fail-closed `useReportPerms` hides mutation controls; reports server authority unaffected by UI bypass. Full integration + targeted 86/86 pass (Report 13). Open product decision on export⇒execute is preserved and documented (Report 02). |
| P0-3 | Cases E2E selectors | **PASS** | `frontend/e2e/cases.spec.ts`; final batch B 23/23 passed (3.3 m, exit 0) on isolated stack; Report 03. |
| P0-4 | E2E recovery / exclusive stack | **PASS** | Root cause proven and fixed by run-private catalog `DentalLabOs_Test_E2E_phase2`; guard verified API PID 8148 and DB; final required E2E 68/68 passed across 5 sequential batches; legacy `DentalLabOs_Test_E2E` remains at M137 untouched; Report 04 + Report 13. Residual harness hardening listed separately below. |
| P1-1 | Paged response metadata (`page`, `pageSize`, `max`, truthful `total`) | **PASS** | `src/DentalLab.Api/Query/Paged.cs` (`Envelope<T>`, `Of`, default max 200/default 50); 20 `Paged.Of(...)` sites + 6 custom-metadata sites + `IntakeQueuePage`/`WorkflowInstancePage` `Max=100`; `PagedMetadataTests` 42/42 incl. wire shape, lazy single materialisation, profile parity; HTTP probe on isolated stack: `cases?page=0&pageSize=5000` → `page=1,pageSize=50,max=200,total=1,rows=1`; `cases?page=3&pageSize=25` → `page=3,pageSize=25,total=1,rows=0` (total is real total); `tasks?page=2&pageSize=100` echoed; `inventory-paging.spec.ts` + `cases.spec.ts` pass; targeted 86/86. Residual: no client reads `max` yet (available for follow-up). |
| P1-2 | Upload/Expensive rate-limiter wiring | **PASS** | `RateLimiting.cs:41,46,71,75` constants (`uploads` 30/min, `expensive` 60/min); 22 named sites across 12 endpoint files, 0 literal policy names remaining; `RateLimiterWiringTests` 24/24 (constants + endpoint metadata + ordinary read unthrottled); existing rate-limit HTTP tests in full integration suite pass (Report 13). |
| P1-3 | Storage outage mapping + bounded mesh reads | **PARTIAL** | Mesh half **verified**: `MeshIo.ReadBoundedAsync` used at 5 call sites (`MeshAnalysisService:304`, `ModelComparisonService:493`, `PrecisionMeasurementService:293,749`, `ReviewService:935`); `MeshIoBoundedReadTests` 5/5; Studio 11/11 + mesh 3/3 + precision 3/3 E2E pass. Storage-outage half **implemented by inspection/compile only**: `DigitalAssetService.cs:136-142` maps `IOException`/`UnauthorizedAccessException` from `files.StoreAsync` to `dependency-unavailable` (503), but no failure-injection test produced the 503 — **NOT TESTED**. |
| P1-4 | `useApi` cancellation + generic 409 UX | **PASS** | `client.ts:191,214,220` `boundedSignal`/`isAbortError`/timeout mapping; `useApi.ts:28-44` cleanup abort + `cancelled`; `timeout.test.ts` 4/4 (timeout within budget, fast response, caller abort without timeout, pre-aborted signal); 409 mapping verified existing in `errors.ts` + `errors.test.ts` across 4 locales (no defect found; Report 05); frontend 420/420 unit + typecheck. |
| P1-5 | Studio error boundary logging + retry | **PARTIAL** | Implemented in `Studio.tsx:44-75` (`componentDidCatch` log without case/token data, retry clears error + increments `key={attempt}`), `ViewerFallback` optional retry, `viewerRetry` in 4 locales; typecheck + 4980-key i18n + Studio 11/11 E2E pass. Deliberate crash injection inside the boundary was **NOT TESTED** (Report 06). |
| P1-6 | `/studio-home` orphan route + duplicate H1 | **PASS** | `layout.tsx` routeKey/icon/label/group/Destination (`studioHome` added to Digital group), `navMeta.ts` `NavLabelKey`, `StudioCommandCenter.tsx:48` `title={t.studioHome}`, `strings.ts` `studioHome` in fa/en/ar/de; `studio-home.spec.ts` 1/1 passed (batch A); sidebar nav count pin updated to 58 (app-shell test now passes geometry test); typecheck + i18n pass. Note: all-four-locale visual review of the new nav item was not performed separately; dictionary parity/type exhaustiveness verified. |
| P1-7 | i18n/permission labels/encoding gate | **PASS** | `permissionLabels.ts:147,150,181` + `perm_reports_manage` in 4 locales; `check-permissions.mjs` 141/141 all locales; literal-copy fixes in `EquipmentCenter.tsx` (`StatusText` for status options), `Commercial.tsx` option labels, `Analytics.tsx` `an_median` with 4-locale keys; stale audit claims re-verified: `appName` present in all 4 dictionaries, `check-encoding.mjs` exists and passes 3791 files; `check-i18n.mjs` 4980 base keys × 4 + satellites 0 problems; locale E2E 6/6 + errors-i18n/equipment E2E pass. |
| P1-8 | Vendor chunking, three.js duplication, Overview fan-out | **PASS** | `vite.config.ts:37-42` `manualChunks` React/router/scheduler → `vendor-react`; measured toggle: index 2,079.64 → 1,817.41 kB (gzip 631.00 → 547.16), vendor-react 262.33 kB (83.50), ModelViewport 692.89 → 692.93 kB (single lazy three.js chunk; 3MFLoader 83.40 kB helper; one installed `three`); fan-out re-measured parallel 26–62 ms (earlier 54–63 ms) all 200; aggregate endpoint deliberately not introduced (Report 12). Residual: first-load total bytes essentially unchanged (1817.41 + 262.33 = 2079.74 vs 2079.64 kB +0.10 kB chunk overhead; React cached independently); route-level splitting of remaining 1,817 kB index not attempted (out of defect scope). |
| P1-9 | PWA spec stale SW assertion | **PASS** | `pwa.spec.ts:78-81` asserts `/^morvariz-v\d+$/` and derived `-static`/`-shell` caches; final batch C 4/4 passed on real `vite preview :4173` build including offline reload; no `dentallab-os-v` references left; Report 09. |

## Supplementary verification items (not Phase 2 defect IDs)

| Item | Status | Evidence / explanation |
|---|---|---|
| PWA install/offline on a physical Android/iOS device | **BLOCKED** | No physical device available in this environment. Automated preview/browser checks pass (batch C); device verification was not performed. |
| E2E harness exclusivity hardening | **PARTIAL** | `scripts/start-e2e-stack.ps1:35` still defaults to shared `DentalLabOs_Test_E2E`; `e2e-db-guard.mjs` does not assert exclusive `host_process_id` ownership. This mission used a run-private catalog manually and verified exclusivity; script/guard hardening is documented in Report 04 as not implemented. |
| Non-Phase-2 stale E2E specs `app-shell.spec.ts` (2) and `crm.spec.ts` (2) | **FAILED (pre-existing, outside Phase 2)** | Current runs fail on assertions that contradict unchanged HEAD product behavior: `App.tsx` renders `OrgNotFound` (not redirect/old wall copy); CRM selectors match a sidebar pin button and expect a disabled submit to click through. Phase 2 did not alter `App.tsx`; the `Commercial.tsx` diff changes only 4 option labels. Reported honestly in Report 13; not fixed to avoid unrelated scope expansion. |

## Open product-owner decisions (not failures, not silently decided)

* Does `reports.export` imply `reports.manage`? **No silent decision.** Existing
  export behavior is preserved: CSV export requires `reports.export` only and
  calls ungated `ExecuteCoreAsync`; the explicit execute route requires
  `reports.manage`. Scheduled runs keep their own gates.
* OAuth/social login, SMTP provider, `ExternalIdentity`, cancel-case policy,
  trial/grace terms: **OWNER DECISION REQUIRED** — untouched, not implemented.
