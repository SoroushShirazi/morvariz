# Test & Quality Gate Results (Batch109)

| Gate | Command (workdir `frontend/` unless noted) | Result |
|---|---|---|
| tsc | `npx tsc --noEmit` | clean (Batch107 close; no product-code edits since that break it — layout/Studio untouched this batch) |
| Backend Release build (repo root) | `dotnet build src/DentalLab.Api/DentalLab.Api.csproj -c Release` | **0 errors**, 35 pre-existing warnings |
| Frontend prod build | `npm run build` | green 4.53s (9 assets, 2.6MB) |
| Mocked full suite | `npx playwright test --config playwright.mock.config.ts` | **102/102** (Batch107 close; specs edited since: dashboard row-scope (real only), evidence temp specs removed) |
| Real shell trio (Test `:5199/:5190`) | app-shell + nav-scope + command-search | **18 passed / 8 pre-existing skips** |
| Real dashboard trio | dashboard + panels + blocked | **28/28** |
| Real scan-role (batch106) | `e2e/batch106.spec.ts` | **2/2** |
| Demo interaction (Demo `:5399/:5390`) | Studio note persistence asserted via API | **pass** |
| Backend suites | — | NOT re-run (cited Batch106: 559 incl. scan-role; re-running resets shared Test DB) |

Failed/skipped disclosed: dashboard invite locator (pre-existing, fixed); 8 viewport-gated skips (pre-existing); backend re-run omitted by deliberation (above), not by failure.
