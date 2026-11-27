# Release verification — 2026-11-12

Single-branch consolidation: everything on `master`, no other branches, no remote.

## What was checked

| Gate | Command | Result |
| --- | --- | --- |
| Frontend encoding + i18n parity + types | `cd frontend && npm run verify` | PASS (3230 files valid UTF-8, 4351 keys × 4 locales, tsc clean) |
| Frontend production bundle | `cd frontend && npm run build` | PASS |
| Backend build | `dotnet build DentalLab.slnx` | PASS, 0 errors |
| Unit tests | `dotnet test` | 564 / 564 PASS |
| Architecture tests | `dotnet test` | 10 / 10 PASS |
| Integration tests (SQL Server, Test DB) | `dotnet test` | 804 / 804 PASS (after DATA-001 + SAAS-001) |
| Landing E2E (real API, real DB) | `npx playwright test e2e/landing.spec.ts` | 58 / 58 PASS (desktop 1280 + Pixel 7) |
| Sign-in E2E | `npx playwright test e2e/auth.spec.ts` | 7 / 7 PASS (register→confirm→login, logout revoke, deep link) |

Fixes from this pass are recorded in `docs/execution/ui-auth-modernization/BUG_REGISTER.md`
(INTRO-001, A11Y-001, DATA-001, CSS-003, ARCH-001, SAAS-001).

## Open defect found during the visual pass (not fixed yet)

The hero's 3D specimen (`frontend/src/landing/HeroTooth.tsx`) does not appear: the
dark stage beside the headline renders its rings, watermark and captions but no
tooth, in the dev server **and** in the production build (`vite preview`), with
reduced motion on and off. The canvas is present, full size, unobstructed, and
its WebGL context is alive; no console error, no fallback panel (so the component
believes it succeeded). The landing tests only assert that canvas-or-fallback is
visible, which a blank canvas satisfies, so they stayed green. Root cause not yet
isolated; this is the first thing to fix before release.

## Known gap (not hidden)

The post-modernization **application** E2E specs were not re-baselined in this pass.
A core app sweep (shell, onboarding, dashboard, cases, queue, production, desk,
finance, inventory, workspace, ops, portal, saas, billing, crm, search) ran
78 green / 47 red / 1 skipped (21.6 min). The failures are dominated by the copy
and markup humanization pass that shipped without its spec update:

- localized copy changed (`"Zugangsdaten prüfen"` → `"Prüfe deine Zugangsdaten"`, and
  the same in fa/ar);
- page-header / list markup changed (`div.sticky.top-0 p`, operation labels);
- a list search input now has a sibling submit button with `aria-label="Search"`, so
  `getByLabel(/Search/)` matched two nodes (fixed in `cases.spec.ts` by targeting
  `getByRole('searchbox')`);
- numeric layout assertions (e.g. a 53px sidebar row vs the recorded 49px).

No product defect has been confirmed in those failures so far; each needs a
case-by-case re-baseline (assert the current, verified behaviour) or a product fix
where the new behaviour is wrong. That work is deliberately left as a separate,
explicitly scoped pass rather than silently weakening assertions.
