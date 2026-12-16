# Test + Verification Report

## Commands (canonical)
- Backend: `dotnet restore DentalLab.slnx`; `dotnet build DentalLab.slnx --no-restore -q`;
  `dotnet test tests/DentalLab.ArchitectureTests`; `dotnet test tests/DentalLab.UnitTests`;
  `dotnet test tests/DentalLab.IntegrationTests` (needs `DentalLabOs_Test` + connection; serial `[Collection("database")]`,
  Respawn over 20 schemas; EF migrates on harness start).
- Frontend: `cd frontend && npm run verify` (= encoding + i18n + typecheck + unit + build).
- Isolated E2E: `setup-e2e-db.ps1` (create-only + migrate to M137) → `start-e2e-stack.ps1 -Db E2E -ApiPort 5299 -WebPort 5290`
  (`dotnet run`, project content-root — NEVER bare-DLL-from-root: misses Jwt section → every Bearer 401) →
  `E2E_API_URL=…:5299/api/v1 E2E_WEB_URL=…:5290 E2E_DB_NAME=DentalLabOs_Test_E2E [E2E_INBOX_DIR=…] npx playwright test
  --project=desktop-1280 <spec>` (globalSetup guard: API=Development + observed DB == expected, else fail-closed).

## Results (this tree)
- Frontend `verify`: PASS (encoding 3680 files; i18n 4977×4 + satellites + 140 perms; `tsc --noEmit` clean after 2 fixes;
  unit **418/418** incl. 274 new across Items 01–10; `vite build` ok ~10s).
- Backend build: Api-only rebuilt to temp out dir — 0 errors (151 pre-existing warnings); full-slnx build blocked by
  running-API file lock (re-run with stack down). Arch/unit/integration suites: NOT re-run in this phase (map-only);
  historical claims (unit 604, integration ~560, arch 10) are stale vs dirty tree — do not quote as current.
- E2E (isolated `DentalLabOs_Test_E2E`, API :5299 pid 14624, WEB :5290):
  - `auth + landing`: **37/37 PASS** (memberless flow fixed by content-root correction).
  - `cases + studio`: **31/34** — studio 11/11 PASS; 3 deterministic FAILS in cases (intake-validation timeout:
    local validation blocks Submit for tooth 99 so server-reject alert never reachable; filters-compose timeout on Clinic
    select; task-manage timeout on Manage-task disclosure) — test-side drift from uncommitted Cases redesign, NOT stack/auth.
    Re-ran 3 in isolation: same 3 fail (deterministic, not flaky).
  - `studio-home`: **1/1 PASS** (after heading-locator fix). `tooth-map`: **1/1 PASS** (after data-tooth + aria-pressed fixes).
  - 03–10: NO specs (unmounted modules) — NOT VERIFIED by design this phase.
- PWA/security/perf: no device/Lighthouse/curl proofs; no fault-injection runs; no perf numbers (all per-report conditions).

## Failed / skipped / blocked / not-executed
- Failed: 3 cases selectors (above). Skipped: backend arch/unit/integration re-runs; full 46-spec gate; mobile-390 for new
  specs; device PWA; perf/fault drills. Blocked: full-slnx build (stack lock — use temp-out or stop stack); sub-path/Lighthouse/
  device coverage (no devices). Not executed: E2E for 03–10 (no wired surface); backend suites; perf measurements.

## Regression rule
Every future change: `verify` + touched backend suites + `auth,landing,studio-home,tooth-map,studio,cases` desktop-1280
(then mobile-390) on the isolated stack; zero `pageerror`; guard evidence `verified isolated database`; 3 stale specs fixed
or re-baselined with selector diffs in BUG_FIX register. No new NOT_REVIEWED route claimed VERIFIED.
