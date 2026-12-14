# Reporting and Export

## What exists and is reused
- Forecast CSV (client-side, per loaded forecast) and statement CSVs (ClinicDetail, Reports)
  predate this batch and are untouched.
- Invoice PDF (`GET /invoices/{id}/pdf`, server-rendered from the authorized read model)
  reused in overview-adjacent rows, detail drawer, and forecast lines.

## New: ledger CSV export (the only new export)
- **Scope**: the SAME filtered query the ledger shows (clinic/status), paged server-side
  (`pageSize=200`, max 5 pages = 1000 rows) with a disclosed cap note row when truncated.
- **Safety**: permission inherited (same `finance.read` endpoint); tenant/org pinned by the
  query; `csvCell` formula-injection guard (leading `=+-@`/tab/CR quoted); localized headers
  (invoice/ clinic/case/status/total/paid/balance keys, ×4 locales); UTF-8 BOM; filename
  encodes the active filter (`ledger-{status}-{clinic}.csv`).
- **Empty exports**: an empty result still exports the header row (never a bare file).

## Period behavior (no fake comparisons)
- The forecast window (`from/to`, default today/+30d) is the single declared period for
  collected/expected/overdue figures; the overview states its source explicitly
  (`finOverviewHint`). No current-vs-previous auto-comparison was built: period semantics
  differ per metric (payment date vs due date vs issue date), and labeling a second window
  "comparison" without settled semantics would mislead. Documented as a future decision.
