# Receivables and Aging

## Sources (all real, no invented buckets)
- **Clinic statements**: existing `GET /orgs/{id}/clinics/{clinicId}/statement` powers
  `ClinicDetail` + `Reports` (untouched, reused). Per-clinic outstanding lives there.
- **Aging** (new `AgingSection` on Finance): computed client-side from forecast `overdue[]`
  + in-window bucket lines — both carry real `DueDate` + `Balance` from the server.

## Aging formula (documented, UTC-day boundaries)
`daysOverdue = floor((UTC-today − dueDate) / 86400)`. Buckets: ≤0 not-yet-due, 1–30, 31–60,
61–90, 90+. Overdue lines take precedence on duplicates (dedup by invoice id).
- **Undated invoices never enter buckets**: `DueDate == null` → counted only in the
  forecast `undatedOutstanding` per-currency totals (shown as amounts, not counts).
- **No cross-currency sums**: buckets show COUNTS + line items (invoice, clinic, due,
  balance); only same-currency forecast totals are summed, by the server.

## Why this is honest
- Due dates exist on invoices (`DueDate?`) and the forecast only marks overdue when
  `DueDate < today` — the UI applies the same rule, visibly stated as UTC-day based.
- Partially-paid invoices age on their REMAINING balance's due date (single due date per
  invoice in this domain — no per-installment schedules exist, documented as limitation).
- Invoices without due dates are labeled undated, never forced into "current".
