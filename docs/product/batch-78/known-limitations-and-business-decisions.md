# Batch78 — Known Limitations & Business Decisions

## Deliberately not built (missing domain contracts)

- **D1 — Equipment↔task linkage**: zero FKs exist. Needed: equipment
  reference model on tasks/cases before any machine context, maintenance
  tie-in, or capacity display.
- **D2 — Procurement-by-case**: requests carry itemId only. Needed:
  case-link model before procurement appears in the Job Pack.
- **D3 — Scheduling semantics**: only `DueDate?` exists. Needed:
  scheduled-date, capacity, shift, and SLA definitions before calendars,
  conflicts, or forecasts.
- **D4 — Job Pack PDF**: no suitable PDF helper (invoice helper must not
  be forked). Print view ships; PDF needs a dedicated export design.
- **D5 — Universal readiness rules**: no rule mandates materials per
  case type. Needed: per-workflow prerequisite definitions.
- **D6 — Notification fan-out**: no new recipient rules defined; existing
  assignment/QC/rework notifications kept as-is.
- **D7 — Saved-view undated flag**: server `TaskSavedView` has no undated
  field; applying a view resets the local flag (documented in UI-adjacent
  behavior, same as priority/sort reset).

## Accepted limitations

- Job Pack files display capped at 20, timeline at newest 20 (disclosed).
- Queue export 200-row cap (disclosed); workload 200-window (pre-existing
  disclosure).
- Age badges are stage-tenure, not priority/SLA signals.
- Full 47-spec E2E gate not run (scoped production verification instead).

## Pre-existing issues (not introduced)

- tasks-triage sort-read race — hardened test-side.
- Foreign `:5173` occupant; pre-existing untracked migration — untouched.
