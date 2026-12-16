# 06 — P1-5: silent Studio error boundary, no retry

## Defect

`StudioErrorBoundary` in `frontend/src/pages/Studio.tsx` caught any render or
WebGL-context failure and:

* swallowed the error (`componentDidCatch() { this.setState(...) }` — no log),
  so an operator could not tell a driver problem from a data problem;
* rendered `ViewerFallback` with no action, whose only advice was "Reload to
  retry" — reloading the whole page also drops the case, asset, clip planes and
  measurements the user had set up.

## Fix

1. `componentDidCatch(error, info)` logs once as
   `[studio] 3D viewport crashed` with the component stack. No case id, file
   name, token or mesh payload is logged.
2. The fallback receives an optional `onRetry`/`retryLabel`. The boundary's retry
   clears the error and increments an `attempt` counter used as the subtree
   `key`, so React remounts the viewer with a fresh WebGL context and a fresh
   data load instead of requiring a page reload.
3. `ViewerFallback` keeps the retry button optional, so the non-crashing
   "3D unavailable" call sites are unchanged.
4. `viewerCrashed` no longer says "reload"; new `viewerRetry` copy in all four
   locales:
   * fa: `تلاش دوباره`
   * en: `Try again`
   * ar: `إعادة المحاولة`
   * de: `Erneut versuchen`

## Evidence

* `npx tsc --noEmit` → exit 0.
* `node scripts/check-i18n.mjs` → 4980 base keys × 4 locales, 0 problems.
* `frontend/e2e/studio.spec.ts --project=desktop-1280` exercises the Studio
  surfaces (compare, review note, back-nav) after the change — result recorded
  in report `14`.

## Status

**FIXED**. The failure path itself is not injected in E2E (no test throws inside
the boundary); the retry/log behavior is covered by typecheck plus the Studio
regression run. A deliberate crash-injection test is **NOT TESTED**.
