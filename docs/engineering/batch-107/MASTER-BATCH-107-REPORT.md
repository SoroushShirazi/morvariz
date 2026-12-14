# MASTER BATCH-107 REPORT — Adaptive Navigation & Premium Responsive UX

## Repository
- Start HEAD: `bacb410` (detached), dirty by design (445 entries) — end HEAD identical, no commits, no destructive ops. All pre-existing changes preserved.
- Actual active work: ~6h across sessions (audit → registry → sidebar/drawer rewrite → i18n/prefs → tests → tablet rework → evidence → docs).
- Foreign process `:5173` (PID 17168, calm-wolf) untouched; Test stack verified by PID ownership (`:5199` PID 15792 API, `:5190` PID 20552 WEB).

## Routes / IA
- 39 routes inspected; 8 groups; 39 nav entries (each dest exactly once). Permission filtering unchanged (server authoritative; `hasPerm` + owner bypass intact).
- Found & fixed: `subscription` reachable in API but orphaned from nav → placed in Commercial & finance (39/39 reachable).

## Components
- Changed: `layout.tsx` (NAV_GROUPS registry, SidebarBody rewrite, drawer re-dock to inline-start, tablet hamburger + `lg:hidden` drawer, focus-restore to opener, user-collapsed 272px / rail 76px, `canExpand` tablet gating), `strings.ts` (15 nav keys × 4 locales), `prefs.ts` (`navCollapsed`/`navPins` bases), `app-shell.spec.ts` (39-pin, scroll-aware hover gate), `assets`/`batch85` mocked specs (`main` scoping).
- Reused: Icon set, ShellControls, TopBar, palette, prefs store, theme tokens. No new deps; no backend changes.

## Behavior
- Desktop: sidebar left (EN) / right (FA); collapse persists per account; groups expand/collapse with active auto-reopen; active = fill + bold + `aria-current` + inline-start rail.
- Mobile: bottom nav (Home · dynamic · Studio · More) + full drawer from inline-start edge both dirs; scroll lock; focus restore.
- Tablet: forced rail + hamburger topbar + drawer (new; previously no tablet drawer path existed).
- Search: module-scoped, group context, empty state, Escape restore; global Ctrl+K untouched.

## Tests (commands run in `frontend/`, Test stack `:5199/:5190`)
- `npx tsc --noEmit` clean; `npm run build` green (3.17s).
- Mocked full suite: **102/102** (`batch107.spec.ts` 4/4 new).
- Real: app-shell + nav-scope + command-search **18 passed / 8 skipped** (skips pre-existing viewport gates); real `batch106.spec.ts` **2/2**.
- Browser viewports: 1440×900, 834×1112, 390×844; EN + FA.

## Screenshots (14, `docs/engineering/batch-107/evidence/`)
desktop EN/FA expanded, collapsed, Studio-active, EN search; mobile EN/FA home + drawer + EN drawer-search; tablet EN rail + FA drawer.

## Console errors / failures / blockers
- No console pageerrors in green specs. Pre-existing stale pins adjusted with documented rationale (24→39; hover scroll artifact; substring collisions from new pin buttons). No unrelated failures; no blocked items.

## Remaining (see remaining-navigation-issues.md)
Search arrow-key roving; device-local pins; no recents; native rail tooltips; `overview` EN label; drawer x-slide under reduced-motion; bottom-nav fallback slot. All minor, none acceptance-blocking.

Acceptance checklist (§26): 21/21 met — sidebar L/R correct, drawer direction correct, expanded/collapsed work, dedicated mobile model, intentional tablet, categorized menu, all permitted routes reachable, single registry, permission filtering intact, active state clear, both searches work, profile works, keyboard works, RTL/LTR typography correct, visibly more premium, no fake links, dashboard failures don't break nav, real screenshots, product behavior intact (gates above).
