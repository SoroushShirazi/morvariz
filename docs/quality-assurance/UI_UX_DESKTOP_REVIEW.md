# Desktop UX Review — viewports 1280 / 1366 / 1440 / 1600 / 1920

## Method

Playwright desktop project (1280×800 baseline) asserts no-overflow + heading +
key interactions per spec; manual spot-checks cover wider viewports for layout
jumps, sidebar behavior, modal/drawer placement, table density, sticky headers.

## Verified 2026-11-15

- Entry/landing/auth/copilot/cases/blueprint at 1280: no overflow, real headings,
  working controls, 0 console errors (installed build + isolated stack).
- Sidebar/topbar/command palette: no regressions observed in covered flows.

## Open (recorded, not assumed)

- 1366/1440/1600/1920 systematic sweep: NOT_REVIEWED — queued; any layout jump,
  clipped table, or modal misplacement found there becomes a P2 with screenshot.
- Long-content + high-density tables at ≥1600: NOT_REVIEWED.
- 3D Studio workspace at wide viewports: prior 10/10 functional; visual-density
  pass pending.
