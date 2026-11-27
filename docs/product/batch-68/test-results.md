# Test Results (actual runs, this worktree)

## Backend — `dotnet test DentalLab.slnx` (full, final)
- Unit: **77/77 passed**, 0 failed.
- Architecture: **8/8 passed**, 0 failed.
- Integration: **382/382 passed**, 0 failed (375 pre-existing incl. `AssetLibraryTests` +
  7 new `NotificationCenterTests`). The `MemberPermissions += notifications.read` change
  caused no regression (`EffectivePermissionsTests` per-permission assertions hold).
- API build: 0 warnings, 0 errors (final; migration scaffolded clean via `dotnet ef`).

## New: `tests/DentalLab.IntegrationTests/NotificationCenterTests.cs` (7/7)
Recipient + tenant isolation (3-way inbox split, blind-404 ID guessing); ticket-assign
idempotency (re-assign → same row); task-assign + QC-fail (incl. fallback recipient) +
rework (no parallel task-assigned row); review-requested (assignee) + resolved (creator,
actor skipped); filters/pagination/validation (category, unread, dates, 422s, clamps,
mark-all count); suspended org (list ok, mark-read 403); HTTP (401 anon, token list/count/
read/422, cross-row blind-404s).

## Frontend
- `npx tsc --noEmit`: exit 0 (final; fixed import paths, unused `lang`, missing
  `TextInput`, and the inverted read/unread boolean the tests caught).
- `npm run build`: exit 0, only the pre-existing chunk-size warning.
- i18n: 44 new keys × FA/EN/AR/DE verified present (4 occurrences each).

## Browser — mocked interaction (`playwright.mock.config.ts`, desktop-1280, system Chrome)
Own-tree vite `:5190` + real isolated Test API (`:5199`) for auth/org bootstrap only;
all page data from per-test route mocks. **4/4 passed** (`e2e-mock/notifications.spec.ts`):
bell count + recent + view-all link; inbox filter/pagination + read/unread + mark-all;
detail expansion with live authorized case resolution + 404-unavailable fallback +
unknown-type fallback; fa RTL + empty/error/retry.
- Full mocked layer: **13/13** (5 asset + 4 desk Batch67 suites re-ran green — shell
  changes caused no regression).

## Not executed (blocked, unchanged rationale)
- Full E2E `scripts/run-e2e.ps1`: foreign `:5173` occupant + shared-DB fixtures. Not attempted.
- Batch64 Kestrel 401: no new evidence surfaced in this batch (all 401s observed were the
  expected anonymous-guard probes in mocked tests). Classification unchanged, still open.
- No Dev writes (read-only); Test writes via isolated harness with synthetic `notif*` users.
