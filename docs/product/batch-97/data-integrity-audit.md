# Data-Integrity Audit (Batch97)

- Relationships: 67 unique indexes (`UX_*`) guard business identity per org (case number, invoice number, SKU, shipment number one-per-case, invitation token, storage key, subscription org+revision, entitlement org+feature). No cross-org FKs by repo rule; OrgId logical references verified org-pinned in stores.
- RowVersion: 77 hits / 36 files; absent only on immutable history rows (CaseRevision/CaseEvent) and value-less link rows — by design, concurrency enforced on mutable aggregates with 409 mapping (proven by concurrency tests).
- No nullable/default anomalies introduced: M88 columns mirror existing conventions (required strings with max lengths, nullable summaries/hashes). `has-pending-model-changes` → clean; snapshot now includes all 84–96 entities (Batch96 scaffold repaired the slimmed snapshot — metadata-only, no table impact).
- Financial: per-currency buckets, paid derived (sum of payments), never stored; no conversion anywhere. Inventory: ledger-sum semantics (AvailableNet = OnHand − active reservations), no negative-stock invention, units declared per line.
- Files: StorageKey unique per org; metadata hash accuracy via existing upload validation; no orphan purge jobs (retention explicit).
- No destructive repair run; no orphan backfill invented. No schema-level defect found requiring a new migration.
