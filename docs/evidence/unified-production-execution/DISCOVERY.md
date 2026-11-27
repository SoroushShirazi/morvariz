# Phase 34 — Discovery and dependency verification

Date: 2026-11-09. This is the actual repository baseline, not the historical
report.

## Repository

- Branch `release/dentallab-os-1.1.0`, HEAD `b6277ad4bd42c2a0227484e34adb72b1b84041f8`.
- Working tree includes uncommitted Phase 32, Phase 33 and Phase 34 changes.
  Nothing was committed, pushed, reset or cleaned.
- Test DB `DentalLabOs_Test_Mp26`: `M111_ProductionMaterialRequirements`.
- Test DB `DentalLabOs_Test_Mp33_E2E`: `M111_ProductionMaterialRequirements`.
- Dev DB `DentalLabOs_Dev`: `M103_UniqueEmail`, untouched.
- No production access.

## Phase completion matrix (verified)

| Phase | State | Evidence |
|---|---|---|
| 29 Production Control Tower | **Implemented and used** | `ProductionControlService`, `/production-control/*`, `ProductionControl.tsx`, integration tests |
| 30 Production Scheduling | **Implemented and used** | `SchedulingService`, versioned plans/allocations, publish/revalidation, `Scheduling.tsx`, tests |
| 31 Digital Manufacturing Traveler | **Not present** | no Traveler/attempt/pause/handoff domain was found |
| 32 Equipment Intelligence | **Implemented and used** | `EquipmentCenterService`, eligibility/availability/restrictions/calibration, M107, UI, tests |
| 33 Smart Inventory | **Implemented** | M108–M110, lots/issue/consumption/return/waste/disposal/count, UI, tests |
| Production tasks/operations | **Existing domain** | `ProductionTask`, `TaskDependency`, checklist, `ProductionOperation` (start/complete, equipment ref, movement ref) |
| Quality holds/inspections | **Existing domain** | `QualityHold`, `QualityInspection`, services and stores |
| Material requirement | **Implemented in Phase 34** | `ProductionMaterialRequirement` (cases schema, M111), production-owned quantity/unit/lot policy with API + tests. Task-level only: no BOM explosion, no operation-level quantity, no substitution model. |
| Qualification/workforce | **Existing partial** | skills/member-skill grants and equipment authorizations exist |

## Existing contracts reused by Phase 34

- `IProductionTaskStore`, `ITaskDependencyStore`, `ITaskChecklistStore`,
  `IProductionOperationStore`, `ICaseStore`, `ICaseHistoryStore`.
- `ISchedulingStore` (new `FindCurrentAllocationForTaskAsync` read method).
- `EquipmentCenterService.EvaluateEligibilityAsync` (Phase 32 authority).
- `IQualityHoldStore`, `IQualityInspectionStore` (Quality authority).
- `IStockMovementStore` for actual linked operation movements.
- `ISkillStore`, `IMembershipStore` for source operator/skill facts.
- Existing audit-log conventions; no new event/outbox path was added.

## Confirmed gaps

1. Traveler release, instruction versions, operation attempts, pause/resume,
   handoff and rework history are unavailable. Phase 34 must show Unknown.
2. Material requirements are now a production/planning source (task-level,
   M111). Remaining gaps: reservation/issue actions are not exposed from the
   workbench, there is no BOM explosion or operation-level requirement, and no
   automatic substitution workflow.
3. Scheduling allocations reference tasks and workcells, not operations or
   equipment. Equipment requirements are only discoverable from existing
   `ProductionOperation.EquipmentId` records.
4. No durable cross-domain exception/readiness projection exists. Phase 34
   evaluates live to avoid a stale second source of truth.
5. No `MaterialIssue` reference on `EquipmentMaintenancePart`; only legacy
   `Consume`/`Waste` movements are linked.
6. No automated concurrency suite for this readiness read path.

## Baseline tests before Phase 34 changes

- Unit 424, integration 709, architecture 10, Phase 33 browser E2E 3, all passing.
