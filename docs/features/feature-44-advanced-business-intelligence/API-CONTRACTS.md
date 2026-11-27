# Feature 44 — API Contracts

Base group: `/api/v1/orgs/{orgId}/analytics`. All endpoints require authentication and
the membership middleware resolves `MembershipContext` from validated claims plus fresh
database state. `orgId` must equal `ctx.OrgId`; a foreign org id is a blind `403`
never a `404` that confirms existence.

Errors use the shared Problem Details factory:
`validation` (400), `forbidden` (403), `not-found` (404), `conflict` (409),
`authentication-failed` (401). No stack traces or internal identifiers are returned.

## Permission changes

| Endpoint | Before | After |
|---|---|---|
| `GET /analytics/metrics` | any authenticated member | `perm:reports.view` |

## Saved reports (extended)

### `GET /analytics/reports`
- **Auth:** `perm:reports.view`.
- **Response:** array of
  `{ reportId, name, reportType, dimension, filtersJson, metricVersion, updatedAtUtc, ownerMembershipId, isShared }`.
- **Semantics:** the caller's own reports **plus** reports shared to the organization.
  Other members' private reports are invisible (not even their names).

### `POST /analytics/reports`
- **Auth:** `perm:reports.view`. Body:
  `{ name, reportType, dimension?, filtersJson? }`.
- **Validation:** name 2–200; one of the 8 report types; dimension in the approved set;
  filters must be a JSON object with only `branchId|clinicId|supplierId|status|from|to`
  and ISO dates.
- **Response:** `201` with the saved definition (owner = caller).

### `DELETE /analytics/reports/{reportId}`
- **Auth:** `perm:reports.view`; owner or `users.manage`.
- **Effect:** removes the definition, its schedules and its run artifacts.
- Suspended organizations block the write.

### `POST /analytics/reports/{reportId}/share`
- **Auth:** `perm:reports.view`; owner or `users.manage`.
- **Body:** `{ "shared": true|false }`.
- **Effect:** flips organization visibility; audits `analytics.report.shared` /
  `analytics.report.unshared`.
- **Response:** updated definition.

## Execution and history

### `POST /analytics/reports/{reportId}/execute`
- **Auth:** `perm:reports.view`; readable definition (owner, shared, or `users.manage`).
- **Body:** `{}` (filters come from the saved definition; the caller cannot override them).
- **Response:**
  ```json
  {
    "runId": "…",
    "report": {
      "reportId": "…", "name": "…", "reportType": "production", "dimension": "branch",
      "filters": { "branchId": null, "clinicId": null, "supplierId": null, "status": null,
                   "from": "2026-01-01", "to": "2026-12-31" },
      "generatedAtUtc": "…", "metricVersion": 2, "note": "…",
      "sections": [ { "name": "throughput", "data": { … } } ]
    }
  }
  ```
- **Semantics:** a network-visible artifact (`ReportRun`) is written; the run status is
  `Succeeded` or `Failed`. On failure the error is returned and the failed artifact is
  kept for the history.
- **Branch scope:** a branch-scoped member always executes with their own branch; the
  saved `branchId` is replaced, not merged.
- **Errors:** `validation` for an inverted `from > to`; `forbidden` for a private report
  of another member; `not-found` for a foreign/cross-org id.

### `GET /analytics/reports/{reportId}/runs`
- **Auth:** `perm:reports.view`; readable definition.
- **Response:** array of
  `{ runId, reportId, status, scheduledRun, hasResult, error, createdAtUtc, completedAtUtc }`,
  newest first, **maximum 50**.
- `hasResult=false` means no snapshot is stored (failed/queued); it is not an empty report.

### `GET /analytics/reports/{reportId}/runs/{runId}`
- **Auth:** `perm:reports.view`; readable definition.
- **Response:** `{ runId, reportId, status, scheduledRun, error, createdAtUtc, completedAtUtc, resultJson }`.
- `resultJson` is the stored `ExecutedReport` snapshot (null until succeeded). A run of
  another report or organization is a blind `404`.

## Server-side export

### `GET /analytics/reports/{reportId}/export?format=csv`
- **Auth:** `perm:reports.export`. `format` must be `csv` (default); anything else is
  `validation`.
- **Effect:** executes the saved definition exactly as
  `POST …/execute` would (same filters, same branch scope), keeps the artifact, audits
  `analytics.report.exported`, then returns
  `text/csv; charset=utf-8` with `Content-Disposition`.
- **Format:** UTF-8 BOM; header `section,path,value`; metadata rows under `report`;
  nested objects/arrays flattened with dot/bracket paths; strings starting with
  `= + - @ TAB CR` guarded with a leading `'`; numbers preserved verbatim; RFC-4180
  quoting; CRLF line endings.
- **Safety:** the file never contains rows the caller could not see in the executed
  result, and never contains another organization's data.

## Schedules

### `POST /analytics/reports/{reportId}/schedules`
- **Auth:** `perm:reports.schedule`; owner or `users.manage`; readable definition.
- **Body:** `{ "frequency": "Daily" | "Weekly" }`.
- **Semantics:** upserts the caller's single schedule for this report and resets the
  next run (`Daily` → next 06:00 UTC; `Weekly` → next Monday 06:00 UTC).
- **Response:** `{ scheduleId, reportId, frequency, enabled, nextRunAtUtc, createdAtUtc }`.

### `GET /analytics/reports/{reportId}/schedules`
- **Auth:** `perm:reports.view`; readable definition.
- **Response:** array of the same schedule shape.

### `PATCH /analytics/reports/schedules/{scheduleId}`
- **Auth:** `perm:reports.schedule`; owner or `users.manage`; same organization.
- **Body:** `{ "enabled": true|false }`. Enabling recomputes the next occurrence.
- **Response:** `200` empty.

### `DELETE /analytics/reports/schedules/{scheduleId}`
- **Auth:** same as PATCH. Removes the schedule; existing artifacts remain until the
  report itself is deleted.

## Background contract

- Job type: `report.run`.
- Payload: `{ reportId, scheduleId, membershipId, dueAtUtc }` (the tenant comes from
  the queue row, never the payload).
- The handler rebuilds permissions from live membership/role state; a revoked or
  suspended actor fails the job (`conflict`) instead of executing with stale rights.
- Idempotency key: `report-schedule:{scheduleId}:{dueAtUtc:O}`; a successful run for the
  same due instant prevents duplicate artifacts on redelivery.
