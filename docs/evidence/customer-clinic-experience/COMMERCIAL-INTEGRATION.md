# Phase 36 — Commercial integration

## Actual commercial sources

- Catalog items and price lists under the catalog/pricing services.
- `ClinicPriceOverride` for clinic-specific prices.
- `ClinicAgreement` (reference, validity window, notes, active flag) under CRM.
- Invoices and payments under the Finance domain, with permissions.
- Existing clinic commercial service and portal agreements endpoint.
- Existing invoice/payment stores; no parallel ledger.

## This slice

- No new quote, invoice, payment, tariff or contract table.
- The account detail shows **no commercial values**; it does not invent revenue,
  margin, balances, lifetime value or agreement status.
- Commercial access remains governed by existing `pricing.read`,
  `finance.read` and portal scope.

## Boundaries

- An agreement reference is not proof of payment.
- A quotation is not an invoice.
- A price list/override is not a contract.
- No legal-validity or payment-success claim is made.
- No customer-facing commercial document was newly exposed.

## Missing

- Full quotation lifecycle.
- Account-level commercial summary UI.
- Agreement renewal/expiry automation.
- Customer-visible agreement/document sharing beyond the existing portal
  endpoint.
- Billing-contact management specific to the account profile.

These remain future work; no values were fabricated.
