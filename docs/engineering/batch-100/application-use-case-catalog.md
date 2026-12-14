# Application Use-Case Catalog (Batch100)

Every user action maps to one service method with the perm→writable→ownership→op→save→audit shape (see application-layer review). Inputs: HTTP DTO (validated) → service params (no EF entities cross the wire; outputs are `Details` records). Outputs: `Result<T>` with Errors taxonomy (Validation/Forbidden/NotFound/Conflict/DependencyUnavailable/Unexpected). Idempotent paths: outbox EventId, delivery org+sub+event, callbacks org+partner+key, invitation single-accept, refresh rotation. Concurrency-sensitive paths carry RowVersion + 409 guidance.
