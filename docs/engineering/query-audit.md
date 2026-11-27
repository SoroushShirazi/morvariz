# EF Query Audit

Audit date: 2026-11-24. Branch: `w2b-query`. Workstream database:
`Morvariz_W2B_2_Query` (SQL Server, compatibility level 150).

Scope: read-path query shape and tenant-guard evidence. No production files were
changed. Runtime evidence comes from `QueryAuditTests`; static evidence comes
from `tools/query-audit.ps1`. Generated CSV/Markdown evidence is gitignored under
`artifacts/query-audit/` and can be regenerated.

## Runtime measurements

Each test resets the isolated database and seeds one organization with:

- 20 accepted cases, one case line each, and 100 production tasks;
- 5 inventory items, 2 stock locations, and 50 receipt movements;
- 20 invoices;
- one saved Executive report.

A test-only `DbCommandInterceptor` counts reader, scalar, and non-query commands.
The counter is reset immediately before the workflow and read after every
awaited operation completes. The raw test provider starts no hosted workers, and
the database collection disables parallelization, so background polling cannot
enter the measured interval.

| Workflow | Seed / result | Measured commands | Enforced upper bound |
|---|---:|---:|---:|
| Case list (`CaseService.SearchAsync`) | 20 cases, 20 returned | 62 | 75 |
| Case detail (`CaseService.GetAsync`) | 1 case | 4 | 6 |
| Case-flow dashboard (`CaseService.CaseFlowAsync`) | 30 days | 1 | 3 |
| Inventory balances (`InventoryService.BalancesAsync`) | 10 nonzero item/location cells | 23 | 30 |
| Invoice list (`FinanceService.SearchAsync`) | 20 invoices, 20 returned | 62 | 75 |
| Report run (`ReportRunService.ExecuteNowAsync`, Executive) | 1 saved report | 143 | 160 |

These bounds hold on the audited revision and include headroom for provider bookkeeping.
A regression that pushes a workflow beyond its recorded bound fails the suite; this is
the enforced N+1 guard. The tests also assert the seeded row/day counts, so a query
cannot pass by silently returning less data.

## Hotspots, ordered by impact

Ordering considers measured command count first, then static fan-out and the size
of the cap exposed by the code. Static-only rows are labelled; their command counts
were not independently measured.

| # | File:line | Pattern | Risk | Suggested fix | Owner module |
|---:|---|---|---|---|---|
| 1 | `src/DentalLab.Application/Inventory/InventoryIntelligenceService.cs:927` | `GetOverviewAsync` loops up to 2,000 items; line 929 re-reads all locations inside every item; lines 932–933 issue two commands per item/location cell. | Largest static fan-out in the audit: work grows with items × locations and includes a repeated location read. Not runtime-measured. | Read locations once; aggregate on-hand and reserved quantities by org/item/location in one query or a small fixed number of queries; join results in memory. | Inventory |
| 2 | `src/DentalLab.Application/Cases/CaseService.cs:902` | `SearchAsync` calls `ToDetailsAsync` per case; lines 1191, 1198, and 1199 issue clinic, line-list, and revision-count queries (plus an optional dentist read). | Measured N+1: 62 commands for 20 cases. Page size can be 200 (`CaseService.cs:899`), multiplying round trips. | Project list fields in the store query; batch clinic names and grouped line/revision counts for the returned case IDs. | Cases |
| 3 | `src/DentalLab.Application/Finance/FinanceService.cs:537` | `SearchAsync` calls `ToSummaryAsync` per invoice; lines 572–574 read the case, clinic, and payments for each invoice. | Measured N+1: 62 commands for 20 invoices. Page size can be 200 (`FinanceService.cs:534`). | Batch case/clinic lookups and aggregate payments by invoice ID; return a list projection. | Finance |
| 4 | `src/DentalLab.Application/Inventory/InventoryService.cs:404` | Nested item/location loop; lines 408–409 issue on-hand and reserved queries for every cell. | Measured cartesian N+1: 23 commands for 10 nonzero cells. Items are capped at 200, but `locations.ListAsync` at line 402 has no cap. | Aggregate movements and active reservations by item/location and left-join the two aggregates; paginate or cap the item/location grid explicitly. | Inventory |
| 5 | `src/DentalLab.Application/Enterprise/EnterpriseService.cs:261` | Executive overview loops the first 100 invoices; lines 265 and 267 read each case and its payments. | Two commands per invoice on the report path. The Executive report run measured 143 commands in total; this loop is a confirmed contributor by code inspection. | Batch case IDs and payment totals for the invoice page, then group by branch/currency in memory. | Enterprise / Analytics |
| 6 | `src/DentalLab.Application/Finance/FinanceService.cs:424` | `ForecastAsync` loops up to 500 invoices; lines 426 and 442 read payments and clinic per eligible invoice. | Up to two commands per invoice. This forecast is composed into the Executive report (`ExecutiveService.cs:81`). | Batch payment rows/sums and clinic names for the invoice page; keep currency/date bucketing in memory. | Finance / Analytics |
| 7 | `src/DentalLab.Application/Inventory/DemandOutlookService.cs:96` | Per item, line 99 reads movements and lines 109–112 read on-hand once per location. Items are capped at 50 (`DemandOutlookService.cs:42`); locations are uncapped. | 50 × (1 + locations) commands before purchase-order reads. Also composed into the Executive report (`ExecutiveService.cs:73`). Static-only count. | Group trailing consumption and on-hand by item in aggregate queries; load locations once. | Inventory / Analytics |
| 8 | `src/DentalLab.Application/Crm/CustomerTimelineService.cs:68` | Feedback is read per case at line 71; invoices are read at line 105 and payments per invoice at line 111. | Multiple bounded lists still produce per-row round trips; case and invoice lists use `Cap`, but payment lists do not. Static-only count. | Batch feedback by case IDs and payments by invoice IDs; merge into the timeline before ordering. | CRM |
| 9 | `src/DentalLab.Application/Quality/ProductGenealogyService.cs:224` | Lot impact reads a case per movement (line 229), then inspections, NCRs, and shipments per case (lines 242–251). | Nested fan-out over up to 200 movements and their related cases/inspections. Static-only count. | Batch case numbers and related inspection/NCR/shipment rows by ID sets; assemble the provenance graph in memory. | Quality |
| 10 | `src/DentalLab.Application/Analytics/CustomerSupplyBranchService.cs:100` | Supplier loop reads orders (line 102), then order lines per order (line 110). | Supplier × order fan-out; both lists have caps, but the nested line reads are one command per order. Static-only count. | Query order lines for the collected order IDs in one batch and group by supplier/order. | Analytics |
| 11 | `src/DentalLab.Application/Reviews/ReviewService.cs:1289` | Portal session details take 500 items and read comment counts plus active assignments per item (lines 1291–1292). | Up to roughly 1,000 commands for one session detail projection. Static-only count. | Group comment counts and active assignments by session/item in two queries. | Reviews |
| 12 | `src/DentalLab.Application/Commercial/CommercialService.cs:620` | Contract list reads every contract, then reads the clinic per contract at line 622. | Unbounded contract list (`store.ListContractsAsync`, line 618) plus one command per contract. Static-only count. | Paginate/cap the list with explicit truncation and batch clinic names by clinic ID. | Commercial |
| 13 | `src/DentalLab.Application/Analytics/QualityMaterialFinanceService.cs:160` | Five status queries at line 161, then case and payment reads per invoice at lines 169 and 174. | Fixed status fan-out plus up to 500 invoice-level reads. Static-only count. | Use one grouped status query and batch case/payment data for the invoice page. | Analytics / Finance |
| 14 | `src/DentalLab.Application/Analytics/ExecutiveService.cs:141` | Throughput reads case lines per completed case (line 146); cycle-time analysis repeats the case loop and reads shipments per case (line 167). | Up to 200 completed cases (`Cap`, line 105), with per-case queries in each section. Static-only count. | Batch lines and shipments for the completed-case ID set; calculate both sections from the same materialized data. | Analytics / Production |
| 15 | `src/DentalLab.Infrastructure/Cases/Stores/CaseStores.cs:114` | `ListRevisionsAsync` and `ListEventsAsync` (line 127) materialize all rows for a case with no `Take`/`Skip`. | Response and memory growth with case history; both sites appear in `unbounded-lists.csv`. Static-only count. | Add keyset pagination or an explicit cap with a truncation indicator. | Cases / Infrastructure |

## Static audit results

Command:

```powershell
powershell -ExecutionPolicy Bypass -File tools/query-audit.ps1
```

Audited 665 C# source files, excluding migrations and build output.

| Signal | Result |
|---|---:|
| Distinct `OperationsDbContext` DbSets | 223 |
| EF `.Include(` sites | 0 |
| `.ThenInclude(` sites | 0 |
| Maximum Include/ThenInclude chain depth | 0 |
| `IgnoreQueryFilters()` sites | 721 |
| ToListAsync sites | 425 |
| ToListAsync without a detected Take/Skip/window | 193 |
| Raw SQL sites | 1 |
| Loop-await N+1 candidates | 259 |
| Store ToListAsync without AsNoTracking in the heuristic window | 84 of 285 |

### Include / ThenInclude depth

No EF navigation `Include` or `ThenInclude` calls exist under `src/`. The read
model uses explicit projections and store queries, so the measured eager-load
chain depth is zero. This avoids multi-join cartesian expansion; the remaining
risk is the per-row query fan-out listed above.

### IgnoreQueryFilters tenant verdicts

All 721 sites are enumerated in `artifacts/query-audit/ignore-query-filters.csv`
with file, line, code, and verdict. The script inspects the fluent statement
containing the call, rather than neighbouring methods.

| Verdict | Sites | Meaning |
|---|---:|---|
| `GUARDED(chained-predicate)` | 617 | The same statement contains an `OrgId ==` predicate. |
| `SYSTEM-WIDE(allowed-reader)` | 51 | Known cross-tenant scheduler, relay, health, delivery, SaaS, prune, or global-uniqueness read. |
| `CALLER-CHECKED(narrowed-by-id)` | 53 | No OrgId predicate in the statement; narrowed by an ID and dependent on caller ownership checks. |
| `REVIEW(no-OrgId-guard)` | 0 | No unresolved site after the documented classifier. |

Representative verified patterns:

- `src/DentalLab.Infrastructure/Inventory/Stores/InventoryStores.cs:19` —
  `IgnoreQueryFilters().AsNoTracking().Where(i => i.OrgId == orgId)`.
- `src/DentalLab.Infrastructure/Analytics/Stores/AnalyticsStores.cs:95` —
  cross-tenant due-schedule read, bounded by `Take(Math.Clamp(cap, 1, 100))`.
- `src/DentalLab.Infrastructure/Commercial/Stores/CommercialStore.cs:64` —
  narrowed by `contractId`; caller ownership remains part of the contract.
- `src/DentalLab.Infrastructure/Identity/Stores/Stores.cs:258` —
  active memberships by `userId`, intentionally spanning that user's orgs.
- `src/DentalLab.Infrastructure/Integration/Stores/IntegrationActivityStores.cs:50` —
  bounded cross-tenant retention prune.

`CALLER-CHECKED` is not proof of safety by itself; it identifies where the
ownership check must live in the calling service. The tenant-isolation suites
remain the authority for end-to-end isolation.

### Raw SQL

One site: `src/DentalLab.Infrastructure/Saas/Stores/SaasBillingStores.cs:163`.
It uses `ExecuteSqlInterpolatedAsync` to acquire `sp_getapplock`; the resource is
built from `orgId.ToString("N")` at line 159 and EF parameterizes the interpolated
value. No string concatenation or user-supplied SQL fragment is present. The lock
is transaction-owned and a negative return code throws (lines 160–164). No fix
is required from this audit; retain the existing concurrency tests.

### Unbounded lists and loop candidates

The full candidates are in `unbounded-lists.csv` and `loop-await.csv`. The
15-line/14-line windows are deliberately conservative triage, not proofs:
parent-ID lists may be naturally bounded by a small parent, and some awaited
calls inside loops are fixed-size status scans. The hotspot table above includes
only sites whose fan-out was confirmed by reading the surrounding code.

## Enforcement and reproduction

Database setup (idempotent):

```powershell
powershell -ExecutionPolicy Bypass -File scripts/ensure-database.ps1 -Database Morvariz_W2B_2_Query
$env:DentalLab_TestConnection = 'Server=localhost;Database=Morvariz_W2B_2_Query;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True;'
```

Build and test:

```powershell
dotnet build DentalLab.slnx -v q -m:1
dotnet test tests/DentalLab.IntegrationTests/DentalLab.IntegrationTests.csproj --no-build --filter "FullyQualifiedName~QueryAudit" -m:1 --logger "console;verbosity=detailed"
```

The integration fixture creates/migrates the configured database before the
tests. `TestServices.Build` accepts an optional interceptor; only `QueryAuditTests`
passes one, so all other integration tests retain their existing options.

## Real verification output

Solution build:

```text
Build succeeded.
    3 Warning(s)
    0 Error(s)

Time Elapsed 00:00:06.97
```

This was the final incremental run of the required command. An earlier full
recompile of the same revision's dependency graph also completed with 0 errors
(206 pre-existing nullable, obsolete-API, duplicate-using, and xUnit analyzer
warnings).

Query audit test run:

```text
  Passed DentalLab.IntegrationTests.QueryAuditTests.CaseFlow_CommandCount_IsBounded
 [query-audit] case-flow: 1 EF commands, days=30

  Passed DentalLab.IntegrationTests.QueryAuditTests.ReportRun_CommandCount_IsBounded
 [query-audit] report-run: 143 EF commands

  Passed DentalLab.IntegrationTests.QueryAuditTests.CaseListPage_CommandCount_IsBounded
 [query-audit] case-list: 62 EF commands, total=20, items=20

  Passed DentalLab.IntegrationTests.QueryAuditTests.CaseDetail_CommandCount_IsBounded
 [query-audit] case-detail: 4 EF commands

  Passed DentalLab.IntegrationTests.QueryAuditTests.InventoryBalances_CommandCount_IsBounded
 [query-audit] inventory-balances: 23 EF commands, rows=10

  Passed DentalLab.IntegrationTests.QueryAuditTests.InvoiceList_CommandCount_IsBounded
 [query-audit] invoice-list: 62 EF commands, total=20, items=20

Test Run Successful.
Total tests: 6
     Passed: 6
 Total time: 28.1610 Seconds
```

## Blocked work

None. All six required measurements completed against real SQL Server through
the service layer; no running HTTP host was needed. HTTP middleware latency and
production-data volume are outside this audit's measurement scope.
