# Batch76 — Viewport & Screenshot Evidence (D2)

Viewport coverage: emulated 390×844 (new specs) + 1280×800 (full suites).
No physical device used (stated; emulation is not a device claim).

Screenshots (`docs/product/batch-76/evidence/`, synthetic data, 390px):
- `m-nav-drawer.png` — drawer open over equipment page.
- `m-cases.png` — case list cards.
- `m-equipment.png` — registry with filters.
- `m-studio-empty.png` — studio empty state, mobile layout.

Captured by `e2e-mock/screenshots76.spec.ts` (mocked API). They document
layout state at a point in time; functional proof is in the interaction specs
(N=15 table above), not in the pixels.
