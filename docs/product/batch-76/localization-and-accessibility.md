# Batch76 — Localization & Accessibility

## New strings (FA/EN/AR/DE, type-enforced, tsc clean)
`fullscreen`, `exitFullscreen`, `toolsPanel`, `hideTools`, `showTools`.
RTL verified by existing mechanisms (drawer direction, `end-*` popover,
`scroll-fade-x` uses logical `inline-end`, `dir="ltr"` on ISO week ranges and
dates/numbers). No English-only controls added.

## Accessibility
- Touch targets ≥44px for all new/changed controls (SegmentedControl,
  Popover, Portal filter, transform/compare inputs, Studio buttons).
- Studio canvas: visible focus ring + existing `tabindex` + keyboard
  raycast path + localized viewport label (pre-existing `viewportLabel`).
- Active preset exposed via `aria-pressed` + dot (not color alone);
  pills retain text labels; validation errors remain text (not color-only).
- Dialogs: bottom-sheet on mobile, focus management unchanged; tools toggle
  has `aria-expanded` + `aria-controls`.
- `prefers-reduced-motion` honored (render-on-demand preserved; RAF gating
  added alongside, animation unchanged).
