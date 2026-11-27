# Batch73 — E2E Architecture (current worktree)

## Layers
1. **xUnit integration** (`tests/DentalLab.IntegrationTests`): serial,
   Respawn reset, Test DB. Owns state-machine, concurrency, worker,
   security, and perf-timing proofs. No browser.
2. **Mocked browser** (`frontend/e2e-mock/*.spec.ts`, `playwright.mock.config.ts`):
   real auth + Test API for bootstrap, per-test route mocks for page data,
   own-tree vite (`:5190` default, `E2E_MOCK_URL` override). Owns interaction,
   locale/RTL, and empty/error-state proofs. Never touches shared servers.
3. **Real browser E2E** (`frontend/e2e/*.spec.ts`, `playwright.config.ts`):
   real UI + real API. NEW in Batch73: runs against the exact current
   worktree via the isolated stack (own ports + dedicated DB), not the
   canonical `:5173`/`:5199` pair.

## Port map (Batch73)
- `:5173` canonical WEB — foreign occupant, never touched, never tested against.
- `:5199` canonical API (Test DB) — used for Kestrel repro only this batch.
- `:5299`/`:5290` isolated stack (E2E DB) — real-E2E + mocked verification.
- `:5190` own-tree mock WEB (Test DB auth bootstrap).
- All four consumers are env-driven now: `E2E_WEB_URL` (config baseURL),
  `E2E_API_URL` (spec consts + helpers), `E2E_WEB_PORT` (vite),
  `E2E_MOCK_URL` (mock config), `E2E_RUN_TAG` (fixture namespacing).
  Defaults preserve canonical behavior exactly.

## Isolation model
- Dedicated `DentalLabOs_Test_E2E` (create-if-missing + EF migrate via
  `scripts/setup-e2e-db.ps1`; never drops/alters/reseeds anything else).
- Run-tag namespacing (`E2E_RUN_TAG`): APPENDED to seed suffixes so existing
  `startsWith('e2e-<suffix>')` matches in specs keep working while runs can
  never collide on unique emails/usernames. (A prepend scheme broke
  `production.spec.ts:339` during this batch; fixed to append.)
- Playwright route globs see the query string: exact-ending patterns let
  `?status=…` requests fall through to the real API (proven twice: Batch72
  governance mock, Batch73 analysis). Mocks for filtered endpoints MUST use
  trailing wildcards. Recorded in `test-isolation-design.md`.

## What each layer does NOT prove
- Mocked specs are not E2E (stated in every spec header).
- xUnit ApiFactory HTTP is not a browser (no JS, no navigation).
- Real-E2E on the isolated stack proves the current tree + Test-schema
  migrations, not production parity, not multi-instance behavior.
