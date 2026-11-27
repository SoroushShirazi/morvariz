# Financial Data Model and Relationships (verified from source)

## Entities (`src/DentalLab.Domain/Finance/Finance.cs`)
- **Invoice**: `InvoiceId`, `OrgId`, `InvoiceNumber` (INV-YYYY-NNNN, unique per org),
  `CaseId`, `ClinicId`, `Currency` (single; mixed-currency lines rejected, no FX),
  `Subtotal/DiscountAmount/Total` (decimal(19,4)), `Status` (Draft/Issued/PartiallyPaid/
  Paid/Cancelled), `IssuedAtUtc`, `DueDate?`, `CancelReason?`, `CreatedBy`, `CreatedAtUtc`,
  `UpdatedAtUtc` (bumped per payment — serializes concurrent payments on RowVersion).
- **InvoiceLine**: `InvoiceId`, optional `CaseLineId`, Description, Quantity, UnitPrice,
  LineTotal. Snapshot semantics: lines are copied from the catalog/case snapshot at creation
  (later catalog edits do not rewrite history).
- **Payment**: `PaymentId`, `OrgId`, **`InvoiceId` (single-invoice FK — one payment pays exactly
  one invoice; partial payments = multiple rows)**, Amount, Currency, Method?, Reference?,
  **`IdempotencyKey?`** (client-supplied; replay returns the original row), CreatedBy/At.
  Immutable once recorded; no deletes anywhere (cancel/void with reason only).

## Derived truth (nothing stored twice)
- Balances are ALWAYS derived: `paid = Σ payments`, `balance = total − paid`. Status
  transitions (`Issued→PartiallyPaid→Paid`) follow from the same arithmetic in the payment UoW.
- `ClinicStatement`: read-only point-in-time aggregation (cap 500, `Truncated` flag);
  totals group outstanding (Issued|PartiallyPaid) by currency.
- `CashForecast`: eligible = Issued|PartiallyPaid with balance>0; buckets by Monday-week;
  collected = payments in window; overdue = DueDate<today; undated separated. NO outflows
  exist (no expense/payable records) — no net position is ever projected.

## Relationships
Case →(1:N) Invoices (one active + history; duplicate active invoice rejected, cancel to re-issue);
Invoice →(1:N) Lines; Invoice →(1:N) Payments; Invoice → Clinic; Case → Clinic.
All links are Guid references re-checked by `FinanceService` (ADR-0008, no cross-schema FKs).

## What's missing by design (not defects)
No payment search endpoint (payments surface via their invoice); no statement date-range
(the statement is point-in-time); no credit/refund/discount-after-issue entities; no
exchange rates, tax rules, fiscal periods (refused as invented rules).
