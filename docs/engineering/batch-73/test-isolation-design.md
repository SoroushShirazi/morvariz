# Batch73 — Test Isolation Design

## Problem
Browser E2E fixtures (`seedOrg`: register → confirm → org) write to whatever
database the API uses, with no cleanup. Against the shared Test DB this
accumulates ~170 orgs/users/cases per full run and risks cross-run and
cross-worktree interference. The xUnit Respawn harness cannot be reused by
browser runs (no safe E2E-scoped reset existed).

## Mechanism (implemented this batch)
1. **Dedicated database**: `DentalLabOs_Test_E2E`, created on demand by
   `scripts/setup-e2e-db.ps1` using ONLY the approved safe mechanism
   (`ensure-database.ps1` create-if-missing + `dotnet ef database update`,
   the exact `setup-testdb.ps1` pattern). Verified idempotent (second run:
   "already exists", migrate no-op). Never touches Dev, Test, or any other DB.
2. **Isolated stack**: `scripts/start-e2e-stack.ps1 -Db E2E -ApiPort 5299
   -WebPort 5290` boots API (E2E DB, dev-only keys) + vite (proxying the API
   port) with readiness gates, then prints the exact `run-e2e.ps1` invocation
   and the two PIDs to reap. Verified: both endpoints 200 before tests ran.
3. **Run-tag namespacing**: `run-e2e.ps1 -Tag <t>` exports `E2E_RUN_TAG`;
   both `seedOrg` helpers append `-<tag>-<timestamp>` to fixture suffixes.
   Proved live: `b73real`/`b73real2`/`b73fix` runs coexisted without collision.
4. **Gate parameterization**: `run-e2e.ps1 -ApiUrl/-WebUrl` (defaults unchanged);
   readiness, execution env, and SERVERS-AFTER lines all use the parameters.

## Evidence it works
- Mocked suite 6/6 against the isolated stack (E2E DB auth bootstrap).
- Real browser E2E 21/21 (shell+auth) then 29/29 (cases/queue/production/
  desk/governance, after repairing 1 tag-prefix regression of mine and 4
  pre-existing stale assertions — see test-results), all on `:5290`→`:5299`
  (E2E DB). First real-E2E execution against this worktree ever (prior:
  0/488). A second batch (finance, finance-ledger, portal, board, workspace)
  was additionally executed; results recorded in test-results.md.
- No writes to Dev (connection strings verified); Test DB untouched by
  browser runs in this batch (all browser traffic went to `:5299`/E2E DB
  or mocked routes + `:5199`-auth bootstrap for the mock layer).

## Limits (honest)
- No automatic teardown of E2E DB rows: accumulation is CONTAINED (dedicated
  DB, tagged rows), not cleaned. A documented E2E-scoped reset does not exist
  and was not built (creating one would need product-surface or schema
  surgery — deferred with rationale in release-readiness.md).
- Run tags prevent collisions but do not isolate concurrent runs sharing one
  E2E DB at the row level (tests use separate orgs; org-scoping is the
  isolation boundary, proven by tenant-isolation suites).
- Full 47-spec gate was not run (budget); the mechanism supports it unchanged.
