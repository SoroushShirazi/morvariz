# Phase 34 — Continuation checkpoint

## Repository

- Branch `release/dentallab-os-1.1.0`, HEAD `b6277ad4bd42c2a0227484e34adb72b1b84041f8`.
- All Phase 32/33/34 work is uncommitted; nothing was committed, pushed, reset or
  cleaned.
- Latest migration: `M111_ProductionMaterialRequirements`.
- `DentalLabOs_Test_Mp26`: `M111_ProductionMaterialRequirements`.
- `DentalLabOs_Test_Mp33_E2E`: `M111_ProductionMaterialRequirements`.
- `DentalLabOs_Dev`: `M103_UniqueEmail`, untouched.
- No production access.

## Completed stages

1. **Readiness/workbench** — source-attributed readiness across Production,
   Scheduling, Equipment, Quality, Identity and Workcell; multiple blockers;
   Unknown/NotApplicable behavior; queue, overview, blockers, workspace and
   bounded timeline.
2. **Material readiness** — production-owned `ProductionMaterialRequirement`
   (task-level item, quantity, unit, lot policy, status), create/list/cancel API,
   M111, coverage policy using authoritative Inventory balances, accepted/
   unexpired/unblocked lots, active task reservations and open issued material.
   Workspace material panel shows required/available/reserved/issued quantities,
   eligible lots, coverage code and reservation/issue identities.

## Implemented requirements

- Real production task/case references and task state.
- Current published Phase 30 allocation only; stale window warning.
- Phase 32 equipment eligibility and restriction handling.
- Real Quality hold blocking; no release path.
- Material requirement source and coverage; shortage/ineligible-lot blocking.
- Operator membership/skill and workcell validation.
- Source attribution, required action and Unknown behavior.
- Tenant/branch server checks; blind 404 for foreign task/case/requirement.
- Four-locale UI, tablet and RTL.
- Nine genuine screenshots.

## Partially implemented

- Material readiness is real, but there is no workbench reservation/issue/
  consumption command; those remain Inventory actions.
- Material requirements are task-level; no BOM explosion, operation-level
  quantity or substitution workflow.
- Material timeline entries require an active requirement; issues on tasks with
  no requirement are not shown in the workspace.
- Equipment is evaluated only from the first pending operation's recorded
  equipment; no operation-attempt actual-use interval.
- Workcell validation is limited to allocation workcell active/branch-compatible.
- Browser E2E covers material `Covered` and `Shortage` panels but not a real
  reservation action from the workbench.

## Blocked dependencies

1. **Phase 31 Traveler absent**: no release, pinned instruction version,
   attempts, pause/resume, handoff or rework. Execution readiness stays Unknown.
2. No operation-level material requirement/BOM or substitution authority.
3. No actual equipment-use interval/operation-attempt ledger.
4. Phase 30 allocates tasks/workcells, not operations/equipment.
5. No Phase 34 event/outbox consumer, durable readiness/exception projection,
   notification dispatch or performance/concurrency suite.

## Exact changed files

New:
- `src/DentalLab.Domain/Cases/ProductionMaterialRequirement.cs`
- `src/DentalLab.Application/Cases/MaterialRequirementContracts.cs`
- `src/DentalLab.Application/Cases/MaterialRequirementService.cs`
- `src/DentalLab.Application/Cases/Ports/MaterialRequirementStores.cs`
- `src/DentalLab.Application/ProductionExecution/MaterialReadinessPolicy.cs`
- `src/DentalLab.Application/ProductionExecution/ProductionExecutionContracts.cs`
- `src/DentalLab.Application/ProductionExecution/ProductionExecutionService.cs`
- `src/DentalLab.Api/Endpoints/ProductionExecutionEndpoints.cs`
- `src/DentalLab.Infrastructure/Persistence/Migrations/20261109150144_M111_ProductionMaterialRequirements.cs`
- corresponding `.Designer.cs`
- `tests/DentalLab.UnitTests/ExecutionReadinessPolicyTests.cs`
- `tests/DentalLab.UnitTests/MaterialReadinessPolicyTests.cs`
- `tests/DentalLab.IntegrationTests/ProductionExecutionTests.cs`
- `tests/DentalLab.IntegrationTests/ProductionMaterialReadinessTests.cs`
- `frontend/src/pages/ProductionExecution.tsx`
- `frontend/src/i18n/executionCenterStrings.ts`
- `frontend/e2e/mp34-evidence.spec.ts`
- `docs/evidence/unified-production-execution/*`

Modified (Phase 34):
- `src/DentalLab.Infrastructure/Persistence/Configurations/CaseConfigurations.cs`
- `src/DentalLab.Infrastructure/Persistence/OperationsDbContext.cs`
- `src/DentalLab.Infrastructure/Cases/Stores/ProductionStores.cs`
- `src/DentalLab.Infrastructure/DependencyInjection.cs`
- `src/DentalLab.Application/Scheduling/Ports/ISchedulingStore.cs`
- `src/DentalLab.Infrastructure/Scheduling/EfSchedulingStore.cs`
- `src/DentalLab.Api/Program.cs`
- `src/DentalLab.Api/Cases/Dtos.cs`
- `src/DentalLab.Api/Endpoints/CaseEndpoints.cs`
- `frontend/src/App.tsx`, `components/layout.tsx`, `components/navMeta.ts`,
  `i18n/strings.ts`
- `docs/evidence/unified-production-execution/*.md`
- `tests/DentalLab.IntegrationTests/SchedulingTests.cs` (time-of-day-dependent
  wall-clock assertion corrected; no scheduling production code changed)

Existing uncommitted Phase 32/33 files remain untouched by this checkpoint.

## Migrations

- Created and reviewed: `M111_ProductionMaterialRequirements`.
- Applied only to `DentalLabOs_Test_Mp26` and `DentalLabOs_Test_Mp33_E2E`.
- Not applied to `DentalLabOs_Dev` or production.

## Tests (latest)

- Unit: **435 passed**, 0 failed.
- Integration: **718 passed**, 0 failed (713 existing + 5 material tests).
- Architecture: **10 passed**.
- Frontend typecheck, i18n check and build passed.
- Browser E2E: **5 passed** on the final code (Phase 34: 2; Phase 33
  lifecycle/count: 3).
- Phase 34 material evidence captures:
  `execution-material-ready-en.png`, `execution-material-shortage-en.png`.

## Browser routes verified

- `/org/{orgId}/execution-center` (overview, all work, blockers, workspace).
- `/org/{orgId}/execution-center?tab=all`.
- Tablet `834×1112`.
- Persian RTL.
- `/org/{orgId}/inventory-center` via Phase 33 regression.

## Known defects / risks

- Material requirement duplicate protection is service + filtered unique index;
  a concurrent create may surface a conflict instead of replay.
- Requirement cancellation is idempotent; create is not idempotent without a
  client key.
- Inventory availability is read live and can change immediately after
  evaluation; every source command must revalidate.
- Issue coverage subtracts issue transactions; a corrupted issue transaction
  total would propagate. No independent Phase 34 ledger exists to cross-check.
- Queue evaluation performs per-task material queries; bounded but not
  benchmarked.
- No automated accessibility (axe) or concurrency suite.

## Exact next task

Implement authorized material reservation coordination from the workbench:

1. Add `ProductionExecutionService.ReserveMaterialAsync(ctx, taskId,
   requirementId, locationId, quantity, lot, opKey)`.
2. Validate the active requirement, item/unit and remaining requirement, then
   call `InventoryService.ReserveAsync` with case/task scope and a stable
   idempotency key. Return the Inventory reservation identity; write no stock.
3. Add `POST /api/v1/orgs/{orgId}/execution-center/tasks/{taskId}/materials/{requirementId}/reserve`
   requiring `inventory.reserve` plus source production read access.
4. Add UI location/lot/quantity selection in the material panel and re-evaluate
   readiness after success.
5. Add integration tests for success, replay, insufficient stock, foreign
   requirement and missing permission; extend the Phase 34 E2E.

After that, define the Phase 31 Traveler contract. Do not create a shadow
Traveler or attempt model.
