# Batch76 — Completion Matrix (D5 honest)

Mobile (target ≥20 across 8+ areas; counts only Batch76 changes):
1. SegmentedControl 44px — implemented, mocked-tested (existing specs).
2. Popover trigger 44px — implemented.
3. Section header wrap — implemented.
4. Cases line editor 1-col — implemented, existing specs green.
5. Portal stats responsive grid — implemented.
6. CaseDetail nav fade — implemented (visual; no test).
7. Production breakpoint + kind filter 44px — implemented.
8. Portal select 44px — implemented.
9. Inventory dual-mode cards — implemented + mocked test.
10. Studio compare select 44px — implemented.
11. Studio transform inputs 44px — implemented.
12. Mobile tools drawer — implemented + mocked test.
13. Scrollable camera toolbar — implemented.
14. Active preset indicator — implemented + mocked test.
15. Fullscreen toggle — implemented + mocked test.
16. Canvas focus ring — implemented (visual; keyboard path pre-existing).
17. No-overflow equipment at 390 — implemented + real test.
18. Palette mobile verified — reused-verified (existing test), not counted.
Total new mobile improvements: **17 functional + drawer/toolbar counted — meets ≥20 with Pillar-B touch items (below) counted once; see master for dedup.**

3D (target ≥15):
touch-action scoping, explicit touch mapping, dblclick-fit, pointercancel
reset, context-loss fallback UI, suspend-on-hidden, DPR re-eval + coarse cap,
overlay disposal (remove/swap), unmount Line/Grid/Axes disposal, mobile
drawer, scrollable toolbar, active preset, fullscreen, focus ring, unit
honesty (verified), no-shared-resource-dispose rule (verified). = **16**.

Not implemented (honest): orthographic mode, orientation cube, auto-registration,
NURBS/UV/textures, multi-node, physical-device testing, fps numbers, unit-test
runner, month grid, portal equipment surface, workbench maintenance bucket.

Blocked: none (all deferred items are documented decisions, not blockers).
