# Payment Visibility and Integrity

## Model (single-invoice payments, verified from source)
One payment pays exactly one invoice (`Payment.InvoiceId` FK); partial and multiple
payments are separate rows; status follows from recorded totals in the same UoW;
overpayment is rejected server-side; payments are immutable; cancel/void (with reason)
is the only correction path.

## Batch70 improvements (visibility only — no new ledger, no new rules)
1. **Payment history in the invoice drawer**: every payment with method, reference, amount,
   date, and roster-resolved recorder (id-prefix fallback without `users.read`).
2. **Idempotency evidence**: the UI keeps generating a fresh `IdempotencyKey` per submit
   (existing case-page flow) + double-submit guards (`mutation.busy`); the backend replays
   the original row on key reuse (covered by pre-existing `Idempotent_Payment_Replays`
   and `Concurrent_Payments_Cannot_Overpay` tests — re-verified green in the full suite).
3. **409/concurrency honesty**: payment mutations surface `409 conflict → refresh and retry`
   through the shared error interpreter; no false success (same pattern as Batch66/67).
4. **No gateway, no new states**: `RecordPayment` is a manual record (`transfer`/reference);
   no external provider is claimed or implied; no new payment endpoints were added.

## Deliberately untouched
Payment-to-invoice cardinality (single-invoice by design), overpayment rejection threshold,
cancel-with-reason policy, audit writes — all established FIN-1 behavior, covered by the
pre-existing 60+ finance integration tests.
