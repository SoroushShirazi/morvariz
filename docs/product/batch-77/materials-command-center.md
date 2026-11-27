# Batch77 — Materials Command Center (Track 1)

## Previous behavior

`Inventory.tsx` opened directly on the Balances table. There was no
operational overview: open procurement requests, orders awaiting receipt, and
active reservations were invisible unless the user opened Procurement or
scrolled to the reservations list. The demand-outlook section existed but
answered only the coverage question.

## New behavior

`CommandCenterStrip` (frontend/src/pages/Inventory.tsx) renders four live
cards above Balances:

1. **Stock records** — count of loaded balance rows (exact, client-side count
   of the authoritative balances payload).
2. **Open requests** — exact server total of `purchase-requests?status=Submitted`
   (`pageSize=1`, total only — no invented sums).
3. **Orders awaiting receipt** — exact sum of two server totals (`Sent` +
   `PartiallyReceived`); each is an exact count, so the sum is exact.
4. **Active reservations** — exact server total of
   `inventory/reservations?status=Active`.

Every card states its source rule in `commandCenterHint`; result caps are
disclosed (totals, not row data). Cards 2–3 deep-link to the pre-filtered
Procurement views (`reqStatus=Submitted`, `view=orders`) — the filters are
URL-persisted (Track 4), so the link lands on the exact population counted.

## Files

- frontend/src/pages/Inventory.tsx — `CommandCenterStrip`, strip placement.
- frontend/src/i18n/strings.ts — `commandCenter`, `commandCenterHint`,
  `stockRecords`, `openRequests`, `ordersAwaitingReceipt`,
  `activeReservations` (FA/EN/AR/DE).

## Backend/API dependency

None new: reuses existing list endpoints with `pageSize=1` totals
(`purchasing totals are exact counts returned by the server`).

## Authorization

Same permissions as the underlying pages (`inventory.read` for balances and
reservations; `procurement.request` for requests/orders). A user without
procurement permission sees the honest `—` unavailable state, never a zero.

## Verification

- Mocked: `frontend/e2e-mock/batch77.spec.ts` — command-center counts render
  from mocked totals.
- Real-API: balances/reservations/requests/orders totals verified via backend
  integration tests for the underlying endpoints (existing suites, still green).

## Limitations

- Cards are point-in-time totals, not alerts; no thresholds are inferred
  (reorder attention stays on the `belowReorder` flag from the balances
  payload, which uses the stored advisory `ReorderThreshold`).
- No valuation, forecast, or supplier-performance figures (domain has none).
