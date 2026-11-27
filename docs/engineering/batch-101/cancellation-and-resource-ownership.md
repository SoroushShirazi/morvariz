# Cancellation & Resource Ownership (Batch101)

`CancellationToken ct = default` threaded through public async service/store methods and endpoints (verified ReserveAsync/RecordPaymentAsync/AcceptAsync + relay loops); EF queries receive ct; relay/runner honor stopping tokens (clean-break paths tested). Cancellation is never a business failure (OperationCanceledException → break, not 500 — GlobalExceptionHandler client-cancel path). DbContext scoped-per-batch; HttpClient via factory (no direct long-lived clients in Application); streams disposed; no fire-and-forget critical ops.
