# Tenant Resource Isolation

Classification: VERIFIED | PROPOSED | DECISION REQUIRED

## Actual boundaries (no per-org quotas exist)

- Requests: per-IP auth-login/register `FixedWindow 120/min` (`RateLimiting.cs`); business APIs have NO throttle. No per-org rate state.
- Assets: global `FileStorage.MaxBytes=200MB` (+1MB Kestrel/form headroom), 8-type allowlist, size + traversal + cap checks (`LocalFileStore`). Per-org accounting only (`OpsStore.GetStorageState`: `SUM(SizeBytes)` vs the same global cap → `degraded` if exceeded). No per-org quota table.
- Queues: global `Outbox/Jobs{Poll 5s, Batch 50, MaxAttempts 10, MaxDelay 15m}`; per-org depths/overdue/dead counts (`OpsStore`) — accounting only, no per-org throttle, no queue fairness scheduler (FIFO by `CreatedAt` across tenants).
- Analytics/exports/imports: global caps (`AuditExport 200×10=2000`, demand `50/5000/50`, supplier `50/5`, finance statement/forecast 500, import `2MiB/1000 rows/32 cols/2000 chars`) with truncation disclosed. No per-org budgets.
- DB: single `OperationsDbContext`, compat 150, connection pooling default; tenant selectivity via `OrgId` indexes + filtered indexes (`IX_Outbox_Pending`, `UX_*`, `IX_Jobs_Due`). No per-org connection partitioning.

## Proposed limits (each needs Product approval + owner + measurement — do NOT invent quotas/prices)

| Resource | Measurement source | Scope | Enforcement point | Failure behavior | Owner |
|---|---|---|---|---|---|
| Asset bytes | `OpsStore.GetStorageState` | per-org | upload (`LocalFileStore` + service) | 413 + `degraded` ops | Product/Ops |
| Request rate | rate-limiter store (not built) | per-org+endpoint | middleware | 429 + `Retry-After` | Product |
| Queue share | `OpsStore` depths | per-org | runner scheduling (not built) | degrade + alert, never drop valid work | Platform |
| Export rows | service caps | per-request | service | truncation flag | Product |
| Concurrent analytics | query metrics (not built) | per-org | service | 429/503 + non-AI fallback | Product |

Arbitrary throttling that blocks valid lab work is forbidden. Noisy-neighbor risk today is bounded by small caps + background batching, not by org isolation of resources.
