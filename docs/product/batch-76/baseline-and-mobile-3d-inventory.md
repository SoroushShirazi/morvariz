# Batch76 — Baseline & Mobile/3D Inventory (Phase 0)

## Batch75 reconciliation
`docs/product/batch-75/` exists (15 files): equipment registry + command
center + queue + schedule + documents + reports + palette group, all verified
(503 backend, 37 mocked, 2 real-E2E). Preserved untouched; Batch76 touches
Equipment only for mobile layout (no domain/contract changes).

## Starting state
HEAD `bacb410` (detached); Batch74 absent (unchanged); `:5173` foreign
(PID 17168, untouched). No Batch76 code yet.

## Responsive posture (verified by audit, not assumed)
Shell: mobile topbar + icon bottom-nav + motion drawer; desktop sidebar.
Most lists already mobile cards + desktop tables (Members/Governance dual-mode
is exemplary). Dialogs already bottom-sheet on mobile. Palette works on mobile
(command-search mobile test exists). Playwright has mobile-390 project; shell/
landing/workspace specs assert 320–1280 no-overflow.

## Known mobile defects to fix (audited, file:line)
1. `ui.tsx:375` SegmentedControl options min-h-40 <44.
2. `ui.tsx:565` Popover trigger 40px <44.
3. Compact `!min-h-[36px]` overrides: TopBar search, Production kind filter,
   Portal select, Studio compare select + transform inputs (text-xs/py-1).
4. `ui.tsx:107` Section header no flex-wrap (action squeezes at 320–360).
5. `Cases.tsx:306` line editor 2-col at 390 (cramped selects).
6. `Portal.tsx:198` stats grid-cols-3 never stacks.
7. `CaseDetail.tsx:639` section nav always overflows, no affordance.
8. `Production.tsx:155/224` sm/md breakpoint mismatch (640–767 stacked all).
9. Inventory/Reports tables: forced scroll, no card fallback (assess per table).
10. Palette nested scrollers on short screens (assess; usable today).

## 3D posture (verified by audit, not assumed)
Studio is fully real: 5 formats, multi-model, measurements (server), angles/
pins (local-only, labeled), clipping (visual-only, labeled), compare,
undo (scoped, labeled), transform (visual-only, labeled), stats from mesh,
screenshot, deep links. No dead buttons. Gaps: no touch-action on canvas,
default OrbitControls touches, no suspend-on-hidden, DPR never updated,
Line/Grid/Axes disposal leaks on removal/unmount, no fullscreen, no dblclick
fit, no orientation-active indicator, zero unit tests (no runner in repo).
Formats honestly restricted; units already honest (`unitLabel`).
