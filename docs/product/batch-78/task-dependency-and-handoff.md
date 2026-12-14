# Batch78 — Dependencies, Handoff & Execution (Tracks 3 + 6)

## Dependencies (Track 3)

1. **Board blocked-by expansion** (`WaitingOn`, see planning-center doc):
   the first dependency visualization outside CaseDetail; lazy, read-only,
   actual statuses.
2. **CaseDetail dependency panel kept and linked**: task rows already show
   the edge list with statuses; board/job-pack link to `#task-<id>`
   anchors so the handoff lands on the exact row.
3. **No visualization invents edges**: add/remove stay exclusively in the
   CaseDetail authorized forms (server cycle/duplicate/same-case guards
   untouched).

## Execution workspace (Track 6)

4. **Technician skill context**: `MineView` rows now name the required
   skill gate (one lookup, not per-row queries), so a technician sees *why*
   a Start may be refused before trying it.
5. **Task deep links from Workbench**: task/rework bucket rows link to
   `cases/<id>#task-<itemId>` (production context) instead of the bare
   case; other kinds unchanged.
6. **409 behavior preserved**: board Start still refreshes + explains on
   conflict (verified by existing `TaskStartHttpConflictTests` + real
   board spec, rerun Phase 10). No silent retries added anywhere.
7. **Mobile**: WaitingOn/age/skill additions follow card patterns
   (44px targets, wrapping flex); mobile board/production specs cover
   regressions.

## Files

- frontend/src/pages/Production.tsx, frontend/src/pages/Workbench.tsx.
