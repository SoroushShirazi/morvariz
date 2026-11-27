# Commercial Release Readiness

Classification: VERIFIED (A/R exists) | NOT IMPLEMENTED (SaaS billing) | DECISION REQUIRED

- What exists (lab accounts receivable, VERIFIED by suites + billing-journey e2e): per-case invoices/quotes, issue/cancel, payments with idempotency keys, credits/refunds, clinic statements, cash forecasts (500-row caps), server-rendered PDFs. Manual administration by `finance.*` holders.
- What does not exist: subscription records, plans, entitlements, enforcement, usage metering, automated billing, payment collection/reconciliation, taxes/pricing/terms. `subscription.view|billing.manage` are unenforced strings. Do NOT claim automated commercial billing.
- Offerable today: the lab-operations product with manual commercial administration (quotes/invoices/payments tracked in-system; money movement itself is offline/bank-driven).
- Requires payment provider + approved pricing + Finance/Legal review: any online collection, reconciliation, trials, renewals, overage, dunning. No plans, prices, taxes, FX rates, or payment terms invented.
