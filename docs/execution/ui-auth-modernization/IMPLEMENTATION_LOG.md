# Implementation log

Chronological record of the modernization work in this working tree. Every entry
was applied to the existing project (no rewrite, no second app) and left
uncommitted, as required.

## Phase 0 — Repository protection

- Recorded the dirty working tree and left it untouched: no `reset`, `clean`,
  `stash`, `checkout`, commit or push.
- Confirmed the app runs on `127.0.0.1:5173` (Vite, strict port) and the API on
  `127.0.0.1:5199`.

## Phase 1 — Persian was corrupted (root cause, not cosmetics)

- Found `frontend/src/i18n/strings.ts` saved as UTF-8 bytes decoded as
  Windows-1252. Restored 157,568 Persian characters with
  `scripts/fix-mojibake.mjs` (cp1252 reverse map, refuses unsafe writes).
- Fixed the other half of "the Persian font looks broken": bold 600/700 now come
  from the real bold face (`font-weight: 600 700`), `font-synthesis: none`,
  script-aware type scale for `fa`/`ar`.

## Phase 2 — Encoding and typography can no longer silently break

- `scripts/check-encoding.mjs` + `npm run check:encoding`: valid UTF-8, no BOM in
  `frontend/`, no cp1252 mojibake, and every dictionary must still contain its
  Persian script (a file can be "valid UTF-8" and still be destroyed).
- `.editorconfig`, `.gitattributes`, `docs/project/encoding-policy.md`.
- Found and fixed the real typography bug: unlayered `h1/h2` rules beat every
  Tailwind size utility, capping all headings at 23–29px. Moved to `@layer base`.

## Phase 3 — Design system and shared primitives

- Added `@/*` alias, `lib/utils.ts`, shadcn-style `ui/button`, `ui/breadcrumb`,
  Jalali-aware `ui/calendar` + `calendar-range-select`, `infinite-slider`,
  `inversion-circle-scroll-animation`, `cube-loader`.
- Mapped shadcn tokens onto the existing app tokens so new components match the
  product instead of introducing a second theme.
- Replaced the generic spinner with a CSS 3D `CubeLoader` everywhere `Loading`
  is used (route chunks, studio stages, inline busy rows).

## Phase 4 — Routing resilience

- `App.tsx`: every page is a `lazy()` chunk (66 eager imports removed). A page
  failing to compile can no longer blank the entire app.
- `RouteErrorBoundary` + a Suspense boundary inside the shell so navigation keeps
  the sidebar/topbar instead of flashing a full-window spinner.

## Phase 5 — Landing

- Cinematic intro (brand lockup, ink/light stage, letterbox, auto-dismiss + skip,
  session-once, no render under reduced motion).
- Editorial split hero: paper sheet + full-bleed 3D stage, 82px headline,
  hairline divider, mono meta row; removed the chips, dashed guides, step rail
  and duplicate marquee that made the first screen noisy.
- `InkOrbit` atmosphere around the tooth (two blurred ink plumes, three tilted
  rings, orbit particles) — CSS only, reduced-motion safe.
- Calm editorial problem list instead of the 3D stacking deck; removed decorative
  section motifs; converted the closing CTA into a full-bleed ink band.
- Section H2s raised to 44px after the cascade fix.

## Phase 6 — Authentication UX

- Sign-in no longer prints the password policy; `PasswordField` takes an opt-in
  `hint` and only register/invite/reset pass it.
- Removed the static "account will be locked" copy. The API returns one generic
  authentication failure for unknown user / wrong password / locked account, and
  the UI now matches that anti-enumeration contract instead of contradicting it.
- Registration username rule now mirrors ASP.NET Identity exactly, with an inline
  hint in four languages.
- Auth shells (login panel, recovery, invite) keep the split editorial layout,
  four languages, RTL, and real API error surfaces.

## Phase 7 — Session behaviour (found while testing the real app)

- Cross-tab refresh race: two tabs booting together presented the same rotating
  refresh token; the loser received 401 and signed out. Serialized the rotation
  with the Web Locks API (`dl.auth.refresh`).
- New tab looked signed-out because session metadata lived in `sessionStorage`
  (per tab) while the credential lives in the shared HttpOnly cookie. Metadata
  (membership/org ids, names, roles — never tokens) moved to `localStorage`;
  logout clears both stores.
- AppShell fired the permissions read before the silent refresh resolved, adding
  an anonymous 401 to every reload. Gated on a real access token.

## Phase 8 — Backend must boot

The repository could not compile or start. Fixed, in order:

1. `SaasBillingService` — `if (!Find(..) is { } plan)` → `is not { } plan`.
2. `SaasPlanChangeService` — same inverted pattern.
3. `SaasPlanChangeService` — missing `using ...Identity.Ports` for `IUnitOfWork`.
4. `SaasRevenueService` — local `payments` shadowed the injected store.
5. `DependencyInjection` — `SaasPlatformAccess` (and its options) were never
   registered, so the host failed DI validation on startup.

After these, `dotnet build` reports 0 errors and the host listens on 5199.

## Phase 9 — Loading state (reported as "loading kharabe")

The boot/restore state was a bare `<p>Loading…</p>` pinned to the top of the
document: no cube, no centring, no indication that a session was being restored.
Route chunks had the same text through the inline `Loading` helper.

- New `components/ui/loading-screen.tsx` with two scopes: `boot` (full viewport,
  used by the auth gate while the HttpOnly refresh cookie is exchanged) and
  `route` (fills the content column; sidebar/topbar remain mounted).
- The stack is the existing 6-face CAD cube, the localized label and a 1px
  indeterminate rail; no fake percentage. It is a labelled `role="status"` and
  `aria-busy`, and the geometry is decorative.
- The stack fades in after 140 ms of CSS delay, so a fast chunk swap never
  flashes a loader. `prefers-reduced-motion` freezes the cube and the rail.
- `App.tsx` Suspense, `auth/gate.tsx` boot state and the shell's route Suspense
  all use the new component. The inline `Loading` stays for Studio/viewer rows,
  where a 60vh block would break the layout.
- Verified in the browser: boot sheet 320×886 at 320px, cube 48px, label
  "در حال بارگذاری…", inside `<main aria-busy=true>`; reloads on nine routes
  (`/queue`, `/desk`, `/production`, `/control-tower`, `/forecasting`, `/studio`,
  `/assets`, `/reports`, `/finance`) all cleared the loader and rendered their
  H1 with 0 console errors and 0 horizontal overflow.

## Phase 10 — The API on 5199 was a stale installed build

`Control Tower` requested
`GET /api/v1/orgs/<org>/production-control/overview` and the API answered
`404 endpoint not found`, while the route exists in
`ProductionControlEndpoints.cs` and is mapped in `Program.cs`.

The process listening on 5199 was not the repository build: it was
`%LOCALAPPDATA%\Programs\DentalLabOS\app\DentalLab.Api.exe`, launched by
`Start-DentalLab.ps1` and older than the current tree (its DLL predates the
endpoint). The Vite proxy had therefore been talking to a stale backend for
every page.

Fix (environment, not source): stop that process, `dotnet build` the repository,
and start `src/DentalLab.Api/bin/Debug/net10.0/DentalLab.Api.exe` with
`ASPNETCORE_ENVIRONMENT=Development` on 5199. Control Tower then rendered its
nine sections with 0 console errors. Restarting the API also rotates the
data-protection keys, so the browser must sign in once afterwards.
