# Mobile Navigation UX Specification (Batch107)

Not a shrunk sidebar: dedicated composition.

- Compact top app bar (brand + menu/theme/lang/profile controls) — visible below `lg` (was `md`; widened for tablet drawer trigger).
- Bottom nav (`md:hidden`, safe-area padded): Home · dynamic second (Members for admins / Work queue for technicians / Cases fallback) · Digital Studio · More. 56px touch targets, icon + short label, active state.
- More opens a full drawer: `role=dialog`, `aria-modal`, autofocus close, backdrop click + Escape close, body scroll lock, focus restore to the opener (More or tablet menu, tracked via `drawerOpener`).
- Drawer docks at inline-START (`start-0`): enters from left in LTR, right in RTL (`initial/animate/exit x` keyed off `dir`).
- Drawer content = same registry: search at top, pinned (if any), all 8 groups expanded by default, active route highlighted, profile + sign-out at bottom; closes on destination pick.
- Viewport evidence: 390px EN + FA (home, drawer, drawer-search).
