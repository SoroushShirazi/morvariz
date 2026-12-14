# Batch78 — WIP, Bottleneck & Traceability (Tracks 8–9)

## Bottleneck/WIP (Track 8)

1. **Stage-age badges** make WIP aging visible on every board card
   (explicit whole-days definition, recorded timestamps only, no SLA).
2. **Undated queue** added as a fifth planning lens beside overdue/today/
   week/upcoming (honest hint, drill link).
3. **Reports rework-workload cell**: Open/InProgress rework exact totals
   with drills to the filtered production board.
4. **Caps disclosed**: workload 200-window via `workloadNote`; Queue task
   export capped at 200 (hint + filename); Job Pack files/timeline caps
   disclosed inline. No partial-data-as-complete claims.

## Traceability (Track 9)

5. **Job Pack timeline**: newest-20 `CaseEvent` rows (cap disclosed),
   each with action/reason/timestamp from the actual
   `GET /cases/{id}/events` payload; full history stays on the case.
6. **Source navigation**: tasks → `#task-` anchors; design → approvals
   anchor + Studio; materials → catalog items; QC → production section.
   Every indicator navigates to its source record.
7. **Historical integrity**: audit/QC append-only stores untouched; no
   event is rewritten or fabricated for display.

## Files

- Production.tsx (age, undated), Reports.tsx (rework cell),
  Queue.tsx (CSV), JobPack.tsx (timeline), Workbench.tsx (anchors).
