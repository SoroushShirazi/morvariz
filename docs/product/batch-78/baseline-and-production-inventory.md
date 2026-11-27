# Batch78 — Baseline & Production Inventory (Phase 0)

## Batch77 reconciliation (actual repo state)

`docs/product/batch-77/` exists (15 files incl. MASTER report): 25
improvements delivered — materials command center, item sort/detail,
movement `reservationId` filter + trace dialog + item filter + CSV,
procurement `itemId` order filter + URL-persisted supQ/reqStatus/ordStatus,
reports counts + drills, palette stock/supplier groups. Backend 506/506,
mocked 49/49, real inventory/procurement/paging/reports green (desktop +
mobile). Preserved untouched. Available to Production: reservations and
movements filterable by `caseId`/`taskId`; items searchable; orders
filterable by `itemId` (no case link on procurement records).

## Starting state

HEAD `bacb410` (detached), ~228 dirty entries. Only foreign `:5173`
(PID 17168, calm-wolf) occupied. No Batch78 code yet.

## Production domain (verified, not assumed)

- `ProductionTask`: Open/InProgress/Blocked/Completed/Cancelled; kind
  Standard/Rework; triage-only priority; assignee + optional RequiredSkill;
  single `DueDate?` (no scheduled date, no OpKey); StatusNote; RowVersion
  409 concurrency; subtasks single-level via ParentTaskId; checklist gates
  completion; comments append-only (case-linked attachments only).
- Dependencies: user-declared edges, same case+org, cycle-rejected, gate
  start/complete; removed explicitly only.
- Design approval: immutable version-bound rows + explicit separate pin
  (newest NEVER substitutes the pinned version).
- QC: append-only inspections; rework idempotent per failed inspection.
- Cross-links that exist: movements/reservations → case/task (validated,
  terminal-task rejected); comments → case-linked assets; tasks → case.
- Verified absent: task↔equipment FK (zero hits), procurement↔case link,
  task history table (CaseEvents instead), scheduled dates, capacity/SLA.

## Gaps Batch78 will address

1. No planning center overview beyond curated tabs (board stage filter not
   URL-persisted; no priority filter on board).
2. No undated-task queue (server has no `undatedOnly` filter).
3. No blocked-by explanation on board cards (deps only on CaseDetail).
4. No assembled Job Pack (info scattered across CaseDetail sections).
5. No rule-backed readiness summary.
6. No WIP aging display (timestamps exist, unused presentationally).
7. Queue tasks tab has no CSV export.
8. Reports has no rework-workload cell.
9. Mine rows lack skill/due context for technicians.
10. No print-friendly production handoff artifact.
