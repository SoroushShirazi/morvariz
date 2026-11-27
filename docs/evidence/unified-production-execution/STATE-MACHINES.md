# Phase 34 — State machines

Phase 34 does not own the production task, operation, reservation, inventory,
equipment or quality state machines. It evaluates them.

## Readiness assessment

```
not-evaluated ──request──► evaluated
                           ├── Ready
                           ├── ReadyWithWarnings
                           ├── Blocked
                           └── Unknown
evaluated ──source change / explicit re-evaluate──► evaluated (new timestamp)
```

Readiness is point-in-time. No readiness state is persisted or promoted into a
source-domain state.

## Source-domain transitions that affect readiness

| Domain | Transition | Readiness effect |
|---|---|---|
| Case | accept/complete/cancel | production identity dimension |
| ProductionTask | Open/InProgress/Blocked/Completed/Cancelled | production/operator |
| TaskDependency | predecessor completed/cancelled | dependencies |
| Scheduling | publish/supersede/cancel allocation | schedule |
| Phase 32 | restriction applied/released, calibration reviewed, downtime, workcell | equipment/workcell |
| Phase 33 | stock/lot/reservation/issue changes | materials Pass/Blocked/Unknown |
| Quality | hold applied/released, inspection recorded | quality |
| Identity | assignment/skill grant revoked | operator/qualification |

Source transitions remain owned by their modules; Phase 34 never executes them.

## Exception projection

```
open task + source facts ──evaluate──► Blocked/Unknown dimensions
                                      └──► exception row (read model)
```

There is no `resolved` state owned by Phase 34. A blocker disappears only when
the source fact that caused it changes and a new evaluation confirms the change.

## Material coverage (Phase 34 read model)

```
NoActiveRequirement ──record requirement──► Evaluating
Evaluating ──all requirements covered──► Covered
Evaluating ──stock/reservation/issue coverage below required──► Shortage
Evaluating ──EligibleLot policy, no accepted/unexpired/unblocked lot──► NoEligibleLot
Evaluating ──item missing or unit mismatch──► BlockedData
Covered ──stock/lot/reservation changes──► re-evaluate
```

`Covered` is not a reservation or issue. Reservations and issues remain
Inventory-owned and are shown separately. Cancelling a requirement removes it
from active readiness but preserves the row and reason.

## Integration processing

Not implemented: event consumers, outbox projections, durable process steps.
No fake event state machine was created.
