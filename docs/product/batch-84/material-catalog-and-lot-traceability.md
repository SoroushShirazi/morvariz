# Batch84 — Material Catalog & Lot Traceability

- Identity: `InventoryItem.Manufacturer` + `ManufacturerProductCode`
  (declared, verbatim; no certification claims).
- Lots: `StockMovement.Lot` + `Reservation.Lot` (receipt-first validation
  unchanged) + new declared-only `ExpiryDate` on movements and
  reservations (received → reserved → consumed propagation verified).
  No expiry inference, no holds expire automatically.
- Consumption integrity: Serializable transactions + RowVersion +
  opKey idempotency + availability guards already prevent negative and
  concurrent-consumption hazards (Batch77 + Batch84 tests).
- Trace: `LotTrace` (receipts vs consumptions, bounded 200, explicit
  scan window) unchanged; expiry now rides along.
- Procurement receipts stay lot-free at the link row by design (the lot
  lives on the inventory movement the receipt matches).
