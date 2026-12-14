# Phase 33 integration — inventory and material traceability boundary

Status: **existing inventory remains authoritative.** Phase 32 adds references
only.

## Reused inventory facts

- `InventoryItem` (SKU, name, unit, lot/expiry attributes)
- `StockLocation`
- `StockMovement` (`Consume`, `Waste`, receipts, etc.)
- Existing reservation/issue/return/waste behavior

## Maintenance parts relationship

`EquipmentMaintenancePart` stores:

- work-order id
- existing item id
- existing stock-movement id
- quantity, unit, lot, note
- actor/time

Validation performed by `EquipmentCenterService`:

1. Item belongs to the same organization.
2. Movement belongs to the same organization.
3. Movement belongs to the same item.
4. Movement type is `Consume` or `Waste`.
5. Referenced quantity is positive and does not exceed the posted movement
   quantity.
6. Unit matches the item unit.
7. Lot matches the movement lot when the movement carries a lot.
8. The same work order cannot reference the same movement twice.

Adding a part reference **does not** create, reverse or adjust a stock
movement. A failed inventory movement cannot be marked consumed by this page.
There is no second stock balance, lot table, issue ledger or valuation.

## Missing Phase 33 capabilities

- No maintenance-specific issue/return transaction was invented; the
  technician must use the existing inventory service to post a movement first.
- No spare-part compatibility catalog exists. Names are never treated as proof
  of compatibility.
- No supplier lead-time or procurement dependency is inferred.
- No inventory reversal workflow is initiated from the work order.

## Future interface

Phase 33 may add a typed "issue parts for work order" command that posts the
authoritative movement and returns its id; Phase 32 would then reference that
movement with the same validation. No destructive stock migration is required.
