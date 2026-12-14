# Batch 72 — Verification Log

All runs are own-tree only. Test DB is `DentalLabOs_Test` via the Respawn
harness (synthetic `q*/mock*/gov*` users); Dev DB was never touched (read-only,
no connection string ever pointed at it). No commits, no pushes, no deletions
of pre-existing files. New files in this batch: 5 frontend (`Exceptions.tsx`,
`DataQuality.tsx`, `FilterViews.tsx`, `batch72.spec.ts`, 3 docs) — everything
else is narrow additive patches.

## Backend (`dotnet test`, full solution)
- Unit: 77/77 green (after fixing `StubAuditReader` for the new optional
  `IAuditReader` params — Batch72 interface change, stub-only fallout).
- Architecture: 8/8 green.
- Integration: 403/403 green on re-run, including the 4 new `BackendQueryTests`
  (member search/status, audit actor/kind/id, ticket title, invoice number).
- First full run: 402/403 with `Parallel_Accept_Race_Yields_Single_Membership`
  failing; passes standalone and in the re-run. Pre-existing parallel-timing
  flake in M04 identity race coverage, same category as the documented
  Batch70/71 transient. Not caused by Batch72 (no invite/accept-path changes;
  only additive `SearchAsync` + list overload).

## Frontend
- `tsc --noEmit`: clean (after removing 4 duplicate `recentActivity` insertions;
  pre-existing key reused).
- `vite build`: success in ~4s (only the pre-existing >500kB chunk warning;
  Studio already lazy-loads three.js).
- Mocked layer (`playwright.mock.config.ts`, real auth + Test API, mocked page
  data): 32/32 green — 26 pre-existing + 6 new `batch72.spec.ts`.
  - One Batch71 mock updated honestly: the member-directory mock now honors
    the new server-side `q`/`status` params (audit-test pattern). During the fix
    we verified Playwright route globs see the query string: an exact-ending
    pattern lets `?status=…` requests fall through to the real API.

## Servers
- API on :5199 (Test DB override + dev-only Jwt/Otp env values matching
  `appsettings.Development.example.json`; no secret files created) and vite on
  :5190, both started for this verification only and reaped afterwards.
  Foreign :5173 occupant untouched throughout; :5190/:5199 verified down after
  shutdown via port check.

## Blocked / not attempted (with reason)
- Full E2E gate (`scripts/run-e2e.ps1`): blocked — foreign :5173 occupant +
  shared-Test-DB fixtures without cleanup (unchanged rationale, not re-run).
- QC-fail-without-rework DQ check: no bounded org-wide rework endpoint; per-case
  inspection reads would be N+1.
- Task full-text search, member server paging, second search index, retention/
  digest/push channels, ML scoring, custom roles/SSO: out of scope per plan.
