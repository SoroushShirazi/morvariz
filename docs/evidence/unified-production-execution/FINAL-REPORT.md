# Phase 34 — Final report

## 1. Executive summary

Implemented a real, tested **unified production execution readiness and
workbench** with a production-owned material requirement source. It connects
existing Production, Scheduling, Equipment, Quality, Identity and Inventory
facts and explains readiness with source attribution. Material coverage uses
real stock, eligible lots, task reservations and issued material. Missing
Traveler remains Unknown; no source-domain state, balance or reservation is
duplicated.

Not implemented: execution commands, Traveler/attempts, BOM explosion,
operation-level material requirements, material reservation/issue from the
workbench, event/outbox integration, persisted exceptions/readiness,
notifications, rework/handoff and performance/concurrency evidence.

## 2. Repository state

- Branch `release/dentallab-os-1.1.0`, HEAD `b6277ad4bd42c2a0227484e34adb72b1b84041f8`.
- Uncommitted Phase 32/33/34 changes preserved.
- Test DB `DentalLabOs_Test_Mp26` at `M111_ProductionMaterialRequirements`.
- E2E DB `DentalLabOs_Test_Mp33_E2E` at `M111_ProductionMaterialRequirements`.
- Dev DB `DentalLabOs_Dev` at `M103_UniqueEmail`, untouched.
- No commit, push, reset, clean or production access.

## 3. Dependency matrix

| Phase | Actual state |
|---|---|
| 29 Control Tower | Implemented; not connected to Phase 34 events |
| 30 Scheduling | Implemented; current allocation read integration operational |
| 31 Traveler | Not present; execution readiness blocked/Unknown |
| 32 Equipment Intelligence | Implemented; eligibility integration operational |
| 33 Smart Inventory | Implemented M108–M110; stock/lot/reservation/issue reads operational for material readiness |
| Material requirements | Implemented Phase 34 (M111), production-owned planned quantities |
| Quality | Implemented; hold blocking operational |

## 4. Verified ownership

Case/ProductionTask/Operation, Scheduling, Equipment, Inventory and Quality remain
the owners of their facts. Phase 34 owns readiness decisions, source attribution,
queue/timeline projections and the production-planning material requirement
source (M111). It has no endpoint that posts stock, equipment, quality or
execution-attempt state.

## 5. Orchestration architecture

`ProductionExecutionService` injects source-domain stores/services and evaluates
live. The readiness/workbench path is read-only. The only new persisted source is
the production-owned `ProductionMaterialRequirement` (M111); the only new
scheduling method is `FindCurrentAllocationForTaskAsync` (Phase 30 read). No
process manager, snapshot table or exception table was added.

## 6. Readiness model

Decisions: Ready, ReadyWithWarnings, Blocked, Unknown. Blocked outranks Unknown;
Unknown outranks warnings. Dimensions: production, dependencies, schedule,
traveler, materials, equipment, operator, qualification, workcell, quality,
data-integrity. Every dimension includes status, source domain/reference,
required action and details.

## 7. Readiness decision matrix

| Condition | Decision |
|---|---|
| any Blocked | Blocked |
| no Blocked, any Unknown | Unknown |
| no Blocked/Unknown, any Warning/NotApplicable | ReadyWithWarnings |
| only Pass | Ready |

## 8. Phase 30 integration

Operational read-only. Current published allocation only; absent allocation is a
Preparation warning and an Execution blocker; elapsed window warns; workcell is
validated through Enterprise. No reschedule/reassignment command.

## 9. Phase 31 integration

Blocked. No Traveler domain. Preparation marks NotApplicable with warning;
Execution marks Unknown. No fake attempts or instruction versions.

## 10. Phase 32 integration

Operational. `EvaluateEligibilityAsync` result mapped into readiness; a real
operational restriction changed readiness to Blocked in integration tests. No
equipment write path.

## 11. Phase 33 integration

Partial operational read integration. `ProductionMaterialRequirement` supplies
the planned quantity/unit/lot policy; Inventory supplies authoritative balances,
eligible lots, active reservations and issued material. Shortage, missing item,
unit mismatch and ineligible-lot cases block readiness. The workspace shows each
requirement's available/reserved/issued quantities and reservation/issue IDs.
No reservation, issue, return, waste or consumption command is exposed by Phase
34; those remain Inventory actions.

## 12. Quality integration

Operational. Active Case/Task holds block readiness; reason, hold id and timestamp
are shown. No release/disposition route.

## 13. Material readiness and actual consumption

Requirement-coverage policy: stock + active task reservations + open issued
material against the required quantity. Lot-tracked/expiry items count only
accepted, unexpired, unblocked lots in non-quarantine locations. A reservation,
issue and consumption remain distinct; the workspace shows their separate
quantities and identities. Actual consumption/return/waste transactions come
from Phase 33 issue records and are never fabricated.

## 14. Equipment readiness and usage

Eligibility/restrictions/calibration and availability come from Phase 32. Planned
allocation/workcell is distinct from actual operation equipment references; no
actual-use interval claim.

## 15. Operator and workcell

Operator: active membership, assignment, required skill grant and `tasks.update`
checked. Workcell: allocation workcell active, tenant-owned and branch-compatible.
No invented qualifications.

## 16. Workbench

`/org/{orgId}/execution-center`: overview, my/all queues, blockers and workspace
with readiness groups, material requirement coverage (required/available/
reserved/issued/eligible lots), schedule, operations, checklist, dependencies,
quality, actual linked movements and timeline. Real APIs only.

## 17. Exception and rework coordination

Blockers are derived live from readiness dimensions; there is no separate
exception entity or arbitrary resolve action. Rework/handoff are unavailable
because Phase 31 is absent.

## 18. Timeline and traceability

Bounded timeline from case events, task/operation timestamps, material
requirement creation, real Inventory reservations and issues (including
consumption/return/waste transactions), operation-linked movements, quality
holds/inspections and schedule publication. Every entry carries source
domain/reference; planned values remain planned.

## 19. APIs and contracts

See `API.md`. Six read endpoints under `/execution-center`; one revalidate POST
that is read-only. Production material requirement routes under
`/api/v1/tasks/{taskId}/materials` provide create/list/cancel with
`tasks.read`/`tasks.update`. All tenant/org scope is server-validated.

## 20. Database and migrations

One Phase 34 migration: `M111_ProductionMaterialRequirements`, creating
`cases.ProductionMaterialRequirements` with a filtered unique index for one
active requirement per task/item. It was applied only to
`DentalLabOs_Test_Mp26` and `DentalLabOs_Test_Mp33_E2E`; `DentalLabOs_Dev`
remains `M103_UniqueEmail`.

## 21. Events, outbox, background processing

Not implemented. No Phase 34 events were emitted; existing outbox untouched. No
background projection or notification worker.

## 22. Security

- Cross-tenant org route 403; tenant B queue empty; foreign task 404; no bearer 401.
- Missing `tasks.read` returns forbidden.
- Branch context checked when case/caller branches exist.
- Equipment evaluation uses Phase 32 permission; quality holds are read-only.
- Material requirement create/cancel requires `tasks.update`, revalidates the
  tenant/branch task/case and the active inventory item, and uses the server
  membership as actor. No client-supplied actor identity is accepted.
- No execution approval/status command exists in this slice.

## 23. Frontend routes/screens

`/org/{orgId}/execution-center` with Overview, My work, All work, Blockers and
workspace. Navigation key “Production Execution” under Production & operations.

## 24. Localization, RTL, responsive, accessibility

Four locales added (`fa/en/ar/de`), RTL and tablet screenshots verified. Semantic
tabs/tables, labels, status text (not color-only), keyboard-focusable controls.
No automated axe audit.

## 25. Tests

- Build 0 errors.
- Unit **435** (5 readiness policy + 6 material coverage policy new).
- Integration **718** (4 readiness + 5 material readiness new).
- Architecture **10**.
- Frontend typecheck/i18n/build passed.
- Browser E2E **5 passed**: Phase 34 (2) + Phase 33 lifecycle/count regression (3).
- One pre-existing scheduling test asserted wall-clock duration and failed after
  15:00 UTC; it now asserts the solver's planning minutes. No scheduling
  production code changed.

Exact commands in `TEST-REPORT.md`.

## 26. Browser E2E

Real accepted case + two tasks + Quality hold + inventory item/location/opening
stock + two material requirements; overview, all-work, blocked workspace,
execution Unknown, material shortage, blockers, material covered, tablet and
Persian RTL. Isolation test: cross-tenant/unauth/missing task.

## 27. Screenshot evidence

Nine screenshots in `screenshots/`; see `SCREENSHOTS.md`.

## 28. Performance / reliability

No benchmark. Queue bounded to 100 tasks, page 50, exceptions 100, timeline 300.
Readiness is live; a missing source is Unknown. No event delivery/idempotency path
exists because no events/commands were added.

## 29. Git summary

Phase 34 new files: readiness contracts/policy/service, material requirement
domain/contracts/service/store/config/migration, execution endpoints, page,
i18n file, E2E spec, integration/unit tests, docs. Modified: App, layout,
navMeta, strings, DI, Program, scheduling store/interface, DbContext. All
uncommitted.

## 30. Known limitations

No Traveler, execution commands, BOM/operation-level requirements, material
reservation/issue from the workbench, event/outbox, persisted
readiness/exceptions, notifications/actions, rework/handoff, actual
equipment-use interval, performance/concurrency tests.

## 31. Blocked dependencies

Phase 31 Traveler; actual operation-attempt/equipment-use domain; Phase 30
operation-level allocation; BOM/substitution ownership; material issue commands
from the coordination layer.

## 32. Acceptance gates

A PASS, B PASS, C PARTIAL (Traveler absent), D PASS, E PARTIAL (real material
readiness; no workbench reservation/issue commands), F PASS, G BLOCKED,
H PASS, I PARTIAL, J PASS (tested), K PARTIAL, L PARTIAL, M PASS (isolated test
DBs only, dev untouched), N PASS.

## 33. Exact next implementation task

Add an authorized material reservation action from the workbench: a Phase 34
coordination endpoint that validates the active requirement and calls
`InventoryService.ReserveAsync` with task/case scope, location, lot, quantity and
an idempotency key, returning the Inventory reservation identity. It must not
write reserved quantities itself. Then define the Phase 31 Traveler attempt
contract; do not create a shadow attempt model. Add a durable readiness/exception
projection only after event contracts exist.
