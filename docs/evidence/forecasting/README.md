# MP25 — AI Production Forecasting evidence

All runtime evidence below was captured against an isolated API instance using
`DentalLabOs_Test`, not the installed Development database. The fixture creates a
new organization, case, equipment, workcell and historical rows through the real
API and isolated SQL. The installed application was published separately after
the tests.

## Screenshots

| File | What it shows |
| --- | --- |
| `fc-overview-en.png` | Forecasting overview, readiness matrix, observation window, baseline status |
| `fc-control-tower-en.png` | Production workspace (operational control surface) with the read-only 7-day forecast summary |
| `fc-nav-en.png` | Production & operations navigation entry for Forecasting |
| `fc-readiness-en.png` | Target readiness detail with sample and missing-data columns |
| `fc-target-en.png` | Forecast target and horizon selectors before generation |
| `fc-volume-en.png` | Completed-operation forecast with historical actuals, future estimate, empirical range, MAE and coverage |
| `fc-demand-en.png` | Submitted-case demand forecast and demand/production boundary |
| `fc-individual-en.png` | Individual completion estimate with cohort, remaining duration, range, elapsed time and completion window |
| `fc-history-en.png` | Forecast history and previous-estimate record for the selected job |
| `fc-model-unavailable-en.png` | Blocked job: explicit model-unavailable state with no fabricated completion estimate |
| `fc-workcells-en.png` | Workcell workload and 7-day completion forecast with the capacity-unavailable notice |
| `fc-delay-en.png` | Due-date delay risk with recorded due dates, projected completion, historical miss rate and “no calibrated probability” label |
| `fc-scenario-result-en.png` | Hypothetical scenario result compared with the baseline |
| `fc-scenario-saved-en.png` | Saved scenario with inputs and model version |
| `fc-model-en.png` | Model registry, data coverage and recent runs |
| `fc-monitoring-en.png` | Monitoring: reconciled outcomes, latest evaluation, candidate MAE and 28-day volume/mix observations |
| `fc-insufficient-en.png` | New organization readiness: not instrumented, not a zero forecast |
| `fc-unavailable-en.png` | Volume tab explicitly reporting no reliable forecast |
| `fc-copilot-en.png` | Copilot answering from the structured forecasting service with facts, sources and limitations |
| `fc-mobile-en.png` | Mobile layout at 390×844 |
| `fc-rtl-fa.png` | Persian RTL layout at 1280×900 |

Screenshots contain synthetic, isolated test records only.

## Commands and results

### Backend

| Command | Result |
| --- | --- |
| `dotnet build DentalLab.slnx --nologo -v q` | Build succeeded, 0 errors |
| `dotnet test tests/DentalLab.UnitTests/DentalLab.UnitTests.csproj --no-build --nologo -v q` | 372 passed, 0 failed, 0 skipped |
| `dotnet test tests/DentalLab.ArchitectureTests/DentalLab.ArchitectureTests.csproj --no-build --nologo -v q` | 10 passed, 0 failed, 0 skipped |
| `dotnet test tests/DentalLab.IntegrationTests/DentalLab.IntegrationTests.csproj --no-build --nologo -v q` | 664 passed, 0 failed, 0 skipped |

The integration total includes 10 MP25 tests in
`tests/DentalLab.IntegrationTests/ProductionForecastingTests.cs`:

1. readiness and aggregate forecast use prior history;
2. insufficient history is not a zero forecast;
3. individual estimate uses comparable history, blocked work is unavailable;
4. scenario is hypothetical and does not mutate production;
5. delay risk requires a recorded due date;
6. workcell forecast uses equipment links and reports capacity unavailable;
7. Copilot forecast intent returns a structured baseline;
8. forecast records are tenant isolated;
9. suspended organizations cannot persist snapshots or scenarios;
10. control-surface summary stays read-only and monitoring reconciles a completed outcome.

### Unit tests (forecast math)

`tests/DentalLab.UnitTests/ForecastMathTests.cs` covers zero-filling continuous
days, target-day exclusion, quantiles, time-ordered backtesting, and empty
series behavior.

### Frontend

| Command | Result |
| --- | --- |
| `npx tsc --noEmit` | No errors |
| `node scripts/check-i18n.mjs` | 4,162 keys × 4 locales, 0 problems |
| `npm run test:unit` | 27 passed |
| `npm run build` | Success; only the pre-existing chunk-size warning |

### Isolated E2E

Command:

```powershell
$env:E2E_API_URL='http://127.0.0.1:5299/api/v1'
$env:E2E_WEB_URL='http://127.0.0.1:5290'
npx playwright test e2e/mp25-evidence.spec.ts --project=desktop-1280
```

Result: **2 passed, 0 failed** (22.2s total; 21 screenshots written).

The spec verifies the Production workspace summary, readiness, volume, demand,
individual estimates, history, workcells, delay risk, scenario execution and
saving, model evaluation, monitoring, Copilot structured output, cross-tenant run
denial (404), mobile, and Persian RTL. It also asserts that the active production
task status is unchanged after scenario execution.

## Isolated database and idempotency

- API test instance: `http://127.0.0.1:5299`, database `DentalLabOs_Test`.
- Web test instance: Vite `http://127.0.0.1:5290`.
- Each E2E test creates a new organization; no shared fixture rows are mutated.
- The E2E database was confirmed to be the intended test database before writes.
- Forecast runs are deduplicated by `(OrgId, DedupeKey)`; repeating a run in the
  same observation hour returns the existing snapshot.
- Scenario execution does not write production tables (asserted by integration
  test).

## Installed application verification

Published with `deploy/windows/Publish.ps1` and copied to
`%LOCALAPPDATA%\Programs\DentalLabOS` with the existing
`appsettings.Development.json` preserved. Migration
`20261108143310_M100_ProductionForecasting` was applied to `DentalLabOs_Dev`
additively.

Observed after restart:

| Check | Result |
| --- | --- |
| `GET /health/ready` | 200 |
| `GET /api/v1/info` | version `1.0.0+acf5eead6b8634f7a1ddbcf7ef271bea0fce5db9`, environment Development |
| `GET /forecasting` (SPA) | 200 |
| `GET /api/v1/orgs/{id}/forecasting/readiness` without a token | 401 |
| Installed frontend bundle | `ProductionForecasting-*.js` present |
| `cases.ForecastRuns`, `ForecastPoints`, `ForecastScenarios`, `ForecastFeedback` | present in `DentalLabOs_Dev` |

## Observed performance (isolated run)

From the test host's HTTP metrics during the E2E pass:

| Operation | Observed range |
| --- | --- |
| Readiness | 5–231 ms |
| Aggregate run creation | 6–460 ms |
| Individual estimate | 11–99 ms |
| Workcell forecast | 11–101 ms |
| Delay risk | 8–66 ms |
| Scenario run | 8–77 ms |
| Scenario save | 24–104 ms |
| Control-surface summary | 47–187 ms |
| Monitoring | 17–37 ms |

These are observed values on a local SQL Server with a small synthetic dataset,
not latency guarantees.

## Honest limitations

- No trained ML model, model artifact, training run, or calibration exists.
- No capacity, shift, or business calendar exists; capacity is `NOT_SUPPORTED`.
- Delay risk is a historical frequency, not a calibrated probability.
- Blocked work receives no point estimate.
- Equipment, material, and dependency state are not features.
- Backtesting is 14 days and per organization.
- No drift threshold, alert policy, automatic retraining, or model rollback exists.
- Feedback is stored but not used for training.
- Earlier snapshots are immutable; source changes after generation are labelled,
  but no automatic invalidation occurs.

Full design and definitions: `docs/architecture/AI_PRODUCTION_FORECASTING.md`.
