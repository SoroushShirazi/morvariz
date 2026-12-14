# Feature 44 — Architecture

## 1. Position in the product

Feature 44 is a **reporting layer over existing analytics**, not a second analytics
engine and not a warehouse.

```
SavedReport (definition)
   │  filtersJson: {branchId?, clinicId?, supplierId?, status?, from?, to?}
   │  reportType: executive|production|quality|material|finance|clinic|supplier|branch
   ▼
ReportExecutionService ── dispatch ──► ExecutiveService / ProductionAnalyticsService /
   │                                   Quality / Material / Finance / Clinic /
   │                                   Supplier / Branch analytics services
   │                                   (same formulas as the dashboards)
   ▼
ExecutedReport (sections + generatedAtUtc + metricVersion + note)
   ├── ReportRunService.ExecuteNowAsync  → ReportRun artifact (manual)
   ├── ReportCsvExporter                 → server CSV (long-form, guarded)
   └── ReportRunService.RunScheduledAsync → ReportRun artifact + notification
```

The dispatch table is exhaustive for the eight supported `ReportTypes`; an unknown
type fails validation instead of returning an empty report.

## 2. Components

| Component | Layer | Responsibility |
|---|---|---|
| `ReportExecutionService` | Application | Parse/validate filters, load readable definition, enforce branch override, dispatch, compose `ExecutedReport` |
| `ReportRunService` | Application | Artifact lifecycle, bounded history, schedules, due enqueue, scheduled execution, notification, audit |
| `ReportCsvExporter` | Application (pure) | Deterministic long-form CSV, BOM, formula guard, precision preservation |
| `ReportService` (extended) | Application | Visibility (own + shared), sharing, deletion cleanup |
| `IReportRunStore` / `IReportScheduleStore` | Application ports | Persistence seams |
| `ReportRunStore` / `ReportScheduleStore` | Infrastructure | Thin EF wrappers with tracker-aware deletes |
| `ReportScheduleMonitor` | Infrastructure | Calendar passage → `EnqueueDueAsync`; no inline execution |
| `ReportRunJobHandler` | Infrastructure | `report.run` job → `RunScheduledAsync`; tenant scope from queue |
| `BackgroundService` infrastructure | Existing | `JobRunner` retries, backoff, dead-lettering |

## 3. Execution semantics

- Window: `from` defaults to `to − 30d`; `to` defaults to today (UTC). The number of
  days is `to − from + 1`, clamped to 1…366. The window is **calendar days in UTC**;
  no DST adjustment can move a record into another reporting day.
- A branch-scoped member (`ctx.BranchId` set) always executes with their own branch,
  regardless of the saved filter. An org-wide member uses the saved `branchId`.
- Permission/scope failures are returned as explicit unavailable sections in the
  artifact (`{"unavailable":"<code>"}` with the section name and error code in the
  note). They are never silently dropped and never leak unauthorized data.
- `ExecutedReport.MetricVersion` is the current catalog version; the note also states
  the pinned saved version, so an old report is never silently reinterpreted.

## 4. Schedule semantics

- Frequencies: `Daily` (next 06:00 UTC) and `Weekly` (next Monday 06:00 UTC).
  Deterministic and UTC-fixed; the same instant is used for idempotency keys.
- One schedule per `(report, owner)`; scheduling again upserts frequency and resets the
  next run. Only the owner or a manager (`users.manage`) may schedule, change or remove.
- `EnqueueDueAsync` advances `NextRunAtUtc` and enqueues
  `report.run` with key `report-schedule:{scheduleId}:{dueAtUtc:O}`. If the process
  dies between enqueue and advance, the same key returns the same job next pass.
- `RunScheduledAsync` rebuilds the actor context from **live membership, role and
  organization state**; a revoked membership or suspended organization fails the run.
  It is idempotent per `(membership, report, due instant)`.
- Delivery: in-app notification `report-ready` (category `analytics`), deduped on the
  run id.

## 5. Run history and retention

`ReportRuns` stores a JSON snapshot of each execution (manual and scheduled) plus
status, error, trigger, timestamps and rowversion. History is capped at **50 rows per
report** (`ReportRunService.HistoryCap`) and pruned in the same write. Deletion of a
report removes its schedules and runs.

This is a **bounded execution log**, not a long-range analytical store. See
KNOWN-LIMITATIONS for the history-store gap the audit names.

## 6. Export path

```
HTTP GET /reports/{id}/export?format=csv
   → reports.export permission
   → ExecuteNowAsync (saved filters + caller scope, artifact kept)
   → ReportCsvExporter.ToCsv
   → 200 text/csv; charset=utf-8, Content-Disposition filename
```

Long-form schema (`section,path,value`) is lossless for the executed snapshot and
survives heterogeneous section shapes. Numbers keep their raw invariant text; text
cells are guarded when they start with `= + - @ TAB CR`; commas/quotes/newlines are
RFC-4180 escaped; the file starts with a UTF-8 BOM so Excel opens it correctly.

## 7. Freshness and consistency

- Every executed result carries `generatedAtUtc`. There is no cache, no stale TTL and
  no asynchronous materialization for on-demand runs: figures come from the same live
  queries the dashboards use.
- Scheduled artifacts are snapshots; the UI labels the generation time and the history
  is explicitly a log of past executions.
- No read model or warehouse was introduced: the current workload does not justify it,
  and the audit's remaining-work list does not require one.

## 8. Boundaries with neighbouring features

| Feature | Boundary |
|---|---|
| 42 Commercial intelligence | Price lists, agreements, revenue analysis stay in Feature 42; Feature 44 only executes/aggregates existing services |
| 43 Multi-branch | Branch identity/administration stays in Feature 43; Feature 44 consumes `ctx.BranchId` as a data scope |
| 45 SaaS entitlements | No billing/trials/quota engine here; quotas are not invented |
| 46–50 | Partner API, audit/governance, identity, observability, release readiness keep their infrastructure; Feature 44 uses the existing audit writer, job queue, notification service and OTel counters |

## 9. Performance notes

- Execution reuses bounded analytics queries (each service already caps scans and
  discloses truncation). No unbounded aggregation was added.
- History reads are indexed by `(OrgId, ReportId, CreatedAtUtc)` and capped at 50.
- Schedule scans are indexed by `(Enabled, NextRunAtUtc)` and capped at 100 per pass.
- The export materializes the same executed snapshot already returned to the caller;
  it does not stream a separate unbounded query.
- Measurements are recorded in TESTING-AND-VERIFICATION; no target is claimed as an
  official requirement.
