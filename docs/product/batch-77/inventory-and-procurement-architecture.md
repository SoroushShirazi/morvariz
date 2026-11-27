# Batch77 — Inventory & Procurement Architecture (Phase 0 discovery)

## 1. Domain entities (`src/DentalLab.Domain/Inventory/Inventory.cs`)

Tenant root is `OrgId` on every record; case/task links are bare `Guid` refs
checked by services (ADR-0008: no cross-schema FKs, no navigations).

- `StockMovementType`: Opening, Receipt, Reserve, Release, Consume, Waste,
  Adjust, TransferOut, TransferIn. On-hand effect: Opening/Receipt/TransferIn
  (+), Consume/Waste/TransferOut (−), Adjust (±signed). Reserve/Release are
  trace-only (zero on-hand); reserved totals derive from active reservations.
- `ReservationStatus`: Active, Consumed, Released.
- `UnitsOfMeasure`: closed vocabulary (`g,kg,ml,l,pc,pack,m`); cross-unit
  operations are rejected — no conversions exist anywhere.
- `InventoryItem`: Sku (UQ per org), Name, Category, Unit, Supplier
  (free text), ReorderThreshold (advisory only), IsActive, RowVersion.
  No valuation, expiry, serial, or lot-batch fields.
- `StockMovement`: ItemId, LocationId, Type, Quantity, Unit, CaseId/TaskId,
  ReservationId, Lot (trace only), UnitCost/Currency (informational),
  Reason/Reference, OpKey (UQ per org → idempotent relay), RowVersion.
  Ledger is append-only; corrections are compensating movements.
- `Reservation`: ItemId, LocationId, Quantity, RemainingQty, CaseId/TaskId,
  Status, Note. Serializable allocation transactions; blind-404 cross-org.
- `StockLocation`: Name (UQ per org), IsActive.

## 2. Procurement domain (`src/DentalLab.Domain/Procurement/`)

- `PurchaseRequest`: Draft→Submitted→Approved/Rejected, Cancel from
  Draft/Submitted. Carries ItemId + Quantity.
- `PurchaseOrder`: Draft→Sent→PartiallyReceived→Received→Closed, Cancel from
  Draft/Sent. Lines carry ItemId + ordered/received quantities.
- `MatchedReceipt`: link table (movement↔line, UQ on movement) — matching
  NEVER posts stock; receipts enter stock only via the inventory receipt path.
  Over-receipt rejected; re-match idempotent.
- `Supplier`: Name, contact fields, IsActive. No prices, lead times, scores.
  No supplier↔item FK (order lines reference items directly).
- `SupplierIntel`: counted facts only (order/receipt/discrepancy counts).
- `DemandOutlook`: math-only (trailing average × lead time vs on-hand + open
  PO inflow); shortfall is a rule flag, never a prediction.

## 3. Services & endpoints

- `InventoryService`: SearchItems (q/category/isActive + **Batch77 sort**:
  `name|sku|newest`, default Sku), ListMovements (item/location/case/task/type
  + **Batch77 reservationId**), SearchReservations, balances (derived
  OnHand−Reserved), reserve/consume/waste/release, receive/adjust/transfer,
  lot usage. Permission `inventory.read` / `inventory.manage`.
- `ProcurementService`: suppliers CRUD, requests lifecycle, orders lifecycle,
  match-receipt, intel. `SearchOrders` gains **Batch77 itemId** (join over
  order lines). Permission `procurement.request` / `procurement.manage`.
- Endpoints: `InventoryEndpoints` (items, balances, demand, lots,
  movements, reservations), `ProcurementEndpoints` (suppliers, requests,
  orders, match). All auth + org-scoped + service permission checks +
  blind-404s; suspended-org writes blocked; pagination validated (1–200);
  deterministic ordering throughout.

## 4. Batch77 deltas (additive, no schema change)

| Change | Files |
|---|---|
| Movement `reservationId` filter | Port `InventoryStores.cs`, `InventoryStores.cs` (Filtered), `InventoryService`, `Dtos.MovementQuery`, `InventoryEndpoints` |
| Order `itemId` filter (line join) | Port `ProcurementStores.cs`, `ProcurementStores.cs` (Any over lines), `ProcurementService`, `Procurement/Dtos.PurchaseOrderQuery`, `ProcurementEndpoints` |
| Item `sort=name\|sku\|newest` (default Sku) | Port + store switch, `InventoryService` validation, `Dtos.ItemQuery`, `InventoryEndpoints` |

No migration: all filters are query-time predicates over existing columns
(all indexed via existing org/item FKs). No new tables, no new states, no
new valuations, conversions, thresholds, or lead times.

## 5. Verified boundaries (do NOT build)

- No equipment↔inventory or asset↔inventory relations exist: navigation only.
- No stock-count/adjustment-approval domain: direct balance edits forbidden.
- No valuation/costing, expiry/serial/lot-batch semantics, compatibility
  rules, reorder automation, or supplier performance data.
- `DentalLabOs_Dev` read-only; Test writes only via isolated infra.
