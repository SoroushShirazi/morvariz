# Batch77 — Stock Movement & Traceability (Track 3)

## 1. Server-side `reservationId` movement filter (Feature B77-01)

- **Previous:** `ListMovements` accepted item/location/case/task/type only.
  Proving "every movement of reservation R" required client-side filtering of
  an unbounded query — or was impossible.
- **New:** optional `reservationId` query param, threaded port → store
  (`Filtered` gains one predicate) → service → `MovementQuery` →
  endpoint. Cross-org callers still get blind-404 via the existing item/case
  guards; the predicate itself is org-scoped (`OrgId` on every row).
- **Files:** `Application/Inventory/Ports/InventoryStores.cs`,
  `Infrastructure/Inventory/Stores/InventoryStores.cs`,
  `Application/Inventory/InventoryService.cs`,
  `Api/Inventory/Dtos.cs`, `Api/Endpoints/InventoryEndpoints.cs`.
- **Tests:** `Batch77InventoryTests.Order_Search_Filters_By_Item_And_Movements_By_Reservation`
  (positive + empty-Guid negative) and blind cross-org.

## 2. Movement row source links (Feature B77-06)

- **Previous:** rows printed `caseNumber` as plain text; reservation IDs were
  invisible; item SKUs were plain text.
- **New:** item SKU → catalog item page; case number → case page (with
  `#task-<id>` anchor when the movement carries a task); reservation →
  `Reservation trace` button opening the trace dialog. Task-only movements
  (no case) show a short honest `task <8-hex>` marker instead of a dead link.
- **Files:** frontend/src/pages/Inventory.tsx (movements section).
- **Rule honored:** no invented relationships — every link uses IDs already
  present in the `StockMovementDetails` payload.

## 3. Reservation trace dialog (Feature B77-07)

- **Previous:** no reservation→movement view existed.
- **New:** `ReservationTraceDialog` fetches the reservation (`GET
  .../reservations/{id}`, existing endpoint) plus its movements via the new
  `reservationId` filter, listing type/qty/location/reason/reference in
  newest-first server order. The backend remains the balance authority; the
  dialog states no balances.
- **Files:** frontend/src/pages/Inventory.tsx; i18n `reservationTrace`,
  `close` (existing).
- **Tests:** mocked spec opens the dialog from a movement row and asserts the
  reservation SKU + `Reserve` chain row.

## 4. Movement item filter + CSV export (Features B77-08/09)

- **Previous:** movements filtered by type only; no export.
- **New:** `moveItem` URL param (server `itemId` filter, pre-existing) with an
  item dropdown; enables deep links (`inventory?moveItem=<id>`) from the item
  detail panel and future callers. Export button downloads the current
  filtered view bounded at 200 rows (disclosed in `exportCappedHint` and the
  filename), built with the shared guarded `downloadCsvFile` (formula-guard +
  BOM identical to Finance/Equipment/Reports exports).
- **Files:** frontend/src/pages/Inventory.tsx; `utils/csv.ts` reused
  unchanged; i18n `exportCsv` (existing), `exportCappedHint` (new ×4 langs).

## What was NOT built (by design)

- No balance recomputation from movements (backend derivation stays
  authoritative).
- No history edits/corrections UI (append-only ledger; compensating movements
  only).
- No lot/expiry/serial semantics beyond the existing trace-only `lot` field.
