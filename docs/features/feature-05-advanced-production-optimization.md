# Feature 05 — Advanced Production Optimization

**Status:** `COMPLETE` (acceptance gate passed 2026-12-18)
**Module:** 05 of 20 — Advanced Production Optimization
**Migration:** M142 `20261218023359_M142_AdvancedProductionOptimization` (existing `scheduling` schema; 12 tables + indexes; fail-closed tenant filters)
**Routes:** `/api/v1/orgs/{orgId}/production/*` and `/org/:orgId/production-planning`

## 1. Discovery summary

Prerequisites Modules 01 (`dd6ccd39`), 02 (`88e90b66`), 03 (`38b3a27e`) and 04
(`d93ef2d2`) were complete. Discovery inspected the owning domain code rather
than folder names: `SchedulingService`/`SchedulingEngine`/`EfSchedulingStore`/
`SchedulingEndpoints` (Finite-Capacity Scheduling), `ProductionService` and
`MaterialRequirementService` (task lifecycle, skill gate, dependencies,
material requirements, holds), `Workcell`/`Equipment` registries and
`EquipmentCenterService`/`EquipmentAvailabilityCalculator` (authoritative
availability and downtime/restriction facts), `InventoryService` (ledger +
reservations availability), membership/skills/verified evidence/leave stores,
`NotificationService`, audit outbox, and `IJobQueue`/`JobRunner` background
processing.

**Gaps addressed:** no configurable versioned production routings; no
operating calendars/timezones/breaks/exception days or workcell capacity
profiles; no deterministic resource-constrained optimizer combining workcell
slots, qualified/available technicians, available equipment, cumulative
materials, holds and dependencies; no reproducible/auditable optimization-run
history with background execution and cancellation; no proposal review/
approval/stale-input detection/atomic publication/version superseding; no
material- and resource-aware what-if simulations; no validated/audited manual
proposal adjustments or bottleneck insights. Module 05 extends the existing
`scheduling` module and reuses owning services; no parallel task, inventory,
equipment, workforce or notification domain was created.

**Non-goals / boundaries:** no Module 06 workforce implementation (only
consumes existing technician/skill/leave facts read-only); no arbitrary LLM
dependency; no claim of proven optimality (the engine is a deterministic
heuristic); no inventory reservation from planning/simulation; no route-less
duplicate task tables; execution state stays owned by `ProductionService`;
legacy Phase-30 scheduling plans/pages/endpoints remain intact.

## 2. Architecture and domain ownership

- **New scheduling domain rows** (`src/DentalLab.Domain/Scheduling/ProductionOptimization.cs`):
  `ProductionRouting`, `ProductionRoutingVersion` (immutable operation JSON
  + snapshot hash, Draft/Published/Archived), `CaseRoutingSnapshot` (immutable
  per-case applied routing version), `TaskPlanningDetail` (scheduling metadata
  attached by `TaskId` to real production tasks; never changes task status),
  `ProductionCalendar`/`CalendarShift`/`CalendarException`, `ResourceUnavailability`,
  `WorkcellProfile`, `OptimizationRun` (immutable input JSON + SHA-256 hash,
  constraints/weights, result JSON, lifecycle, concurrency rowversion),
  `OptimizationSimulation` (scenario/input/result JSON), and
  `ProductionScheduleActivation` (one active run per org/branch scope; rowversion
  serializes concurrent publication).
- **Routing service** (`ProductionRoutingService`): validated/versioned
  templates (1–30 operations, dependency cycle detection, workcell/equipment/
  skill/item validation, unit consistency), publish archives previous published
  version, apply-to-accepted-case materializes real tasks through
  `ProductionService` + `TaskPlanningDetail` + dependencies + task material
  requirements; applying the same version reuses the snapshot, a different
  version is rejected (case routing snapshot is immutable); archived routings
  cannot be edited/applied/published.
- **Calendars/capacity/setup** (`ProductionPlanningSetupService`,
  `ProductionCalendarMath`): pure timezone-aware segment builder with shifts,
  optional breaks, Closed/Open/Custom exceptions, explicit 08:00–17:00 UTC
  weekday fallback warning; workcell profile capacity 1–20 parallel slots;
  manual resource unavailability validation/list/delete. Every write is
  permission-gated (`scheduling.manage`) and audited.
- **Deterministic optimizer** (`ProductionOptimizationEngine`, algorithm
  `priority-list-resource-constrained` version `prod-opt-v1`): priority-dispatch
  list scheduling with calendar-aware earliest feasible interval search.
  Policies: `DueDateFirst`, `PriorityFirst`, `Balanced`. Hard constraints
  enforced: open tasks of accepted cases only; finish-to-start dependencies;
  dependency-cycle detection/cascade; blocked/quality-hold exclusion; workcell
  active/branch/capacity slots; non-interruptible tasks must fit a single
  break-aware segment (interruptible may span breaks); supervisor/equipment
  availability + workcell link; equipment exclusive booking; technician active,
  branch, required-skill qualification, approved leave/manual unavailability,
  exclusive booking, load balancing and preferred-technician preference;
  cumulative material availability without reserving stock (units checked);
  planning horizon bound. Unscheduled tasks always carry a stable code
  (`dependency-blocked`, `dependency-cycle`, `quality-hold`, `task-blocked`,
  `equipment-unavailable`, `no-eligible-workcell`, `no-qualified-technician`,
  `technician-unavailable`, `material-shortage`, `material-unit-mismatch`,
  `material-unavailable`, `no-capacity`, `horizon-exceeded`) with an
  explanation and optional related resource id. Weighted soft objectives
  (`Lateness`, `MaxLateness`, `CompletionTime`, `WorkloadBalance`, `Disruption`,
  each 0–10) produce metrics/workload/capacity rows; every result carries the
  explicit optimality note that the heuristic is feasible with respect to
  enforced constraints but not proven mathematically optimal.
- **Run execution** (`ProductionOptimizationService`,
  `ProductionOptimizationExecutor`, `ProductionOptimizationJobHandler`):
  create-run builds a canonical snapshot (sorted tasks/dependencies/resources/
  calendars/materials), stores InputJson + hash, and enqueues the durable
  `production.optimization.run` job in the same unit of work
  (`CommitImmediately:false`). Idempotency key returns the existing run; the
  executor is idempotent/resumable, honours cancellation before/after compute,
  marks `Proposed` with a mirrored legacy `SchedulePlan`/`ScheduleVersion`/
  `ScheduleAllocation` (Draft) or `Failed` (`no-tasks`/`infeasible`/errors).
  Default horizon start rounds up to the next half-hour so proposals are not
  immediately in-past while reviewed.
- **Proposal lifecycle and publication:** Proposed → UnderReview → Approved/
  Rejected → Published (or Superseded/Cancelled/Failed). Manual move/reassign
  is allowed only on Proposed, reason 3–500 chars, validated with the same
  `ValidateAllocationPlacement` hard-constraint checks (horizon/past, calendar,
  workcell category/capacity, skills/branch/availability, equipment link,
  technician/equipment exclusivity, dependencies, cumulative materials);
  conflicts return `proposal.manual-conflict` with itemized explanation and a
  denied audit entry; success persists result + mirror + metrics and audits
  previous/new/user/timestamp/reason. Submit/approve/reject/publish enforce
  `scheduling.manage`/`scheduling.approve`/`scheduling.publish` + rowversion.
  Publish regenerates a live snapshot with the stored config/horizon and
  rejects (`proposal.stale`) when the hash changed; re-validates every
  allocation and cross-plan published overlaps (`proposal.invalid`); updates
  the activation pointer and supersedes the prior active Module-05 run/plan/
  version atomically (`production.publish-conflict` on concurrent publication/
  concurrency conflicts). Previous active schedule stays active until commit.
- **Simulations** (`ProductionSimulationService`): clones the baseline snapshot
  in memory, applies equipment/workcell downtime, technician absence, material
  availability overrides and/or virtual additional tasks (deterministic ids),
  runs the same engine and compares metrics/affected tasks/displaced titles/
  resource conflicts; persists history only (`OptimizationSimulation`), never
  mutates tasks, schedules, calendars, inventory or reservations.
- **Planning queries** (`ProductionPlanningQueryService`): live overview (KPI
  counts, active schedule counts, pending proposals, at-risk cases, capacity
  bars, bottleneck insights, recent changes), backlog with cumulative material
  readiness and resource requirements, resources (effective calendars, profile,
  equipment state/blocking reasons, technician skills/verified evidence/
  unavailability), capacity rows for workcells/technicians/equipment, and
  deterministic explainable bottleneck insights (`workcell-overload`,
  `workcell-high-utilization`, `scheduled-late-tasks`, `unscheduled-tasks`,
  `overdue-open-tasks`, `blocked-tasks`, `material-shortage`,
  `equipment-unavailable`, `missing-qualified-technician`,
  `unassigned-open-tasks`, `technician-utilization-gap`,
  `technician-availability-gap`, `cases-due-soon`, `no-active-schedule`).
  `HoldTaskAsync` delegates to `ProductionService.BlockTaskAsync` (owning
  lifecycle + skill/permission rules) and audits the planning hold.
- **Notifications:** new idempotent in-app event types
  `production-schedule-proposed/submitted/approved/rejected/published/superseded`
  (category `production`) created best-effort after committed business actions;
  notification failures never roll back publication.
- **Material availability seam:** `InventoryService.GetPlanningAvailabilityAsync`
  is read-only and reuses the ledger + active reservation + ineligible-stock
  rules without reserving stock.

## 3. API and routes

All routes are organization-scoped, JWT-authenticated and permission-hinted;
services enforce permissions, organization writability, branch and tenant
isolation (foreign ids return blind 404s). Unknown scheduling conflict codes
are mapped to HTTP 409 with the localized conflict title and stable machine
code (`proposal.stale`, `proposal.invalid`, `proposal.manual-conflict`,
`production.publish-conflict`, `routing.confirm-required`).

- Routings: `GET/POST /production/routings`, `GET /production/routings/{id}`,
  `PUT /production/routings/{id}/draft`, `POST .../publish`,
  `POST .../archive`, `GET .../versions/{versionId}`,
  `POST /production/cases/{caseId}/routing`.
- Calendars/capacity/unavailability: `GET/POST /production/calendars`,
  `GET/PUT /production/calendars/{id}`,
  `PUT /production/workcells/{id}/profile`,
  `GET/POST /production/unavailability`, `DELETE /production/unavailability/{id}`.
- Runs & lifecycle: `GET/POST /production/optimization-runs`,
  `GET /production/optimization-runs/{id}`, `.../result`, `.../cancel`,
  `.../submit`, `.../approve`, `.../reject`, `.../publish`.
- Schedule review/manual: `GET /production/schedules/proposals/{runId}`,
  `POST .../allocations/{taskId}/move`, `.../reassign`,
  `POST /production/planning/tasks/{taskId}/hold` (`tasks.update`).
- Simulations: `POST/GET /production/simulations`,
  `GET /production/simulations/{id}`, `.../result`.
- Planning reads: `GET /production/planning/{overview,backlog,resources,capacity,insights}`.

## 4. Frontend UX and localization

New lazy route `/org/:orgId/production-planning` (`ProductionOptimizationPage`)
with five responsive tabs:

1. **Overview:** active schedule banner/actions, KPI tiles, bottleneck insights
   with severity/evidence/affected cases/suggested action, utilization bars,
   at-risk cases, blocked previews, recent changes.
2. **Backlog:** live search/status/priority/material filters, responsive
   desktop table + mobile cards, required resources and material shortage
   chips, delegated Hold dialog with reason validation.
3. **Optimize & review:** optimization form (horizon, default duration,
   policy, weights, optional start), run history with polling for background
   status, metrics cards, heuristic note, desktop workcell timeline board +
   responsive allocation cards with execution-state overlay and explanation
   details, unscheduled explanations, proposal actions (submit/approve/reject/
   publish/cancel with decision note), validated Move/Reassign dialogs with
   explained conflicts, prior versions.
4. **What-if:** scenario builder for additional urgent case, equipment
   downtime, technician absence, demand increase, material shortage and custom
   changes (resource pickers, material shortages, virtual task rows), baseline
   selection, comparison metrics/table, affected tasks, conflicts, displaced
   tasks and history.
5. **Resources & setup:** capacity utilization cards, workcell profile edit
   dialog, equipment/technician availability with blocking/unavailability
   reasons and verified skill evidence, operating calendar create/edit dialog,
   manual unavailability create/delete, routing list/details/create (operations
   with workcell/equipment/skill/priority/predecessors), publish/archive and
   apply-to-case form.

Navigation entry `productionPlanning` (production group, icon, landing
metadata, `scheduling.read` visibility) plus visible links from Scheduling and
Production Control pages. All copy uses the new satellite
`productionOptimizationStrings.ts` (440 keys × fa/en/ar/de/ru, merged into
`strings.ts`); RTL/LTR follows the existing language provider; forms use
logical properties, 44px min targets, aria-invalid/describedby, role=alert/
status; axe/wcag2a+aa clean and zero horizontal overflow at 1280×800 and
390×844 across all five locales and tabs. Known conflict errors show localized
heading plus the server-authored constraint sentence; generic API errors use
the shared localized error interpreter.

## 5. Security, concurrency, audit and observability

- Permissions: `scheduling.read` for reads, `scheduling.manage` for run
  requests/cancel/submit/manual adjustments/routing/calendar/capacity/
  unavailability/simulations, `scheduling.approve` for approve/reject,
  `scheduling.publish` for publish, `tasks.update` for delegated hold plus
  existing `cases.read`/`tasks.create`/`tasks.update` required to apply routing.
  Branch-scoped members resolve/default to their branch; other-branch/tenant
  resource ids return not-found; org suspension blocks writes.
- Optimistic concurrency: rowversion checks on run decisions/publish/manual
  changes; `ProductionScheduleActivations` PK + rowversion serializes
  concurrent publication; concurrent publish of the same approved proposal
  yields exactly one success and one conflict, with one published run/plan.
- Audit actions: routing created/draft-updated/published/archived/applied,
  calendar created/updated, profile updated, unavailability created/removed,
  optimization requested/completed/failed/cancelled/publish-rejected/published,
  schedule superseded, manual-moved/reassigned (+rejected denied with reason),
  planning task-held, simulation completed; manual move detail includes
  previous/new workcell/start/technician/equipment, actor membership, timestamp
  and reason; audit outbox drains to immutable audit events.
- Simulations and planning never mutate task status, schedules, equipment or
  inventory; material planning never creates reservations.
- Job handler opens explicit tenant scope; job payload carries run id; run +
  job row commit atomically; duplicate/idempotent execution leaves a single
  proposal; cancellation is honoured before and after compute.

## 6. Verification evidence (all executed 2026-12-18)

- **Unit tests:** `dotnet test tests/DentalLab.UnitTests` → **911/911 passed**
  (includes 20 new tests in `AdvancedProductionOptimizationUnitTests` covering
  calendar segments/breaks/exceptions/timezone resolution/fallback, break-aware
  vs interruptible placement, closed/custom days, dependencies/cycles/blocked
  cascade, capacity slots, policies/determinism, equipment availability/link/
  exclusivity, technician qualification/absence/skill/preferred choice,
  cumulative materials/units/inactive, horizon overflow, metrics/weighted cost,
  parameter validation, placement validation conflicts (overlap/past/calendar/
  inactive/equipment/technician/material/dependency), recalculation and
  utilization).
- **Targeted integration (real SQL Server test DB, service + API host):**
  `dotnet test tests/DentalLab.IntegrationTests --filter
  "FullyQualifiedName~ProductionOptimizationTests|FullyQualifiedName~ProductionOptimizationApiTests|FullyQualifiedName~SchedulingTests|FullyQualifiedName~ProductionTests|FullyQualifiedName~ProductionControlTests|FullyQualifiedName~ProductionMaterialReadinessTests"`
  → **44/44 passed**: 7 Scenario A–F tests
  (`ScenarioA_Route_Optimize_Review_Publish_Supersede_And_Planning_Queries`,
  `ScenarioB_EquipmentDowntime_Simulation_And_Replan_Preserve_Active_Until_Publish`,
  `ScenarioC_TechnicianAbsence_Simulation_And_Leave_Replan`,
  `ScenarioD_MaterialShortage_Simulation_And_Actual_Shortage_Without_Reservation`,
  `ScenarioE_Concurrent_Publication_Is_Serialized_Single_Active_Schedule`,
  `ScenarioF_Manual_Adjustments_Are_Validated_Audited_And_Permission_Gated`,
  `Routing_Versions_Are_Immutable_And_Calendars_Profiles_Unavailability_Validate`),
  2 API security/contract tests (anonymous 401 on all new route groups,
  owner planning reads, invalid calendar 422, queued run -> executor -> Failed
  no-tasks contract) and 35 existing Scheduling/Production/ProductionControl/
  MaterialReadiness tests (no regressions).
- **Frontend verify:** `cmd /c "npm run verify"` in `frontend/` → exit 0:
  encoding check **2010 text files valid UTF-8, 0 problems**; i18n base 5296 +
  assistants ×5 **0 problems**; satellite parity **0 problems**; TypeScript
  typecheck clean; Vitest **498/498 passed across 39 files** (includes 6 new
  optimization UI helper tests); Vite production build succeeded.
- **Live Playwright + axe (real dev API on 5199 + Vite 5173, real dev SQL
  fixture with 3 workcells, 4 equipment, 3 skilled technicians + verified
  evidence, 1 calendar, 2 inventory items, 3 accepted fixture cases, 10 routing/
  manual tasks plus existing dev cases, capacity/skills/equipment links):**
  - Functional flow: **18/18 steps passed** — initial overview; create run
    (background queue -> Proposed, 8 scheduled/4 unscheduled with localized
    explanations), valid manual move/lock + audit, invalid reassign (409
    `proposal.manual-conflict` skill explanation shown), valid reassign,
    submit -> approve -> publish, second run publish superseding first with
    prior versions, equipment downtime simulation, material shortage
    simulation, additional urgent case simulation with virtual task, backlog
    search + delegated Hold, workcell profile capacity update, calendar edit,
    routing create + publish + apply-to-case, and published overview with
    bottleneck insights. Expected 409 network entries only; no page errors.
  - Locale/responsive matrix: **50/50 checks clean** = 5 locales (fa/en/ar/de/ru)
    × 2 viewports (desktop 1280×800, mobile 390×844) × 5 tabs: correct
    translated h1 and RTL/LTR direction, **0 axe wcag2a+wcag2aa violations
    (serious or any severity), 0 horizontal overflow, 0 sub-44px interactive
    targets, 0 raw i18n keys, 0 page errors**. Screenshots and JSON/HTML logs
    were captured locally in the temp verification folder.
- **Performance benchmark (live API, same fixture, 12 scheduled/4 unscheduled
  tasks):** planning endpoints avg 27–31 ms / p95 34–35 ms over 5 samples each
  (overview 31, backlog 31, resources 29, capacity 27, insights 29); run-create
  request 36 ms (7-day DueDateFirst) and 29 ms (31-day Balanced); engine
  durationMs 2 ms / 3 ms; background queue end-to-end 853 ms / 2213 ms
  (includes the dev job-poll interval). The optimizer remains a deterministic
  heuristic; these numbers measure latency, not optimality.
- **Migration:** `dotnet run --project src/DentalLab.Api -- --migrate` in
  Development applied `20261218023359_M142_AdvancedProductionOptimization` to
  `Morvariz_Platform_Dev`; tests auto-migrate `DentalLabOs_Test`. Migration
  creates 12 tables and indexes in the existing `scheduling` schema (no
  duplicate schema), with fail-closed query filters for all new entities.
- **ArchitectureTests:** 25/31 passed; the 6 failures are the pre-existing
  baseline failures outside Module 05 (documented since Module 04), unchanged
  by this module.

## 7. Boundaries and non-blocking notes

- The optimizer is a deterministic heuristic (no branch-and-bound/ILP proof);
  UI and API metrics always carry the "not proven optimal" note.
- Pinned/locked allocations are not carried from the active schedule into new
  optimization runs in v1 (legacy Phase-30 pins remain on the legacy engine);
  locks are applied to proposed allocations manually and validated.
- Simulations cover one scenario type per request (possibly multiple changes
  within Custom/equipment/workcell/absence/shortage/additional-task inputs);
  they do not mutate live state and persist only history rows.
- Frontend routing editor supports creating a single-operation-set draft with
  workcell/equipment/skill/priority/predecessors; material requirement editing
  on routing create is available via the API contract (UI material rows omitted
  to keep the admin form bounded); draft editing UI is not exposed (API does
  support draft updates); routing operations display published/draft details,
  publish and archive.
- Frontend calendar dialog edits one weekly shift window per selected day (no
  per-day windows or exception editing in the UI; API supports both and
  preserves existing exceptions on edit). Manual unavailability UI supports
  create/list/delete; date/time uses the shared DateTimeInput.
- `/org/:orgId/production-planning` links back to legacy `/scheduling`; no
  legacy scheduling endpoints/pages were removed or altered except an added
  link.
- Module 06 (Workforce & Skills Management) was not started; only existing
  read-only technician/skill/leave facts are consumed.

## 8. Files added/changed

- Domain: `src/DentalLab.Domain/Scheduling/ProductionOptimization.cs` (new).
- Application: `Scheduling/ProductionOptimizationContracts.cs`,
  `ProductionCalendarMath.cs`, `ProductionOptimizationEngine.cs`,
  `ProductionOptimizationService.cs`, `ProductionOptimizationExecutor.cs`,
  `ProductionSimulationService.cs`, `ProductionPlanningQueryService.cs`,
  `ProductionPlanningSetupService.cs`, `ProductionRoutingService.cs`,
  `ProductionPlanningSnapshotBuilder.cs`, `Ports/IProductionOptimizationStore.cs`
  (all new); `Inventory/InventoryService.cs` + `InventoryDetails.cs`
  (read-only `GetPlanningAvailabilityAsync`), `Notifications/NotificationService.cs`
  (new event types), `Scheduling` satellite/draft wiring.
- Infrastructure: `Persistence/Configurations/ProductionOptimizationConfigurations.cs`,
  `Persistence/OperationsDbContext.cs`,
  `Persistence/Migrations/20261218023359_M142_AdvancedProductionOptimization*.cs`,
  `Persistence/Migrations/OperationsDbContextModelSnapshot.cs`,
  `Scheduling/EfProductionOptimizationStore.cs`,
  `Scheduling/ProductionOptimizationJobHandler.cs`, `DependencyInjection.cs`.
- API: `Endpoints/ProductionOptimizationEndpoints.cs`, `Program.cs` mapping,
  `Errors/ProblemFactory.cs`, `Localization/ErrorTitles.cs`.
- Frontend: `components/optimization/{optimizationTypes.ts,optimizationUi.ts,optimizationBits.tsx,OverviewTab.tsx,BacklogTab.tsx,OptimizeTab.tsx,SimulationsTab.tsx,ResourcesTab.tsx,optimization.test.ts}`,
  `pages/ProductionOptimization.tsx`, `i18n/productionOptimizationStrings.ts`,
  `i18n/strings.ts` merge, `App.tsx` route, `components/layout.tsx` nav,
  `components/navMeta.ts`, links in `pages/Scheduling.tsx` and
  `pages/ProductionControl.tsx`.
- Tests: `tests/DentalLab.UnitTests/AdvancedProductionOptimizationUnitTests.cs`,
  `tests/DentalLab.IntegrationTests/ProductionOptimizationTests.cs`,
  `tests/DentalLab.IntegrationTests/ProductionOptimizationApiTests.cs`.
- Docs: this file and `docs/product-expansion/implementation-status.md`.
