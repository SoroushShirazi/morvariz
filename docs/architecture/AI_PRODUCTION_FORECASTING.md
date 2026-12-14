# AI Production Forecasting (MP25)

Status: implemented and verified as a deterministic, evidence-based forecasting
capability. There is **no trained machine-learning model, no external model
provider, and no calibrated probability** in this deployment. Every result is a
baseline estimate derived from recorded historical records and is labelled as
such in the API and UI.

## 1. Scope and honest capability statement

| Capability | Implementation state | Basis |
| --- | --- | --- |
| Aggregate completed-operation volume | Implemented | Weekday seasonal median with empirical P20–P80 range |
| Submitted-case demand | Implemented | Submitted-case timestamps, same method |
| Completed-case volume | Implemented | Case decision timestamps, same method |
| Individual remaining duration | Implemented with limitations | Comparable completed-task cohorts |
| Workcell completion throughput | Implemented with limitations | Operations linked through explicit workcell↔equipment rows |
| Due-date delay risk | Implemented with limitations | Recorded `ProductionTask.DueDate` + historical miss frequency |
| Capacity and utilization | **Not supported** | No capacity, shift, or calendar fields exist |
| ML model training / registry / calibration | **Not implemented** | No model runtime or labeled training pipeline exists |
| Scenario simulation | Implemented | Hypothetical backlog/throughput simulation, no writes |

The engine never mutates production records. The only writes are immutable
forecast snapshots, saved hypothetical scenarios, feedback rows, and audit
events.

## 2. Verified data sources

| Concern | Source | Notes |
| --- | --- | --- |
| Completed operations | `cases.ProductionOperations` (`Status=Done`, `CompletedAtUtc`) | Real recorded completion timestamps |
| Submitted cases | `cases.Cases.SubmittedAtUtc` | Drafts excluded; missing timestamps counted |
| Completed cases | `cases.Cases` (`Status=Completed`, `DecidedAtUtc`) | Decision timestamp is the recorded terminal event |
| Individual duration | `cases.ProductionTasks` start/completion timestamps | Created/started/completed only |
| Due dates | `cases.ProductionTasks.DueDate` | The only deadline-like field; no SLA exists |
| Workcell membership | `equipment.Workcells` + `WorkcellEquipmentLinks` + `EquipmentId` on operations | Explicit links only; no inferred membership |
| Blockers | `ProductionTask.Status=Blocked`, `StatusNote`; quality holds | Blocker resolution duration is not modelled |
| Rework | `ProductionTask.Kind=Rework` | Cohort fallback when rework samples are insufficient |
| Historical case volume | `cases.Cases` created/submitted/decided timestamps | No webhook retry table is counted as demand |

Deliberately **not** used: employee efficiency, patient identity, clinical
quality, equipment telemetry, material lead times, organization holidays,
Jalali business calendars, or invented SLAs.

## 3. Forecast target definitions

All timestamps are UTC. The observation clock is the service `IClock`; the
forecast `asOf` is truncated to the hour to make idempotency deterministic.

### 3.1 `completed_operations`

- Unit: operations.
- Start event: operation creation.
- Target event: `ProductionOperation.CompletedAtUtc` with status `Done`.
- Horizon: 1–30 days; the UI exposes 7/14/30.
- Exclusions: non-`Done` operations; operations without a completion stamp are
  counted as missing evidence, never as zero.
- Model: for each future date, median of the same weekday in the preceding 28
  days; fallback to the preceding 14 days when fewer than two same-weekday
  values exist; empirical P20/P80 across the same sample.

### 3.2 `submitted_cases`

- Unit: cases.
- Target event: `Case.SubmittedAtUtc`.
- Exclusions: `Draft` cases and cases without a submission stamp (counted as
  missing).
- Method: same weekday seasonal median.

### 3.3 `completed_cases`

- Unit: cases.
- Target event: `Case.DecidedAtUtc` with status `Completed`.
- Method: same weekday seasonal median.

### 3.4 `individual_remaining`

- Unit: hours.
- Observation point: forecast request time (`asOf`, truncated to the hour).
- Target: remaining hours until completion.
- Snapshot: for an `Open` task, wait remaining + median processing duration; for
  an `InProgress` task, median processing duration minus elapsed time.
- Interval: empirical P25/P75 of the cohort, clamped to `[0, point]` and
  `[point, ∞)` respectively.
- Cohort order: workcell+kind (≥10), priority+kind (≥10), kind (≥10), standard
  fallback (≥10). A rework fallback is explicitly flagged.
- Blocked tasks return `MODEL_UNAVAILABLE`; missing start stamps return
  `INCOMPLETE_EVENT_DATA`; small cohorts return `INSUFFICIENT_HISTORY`.
- Completion dates in the response are derived from `asOf + remaining hours`.

### 3.5 `workcell_completions`

- Unit: completed operations per workcell.
- Scope: one workcell at a time, derived only from explicit equipment links.
- Horizon: 7 days.
- Method: same weekday seasonal median of operations completed through linked
  equipment.
- Capacity: never computed. The response sets `capacityAvailable=false` with
  reason `forecastCapacityNotConfigured`.

### 3.6 `delay_risk`

- Population: active tasks (`Open`, `InProgress`, `Blocked`) with a recorded
  `DueDate`.
- Central projection: median total historical duration for the same priority
  cohort, minus elapsed time since creation.
- Reference: the recorded due date only.
- Reported evidence: comparable completed samples, comparable misses, and the
  empirical miss frequency. This is **not** a calibrated probability.
- Blocked tasks have no projected completion and no probability.
- No SLA is inferred when a due date is absent; such tasks are excluded from the
  delay view.

## 4. Readiness

`ForecastReadinessService` measures readiness from persisted rows over a
180-day load window and an 84-day display history window.

| State | Meaning |
| --- | --- |
| `READY_FOR_EVALUATION` | Reserved for a future evaluated model; not emitted by the current baseline |
| `READY_WITH_LIMITATIONS` | Sample floor met and observation window ≥ 21 days |
| `INSUFFICIENT_HISTORY` | Samples exist but the floor or window is not met |
| `INCOMPLETE_EVENT_DATA` | Individual state cannot be reconstructed from timestamps |
| `NOT_INSTRUMENTED` | No relevant records exist |
| `NOT_SUPPORTED` | Capacity: the platform has no capacity model |
| `MODEL_UNAVAILABLE` | Blocked individual work: no honest resolution model |

Floors: 20 usable events and 21 observation days for aggregate targets; 10
comparable completed tasks for individual estimation.

Insufficient data is returned with an empty forecast array and an explicit
state. It is never converted into a zero forecast.

## 5. Evaluation and uncertainty

- Time-ordered backtesting evaluates the last 14 days. At each day, the model
  only sees earlier days.
- Metrics reported: MAE, WAPE (when the actual sum is positive), empirical
  interval coverage, the MAE of a rolling 14-day mean baseline, and the MAE of a
  same-weekday mean candidate.
- The candidate is evaluated only. It never replaces the active method
  automatically; no candidate-versus-baseline selection rule is hidden.
- Coverage is the fraction of backtest days whose actual value fell inside the
  empirical P20–P80 interval. It is not a formal confidence guarantee.
- `BACKTEST_INSUFFICIENT` is returned when fewer than five test days exist.
- The UI shows baseline and candidate MAE next to the active MAE, and never
  displays an overall “accuracy score”.

No probability calibration is performed, and no calibrated probability is
displayed. The delay view labels its historical miss rate explicitly.

### 5.1 Monitoring and governance

`ForecastMonitoringService` observes, but never acts:

- reconciled individual predictions whose task has since completed, with MAE
  and median absolute error in hours;
- the latest stored aggregate evaluation (MAE, baseline MAE, candidate MAE,
  coverage, test days);
- event-volume changes between the recent and prior 28-day windows for completed
  operations, submitted cases, and completed cases;
- rework share and equipment-linked operation share across the same windows.

There is no drift threshold, alert policy, automatic retraining, automatic model
selection, or rollback path. Values are shown for human review. Stored forecasts
remain immutable; an earlier individual snapshot is labelled “source changed
after this snapshot” when the task advanced after it was generated.

## 6. Leakage prevention

- Future days are never used to build features for earlier predictions.
- Weekday samples stop strictly before the target date.
- The rolling baseline uses only the 14 days preceding the target.
- Individual cohorts use only tasks completed before the response is computed;
  target-task status is read from the current record, not from a future state.
- The individual completion target is not used as an input feature.
- No final quality result, revision metadata, future assignment, or patient data
  enters the feature set.
- No cross-tenant rows are loaded: every query is pinned to the caller’s
  `OrgId`.

## 7. Scenario simulation

`ScenarioForecastService` simulates a hypothetical backlog using observed
completed-operation throughput over the previous 28 days.

Inputs and validation:

| Input | Range |
| --- | --- |
| Additional daily operations | 0–100 |
| Duration multiplier | 0.5–2.0 |
| Horizon | 7–30 days |
| Hypothetical backlog reduction | 0–100% |

- Backlog = active tasks × (1 − reduction%).
- Baseline completions per day = median observed daily completions.
- Scenario completions = median / duration multiplier, bounded by remaining
  backlog; lower/upper use P25/P75.
- New work is added to the scenario backlog each day.
- No task, assignment, schedule, capacity, material, equipment, or case is
  written. A persisted integration test asserts task counts and statuses are
  unchanged after running and saving a scenario.
- Saved scenarios store inputs and results plus model version, owner, and
  timestamp; they are not approved plans.

## 8. Prediction persistence and lifecycle

Migration `M100_ProductionForecasting` adds four tables to the existing `cases`
schema:

| Table | Purpose |
| --- | --- |
| `ForecastRuns` | Immutable run metadata, readiness, method, sample size, limitations, metrics |
| `ForecastPoints` | Future period estimates and empirical bounds |
| `ForecastScenarios` | Saved hypothetical scenarios |
| `ForecastFeedback` | Append-only usefulness feedback |

- Predictions are append-only; a new run never overwrites an earlier one.
- `ForecastRuns` has a unique `(OrgId, DedupeKey)` index. The dedupe key includes
  target, horizon, model version, observation timestamp, and (for individual
  runs) task id and status.
- Points reference their run with a restrictive foreign key.
- All four tables have tenant query filters and explicit `OrgId` predicates.
- Forecast feedback is evidence only; it is never consumed as training data.

## 9. API surface

All endpoints are under `/api/v1/orgs/{orgId}/forecasting` and require an
authenticated membership whose `OrgId` matches the route.

| Method | Path | Purpose |
| --- | --- | --- |
| GET | `/readiness` | Target readiness matrix |
| GET | `/permissions` | Effective forecasting permissions |
| GET | `/models` | Baseline registry with honest status |
| GET | `/coverage` | Eligible/usable/missing record counts |
| GET | `/summary` | Read-only operational summary (no snapshot persisted) |
| GET | `/monitoring` | Reconciled outcomes, evaluation and observed volume/mix changes |
| POST | `/runs` | Generate and persist an aggregate run |
| GET | `/runs` | Run history |
| GET | `/runs/{runId}` | Run detail with points |
| GET | `/candidates` | Active jobs available for individual estimation |
| POST | `/individual/{taskId}` | Individual estimate (persisted) |
| GET | `/individual/{taskId}/history` | Prior estimates and actual outcome when available |
| GET | `/workcells` | Workcell workload and completion forecast |
| GET | `/delay-risk` | Due-date risk view |
| POST | `/scenarios/run` | Run a hypothetical scenario |
| POST | `/scenarios` | Save a scenario |
| GET | `/scenarios` | Saved scenarios |
| POST | `/feedback` | Record usefulness feedback |

Permissions reuse existing capabilities: `tasks.read` for production
forecasting and `cases.read` for demand and delay views. No new permission
strings were introduced.

## 10. Operational and Copilot integration

The operational control surface is the existing Production workspace
(`/org/{orgId}/production`); this repository has no separate “Control Tower”
module. The Production page shows a read-only forecast summary above the board:
readiness, 7-day central estimate and empirical range, active due-date count,
projected-beyond count, snapshot freshness, and a link to the Forecasting
Center. The summary endpoint computes on demand and persists nothing.

`CopilotForecastingTool` is a typed tool in the existing Copilot registry:

- It calls the same forecasting services and returns structured facts, sources,
  and limitation text.
- It never asks a language model to calculate a value.
- Individual questions use `persist: false` so a chat question does not create a
  forecast snapshot.
- The tool exposes source links to `/org/{orgId}/forecasting`.
- The provider is the existing deterministic local engine (`local-deterministic`,
  `rule-template-v1`); no external provider exists.

## 11. Limitations (authoritative)

1. No trained model, no ML library, no model artifact, no training run.
2. No capacity, shift, or working-calendar configuration. No utilization is
   shown.
3. Days are UTC calendar days, not business days.
4. Intervals are empirical percentiles, not formal confidence intervals.
5. Delay risk is a historical frequency, not a calibrated probability.
6. No SLA or customer delivery commitment is modelled.
7. Blocker resolution time is not modelled; blocked work receives no point
   estimate.
8. Equipment state, material availability, and dependencies are not features.
9. Workcell membership is limited to explicit equipment links; operations
   without equipment are excluded and this is reported.
10. No automated structural-change detection, drift threshold, alert policy,
    automatic retraining, or model rollback exists. Monitoring reports observed
    values only.
11. Feedback is stored but not used for training.
12. An earlier snapshot is not silently refreshed. It stays immutable and is
    labelled when the source changed after generation; same-hour deduplication
    can suppress a new snapshot.
13. Backtesting is short-horizon (14 days) and per-organization; it is not a
    multi-year evaluation.

## 12. Verification

See `docs/evidence/forecasting/README.md` for screenshots, commands, test
counts, and the isolated database used for runtime evidence.
