# Batch76 — Mobile Responsive Audit (findings → fixes)

Audited route inventory: shell, Page/Section/Dialog/Popover/SegmentedControl,
Cases, Queue, Production, Workbench, Finance, Governance/Members, Portal,
Assets, Equipment, Desk, Notifications, Studio, CaseDetail, Inventory, Reports,
auth pages. Method: code reading (no new screenshots; viewport proof via tests).

| # | Finding (file:line) | Fix (this batch) |
|---|---|---|
| 1 | SegmentedControl 40px targets (`ui.tsx:375`) | 44px |
| 2 | Popover trigger 40px (`ui.tsx:565`) | 44px |
| 3 | Compact `!min-h-[36px]` on touch-reachable selects/inputs (Portal filter, Production kind filter, Studio compare + transform inputs) | 44px (desktop-only TopBar search left as-is, documented) |
| 4 | Section header no wrap (`ui.tsx:107`) | `flex-wrap` |
| 5 | Cases line editor 2-col at 390 (`Cases.tsx:306`) | 1-col under `sm` |
| 6 | Portal stats `grid-cols-3` never stacks | 2-col + `sm:3` |
| 7 | CaseDetail section nav overflow, no affordance | `.scroll-fade-x` mask (RTL-aware) |
| 8 | Production `sm`/`md` breakpoint mismatch | aligned to `md` |
| 9 | Inventory balances forced-scroll table | dual-mode cards + desktop table |
| 10 | Reports numeric tables | kept scrollable (deliberate: dense numeric content) |

Not changed (verified fine): bottom nav (56px), drawer (focus/Escape/backdrop),
bottom-sheet dialogs, palette (mobile test exists), Page header wrap, form
`min-h-[44px]` inputs, RTL drawer/popover/arrow handling.
