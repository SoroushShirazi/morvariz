# Batch77 — Procurement Command Center (Tracks 4–5)

## 1. URL-persisted filters (Features B77-10/11/12)

All three procurement tabs previously kept filters in local state only:
refreshing or sharing a link lost the view. Server-side filters already
existed for every one of them; Batch77 only persists them in the URL.

| Tab | Param | Server filter (pre-existing) |
|---|---|---|
| Suppliers | `supQ` | `suppliers?q=` |
| Requests | `reqStatus` | `purchase-requests?status=` |
| Orders | `ordStatus` | `purchase-orders?status=` |

Each tab keeps the Desk/Cases draft-then-Apply pattern (text inputs edit
drafts until Apply; selects commit at once) and a `Reset filters` button.
`view` is preserved across commits so a filter Apply never kicks the user
back to the suppliers tab. Touch targets raised to 44px on the tab bar.

## 2. Order `itemId` filter, server-side (Feature B77-02)

- **Previous:** no way to list orders containing item X except loading all
  orders client-side.
- **New:** `purchase-orders?itemId=` filters via `Any` over order lines
  (same org). Wired through port → store → service → DTO → endpoint.
- **UI:** item dropdown on the Orders tab (`ordItem` URL param) reusing the
  existing items lookup; combinable with `ordStatus`.
- **Item detail:** the expandable panel's order count/numbers use this
  filter — the item→procurement navigation that was missing.
- **Tests:** backend positive/negative/blind-org; mocked spec asserts the
  orders tab item filter is URL-driven.

## 3. Request→order navigation (Feature B77-13)

- **Previous:** the fulfillment trace (`orderForRequest`) printed order
  number + status as plain text.
- **New:** the order number is a link to `procurement?view=orders` — the
  authoritative order workspace. No relationship is inferred: the link renders
  only when an order with a matching `requestId` is present in the
  same-org orders payload.
- **Match explanation** (pre-existing, verified, kept): the match dialog
  lists actual candidate receipt movements (quantity · reference · timestamp)
  from the server `type=Receipt` query; over-receipt and duplicate-match
  guards stay server-side.

## 4. Receiving visibility (Track 5)

Verified and preserved, not duplicated: order detail already shows
ordered/received/remaining per line; the match-receipt flow never posts stock
(link table only); receipts enter stock exclusively through the inventory
receipt path. Batch77 adds no second receiving ledger — the one genuine gap
(partial-receive presentation) was already covered by the per-line remaining
quantities. Documented as reused.

## Files

- frontend/src/pages/Procurement.tsx (all three tabs + order link).
- Backend order filter: `Application/Procurement/Ports/ProcurementStores.cs`,
  `Infrastructure/Procurement/Stores/ProcurementStores.cs`,
  `Application/Procurement/ProcurementService.cs`,
  `Api/Procurement/Dtos.cs`, `Api/Endpoints/ProcurementEndpoints.cs`.
- i18n: `resetFilters`, `allStatuses`, `apply`, `supQ`-adjacent strings all
  pre-existed; tab-bar 44px change is style-only.

## Verification

- Backend: `Batch77InventoryTests` order-filter test green.
- Frontend: mocked spec — supplier search commits `supQ`, request status
  commits `reqStatus` and filters rows, order link points at `view=orders`,
  order status commits `ordStatus` and filters rows.
