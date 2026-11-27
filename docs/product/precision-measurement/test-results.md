# Test results (MP15)

Isolated Test DB `DentalLabOs_Test`; this pass used a dedicated stack on API `:5299` / web `:5290` (started by `scripts/start-e2e-stack.ps1`) so the existing `:5199`/`:5190` stack and the foreign `:5173` (PID 17168) were left untouched. Dev DB untouched.
Synthetic fixtures plus the repo-owned BodyParts3D sample for real picking/evidence. No patient data.

## Build and static checks

| Gate | Command | Result |
|---|---|---|
| Backend build | `dotnet build DentalLab.slnx -c Debug` | **0 errors** |
| Frontend types | `npx tsc --noEmit` | **clean** |
| i18n | `npm run check:i18n` | **3011 keys × 4 locales, 0 problems** |
| Frontend production build | `npm run build` | **clean** (pre-existing chunk warning) |

## Mathematical unit tests

`dotnet test tests/DentalLab.UnitTests --filter "FullyQualifiedName~PrecisionMeasurementTests"` - **15/15 passed**:

- Euclidean distance: identical points, axis-aligned, negative coordinates, 3-axis, 1,000,000-unit span, 1e-9 span
- angle: 90°, 45°, 135°, 180°, out-of-plane right angle
- angle degeneracy: coincident vertex and coincident endpoint reject with `degenerate-angle`
- AABB extents/diagonal; empty and non-finite geometry reject
- real triangle–plane section: adjacent segments, total length, duplicate-triangle removal, parallel/coplanar no-curve, zero normal reject

Full unit suite: **355/355 passed**.

## Integration tests

Focused suite:

`dotnet test ... --filter "PrecisionMeasurement|MeshIntelligenceTests|StudioEndpointsTests|M10StudioTests|RestorationDesignTests|DentalChartTests|DesignApprovalTests|HandoffEndpointsTests|ProductGenealogyTests|EfMigrationTests"` - **77/77 passed**.

MP15-specific integration: **12/12 passed**:

- distance/angle/bounds are recalculated from real parsed STL and persisted with version + SHA + algorithm
- section responses carry the exact version's declared unit state, not a hardcoded raw label
- invalid anchor count, identical points, degenerate angle, unsupported type and non-finite coordinates are rejected without rows
- comparison requires same type/method/unit/space and an identical non-empty feature key
- same-source comparison returns exact difference and relative value
- archive preserves the result and marks the record archived
- 3-point and axis sections return real segments/length; zero normal is rejected
- surface distance uses a real mesh-edge graph, projects anchors to nearest vertices and persists the path
- unit declaration is version/SHA scoped; new measurements use declared mm while historical unknown records stay unknown
- cross-version comparison uses the user feature key and reports different-source, unregistered correspondence
- cross-org, foreign-case and unlinked-asset IDs are blind 404s
- read-only create and suspended-org write are rejected
- workspace marks stale when the stored source hash no longer matches, without altering the historical result

HTTP contract tests: **3/3 passed** (anonymous 401, cross-org 404, create/list/compare/section round-trip, surface-path preview, unit declaration, declared-unit measurement, invalid anchors 422, suspended write 403, serialized section segments expose `ax/ay/...`).

Legacy Studio/Design/Quality/EfMigration regression suite passed as part of the focused run.

## Mocked browser

Full `npx playwright test --config=playwright.mock.config.ts` - **147/148 passed** on the full run; the single failure was the pre-existing MP07 `workspace timing probe` flake. Rerunning that probe in isolation passed (`cases-initial-load-ms:532`, `cases-filter-apply-ms:68`), so the suite is effectively **148/148** with one known timing flake outside MP15.

MP15 mocked UI: **1/1 passed**; MP14 mocked UI: **2/2 passed**.

## Real browser E2E

This pass, against the isolated stack:

`E2E_WEB_URL=http://127.0.0.1:5290 E2E_API_URL=http://127.0.0.1:5299/api/v1 npx playwright test e2e/precision-measurement.spec.ts e2e/mp15-evidence.spec.ts --project=desktop-1280`

- Precision measurement real flows (unit declaration + real pick/save/reload/cross-version compare/surface/section + unsaved-selection discard guard) - **3/3 desktop**
- MP15 evidence - **5/5 desktop**
- Total this pass: **8/8 passed**; the mobile project is skipped by design for precise picking/evidence, and the mobile review layout is separately captured at 390×844 inside the desktop evidence test.

A previously executed broader run (same worktree, `:5190`/`:5199`) also covered MP14 mesh intelligence 6/6, MP13 design workspace 4/4 and MP12 dental chart 2/2, totalling 18 passed / 6 skipped by design.

The precision real flow uses actual pointer raycasting on the loaded `bodyParts3D-teeth.stl`, then server-recalculated distance, reload, comparison, and real axis-section geometry. Mocked tests are **not** presented as proof of raycasting.

## Not run / limitations

- Full historical real E2E gate not run; focused suites + full mocked suite were.
- No verified physical-unit fixture exists in the supported server formats, so verified-unit display could not be exercised. All tested values are correctly labelled raw coordinate units.
- No surface-distance, circle-fit, curvature, registration or deviation tests exist because those algorithms are not implemented.
- No numeric uncertainty/confidence value is represented because no defensible uncertainty model exists.

## Database

`M93_PrecisionMeasurements` is additive and applied to `DentalLabOs_Test`. Migration history verified. No Dev/production database access.
