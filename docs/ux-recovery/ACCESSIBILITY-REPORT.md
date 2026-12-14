# Accessibility report (WCAG 2.2 AA target)

## Verified in new surfaces

- Semantic landmarks: `Page` h1 + `Section` h2 hierarchy kept on all 7 pages.
- Keyboard: all actions are native buttons/inputs/selects; `Dialog` traps
  lightly (Escape + overlay close + focus entry/return); `SegmentedControl`
  tablist semantics where used.
- Labels: every input wrapped in `Field label`; reason dialog announces
  validation via `role="alert"`.
- Status: `Pill` dot + text (never color-alone); `Timeline` text meta.
- Motion: `motion` transitions gated behind `prefers-reduced-motion` via the
  shell's `reduceMotion` path; `Reveal`/`AnimatePresence` untouched.
- Touch: 44px minimums everywhere.

## Remaining / scheduled

- Full axe pass (`@axe-core/playwright` is in devDependencies) over the 7 new
  routes — scheduled with the screenshot matrix.
- `lighthouse` accessibility audit per representative route — scheduled.
- The child-unit `border-l` rail should become a logical-property border.
- Workflow Builder canvas keyboard story is limited (structural editor);
  a visual canvas must ship full keyboard parity when built.
