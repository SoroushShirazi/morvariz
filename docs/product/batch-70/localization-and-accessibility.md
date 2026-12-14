# Localization and Accessibility

## Locales (FA/EN/AR/DE, RTL/LTR)
- 15 new keys ×4 verified present (4 occurrences each): overview title/hint, view-details,
  invoice/payment section labels, recorded-by removed before ship (see below), invoice
  number, export ledger + cap note, 6 aging labels.
- Removed before final: `recordedBy` (actor shown inline without a label — dead key deleted
  in all 4 locales rather than shipped unused).
- Money renders as bare numbers + ISO code (`150 USD`, locale digits via `tnum`);
  stored decimals never reformatted or rounded in the UI. Dates via `formatDateTime`.
- RTL proven by mocked browser test (fa overview heading, empty states).

## Accessibility
- Overview cards are definition lists with real buttons (`aria-label` includes the status/
  invoice number — distinct names, fixed as part of this batch).
- Detail drawer toggles use `aria-expanded`; pager keeps the Batch67 labeled pattern;
  errors use `role=alert` with retry; empty states are text.
- Keyboard: all actions are native controls with 44px targets and visible focus; locale
  date inputs keep `dir=ltr tnum` for unambiguous entry.
