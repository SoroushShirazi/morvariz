# Phase 33 — Smart Inventory & Material Traceability: verified discovery

Status: **discovery complete; implementation delivered as a partial, verified
foundation.** This document records the actual repository baseline before
Phase 33 changes. The implemented scope and gaps are summarized in `README.md`
and `LIMITATIONS.md`.

Baseline: branch `release/dentallab-os-1.1.0`, HEAD `b6277ad`, plus uncommitted
Phase 32 work (migration `M107_EquipmentIntelligence` applied to the isolated
`DentalLabOs_Test_Mp26` and `DentalLabOs_Test_Mp32_E2E` databases; development DB
`DentalLabOs_Dev` remains at `M103_UniqueEmail`).

## Verified existing inventory system

| Concern | Actual implementation | Evidence |
|---|---|---|
| Items | `InventoryItem` with OrgId, SKU, name, category, unit, supplier text, manufacturer/product code, reorder threshold, active flag, rowversion | `src/DentalLab.Domain/Inventory/Inventory.cs` |
| Locations | `StockLocation` with org, name, optional code, optional branch, active flag | same |
| Ledger | `StockMovement` append-only rows with type, signed quantity, unit, case/task/reservation refs, lot string, expiry, cost/currency, reason, reference, idempotency `OpKey`, actor/time | same |
| Balance | Derived at read time from movements + active reservations; no stored balance table | `InventoryService.BalancesAsync`, `StockMovementStore.OnHandAsync`, `ReservationStore.ReservedTotalAsync` |
| Reservation | `Reservation` with quantity, remaining, lot string, expiry, status Active/Consumed/Released, idempotency key | same |
| Movements | `Opening`, `Receipt`, `Reserve`, `Release`, `Consume`, `Waste`, `Adjust`, `TransferOut`, `TransferIn` | same |
| Receiving | `InventoryService.ReceiveAsync` posts a direct Receipt movement | `InventoryService` |
| Production refs | Optional case/task refs; `ConsumeDirect` requires task | `InventoryService` |
| Trace | `TraceLotAsync` returns receipts + consumes/wastes for a lot string (200-row cap) | `InventoryService` |
| Quality | `QualityHold` scopes Case/Task/Asset/Shipment; release requires `quality.override` | `src/DentalLab.Domain/Quality/Nonconformance.cs`, `QualityHoldService` |
| Procurement | Supplier, purchase request/order/line, PO receipt link to an inventory movement; procurement never posts stock | `src/DentalLab.Domain/Procurement`, `ProcurementService` |
| Documents | Versioned `DigitalAsset` + asset links; no new file store needed | existing asset domain |
| Permissions | `inventory.read`, `inventory.item.manage`, `inventory.receive`, `inventory.adjust`, `inventory.reserve`, `inventory.consume`, `inventory.export` | `PermissionCatalog` |
| API | `/api/v1/orgs/{orgId}/inventory/*` and `/api/v1/inventory/*` | `InventoryEndpoints` |
| UI | Existing `/inventory` page with overview, items, locations, receipts, adjustments, transfers, reservations, consumption, waste, movement history, lot trace, demand outlook | `frontend/src/pages/Inventory.tsx` |
| Migration | `M106_ProductionScheduling` was the latest pre-Phase-32; Phase 32 added `M107` | migrations folder |

## Confirmed gaps

1. No item tracking mode, barcode, inspection requirement, expiry requirement or
   lifecycle beyond `IsActive`.
2. No explicit unit-conversion entity; item unit is immutable and receipts reject
   other units.
3. No lot master. Lots are free-text strings on movements/reservations.
4. No lot quality state. Quarantine cannot be enforced at lot grain.
5. No serial master.
6. No location hierarchy or quarantine/receiving location classification.
7. No goods-receipt draft/partial-inspection workflow.
8. No material issue entity or issued-material custody. `Consume` directly
   removes stock and is treated as consumption.
9. No actual-consumption-vs-issued distinction.
10. No return-from-production workflow that can restock, quarantine or waste.
11. Traceability only covers Receipt/Consume/Waste; transfers and reservations are
    omitted.
12. No recall impact view at lot grain.
13. No stocktake/count session or reconciliation workflow.
14. No supplier/manufacturer lot provenance or document/certificate reference on a
    lot.
15. No quality-hold scope for an inventory lot.

## Reuse decisions

- Extend `InventoryItem`, `StockLocation`, `StockMovement`, `Reservation`.
- Keep movement ledger authoritative; no stored balance table.
- Keep procurement authoritative; reference supplier/PO ids only.
- Use `QualityHold` with a new `InventoryLot` scope for lot quarantine/release.
- Use existing `DigitalAsset` for lot evidence.
- Use existing audit/outbox; no second event bus.
- Do not implement serial tracking or full goods-receipt batch documents in the
  first slice; document them as partial/planned.

## Baseline test state (Phase 32 verified)

- Unit: 412 passed
- Integration: 696 passed
- Architecture: 10 passed
- Phase 32 browser E2E: 2 passed
- Frontend build and i18n check passed

## Post-implementation outcome (actual)

Implemented on top of the above reuse decisions: item tracking/lifecycle fields,
lot master and quality states, explicit conversions, location hierarchy,
lot-aware receiving, reservation-aware issue, consumption/return/waste
dispositions, forward/backward trace, recall-impact read model, overview and
shortage reads, and the `/inventory-center` frontend workspace.

Stage 6 added cycle-count sessions, blind count, variance review and authorized
`Adjust` posting (migration `M109_CycleCount`). Authorized lot disposal added a
`Waste` movement + disposal record (migration `M110_InventoryDisposal`).

Still unimplemented: serial tracking, goods-receipt documents, put-away,
picking/kitting, replenishment, disposal, recall case entity,
lot documents/certificates, split/merge, FEFO/FIFO allocation, in-transit
transfers, reversals, and Phase 29/30 wiring. See `LIMITATIONS.md`.

Phase 33 verified results: 424 unit, 709 integration, 10 architecture and 3
browser E2E tests passed; frontend typecheck/i18n/build passed; 26 screenshots
captured. Exact commands are in `README.md`.
