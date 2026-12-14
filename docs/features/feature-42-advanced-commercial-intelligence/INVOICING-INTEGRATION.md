# Feature 42 — Invoicing Integration

## Principle

The existing A1 rule is preserved unchanged: **accept-time case-line snapshots are the authoritative invoice prices.** Feature 42 never recalculates an issued invoice from live commercial configuration.

## What was added

1. **Provenance stamp** — `billing.InvoiceLines.CommercialSnapshotJson` is written by `FinanceService.CreateInvoiceAsync` for every line at creation. It captures BOTH the authoritative charged snapshot AND the commercial terms that were in force on the accept date (evaluated by the pricing engine at the case's accept decision date, best-effort and never blocking invoicing):
   ```json
   {
     "engine": "accept-time-case-snapshot", "version": 1,
     "caseLineId": "…", "unitPrice": 150.0000, "currency": "USD", "capturedAtUtc": "…",
     "note": "Authoritative A1 snapshot; never recalculated from live commercial configuration.",
     "commercialTerms": {
       "effectiveDate": "2026-11-10", "evaluatedAtUtc": "…",
       "source": "price-list", "sourceId": "…", "engineUnitPrice": 165.0000, "quantity": 1,
       "breakdown": [
         { "kind": "base", "label": "Covering price list (legacy)", "detail": "…", "sourceId": "…" },
         { "kind": "rule", "label": "Rule: J Surcharge 10%", "detail": "Percentage 10 …" },
         { "kind": "discount", "label": "Discount: J Discount 5%", "detail": "…" }
       ]
     }
   }
   ```
   This answers "which price AND which commercial conditions applied when this invoice was issued" — even after the service is renamed, the price list changes, or the rule/discount is archived. Verified by `CommercialTests.History_Preserves_IssuedInvoiceAmounts`: after a price change, the live price becomes 220 (200 + 10% rule; 209 line total after the 5% discount) while the issued line keeps 150 and its JSON still shows the old price-list source, the rule and the discount — with no trace of the new price.

2. **Case commercial preview** — `GET /orgs/{orgId}/cases/{caseId}/commercial-preview` evaluates the live commercial configuration for the case's clinic per line and returns per-line sources and totals, explicitly labelled `isEstimate: true` with the note "Issued invoices use accept-time case snapshots." It writes nothing.

## Financial correctness

- Decimal everywhere (`decimal(19,4)`), engine-side rounding per line (4 decimals, AwayFromZero).
- The server computes or validates every amount; the frontend only displays engine outputs.
- Negative results clamp to zero; discounts never exceed the remaining amount.
- Single currency per evaluation (A2); mixed currencies are rejected.

## Failure behavior

- No external invoicing provider exists in the product; nothing external is faked. The internal integration contract is complete and the absence of an external provider is documented in KNOWN-LIMITATIONS.md.
- Invoice-number races and rowversion conflicts surface as 409 (existing `FinanceService` behavior, unchanged).
