# Batch78 — Reporting, Mobile & Workbench (Track 10)

## Reporting

1. **Rework workload cell** (`Reports.tsx`): exact server totals for all /
   Open / InProgress rework tasks, drilling to `production?tab=board&
   kind=Rework`. Same `StatusCounts` pattern (pageSize=1) as Batch77
   procurement cells; permission-denied degrades to `—`.
2. **Queue tasks CSV export**: preserves active task filters, 200-row cap
   disclosed via `exportCappedHint`, shared guarded `downloadCsvFile`.
   No patient/customer data in columns (title/case/status/priority/
   assignee/due only).

## Workbench

3. **Task/rework deep links** to `#task-` anchors (production context).
   No new Workbench kinds, no duplicated persisted items; ownership and
   recipient rules unchanged.

## Notifications

4. No new notification rules added: assignment/QC-fail/rework events
   already notify the right recipients (Batch68, verified kept). Adding
   fan-out without a defined recipient rule would violate the batch
   contract — documented, not built.

## Mobile

5. All new UI follows Batch76 patterns: card grids, bottom-sheet-safe
   dialogs (trace-style expansion), 44px targets, wrapping flex rows,
   `max-h` scroll regions. Real mobile specs (board, queue, workbench,
   production journeys) in the Phase 10 gate.
