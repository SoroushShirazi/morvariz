# Index audit — M136 hardening (INITIATIVE 6 / P2-4)

> QA database: `Morvariz_W2B_1_Indexes` (SQL Server 2019 Enterprise, compat 150),
> migrated from scratch via `dotnet ef database update`.
> Workload: synthetic, set-based seed (~91k rows: 2k cases, 20k tasks, 24k
> movements, 2k invoices, 20k audit events, 5k outbox, 5k jobs, 10k webhook
> deliveries). Heuristic volume, NOT production traffic — every "benefit" below
> is labeled **measured** (before/after on this QA DB) or **heuristic**.
> DMV source: `sys.dm_db_missing_index_details` after running all eight hot-path
> shapes; top suggestions by estimated benefit are quoted verbatim.

## Method

1. Applied M03→M136 to an empty DB (0 errors).
2. Seeded the representative workload (`seed.sql`, kept out of the repo).
3. Ran the eight hot-path query shapes with `SET STATISTICS IO ON`, captured
   actual plans (`STATISTICS PROFILE`), then read the missing-index DMVs.
4. Added only indexes with proven read benefit and no overlap; re-measured.

## Decision table

| # | Table | Index (keys) | Query it serves | Evidence | Verdict |
|---|---|---|---|---|---|
| 1 | `cases.ProductionTasks` | `IX_ProductionTask_Org_Case_Status` (OrgId, CaseId, Status) — **replaces** `IX_ProductionTask_Org_Case` | `ProductionTaskStore.SearchAsync` org+case+status filter; `CountOpenAsync` | Measured: Q1 32→9 logical reads; Q2 32→9; plan went from seek on (Org,Case) + 10 key lookups + residual Status filter + sort, to pure seek + sort (2 lookups only for the `CreatedAtUtc` order key). DMV did not flag it (the old index made the seek "good enough" at 10 rows/case); the win scales with tasks-per-case. | **Added (M136)** |
| 2 | `integration.WebhookDeliveries` | `IX_WebhookDelivery_Status_NextAttempt` (Status, NextAttemptUtc, CreatedAtUtc) | `WebhookDeliveryStore.ListDueAcrossOrgsAsync` cross-org poll: `Status IN (Pending,Failed)` + due + `ORDER BY CreatedAtUtc`, no OrgId | Measured: Q3 273→66 logical reads; plan went from clustered-index scan to two index seeks (one per status) + sort. DMV verbatim: inequality `[Status], [NextAttemptUtc]`, include `[CreatedAtUtc]`, est. benefit 20 (highest on the DB). | **Added (M136)** |
| — | `cases.Cases` | existing `IX_Case_Org_Status` | cases by org+status (`CaseStore.SearchAsync`) | Covered: equality on (Org,Status) already seeks; default recency sort is a small residual sort. No DMV suggestion. | Keep, no change |
| — | `inventory.StockMovements` | existing `IX_StockMovement_Org_Lot_Time`, `IX_StockMovement_Org_Item_Loc_Time` | movements by lot/item (`ListByLotAsync`, `OnHand*`, `LotQuantitiesAsync`) | Measured control: Q5 = 3 logical reads (seek). No DMV suggestion. `LotReceivedAsync` filters the `Lot` *string* column (no index) — evaluated, declined: low-frequency existence check, residual scan acceptable; a string-lot index would duplicate the LotId path. | Keep, no change |
| — | `billing.Invoices` | existing `UX_Invoice_Org_Case_Active`, `IX_Invoice_Org_Status`, `IX_Invoice_Org_Clinic` | invoices by org+status (`InvoiceStore.SearchAsync`, `FindActiveByCaseAsync`) | Covered: case lookup seeks the filtered unique; status filter seeks `IX_Invoice_Org_Status`. No DMV suggestion. | Keep, no change |
| — | `audit.AuditEvents` | existing `IX_Audit_Tenant_Time`, `IX_Audit_Actor_Time` (M130) | audit by tenant+time (`EfAuditReader.QueryAsync`), actor history (`QueryByActor`) | Covered by design (M130 measured 629-read scan → seek). No DMV suggestion. | Keep, no change |
| — | `platform.OutboxMessages` | existing `IX_Outbox_Pending` (filtered `DispatchedAtUtc IS NULL AND IsDeadLetter = 0`) | outbox poll (`OutboxRelay.DispatchDueBatchAsync`) | Measured control: Q6 = 35 logical reads; filter predicate matches the query exactly. | Keep, no change |
| — | `platform.JobQueueItems` | existing `IX_Jobs_Due` + `IX_Jobs_Priority` | jobs poll (`JobRunner.RunDueBatchAsync`: `State` + due + `ORDER BY Priority, CreatedAtUtc`) | Measured control: Q7 = 114 reads (seeks + residual + sort). DMV suggested `(State, …) INCLUDE (CreatedAt, Priority)`, benefit 8 (lowest). Evaluated, **declined**: would duplicate `IX_Jobs_Due`; gain is a narrower sort input, not a scan removal. Revisit if poll latency shows pressure. | Keep, no change |
| — | `integration.WebhookDeliveries` | existing `IX_Delivery_Org_Status` | single-org poll (`ListDueAsync`: Org + Status + due) | Measured Q4 = 273 reads before AND after: at the synthetic mix (~70% due) the optimizer correctly prefers the clustered scan over seek+7000 lookups; the new status-first index is likewise bypassed there. For selective tenants (few due rows) both the org-first and status-first paths seek. No extra index: a third (Org,Status,NextAttempt) variant would overlap both. | Keep, no change |

## Write-cost tradeoff per new index

- `IX_ProductionTask_Org_Case_Status`: one narrow nonclustered index (16+16+16
  bytes keys + row locator) added, one index (`IX_ProductionTask_Org_Case`)
  removed — net **zero** additional indexes on the table (5 → 5 including PK).
  Every task insert pays one extra key write vs. before, but one fewer index to
  maintain overall. Updates to `Status` move the entry between key ranges
  (delete+insert); task status transitions are low-frequency vs. reads
  (list/count per board render).
- `IX_WebhookDelivery_Status_NextAttempt`: one narrow index added (32+8+8 byte
  keys). Delivery rows are insert-heavy, update-light per poll cycle (status
  flips Pending→Processing→Delivered on retry); each poll update touches the
  index once. Poll frequency (seconds) × batch size dominates — the scan it
  replaces (273 pages every poll) costs more than the maintenance.
- No duplicate or left-prefix-overlapping indexes remain: the retired
  `(OrgId, CaseId)` is a strict left prefix of `(OrgId, CaseId, Status)` and is
  dropped in the same migration; `(Status, NextAttemptUtc, CreatedAtUtc)` shares
  no leading column with `(OrgId, Status)`.

## Evaluated and declined (not added)

- 4th key `CreatedAtUtc` on the task composite (would remove the 2-10 key
  lookups for the recency sort): declined — sort input is bounded by
  rows-per-(case,status); wider key on every write for a trivial sort.
- `(OrgId, Status, NextAttemptUtc)` on webhook deliveries: declined — overlaps
  both kept indexes; optimizer evidence (Q4) shows the scan is optimal at high
  due-selectivity anyway.
- Job-queue covering tweak per DMV (benefit 8): declined — duplicates
  `IX_Jobs_Due`; revisit on measured poll pressure.
- `Lot` string-column index on stock movements: declined — duplicates the
  `LotId` path; single low-frequency existence check.

## Rollback notes

- `Down` drops both new indexes and recreates `IX_ProductionTask_Org_Case`.
  Index-only change: no data migration, no backfill, no app-code dependency
  (queries degrade to previous plans, they do not fail).
- Builds use `ONLINE = ON` on editions that support it (Enterprise/Azure/MI,
  detected via `SERVERPROPERTY('EngineEdition')`); Standard/Express builds fall
  back to `OFFLINE` automatically. Local QA is Enterprise, so QA built online.
