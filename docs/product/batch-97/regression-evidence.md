# Regression Evidence (Batch97 — exact commands, isolated targets)

- `dotnet test tests/DentalLab.UnitTests` → 113/113 (exit 0). `dotnet test tests/DentalLab.ArchitectureTests` → 8/8 (exit 0).
- `dotnet test tests/DentalLab.IntegrationTests` → run1 559/559 (2 m 22 s), run2 558/559 (1 transient: `Parallel_Accept_Race_Yields_Single_Membership`, message not captured; 4 targeted repeats 20/20 green), run3 559/559 (2 m 28 s). Recorded as P2-watch flake in defect register — not hidden, not a product change.
- `npx tsc --noEmit` → clean. `npm run test:unit` → 27/27. `vite build` → green.
- Mocked (`playwright.mock.config.ts`, `:5199/:5190`): 97/97 incl. new batch95 + batch84-chart.
- Real (`playwright.config.ts`, `:5299/:5290`, Test_E2E, `E2E_RUN_TAG=b97*`): batch97 4/4, saas 2/2, portal 8/8, billing-journey 2/2, dental-chart 2/2 → 20/20 total.
- `dotnet ef migrations has-pending-model-changes` → "No changes … since the last migration".
- Dev/Production: untouched (no commands, no connections). Full shared-Test E2E: not run (isolation rule).
