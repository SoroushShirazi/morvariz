# Phase 33 — Limitations and unimplemented scope

Phase 33 is **not a complete manufacturing inventory platform**. It is an
authoritative extension of the existing ledger covering item tracking policy,
lots, explicit conversions, location hierarchy, lot quality, material issue and
dispositions, traceability and recall-impact foundations.

## Not implemented

### Serial tracking
No serial master, serial identity, serial lifecycle, serial transfer/issue/
return/disposal or duplicate-serial enforcement. Only lot tracking exists.
`InventoryTrackingMode` intentionally declares only `None` and `Lot`.

### Goods-receipt document workflow
No goods-receipt header/lines, partial receipt allocation, over/under-delivery
reconciliation, put-away tasks, receiving discrepancy record, multi-line
inspection split or receipt cancellation/correction. Receiving is a direct
one-command receipt.

### Purchase-order receiving UI
Supplier and purchase-order ids can be referenced when known, but the new UI
does not pick or display them. Procurement matching remains on the existing
procurement page. No expected-inbound or ETA data is exposed.

### Cycle count / stocktake
Core location/item/lot count sessions, blind counts, snapshot cut-off,
variance review and approved ledger adjustments are implemented (M109).
Not implemented: count planning/scheduling, assigning multiple counters,
counting zero-stock items that have no movement history, partial-scope count
templates, and a dedicated reconciliation projection. Full-location and
item/lot counts run at one location only.

### Replenishment
No reorder policy entity, safety stock, lead time, replenishment suggestion,
purchase request automation or procurement integration. The overview only
counts items below the existing advisory `ReorderThreshold`; no order is
created.

### Recall case management
No `Recall` entity, recall number, authority, source document, affected range,
risk, workflow, containment, disposition, closure or notification. Only lot
holds and a recall-impact read model exist.

### Lot split / merge / blending
Movement enum values `LotSplitOut`/`LotSplitIn` are reserved but no service,
validation or UI exists. No genealogy parent/child, merge or blend.

### Disposal / scrap workflow
Authorized lot disposal is implemented (M110): limited to a lot/location,
requires `inventory.adjust`, blocks reserved stock, posts one negative `Waste`
movement and records reason/process reference. Full lot disposal marks the lot
`Disposed`. Not implemented: separate multi-step disposal approval workflow,
external destruction manifests, and a distinct scrap/reclamation model.

### Environmental monitoring / storage excursion
No temperature, humidity, excursion or monitoring integration. Configured
storage requirements and measured conditions are not modelled.

### Barcode / QR / scanner hardware
Barcode is a unique master-data field and can be searched/entered manually.
There is no camera/scanner integration, QR label generation, scan authorization
resolution or offline queue.

### Document / certificate attachments
No Phase 33 UI to attach or view lot certificates. The existing versioned
document domain could store them, but no link column or endpoint was added, so
do not claim lot evidence attachment.

### FEFO / FIFO allocator
No server-side automatic lot allocator. The lot list shows expiry and receipt
date; issue requires explicit lot selection. `Reservation` still takes a lot
string rather than allocating across lots.

### Actual consumption source
No Traveler operation attempt, machine signal or production execution record.
Actual consumption is an authorized manual entry (`Source = Manual`).
Planned/reserved/issued quantities remain separate.

### Material requirements, substitution, kitting, picking
No material-requirement entity, BOM, kit, picking task, substitute approval or
waste-factor model. Issue accepts optional case/task/reservation ids.

### Transfers
No in-transit, dispatch/receive state, partial receipt or discrepancy workflow.
Only the legacy atomic transfer exists.

### Reversals / corrections
No Phase 33 reversal/correction API. Posted movements are immutable through the
API; a dedicated compensating workflow is not exposed. Generic adjustment is
blocked for lot-tracked items.

### Reservation expiry / partial allocation states
No expiry worker, requested/approved states, partial-reserved status or
automatic revalidation after a quality hold. Existing reservations may remain
Active when a lot is quarantined; they simply cannot be issued.

### Notifications / events
No new Phase 33 domain events, outbox messages or notifications. The existing
audit writer records mutations. Control Tower/scheduling consumers are not wired.

### Financial valuation
No cost valuation, currency conversion or accounting integration. Unit cost and
currency are captured verbatim on receipts when supplied; no valuation is
computed or displayed.

### Manufacturer/supplier master data
No supplier item code, approved-supplier status, lead time, certificate,
material specification, compatibility matrix or shelf-life policy source. None
was invented.

### Storage capacity and location restrictions
No capacity, hazardous classification, temperature zone or item-location
compatibility matrix. Only active/quarantine status and tenant/branch ownership
are enforced.

### Mobile-specific optimization
The page is responsive and usable on tablet; no dedicated mobile scanning app.

## Known technical gaps

- Concurrent posting is protected by serializable transactions and rowversions,
  but no automated contention test was executed in this slice.
- Cycle-count approval deliberately rejects any stock change after the snapshot;
  there is no live-operation cut-off or merge strategy beyond starting a new
  count.
- `LotQuantitiesAsync` performs a grouped read per lot; no materialized
  projection exists. This is acceptable for current volume but not benchmarked
  at very large scale.
- Overview low-stock counting loops item × location in application code; it is
  bounded to 2,000 items but not optimized for very large catalogs.
- The overview `activeLots` counter counts all lots, not strictly "non-depleted";
  the label is "Active lots" but depleted/archived filtering is not applied.
- `Expired` is computed at read time; no background transition writes the lot
  status.
- The E2E evidence uses the isolated `DentalLabOs_Test_Mp33_E2E` database and
  synthetic names (E2E material, supplier lot strings) only.

## Explicitly not claimed

No AI forecasting, no predictive consumption, no automatic procurement, no
supplier rating, no financial valuation, no machine/telemetry integration, no
environmental monitoring, no serial genealogy, no finished-product recall
decision.
