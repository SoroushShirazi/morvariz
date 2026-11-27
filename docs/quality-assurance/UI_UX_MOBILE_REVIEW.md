# Mobile UX Review — 320 / 360 / 375 / 390 / 393 / 412 / 430 + tablet

## Method

Mobile assertions live inside the same specs (viewport set per test); shell,
login, cases, blueprint stepper verified at 390. Touch targets ≥44px, no
horizontal overflow, closable dialogs, thumb-reach primary actions.

## Verified 2026-11-15

- `/`, `/login`, `/welcome`, blueprint stepper at 390: no overflow, tappable
  controls, real headings (installed build + isolated stack).
- Mobile nav (drawer/bottom tab where applicable) exercised by navigated specs.

## Open (recorded, not assumed)

- Full route matrix at mobile widths: NOT_REVIEWED — queued per ROUTE_AND_SCREEN_MATRIX.
- Tablet breakpoints (768/1024): partially covered (scheduling spec uses 768);
  systematic sweep queued.
- Landscape + safe-area + keyboard-overlap behaviors: NOT_REVIEWED; PWA
  standalone spot-check queued.
