# Phase 33 — Smart Inventory & Material Traceability: Architecture

Status: implemented foundation. Scope boundaries and unimplemented areas are listed
in `LIMITATIONS.md`; this document describes only what exists in the codebase.

## 1. Domain ownership

| Concern | Authoritative owner | Phase 33 relationship |
|---|---|---|
| Physical stock, stock locations, movements, reservations | `DentalLab.Domain.Inventory` + `InventoryService` | Extended, never duplicated |
| Lots, conversions, material issues/dispositions | `DentalLab.Domain.Inventory.InventoryIntelligence.cs` | New records over the same ledger |
| Quality holds and release authority | `DentalLab.Domain.Quality.QualityHold`, `QualityHoldService` | New `InventoryLot` hold scope |
| Suppliers, purchase orders, procurement matching | `DentalLab.Domain.Procurement` | Referenced by id; no write access |
| Production tasks and cases | `DentalLab.Domain.Cases` | Referenced by id only |
| Documents / certificates | Existing versioned `DigitalAsset` domain | No new binary store |
| Audit | Existing `IAuditWriter` | Every Phase 33 mutation is audited |
| Outbox / notifications | Existing outbox relay | No new event bus |

Inventory is the only owner of physical quantities. Procurement matches a posted
receipt movement to a purchase-order line; it does not post stock. Quality can
restrict a lot, but cannot post stock. Production can reference an issue, but
cannot create a second balance.

## 2. Source-of-truth map

```
StockMovement ledger  ──► on-hand / lot quantity / location quantity
Reservation rows      ──► reserved quantity and remaining commitment
QualityHold rows      ──► eligibility veto (lot scope)
InventoryLot          ──► provenance, lot status, expiry, inspection state
MaterialIssue         ──► physical custody out of the warehouse
MaterialIssueTx       ──► consumption / return / waste dispositions
InventoryUnitConversion ─► explicit, dated entered-unit → base-unit factor
```

`InventoryCountSession`/`InventoryCountLine` snapshot ledger quantities and, on
approval, post `Adjust` movements. `InventoryDisposal` records authorized
disposal and posts a negative `Waste` movement. Neither owns a balance.

No stored balance table exists. `InventoryItem`, `StockLocation`, `Reservation`,
`InventoryLot` and `MaterialIssue` never carry an authoritative on-hand column.

## 3. Stock ledger

`StockMovement` remains append-only. Phase 33 adds these movement types:

| Type | Sign | Effect |
|---|---|---|
| `Issue` | negative | Custody leaves the warehouse for a production reference |
| `Return` | positive | Custody returns to a destination location |
| `LotSplitOut` | negative | Reserved for a future authorized lot split; not yet exposed |
| `LotSplitIn` | positive | Reserved for a future authorized lot split; not yet exposed |

Existing types `Opening`, `Receipt`, `Reserve`, `Release`, `Consume`, `Waste`,
`Adjust`, `TransferOut`, `TransferIn` are unchanged. `Reserve`/`Release` remain
non-physical reservation markers and are excluded from on-hand.

All ledger quantities are stored in the item base unit. When an actor enters a
different unit, `EnteredQuantity`, `EnteredUnit` and `ConversionId` preserve the
original input while `Quantity`/`Unit` hold the authoritative base quantity.

Issue, consumption, return and waste post inside `Serializable` database
transactions. This prevents two concurrent issues from both consuming the final
available quantity.

## 4. Balance and availability

```
onHand(item, location)   = SUM(physical movement quantities)
onHand(lot, location)    = SUM(physical movement quantities with LotId)
reserved(item, location) = SUM(RemainingQty of Active reservations)
available(lot, location) = onHand(lot, location) - active reservations for that lot
                           only when lot.Status = Accepted, not expired,
                           expiry known when required, and no active quality hold
```

Quarantine, rejection, recall, disposal, expiry and active holds force lot
availability to zero. Quantities are never removed from on-hand merely because
a lot is restricted; the restriction is an eligibility veto.

## 5. Lot model

An internal lot is created on the first lot-aware receipt. If the item is not
lot-tracked and no lot number is supplied, an `AUTO-yyyyMMdd-xxxxxxxx` internal
identity is generated; this is explicitly a system identifier, never a claimed
supplier/manufacturer lot.

Lot provenance fields: `LotNumber` (internal), `SupplierLot`,
`ManufacturerLot`, `SupplierId`, `PurchaseOrderId`, `ReceiptMovementId`,
`InitialLocationId`, `ManufactureDate`, `ExpiryDate`, `ReceivedAtUtc`, `Notes`.

Lot states: `AwaitingInspection`, `Accepted`, `Quarantined`, `Rejected`,
`Expired`, `Depleted`, `Recalled`, `Disposed`. `Expired`/`Depleted` are not yet
automatically transitioned by a background job; expiry is evaluated at read and
issue time.

Lot quantities are always derived from movements with a matching `LotId`.
Legacy movements with a free-text lot and no `LotId` remain visible as legacy
provenance and are not counted as verified lot stock.

## 6. Quality integration

Quarantine calls `QualityHoldService`'s authoritative hold store by inserting a
`QualityHold` with `ScopeKind = InventoryLot`. A warehouse user cannot release
a lot while the hold is active: lot release returns a conflict until the Quality
workflow releases the hold with `quality.override`. Lot acceptance/rejection/
quarantine require `quality.inspect`; release requires `quality.override`.

Quality officers do not automatically receive inventory administration rights;
the permissions remain separate.

## 7. Unit conversions

`InventoryUnitConversion` rules:

- At least one side must be the item's base unit.
- Both units must be supported and belong to the same dimension family
  (mass, volume, length, count).
- Factor must be > 0 and ≤ 1,000,000.
- `(item, from, to, effectiveFrom)` is unique.
- Dated effective ranges allow a new factor without rewriting history.
- Conversion output must fit four decimal places or the command is rejected.
- Only `Approved` conversions are used.
- No circular graph exists because conversion must touch the base unit.

## 8. Locations

`StockLocation` gains `ParentLocationId`, `LocationType` and `IsQuarantine`.
Types: General, Warehouse, Zone, Shelf, Bin, Receiving, Quarantine, Production,
Dispatch. Parent references are tenant-checked. Quarantine locations are visible
but excluded from normal issue/restock eligibility. Capacity, temperature and
humidity are not modelled because no authoritative source exists.

## 9. Receiving

Phase 33 adds `POST /inventory-center/lots/receive`, which supports supplier and
manufacturer lot references, manufacture/expiry dates, supplier/purchase-order
references, unit conversion, optional cost/currency, reference and notes.
Optional `OpKey` makes the receipt idempotent. It posts one `Receipt` movement.

There is no multi-line goods-receipt document, partial-inspection allocation,
put-away task or over/under-delivery reconciliation in this phase. See
`LIMITATIONS.md`.

## 10. Issue and dispositions

A `MaterialIssue` records physical custody leaving a location. It optionally
references a case, task, reservation, lot and reference text. It posts exactly
one negative `Issue` movement.

Disposition transactions:

| Kind | Ledger effect | Notes |
|---|---|---|
| `Consumption` | None (stock already left at issue) | Authorized manual entry; source is `Manual` |
| `ReturnToStock` | Positive `Return` movement | Destination must be active, non-quarantine; lot must be eligible |
| `ReturnToQuarantine` | Positive `Return` movement | Requires `quality.inspect`; sets lot quarantined and creates a hold |
| `Waste` | None | Reason required; waste is already outside warehouse stock |

Disposition quantities may not exceed the issue's remaining quantity. An issue
closes when the remaining quantity reaches zero. Actual consumption is never
inferred from a reservation or planned quantity.

## 11. Traceability

Forward trace: lot → posted movements → issues → dispositions → case/task ids
and numbers. Backward trace: lot → receipt/opening movements and provenance.
Both return explicit completeness notes. Reserved stock is reported separately
and is never presented as consumed. Missing supplier/manufacturer lot or receipt
link is reported as unknown/missing, not as a green status.

Impact analysis aggregates on-hand, reserved, issued, consumed, returned and
wasted quantities plus affected holds, cases and tasks. Disposal is currently
always zero because no disposal workflow exists.

## 12. Cycle count and disposal

Cycle count snapshots physical ledger quantities for one location, optionally
narrowed to one item or lot, into count lines. Counters record observed
quantities; a separate approver permission authorizes adjustment. Approval
re-reads the ledger and rejects a stale snapshot, then posts one `Adjust`
movement per non-zero variance. Reserved/quarantined quantities are included in
the physical snapshot but remain governed by their own eligibility rules.

Disposal targets one lot at one location and posts one negative `Waste`
movement. It requires `inventory.adjust`, records a reason/process reference and
blocks quantities reserved for production. Partial disposal leaves the lot
usable; full disposal marks it `Disposed`. Neither count nor disposal writes a
balance directly.

## 13. API and security

All routes are under `/api/v1/orgs/{orgId}/inventory-center`, require
authentication and a permission, and resolve tenant from the server-side
membership context. The route `orgId` must equal the context org. Lot, item,
reservation, supplier and purchase-order references are re-validated against
the caller's tenant. Errors use the existing problem+json factory.

## 14. UI

`/org/{orgId}/inventory-center` replaces Inventory in primary navigation; the
legacy `/inventory` route remains available. Tabs: Overview, Material catalog,
Receiving, Lots, Issue & consumption. All figures come from the API; no client
balance arithmetic is authoritative. Persian/Arabic RTL, English and German copy
are included. Tablet layouts use the existing responsive primitives.
