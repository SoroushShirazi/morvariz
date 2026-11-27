# Batch77 — Security & Tenant Verification

## Backend (new endpoints/params)

All three Batch77 backend additions are read-only filter/sort predicates on
existing org-scoped queries. Verification:

- **AuthN/AuthZ:** unchanged endpoint policies
  (`perm:inventory.read`, `perm:procurement.request`); service-level
  `ctx.Has(...)` checks run before any new predicate.
- **Tenant isolation:** `Filtered()` always constrains `OrgId == ctx.OrgId`;
  the order `itemId` join adds `l.OrgId == orgId`; sort is a pure ordering.
  New test `New_Filters_Are_Blind_Cross_Org` proves: org B sees zero orders
  for org A's item (empty, not 404 — list semantics) and gets `not-found`
  (blind) for org A's item movements.
- **Suspended orgs:** no write path touched; existing suspension guards
  unchanged (full suite green).
- **Concurrency/idempotency:** no write path touched; OpKey/RowVersion/
  serializable allocation behavior unchanged (existing suites green).
- **Validation:** `sort` allowlist rejects unknown values with `validation`
  (tested); pagination bounds (1–200) preserved on all three endpoints;
  `ValidationFilter<T>` DTO validators unchanged.
- **No direct API→EF:** changes stay inside Application (services) +
  Infrastructure (stores) + Api (DTOs/endpoints) — architecture tests
  (8/8) green.

## Frontend

- No new permissions introduced; palette groups reuse the pages' endpoints
  (403 → group hidden, navigation never breaks).
- CSV export is client-side rendering of already-authorized list data,
  bounded at 200 rows, formula-guarded by the shared `csvCell`.
- Deep links (`moveItem`, `supQ`, `reqStatus`, `ordStatus`, `resStatus`)
  carry only filter state; authorization still enforced server-side per
  request.

## Evidence

- `dotnet test`: 421 integration (incl. 3 new Batch77 + all existing
  tenant/suspension/concurrency suites), 77 unit, 8 architecture — 0 failed.
- Real E2E on isolated E2E DB: inventory, procurement, paging, reports
  journeys green on desktop + mobile (cross-org blind coverage lives in
  backend tests).
- Dev DB untouched (read-only throughout; no migrations — no schema change).
