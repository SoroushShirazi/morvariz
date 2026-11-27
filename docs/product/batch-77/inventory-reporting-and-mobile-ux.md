# Batch77 — Reporting, Mobile UX & Cross-Module Integration (Track 10)

## 1. Procurement + reservation reporting (Features B77-14/15/16)

`Reports.tsx` gains three `StatusCounts` sections reusing the exact-totals
pattern (`pageSize=1` per status, drill links into the owning list):

- **Purchase requests** by status → drills to
  `procurement?view=requests&reqStatus=<s>` (lands on the new Track 4 filter).
- **Purchase orders** by status → drills to
  `procurement?view=orders&ordStatus=<s>`.
- **Reservations** by status (Active/Consumed/Released) → drills to
  `inventory?resStatus=<s>` (pre-existing URL param).

All figures are exact server counts; a missing permission degrades to the
honest `—` unavailable state, never a zero. No valuation, no forecasting.

Verified: mocked spec asserts all three sections' drill hrefs; real
`reports.spec.ts` still green on the isolated stack.

## 2. Global command palette record groups (Features B77-17/18)

`layout.tsx` `CommandPalette` gains two record groups using the same
permission-guarded list endpoints as their pages:

- **Stock items** (`inventory/items?q=`) → selects land on
  `inventory?q=<sku>` (the pre-filtered item list). Stock items are NOT
  merged into the catalog group — different domain, different page.
- **Suppliers** (`suppliers?q=`) → selects land on `procurement?supQ=<name>`.

Keyboard operation, 44px targets, and failure-hiding semantics unchanged.

## 3. Mobile UX

Every Batch77 addition follows the Batch76 responsive patterns (verified,
not restyled):

- Command-center cards: `sm:grid-cols-2 lg:grid-cols-4`.
- Item detail panel: `md:grid-cols-2` stacking.
- Trace dialog: bottom-sheet on mobile (`items-end sm:items-center`),
  scrollable movement list (`max-h-[50vh]`).
- All new buttons/selects: 44px minimum touch targets.
- Movement export + CSV: same flow on mobile (file download).

Real mobile specs (`inventory`, `procurement`, `inventory-paging` on
mobile-390) green on the isolated stack.

## 4. Cross-module links (no invented relations)

- Movements → catalog item / case (+ task anchor) — IDs from payload.
- Reservations → item / case — pre-existing.
- Item detail → movements (deep link), procurement counts.
- Request → order (same-org `requestId` match only).
- Equipment ↔ inventory: no domain relation exists; documented boundary,
  navigation via palette only.

## Files

- frontend/src/pages/Reports.tsx, frontend/src/components/layout.tsx,
  frontend/src/pages/Inventory.tsx, frontend/src/pages/Procurement.tsx.
