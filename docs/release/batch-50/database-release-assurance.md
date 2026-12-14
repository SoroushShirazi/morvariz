# Database and Migration Release Assurance

Classification: VERIFIED (fresh path) | ASSUMPTION (existing-data upgrade) | DECISION REQUIRED (backup owner)

- Chain: 38 migrations + snapshot (M03–M43), ordering by timestamp prefix; compat 150 asserted in code + tests; `RowVersion` on AR tables; filtered/unique indexes (`UX_*`, `IX_Outbox_Pending`, `IX_Jobs_Due`); required/nullable per configurations; no cross-schema FKs.
- Fresh-path proof: `TestDatabaseSetup.EnsureReadyAsync` (create-if-missing + `MigrateAsync` to latest) runs before every integration test — 358/358 green on the migrated schema in-batch. Backend `--migrate` uses the same `IDatabaseMigrator`.
- Upgrade path: NOT proven for pre-existing production-like data (no seeded old-revision fixture in-batch) — documented ASSUMPTION. Rationale for low risk: additive history (no destructive migration in tree), backfill+backup+rollback policy (ADR-0016), `RowVersion`/UQ guards. Any deployment to an existing database requires: pre-deployment `BACKUP ... WITH CHECKSUM` + `VERIFYONLY`, `--migrate` in maintenance window, post-migration `TestDatabase`-style smoke (login → org read → case read → queue depths), failure → restore + forward-fix (never hand-edit schema).
- Compatibility: app requires current-model schema; running an old app build against a migrated DB is unsupported (no downgrade scripts).
- Dev DB: never migrated by Batch 50 (VERIFIED untouched). No production migrations executed. No historical data invented.
