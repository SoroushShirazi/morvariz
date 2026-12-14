# Execution plan (as executed)

This is the plan that was actually followed in this working tree, written after
the fact so the ordering and the ownership decisions are reproducible. It is not
a speculative roadmap.

## Wave 0 — Baseline (before any edit)

- Protect Git: no reset/stash/clean/commit; dirty tree preserved.
- Start the existing app; capture what actually renders.
- Read the auth architecture before touching it (cookie contract, CSRF,
  Identity, error shapes).

## Wave 1 — Foundations (blocking everything else)

| Work | Owner role | Files |
| --- | --- | --- |
| Encoding repair + gate | 03 / 05 | `i18n/strings.ts`, `scripts/check-encoding.mjs`, `.editorconfig`, `.gitattributes` |
| Type scale + cascade fix | 05 / 06 | `src/index.css` (`@layer base`) |
| Route resilience | 07 / 21 | `App.tsx`, `RouteErrorBoundary`, `layout.tsx` |
| Shared primitives | 05 | `components/ui/*` |

## Wave 2 — Landing

| Work | Owner role | Files |
| --- | --- | --- |
| Cinematic intro | 08 | `landing/CinematicIntro.tsx` |
| Editorial split hero + ink orbit | 08 / 12 | `pages/Landing.tsx`, `landing/InkOrbit.tsx` |
| Calm problem list, motif removal | 06 | `pages/Landing.tsx` |
| CTA band | 14 | `pages/Landing.tsx` |
| Loader | 05 / 21 | `components/ui/cube-loader.tsx` |

## Wave 3 — Authentication

| Work | Owner role | Files |
| --- | --- | --- |
| Sign-in copy semantics | 17 | `pages/Login.tsx`, `pages/Password.tsx`, `pages/AcceptInvite.tsx` |
| Registration rule parity | 17 / 22 | `pages/Register.tsx`, `i18n/strings.ts` |
| Session restore + cross-tab refresh | 22 / 27 / 28 | `api/client.ts`, `auth/session.tsx`, `components/layout.tsx` |
| Security audit | 23 / 24 / 25 / 28 | read-only review of `AuthEndpoints`, `AuthCookies`, `AuthService` |

## Wave 4 — Backend must run

| Work | Owner role | Files |
| --- | --- | --- |
| Compile errors | 23 | `SaasBillingService.cs`, `SaasPlanChangeService.cs`, `SaasRevenueService.cs` |
| DI registration | 23 | `DependencyInjection.cs` |

## Wave 5 — Verification

- `npm run verify`, `npm run build`
- `dotnet build`, host boot, login/refresh with a cookie jar
- Real browser: 4 languages, reload ×3, second tab, route sweep
- Registers written: `BUG_REGISTER`, `TEST_MATRIX`, `AUTH_SECURITY_AUDIT`, this log

## Ownership rules used

- One owner per file at a time; shared files (`App.tsx`, `index.css`,
  `api/client.ts`, `i18n/*`) were edited only in dedicated steps, never
  concurrently.
- Any change that crossed a boundary (e.g. session storage) was verified in the
  browser before moving on.
