# Finance Command Center (`Finance.tsx` overview section)

## What it shows (every figure traced to its source query)
- **Per-status invoice counts** (5× `GET /orgs/{id}/invoices?status=X&pageSize=1` totals —
  exact, bounded, no scans): Draft / Issued / PartiallyPaid / Paid / Cancelled.
- **Outstanding invoice count** = Issued + PartiallyPaid counts (both imply balance>0 by
  the status machine: PartiallyPaid by definition; Issued has no payments yet).
- **Period amounts** reuse the already-loaded forecast object (same source as the Totals
  section — no second computation): collected / overdue / expected / outstanding / undated
  per currency, with the `Truncated …(500+)` flag when capped.
- **Explicitly excluded**: all-time invoiced/received totals (would need unbounded scans;
  forecast caps at 500 with a disclosed flag — partial sums are refused as misleading).

## Drill-down (no silent context change)
Each count card links to the ledger with that status filter visibly applied
(`?invStatus=` in the URL + the filter form re-syncs to it via a same-value effect).
Scrolling targets the ledger anchor.

## Permissions
The page requires `finance.read` (route-level, unchanged); clinic users without it never
reach the command center. Counts inherit the same gate as the ledger (identical endpoint).
Suspended orgs: reads allowed, mutations stay blocked server-side.
