# Responsive strategy

Breakpoints follow the existing shell: `md` (768px) tablet drawer + bottom nav,
`lg` (1280px) rail-vs-expanded sidebar, `max-w-6xl` content column.

- New pages use the `Page`/`Section` contract (`max-w-6xl`, `p-4 sm:p-6 lg:p-8`),
  `flex-wrap` action rows, `min-w-0` truncation discipline, and horizontal
  `divide-y` card lists that collapse naturally on 390px.
- Tables avoided in new pages in favor of stacked rows (no forced desktop
  columns on mobile).
- Dialogs are bottom-sheet on mobile (`items-end … sm:items-center`), max
  `92dvh` with internal scroll.
- Touch targets ≥44px (`min-h-[44px]` on all buttons/inputs/selects).
- Verification matrix (scheduled, see SCREENSHOT-MANIFEST.md): 1440 / 1280 /
  768 / 390 on login, dashboard, cases, case detail, workflows, workflow
  builder, workflow instance, tasks, org-structure, onboarding, search.
  Status: browser evidence capture in progress; layout review is code-level
  green (no `overflow-x` traps introduced — `min-w-0` discipline kept).
