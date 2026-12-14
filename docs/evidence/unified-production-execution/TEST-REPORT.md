# Phase 34 — Test report

Environment: isolated `DentalLabOs_Test_Mp26` at
`M111_ProductionMaterialRequirements`, API `http://127.0.0.1:5299`, web
`http://127.0.0.1:5173`, database `DentalLabOs_Test_Mp33_E2E` at the same
migration for browser evidence. No production data was read or modified.

## Backend

```
dotnet build DentalLab.slnx
Build succeeded. 0 errors.
```

```
dotnet test tests/DentalLab.UnitTests/DentalLab.UnitTests.csproj --no-build
Passed: 435, Failed: 0, Skipped: 0
```

New unit files:

- `ExecutionReadinessPolicyTests`: 5 passed (Ready, ReadyWithWarnings, Blocked,
  Unknown, multiple blockers and precedence).
- `MaterialReadinessPolicyTests`: 6 passed (stock coverage, reservation/issue
  commitments, shortage, missing/inactive item, unit mismatch, eligible-lot
  enforcement).

```
dotnet test tests/DentalLab.IntegrationTests/DentalLab.IntegrationTests.csproj --no-build
Passed: 718, Failed: 0, Skipped: 0
```

New integration files:

`ProductionExecutionTests` — 4 passed:

1. Preparation with a quality hold + incomplete dependency returns Blocked and
   multiple blockers; material/Traveler are NotApplicable when no requirement is
   recorded.
2. A real published Phase 30 allocation and Phase 32 equipment eligibility
   become Pass; workspace shows schedule, operation and timeline; applying a
   real Phase 32 restriction changes the decision to Blocked.
3. Execution stage returns Unknown without Traveler and material-requirement
   sources.
4. Queue/workspace are tenant-isolated and missing `tasks.read` is forbidden.

`ProductionMaterialReadinessTests` — 5 passed:

1. Real Inventory opening stock satisfies a production material requirement;
   workspace shows `Covered`, available quantity and the requirement timeline.
2. A real shortage returns Blocked with source attribution and `Shortage`.
3. An active Phase 33 reservation counts as task coverage and appears in the
   timeline; available + reserved equals the required quantity.
4. Cancelling a requirement preserves history, removes it from active readiness,
   and is idempotent on replay.
5. Requirement list/create are tenant-scoped and reject a context without
   `tasks.read`/`tasks.update`.

```
dotnet test tests/DentalLab.ArchitectureTests/DentalLab.ArchitectureTests.csproj --no-build
Passed: 10, Failed: 0, Skipped: 0
```

## Regression fix

`SchedulingTests.Plan_Respects_Finite_Capacity_And_Manual_Locks` asserted a
wall-clock 120-minute delta. When the test ran after 15:00 UTC, the engine
correctly started inside the remaining 08:00–17:00 window and 120 working
minutes crossed the closed period, producing a longer elapsed time. The test now
asserts the solver's `Minutes` value and that end > start. This is a
time-of-day-dependent test fix; no scheduling production code changed.

## Frontend

```
cd frontend
npm run typecheck       # passed
npm run check:i18n      # 0 problems
npm run build           # passed
```

## Browser E2E

```
$env:E2E_API_URL='http://127.0.0.1:5299/api/v1'
$env:E2E_DB_NAME='DentalLabOs_Test_Mp33_E2E'
$env:E2E_WEB_URL='http://127.0.0.1:5173'
npx playwright test e2e/mp33-evidence.spec.ts e2e/mp33-count-evidence.spec.ts e2e/mp34-evidence.spec.ts --project=desktop-1280
5 passed
```

Phase 33’s three existing journeys and both Phase 34 tests passed together.

- Phase 34 workflow: real accepted case + two tasks + real Quality hold + real
  inventory item/location/opening stock + two real production material
  requirements (2 g covered and 40 g against 5 g shortage) → overview, all-work,
  blocked workspace, execution Unknown, material shortage, blockers, material
  covered, tablet, RTL.
- Isolation: cross-tenant org route 403, tenant queue empty, missing task 404,
  no bearer 401.

## Not tested

- Concurrency race between two readiness evaluations and a source mutation
  (read-only path; no Phase 34 command exists to race).
- Event/outbox delivery (no Phase 34 events were created).
- Load/performance benchmarks; queue is bounded to 100 tasks but material reads
  are per-requirement.
- Automated accessibility audit (axe).
- Material reservation/issue from the workbench: not implemented; the underlying
  Phase 33 reservation path is exercised only through integration setup.
- Full application E2E suite; only the Phase 33/34 journeys above were run.
