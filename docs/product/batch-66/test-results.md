# Test Results (Batch 66 — Executed 2026-11-04/05, Current Tree)

| Suite | Command | Result |
|---|---|---|
| tsc | `npx tsc --noEmit` (frontend) | exit 0 |
| vite build | `npm run build` | exit 0, ~3s (pre-existing P3 chunk warning only) |
| solution | `dotnet build DentalLab.slnx` | 0 warnings, 0 errors |
| unit | `dotnet test DentalLab.UnitTests` | 77/77, 0 failed |
| architecture | `dotnet test DentalLab.ArchitectureTests` | 8/8, 0 failed |
| integration (full) | `dotnet test DentalLab.IntegrationTests` | 370/370, 0 failed, ~2.5 min (366 standing + 4 Batch64/65 regression tests) |

Isolation: env override empty → harness default `DentalLabOs_Test`; Respawn per test; synthetic fixtures only; no dotnet runners before the run; Dev untouched (read-only probes only); no foreign test activity during the run (only idle foreign node processes). Browser E2E: 0 executed (blocked — foreign :5173 occupant, shared-Test-DB accumulation without E2E reset; unchanged from Batch63/64).
