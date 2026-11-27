# Feature 44 — Known Limitations

These are honest gaps, not planned marketing. Each states what is missing, why, and
what would be required next.

## 1. Long-range analytical history / warehouse — partially addressed

The audit names "no long-range store/warehouse". Feature 44 adds a **bounded execution
artifact store** (`ReportRun`, latest 50 per report) so scheduled and manual runs are
retrievable. It does **not** build a warehouse or reconstruct historical states: the
source system has no event history for most metrics (statuses are mutable, some
timestamps are missing), so a warehouse would fabricate history. A real long-range store
needs event sourcing/CDC for the authoritative entities first.

**Next action:** define the analytical event model + retention, then an incremental
projection. Until then, trends beyond the existing live windows are not available.

## 2. Scheduled alerting — not started

`docs/audits/...-AUDIT.md` §H also lists "scheduled alerting". No threshold model,
alert recipient model, or alert transport exists in the repository; Feature 49
("Operational Observability & Recovery") owns alerting. Adding a proprietary alert
engine here would duplicate Feature 49 and invent semantics. Documented as Not Started
in the acceptance matrix.

**Next action:** Feature 49 defines metric thresholds/destinations; Feature 44 can then
emit execution signals to it.

## 3. Delivery channel is in-app only

Scheduled artifacts notify the owner through the existing in-app notification inbox
(`report-ready`). There is no e-mail/PDF delivery: the repository has no report e-mail
pipeline, and the in-app channel is the only wired notification transport for staff.
Exports are downloaded by the user on demand.

**Next action:** reuse the existing notification sender infrastructure once an e-mail
report attachment policy is approved.

## 4. Export format is CSV only

The canonical gap was "server-side export", delivered as CSV. PDF/XLSX generation is not
implemented; no spreadsheet/PDF library was added. CSV is the established export format
in the product (`Reports.tsx`, audit exports).

## 5. Schedule model is deliberately small

Daily (06:00 UTC) and weekly (Monday 06:00 UTC) only, one schedule per report per owner.
No monthly cadence, per-organization timezone, custom hour, or multiple recipients.
Extending this needs an explicit timezone policy per branch/organization (the repository
stores an organization timezone but analytics time semantics are UTC).

## 6. Background execution depends on the worker host

`ReportScheduleMonitor` and `JobRunner` are hosted services in the API process. If the
API is not running, schedules do not advance. There is no separate worker deployment.

## 7. Run history UI shows bounded snapshots

The card renders the latest run result and up to the last 50 history rows. Large section
arrays are previewed (first 6 rows/6 columns) rather than paginated; the full snapshot is
available through the artifact endpoint (`resultJson`) and through CSV export. There is
no dedicated run-detail page or paging beyond the 50-row cap.

## 8. No arbitrary query builder / BI connector

The audit also notes "no BI/warehouse connector" and "no arbitrary query builder" in the
current state. These are **not** in §H remaining work and were not invented. Reports
compose the existing governed services over approved dimensions only.

## 9. Permission-denied UI is server-driven

The frontend shows actions and relies on the API `403` (rendered by `ErrorBox`). There is
no client-side permission hiding for report actions, consistent with the rest of the
product. Consequently, browser evidence for denied actions cannot be captured with the
owner account used for E2E; negative authorization is proven by integration tests.

## 10. Metric catalog entry count is unchanged

The 17 existing definitions were not expanded; Feature 44 executes them rather than
adding new metrics. If new metrics are needed, they must be added to `MetricCatalog`
with a version bump (old saved reports are never silently reinterpreted).

## 11. No performance claims beyond measurement

Measurements in TESTING-AND-VERIFICATION are from the local test environment with small
synthetic datasets. No production-scale benchmark was run, and no official target exists
in the repository.
