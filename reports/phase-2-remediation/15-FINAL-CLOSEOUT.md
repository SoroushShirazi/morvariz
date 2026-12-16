# 15 — Final Phase 2 Closeout

## Phase status

**PHASE 2: COMPLETE** (Phase 2 remediation scope on the isolated test
environment; no Phase 3 started).

Honesty gate check:

| Gate condition | Result |
|---|---|
| H1 + H3 complete authorization and regression evidence | Pass — endpoint + service gates, catalog/seed, M138 backfill verified in isolated DBs, non-owner HTTP 403/200 tests, targeted 86/86 (Report 14) |
| Critical integration and E2E suites pass on final build | Full integration: Passed 1030, Failed 0, Skipped 0, exit 0 (12 m 17 s, final binaries); required E2E 68/68 passed, 0 failed, 0 skipped across 5 sequential batches on final build (Report 13) |
| No unresolved P0 defect remains | Pass — P0-1..P0-4 PASS in Report 14 |
| Migration status verified | Pass — M138 recorded in both isolated test catalogs only; Dev and legacy E2E untouched |
| Acceptance matrix contains no unreported blocker | Pass — all PARTIAL/BLOCKED/stale items are explicitly listed in Report 14 and below |
| Git operations | No commit, push, branch, remote, reset, clean, stash or revert performed |

## Completed scope

* **P0-1 (H1)** — `retention.manage` is now the authority for retention policy,
  privacy data requests and internal reviews at both endpoint and service
  layers; Administrator seed includes it; existing administrators backfilled by
  M138; `users.manage` no longer authorizes these paths; direct HTTP tests cover
  403 and 200 without relying on owner bypass.
* **P0-2 (H3)** — `reports.manage` added to catalog/seed/M138; all four report
  mutations (create/delete/execute/share) gated at endpoint + service; viewers
  retain list/history/run reads and export by grant; UI controls fail-closed
  behind `useReportPerms`; direct API 403/200 tests cover mutation surface;
  unresolved export⇒execute decision documented and preserved.
* **P0-3** — four stale Cases E2E selector/row-count assumptions fixed; full
  `cases.spec.ts` 23/23 passes on final build.
* **P0-4** — E2E token theft root cause proven (second API host on shared
  `DentalLabOs_Test_E2E`); run-private `DentalLabOs_Test_E2E_phase2` created at
  M138; single stack guard-verified; required E2E 68/68 passes; legacy shared
  catalog untouched at M137.
* **P1-1** — uniform paging envelope `{items,total,page,pageSize,max}` across
  paged list endpoints (20 envelope sites + 6 custom metadata sites + two
  structured page records); edge/service clamp parity verified; 42 metadata
  tests; HTTP probe proves normalized echo and true total.
* **P1-2** — named `uploads`/`expensive` limiter policies attached to 22 costly
  ingress sites; 0 literal policy strings remain; 24 wiring tests + existing
  rate-limit HTTP tests pass.
* **P1-3** — bounded mesh reads (`MeshIo.ReadBoundedAsync`) at 5 call sites with
  5 unit tests + Studio/mesh/precision E2E regression; upload storage outage
  mapped to `dependency-unavailable` (implemented by inspection, no injection
  test — see gaps).
* **P1-4** — caller `AbortSignal` composed with timeout (`boundedSignal`),
  caller abort vs own timeout distinguished, `useApi` cleans up/aborts; 4/4
  timeout tests; generic 409 path verified already correct (no reproduction).
* **P1-5** — `StudioErrorBoundary` logs crash, retry remounts viewer via
  `key={attempt}`, localized `viewerRetry`; build/typecheck/Studio E2E pass;
  crash path itself not injected (see gaps).
* **P1-6** — `/studio-home` has its own nav entry/icon/label/group, unique
  page title `t.studioHome` in 4 locales; `studio-home.spec.ts` passes; nav
  count pin updated.
* **P1-7** — 141 permission scopes labeled in all 4 locales; `perm_reports_manage`
  added; hardcoded literal fixes in Equipment/Commercial/Analytics; encoding
  gate passes 3791 files; i18n 4980 base keys ×4 + satellites pass; stale
  baseline audit claims (missing `appName`, absent encoding gate) disproved.
* **P1-8** — React vendor split measured (index 1,817.41 kB / vendor-react
  262.33 kB; total +0.10 kB chunk overhead; independently cacheable React);
  three.js confirmed single lazy chunk 692.93 kB; Overview 9-request parallel
  fan-out re-measured 26–62 ms; decision to keep no aggregate endpoint
  preserved.
* **P1-9** — PWA spec now asserts versioned Morvariz cache contract instead of
  `dentallab-os-v`; 4/4 preview/offline tests pass.

## Remaining defects / verification gaps

1. **P1-3 storage-outage mapping — PARTIAL**: `IOException`/
   `UnauthorizedAccessException` → `dependency-unavailable` is implemented at
   `DigitalAssetService.cs:136-142` and compiles, but no test injects a storage
   failure to observe the HTTP 503.
2. **P1-5 error boundary — PARTIAL**: retry/log implementation exists and
   Studio regressions pass, but no E2E or unit test deliberately throws inside
   the boundary to exercise the crash UI/retry remount.
3. **P1-8 residual**: remaining entry chunk is 1,817.41 kB (>500 kB Vite
   warning); route-level code splitting was not attempted (structural,
   outside defect scope). First-load total is essentially unchanged in bytes;
   the gain is cache stability of the 262.33 kB React chunk.
4. **P1-1 residual**: API exposes truthful `max`, but no client UI currently
   disables page-size choices above it; follow-up UI consumption not done.
5. **Pre-existing stale E2E specs outside Phase 2** (Report 13):
   `app-shell.spec.ts` 2 failures (unknown-route/unknown-org expectations vs
   current `OrgNotFound` rendering; `App.tsx` unchanged by Phase 2) and
   `crm.spec.ts` 2 failures (ambiguous clinic label matching sidebar pin
   button; clicking disabled Create expecting server 422).
6. **E2E harness hardening not implemented**: `scripts/start-e2e-stack.ps1:35`
   still hardcodes shared `DentalLabOs_Test_E2E`; `e2e-db-guard.mjs` proves the
   database matches the expected name but not exclusive `host_process_id`
   ownership. This run used a manual run-private catalog and verified PID 8148
   exclusivity; documented in Report 04.
7. **PWA physical-device verification — BLOCKED**: no Android/iOS device;
   automated preview/offline shell checks pass, device install/offline not
   verified.

## Remaining product-owner decisions

* **Export implies execute?** — Unresolved and preserved safely: CSV export
  continues to require only `reports.export` (audited) and uses ungated
  `ExecuteCoreAsync`; explicit `POST .../execute` requires `reports.manage`.
  Owner must decide whether export should also require `reports.manage`.
* **OAuth / social login, SMTP provider, ExternalIdentity, cancel-case policy,
  trial/grace** — OWNER DECISION REQUIRED; no implementation invented.
* **Pre-existing stale E2E behavior decisions** — whether unknown nested route
  should redirect to org home vs render `OrgNotFound`, whether unknown org id
  copy should be permission-wall vs not-found, and whether catalog Create
  should expose server 422 instead of disabled submit are product/UX choices
  outside Phase 2 scope.

## Migration status

* Added: `src/DentalLab.Infrastructure/Persistence/Migrations/20261214120000_M138_RetentionAndReportsManageBackfill.cs`
  — data-only (no schema change), no Designer file, additive `INSERT` guarded
  by `NOT EXISTS` for `(RoleId, Permission)`, only canonical `Administrator`
  roles topped up with `retention.manage`, `reports.view`, `reports.manage`;
  `Down` deliberately no-op. Idempotency verified manually: re-run inserted
  0 rows in `DentalLabOs_Test_E2E_phase2`.
* `DentalLabOs_Test` (integration target): latest migration
  `20261214120000_M138_RetentionAndReportsManageBackfill` (1 row in
  `__EFMigrationsHistory`).
* `DentalLabOs_Test_E2E_phase2` (isolated E2E target): latest migration M138;
  193 Administrator roles, 193 grants each for `retention.manage`,
  `reports.view`, `reports.manage`, 0 duplicate RoleId/Permission pairs.
* `DentalLabOs_Dev`: M138 absent (latest `20261123143752_M134_Batch3Remainder`)
  — untouched.
* Legacy shared `DentalLabOs_Test_E2E`: still at
  `20261213124407_M137_CaseInvoiceIdempotencyKeys`, M138 absent — untouched
  (foreign stack on `:5299` remains attached to it).
* No production or non-isolated database was migrated or written by this
  mission; every API/test run used an explicit `DentalLabOs_Test*` connection
  string or the safe `TestDatabaseSetup` target `DentalLabOs_Test`.

## Security status

* **H1 and H3 closed** with defense in depth (route policy `perm:*` +
  service-layer `ctx.Has(...)`), backfill/seed compatibility before gate flip,
  portal ceiling unchanged/excludes new scopes, direct HTTP 403 tests for
  view-only/user-admin non-owners, positive tests with the dedicated grants.
  Owner bypass exists by design and is not the sole authorization evidence.
* H1 scope excludes `PrivacyService.RecordItemAsync` (intentionally left on
  `users.manage`); H2 untouched; no authentication gate weakened, no secrets
  added, no test disabled/skipped to obtain green results.
* M138 only grants to existing canonical Administrator roles; custom roles
  previously holding `users.manage` are deliberately not widened.

## Integration, E2E and build status

* Full backend integration final rerun: **Passed 1030, Failed 0, Skipped 0,
  Total 1030, exit 0, 12 m 17 s** (`%TEMP%\opencode\backend-final-2.log`);
  unit 632/632, architecture 10/10, targeted Phase 2 classes 86/86, MeshIo 5/5
  — all exit 0.
* Required E2E on final build: **68 passed / 0 failed / 0 skipped** across
  batches A–E (Studio/Studio Home/Inventory/Paging/mesh/precision 19, Cases/
  Analytics 24, PWA 4, Locale 6, Equipment/Errors/Reports/Governance 15); each
  batch exit 0 (Report 13).
* Frontend `npm run verify` exit 0: encoding 3791, i18n 4980×4, permissions
  141, typecheck, unit 420, build 13.91 s.
* Backend build 0 errors; build identity
  `1.1.5+ca9edab08a16b9f010e7e4b549a88acfe9a38646`.
* PWA device run BLOCKED; non-Phase-2 stale specs listed above failed and are
  triaged as pre-existing.

## Git / repository status

* Branch: `main`; HEAD: `ca9edab08a16b9f010e7e4b549a88acfe9a38646`
  (`chore: reinitialize repository from local workspace snapshot`,
  2026-12-14 11:01:07 +0330).
* Working tree: **DIRTY (intentionally uncommitted)** — no commits, pushes,
  branches, remotes, releases, resets, cleans, stashes, checkouts or reverts
  were performed. All Phase 2 implementation/tests/reports are preserved in
  place. `git diff --check` exit 0.
* Diff summary (tracked files): **63 files changed, 638 insertions(+), 230
  deletions(-)** (includes two test-generated screenshots regenerated by the
  persian-gate E2E run under `docs/execution/ux-after/`). Untracked: 23 files
  (7 source/test files + 16 Phase 2 reports). Total changed paths: 86.
* Migration files added:
  `src/DentalLab.Infrastructure/Persistence/Migrations/20261214120000_M138_RetentionAndReportsManageBackfill.cs`
  (one migration; no Designer file).
* New test/source files added (untracked until later commit by owner):
  `src/DentalLab.Application/Mesh/MeshIo.cs`,
  `src/DentalLab.Infrastructure/Persistence/Migrations/20261214120000_M138_RetentionAndReportsManageBackfill.cs`,
  `tests/DentalLab.IntegrationTests/GovernanceRetentionPermTests.cs`,
  `tests/DentalLab.IntegrationTests/PagedMetadataTests.cs`,
  `tests/DentalLab.IntegrationTests/RateLimiterWiringTests.cs`,
  `tests/DentalLab.IntegrationTests/ReportsManageEndpointTests.cs`,
  `tests/DentalLab.UnitTests/MeshIoBoundedReadTests.cs`,
  and the `reports/phase-2-remediation/` reports.
* Complete changed-file list (tracked modified + untracked):

Tracked modified (63):

```text
docs/execution/ux-after/63-after-fa-teal-cases-1280.png
docs/execution/ux-after/63-after-fa-teal-compact-1280.png
frontend/e2e/analytics.spec.ts
frontend/e2e/app-shell.spec.ts
frontend/e2e/cases.spec.ts
frontend/e2e/governance.spec.ts
frontend/e2e/nav-scope.spec.ts
frontend/e2e/pwa.spec.ts
frontend/e2e/studio.spec.ts
frontend/src/api/client.ts
frontend/src/api/timeout.test.ts
frontend/src/components/layout.tsx
frontend/src/components/navMeta.ts
frontend/src/components/useApi.ts
frontend/src/i18n/analyticsBiStrings.ts
frontend/src/i18n/commercialStrings.ts
frontend/src/i18n/strings.ts
frontend/src/lib/permissionLabels.ts
frontend/src/pages/Analytics.tsx
frontend/src/pages/Commercial.tsx
frontend/src/pages/EquipmentCenter.tsx
frontend/src/pages/Studio.tsx
frontend/src/pages/StudioCommandCenter.tsx
frontend/src/studio/ModelViewport.tsx
frontend/vite.config.ts
src/DentalLab.Api/Endpoints/AiEndpoints.cs
src/DentalLab.Api/Endpoints/AnalyticsEndpoints.cs
src/DentalLab.Api/Endpoints/AssetEndpoints.cs
src/DentalLab.Api/Endpoints/AutomationEndpoints.cs
src/DentalLab.Api/Endpoints/BrandingEndpoints.cs
src/DentalLab.Api/Endpoints/CaseEndpoints.cs
src/DentalLab.Api/Endpoints/CopilotEndpoints.cs
src/DentalLab.Api/Endpoints/CrmEndpoints.cs
src/DentalLab.Api/Endpoints/DocumentIntelligenceEndpoints.cs
src/DentalLab.Api/Endpoints/FinanceEndpoints.cs
src/DentalLab.Api/Endpoints/GovernanceEndpoints.cs
src/DentalLab.Api/Endpoints/GovernanceRecordsEndpoints.cs
src/DentalLab.Api/Endpoints/ImportEndpoints.cs
src/DentalLab.Api/Endpoints/IntakeEndpoints.cs
src/DentalLab.Api/Endpoints/IntegrationEndpoints.cs
src/DentalLab.Api/Endpoints/InventoryCenterEndpoints.cs
src/DentalLab.Api/Endpoints/InventoryEndpoints.cs
src/DentalLab.Api/Endpoints/KnowledgeAssistantEndpoints.cs
src/DentalLab.Api/Endpoints/NotificationEndpoints.cs
src/DentalLab.Api/Endpoints/PortalEndpoints.cs
src/DentalLab.Api/Endpoints/ProcurementEndpoints.cs
src/DentalLab.Api/Endpoints/ShipmentEndpoints.cs
src/DentalLab.Api/Endpoints/WorkbenchEndpoints.cs
src/DentalLab.Api/Endpoints/WorkflowIntelligenceEndpoints.cs
src/DentalLab.Api/Query/Paged.cs
src/DentalLab.Application/Analytics/ReportQualityService.cs
src/DentalLab.Application/Analytics/ReportRunService.cs
src/DentalLab.Application/Comparison/ModelComparisonService.cs
src/DentalLab.Application/Files/DigitalAssetService.cs
src/DentalLab.Application/Governance/GovernanceInsights.cs
src/DentalLab.Application/Identity/OrganizationService.cs
src/DentalLab.Application/Identity/PermissionCatalog.cs
src/DentalLab.Application/Intake/IntakeContracts.cs
src/DentalLab.Application/Mesh/MeshAnalysisService.cs
src/DentalLab.Application/Reviews/ReviewService.cs
src/DentalLab.Application/Studio/PrecisionMeasurementService.cs
src/DentalLab.Application/Workflows/WorkflowContracts.cs
tests/DentalLab.IntegrationTests/AnalyticsExecutionTests.cs
```

Untracked (23):

```text
reports/phase-2-remediation/00-BASELINE.md
reports/phase-2-remediation/01-H1-RETENTION-SECURITY.md
reports/phase-2-remediation/02-H3-REPORT-SECURITY.md
reports/phase-2-remediation/03-P0-3-CASES-SELECTORS.md
reports/phase-2-remediation/04-P0-4-E2E-RECOVERY.md
reports/phase-2-remediation/05-P1-4-CANCELLATION-AND-409.md
reports/phase-2-remediation/06-P1-5-STUDIO-ERROR-BOUNDARY.md
reports/phase-2-remediation/07-P1-6-STUDIO-HOME-NAV.md
reports/phase-2-remediation/08-P1-7-PERMISSION-LABELS.md
reports/phase-2-remediation/09-P1-9-PWA-ASSERTION.md
reports/phase-2-remediation/10-P1-1-PAGED-METADATA.md
reports/phase-2-remediation/11-P1-2-P1-3-LIMITERS-STORAGE-MESH.md
reports/phase-2-remediation/12-P1-8-BUNDLE-AND-FANOUT.md
reports/phase-2-remediation/13-FINAL-INTEGRATION-AND-E2E-EVIDENCE.md
reports/phase-2-remediation/14-ACCEPTANCE-MATRIX.md
reports/phase-2-remediation/15-FINAL-CLOSEOUT.md
src/DentalLab.Application/Mesh/MeshIo.cs
src/DentalLab.Infrastructure/Persistence/Migrations/20261214120000_M138_RetentionAndReportsManageBackfill.cs
tests/DentalLab.IntegrationTests/GovernanceRetentionPermTests.cs
tests/DentalLab.IntegrationTests/PagedMetadataTests.cs
tests/DentalLab.IntegrationTests/RateLimiterWiringTests.cs
tests/DentalLab.IntegrationTests/ReportsManageEndpointTests.cs
tests/DentalLab.UnitTests/MeshIoBoundedReadTests.cs
```

## Explicit production-readiness conclusion

**Phase 2 remediation scope is COMPLETE and verified on isolated test
environments, but the tree is NOT YET PRODUCTION-READY without controlled
release steps.** Production deployment must: (1) apply M138 through the normal
migration process after backup/verification (not done here by design;
production was forbidden), (2) reconcile the two open owner decisions
(export⇒execute and deferred features), (3) close the two PARTIAL verification
gaps (storage outage 503 injection, Studio crash-boundary injection) and the
PWA physical-device check, and (4) decide on pre-existing stale E2E specs and
harness hardening. No unresolved P0 security defect remains in the tested
build.
