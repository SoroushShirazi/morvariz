# Batch78 — Existing Production Architecture (discovery record)

Source: read-only subagent maps + direct verification during implementation.
All facts below were confirmed in code, not assumed.

## Backend (`src/DentalLab.Application/Cases/ProductionService.cs` + stores)

- `ProductionTask`: Open/InProgress/Blocked/Completed/Cancelled, kind
  Standard/Rework, triage-only priority, assignee, optional RequiredSkill,
  single `DueDate?`, StatusNote, RowVersion. No scheduled date, no OpKey.
- Transitions: create (Accepted case only), start (Open + assignee +
  deps complete), block/unblock (reason required), complete (note + no
  open checklist + deps complete + no open subtasks), cancel (Open|Blocked,
  `tasks.cancel`), reassign (`tasks.assign`), bulk (cap 50, per-record
  results). 409 on RowVersion conflict; exactly-one-winner proven.
- Dependencies: same-case, no self/dup/cycle, gate start+complete.
- Checklist gates completion; comments append-only (case-linked assets).
- Design approvals immutable + explicit pin (REQ-DSN-01/03); QC
  append-only; rework idempotent per failed inspection.
- Queries: `SearchTasksAsync` (case/assignee/status/kind/overdue/priority/
  sort + **Batch78 `undatedOnly`**), blind-404 cross-org, suspended-guard.
- No task↔equipment FK; no procurement↔case link; history = CaseEvents.

## Frontend

- `Production.tsx`: board (4 status columns, 25/col) / mine / deadlines /
  workload; `Queue.tsx`: exhaustive server-filtered lists + bulk + saved
  views; `Workbench.tsx`: recipient-pinned buckets; `CaseDetail.tsx`:
  production section (tasks, deps, checklist, comments, subtasks, QC,
  approvals, files); `Home.tsx`: ops KPIs + team workload; `Reports.tsx`:
  task/case StatusCounts.
- `GET /cases/{id}/events` exists (timeline source).

## Batch78 backend delta

`undatedOnly` predicate: port → store → service → both task endpoints.
Additive, no migration. Tests in `Batch78ProductionTests`.
