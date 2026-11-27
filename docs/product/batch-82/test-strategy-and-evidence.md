# Batch82 — Test Strategy & Evidence

## Layers (all executed in-batch, counts are Batch82 runs)

| Layer | Command | Result |
|---|---|---|
| Backend integration (incl. 8 new handoff facts) | `dotnet test DentalLab.IntegrationTests` | 434/434 (426 prior + 8 new), 0 failed |
| Unit | `dotnet test DentalLab.UnitTests` | 77/77 |
| Architecture | `dotnet test DentalLab.ArchitectureTests` | 8/8 |
| Geometry unit (unchanged) | `npm run test:unit` | 27/27 |
| Typecheck | `npx tsc --noEmit` | clean |
| Build | `npm run build` / `vite build` | success |
| Mocked browser (full) | `playwright.mock.config.ts` (all) | 65/65 (62 prior + 3 new batch82) |
| Real isolated stack | `studio.spec + design.spec` (regression) | 12/12 |
| Real isolated stack | `handoff.spec.ts` (new) | 2/2 |

Failures found by tests (all fixed, all green after):
- Handoff mock-vs-real shape: panel assumed bare task array; real
  `ListCaseTasks` returns `{items,total}` → `TypeError` in real E2E.
  Fixed with shape normalization (B82-01, P1).
- Stray `(` after replacing `(tasks.data ?? [])` with `taskRows` →
  TS1005. Fixed (B82-02, P3, build-time only).
- E2E DB missing M76 (migrations apply via `setup-e2e-db.ps1`, not at
  boot) → 500s. Fixed by running the approved script (process gap,
  recorded).
- Done-message cleared by re-preflight + test clicking a correctly
  disabled button. Fixed (panel clears only on identity change; test
  asserts disabled + separate stale-race test).

Concurrency: sequential tests only for the duplicate path (unique index
is the enforcement; a true parallel-race test is not claimed). No test
deletes foreign data; synthetic users everywhere (`st82*`, `mock-*`,
`e2e-*-b82*` + run tags). Scratch trace dirs auto-managed by Playwright.
