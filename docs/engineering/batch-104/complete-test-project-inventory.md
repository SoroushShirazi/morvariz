# Complete Test Project Inventory (Batch104 — executed counts, not stale)

- `tests/DentalLab.UnitTests` (xunit, no DB): 113/113 this batch. Deterministic calculations/validators/transitions.
- `tests/DentalLab.ArchitectureTests` (NetArchTest, 10 rules incl. 2 Batch100): 10/10 this batch.
- `tests/DentalLab.IntegrationTests` (xunit, real SQL Server `DentalLabOs_Test`, Respawn reset, sequential collection): 559/559 this batch (2 m 29 s).
- `frontend` vitest: 27/27 this batch. Mocked Playwright (97 specs, Test `:5199` + vite `:5190`): 97/97 this batch (4.9 m). Real Playwright (isolated `:5299/:5290` Test_E2E): batch97 4/4 + saas 2/2 this batch (6/6).
- No InMemory/SQLite anywhere (verified: no such packages). No test project outside the solution. No DrillTests project. Scripts: `verify-gates.ps1` (gates), `run-e2e.ps1` (gates only, never starts servers), `start-e2e-stack.ps1` (spawns verified-PID stacks), `setup-*-db.ps1` (ensure+ migrate only).
- Distinctions honored: exists = discovered = executed here; passed counts above; failed 0; skipped 0; blocked: full shared-Test suite, staging/prod legs, GPU equivalence.
