# Phase 30 integration — Intelligent Production Scheduling

Status: **availability primitives exist; scheduling not wired.** Phase 33 does
not create, change or cancel schedules.

## Implemented primitives a future scheduling adapter can read

- item/unit/conversion master (`InventoryItem`, `InventoryUnitConversion`)
- lot eligibility (Accepted, unexpired, expiry policy, no quality hold)
- on-hand / reserved / available at item, location and lot grain
- shortages of items below reorder threshold
- active reservations and reservation fulfillment status
- open material issues and remaining custody
- explicit unit conversion for required quantities

## Contract to add (not implemented)

```jsonc
// GET /inventory-center/availability?itemId&branchId&locationId&requiredOn
{
  "itemId": "guid",
  "unit": "pc",
  "onHand": 120,
  "reserved": 50,
  "available": 70,
  "eligibleLots": [
    { "lotId": "guid", "lotNumber": "LOT-1", "expiryDate": "2026-12-01",
      "available": 70, "selection": "FEFO" }
  ],
  "shortage": { "quantity": 30, "reasons": ["quarantine", "expiry"] },
  "calculatedAtUtc": "…"
}
```

Scheduling must revalidate availability at schedule commit time; availability is
time-sensitive and reservations may change. FEFO/FIFO selection is not yet
implemented as a server allocator; the lot list exposes expiry and received
dates so a future adapter can choose.

No expected-inbound quantity is exposed because no verified procurement ETA
source exists. No lead time is fabricated.
