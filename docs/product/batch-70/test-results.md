# Test Results (actual runs, this worktree)

## Backend — `dotnet test DentalLab.slnx` (full, final)
- Unit: **77/77 passed**, 0 failed.
- Architecture: **8/8 passed**, 0 failed.
- Integration: **395/395 passed**, 0 failed (392 pre-existing incl. 60+ finance tests +
  3 new `FinanceReportingTests`).
- API build: 0 warnings, 0 errors (final; one clobbered-helper incident repaired with
  diff inspection before continuing).

## New: `tests/DentalLab.IntegrationTests/FinanceReportingTests.cs` (3/3)
Search validation + paging clamps + foreign-case blind-404 + permissionless forbidden;
undated-vs-overdue forecast separation (120/120/240) + range guards; HTTP auth (401 anon),
unknown-status 422, foreign-org 403, statement totals over HTTP.

## Frontend
- `npx tsc --noEmit`: exit 0 (final; fixed missing `parsePageSize`/`PAGE_SIZES` imports and
  a hook-in-loop + unbalanced-paren pair caught by inspection + compiler).
- `npm run build`: exit 0, only the pre-existing chunk-size warning.
- i18n: 15 new keys × FA/EN/AR/DE verified present (4 occurrences each; dead `recordedBy`
  key deleted in all locales before ship).

## Browser — mocked interaction (`playwright.mock.config.ts`, desktop-1280, system Chrome)
Own-tree vite `:5190` + real isolated Test API (`:5199`) for auth/org bootstrap only.
**4/4 passed** (`e2e-mock/finance.spec.ts`): overview counts + drill-down into filtered
ledger; detail drawer (lines/payments/recorder/PDF/links) + localized CSV download;
aging buckets with UTC-day boundaries and no cross-currency sums; fa RTL + empty states.
Full mocked layer: **21/21** (5 asset + 4 desk + 4 notification + 4 workbench + 4 finance).

## Not executed (blocked, unchanged rationale)
- Full E2E `scripts/run-e2e.ps1`: foreign `:5173` occupant + shared-DB fixtures. Not attempted.
- Batch64 Kestrel 401: no new evidence this batch. Classification unchanged, still open.
- No Dev writes (read-only); Test writes via isolated harness with synthetic `rep*` users.
