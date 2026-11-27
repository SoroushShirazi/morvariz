# Test results (MP13)

Isolated runs. Test DB `DentalLabOs_Test` via `:5199`; web `:5190`; Dev DB untouched; foreign
`:5173` (PID 17168) never touched. Test API restarted after build (worktree API only).

## Build

| Gate | Command | Result |
|---|---|---|
| Backend build | `dotnet build DentalLab.slnx -c Debug` | **0 errors**, 13 pre-existing warnings |
| Frontend types | `npx tsc --noEmit` (frontend/) | **clean** |
| i18n parity | `npm run check:i18n` | **2583 keys × 4 locales, 0 problems** |
| Production bundle | `npm run build` | **clean** (pre-existing chunk-size warning) |

## Backend tests

| Suite | Command | Result |
|---|---|---|
| Unit | `dotnet test tests/DentalLab.UnitTests -c Debug --no-build` | **320/320 passed** |
| MP13 integration | `... --filter RestorationDesignTests` | **5/5 passed** |
| Design-adjacent integration | `... --filter "RestorationDesignTests\|DentalChartTests\|DesignApprovalTests\|HandoffEndpointsTests"` | **27/27 passed** |

MP13 integration covers: composed workspace (case/lines/assets/empty design), brief persistence,
immutable revision snapshot, stale-row conflict, tooth-scoped observation + invalid FDI rejection,
cross-org blind 404, read-only membership denial, suspended-org write denial.

## Frontend unit

| Gate | Command | Result |
|---|---|---|
| Vitest (repo unit files) | `npx vitest run src/...` (8 files) | **77/77 passed** |
| Studio subset | `npm run test:unit` | **27/27 passed** |

## Mocked browser suite (same worktree `:5190`, route mocks + real auth/org)

| Gate | Command | Result |
|---|---|---|
| Full mocked suite | `npx playwright test --config=playwright.mock.config.ts` | **144/145 passed** |
| MP13 mocked file | `... e2e-mock/mp13.spec.ts` | **3/3 passed** |
| MP12 chart mocked file | `... e2e-mock/batch84-chart.spec.ts` | **3/3 passed** |

The single failure is the documented MP07 timing probe
(`e2e-mock/mp07.spec.ts:204`, measured-not-gated). The other eight MP07 tests passed in the same
run; standalone re-run passed them again. Not caused by MP13 (no MP07 code touched).

## Real browser E2E (Test API `:5199`, web `:5190`, isolated org per test)

| Gate | Command | Result |
|---|---|---|
| MP13 workspace | `npx playwright test e2e/design-workspace.spec.ts` | **4/4 passed** (mobile-390 + desktop-1280) |
| MP12 chart regression | `npx playwright test e2e/dental-chart.spec.ts` | **2/2 passed** (mobile + desktop) |
| MP13 evidence | `npx playwright test e2e/mp13-evidence.spec.ts --project=desktop-1280` | **4/4 passed** |

MP13 real workflow: accepted case + STL asset; brief saved, reloaded, and verified; real mesh
loads in the viewport with measured triangle count; chart/anatomy tab works; observation created
with tooth 11, resolved with note; two specification revisions created and compared (constraint
delta visible); Approved decision recorded and explicitly pinned; governed handoff created and
listed.

## Viewer lifecycle

Reused `ModelViewport` (existing tested lifecycle: dispose geometry/materials/textures/renderer,
stop RAF, disconnect observers, hidden-tab handling, DPR cap, reduced motion, route cleanup).
MP13 adds: cancels stale loads, disposes geometry on asset switch/unmount, one-time bounds-derived
camera framing, and no camera persistence as design data. Mocked viewer tests are not claimed as
proof of real mesh loading; the real E2E above loads the actual asset through the authorized
download endpoint.

## Not run / blocked

- Full historical real E2E gate (~270 tests) not run; focused design + chart suites and the full
  mocked suite were run.
- Cross-org real HTTP E2E not run; service-level isolation, permissions, suspension, and
  concurrency are covered by integration tests.
