# Bug register

Severity: **P0** blocks the product, **P1** breaks a core flow, **P2** visible
defect with a workaround, **P3** polish. Every P0/P1 row was reproduced before
the fix and re-checked after it.

| ID | Location | Sev | Root cause | Fix | Status |
| --- | --- | --- | --- | --- | --- |
| ENC-001 | `frontend/src/i18n/strings.ts` | P0 | File saved as UTF-8 bytes decoded as Windows-1252; every Persian string was Latin-1 garbage. TypeScript/Vite/i18n parity all stayed green. | Reverse cp1252 round-trip (`scripts/fix-mojibake.mjs`), 157,568 chars restored; UTF-8 gate added to `npm run build`. | VERIFIED |
| ENC-002 | repo-wide | P0 | No guard against re-saving a file in another encoding. | `.editorconfig` charset, `.gitattributes`, `scripts/check-encoding.mjs` (valid UTF-8, no BOM in frontend, no mojibake, dictionaries must still contain Persian). Negative-tested with a cp1252 byte and a mojibake string. | VERIFIED |
| TYPO-001 | `frontend/src/index.css` | P1 | `h1/h2` rules were **unlayered**, so they beat every Tailwind `text-*` utility. Every heading was capped at 23–29px regardless of the authored size. | Moved element defaults into `@layer base`. Hero H1 now 70–82px, section H2 44px, as authored. | VERIFIED |
| TYPO-002 | `Landing.tsx`, `AuthFrame.tsx` | P2 | `text-[clamp(...)]` produced no utility at all, so those headings silently fell back to the element default. | Replaced with explicit responsive sizes (`2.9rem → 3.9rem → 4.5rem`). | VERIFIED |
| CSS-001 | hero copy | P2 | `--m-ink-2` was referenced but never defined → invalid colour → sub-copy inherited near-black on paper. | Switched to the existing `--m-body` token; hierarchy restored. | VERIFIED |
| CSS-002 | hero CTA pair | P1 | `.m-btn` is unlayered and sets `display:inline-flex`, so `lg:hidden` lost the cascade; **two primary buttons** rendered on desktop. | `lg:hidden!` / `hidden! lg:inline-flex!` on the two skins. Verified computed `display` in a 1440px viewport. | VERIFIED |
| AUTH-001 | `Register.tsx` | P1 | Client username rule accepted spaces; ASP.NET Identity rejected them → server 422 with a generic message. | Rule mirrors Identity (`^[A-Za-z0-9._@+-]{3,100}$`), inline hint added in all 4 locales (`userNameHint`). | VERIFIED |
| AUTH-002 | `Login.tsx` | P2 | Password policy ("10+ chars, digit, lower, upper") was printed under the **sign-in** password field. | `PasswordField` now takes an opt-in `hint`; only Register/AcceptInvite/Reset pass it. | VERIFIED |
| AUTH-003 | `Login.tsx` | P2 | "After several failed attempts, sign-in is locked for 10 minutes" was a **static** line, shown even in idle state. | Removed. The API returns a single generic authentication failure for unknown user / wrong password / locked account (anti-enumeration); no client copy now contradicts that. | VERIFIED |
| BOOT-001 | `frontend/src/App.tsx` | P0 | All pages were eager imports; one dev-time 500 for any page module blanked the entire app with no error. | Every page is a `lazy()` chunk; `RouteErrorBoundary` + Suspense (shell keeps its chrome). | VERIFIED |
| BOOT-002 | `auth/gate.tsx`, `App.tsx`, `layout.tsx` | P1 | The boot/restore state and route Suspense showed only a bare `Loading…` paragraph at the top of the document — no cube, no centring, no brand. | `LoadingScreen` with `boot` (full viewport) and `route` (content column) scopes; cube + label + indeterminate rail; 140ms fade-in so fast chunks never flash. | VERIFIED |
| UI-001 | `Academy.tsx` | P1 | `Section` was used but dropped from the `../components/ui` import list. | Import restored; tsc clean. | VERIFIED |
| UI-002 | `Studio.tsx` | P1 | Preset icon map missed the `side` key → TS2339. | Full `Record<ViewPreset, LucideIcon>` map. | VERIFIED |
| UI-003 | `Assets.tsx` | P1 | `formatDateTime(..., lang)` used `lang` outside its scope. | `lang` read from `useLang()`. | VERIFIED |
| BUILD-001 | `Analytics.tsx` | P1 | Dead `download()` helper (and its import) failed `tsc` → `vite build` blocked. | Dead code removed. | VERIFIED |
| BE-001 | `SaasBillingService.cs:67` | P0 | `if (!X.Find(..) is { } plan)` — `!` applied to the operand, not the pattern. | `is not { } plan`. | VERIFIED |
| BE-002 | `SaasPlanChangeService.cs:72` | P0 | Same inverted pattern. | `is not { } target`. | VERIFIED |
| BE-003 | `SaasRevenueService.cs:37` | P0 | Local `var payments = await payments...` shadowed the injected store (CS0841). | Local renamed `paymentRows`. | VERIFIED |
| BE-004 | `DependencyInjection.cs` | P0 | `SaasPlatformAccess` was injected by `SaasSubscriptionService` but never registered → host failed DI validation at startup. | `AddOptions<SaasPlatformOptions>()` + `AddScoped<SaasPlatformAccess>()`. | VERIFIED |
| BE-005 | `SaasPlanChangeService.cs` | P0 | `IUnitOfWork` used without `using DentalLab.Application.Identity.Ports;`. | Using added. | VERIFIED |
| BE-006 | runtime on port 5199 | P1 | The listening API was the stale installed `DentalLabOS\app\DentalLab.Api.exe`, older than the tree, so `/production-control/overview` 404'd even though the endpoint exists and is mapped. | Stopped the installed process and started the repository build (Development) on 5199; Control Tower renders, 0 console errors. | VERIFIED (environment) |

## Release verification pass — 2026-11-12 (single `master`, pre-release)

| ID | Location | Sev | Root cause | Fix | Status |
| --- | --- | --- | --- | --- | --- |
| INTRO-001 | `frontend/src/landing/CinematicIntro.tsx` | P0 | React StrictMode double-mount: the first pass called `markSeen()` and armed the 2.4s close timer, the effect cleanup cleared that timer, and the second pass saw "already seen" and returned early — leaving the full-screen intro layer mounted forever with `overflow: hidden` on `<html>`. Every landing visit in dev was frozen: no scroll, and every click was intercepted by the overlay. | "Seen" is recorded only after the intro actually finishes, and the effect cleanup both clears the timer and closes the layer, so no mount pass can leave it open. Verified by the landing suite (all clicks/scroll now work) and by inspecting the page: intro layer absent, `overflow` restored. | VERIFIED |
| JOURNEY-001 | `frontend/src/landing/JourneyScenes.tsx` | P0 | Reduced-motion mode renders on demand, and its draw called `controls.update()`; OrbitControls dispatches `change` from `update()`, and that event was wired straight back to the draw — every journey step swap (including the resting preflight step) re-entered itself until the stack overflowed and the whole landing collapsed into the error boundary. Reduced motion is the system default for a large share of Windows/macOS users, so this was a crash for real visitors, and the standard E2E run (no motion preference) never saw it. | Draw is now re-entrancy guarded (a single boolean latch), so a `change` fired from inside a draw cannot start another draw. Verified in a real browser with reduced motion on (steps switch scenes, no error boundary) and pinned by a new landing test that clicks every step under `reducedMotion: 'reduce'`. | VERIFIED |
| A11Y-001 | `frontend/src/pages/Register.tsx` | P2 | The username hint sat inside `Field`, which renders a wrapping `<label>`; the hint text became part of the input's accessible name ("Username Letters and digits only…") and was announced twice (name + description). | Hint moved outside `Field` (kept in `aria-describedby`); accessible name is the label only. Checked in the a11y tree. | VERIFIED |
| DATA-001 | EF model / migrations | P0 | Model changes for SaaS billing (BillingIntents limits/price/trial/grace, subscription column types, two indexes) had no migration, so `Migrate()` refused to run (`PendingModelChangesWarning`). Every DB stayed behind M120: the app's new schema was missing and 151 integration tests failed. | Added `M123_ModelSync` (additive: new null-defaulted columns, widened `decimal(18,4)`, `nvarchar` → bounded types, two indexes) and applied it to Dev/Test/E2E databases. Integration suite went 653/804 → 803/804 (the last one was a stale assertion, see SAAS-001). | VERIFIED |
| CSS-003 | `frontend/src/pages/Landing.tsx` | P2 | The rebuilt problem list dropped `data-testid="problem-card"` while `index.css` still styles that hook — the intended hover treatment was dead. | Hook restored on the four cards (also re-enables the marketing structure tests). | VERIFIED |
| ARCH-001 | `tests/DentalLab.ArchitectureTests` | P1 | The localStorage lock banned `dl.session` outright, but the session record now deliberately persists UI metadata there so a new tab is not bounced to `/login` (tokens stay in memory / HttpOnly cookie). | Lock narrowed to credentials: no `dl.accessToken`/token keys in `localStorage`, and the persisted `StoredMeta` shape is pinned to its metadata whitelist. | VERIFIED |
| SAAS-001 | `tests/DentalLab.IntegrationTests/SaasPlatformTests.cs` | P2 | The test expected `api.access` to be entitled immediately after provisioning, but provisioning intentionally records a **Draft** subscription (activation happens at checkout, see `SaasBillingTests`). | Assertion now verifies the real gate (`Allowed == false`, code `subscription-inactive`); cross-tenant blindness assertions unchanged. | VERIFIED |

## How each fix was confirmed

```powershell
cd frontend
npm run verify     # encoding + i18n + tsc
npm run build      # production bundle

dotnet build src/DentalLab.Api -c Debug --nologo -v q
dotnet run --project src/DentalLab.Api --urls http://127.0.0.1:5199
```

Plus browser checks: `/`, `/login`, `/register`, `/forgot-password` in
`fa/en/ar/de`, no horizontal overflow, no console errors, and the computed
values quoted above.
