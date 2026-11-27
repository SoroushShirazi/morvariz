# Current-Tree Browser Verification (Batch 63 — Fresh Evidence 2026-11-03)

## 4.1 Test inventory (discovery only — no execution)
- Command (read-only, frontend/): `npx playwright test --list` → `Total: 488 tests in 61 files`.
- Per-project: `desktop-1280` = 244, `mobile-390` = 244 (Pixel 7 + desktop viewport, both `channel: chrome`). Playwright version 1.64.1.
- Spec files on disk: 61 (`Get-ChildItem frontend/e2e -Filter *.spec.ts`). Gate runner (`scripts/run-e2e.ps1`) executes 47 of them; 14 excluded from gates by design (serve-only/collaborator probes): accessibility, app-shell, appearance, board, dashboard-blocked, dashboard-panels, nav-scope, persian-gate, portal-scope, portal, shlprobe, subtasks, task-comments, typography.
- Conditional skips found by grep (9, all project/viewport-gated, none unconditional): `command-search.spec.ts` ×6 (desktop/mobile viewport), `nav-scope.spec.ts` ×2 (project-gated layouts), `pwa.spec.ts` ×1 (requires production preview :4173, not running). No `test.only`/`describe.only`.
- Fixture behavior (read from `frontend/e2e/helpers.ts`, `auth.spec.ts`): every test seeds via REAL API writes — register → dev-inbox token → confirm → login → org create — with unique `Date.now()` suffixes, bounded 429 retries (5s/10s/20s, max 3, auth only), NO cleanup/Respawn (rows accumulate in the target DB). API target is fixed `http://127.0.0.1:5199`; WEB target is fixed `http://127.0.0.1:5173` (`playwright.config.ts`, `testDir: ./e2e`, `workers: 1`, 60s timeout). No external services; dev-inbox path requires a Debug API build.
- 10 inspection answers: (1) frontend via user-started vite :5173; (2) API via user-started `dotnet run` :5199, never auto-started by the runner (gates readiness, exits 2 if down); (3) database = whatever DB the API was started with (documented override `ConnectionStrings__Default=<TestDB>`); (4) fixtures create records (users/orgs/cases); (5) no cleanup/reset in E2E; (6) API never auto-migrates (only `--migrate` flag, verified in `Program.cs:310-315`); (7) fixed ports 5199/5173 (`--strictPort`); (8) no external services; (9) tests independent (unique suffixes); (10) reproducible only if servers + Test DB are prepared per `docs/operations/local-setup.md`.

## 4.2 Current-tree build (fresh, non-destructive)
- `npm run build` (runs `tsc --noEmit` + `vite build`) on the dirty current tree → exit 0, `✓ built in 3.24s`. Known P3 chunk-size warning unchanged (ModelViewport 647 kB, index 1.18 MB). Classification: Build Passed (NOT browser verification).

## 4.3 Browser E2E execution — NOT EXECUTED (blocked, evidence recorded)
- :5199 DOWN at batch start (no API running). :5173 returns 200 BUT the listener (PID 17168) is `"...\calm-wolf\frontend\node_modules\...\vite.js"` — a DIFFERENT worktree, not the current tree. Killing it is prohibited without authorization; starting ours with `--strictPort` would fail. Results against it would not verify this tree.
- Full suite (488 tests, workers:1, 60s timeouts, ~170 seeded accounts + 429 backoff) cannot safely complete in this environment (background shells reaped after ~30 min per the runner's own comment) and would accumulate ~170 orgs/users in Test DB with no cleanup.
- Executed/passed/failed/skipped browser counts: NONE (0 run). No screenshots/traces generated. Classification: Unexecuted — Environment Unavailable (port conflict + no API) and Unsafe to force (foreign process + accumulation + duration). This is an infrastructure limitation, NOT a product defect. Historical E2E "green" remains Historical only.

## 4.4 Classification summary
Build Passed (fresh) | Discovery Passed (fresh: 488/61, 244+244, 9 conditional skips) | Individual/full browser suites: NOT executed | Isolation: N/A (nothing ran). A successful build is not browser verification; no subset was run; nothing here proves the current UI in a browser.
