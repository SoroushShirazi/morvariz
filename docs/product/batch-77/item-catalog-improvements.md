# Batch77 — Item Catalog Improvements (Track 2)

## 1. Server-side sort (Feature B77-04)

- **Previous:** `SearchItems` ordered deterministically by Sku only; the UI
  had no sort control.
- **New:** `?sort=name|sku|newest` (validated; anything else → `validation`
  error). Default remains Sku, so existing callers are unaffected.
  `newest` is creation order labeled honestly (no UpdatedAt column exists).
- **Files:** port `InventoryStores.cs`, store `InventoryStores.cs`,
  `InventoryService.SearchItemsAsync`, `Api/Inventory/Dtos.ItemQuery`,
  `Api/Endpoints/InventoryEndpoints.cs`.
- **UI:** sort select in `ItemSection`, committed to the `sort` URL param
  (`onSort` → `commit({sort, ipage:null})`), reset with the other filters.
- **Tests:** `Batch77InventoryTests.Item_Search_Sorts_By_Name_Sku_And_Newest`
  (incl. legacy default + invalid value); mocked spec asserts `sort=name` in
  the URL after selection.

## 2. Expandable item detail (Feature B77-05)

- **Previous:** item rows showed identity + status only; per-item stock,
  movements, reservations, and procurement links required separate navigation.
- **New:** `View details` toggle per row (`ItemDetailPanel`):
  - Stock by location from the already-loaded authoritative balances payload
    (no second source of truth).
  - Recent-activity counts: movements, reservations, purchase requests, and
    purchase orders filtered server-side by `itemId` — orders use the new
    Batch77 `itemId` filter; order numbers are listed.
  - Movements count deep-links to `inventory?moveItem=<id>` (Track 3 filter).
- **Files:** frontend/src/pages/Inventory.tsx (`ItemDetailPanel`,
  `expandedId` state, `balances` prop threading).
- **i18n:** `viewDetails` (existing), `hideDetails`, `stockByLocation`,
  `noRecords` (FA/EN/AR/DE).

## 3. What was reused, not rebuilt

- Validation, uniqueness (Sku UQ per org), deactivate/reactivate, closed unit
  vocabulary — untouched.
- No product metadata invented: only stored fields (sku, name, category,
  unit, reorderThreshold, isActive, supplier free text) are displayed.

## Verification

- Backend: 3/3 `Batch77InventoryTests` green; full backend suite pending
  (Phase 10 gate).
- Frontend: `tsc` clean; mocked spec covers sort commit + detail expansion.
