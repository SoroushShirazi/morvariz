# Test results (MP12)

Isolated runs only. Dev DB untouched. Test writes via `DentalLabOs_Test` / `:5199` API / `:5190` web.
Foreign `:5173` (PID 17168) never touched. Worktree APIs 12108 (`:5399`) and 15792 (`:5199`)
stopped to rebuild; Test API restarted as PID 10512 (`:5199`, Test DB, dev-only keys).

## Backend

- `dotnet build DentalLab.slnx -c Debug` — **0 errors**, 13 pre-existing warnings (xUnit analyzers + nullable).
- `dotnet test tests/DentalLab.UnitTests -c Debug --no-build` — **320/320 passed** (incl. `ToothNumberingTests` 207/207).
- `dotnet test tests/DentalLab.IntegrationTests -c Debug --no-build --filter DentalChartTests` — **12/12 passed**.

## Frontend

- `npx tsc --noEmit` (frontend/) — **clean**.
- `npm run check:i18n` — **2448 keys × 4 locales, 0 problems**.
- `npx vitest run src/notifications.test.ts src/components/academyLearn.test.ts src/components/dashboardWidgets.test.ts src/components/dataWorkspace.test.ts src/components/navMeta.test.ts src/components/pager.test.ts src/i18n/locale.test.ts src/studio/geometry.test.ts` — **77/77 passed** (8 files).
- `npm run test:unit` (`vitest run src/studio`) — **27/27 passed** (subset of above).
- `npm run build` (`tsc + vite build`) — **clean** (chunk-size warning pre-existing).

## Mocked browser (same worktree `:5190`, route mocks, real auth/org on Test API)

- `npx playwright test --config=playwright.mock.config.ts --reporter=line` — **142/142 passed**.
  - `e2e-mock/batch84-chart.spec.ts` — **3/3 passed** (full chart renders; notation/dentition switching keeps FDI identity; table + details accessible).

## Real browser (Test `:5199` / Web `:5190`, isolated orgs per test)

- `E2E_WEB_URL=http://127.0.0.1:5190 E2E_API_URL=http://127.0.0.1:5199/api/v1 npx playwright test e2e/dental-chart.spec.ts --reporter=list` — **2/2 passed** (mobile-390 + desktop-1280).
  - Seeds clinic + catalog + case (11, 36) via API; asserts 52 teeth, 32/20 counts, Universal `8` / Palmer `1┘`, `assets: []`.
  - Case page: summary `2 teeth with items`, recorded tooth 11 with real catalog item, Universal/Palmer switching preserves FDI, empty tooth 12 honest, table view same data, add-item POST persists (3 teeth), duplicate 409, full chart page mirrors data with back link, reload preserves data.
- `npx playwright test e2e/mp12-evidence.spec.ts --project=desktop-1280` — **5/5 passed** (desktop EN, FA RTL, AR tablet, DE, dark mobile). Evidence only, not part of the gate.

## 2D/3D mapping tests

None — no mapping implemented; honestly omitted. Workbench link and case-level files verified via E2E/evidence; no tooth↔mesh assertion tested or claimed.

## Blocked / skipped

- Broader backend suites not run (shared Test DB reset risk; focused suites only per policy).
- Full real E2E gate not run (270 tests; out of scope for focused MP12 verification; no regressions expected beyond chart, mocked suite green).
