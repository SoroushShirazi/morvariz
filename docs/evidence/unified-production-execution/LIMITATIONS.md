# Phase 34 — Limitations

Phase 34 is an operational **readiness/workbench foundation**, not a complete
execution control system.

## Missing upstream capabilities

- **Phase 31 Traveler absent**: no release, instruction version, attempts,
  pause/resume, handoff or rework. Execution readiness is Unknown.
- **Material requirements are task-level only**: no BOM explosion, operation-level
  quantity, substitution model or automatic reservation/issue action from Phase 34.
- Scheduling allocates tasks to workcells, not operations/equipment.
- No planned operation durations beyond the scheduler's explicit plan assumption.
- No equipment actual-use interval or operation-attempt usage ledger.
- No report of a resource conflict back to Phase 30.
- No event/outbox integration for readiness changes.

## Not implemented in Phase 34

- No execution commands (start/pause/resume/complete) and no duplicate Traveler.
- No material reservation/issue/consumption command from the workbench.
- No equipment assignment/restriction command.
- No lot selection or substitution workflow in Phase 34; Inventory remains the
  authority for lot eligibility and reservation creation.
- No quality release command.
- No persisted readiness snapshots, coordination aggregate, exception entity or
  timeline projection.
- No notification dispatch for blockers/readiness changes.
- No scheduling reschedule request.
- No durable process manager; live evaluation was chosen to avoid stale state.
- No concurrency/contention test; readiness is read-only and has no command to
  race.
- No performance benchmark; queue is bounded to 100 tasks and exceptions to 100.

## Data limitations

- Readiness is point-in-time and may become stale immediately after evaluation.
- A missing source is Unknown, not success.
- Material/traveler dimensions must not be presented as green.
- Actual material movement display depends on an operation's `MovementId`; a
  reservation or issue without that link is not shown as consumption.
- Planned schedule values are not actual production timestamps.
- Equipment eligibility is data-derived eligibility, not a certification or
  telemetry claim.
- No OEE, throughput, utilization or predictive metric is calculated.
- No Persian/Arabic-specific screenshot of a Ready task is possible because
  execution/material sources are absent; RTL preparation/workbench is verified.
