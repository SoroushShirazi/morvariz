# Transaction & Side-Effect Map (Batch101)

Owner = the use-case service method. Entities + order: parent→children→audit/outbox in one SaveChanges. Events: same-UoW outbox enqueue. Files: staged outside tx (no rollback claims). HTTP: none inside write txs (connectors are separate jobs). Notifications: post-commit creators. Retry safety: idempotency keys + RowVersion conflicts with re-read paths (payment/reservation/accept). Compensation: forward recovery (no irreversible-step rollback promised). No nested transactions; no every-method-transaction.
