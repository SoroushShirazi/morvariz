# Batch78 — Production Planning Center (Track 1)

## Previous behavior

`Production.tsx` board had a mobile-only stage selector kept in local
state (lost on reload/share) and no priority filter — narrowing meant
leaving for Queue. Board cards showed priority pills but no stage age,
no skill context, and no blocked-by explanation. `MineView` rows showed
assignee/due but not required-skill gates.

## New behavior

1. **Stage persisted** (`stage` URL param, validated against the four
   statuses): the mobile column selection survives reload/share like every
   other board filter.
2. **Board priority filter** (`priority` URL param → server predicate,
   pre-existing): combinable with `kind=Rework` and stage.
3. **Stage-age badges** on every board card: whole days since entering the
   current stage (`StartedAtUtc` for InProgress/Blocked, `CreatedAtUtc`
   otherwise), computed from recorded timestamps only. Labeled via
   `stageAge` + `stageAgeHint` (explicitly "not an SLA").
4. **Required-skill context** in `TaskRow` (optional `skillName` prop):
   `MineView` fetches the roster-style skills list once and shows
   `Required skill: X` on rows that carry the gate.
5. **Blocked-by explanation** (`WaitingOn`): per-card lazy expansion of
   the existing per-task dependencies endpoint; prerequisites show actual
   recorded status. No edges created/removed/inferred.

## Files

- frontend/src/pages/Production.tsx (BoardView, BoardColumn, TaskRow,
  MineView, WaitingOn, stageAgeDays).
- frontend/src/i18n/strings.ts: `stageAge`, `stageAgeHint`,
  `waitingOn`, `noDependencies`, `undated`, `undatedHint` (×4 langs).

## Verification

- Mocked: board test (stage/priority URL, age badge, waiting-on chain).
- Real: `board.spec.ts` still green on isolated stack (Phase 10).
