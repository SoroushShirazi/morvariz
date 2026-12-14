# Batch76 — Mobile Navigation & Layout (Pillar A)

## Touch targets (ui.tsx)
- `SegmentedControl` options 40→44px (Cases status, Queue tabs, theme/density).
- `Popover` trigger 40→44px (bell, globe, palette, avatar, density controls).
- Portal invoice filter + Studio compare select + transform inputs raised to
  44px min-height (compact `!min-h-[36px]` removed where the control is
  reachable on phones). Desktop-only TopBar search intentionally unchanged
  (never rendered below `md`).

## Layout
- `Section` header now `flex-wrap`: long titles + actions (copy-link, portal
  filter select) no longer squeeze at 320–360px.
- Case detail section nav: `scroll-fade-x` edge-fade affordance (mask only,
  no layout change, RTL-aware via `inline-end`).
- Production board breakpoints aligned to `md` (picker + column visibility
  match the 2-col grid; previously 640–767px showed all 4 stacked while the
  picker claimed single-stage).
- `index.css`: `.scroll-fade-x` utility + `.studio-canvas:focus-visible` ring.
  No global zoom/UX behavior changed; `touch-action` scoping stays on canvas.

## Shell (verified, unchanged)
Bottom nav (56px targets), drawer with focus-return + Escape + backdrop close,
`Ctrl/Cmd+K` palette, `safe-area-inset-bottom` — audited, already correct.
