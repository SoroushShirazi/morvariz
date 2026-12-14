# Batch83 — Test Strategy & Evidence (all Batch83 runs)

| Layer | Command (workdir) | Result |
|---|---|---|
| Backend integration | `dotnet test DentalLab.IntegrationTests` (repo) | 441/441 (434 + 7 new), 0 failed |
| Unit / Arch | `dotnet test UnitTests`, `ArchitectureTests` | 77/77, 8/8 |
| Typecheck / build | `npx tsc --noEmit`, `npm run build` (frontend) | clean / success |
| Mocked (full) | `playwright.mock.config.ts` (all) | 68/68 (65 + 3 new batch83) |
| Real isolated `:5299/:5290` | `studio+design` (regression) | 12/12 |
| Real isolated | `handoff.spec` (Batch82 regression) | 2/2 |
| Real isolated | `operations.spec` (new) | 1/1 |

Failures found by tests and fixed: stage-order expectation (rule
documented, test corrected); `nextActions` field name (`actions` →
 honest rename fix); chart `unmappedLines` mock shape; missing
`skills` mock; query-string globs; task-link href convention (relative
anchor, test corrected); real blocker text includes reason (regex).

Blocked/not run: full 47-spec gate (scoped Studio-adjacent gates
instead); physical devices; parallel-race proof. No fixture leftovers
(synthetic users + run tags; no deletions beyond own test rows via
`ResetAsync`).
