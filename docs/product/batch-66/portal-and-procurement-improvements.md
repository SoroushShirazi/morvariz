# Portal & Procurement Improvements (2 + 2 Items)

## Portal (`PortalOrder.tsx`, clinic-scoped, blind-404s intact)
1. Review-step line details: step 4 previously showed only a line count. It now lists each line (catalog code·name resolved from the already-fetched catalog, tooth, shade, material, quantity).
2. Review-step file list: same screen now lists attached file names from the already-fetched step-3 `files.data` (previously invisible at review time) — the operator verifies attachments before submitting. Two independently verifiable UI elements; no new queries.

## Procurement / inventory (`Procurement.tsx`)
1. Request → order trace (`RequestsTab`): new light orders query (pageSize 200) joined client-side on `requestId`; approved requests show `purchaseOrders: <orderNumber> · <status>`. Previously an approved request gave no path to its fulfillment order. One extra cheap call, same permission surface (`perm:*` on the page).
2. Match candidate receipt dates (`OrdersTab` match dialog): candidate options now show `quantity · reference · formatted date` (`createdAtUtc` was fetched but hidden) via `formatDateTime(lang)` — operators pick the right receipt when several exist.

No stock, pricing, or supplier facts invented; match mechanics and idempotency untouched.
