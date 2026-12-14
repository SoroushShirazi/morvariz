# Batch76 — Mobile Workflow Improvements (Pillar A)

- **Cases**: line editor `grid-cols-2 → 1 col on phones` (`sm:2 md:6`);
  170px cramped selects fixed. Wizard + filters otherwise unchanged.
- **Portal**: stats `grid-cols-3 → 2 col + sm:3` (110px columns at 390 fixed).
- **Inventory**: balances table → dual-mode (mobile cards with SKU, location,
  onHand/reserved/available + reorder pill; desktop table unchanged).
- **Equipment** (Batch75 UI): filters already stack; status pills wrap;
  documents/queue sections are single-column by construction.
- **Reports tables**: deliberately left as scroll tables (dense numeric
  summaries where horizontal scroll is the honest pattern, same as desktop).
- **Members/Governance**: dual-mode already; no change.
- **Palette**: no structural change (verified usable via command-search mobile
  test); equipment group inherits the same bottom-sheet presentation.

Counts toward the 20-improvement target: editors Grids, beds, portal grid,
inventory cards (4 workflow-level changes; table lists in responsive doc).
