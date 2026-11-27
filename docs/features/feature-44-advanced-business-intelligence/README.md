# Feature 44 — Advanced Business Intelligence

**Group 6 — Commercial / Enterprise · Feature 44 · Advanced Business Intelligence**

This folder is the executable record of Feature 44: what the authoritative roadmap
asks for, what existed before, what was implemented, how it is secured, and the
evidence that it works.

## Authoritative sources

| Source | Location | Role |
|---|---|---|
| 50-feature audit | `docs/audits/DENTALLAB-OS-50-PREMIUM-ENTERPRISE-IMPLEMENTATION-AUDIT.md` §Feature 44 (line 1573) | Current implementation inventory + **G. Problems** + **H. Remaining work** |
| Official backlog | `docs/audits/DENTALLAB-OS-50-FEATURE-BACKLOG.md` §P1-08 (Feature IDs 44, 45) | Reporting half: "report execution/schedule/server export"; acceptance "scheduled report artifact" |
| Batch 94 evidence | `docs/product/batch-94/*` | Existing metric/analytics semantics |

The repository contains **no numbered component list** for Feature 44. The canonical
scope is the audit's remaining-work list (7 items). Feature 45 items inside P1-08
(billing, trials, quotas, platform admin) were **not** absorbed. See
[DISCOVERY.md](DISCOVERY.md) and [TRACEABILITY.md](TRACEABILITY.md).

## What Feature 44 delivers

1. **Report execution** from saved definitions — `ReportExecutionService` parses the
   validated `FiltersJson` and dispatches to the same analytics services the dashboards
   use. No formula is duplicated.
2. **Scheduled reports** — `ReportSchedule` (Daily/Weekly at 06:00 UTC) +
   `ReportScheduleMonitor` (BackgroundService) + durable `report.run` job +
   `ReportRunJobHandler`; each run stores a `ReportRun` artifact and notifies the owner.
3. **Server-side export** — `GET …/reports/{id}/export?format=csv` with
   `reports.export`, the saved filters, the caller's scope, UTF-8 BOM and a
   spreadsheet formula-injection guard.
4. **Report sharing** — `SavedReport.IsShared`; shared reports become visible to
   organization members with `reports.view`; private reports stay owner-only.
5. **Bounded run history** — latest 50 `ReportRun` rows per report, pruned on write;
   deletion of a report removes its artifacts and schedules.
6. **Metric consistency** — `/analytics/metrics` now requires `reports.view`;
   `MetricCatalog.Version` derives from `MetricVersions.Current`; the ambiguous
   "cases" KPI labels were split into active-snapshot vs 30-day-window labels.

## Documents

| Document | Contents |
|---|---|
| [DISCOVERY.md](DISCOVERY.md) | Authoritative source discovery, gap verification |
| [TRACEABILITY.md](TRACEABILITY.md) | Requirement → implementation → evidence matrix |
| [ARCHITECTURE.md](ARCHITECTURE.md) | Execution/schedule/export architecture and boundaries |
| [METRIC-DICTIONARY.md](METRIC-DICTIONARY.md) | All 17 catalog metrics: formula, source, time, exclusions, nulls |
| [API-CONTRACTS.md](API-CONTRACTS.md) | Every new/changed endpoint and its semantics |
| [DATABASE-AND-MIGRATIONS.md](DATABASE-AND-MIGRATIONS.md) | M121 tables, indexes, retention, recovery |
| [SECURITY-AND-ISOLATION.md](SECURITY-AND-ISOLATION.md) | Permission matrix, tenant/branch isolation, export safety |
| [UI-UX-VERIFICATION.md](UI-UX-VERIFICATION.md) | Workspace, states, RTL/LTR, responsive evidence |
| [TESTING-AND-VERIFICATION.md](TESTING-AND-VERIFICATION.md) | Exact commands and actual results |
| [KNOWN-LIMITATIONS.md](KNOWN-LIMITATIONS.md) | Honest gaps and why they remain |
| [FINAL-REPORT.md](FINAL-REPORT.md) | Component acceptance matrix + final evidence |
| `evidence/` | Genuine browser screenshots at 390/768/1280/1440 |

## Operational notes

- Scheduled reports run at **06:00 UTC** (weekly: Monday). The monitor interval is
  `Analytics:SchedulerIntervalSeconds` (default 300, clamped 30–3600); set
  `Analytics:SchedulerEnabled=false` to stop it (focused test hosts do this).
- Durable jobs use the existing queue (`JobRunner`); a scheduled run is idempotent per
  `(schedule, due instant)`, so at-least-once delivery cannot duplicate an artifact.
- Applying migrations: `DENTALLAB_DESIGN_CONNECTION=<test db>` then
  `dotnet ef database update` (see DATABASE-AND-MIGRATIONS). Production was not touched.
