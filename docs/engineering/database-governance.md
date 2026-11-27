# Database governance

> Ownership: Enterprise workstream Engineer #11 (INITIATIVE 6 + P2-4).
> Scope: `OperationsDbContext`, `Persistence/Configurations/**`,
> `Persistence/Migrations/**`. Enforced by
> `tests/DentalLab.IntegrationTests/MigrationGovernanceTests.cs`.

## 1. Numbering and sequencing

- Migrations are named `M<number>_<Scope>` (e.g. `M136_IndexHardening`); the
  number is the next integer after the current maximum. Never reuse or reorder
  numbers; never edit an applied migration's file name.
- `dotnet ef migrations list` order is the apply order. The governance test
  asserts the applied set on a freshly migrated database equals the declared
  set **in the same order**, with zero pending.
- Two migrations may share a timestamp prefix only when EF generates them in
  the same batch window (precedent: `M133_*`); the numeric suffix is what
  orders them.

## 2. Additive-only rule (expand-and-contract)

- **Never** rewrite history: no editing, squashing, or deleting applied
  migrations/designers/snapshot entries by hand. The snapshot is regenerated
  only by `dotnet ef migrations add`.
- Schema changes are additive: new tables/columns/indexes/constraints. Column
  or table removal follows expand-and-contract across **two** migrations:
  1. M(n): stop writing (code), add the replacement, backfill.
  2. M(n+1 or later): drop the old artifact once no code references it.
- Dropping a **redundant index** inside the migration that replaces it with a
  strict superset (precedent: M136 retires `IX_ProductionTask_Org_Case` for
  `(OrgId, CaseId, Status)`) is allowed: it changes no data, breaks no query
  (plans degrade, they do not fail), and `Down` restores it. Document the
  subsumption in the migration header comment.
- Filtered/unique indexes must state the predicate's business rule in a code
  comment next to the configuration (precedent: finance filtered uniques).

## 3. Index creation standard

- Every new index needs a row in `docs/engineering/index-audit.md`: table,
  key columns, query served, measured before/after (`SET STATISTICS IO` +
  plan operator change) or an explicit heuristic label, and the write-cost
  tradeoff.
- Consult `sys.dm_db_missing_index_details` after a representative workload,
  but do not apply its suggestions blindly: reject duplicates, left-prefix
  overlaps, and low-benefit tweaks (record rejections in the audit doc).
- Index builds request `ONLINE = ON` where the edition supports it
  (Enterprise/Azure/MI via `SERVERPROPERTY('EngineEdition')` check);
  offline fallback otherwise. Precedent: M136 `Up`.
- Naming: `IX_<Table>_<Cols>`, `UX_<Table>_<Cols>[_Active]` for uniques.

## 4. Constraints and ADR-0008

- **No cross-schema foreign keys, ever.** Modules share one `DbContext` but
  relate across schemas only via Guid references validated by services. The
  governance test fails the build on any `sys.foreign_keys` row whose parent
  and referenced tables live in different schemas.
- Missing FK/unique findings from an audit go through the same M-numbered
  additive path with a `Down` that restores the previous state.

## 5. Verification gates (must be green before merge)

1. `dotnet ef database update` applies with **0 errors on an empty database**
   (fresh `CREATE DATABASE` + full chain), and on the workstream QA database.
2. `dotnet test --filter "FullyQualifiedName~MigrationGovernance|FullyQualifiedName~EfMigrationTests"`
   green — covers empty-DB ordered apply (scratch database `MigGov*`,
   created and dropped by the test), snapshot/model parity
   (`IMigrationsModelDiffer.HasDifferences == false`), hardening-index key
   columns in `sys.index_columns`, and the no-cross-schema-FK rule.
3. `dotnet build DentalLab.slnx` 0 errors; no new warnings from touched files.
4. Paste real outputs (migrate log tail, test summary) into the merge report;
   mark anything not run as NOT RUN — never invent metrics.
