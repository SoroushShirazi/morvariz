# Batch73 — Performance Baseline (T8)

Machine: developer workstation, localhost SQL Server, Test DB, single runs
(not load tests). No SLA targets exist or are invented here — these numbers
are change-detection evidence, not commitments.

## Scale lab (pre-existing `ScaleMeasurementTests`, re-run this batch)
- CONC-SEARCH 5 orgs × parallel search + cross-probe: **45ms** (Batch54: 42ms)
- UPLOAD 5 × 284B STL across 5 orgs: **39ms** + ~2s seeding (Batch54: 43ms)
- PERORG-DEPTHS 5 orgs × (depths+failures+storage): **72ms** (Batch54: 65ms)
- Full integration suite wall time this batch: ~1m40s–1m45s (stable).

## Dashboard reads (new `PerfBaseline73Tests`, log-only, correctness-asserted)
Single org, empty tables, Test DB, localhost:
- exceptions worklist (`ExceptionService.ListAsync`, 13 detector groups): **186ms**
- ticket search (`SupportDeskService.SearchAsync`, page 1×50): **20ms**
- task search (`ProductionService.SearchTasksAsync`, page 1×50): **14ms**
- workbench overview (`WorkbenchService.GetOverviewAsync`): **89ms**

## Reading (no targets, just facts)
- Exceptions is the heaviest dashboard read (fan-out over cases, tasks,
  inspections, invoices, inventory, shipments, feedback, reviews). 186ms on
  EMPTY tables suggests per-group overhead, not data volume — worth profiling
  before any optimization claim; no optimization attempted in this batch.
- All other reads are single-query paged searches at 14–89ms.
- Timings are log lines (`CONC-SEARCH`, `PERORG-DEPTHS`, `UPLOAD`, `PERF73`),
  not assertions: duration flakes must never gate correctness.

## Not measured
Sustained/elevated load, noisy tenants, multi-user concurrency timing,
production-sized tables, network (all localhost), browser render times.
