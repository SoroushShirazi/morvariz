# Batch76 — Responsive & 3D Test Results

## Mocked browser (`playwright.mock.config.ts`, desktop-1280) — 45/45
- 37 pre-existing (incl. Batch72/73 suites).
- `responsive76.spec.ts` (4 new, mobile-viewport via file-level `test.use`):
  drawer open/close + Escape + bottom nav; palette Ctrl+K + equipment group +
  Escape; inventory cards (table hidden); equipment filters + no-overflow.
- `studio76.spec.ts` (3 new): tools drawer show/hide; touch-action none +
  tabindex + active-preset; 20k-tri synthetic STL parses with stats
  (PERF76: 0.95 MiB, 1.13s wall to first stats paint — feasibility log only).
- `screenshots76.spec.ts` (1 new): 4 evidence PNGs into
  `docs/product/batch-76/evidence/`.
- Fixes during verification (all test-side): suite needed running Test API
  (rebooted, Development); `Load sample` ambiguous (scoped to empty-state);
  table `toHaveCount(0)` → `toBeHidden` (hidden DOM still counts); phone-only
  tests scoped via file-level viewport after the mobile project broke
  pre-existing desktop-only specs (project reverted — documented decision).

## Real browser — equipment 3/3 on isolated E2E stack
`equipment.spec.ts` (2, incl. Batch75 link test + new filter assertions) +
`equipment-responsive.spec.ts` (390px: no overflow, key controls +
queue/schedule visible, zero pageerrors).

## Backend / build
`dotnet test`: 77 + 8 + 418 = **503/503** (no backend changes).
`tsc --noEmit` clean. `vite build` success (pre-existing chunk warning only).

## Not run / not claimed
Full 47-spec gate, mobile-390 project (reverted), physical devices, fps or
memory measurements, WebGL context-loss fault injection, multi-instance.
