# Batch78 — Calendar & Workload (Track 2)

## Previous behavior

`DeadlinesView` merged three open-state due queries client-side; work with
no due date was silently absent everywhere (no server predicate existed).
`Queue.tsx` tasks tab had overdue/priority/sort filters but no undated
option. Workload window (200 tasks) was disclosed only in a code comment.

## New behavior

1. **Server `undatedOnly` predicate** (additive): `DueDate == null`,
   threaded port → store → service → both task endpoints
   (`/orgs/{orgId}/tasks`, `/cases/{id}/tasks`), validated like
   `overdueOnly`. Rejects nothing new; combines with status/kind.
2. **Undated queue section** in `DeadlinesView`: open + dateless + oldest
   first, with an explicit `undatedHint` ("not overdue, just unscheduled")
   and an unconditional drill to
   `queue?view=tasks&taskStatus=Open&taskUndated=1` (every indicator
   navigates to source records).
3. **Queue `taskUndated` filter**: `taskUndated=1` URL param, checkbox in
   the tasks filter grid, threaded through `writeParams`/`gotoPage`/
   `gotoSize`; saved views reset it (server views predate the field —
   documented, same as priority/sort).
4. Backend tests: `Batch78ProductionTests` (predicate correctness +
   status combination + blind cross-org).

## What was NOT invented

No capacity, shifts, productivity scores, ETAs, or SLA thresholds. No
"two tasks per technician" conflict rule. Undated work is never called
overdue.

## Files

- `Application/Cases/Ports/ProductionStores.cs`,
  `Infrastructure/Cases/Stores/ProductionStores.cs`,
  `Application/Cases/ProductionService.cs`,
  `Api/Endpoints/CaseEndpoints.cs` (×2 endpoints),
  `tests/.../Batch78ProductionTests.cs`,
  frontend/src/pages/Production.tsx (DeadlinesView),
  frontend/src/pages/Queue.tsx, i18n `undated`, `undatedHint` (×4).
