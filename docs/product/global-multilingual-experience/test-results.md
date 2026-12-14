# Test Results (MP06)

`frontend/` workdir; isolated Test stack (`:5199/:5190`) for browser tests.
- `npm run check:i18n` — **2372 keys ×4, 0 problems** (parity/empty/placeholder).
- `npx tsc --noEmit` — clean.
- `npx vitest run src/i18n/locale.test.ts` — **10/10** (registry, dir, calendars, Jalali/Gregorian output, invalid passthrough, grouping, tx, tmLabel + fallback).
- Real `e2e/locale.spec.ts` — **12/12** (landing+login fa/en/ar/de RTL/LTR, no raw-key leak, de→ar switch + reload persistence).
- Mocked full suite — **119 passed** (includes mp02–mp05).
- Real `academy+dashboard+command-search+app-shell+nav-scope+locale` — **56 passed / 8 pre-existing skips** (includes 1 spec fix for the localized nav label — improvement, not regression).
- Backend suites not run (shared-DB risk; zero backend changes).
