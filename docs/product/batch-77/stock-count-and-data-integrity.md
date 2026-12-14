# Batch77 — Stock Count & Data Integrity (Track 12 detail)

See `receiving-and-reconciliation.md` for the Track 5 + 12 summary. This
file records the exact investigation that justifies not building a
stock-count model.

## What was inspected

- `src/DentalLab.Domain/Inventory/Inventory.cs` — entities: Item, Location,
  StockMovement, Reservation. No count entity, no variance entity.
- `src/DentalLab.Application/Inventory/InventoryService.cs` — operations:
  create/update/deactivate item, locations, open/receive/adjust/transfer,
  reserve/consume/waste/release, lot usage, balances, demand. No count
  operation.
- `InventoryEndpoints.cs` — no count routes.

## Why no stock-count UI was built

A count list without a posting rule would either (a) edit balances directly
(forbidden), or (b) display numbers with no backend effect (a fake feature).
Both violate the batch contract. The `Adjust` movement type exists but has
no approval workflow attached; inventing one would create authorization and
audit semantics without business approval.

## What exists instead

- Per-location balances with server-computed `belowReorder` flags.
- Full movement history per item with type filters.
- Lot usage trace (receipts vs consumptions per lot).

## Business decisions required (D1–D3 in known-limitations doc)

Count states, approver roles, and adjustment posting rules.
