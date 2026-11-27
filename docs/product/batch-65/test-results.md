# Test Results (Batch65 — Executed, Current Tree)

| Suite | Command | Result |
|---|---|---|
| tsc | `npx tsc --noEmit` (frontend) | exit 0 |
| vite build | `npm run build` | exit 0, 3.5s (`✓ built`; pre-existing P3 chunk warning only) |
| solution | `dotnet build DentalLab.slnx` | 0 warnings, 0 errors |
| unit | `dotnet test DentalLab.UnitTests` | 77/77, 0 failed |
| architecture | `dotnet test DentalLab.ArchitectureTests` | 8/8, 0 failed |
| integration (full) | `dotnet test DentalLab.IntegrationTests` | 370/370, 0 failed, 1m30s (366 historical + 4 new: `TaskStartConcurrencyTests` 2, `TaskStartHttpConflictTests` 1, `AuthMembershipScopeTests` 1) |

Not executed (blocked, documented): browser E2E 0/488 (foreign :5173 occupant re-verified; shared-Test-DB accumulation without E2E reset). No frontend unit runner exists in the repo (no vitest/jest; only Playwright e2e). 3D runtime visuals unverified — see `3d-studio-verification.md`. Foreign-session check before each DB run: only idle MSBuild nodes + foreign vite/npm (no listeners except :5173); env override empty → harness default `DentalLabOs_Test`; synthetic fixtures only; Respawn isolation per test.
