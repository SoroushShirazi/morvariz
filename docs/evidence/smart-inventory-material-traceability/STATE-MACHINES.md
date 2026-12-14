# Phase 33 — Domain state machines

Only states implemented in code are listed as active. Future states are marked
**not implemented** and never produced by the current system.

## 1. Item lifecycle (`InventoryItemStatus`)

```
Active ──deactivate──► Inactive ──reactivate──► Active
   │
   ├──► Restricted   (accepted on create; no dedicated transition endpoint)
   ├──► Discontinued (accepted on create; no dedicated transition endpoint)
   └──► Archived     (accepted on create; no dedicated transition endpoint)
```

- Stock operations require `IsActive = true` and `ItemStatus = Active`.
- Deactivation never deletes historical movements or lots.
- Changing tracking mode/unit after movements is prevented only for the paths
  that would corrupt stock (opening balance/adjustment); general master-data
  update does not yet support tracking-mode changes.

## 2. Lot lifecycle (`InventoryLotStatus`)

```
Receipt (RequiresInspection = true)  ──► AwaitingInspection
Receipt (RequiresInspection = false) ──► Accepted

AwaitingInspection ──accept (quality.inspect)──► Accepted
AwaitingInspection ──reject (quality.inspect)──► Rejected
AwaitingInspection ──quarantine (quality.inspect)──► Quarantined (+ hold)

Accepted ──quarantine (quality.inspect)──► Quarantined (+ hold)
Quarantined ──quality hold release (quality.override) + lot release──► Accepted
Accepted/Quarantined ──reject (quality.inspect)──► Rejected

Expired / Depleted / Recalled / Disposed
  - Expired is evaluated at read/issue time from ExpiryDate
  - Depleted/Recalled/Disposed are accepted by the model but no workflow
    currently transitions a lot into them (not implemented)
```

Additional rules:

- Rejected, Recalled, Disposed and Depleted lots cannot receive stock.
- AwaitingInspection lots cannot receive additional stock before review.
- Only Accepted lots are eligible for reservation, issue, consumption and
  normal stock return.
- A lot with an active quality hold is never eligible.
- An item with `RequiresExpiry` rejects a lot without expiry.

## 3. Receipt lifecycle

```
Draft document       not implemented (direct receiving command only)
Receive command  ──► Receipt movement posted + lot created/updated
                    └─► AwaitingInspection if item.RequiresInspection
Replay with same OpKey ──► existing receipt returned, no second movement
```

No draft/submitted/approved receipt document lifecycle exists.

## 4. Movement lifecycle

```
Posted  (append-only, immutable through the API)
```

There is no draft movement state. Corrections/reversals are not yet exposed as
dedicated Phase 33 commands; the legacy `Adjust` movement exists but is blocked
for lot-tracked items. Historical movements can never be edited or deleted via
an endpoint.

## 5. Reservation lifecycle (`ReservationStatus`)

```
Active ──issue with reservationId──► Fulfilled   (RemainingQty reaches 0)
Active ──release──► Released
Active ──consume (legacy path)──► Consumed
```

Phase 33 adds `Fulfilled` to distinguish "physically issued" from "consumed".
Partial issue reduces `RemainingQty` and keeps the reservation `Active`.
Concurrent updates are protected by the rowversion column.

Not implemented: requested/pending approval/partially reserved/expired/failed
reservation states and an automatic expiry worker.

## 6. Material issue lifecycle (`MaterialIssueStatus`)

```
Issued ──disposition(s) until remaining = 0──► Closed
Issued ──cancel──► Cancelled   (state exists; no endpoint exposes it)
```

- Remaining = issue quantity − consumed − returned − wasted.
- A disposition may not exceed remaining.
- Return to quarantine also moves the lot to Quarantined and creates a quality
  hold.
- Cancellation after physical issue is not implemented because it would require
  an explicit compensating return.

## 7. Quality hold lifecycle (existing Quality domain)

```
Active ──release (quality.override)──► Released
```

Inventory quarantine creates an `InventoryLot` scoped hold. Lot release is
blocked while any hold is Active. The hold is released through the existing
Quality workflow, not through a lot status field edit.

## 8. Transfer lifecycle (existing, unchanged)

The legacy transfer command posts `TransferOut` and `TransferIn` atomically in
one serializable transaction. No in-transit, dispatch, partial-receipt or
discrepancy states exist. Lot-tracked transfers require an eligible lot.

## 9. Cycle count lifecycle (`InventoryCountStatus`)

```
Draft ──start──► Counting ──submit (all lines counted)──► Review
                                                         ├──approve (inventory.count.approve)──► Completed
                                                         └──cancel──► Cancelled
Draft/Counting ──cancel──► Cancelled
```

- Creating a session snapshots physical ledger quantities at one location,
  optionally narrowed to one item or one lot. No balance is stored.
- Lines are recorded and recounted while `Counting`; variance =
  counted − expected.
- `Review` requires every line to be counted.
- Approval re-reads current ledger quantities. If any line's item/lot moved
  since the snapshot, approval fails with `conflict` and posts nothing.
- For every non-zero variance, approval posts one `Adjust` movement and links
  `AdjustmentMovementId` to the line. Zero-variance lines post no movement.
- `Completed` and `Cancelled` are terminal.

## 10. Disposal lifecycle

```
Lot with physical stock ──authorized disposal (inventory.adjust)──► Waste movement + InventoryDisposal
      │
      ├── partial quantity ──► lot status unchanged, remaining stock stays usable
      └── total quantity reaches 0 ──► lot status Disposed
```

- Disposal is recorded against one lot at one active location.
- Quantity must be positive and cannot exceed unreserved on-hand at that
  location.
- `opKey` makes the disposal idempotent.
- A disposal movement is a negative `Waste` ledger row; it never overwrites a
  balance. Reserved stock blocks disposal.
- Disposal does not automatically close a quality hold or a recall case; those
  remain separate authorities.

## 11. Replenishment and recall

These lifecycles remain **not implemented**: no reorder policy or replenishment
suggestion, and no recall case/disposition workflow. The recall-impact read
model is a foundation only; it does not create or close a recall.
