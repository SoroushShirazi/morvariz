# Payment and Invoice Release Readiness

Classification: REAL AND VERIFIED (lab A/R only) | NOT APPROVED (collection) | DECISION REQUIRED (all commercial-legal)

Provider status: no payment provider exists — no account, no sandbox, no webhooks, no signatures, no reconciliation, no monitoring. Classification: PROVIDER REQUIRED + NOT APPROVED. Do not activate, fake, or display paid status (no verified persisted evidence path exists for SaaS payment).

Invoice readiness (lab A/R, VERIFIED): identity (per-case invoice numbers + UQ idempotency keys), customer info (clinic linkage), currency (per-line snapshots), line items (catalog snapshots immunized at accept), payment state machine (issue/cancel/record/allocate, race-safe `Concurrent_Payments_Cannot_Overpay`), adjustments/credit/refund records, PDF rendering. Tax treatment: NOT defined — no tax rules exist; legally binding invoices and tax behavior require approved requirements + qualified review (DECISION REQUIRED). Manual commercial process stays separate from any future automated payment functionality.
