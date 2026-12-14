# ADR-0007 — EF Core, SQL Server 2019 & Migration Strategy

- **Status:** Accepted (scoped: EF Core 10 stack, explicit compat 150, sequential-Guid PKs, `decimal(19,4)`) · **Date:** 2026-10-19 · **Approved:** owner A1 (M03 gate). Still open: temporal-table adoption, any 2022+-only feature (never silent).
- **Context/Problem:** Persistence must enforce M01 (rowversion, decimal, UTC, tenantId, snapshots, ledger,
  immutability) on SQL Server 2019 only (INV-VI), with reviewable versioned migrations and zero data-loss surprises.

## Options
1. EF Core 10 + SqlServer provider, code-first migrations, `IEntityTypeConfiguration<T>` per entity (proposal).
2. EF Core 8 (older baseline). 3. Dapper/micro-ORM only. 4. Database-first / manual SQL migrations.

## Pros/Cons
- Opt1: + TFM-aligned, + migrations + filters + temporal-table support, + testable; − must verify 2019 compat per feature.
- Opt2: + proven; − version skew with net10, shorter servicing.
- Opt3: + SQL control; − hand-rolled change tracking/migrations discipline, slower 22-context delivery.
- Opt4: − model/drift split-brain; rejected.

## Decision (proposal)
Opt1. Rules: one `DbContext` per module (bounded by ADR-0008 schemas) sharing one database/connection;
`IEntityTypeConfiguration<T>` everywhere; `rowversion`, `decimal(19,4)` money (OQ-03), `datetime2` UTC,
non-null `tenantId` + global filters; no lazy loading; no `EnsureCreated` outside throwaway test DBs;
migrations code-reviewed, destructive ones need backfill + backup + rollback plan; compat level 150;
temporal tables evaluated as a candidate for Case/Order history (NOT assumed — spike in M04/M06).

## Rationale
Keeps M01 physical proposals (G-1…G-7/OQ-01…03) on a single verifiable stack; EF 10 ↔ SQL 2019 is a
supported pairing (docs + M03 spike confirm, not trust).

## Consequences
+ Reviewable schema evolution; + filter/concurrency enforcement near data. − Migration hygiene is a team
discipline (checklist in `../persistence-strategy.md`); − temporal tables, if adopted, add storage/ops cost.

## Impact on contexts & M01
Implements domain-model G-1…G-7; locks OQ-01 (sequential Guid via `NEWSEQUENTIALID` default) and OQ-03
(19,4) unless owner objects. No M01 rewrite — values already match.

## Risks & mitigations
2019-incompatible SQL gen → M03 spike matrix (migrations + query smoke on real 2019). N+1/Include bloat →
query-count tests + `AsNoTracking`+projection defaults (ADR-0015/0019). Deadlocks on ledger → short
transactions, no external calls inside (review rule).

## Validation
M03: migration add/apply round-trip on local 2019 + LocalDB; rowversion-conflict + filter-bypass-negative tests.

## Needs owner approval
EF major version; Guid-vs-bigint lock (OQ-01); temporal-table adoption; any 2022+-only feature (never silent).
