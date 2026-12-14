# Batch83 — Service Dependency Map (operations layer)

## CaseOperationsService (new, read-only composition)

- Why: one honest per-case operational picture without duplicating state.
- Deps: CaseService, ProductionService, DesignHandoffService,
  DesignApprovalService, DesignRevisionService, SupportDeskService,
  ShipmentService, FinanceService, InventoryService, ICaseAssetLinkStore,
  IDesignHandoffStore (metrics), IOrganizationStore (suspend check).
- Reads: ~15 bounded service/store calls per overview; ~20 count queries
  per metrics. Writes: none. No UoW, no audit, no notifications.
- Perms: `cases.read` gate; per-section `Has()` checks → `unavailable`.
- Tenant: inherited per call (every service re-checks org/case).
- Side effects: none (pure aggregation). Tests: 7 HTTP facts.

## Endpoint → service → store (new)

- `GET cases/{id}/operations/overview` → `GetOverviewAsync` → services
  above (+ `ICaseAssetLinkStore.ListAssetsForCase`).
- `GET orgs/{orgId}/operations/metrics` → `GetMetricsAsync` → same
  services with `pageSize=1` + `IDesignHandoffStore.CountByStatusAsync`.
- Workbench `handoff-incoming` → `IDesignHandoffStore.ListIncomingAsync`
  (new query, cap 100); `rework-team` → existing `SearchTasks`.

## WorkbenchService delta

- +2 buckets, +2 overview counts, +`IDesignHandoffStore` dep. No other
  behavior change (all existing buckets byte-identical).

## Frontend

- `CaseDetail`: `OperationsSection` (overview hook) + `HandoffsSection`
  (handoffs hook + cancel POST + `onChanged` refresh).
- `Workbench`: 2 buckets in `team`, 2 overview counts, `handoff` kind +
  `#case-handoffs` deep link.
- No new stores/hooks; `useApi` + `Section` + `ErrorBox` reused.
