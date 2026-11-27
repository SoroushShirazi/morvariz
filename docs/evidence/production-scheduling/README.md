# Phase 30 — Intelligent Production Scheduling evidence

Runtime evidence: isolated API (`127.0.0.1:5311`), Vite (`:5312`), database
`DentalLabOs_Test_Mp26` (M106). Synthetic organization only. Optimizer runs
synchronously on the request thread (bounded, 500 tasks).

## Verified domain (source of truth)

| Concept | Reality | Used for |
|---|---|---|
| Case | `Accepted` lifecycle, `DueDate`, `BranchId` | eligibility, branch scope, fallback due date |
| Production task | `Open/InProgress/Blocked/Completed/Cancelled`, due date, priority, kind, assignment, timestamps | scheduling grain |
| Task dependency | `TaskDependency` (same case/org) | finish-to-start precedence |
| Quality hold | active hold on case or task | hard exclusion |
| Workcell | named production grouping, optional branch, active flag | capacity-1 resource |
| Equipment | status + workcell links exist | **not yet used** (no capability mapping) |
| Skills | `RequiredSkillId` on tasks + membership grants | **not yet used** (no availability model) |
| Calendars/shifts | none | plan-defined working window/days only |

There is **no route/operation-definition entity**; `ProductionOperation` is a
recorded execution step with free-text type and no planned duration. Therefore
planning grain is the production task and durations are an explicit planner
assumption (`assumptionMinutes`, provenance `plan-assumption`). No standard
duration, capacity, material, or route was invented.

## Algorithm

`finite-capacity-list-v1` — deterministic list scheduling:

1. Eligible tasks = open/in-progress tasks on accepted cases in scope, minus
   task/case quality holds (hard exclusion).
2. Topological order by dependency; ready tasks ordered by due date (nulls
   last), priority, creation.
3. Each task placed at the earliest feasible start inside the plan working
   window on the workcell with the earliest finish; capacity 1 per workcell.
4. Locked allocations from the previous draft are pinned and consume capacity.
5. Unscheduled reasons: `quality-hold`, `dependency-blocked`,
   `dependency-cycle`, `dependency-unscheduled`, `no-resource`.
6. Status: `Feasible` (all placed), `PartiallyFeasible` (some), `Infeasible`
   (none). **No optimality claim.** Metrics: total tardiness, span.

Boundaries: 500 tasks; calendar step guard 4000; invalid calendar falls back to
Mon–Fri 08:00–17:00 with a warning; zero/negative minutes yield a 1-minute
minimum interval.

## Screenshots

| File | Shows |
|---|---|
| `sched-workbench-en.png` | Header, toolbar, workcell timeline bars, unscheduled hold, scenario, variance |
| `sched-scenario-en.png` | Scenario comparison result |
| `sched-published-en.png` | Published plan state |
| `sched-mobile-en.png` | 390×844 layout |
| `sched-rtl-fa.png` | Persian RTL |

## Test evidence

- Unit: **399 passed** (8 scheduler tests: serialization, parallel capacity,
  precedence, hold propagation, no-resource infeasibility, weekend spill,
  invalid calendar fallback, pin, zero-duration minimum).
- Integration: **692 passed** total; 3 scheduling tests: capacity + lock +
  re-optimize pin; quality hold blocks publish and produces `Infeasible`;
  tenant/branch isolation.
- Browser: 1 E2E (plan → optimize → lock → scenario → submit → approve →
  publish → mobile → RTL), plus TypeScript/build clean.

## Scenario classification (actual domain)

Supported & tested: finite capacity; sequential dependencies; quality hold;
locked allocation stability; invalid duration assumption (rejected by API);
missing workcell (infeasible `no-resource`); stale publication (task no longer
eligible / held); tenant isolation; branch isolation; approval/publish
governance; scenario isolation.

Supported & verified in code only: manual move validation (overlap,
predecessor, window); lock/unlock; supersession of previous published versions;
variance rows from actual timestamps.

Not applicable (no source model): production routes and alternative routes;
versioned route snapshots; parallel operations and joins; rework/remake routes;
operation-level durations; skills/operator assignment; equipment capability and
maintenance windows; material requirements/reservations; supplier lead times;
branch transfers; changeovers/batching.

Deferred by design: drag-and-drop workbench, undo/redo, persistent optimization
jobs/cancellation/worker recovery, shift/holiday/DST calendars, multi-branch
shared resources, export, scenario library persistence.

**Consequence:** the system is an honest finite-capacity task scheduler with an
explicit duration assumption; it is not a full Phase 30 enterprise optimizer.
