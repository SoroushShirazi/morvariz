# Batch 70 Baseline & Finance Inventory (plan)

HEAD `bacb410` detached, 106 status entries (pre-existing Batch47–69 stack). `:5173`
foreign (untouched), `:5199`/`:5190` free. No commits/push/clean; narrow patches; Dev
read-only; Test via isolated harness. Batch69 verified: `WorkbenchService` +
`/api/v1/workbench/{overview,items}` + `/work` page + prefs base + 13 docs, all present.

## Finance domain (verified from source — rich, no replacement needed)
- `Domain/Finance/Finance.cs`: Invoice (Draft/Issued/PartiallyPaid/Paid/Cancelled),
  InvoiceLine, Payment (single-invoice FK, Amount/Method/Reference/IdempotencyKey).
  Money = decimal(19,4) + ISO-4217; balances DERIVED (total − payments), never stored;
  no deletes (cancel/void + reason); payments immutable once recorded.
- `Application/Finance/FinanceService.cs`: Create/Issue/CancelInvoice, RecordPayment
  (**replay returns original row**), StatementAsync (ClinicStatement), ForecastAsync
  (CashForecast), GetAsync, SearchAsync. Read shapes carry PaidAmount/Balance/Lines/
  Payments/CaseNumber/ClinicName.
- `CashForecast` semantics (documented in code): eligible = Issued/PartiallyPaid with
  balance>0; buckets by due week + collected actuals + overdue; NO outflows exist, so no
  net position is projected — expected inflows only, never guaranteed cash.

## Build order (reuse first, then fill gaps)
1. Command Center page (`/finance/overview`? or enrich `/finance`): totals from existing
   search/statement/forecast endpoints; drill-downs preserve filters; finance.read-gated.
2. Invoice list/detail improvements on the real DTOs (PaidAmount/Balance/Lines/Payments).
3. Receivables: clinic statements UI (existing endpoint) + aging buckets from DueDate+Balance
   (presentation only, formula documented) — only if DueDate coverage is real.
4. Payments: history/linkage visibility + idempotency evidence (no new ledger).
5. Reporting/export: permission-respecting CSV export (formula-injection-safe); period
   comparison only if date semantics support it.
6. Cross-module: case links (existing routes); workbench untouched (no fake finance tasks);
   notifications only from existing events (none new).
