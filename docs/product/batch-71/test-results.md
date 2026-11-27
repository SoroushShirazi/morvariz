# Test Results (actual runs, this worktree)

## Backend — `dotnet test DentalLab.slnx` (full, final)
- Unit: **77/77 passed**, 0 failed.
- Architecture: **8/8 passed**, 0 failed.
- Integration: **399/399 passed**, 0 failed (395 pre-existing incl. 60+ finance + 3 reporting
  + 4 new `GovernanceHardeningTests`).
- API build: 0 warnings, 0 errors (final; one clobbered helper + one brace-balance fixed
  immediately after inspection, verified by rebuild + `tsc`).

## New: `tests/DentalLab.IntegrationTests/GovernanceHardeningTests.cs` (4/4)
Suspended-org governance write blocks (membership/roles/leave) with reads intact;
suspend→remove→no-reactivate lifecycle; revoke-only-pending (+audited) with duplicate-
invite rejection; audit action filter + tenant blindness; endpoint auth (401 anon),
foreign-org 403, invalid-input 422.

## Note on a transient failure
One full-suite run during the batch reported 1 failed / 399 (test name not captured —
the failure summary scrolled before capture). No source changes were made afterwards;
filtered suites covering every changed area (identity 34/34, governance 4/4, workbench 6/6,
notifications 7/7, finance 3/3) all passed, and two subsequent full integration runs passed
399/399. Recorded as an unattributed transient, not a product defect; no code was changed
to "fix" it and none was needed.

## Frontend
- `npx tsc --noEmit`: exit 0 (final; fixed hook-after-early-return, duplicate state,
  unbalanced JSX, and a clobbered helper — each immediately after inspection).
- `npm run build`: exit 0, only the pre-existing chunk-size warning.
- i18n: 15 new keys × FA/EN/AR/DE verified present (4 occurrences each; dead `recordedBy`
  key removed in all locales before ship).

## Browser — mocked interaction (`playwright.mock.config.ts`, desktop-1280, system Chrome)
Own-tree vite `:5190` + real isolated Test API (`:5199`) for auth/org bootstrap only.
**5/5 passed** (`e2e-mock/governance.spec.ts`): overview counts + navigation; member
filter/paging/remove-with-reason; roles coverage + read-only comparison; invitations
filter + revoke-only-pending guard; audit date-range filter + case deep link.
Full mocked layer: **26/26** (5 asset + 4 desk + 4 notification + 4 workbench + 5
governance + 4 finance) — no regressions. (One all-fail batch run was purely
environmental: the verification servers had been reaped between turns; restarted and
verified serving the worktree before the green run.)

## Not executed (blocked, unchanged rationale)
- Full E2E `scripts/run-e2e.ps1`: foreign `:5173` occupant + shared-DB fixtures. Not attempted.
- Batch64 Kestrel 401: no new evidence this batch. Classification unchanged, still open.
- No Dev writes (read-only); Test writes via isolated harness with synthetic `gov*` users.
