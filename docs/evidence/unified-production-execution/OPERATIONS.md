# Phase 34 — Operations

## Supervisor / planner

1. Open **Production Execution** from the production navigation group.
2. Review **Overview** counts: Ready, Ready with warnings, Blocked, Unknown,
   In progress and current blockers.
3. Open **Blockers** to see each blocking/unknown dimension with source domain,
   source record and required action.
4. Open a task to review the workspace. Use **Preparation readiness** for
   schedule/dependency/quality/equipment preparation and **Execution readiness**
   only when Traveler and material requirement sources are available.
5. Use **Re-evaluate** to re-read all source facts. A readiness result is never
   cached by Phase 34.
6. Follow the source link/action:
   - Scheduling conflict → Production Scheduling.
   - Equipment restriction/calibration → Equipment.
   - Quality hold → Quality Management.
   - Material source gap → define an authoritative material requirement source.
   - Traveler gap → define Phase 31.
7. Do not treat resolving one blocker as automatic readiness; the page shows all
   current blockers.

## Material preparation

1. Record the planned requirement on the task through `POST /api/v1/tasks/{taskId}/materials`
   (item, quantity, unit, `Any` or `EligibleLot`). This is a production planning
   fact, not a reservation.
2. Open the workspace material panel. It shows required quantity, authoritative
   Inventory available quantity, task reservations, issued remaining quantity,
   eligible lot count and the exact reservation/issue identities.
3. If the coverage is `Shortage`, create or adjust stock, reserve, and issue
   through Inventory (the existing Inventory Center). Phase 34 does not post
   stock.
4. Re-evaluate readiness. A shortage is Blocked; a missing requirement is
   Unknown in Execution. Do not start work on unverified material.

## Operator

1. Open **My work** for assigned tasks (or **All work** when authorized).
2. Open a task. Review readiness dimensions, dependencies, schedule, operations
   and quality.
3. Use the existing case/production screens for authorized source actions.
   Phase 34 does not start, pause or complete work.
4. Material actuals appear only when an existing operation references an
   inventory movement.

## Quality

- Quality holds block readiness automatically.
- Release/approval remains in Quality Management.
- Phase 34 cannot clear a hold.

## Equipment

- Eligibility is evaluated through Phase 32 for the pending operation's recorded
  equipment and operation code.
- No equipment is shown as "used" merely because it is assigned.
- Actual equipment references come from recorded operations only.

## Missing-source behavior

- Preparation: Traveler/material are **NotApplicable** with warnings.
- Execution: Traveler/material are **Unknown**; execution readiness stays
  Unknown. This is deliberate and must not be overridden.

## Integration diagnostics

A source dimension may be Unknown due to unavailable permission or missing source
data. The workspace identifies the domain and required action. No hidden retry or
fabricated success is performed.
