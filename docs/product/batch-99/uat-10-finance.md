# UAT-10 Financial Records (Batch99 closure)

Purpose: per-currency correct invoicing from real work. Actor/perm: finance (refund separate). Entry: finance pages. API: quote → issue (immutable) → payment record/allocate → credit/refund; FinanceService; records Invoice/Line/Payment.
Expected: decimals exact (M83b), currencies never converted, paid derived, issued immutable, exports perm-gated. Actual: EXECUTED live (billing 2/2). No live billing; no history altered.
