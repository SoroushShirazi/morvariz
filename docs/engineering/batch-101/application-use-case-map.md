# Application Use-Case Map (Batch101)

Every write use case: perm → writable (suspended/archived block) → validation → ownership/relationship checks → domain op → store writes → single `uow.SaveChangesAsync` (+RowVersion/outbox where needed) → audit. Reads: perm + org pin, capped paging. ReserveAsync alone uses an explicit Serializable transaction (double-spend risk justifies it); all other use cases rely on single-UoW + RowVersion + unique indexes (verified pattern, no nested transactions found). File/external side effects stay outside DB atomicity (staged operations, no rollback claims).
