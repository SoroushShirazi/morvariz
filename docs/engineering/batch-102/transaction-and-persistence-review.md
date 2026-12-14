# Transaction & Persistence Review (Batch102)

Single-UoW-per-use-case default (`SaveChangesAsync` once + RowVersion + unique indexes); one justified explicit Serializable transaction (`ReserveAsync` — double-spend risk, with opKey replay inside). No nested transactions; no every-method transactions. Outbox enqueued same-UoW (at-least-once relay is the contract; single-ownership tests). Files/streams outside tx; no rollback claims over external calls. Forward recovery preferred; no irreversible-step rollback promised. Unchanged from Batch101 (re-verified, no drift).
