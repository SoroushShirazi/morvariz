# Persistence Strategy — SQL Server 2019 (derives from ADR-0007/0008)

Engine: SQL Server 2019 (15.x), compat level 150. Allowed: `datetime2`, `decimal(19,4)`, `rowversion`,
`uniqueidentifier`+`NEWSEQUENTIALID`, filtered/covering indexes, JSON functions (2016+), system-versioned
temporal tables ONLY if the M04/M06 spike approves. Forbidden without ADR: every 2022+ feature
(`DATETRUNC`, `GENERATE_SERIES`, ledger, newer T-SQL) — INV-VI.

## Conventions
- One schema per context (§`ADR-0008` names); one `DbContext` per module, one database/connection string.
- Every business table: `Id UNIQUEIDENTIFIER PK (default NEWSEQUENTIALID)`, `TenantId UNIQUEIDENTIFIER NOT NULL`,
  `RowVersion ROWVERSION` on AR tables, UTC `datetime2` stamps, money `decimal(19,4)`.
- `IEntityTypeConfiguration<T>` per entity; global tenant filter; `DeleteBehavior.Restrict` inside schema;
  NO cross-schema FK (grep-tested).
- Money/rounding (OQ-03), human numbers via per-org sequences (OQ-02, sequence table + concurrency test),
  idempotency unique indexes (provider event IDs, outbox/inbox keys, ledger ref+kind).

## Concurrency tokens on the API
`RowVersion` is a store-generated SQL Server `rowversion` (`IsRowVersion()` in every
`IEntityTypeConfiguration`, 8 bytes, never written by application code). Read models expose it as
`rowVersion`; update requests accept it as `expectedRowVersion`. The wire encoding is defined once in
`DentalLab.Application.Common.RowVersionCodec`: standard padded base64 of the raw bytes, i.e. exactly
`Convert.ToBase64String`. Rules: absent/blank token = last write wins (backward compatible); stale or
malformed token = 409 conflict; and the EF `UPDATE ... WHERE RowVersion = @original` predicate still runs,
so a write that races the service pre-check is rejected as `ConcurrencyConflictException` (409) rather
than silently overwriting.

## Migrations
Code-first, reviewed like code; naming `M04_<Purpose>`; destructive = backfill + backup + rollback script;
apply on deploy after backup (ADR-0016); `EnsureCreated` banned outside throwaway test DBs. Test DB:
`DentalLabOs_Test` migrate-fresh or respawn-reset (ADR-0015); dev DB `DentalLabOs_Dev` (Q5) created in M03
with health-check only.

## Query discipline
Projections + `AsNoTracking` default; no lazy loading; no giant Includes (query-count tests); short
transactions, zero external calls inside; deadlock-prone paths (ledger, accept, allocate) serialized by design
+ covered by concurrency tests.
