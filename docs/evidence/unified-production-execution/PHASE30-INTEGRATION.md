# Phase 30 — Scheduling integration

Status: **operational and tested (read-only).**

Phase 34 added `ISchedulingStore.FindCurrentAllocationForTaskAsync`, which returns
the allocation on a plan's current version only when:

- plan status is `Published` or `Active`,
- version status is `Published`,
- the allocation references the requested task,
- the task's case is resolved from Production.

## Operational behavior

- Schedule dimension = Pass when the current published allocation matches the
  task/case.
- Absent allocation = Warning in Preparation, Blocked in Execution.
- Allocation window elapsed = Warning with "revalidate schedule" action.
- Wrong case reference = Blocked.
- Workcell is checked through the Enterprise workcell registry (active and
  branch-compatible).

## Ownership

Phase 34 never creates, edits, cancels, publishes or reassigns an allocation.
There is no reschedule command. Plan-versus-actual values remain separate:
planned start/end/workcell come from Scheduling; actual production starts remain
in Production/Traveler records.

## Not implemented

- No conflict report back to Phase 30 from a readiness command.
- No event subscription to schedule publications; readiness is evaluated live.
- No operation-level allocation because Phase 30 currently allocates tasks to
  workcells only.
