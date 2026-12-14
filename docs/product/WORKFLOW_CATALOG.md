# Morvariz — Workflow Catalog (status index)

Full flow definitions: `docs/product/process-catalog.md` (P-flows) and
`docs/product/end-to-end-scenarios.md`. E2E journey proofs name the spec file.
Status verified 2026-10-21.

| Flow | Path | Status | Journey proof |
|---|---|---|---|
| Registration → org bootstrap → login | Register/Org/Login pages + Auth/Governance APIs | Verified | auth.spec, confirm-journey.spec |
| Clinic/dentist → catalog → price basis | Clinics/Catalog/Pricing pages | Verified | crm.spec |
| Case intake → submit → accept (snapshots) → revise → complete | Cases/CaseDetail + CaseService | Verified | cases.spec, chart specs |
| File upload → case asset → studio measure → persist → reload | CaseDetail + Studio + Asset/Studio APIs | Verified | files.spec, studio.spec |
| Task create → assign → start → block/unblock → complete | CaseDetail + ProductionService | Verified | production.spec |
| QC fail → rework → reinspect → pass | CaseDetail + ProductionService | Verified | production.spec |
| Reserve → consume/waste → release (balances live) | Inventory page + InventoryService | Verified | inventory.spec |
| Invoice → issue → partial/full pay → balance | FinanceSection + FinanceService | Verified | finance.spec (Journey E) |
| Cross-org isolation on all of the above | Middleware + service guards | Verified | files/finance/inventory/cross-org specs |
| Dispatch → POD → return | — | Not implemented | — |
| Purchase request → PO → receipt → invoice match | Receipt-only (no PO) | Partial | inventory.spec (receipt leg) |
| Dentist portal self-service | — | Not implemented | — |
| Scheduled reports / exports | Ops KPIs only | Partial | dashboard.spec |
| Notifications on events | Logging only | Partial | — |

Broken-connection audit (2026-10-21): no dead UI→API links found; every mutating
screen refreshes its own list; known stale spots are Track A work items, not
 severed flows (task assign/start/unblock/cancel/complete-block refresh in
 CaseDetail, queue deep-link wipe, ops-KPI loading invisibility).
