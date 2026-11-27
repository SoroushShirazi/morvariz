# Batch77 — Test Results

## Backend (`dotnet test`, Test DB `DentalLabOs_Test`, synthetic users only)

- Integration: **421/421 passed** (2m04s), incl. new
  `Batch77InventoryTests` 3/3:
  - `Item_Search_Sorts_By_Name_Sku_And_Newest` (incl. legacy default +
    invalid-value rejection).
  - `Order_Search_Filters_By_Item_And_Movements_By_Reservation`
    (positive + empty-Guid negative).
  - `New_Filters_Are_Blind_Cross_Org` (empty list + blind 404).
- Unit: 77/77. Architecture: 8/8. Total backend: **506/506, 0 failed.**

## Mocked browser (`playwright.mock.config.ts`, Test API :5199 + vite :5190)

- New `e2e-mock/batch77.spec.ts`: **4/4 passed** (command center + sort +
  detail; movement filter + trace dialog; procurement URL filters + order
  link; reports drill links).
- Full mocked suite: **49/49 passed** — no palette/layout regressions.

## Real browser (isolated stack :5299/:5290, E2E DB `DentalLabOs_Test_E2E`)

- `inventory.spec.ts`, `procurement.spec.ts`, `inventory-paging.spec.ts`,
  `reports.spec.ts`: **all green, desktop-1280 + mobile-390**
  (16 + 6 in the final runs).
- Test-side-only assertion updates (product behavior unchanged):
  - `procurement.spec.ts`: status assertions scoped to `li` rows (new hidden
    filter `<option>`s collided with exact-text matches).
  - `inventory.spec.ts`: new-item form fields scoped to the Stock items
    section (new movements item-filter select shares the `Item name` label).
  - `inventory-paging.spec.ts`: `1 · 27` → `1 / 2` (pre-existing Batch76
    pager improvement `page / pages`; spec never updated — stale before
    Batch77, confirmed via `git diff HEAD` showing ListPager untouched by
    Batch77).

## Static gates

- `npx tsc --noEmit`: clean.
- `vite build` (`npm run build`): success in 4.32s (pre-existing chunk-size
  warning only).

## Not run

- Full 47-spec real-E2E gate: out of scope for this batch; the four
  inventory/procurement-adjacent specs plus full mocked + backend suites
  provide the verification. Foreign `:5173` occupant untouched throughout.
