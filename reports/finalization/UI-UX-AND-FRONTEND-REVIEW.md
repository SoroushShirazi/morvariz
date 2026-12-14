# UI/UX + Frontend Review

## Architecture (healthy core, known debt)
Router (`App.tsx`: `page()` lazy, KeyedBoundary+Suspense, RequireSession, studio-home/tooth-map wired) — fix: `BrowserRouter`
import source, `studio-home/tooth-map` nav absence (`routeKeyOf` default → active lost, title fallback), title collisions
(overview×2, studio×2), chunk sharing (Cases 3 routes), double-keyed boundary (query-only remount). Shell (`layout.tsx`):
single NAV_GROUPS registry (good) but ~1000-line coupling; `AnimatePresence mode=wait` remounts each nav (150ms + state loss);
a11y strong (skip link, focus return, inert, trap, Escape, aria-current). `ui.tsx` mixes primitives+state (1300+ lines;
motion vs plain button inconsistency). ViewerChrome presentation-only, correct. Forms 44px + inline validation + combobox
a11y; tables `table-scroll` + Pager (size-in-URL + end-of-list gate); filters URL-persisted + saved views.
State: `useApi` GET+refresh, NO abort (wasteful, fix), no dedupe/cache; contexts memoed; storage sprawl (`dl.*` 20+ keys,
scoped-wins subtle, `readLang` bypass). API client: memory-only bearer, HttpOnly refresh, single-flight + Web Locks,
CSRF re-mint, 30s/120s timeouts, safe problem mapping — gaps: bearer always attached on upload/download (no isAuth guard),
logout offline semantics, silent 403 refresh. Authz gating correct (session/gate/safeNext/portal-scope). Errors: single
localized message + correlationId + tech-disclosure; RouteErrorBoundary ok; `StudioErrorBoundary` swallows stack (fix to
log+retry). Loading: Skeleton/Loading/CubeLoader/LoadingScreen correctly separated (newcomer confusion risk).

## Design system (strong, follow it)
Tokens (`index.css` light/navy-dark/sepia/accent/density/type) + `DESIGN.md`/`SITE.md` rules: porcelain/navy/blue-action/
clinical-teal; no AI gradients/badge soup; status color+weight; 4–6/10 density; 44px; focus-visible; logical props; zero
tracking fa/ar; tnum LTR islands; motion transform/opacity + reduced-motion kill; five states everywhere. Violations found:
none in new modules (verified); minor: ViewerToolbar `backdrop-blur-md` on small pill (acceptable, noted).

## Navigation/IA (good, 2 orphans)
8 groups/~50 dests + pins/recents/favorites/palette/commands — powerful, heavy for new users. Bottom nav polymorphic slot
confusing. `studio-home` + `tooth-map` reachable only by URL (no nav/meta, no cross-links from Studio/Queue/CaseDetail).

## Responsive/i18n/a11y (strong with gaps)
Page max-w + `xl:2col→stack`, drawer/bottom-nav/mobile rail, safe-area; 320px marketing tightened; app grids fit 320 but
9-card strips scroll long — verify 390/768/1024/1440 manually (no matrix run). i18n: dict-typed 4 locales (missing = compile
error), `tx()` interpolation, pinned fa-IR Persian calendar (business rule), format helpers + tnum islands; risk: STATUS_KEYS
manual sync with backend enums. A11y: 44px everywhere, roles/live regions, dialogs, canvas tabindex + keyboard measure,
roving tabindex tooth map; gaps: Popover no focus-move, hover-probe mouse-only, ticket-stub motion density, reduced-motion
covered globally.

## New surfaces (01/02)
CommandCenter: aggregates existing GETs, no second renderer, reversible deep-links, per-panel five states, numbers link to
filtered queues; issues: 9-request fan-out, shared title, orphan nav, smoke-only spec. ToothSelection: FDI-52 catalog,
explicit dentition, single store, 2D↔panel sync, model-only 3D rule, keyboard-first, LTR islands; issues: host page only,
no write-back, orphan nav. Both: zero dictionary edits (reuse) — semantic fit unreviewed; dedicated keys reported.

## Visual defects (from audits, not re-shot here)
Title collisions; orphan active states; OverviewCards single-error collapse; `useApi` loading-null; silent 403 refresh;
silent Studio boundary; AnimatePresence nav cost; tracker/duplicate URL parsing; un-awaited clipboard; nested-lazy waterfall.

## Strengths / weaknesses / improvements
Strengths: token system, five-state discipline, 44px/a11y/RTL maturity, honest empty/error/permission states, no fake data
in new modules, smoke specs green. Weaknesses: nav orphans, title collisions, fan-outs, abort-less fetching, shell complexity,
 персistent debt list above. Improvements (P1): nav/meta + unique titles + cross-links; shared PermissionState; staggered
skeletons; `useApi` abort; boundary log+retry; `readLang` via prefs; E2E extended (empty/error/permission/deep-link/viewports/RTL).
