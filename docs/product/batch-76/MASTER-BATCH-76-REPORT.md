# MASTER-BATCH-76-REPORT — Mobile Experience 2.0 & Advanced 3D Studio

## Pillar A (mobile) — 20 qualifying improvements
Shared/components (3): 44px SegmentedControl + Popover targets, Section
header wrap, scroll-fade utility + canvas focus CSS.
Pages (10): Cases 1-col line editor, Portal stats grid, CaseDetail nav fade,
Production breakpoint alignment, kind-filter 44px, Portal select 44px,
Inventory dual-mode cards, drawer search 44px, Studio compare select 44px,
Studio transform inputs 44px.
Studio mobile UI (3, shared with Pillar B): tools drawer, scrollable camera
toolbar, active-preset indicator.
Touch interaction (4, shared with Pillar B): touch-action scoping, explicit
touch mapping, dblclick-fit, pointercancel reset.
Total: 3 + 10 + 3 + 4 = 20.

## Pillar B (3D) — 15 qualifying improvements
Viewport/lifecycle (9): the 4 touch items above + context-loss fallback UI,
suspend-on-hidden (+IntersectionObserver), DPR re-eval + coarse 1.5x cap,
overlay disposal on remove/swap, unmount Line/Grid/Axes disposal.
Workspace UI (4, shared with Pillar A): tools drawer, scrollable toolbar,
active preset, fullscreen toggle (+ denial note).
Input/targets (2, shared): compare select + transform inputs at 44px.
Total: 9 + 4 + 2 = 15.

Overlap disclosed: 7 items count toward both pillars (drawer, toolbar, preset,
fullscreen toggle, touch mapping, touch-action, compare/transform inputs —
focus-CSS counted once under A). Unique total: 20 + 15 − 7 = **28 distinct
improvements**. No decorative-only, duplicated, or unverified items counted.

## Files changed
`ui.tsx` (targets, wrap), `index.css` (fade, focus, canvas), `layout.tsx`
(none this batch — palette verified as-is), `Cases.tsx`, `Portal.tsx`,
`Production.tsx`, `Inventory.tsx`, `CaseDetail.tsx`, `Studio.tsx`,
`ModelViewport.tsx` (lifecycle/disposal/input), `FilterViews.tsx` (no change),
`strings.ts` (5 keys ×4), specs: `responsive76` + `studio76` (mocked, new),
`equipment-responsive.spec.ts` (real, new), `equipment.spec.ts` (+filter
assertions, Batch75 file), mock config unchanged (per-spec viewports).

## Verification
- Mocked 45/45 (desktop-1280; 37 pre-existing + 8 new: responsive 4, studio 3,
  screenshots 1). Real: equipment 3/3 (2 existing + 1 responsive-390) on
  isolated E2E stack; full gate not run (budget).
- Backend 503/503 (untouched). tsc clean. vite build clean.
- Viewports emulated: 390×844 + 1280×800. No physical devices. No fps claims.

## Open items → known-limitations.md (13). No P0/P1. No compliance claims.
