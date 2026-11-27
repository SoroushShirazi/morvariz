# MP16 — Test Results

Executed on 2026-11-07 against the current worktree (`HEAD 57930a7`, branch
`feature/product-suite-mp01-mp17`, plus uncommitted MP16 hardening).
Test stack used `DentalLabOs_Test` only. The foreign server on `127.0.0.1:5173` was not touched.

## Builds

| Command | Result |
|---|---|
| `dotnet build DentalLab.slnx -c Debug --nologo` | succeeded, 0 errors |
| `npm run typecheck` (frontend) | passed |
| `npm run check:i18n` | 3072 keys × 4 locales, 0 problems |
| `npm run build` | passed; only the pre-existing >500 kB chunk warning |

## Backend unit tests

Command:

```powershell
dotnet test tests/DentalLab.UnitTests/DentalLab.UnitTests.csproj -c Debug --nologo --no-build
```

Result: **357 passed, 0 failed**. (349 non-MP16 + 8 MP16 geometry.)

Geometry-specific tests (`ModelComparisonTests`, 8/8):

| Test | Independent fixture | Assertion |
|---|---|---|
| same binary | triangle at z=0 | exact-binary flag, no heatmap, zero difference |
| identical geometry, different bytes | same triangle | both directional max = 0 |
| plane offset | parallel triangles 5 units apart | source→target max = 5, target→source max = 5, heatmap max = 5 |
| unit mismatch | geometry allowed = false | unavailable result, no metrics, no heatmap |
| deterministic heatmap | triangles 2 units apart | identical point count/values across runs, ≤ 4000 points |\n| sample budget cap | 2400-vertex mesh | each directional sample count ≤ 1200 and heatmap sample count ≤ 4000 |
| degenerate collinear triangle | real triangle vs. three collinear points | edge-distance fallback runs; every metric and heatmap value is finite |
| non-finite coordinate | NaN vertex | geometry reported unavailable; no metrics or heatmap values persisted |

The plane-offset expectation is derived from the fixture geometry, not from the implementation.
The degenerate/non-finite fixtures protect against `0/0` division and infinite/NaN result persistence.

## Backend integration tests

Command:

```powershell
dotnet test tests/DentalLab.IntegrationTests/DentalLab.IntegrationTests.csproj -c Debug --nologo --no-build
```

Result: **603 passed, 0 failed** (3 m 07 s) for the full suite; the **8/8 MP16 tests** were also run in isolation. Including:

- MP16 service tests: file/structure/geometry, metadata, reuse, unit limitation, unsupported
  format, version-chain isolation, cross-organization isolation, permission denial
- MP16 HTTP contract tests: anonymous 401, cross-org 404, workspace/default reference, run,
  reuse, persisted details, same-version validation, foreign-chain rejection, typed problems
- structured revision context: two persisted MP13 revisions expose their objective/constraints/
  handoff fields and exact source version; an MP17 review session is bound to the exact revision
  and its status/title are returned
- all pre-existing MP13/MP14/MP15 and platform integration suites

## Frontend unit tests

Command:

```powershell
npm run test:unit
```

Result: **27 passed, 0 failed** (`src/studio`, including alignment/parse lifecycle utilities).

## Real end-to-end tests

Stack:

- API `http://127.0.0.1:5199` with `DentalLabOs_Test`
- Vite `http://127.0.0.1:5190`
- Playwright project `desktop-1280`, Chrome channel

### MP16 evidence suite

Command:

```powershell
$env:E2E_WEB_URL='http://127.0.0.1:5190'
$env:E2E_API_URL='http://127.0.0.1:5199/api/v1'
npx playwright test e2e/mp16-evidence.spec.ts --project=desktop-1280
```

Result: **4 passed, 0 failed**.

The evidence test now waits for the 120 ms button color/border transition before each
tab screenshot. The earlier capture showed the previous tab highlighted while the new tab
content was already rendered; that was a screenshot-timing artifact, confirmed by the
settled captures, not a state or accessibility defect.

The Persian run also captures the geometry tab (`mc-geometry-desktop-fa.png`) and verifies
localized status, compatibility, measurement type, severity, method, finding title/detail,
unit label, coordinate space, alignment, and unavailable reason. Backend finding details are
kept as small LTR technical evidence only outside English, so the localized explanation and
the original evidence are both available.

The E2E seed creates two design revisions with changed objective/constraints/handoff fields
and an existing MP17 review session pinned to revision 2. The suite verifies the localized
review pill/title and the structured same-design revision diff in English and Persian
(`mc-revision-diff-desktop-en.png`, `mc-revision-diff-desktop-fa.png`).

Covered flows:

1. real reference/target selection, comparison execution, dual real meshes, geometry metrics,
   structure table, metadata changes, revision lineage, measurement continuity, history,
   reload and persisted reopening
2. mixed unit declaration → `CompletedWithLimitations`, geometry unavailable with explicit
   reason
3. Persian RTL setup, comparison, revision lineage, mobile history layout
4. Assets entry point, Restoration Design canvas entry point, and Digital Studio header entry point with a real loaded case model

### Adjacent real suites

Command:

```powershell
npx playwright test e2e/mp13-evidence.spec.ts e2e/mp14-evidence.spec.ts e2e/mp15-evidence.spec.ts e2e/mp16-evidence.spec.ts e2e/mesh-intelligence.spec.ts e2e/precision-measurement.spec.ts e2e/design-workspace.spec.ts e2e/files.spec.ts --project=desktop-1280
```

Result: **25 passed, 2 failed**.

The two failures are in `files.spec.ts` and are locator-ambiguity failures, not MP16 behavior:

- `strict mode violation`: `getByText('intraoral.png', { exact: true })` resolves to two
  elements because the current case workspace renders the same file name in more than one
  card/section.
- `strict mode violation`: `locator('section').filter({ has: heading 'Files' })` resolves to
  three sections (`Dental chart`, `Case files`, and the Files section) in the current case
  workspace.

No MP16 file changed `CaseDetail.tsx`, case-file rendering, or those selectors. MP13, MP14,
MP15, mesh-intelligence, precision-measurement, design-workspace, and MP16 all passed.

## Runtime/performance notes

- MP16 workspace GET: ~6–108 ms in the E2E session.
- MP16 comparison POST on the 39,728-triangle dental sample: ~0.13–1.55 s per run.
- File content downloads for the two viewports: ~8–60 ms each.
- Reopening a persisted result performs no geometry recalculation.

## Not claimed

- The geometry tests validate the implemented sampled nearest-surface method, not clinical
  accuracy.
- A completed comparison is not a manufacturing or production approval.
- The files.spec failures above were observed and reported; they were not hidden or counted as
  passes.
