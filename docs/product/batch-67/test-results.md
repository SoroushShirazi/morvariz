# Test Results (actual runs, this worktree)

## Backend — `dotnet test DentalLab.slnx` (full, final)
- Unit: **77/77 passed**, 0 failed.
- Architecture: **8/8 passed**, 0 failed.
- Integration: **375/375 passed**, 0 failed (370 pre-existing incl. `M07AssetTests` +
  5 new `AssetLibraryTests`).
- API build: 0 warnings, 0 errors (final; an intermediate `CS1737` on the new endpoint's
  optional-parameter ordering was fixed by moving `DigitalAssetService`/`HttpContext` first).

## New: `tests/DentalLab.IntegrationTests/AssetLibraryTests.cs` (5/5)
Isolation (org A never sees org B), name/type/case/date filters, sort/pagination/validation
(unknown sort, inverted range, >100-char query, zero-paging defaults), HTTP auth (401 anon) +
tenant (403 foreign org), read-permission (`forbidden` without `assets.read`).

## Frontend
- `npx tsc --noEmit`: exit 0 (final; 7 intermediate errors fixed: unused imports, closure
  narrowing, ConfirmDialog/Section tag balance, stub-type correction).
- `npm run build`: exit 0, only the pre-existing chunk-size warning.
- `i18n` coverage: 26 new keys × FA/EN/AR/DE verified present (4 occurrences each).

## Browser — mocked interaction (`playwright.mock.config.ts`, desktop-1280, system Chrome)
Own-tree vite `:5190` + real isolated Test API (`:5199`) for auth/org bootstrap only;
all page data from per-test route mocks. **9/9 passed**:
- `e2e-mock/assets.spec.ts`: 5/5 (filter contract, pagination + detail, empty/error/retry,
  preview/download/bulk, grid + RTL + upload).
- `e2e-mock/desk.spec.ts`: 4/4 (dashboard links, filter + owner resolution + fallback,
  assign + 409 refresh, empty/error/retry).

## Not executed (blocked, unchanged rationale)
- Full E2E `scripts/run-e2e.ps1`: foreign `:5173` occupant + shared-DB fixtures. 0/488,
  not attempted. No browser claim beyond the mocked layer above.
- No Dev-database contact beyond name listing; no prod contact; no manual Test-DB cleanup.
