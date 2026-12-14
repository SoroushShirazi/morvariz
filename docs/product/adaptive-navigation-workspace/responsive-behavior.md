# Responsive Behavior (MP02)

Recents render only when `!nav.rail` (expanded desktop + drawer incl. tablet/mobile drawers); rail shows icons only (no recents — correct: tooltips stay unambiguous). Account workspace sections stack on mobile (grid max-w-lg). Home strip wraps. Drawer variant reuses the same SidebarBody (single code path). Verified viewports: 1280 desktop (evidence), drawer path shared with Batch107's 390/834 coverage. Touch targets unchanged (44px rows/buttons).
