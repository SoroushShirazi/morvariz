# Enterprise Analytics Review

Classification: VERIFIED | DECISION REQUIRED | UNSUPPORTED

## Current state (VERIFIED — strictly org-scoped, no cross-org aggregation)

- `OpsService` (`audit.read`): live DB/can-connect, per-org outbox/job depths, per-org storage, service/deployment info, backup `unverified`, recent failures (20). Global migration info is not per-org; queue/storage/failures filtered by `TenantId==orgId`.
- `DemandOutlookService` (`inventory.read`): trailing-window consume/waste avg × lead vs on-hand + open PO inflow; caps + blind 404.
- `SupplierIntelService` (`procurement.request`): counts/sums over permitted orders/receipts; blind 404.
- `CaseChartService` (`cases.read`): derived 52-tooth FDI chart + unmapped lines + file counts; no per-tooth asset links.
- No `DigitalAnalyticsService` entity/table exists under that name; the read-model seam above IS the analytics surface. No cross-org rollup queries; `IgnoreQueryFilters` always re-filters by `OrgId`.

## Consolidated levels

- Individual org / individual clinic (portal) / multi-location-in-org: SUPPORTED via existing scoped reads.
- Authorized enterprise group rollup: UNSUPPORTED — no group entity, no cross-org permission, no aggregation service. Requires approved group model + explicit cross-org grant (`DECISION REQUIRED`).
- Forbidden: identifiable Case/patient data in cross-org reports without authorization; same-domain or shared-account heuristics for grouping; invented historical/financial metrics.

## AI note

Batch 47 analytics assistant deferred for the same reason: only server-calculated results may surface; model arithmetic over missing history is prohibited.
