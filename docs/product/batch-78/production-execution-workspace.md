# Batch78 — Production Execution Workspace (Track 6)

## Improvements

1. **Technician skill context**: `MineView` rows name the required skill
   gate (single `/skills` lookup shared across rows), so a technician sees
   *why* a Start may be refused before attempting it.
2. **Workbench task deep links**: task/rework bucket rows link to
   `cases/<id>#task-<itemId>` (production context) instead of the bare
   case; ticket/case/review rows unchanged.
3. **409 behavior preserved**: board Start refreshes + explains on
   conflict (existing `TaskStartHttpConflictTests` + real board spec rerun
   in Phase 10). No silent retries, no double submits.
4. **Mobile execution**: WaitingOn/age/skill additions follow card
   patterns (44px targets, wrapping flex); mobile board/production specs
   cover regressions.

## Not built

No new task transitions; no chat system; no staff-note exposure changes;
no finance/customer data on technician surfaces (Job Pack and rows show
operational data only).

## Files

- frontend/src/pages/Production.tsx (TaskRow skillName, MineView skills),
  frontend/src/pages/Workbench.tsx (anchor links).
