# API Contract & Error Standard (Batch100)

Routes `/api/v1/...`, org-anchored; DTOs per operation (no EF entities on the wire; no silent renames); enums as strings; ISO dates; decimals exact; pagination `{items,total}` caps; sorting/filtering whitelisted; idempotency keys with filtered uniques; RowVersion→409; files streamed. Errors: 400/401/403/404-blind/409/422/429/5xx via ProblemFactory + correlation ID; no SQL/secret/path leaks (verified redaction tests). Partner V1 versioned in path with narrow projections. OpenAPI lists all 8 partner routes (Batch93). No contract changes this batch.
