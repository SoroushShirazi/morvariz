# Feature 44 — Metric Dictionary

The catalog lives in `src/DentalLab.Application/Analytics/MetricCatalog.cs`
(`MetricCatalog.All`, version = `MetricVersions.Current` = **2**). Every figure on the
analytics surface and every executed report section cites one of these entries.

Legend for **Null / zero**: all catalog metrics are server-computed numbers; a missing
denominator or an excluded record is reported separately (counted) rather than shown as
`0`. "n/a" means the metric does not apply in that dimension, not zero.

## A. Cases and throughput

### `cases.active` — Active cases
- **Formula / unit:** count of cases whose status is not terminal; unit = cases.
- **Source:** `cases.Cases (Status)`.
- **Time basis:** current snapshot.
- **Exclusions:** Rejected, Cancelled, Completed.
- **Null / zero:** zero means there are genuinely no active cases in scope.
- **Aggregation:** count per scope; never averaged.
- **Permissions:** `cases.read`.
- **Limitations:** snapshot only — it is not a 30-day volume. UI label: **"Active cases (now)"**.

### `cases.completed` — Completed cases
- **Formula:** cases with `Status=Completed` whose decision timestamp falls in the window.
- **Source:** `cases.Cases (Status, DecidedAtUtc/UpdatedAtUtc)`.
- **Time basis:** decision timestamp in the window (UTC calendar days).
- **Exclusions:** rows without a decision timestamp are excluded **and counted**.
- **Permissions:** `cases.read`.
- **Limitations:** legacy rows may lack the timestamp; the exclusion count is disclosed.

### `tasks.by-state` — Production tasks by state
- **Formula:** task rows grouped by `Status`; `Kind=Rework` counted separately.
- **Source:** `cases.ProductionTasks (Status, Kind)`.
- **Time basis:** current snapshot.
- **Null / zero:** a state with no rows is omitted by grouping (not shown as `0`).
- **Permissions:** `tasks.read`.

### `units.completed` — Completed restoration units
- **Formula:** `Σ CaseLines.Quantity` for cases completed in the window.
- **Source:** `cases.Cases + cases.CaseLines (Quantity)`.
- **Time basis:** case decision timestamp.
- **Rule:** unit counts are never mixed with case counts or task counts.
- **Permissions:** `cases.read`.

### `ops.completed` — Completed operations
- **Formula:** `ProductionOperation` rows with `Status=Done` and `CompletedAtUtc` in window.
- **Source:** `cases.ProductionOperations`.
- **Exclusions:** operations without `CompletedAtUtc` excluded and counted.
- **Permissions:** `tasks.read`.

### `cycle.case-to-delivery` — Intake-to-delivery elapsed
- **Formula:** `DeliveredAtUtc − CreatedAtUtc` per case; median and p90 across samples.
- **Source:** `cases.Cases + dispatch.Shipments`.
- **Time basis:** both timestamps required; **calendar elapsed**, never business days.
- **Exclusions:** missing timestamps excluded and counted.
- **Null / zero:** `samples=0` means no measurable cases — the UI shows no median, not `0d`.
- **Permissions:** `cases.read + shipping.read`.
- **Limitations:** no working-hours invention; clock is elapsed time, not effort.

## B. Quality

### `inspections.total` — Inspections recorded
- **Formula:** count of `QualityInspection` rows created in the window.
- **Source:** `cases.QualityInspections (CreatedAtUtc)`.
- **Time basis:** `CreatedAtUtc` in window.
- **Limitations:** capped scans are disclosed as truncated.

### `inspections.fail-rate` — Fail rate
- **Formula:** `failed inspections ÷ total inspections` in the window; unit = percent.
- **Source:** `cases.QualityInspections (Verdict)`.
- **Null / zero:** **n/a** when the denominator is 0 (never `0%`).
- **Rule:** a failed inspection is not a defective product; one product may carry several.

### `ncr.open` — Open nonconformances
- **Formula:** nonconformance rows not in a terminal state (current snapshot).
- **Source:** `quality.Nonconformances (Status)`.
- **Limitations:** closed history requires case scans; the UI states this.

## C. Material and inventory

### `stock.onhand` — On-hand stock
- **Formula:** ledger sum per item/location; `AvailableNet = OnHand − active reservations`.
- **Source:** `inventory.StockMovements + Reservations`.
- **Time basis:** current snapshot.
- **Rule:** no hidden netting; in-transit posts immediately.
- **Unit:** declared units; unit-mixed totals are labeled informational.

### `material.consumed` — Recorded consumption
- **Formula:** `Σ (Consume + Waste)` movement quantities in the window.
- **Source:** `inventory.StockMovements (Type, CreatedAtUtc)`.
- **Time basis:** `CreatedAtUtc` in window.
- **Limitations:** unit-mixed sums are informational, never converted.

## D. Finance

### `invoices.by-status` — Invoices by status
- **Formula:** invoice rows grouped by `Status`; cancelled shown, never silently dropped.
- **Source:** `billing.Invoices (Status)`.
- **Time basis:** current snapshot (+ `IssuedAtUtc` for aging).
- **Currency rule:** per-currency buckets, never converted.

### `finance.outstanding` — Outstanding balance
- **Formula:** `Σ (Total − paid)` for Issued | PartiallyPaid invoices, **per currency**.
- **Source:** `billing.Invoices + Payments`.
- **Time basis:** current snapshot.
- **Exclusions:** cancelled invoices excluded; paid amount is derived, never stored.
- **Rule:** currencies are never mixed or converted; the result is receivables, **never revenue**.

## E. Customers, supply and branches

### `clinics.active-cases` — Active cases by clinic
- **Formula:** non-closed cases per clinic; `repeatOrdering` = clinics with more than one
  case in the window.
- **Source:** `cases.Cases (ClinicId)`.
- **Time basis:** window for the repeat flag; snapshot for active cases.
- **Permissions:** `crm.read + cases.read`.
- **Limitations:** volume is not satisfaction; no churn inference. UI labels:
  **"Active cases (now)"** and **"Cases in the last 30 days"** (previously both read "cases").

### `supplier.received` — Received quantity by supplier
- **Formula:** `Σ` matched receipt quantities per supplier.
- **Source:** `procurement.PurchaseOrders + Receipts`.
- **Time basis:** all history (caps disclosed).
- **Currency rule:** priced lines only for spend, per currency.
- **Limitations:** no performance ratings; no on-time claims without promised dates.

### `branches.cases` — Cases by branch
- **Formula:** non-closed cases per processing branch; `BranchId = NULL` means legacy
  unassigned scope.
- **Source:** `cases.Cases (BranchId)`.
- **Time basis:** current snapshot.
- **Limitations:** raw counts are not comparable across differently sized branches; no ranking.

## F. Governance

### `data-quality.findings` — Data-quality findings
- **Formula:** integrity-check hits by rule; observations, never repairs.
- **Source:** governance + module tables (read-only bounded scans).
- **Time basis:** detection timestamp.
- **Permissions:** `users.read`.

## G. Executed report sections

An executed report is a set of named sections produced by the dispatch table:

| Report type | Sections | Window used |
|---|---|---|
| `executive` | `executive` | service default (30d inside) |
| `production` | `tasks-by-state`, `throughput`, `cycle-times` | `from..to` (1…366d) |
| `quality` | `open-nonconformances`, `observation-coverage` | `from..to` |
| `material` | `stock-by-warehouse`, `consumption`, `traceability` | `from..to` |
| `finance` | `summary` | snapshot + branch filter |
| `clinic` | `cohorts` | `from..to` |
| `supplier` | `volumes` | snapshot + branch filter |
| `branch` | `comparison` | snapshot |

If a section cannot be computed (permission revoked, scope gate), it is stored as
`{"unavailable":"<error code>"}` and the code is listed in the report note. It is never
replaced by zeroes and never silently omitted.

## H. Metric versioning

`SavedReport.MetricVersion` pins the version a definition was written against (currently
2). Execution reports the pinned version and the current catalog version in the note;
the catalog itself derives its version from the same constant. Changing a formula
requires a version bump — old reports are never silently reinterpreted.
