# Known Limitations and Business Decisions

1. **No all-time invoiced/received totals**: would require unbounded invoice scans; the
   forecast cap (500, disclosed) makes partial sums misleading. Command center shows exact
   counts + windowed forecast amounts instead. A bounded totals endpoint is a future backend
   decision, not a UI computation.
2. **No payment search endpoint**: payments surface per invoice only. A global payment list
   would need a new contract — deferred (detail drawers cover visibility).
3. **No statement date ranges / paging params**: the statement endpoint is point-in-time,
   cap 500 with `Truncated` flag. Consumed as-is with the flag surfaced.
4. **Aging uses UTC-day boundaries** (documented in UI copy scope): org-local timezone
   conversion for boundary days is not implemented; boundary interpretation is disclosed.
5. **Undated invoices have amounts but no bucket counts** (no undated line list endpoint);
   shown as per-currency amounts only.
6. **Single-currency-per-invoice enforced; no FX, tax, discounts-after-issue, refunds,
   credits, or dunning** — missing business decisions, not oversights. No rule invented.
7. **Partial payments share one due date** (per-invoice, not per-installment) — aging uses
   the remaining balance against that date.
8. **No period-over-period comparison**: collected/overdue/expected use different source
   dates; a naive second window would mislead. Deferred pending settled semantics.
9. **Workbench intentionally finance-free** (unpaid ≠ assigned task).
10. **Full E2E blocked** (unchanged rationale). **Batch64 anomaly**: no new evidence.
11. **Four-hour budget is effort, not wall-clock**; only completed verification reported.
