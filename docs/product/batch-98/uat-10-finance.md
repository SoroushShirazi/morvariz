# UAT-10 Finance (actor: finance user, `finance.*`; refund separate approver)

Steps: related invoice → line items → currency (per-currency, never converted) → payment history → outstanding balance → export permission check.
Expected: issued invoices immutable; paid derived; no live billing.
Actual: EXECUTED (billing-journey sums + PDF). PROHIBITED: modifying existing records, live charges.
