# Invoice Management Improvements (`Finance.tsx` ledger + detail drawer)

1. **Page-size selector** (Batch67 pattern, `?invSize=`, 10/25/50/100) replacing the fixed 20.
2. **Draft/status filter sync**: applied URL filters now reflect back into the filter form
   (same-value effect), so command-center drill-downs and shared links never show a stale draft.
3. **Invoice detail drawer** (per row, `GET /invoices/{id}`): number + status pill, clinic/case
   deep links, subtotal/discount/total/paid/balance (server-computed, never recalculated),
   issued/due/created dates, cancel reason when present, full line list, full payment history
   (method/reference/amount/date + roster-resolved recorder with id-prefix fallback), PDF button.
4. **Ledger CSV export**: bounded full-filter export (same filtered query, pageSize 200,
   max 5 pages = 1000 rows, disclosed cap note), localized headers, `csvCell` formula-injection
   guard (established shared helper), UTF-8 BOM filename `ledger-{status}-{clinic}.csv`.
5. **Distinct accessible names** for the 5 drill-down buttons and per-row detail buttons
   (`View details: {status|number}`) — also a real screen-reader fix.
6. **Outstanding pill per row** (balance>0 warn, else mute) from the persisted DTO balance.

Unchanged by design: creation/issue/cancel/record-payment stay on the case page where
snapshot validation lives; no second invoice table; no new business rules; validation and
409 handling reuse the existing mutation/error pipeline.
