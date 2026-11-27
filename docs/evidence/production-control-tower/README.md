# Phase 29 — Production Control Tower evidence

Runtime evidence was captured against an isolated API built from this worktree
(`127.0.0.1:5311`), Vite on `127.0.0.1:5312`, and the dedicated database
`DentalLabOs_Test_Mp26` (M105). The browser journey seeds a synthetic
organization through the real API (one accepted case, one completed task, one
open overdue task, one blocked task, one active quality hold) and then drives
the real page. No patient, clinic, clinician or manufacturer data is used.

## What this tower actually is

A **read-only** operational composition over the authoritative source tables:

- `cases.Cases` — status, priority, due date, branch, accept time.
- `cases.ProductionTasks` — status, kind, priority, due date, assignment,
  created/started/completed timestamps, block reason (`StatusNote`).
- `quality.QualityHolds` — active holds scoped to a Case or Task (resolved to
  the case for branch scoping).

No projection, cache, event subscription, schedule or write path was added.
Every aggregate is computed from the source rows on request, so freshness is
honest: `dataSource = live-source-tables`, `refreshMode = on-request`.

There is **no production-stage entity** in Morvariz. The tower therefore
does **not** invent stages, work centers, capacity or utilisation. "Production
flow" is the real task lifecycle (`Open → InProgress → Blocked → Completed`/
`Cancelled`), and work areas are the real dimensions that exist: assignee and
branch.

## Metric catalog (`ct-metrics-v1`)

| Key | Grain | Definition | Source | Window | Limitation |
|---|---|---|---|---|---|
| `work.open` | task | status ∈ {Open, InProgress, Blocked} | ProductionTasks | current | — |
| `work.waiting` | task | status = Open (not started) | ProductionTasks | current | — |
| `work.active` | task | status = InProgress | ProductionTasks | current | — |
| `work.blocked` | task | status = Blocked; reason = `StatusNote` | ProductionTasks | current | task blocks only; quality holds reported separately |
| `work.overdue` | task | open task with `DueDate < business date` | ProductionTasks | current | undated tasks excluded (shown in data quality) |
| `work.due-soon` | task | open task with `DueDate ∈ [today, today+N]` | ProductionTasks | current | N is user-selected (3/7/14) and returned in the payload |
| `work.unassigned` | task | open task with no `AssignedMembershipId` | ProductionTasks | current | not treated as a blocker |
| `work.rework-open` | task | open task of kind `Rework` | ProductionTasks | current | rework is not inferred from repeat stage visits |
| `work.completed` | task | `CompletedAtUtc` inside the selected period | ProductionTasks | 7/30/90 days | — |
| `cases.active` | case | status = Accepted, counted once per case | Cases | current | Draft/Submitted/Rejected/Cancelled excluded |
| `cases.overdue` | case | Accepted with `DueDate < business date` | Cases | current | cases without a due date excluded |
| `quality.active-holds` | hold | `QualityHold.Status = Active` resolving to a case in scope | QualityHolds | current | asset/shipment holds have no case link and are excluded |

Drill-down uses the **same filter** as the metric:

- `work.*` → `GET /production-control/work-items?state=…`
- `cases.active|overdue` → `GET /production-control/cases?state=active|overdue`
- `quality.active-holds` → the blocker table in the payload

Reconciliation is tested: card totals equal the list totals
(`Overview_Counts_Are_Real_And_Drilldown_Reconciles`).

## History and export

- **Completion trend** (`trend`): daily counts of task completions
  (`CompletedAtUtc`) and case acceptances (`DecidedAtUtc`) inside the selected
  7/30/90-day window, rendered as bars with an accessible table alternative.
  This is real recorded history. **WIP history does not exist** and is not
  fabricated; the payload and UI state that explicitly.
- **CSV export** (`GET /production-control/export`): authorized with
  `perm:production.export` plus the same `tasks.read`/`cases.read` checks. It
  reuses the exact drill-down filter and scope, is capped at 5,000 rows, and
  writes metadata (generated time, org, branch, grain, state, period, due-soon
  threshold, definition version, data source, search) before the header row.
  UTF-8 BOM is included so Persian text opens correctly in Excel.

## Scope, branch and permissions

- Route: `/org/{orgId}/control-tower`, navigation under **Production**
  (`perm:tasks.read`).
- API group: `/api/v1/orgs/{orgId}/production-control/*`; each route requires
  `perm:tasks.read` and the service additionally requires `cases.read`.
- A member with a fixed `BranchId` is always scoped to that branch, even if a
  different `branchId` is supplied (rejected with 403). An org-level user may
  pass any branch of the organization; unknown branches are 404.
- Branch is derived from `Case.BranchId`; tasks follow their case. Cases with no
  branch are excluded from a branch-scoped view and shown as
  `cases.missing-branch` for org-level users.
- Organization isolation is enforced by explicit `OrgId` filters (and covered by
  a test); no client-supplied tenant is trusted.

## Data quality surfaced to the user

`ControlDataQuality` reports (and the UI lists) only gaps that exist in the data:

- accepted cases without a due date,
- accepted cases without a branch,
- open tasks without an assignee,
- open tasks without a due date.

The overview shows "Some metrics are limited by missing data." when any is
present; it never renders missing data as zero.

## Screenshots (real runtime)

| File | Shows |
|---|---|
| `ct-overview-en.png` | Command header, scope/period/due-soon filters, 8 metric cards, flow, queue by assignee, data quality |
| `ct-trend-en.png` | Completion trend with real daily history, accessibility table toggle and the no-stage-timestamp note |
| `ct-drilldown-en.png` | Overdue metric drill-down: same filter, case link, status, assignee, due date, age |
| `ct-stale-en.png` | Refresh failure: last snapshot preserved, error surfaced, timestamp unchanged |
| `ct-mobile-en.png` | 390×844 layout |
| `ct-rtl-fa.png` | Persian RTL with Jalali timestamps and localized metric text |

## APIs

| Method | Route | Purpose |
|---|---|---|
| GET | `/api/v1/orgs/{orgId}/production-control/overview?branchId&days&dueSoonDays` | Metrics, flow, queues, attention preview, blockers, branches, recent movement, data quality, freshness |
| GET | `/api/v1/orgs/{orgId}/production-control/work-items?state&search&branchId&dueSoonDays&days&page&pageSize` | Paginated task drill-down; states `open, waiting, active, blocked, overdue, dueSoon, unassigned, rework, completed` |
| GET | `/api/v1/orgs/{orgId}/production-control/cases?state=active|overdue&search&branchId&page&pageSize` | Paginated case drill-down with open/total task counts |
| GET | `/api/v1/orgs/{orgId}/production-control/export?grain=work|case&state&search&branchId&days&dueSoonDays` | CSV export of the same filtered view (`perm:production.export`) |

Both lists are server-paginated (max 100 per page) and searchable by case number
or task title.

## Automated evidence

| Command | Result |
|---|---|
| `dotnet build DentalLab.slnx --nologo -v q` | Build succeeded, 0 warnings, 0 errors |
| Unit tests | **390 passed** |
| Architecture tests | **10 passed** |
| Integration suite on `DentalLabOs_Test_Mp26` | **689 passed**, 0 failed (6 new Control Tower tests) |
| `npx tsc --noEmit` | No errors |
| `node scripts/check-i18n.mjs` | 4 locales, 0 problems |
| Frontend unit tests | **27 passed** |
| Frontend production build | Success (pre-existing chunk-size warning only) |
| MP29 Playwright E2E | **1 passed**, 0 failed (7.1 s) — includes CSV download, stale-refresh recovery, mobile and RTL |
| App-shell / nav-scope regression | **6 passed** (nav pin updated 39 → 49 to include Phase 28/29 destinations) |

Focused integration tests:

1. `Overview_Counts_Are_Real_And_Drilldown_Reconciles`
2. `Branch_Scope_Is_Resolved_Server_Side_And_Isolated`
3. `Tenant_Isolation_And_Invalid_Filters_Are_Rejected`
4. `Quality_Hold_And_Data_Quality_Are_Reported_Without_Mutation`
5. `Completed_Period_And_Search_Use_Real_Records`
6. `Trend_And_Export_Use_The_Same_Real_Filter`

Performance measured in the browser (Chromium, isolated local API, synthetic org):
overview XHR **47 ms / 68 ms** (initial + post-refresh), work-item drill-down
**9 ms / 12 ms** (search reload). Server-side request durations for the same run
were 10–269 ms across 18 overview calls. These are local measurements, not an SLA.

## Database

No migration. Phase 29 adds **no table, column or index**; the tower reads the
existing M104/M105 schema. Test database remains at
`20261108194428_M105_AutomationCancellation`; `DentalLabOs_Dev` remains at
`M103_UniqueEmail` and was not touched.

## Known limitations (reported, not hidden)

- **No production stage model.** The tower shows task lifecycle, not physical
  production stages; it does not claim otherwise.
- **No queue-entry timestamp.** Age is measured from task creation and labelled
  "Age (days)"; this is not the time spent at a specific station.
- **No capacity, utilisation, risk score or SLA.** None is invented.
- **No WIP history.** There are no WIP snapshots, so no WIP trend chart exists;
  the implemented trend is completed throughput (`CompletedAtUtc`) and
  acceptances (`DecidedAtUtc`) per day. This limitation is shown in the UI.
- **Refresh is on request.** There is no SignalR/SSE feed; the header says
  "Live query" and shows the generation timestamp, not a fake real-time badge.
  A snapshot older than five minutes is flagged stale, and a failed refresh
  keeps the last snapshot visible with an error.
- **Business date is the UTC date**, consistent with the existing quality
  metrics service; the organization timezone is displayed but not used for the
  date boundary.
- **Asset/shipment holds are excluded** from the blocker list because they have
  no case link (and could belong to another branch).
- **Export is bounded** to 5,000 rows per request and reflects only the current
  filtered grain; there is no scheduled export, saved view or AI summary. No LLM
  is configured, so no generated narrative is offered.
