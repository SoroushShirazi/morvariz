# Batch76 — Responsive Tables, Forms & Dialogs (Pillar A)

## Tables
Strategy per table (audited, not blanket-converted):
- Members/Governance: dual-mode already (mobile cards + `hidden md:block` table).
- Inventory balances: converted to dual-mode this batch (cards carry identical
  figures; desktop table byte-identical).
- Reports summaries: kept as `overflow-x-auto` scroll tables — dense numeric
  content where scrolling is legitimate on both viewports; sticky header retained.

## Forms
- Cases line editor stacks to 1 column under `sm` (fix above).
- All inputs already `min-h-[44px]` (`TextInput`/`Select`); date inputs gain
  no custom picker (native controls = correct touch keyboards).
- Studio numeric inputs raised to 44px (graphite panel keeps desktop density).

## Dialogs
- Shared `Dialog` already bottom-sheet on mobile / centered card on `sm:+`
  (`ReasonDialog`/`ConfirmDialog`/link dialogs inherit). No per-dialog forks.
- Studio link/preview flows use the same bottom-sheet; no new modal system.
- Focus management + Escape/backdrop close already in shell + Dialog; verified
  by mocked drawer/palette tests.
