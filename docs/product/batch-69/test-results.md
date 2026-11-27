# Test Results (actual runs, this worktree)

## Backend — `dotnet test DentalLab.slnx` (full, final)
- Unit: **77/77 passed**, 0 failed.
- Architecture: **8/8 passed**, 0 failed.
- Integration: **392/392 passed**, 0 failed (382 pre-existing incl. 7 `NotificationCenterTests` +
  10 new: 6 `WorkbenchTests` + 4 `NotificationHardeningTests`).
- API build: 0 warnings, 0 errors (final; 3 transient shape errors fixed during
  implementation: TaskPage entity-typed items, missing `Domain.Cases` using, ticket enum→string).

## New backend tests (10/10)
- `WorkbenchTests` (6): overview reflects own assignments only; buckets return own paged
  items + validation + paging clamps + per-bucket perm gates; reviews/rework buckets without
  double counting; team queues with assign-perm gates; cross-org blindness; endpoint auth +
  bucket 422s.
- `NotificationHardeningTests` (4): new-org role seeds (incl. Dentist exclusion); existing-org
  backfill on invite + idempotency + real inbox access for the granted member; mark-unread
  round-trip; same-key concurrent creation → exactly 1 row + `ConcurrencyConflictException`
  (SQL 2601/2627 path, never raw).

## Frontend
- `npx tsc --noEmit`: exit 0 (final).
- `npm run build`: exit 0, only the pre-existing chunk-size warning.
- i18n: 25 new keys × FA/EN/AR/DE verified present (4 occurrences each; spot-checked after
  the `startedOk` removal).

## Browser — mocked interaction (`playwright.mock.config.ts`, desktop-1280, system Chrome)
Own-tree vite `:5190` + real isolated Test API (`:5199`) for auth/org bootstrap only.
**4/4 passed** (`e2e-mock/workbench.spec.ts`): overview→bucket navigation; start action +
409-without-false-success; team queues + case-link expansion; fa RTL + empty state.
Full mocked layer: **17/17** (5 asset + 4 desk + 4 notification + 4 workbench) — no regressions.

## Not executed (blocked, unchanged rationale)
- Full E2E `scripts/run-e2e.ps1`: foreign `:5173` occupant + shared-DB fixtures. Not attempted.
- Batch64 Kestrel 401: no new evidence this batch. Classification unchanged, still open.
- No Dev writes (read-only); Test writes via isolated harness with synthetic `wb*`/`hard*` users.
