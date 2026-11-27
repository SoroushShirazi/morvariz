# Subscription Operations Runbook

Classification: VERIFIED ABSENT (Batch 45 revalidated in-batch) | MANUALLY ADMINISTERED (process only)

Batch 53 grep re-confirms: `subscription.view|billing.manage` exist only in `PermissionCatalog.cs:34`, zero endpoint/service usage; zero `Subscription|Entitlement|Plan|Quota` classes in `src/`; Finance is lab A/R (invoices/payments per case), not SaaS billing.

Genuinely supported today: nothing automated. Plan catalog, assignment, entitlement resolution, lifecycle, metering, renewal, cancellation, expiration: ALL UNSUPPORTED. Billing records + invoice generation exist ONLY as lab customer billing (per-case invoices to clinics), never as SaaS charges.

Controlled manual process (only if Product/Finance approve operating without automation): (1) commercial terms recorded in the signed agreement (outside the app); (2) operator verifies customer identity + org binding before any manual commercial note; (3) any money movement happens offline via bank transfer against lab-issued A/R invoices (the supported path); (4) no in-app "paid/active-subscription" state is ever displayed (no such field exists — do not fake one); (5) monthly operator review of active orgs vs agreements, exported from audit/ops reads.

No prices, discounts, periods, trials, grace, overage, refunds, credits, currency, or taxes invented. Any commercial value requires an approved contract.
