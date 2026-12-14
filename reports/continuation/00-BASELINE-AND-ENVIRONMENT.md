# 00 — Baseline + Environment (Continuation)

Date: 2026-12-13. Branch: `master @ af05433`. Tree dirty (pre-existing 122M/3D + untracked content-studio, specs, modules).
No commits/pushes/resets; no prod data touched. Isolated DBs only (`DentalLabOs_Test_E2E` via seed helpers).

## Runtimes
- .NET SDK 10.0.402, net10.0; Node via `C:\Program Files\nodejs`; Vite 7, React 19, TS ~5.9, three 0.186.1.
- Stacks: API `dotnet run` on :5299 (project content-root — bare-DLL-from-root breaks Jwt section → 401s);
  WEB vite :5290 with `E2E_API_URL` at startup (else proxy falls back to :5199). No stacks started by agents.

## Gates (canonical)
- Frontend: `cd frontend && npm run verify` (= check-encoding + check:i18n + typecheck + test:unit + build).
- Backend: `dotnet build DentalLab.slnx`; `dotnet test tests/...UnitTests|ArchitectureTests`;
  Integration needs `DentalLabOs_Test` + connection (opt-in, NOT re-run this phase).
- E2E: `start-e2e-stack.ps1 -Db E2E -ApiPort 5299 -WebPort 5290` → guard `e2e-db-guard.mjs` (fail-closed) →
  `npx playwright test --project=desktop-1280`.

## Baseline results (this phase, re-verified)
- `npm run verify`: PASS end-to-end (encoding 3751 files incl. content-studio docs; i18n 4977×4 + 140 perms;
  `tsc` clean; unit suite green incl. 274 new module tests; `vite build` 11.93s).
- Backend `Api.csproj` to temp out dir: 0 errors (151 pre-existing warnings). Full-slnx build blocked by running-API
  file lock (re-run with stack down; no code impact — H2 one-line attr change only).
- E2E (isolated E2E DB, API pid 14624): auth+landing 37/37; cases+studio 31/34 (3 deterministic stale selectors,
  re-ran in isolation — same 3 fail; test-side drift from uncommitted Cases redesign, NOT stack/auth);
  studio-home 1/1; tooth-map 1/1 (after data-tooth + aria-pressed fixes).
- New failures introduced this phase: one self-caught `tsc` unused-var (fixed), two spec locator fixes (fixed, green),
  one encoding gate trip on other-chat untracked docs (fixed at source, see 05/12).

## Blockers carried forward
3 stale cases selectors (deterministic); H1/H3 open; 03–10 unmounted; M135–M137 unapplied; PWA device proof pending;
perf numbers pending. No new blockers created; dirty-tree baseline declared (greens belong to tree, not HEAD).
