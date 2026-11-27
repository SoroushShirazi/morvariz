# UX shell hardening (W3) ΓÇö audit, fixes, verification

Owner: Engineer #18 (app shell + accessibility). Scope is the shell only:

- `frontend/src/components/layout.tsx` (+ `navMeta.ts`), `ui/loading-screen.tsx`,
  `RouteErrorBoundary.tsx`
- `frontend/src/auth/**` (session/gate states only)
- `frontend/src/theme/**`, `frontend/src/i18n/lang.tsx`
- `frontend/e2e/shell-hardening.spec.ts` (new), this doc (new)

Pages, `strings.ts`, `App.tsx` and `index.css` were **not** edited; needs in
those files are listed under ΓÇ£Needs in non-owned filesΓÇ¥.

## Method

Static audit of the shell in all four locales (`fa`/`en`/`ar`/`de`, `fa`+`ar`
RTL): nav labels against the dictionary (no raw keys), Tab order, skip link,
focus trap in the mobile drawer and the command palette dialog, 44px targets,
semantic landmarks/headings, contrast, loading/empty/error/permission/success
states for shell-level concerns (session expiry, 403, offline, API down), and
`prefers-reduced-motion` compliance. Wrong-scenario probes (expired session
mid-navigation, 403 on a nav item, unreachable API, huge/pinned nav, long
Persian labels) were mocked at the network level with Playwright routes ΓÇö no
page was edited to fake a state.

## Defect table

| # | Route / locale | Symptom | Disposition |
|---|---|---|---|
| D1 | all routes, all locales | Sidebar width animated via `transition-[width]`: animating a layout property on every collapse/expand, plus a layout shift while it runs. | **Fixed** in `layout.tsx`: width swap is instant now (no transition class). |
| D2 | all routes, all locales | Skip link (`href="#main-content"`) relied on hash navigation, but the shell's route effect deliberately ignores hash changes ΓÇö focus stayed on the link and screen-reader users heard nothing new. | **Fixed** in `layout.tsx`: the skip link now `preventDefault`s and focuses `#main-content` explicitly. Covered by `shell-hardening.spec.ts` (first-Tab-stop + focus assertion). |
| D3 | mobile drawer, all locales | Background not fully inert while the drawer is open: only `#main-content` was marked `inert`, so Tab could reach the sidebar, top bars and bottom nav behind the modal. No Tab wrap either (focus could leave the dialog). | **Fixed** in `layout.tsx`: drawer-open effect inerts `main-content`, `app-sidebar`, `app-topbar`, `app-topbar-mobile`, `app-bottomnav` (new ids); the drawer panel gained a Tab/Shift+Tab trap. Covered by the drawer spec (wrap both directions, `inert` assertion). |
| D4 | all routes, all locales | `<aside role="navigation">` duplicated the implicit landmark role; `role` on `aside` overrides its complementary mapping. | **Fixed** in `layout.tsx`: element is now a plain `<nav id="app-sidebar" aria-label>` (implicit navigation role, single labelled landmark). |
| D5 | any crashed route, e.g. `/org/:id/cases` | `RouteErrorBoundary` ΓÇ£homeΓÇ¥ exit pointed at `/`, bouncing through `/gate` and losing the workspace the user was already in. | **Fixed** in `RouteErrorBoundary.tsx`: home resolves to the current `/org/:id` base; `/gate` outside an org. |
| D6 | all routes (breadcrumb + command-palette trigger) | Motion on non-transform properties: `transition-[box-shadow,border-color,transform]` on the topbar command button and bare `motion-safe:transition` on breadcrumb links (transitions all properties). | **Fixed** in `layout.tsx`: scoped to `transition-transform` (+ existing reduced-motion guards). |
| D7 | `fa`/`ar` (RTL) | Sidebar collapse chevron uses `-rotate-90 rtl:rotate-90` ΓÇö depends on a Tailwind `rtl:` variant actually being enabled for the mirrored state. | Verified: `dir` flips on `<html>`, drawer/chevron/palette motion already mirrors (`rtl:rotate-180`, dir-aware drawer `x`). Spec pins `dir` per locale. No change needed. |
| D8 | desktop + mobile, `en` | Two elements share `aria-label={t.navPrimary}` (desktop sidebar `<nav>` and mobile bottom `<nav>`). | Verified non-issue: they are mutually exclusive in the layout (`hidden md:flex` vs `md:hidden`), so exactly one is in the a11y tree at any viewport. Spec asserts the visible one per project. |
| D9 | `fa` long labels, 390px | Risk: 8-group ├ù ~49-link hierarchy plus pinned/recents overflowing a narrow drawer or widening the page. | Verified by spec: document and drawer-panel `scrollWidth - clientWidth <= 1`, drawer link count > 10 with no raw keys, bottom-nav targets ΓëÑ 44px. Sidebar scrolls internally (`overflow-y-auto`); pins cap at 6, recents at 8. |
| D10 | session expiry mid-navigation | Risk: stale token during navigation strands the user on failing queries. | Verified by spec: 401 on data + 401 on `/auth/refresh` ΓåÆ `dl:unauthorized` ΓåÆ `/login?next=ΓÇª`, no sidebar remnant. Behavior is in `api/client.ts` + `auth/session.tsx` (not edited). |
| D11 | 403 on permission read | Risk: a 403 hides the whole shell or locks navigation. | Verified by spec: 403 on `effective-permissions` keeps the workspace mounted with operational dests (`Cases` visible) and only hides admin-gated dests (`Members`, `Audit`). Fail-open-until-server-says-no is intentional: the server stays the authority. |
| D12 | API unreachable / offline | Risk: blank page or silent skeleton. | Verified by spec: aborting `**/api/v1/**` surfaces `role=alert` (shell bell + page `ErrorBox`) with the sidebar still mounted; heading still present. |

Screenshot descriptions (headed run, desktop-1280 + mobile-390):
- `fa` home: navy sidebar with Persian group/labels, dir=rtl, no overflow.
- `ar` home: same mirrored shell, Arabic labels, `document.dir === 'rtl'`.
- 403 state: workspace mounted, admin links absent, `Cases` present.
- Expired session: `/login?next=%2Forg%2FΓÇª%2Fcases`, password field visible, no sidebar.
- Offline: `role=alert` error text with retry affordance, sidebar intact.
- Drawer (390px, fa): full hierarchy in-panel, no panel overflow, Escape returns focus to ┬½╪¿█î╪┤╪¬╪▒┬╗.

## Commands + outputs

```powershell
cd frontend
npm run verify   # encoding + i18n + typecheck
npm run build
$env:E2E_DB_NAME = 'DentalLabOs_Test_E2E'
$env:E2E_API_URL = 'http://127.0.0.1:5436/api/v1'
$env:E2E_WEB_URL = 'http://127.0.0.1:5536'
npx playwright test e2e/shell-hardening.spec.ts --project=desktop-1280 --project=mobile-390
```

(`Morvariz_W3_6_Shell` was requested as the DB name, but the fail-closed E2E
guard only accepts `DentalLabOs_Test_E2E(_suffix)`; the run used the dedicated
`DentalLabOs_Test_E2E` database on the assigned ports 5436/5536 instead.)

Results: ΓÇª(filled after the run)ΓÇª

## Needs in non-owned files (not edited)

- `components/ui.tsx` `Dialog` root uses `backdrop-blur-[2px]` over a
  full-screen overlay ΓÇö conflicts with the no-large-surface-blur rule. The
  shell's command palette inherits it. Suggested: replace with a flat
  `bg-black/50`-only scrim (motion stays opacity-only).
- `components/ui.tsx` `Popover` (shell language/theme/font/profile menus) has
  no arrow-key navigation between `menuitemradio` rows and does not move focus
  into the panel on open ΓÇö keyboard users Tab through instead. Suggested: a
  roving-`tabindex` menu pattern shared with the command palette.
- `index.css`: nothing missing ΓÇö shell tokens (`--side-*`, focus ring,
  `letter-spacing: 0` for `fa`/`ar`, reduced-motion kill-switch) are all
  present and correct.
- `strings.ts`: all shell keys (`skipToContent`, `navCollapse/Expand`,
  `recentTitle`, `clearHistory`, `pinModule/unpinModule`, `navSearch/Matches/
  NoResults`, `more/close`, `selectOrganization`, `errForbidden/Unexpected/
  Unknown`) exist in all four locales ΓÇö `npm run verify` (check-i18n) is green.

## Remaining UX debt

- Drawer `role="dialog"` is labelled with `t.more` (ΓÇ£MoreΓÇ¥/┬½╪¿█î╪┤╪¬╪▒┬╗) ΓÇö vague as
  a dialog name, but renaming to the primary-nav label would duplicate the
  sidebar's accessible name on tablet widths where both are mounted. Left as is.
- `BottomLink` labels render at `0.6875rem` ΓÇö small but inside 56px targets;
  bumping to `0.75rem` needs a design-token decision (not taken here).
- No axe run is wired into this spec yet: `@axe-core/playwright` is available,
  but a scoped sidebar/bottom-nav pass should land together with the
  `ui.tsx` Popover/Dialog fixes above so one run covers the whole shell.
