# Final report — UI / Auth modernization

Date: 2026-11-12 · Scope: existing Morvariz repository · State: **uncommitted**

## A. Executive summary

The product now builds end-to-end and runs: the API compiles, boots and serves
auth, and the SPA restores a session across reloads and tabs. The Persian
corruption was fixed at its root (mojibake data, not fonts) and is now blocked by
an encoding gate. The landing was rebuilt around an editorial system instead of a
stack of SaaS cards, and the authentication screens stopped advertising policies
they do not enforce.

Three findings dominated the pass:

1. **The repository did not compile or start.** Five separate backend defects
   (three inverted pattern matches, one shadowed variable, one missing DI
   registration) meant `dotnet run` failed before serving a single request.
2. **Headings were silently capped** because element rules sat outside
   `@layer base`, so every `text-*` utility on a heading was ignored. That is why
   the landing read flat and "templated" regardless of the authored design.
3. **The API on port 5199 was a stale installed build.** The Vite proxy had been
   talking to `%LOCALAPPDATA%\Programs\DentalLabOS\app\DentalLab.Api.exe`, whose
   DLL predates the current tree, so newer routes (Control Tower) 404'd while the
   source contained them. The loader itself was also a bare top-of-page
   paragraph; it is now a deliberate boot/route surface (cube + label + rail).

## B. Role coverage (30 roles, executed in waves — not 30 parallel agents)

| # | Role | Status this pass |
| --- | --- | --- |
| 01 | Orchestrator | Done — waves, ordering, verification below |
| 02 | Product experience architect | Partial — hero/section narrative rewritten; full IA doc not produced |
| 03 | Existing UI audit | Done — bug register, component inventory while fixing |
| 04 | Baseline/browser inspection | Done — real browser session, DOM measurements, console audit |
| 05 | Design system architect | Done — tokens bridged, primitives added |
| 06 | Typography/content | Done — cascade bug, scale, copy fixes (UI hints) |
| 07 | Navigation/header | Done earlier in the tree — breadcrumb primitives, sticky header |
| 08 | Hero | Done — editorial split hero + cinematic intro |
| 09 | Product showcase | Existing (case preview) — not re-verified visually this pass |
| 10 | Holographic bento | Not executed — avoided adding another visual language |
| 11 | Workflow storytelling | Existing journey section retained, not rebuilt |
| 12 | 3D dental experience | Done — ink orbit + tooth stage, reduced-motion safe |
| 13 | Integration/ecosystem | Existing; no fake logos introduced |
| 14 | Conversion/CTA | Done — editorial CTA band with working routes |
| 15 | FAQ/education | Existing FAQ retained |
| 16 | Cinematic footer | Not rebuilt — existing footer kept |
| 17 | Auth UX/UI | Done — policy/lockout copy, field semantics, shells |
| 18 | Responsive | Partial — 320–1440 DOM checks; no 9-breakpoint screenshot matrix |
| 19 | i18n/RTL | Done — 4 locales, parity gate, RTL verified |
| 20 | Accessibility | Partial — semantics/ARIA audited while editing; no axe run |
| 21 | Motion/performance | Partial — animations are transform-only; no profiling trace |
| 22 | Auth integration | Done — refresh, persistence, cross-tab, error paths |
| 23 | Backend identity audit | Done — cookies, CSRF, enumeration, rate limits |
| 24 | Credential security | Audited — Identity hashing/lockout consulted; not modified |
| 25 | Email verification | Verified working end-to-end (dev inbox) |
| 26 | OAuth | Not executed — no provider configured; no fake buttons |
| 27 | Session/cookie/CSRF | Done — cookie contract verified; Web Locks added |
| 28 | Recovery/abuse | Audited — generic failures + rate limits verified |
| 29 | QA automation/security | Partial — build/typecheck/i18n/encoding + manual browser; E2E suite not run |
| 30 | Final integration/evidence | Done — this document + registers |

## C. Verified

| Item | Evidence |
| --- | --- |
| Persian renders correctly | 157,568 chars restored; browser screenshots; 0 mojibake markers |
| Encoding gate | `~3.4k text files valid UTF-8`, negative-tested |
| i18n parity | `4351 keys × 4 locales, 0 problems` |
| Typography scale | H1 70–82px, H2 44px (measured), instead of 29/23px |
| Landing | split hero, ink orbit, cube loader, CTA band, 4 languages, overflow 0 |
| Login copy | no password policy on sign-in, no static lockout line |
| Login flow | real credentials → workspace; wrong/unconfirmed paths return generic errors |
| Session reload | 9/9 full reloads across the main routes stayed in the workspace, 0 console errors, refresh 200 each |
| Session cross-tab | second tab restored into the workspace, 0 console errors |
| Loading screen | boot sheet full viewport, cube 48px, localized label, `role=status`/`aria-busy`; route fallback fills the content column; no flash on cached chunks |
| Control Tower | `/production-control/overview` 200 against the repository build; nine sections render, 0 console errors |
| Backend | `dotnet build` 0 errors; host listens on 5199; login/refresh 200 |
| Cookies | HttpOnly, SameSite=Strict, path-limited, Secure outside dev |
| Security headers | nosniff, referrer policy, frame options, permissions policy, no-store |

## D. Security findings

- **Fixed (client-side):** cross-tab refresh rotation race and per-tab session
  metadata that logged users out of new tabs; an anonymous permission request on
  every reload.
- **Verified, unchanged:** generic auth failure for unknown/locked/wrong
  credentials; ASP.NET Identity lockout consultation; antiforgery on
  cookie-authenticated mutations; refresh cookie confined to `/api/v1/auth`;
  auth rate-limiting policies active.
- **Not changed:** password hashing, token signing, claims, tenant isolation.
  No failing test justified touching them.

## E. Bug closure

20 defects are recorded in [BUG_REGISTER.md](./BUG_REGISTER.md) — 12 P0/P1 among
them. All are `VERIFIED` (fixed and re-checked in this tree). No test was deleted
or weakened.

## F. Build and test results

```
frontend: check:encoding → ~3.4k files OK
          check:i18n     → 4351 keys × 4 locales OK
          tsc --noEmit   → 0 errors
          vite build     → ✓ built (8.2s)
backend:  dotnet build   → Build succeeded, 0 errors
runtime:  login 200, refresh 200, workspace renders, reload clean
          9-route reload sweep → all H1s, 0 console errors
```

## G. Remaining blockers and gaps

1. **Automated E2E/axe/Lighthouse** — not run in this pass. The manual matrix is
   in `TEST_MATRIX.md`; the suites exist in the repo and should be wired into CI.
2. **OAuth providers** — no Google/Apple/Facebook configuration exists, so no
   social buttons are rendered. Wiring them needs real credentials and callback
   URLs; inventing a provider would violate the "no fake flow" rule.
3. **CSP/HSTS** — deliberately deferred (documented in
   `SecurityHeadersMiddleware.cs`): needs per-environment policy and HMR
   exceptions.
4. **Lockout thresholds** — the policy is enforced by Identity but the exact
   numbers are not documented next to the registration; add them so UI copy and
   support docs can reference real values.
5. **Visual regression** — 9 breakpoints and 200% zoom were spot-checked, not
   captured as a screenshot matrix.
6. **Landing sections below the fold** (showcase, tour, FAQ, footer) kept their
   previous structure; only the hero, problem list and CTA were rebuilt.
7. **Installed desktop app is stale.** `%LOCALAPPDATA%\Programs\DentalLabOS\app`
   still hosts the older API. Running `Start-DentalLab.ps1` while the repo API is
   on 5199 refuses to start (correctly); rebuilding/reinstalling that package is a
   separate release step. Dev must point 5199 at the repository build.

## H. Final status

**PARTIALLY_VERIFIED** — the three pillars moved (design, real auth behaviour,
engineering reliability) and everything claimed above was reproduced in this
tree, but the full 30-role acceptance list is not complete. The gaps in section G
are the honest remainder.

## I. How to re-verify

```powershell
# frontend
cd frontend
npm run verify
npm run build
npm run dev            # http://127.0.0.1:5173

# backend (separate terminal, repo root)
$env:ASPNETCORE_ENVIRONMENT = 'Development'
dotnet run --project src/DentalLab.Api --urls http://127.0.0.1:5199
```

Confirm the 5199 listener is the repository build, not
`%LOCALAPPDATA%\Programs\DentalLabOS\app\DentalLab.Api.exe` — the installed copy
is older and 404s newer routes. Restarting the API rotates data-protection keys,
so sign in once afterwards.

Then: sign in, reload each main route (session must survive), open a second tab
at the same org URL (must restore), and check the landing in `fa/en/ar/de`.
