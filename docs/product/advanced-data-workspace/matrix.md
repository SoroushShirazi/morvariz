# Module Integration Matrix (MP07)

| Module | Filters | Sorting | Saved views | Columns | Inspector | Bulk | Export | Verified |
|---|---|---|---|---|---|---|---|---|
| Cases | typed selects+search+sort, URL-committed (pre-existing) | server allowlist `due/created/number` (pre-existing) | FilterViews local + **new defaults** | **new: visibility/order, persisted, mandatory id** | **new panel + canonical link** | N/A — no domain bulk endpoint (deliberate, not built) | **new: filtered CSV ≤1000, approved fields, formula-guarded** | mp07 E2E + shots |
| Queue tasks | typed selects incl. undated/overdue (pre-existing) | server allowlist `due/priority/created` (pre-existing) | server task-views, owner-private (pre-existing, unchanged) | **new: visibility/order, persisted** | **new panel + task anchor link** | pre-existing `/tasks/bulk` (per-record validation, preview, per-record result) — wired to columns/selection, headers+names localized | pre-existing 200-cap CSV (headers+names localized this wave) | mp07 E2E (execute+result) + shots |
| Desk tickets | typed filters (pre-existing) | fixed newest (server) | FilterViews local + defaults (inherited) | — (out of scope this slice) | — | N/A (no domain endpoint) | — (none pre-existing) | inherited default-view behavior via shared component |
| Finance ledger | namespaced filters (pre-existing) | fixed newest (server) | FilterViews local + defaults (inherited) | — | inline expand (pre-existing) | N/A | pre-existing ledger CSV (unchanged) | unchanged |
| Inventory/Equipment/Assets/Knowledge/Reports | typed lists (pre-existing) | fixed/server allowlists | FilterViews where present (equipment) + defaults | — | LinkedDocs/FilePreview/inline (pre-existing) | N/A (assets bulk-download is client-side per-file, unchanged) | pre-existing per-module CSVs (unchanged) | unchanged |

Grouping: intentionally NOT implemented — no backend grouping/aggregation exists, and client-side grouping of one page would misrepresent totals (documented, not a silent gap). Multi-sort: server contracts allow one sort key; not faked client-side. Density: global display pref (existing) governs all modules.
