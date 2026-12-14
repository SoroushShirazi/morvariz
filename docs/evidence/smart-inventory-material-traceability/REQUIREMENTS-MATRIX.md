# Phase 33 — Requirement-to-implementation-to-test matrix

Status legend: **I** implemented and tested, **P** partial, **N** not implemented,
**B** blocked by a missing authoritative source.

| Requirement area | Status | Implementation | Evidence / test |
|---|---|---|---|
| Single stock ledger reuse | I | `StockMovement` extended, no balance table | integration + code review |
| Immutable posted movements | I | no update/delete endpoints | API surface |
| Reservation ≠ consumption | I | `ReservationStatus.Fulfilled`; issue separate | `SmartInventoryTests.Reservation_Can_Be_Fulfilled…` |
| Planned ≠ actual | P | issue/custody vs consumption; no requirement model | integration + E2E |
| Quality override authority | I | `quality.inspect` / `quality.override` | quarantine test + E2E |
| Item catalog | P | identity, SKU, barcode, category text, status, tracking | startup integration, E2E create |
| Item variants/specifications | N | no typed variant/spec model | — |
| Configurable categories | P | free-text category with filter | catalog list |
| SKU/barcode uniqueness | I | unique indexes + service checks | full regression |
| Unit conversions | I | dated approved decimal factors, dimensions | unit + integration + E2E |
| Decimal precision | I | decimal(19,4/6), 4-dp rejection | unit + integration |
| Warehouse hierarchy | P | parent/type/quarantine; no capacity/zones depth UI | E2E location create |
| Location restrictions | P | active/quarantine only | service guards |
| Receiving | P | lot-aware receipt, provenance, idempotency | E2E + integration |
| Partial receipt/goods docs | N | direct one-command receipt | — |
| Supplier/PO references | P | validated ids, API only | service checks |
| Lot master | I | provenance, state, expiry, receipt link | integration + E2E |
| Lot states | P | accept/reject/quarantine/release; no depleted/recalled transitions | state machine doc |
| Serial tracking | N | not modelled | — |
| Expiry/FEFO | P | expiry eligibility, 30-day view; no auto allocator | E2E expiry + integration |
| Lot split/merge | N | movement enums reserved only | — |
| Storage conditions | N | no temperature/humidity model | — |
| Inspection | I | accept/reject/quarantine/release | integration + E2E |
| Quality hold | I | `InventoryLot` scope | integration + E2E |
| Rejected disposal | I | lot disposal posts negative Waste, requires adjustment authority, records reason/process ref, marks full disposal | 4 integration tests + lifecycle E2E |
| Reservations | P | lifecycle Active/Fulfilled/Released; no expiry/approval | integration |
| Partial reservation | P | remaining quantity; no multi-lot allocation | integration |
| Issue/picking | P | issue command; no picking/put-away task | integration + E2E |
| Actual consumption | P | manual authorized source only | integration + E2E |
| Returns | I | stock/quarantine return | integration + E2E |
| Waste | I | issue waste disposition | integration + E2E |
| Disposal/scrap | N | — | — |
| Transfers | P | legacy atomic transfer, lot eligibility | existing regression |
| In-transit/partial transfers | N | — | — |
| Cycle count | I | location/item/lot snapshot, blind count, variance review, stale-stock conflict, approved Adjust posting (M109) | 4 integration tests + count E2E |
| Replenishment | P | shortage view using existing threshold only | overview/shortages |
| Backward trace | I | receipt/provenance | integration + E2E |
| Forward trace | I | movements/issues/cases/tasks | integration + E2E |
| Genealogy split/merge | N | — | — |
| Quantity conservation | I | issue disposition reconciliation | integration |
| Recall impact | P | read model with completeness notes | E2E + integration |
| Recall workflow | N | — | — |
| Documents/certificates | N | existing asset domain not linked | — |
| Barcode/QR scanning | P | barcode master field only | catalog |
| Dashboard | I | derived overview | E2E |
| Role-based UI | P | permission gating; no per-role landing | effective permissions |
| Persian RTL | I | 4 locale dict + RTL screens | E2E screenshots |
| Tablet | I | responsive layouts | E2E screenshots |
| Accessibility | P | semantic tables/labels/focus; no axe run | code review |
| Notifications/events | N | audit only | — |
| Audit | I | every mutation audited | existing audit writer |
| Tenant isolation | I | org filters + explicit checks | `SmartInventoryTests.Tenant_Isolation…` + E2E |
| Branch isolation | P | location branch ownership; no branch-role matrix | service guards |
| Idempotency | I | opKey unique indexes | integration replay path + schema |
| Concurrency | P | serializable issue/disposition; no contention test | code + no automated evidence |
| Migration | P | M108 applied to isolated DBs; dev untouched | DB query recorded |
| Phase 29 | N | contract only | integration doc |
| Phase 30 | N | contract only | integration doc |
| Phase 31 | B | no Traveler domain | integration doc |
| Phase 32 | P | existing Consume/Waste movement reference | Phase 32 code |
| Procurement/finance | P | read references only; no valuation | limitations |

## Automated scenario coverage actually executed

- Item create (lot, inspection, expiry policy) — E2E and integration.
- Conversion box→pc and incompatible dimension rejection — E2E/integration/unit.
- Lot receipt, awaiting inspection, issue blocked, accept — E2E/integration.
- Reservation → issue → `Fulfilled`; consumption after issue — integration/E2E.
- Consumption + return + waste → issue closed, on-hand reconciled — E2E/integration.
- Quarantine → hold → issue 409 → quality release → lot release — E2E/integration.
- Forward/backward trace and impact completeness — E2E/integration.
- Cross-tenant lot/issue denial and empty lot list — integration/E2E.
- Unauthenticated overview 401 — E2E.
- Cycle count location snapshot → blind count → variance → submit → approve →
  one Adjust movement; stale snapshot conflict; tenant isolation — integration
  and E2E.
- Lot disposal partial/full, reserved-stock block, idempotent replay and
  tenant isolation — integration; UI disposal in lifecycle E2E.
- Persian RTL catalog/lot detail and tablet receiving/issue — E2E screenshots.

## Scenarios from the prompt not covered

Concurrent final-quantity contention, double-click/network-retry on every
command, PO-linked receiving, partial receipts, over/under-delivery, serial
lifecycle, lot split/merge, cycle counts, recall containment, disposal,
environmental excursions, scanner failures, document authorization and
accessibility audit. These are explicitly listed in `LIMITATIONS.md`.
