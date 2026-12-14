# Navigation & Shell Closure (Batch109)

Batch107 implementation re-verified live on Demo + Test stacks (EN/FA, desktop rail/expanded, tablet rail+drawer, mobile bottom-nav+drawer):
sidebar L/R placement, drawer edge + direction, group expand/collapse with active auto-open, `aria-current`, pins persist, both searches, profile/sign-out, breadcrumbs, back/forward/refresh, permission filtering (technician mobile scope).

No changes required in Batch109. Registry still single-source (NAV_GROUPS, 39/39 reachable incl. subscription). No duplicate route definitions introduced anywhere (App.tsx owns routes; layout owns nav labels).
