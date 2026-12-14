# Backend Stabilization

Classification: FIXED (suspension guards) | VERIFIED (all prior guarantees intact)

Service responsibilities, transaction boundaries (deferred stores, `IUnitOfWork` flush, serializable receipt-match), query discipline (projections, `AsNoTracking`, no raw SQL — grep-clean), cancellation propagation, error contracts, tenant filters, permission enforcement, idempotency keys, concurrency mapping, DI registrations (new `IOrganizationStore` params resolve from the existing registration — build + Arch tests 8/8 green), and worker lifecycle unchanged except the five guard insertions. The `OutboxWriter` immediate-save behavior (vs "callers SaveChanges once" comment) is a doc inaccuracy, not a behavior defect — outbox rows persist (relay-drain tests prove it); left untouched per no-appearance-rewrite policy. No broad refactoring; no stable service rewritten.
