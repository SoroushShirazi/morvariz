# Database and Persistence Security Review

Classification: VERIFIED | DECISION REQUIRED (privilege separation, backup)

- Permissions: single connection string (Windows Auth `Trusted_Connection`, dev `DentalLabOs_Dev`); app migrates via `--migrate` with the same identity (no separate migration/admin/reporting identities — DECISION REQUIRED if least-privilege separation is wanted; no excessive grants evidenced beyond this structural note; never change real credentials in this batch).
- Connection handling: deferred resolution at first `DbContext` use (test hosts compose Test connection afterward); missing string throws without echoing value. No connection-string logging (port contract forbids; leak tests assert absence).
- Encryption: `Encrypt=True;TrustServerCertificate=True` on local SQL (dev/test posture). No at-rest (TDE) / column-encryption / backup-encryption evidence — do NOT invent guarantees (DECISION REQUIRED + EXTERNAL infra review).
- Query safety: EF parameterized throughout; zero raw-SQL execution; `DeleteBehavior.Restrict`; no cross-schema FK; `RowVersion` concurrency on AR tables (race tests green); short transactions, zero external calls inside UoW; deadlock-prone paths serialized (ledger/accept/allocate + concurrency tests).
- Migrations: code-first reviewed, compat 150 asserted, `EnsureCreated` banned outside throwaway Test DBs; destructive = backfill + backup + rollback (policy, ADR-0016); Dev never migrated by Batch 49 (verified untouched).
- Errors/logging: deadlock/duplicate-key mapped to 409/503-safe outcomes, never SQL text to client; `db.Database` probes only in `OpsService` (counts, not payloads).
- Backup/exports: NO backup mechanism (phase 509 `NOT_STARTED`, honestly `unverified`); exports are bounded CSV/PDF streams with truncation + injection guards, never raw DB dumps.
