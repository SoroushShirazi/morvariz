# Design System — DIGITAL CRAFT AND LABORATORY INTELLIGENCE (implemented)

## Identity
Porcelain workspace + graphite precision studio + enamel-blue craft accents. Editorial headers
(eyebrow → title → description → actions), icon-led navigation with an active rail, status pills
with dot + weight (never color alone), tabular mono numerals, timeline activity, skeleton loading.
Recognizable with all motion off. Original direction informed by reference research (Linear density
+ command palette; ToothClick stage strips + work-order timelines) — adapted, not cloned.

## Reference matrix (researched 2026-10-19)
- Linear (fetched, public homepage): dense issue lists with status pills + counts, property panels,
  restrained motion, monochrome + single accent → adapted as Pill/Stat/sidebar density/active rail.
  Not copied: AI workflows, marketing dark aesthetic.
- ToothClick (fetched, public site): production overview figures, case table (CASE/CLINIC/STAGE/DUE),
  case-flow strip (Received→Production→QC→Dispatched), work-order timeline, invoice-case linkage →
  adapted as overview stats with definitions, attention queue, activity timeline, module map.
  Not copied: fake figures — every number here carries source + definition; areas without backend
  show planned states, never invented counts.
- Origins, SaaSUI, SaaS Interface, Stripe, Vercel: NOT fetched this turn (budget); patterns above
  already cover nav/table/filter/dashboard needs. Recorded limitation, not claimed.

## Tokens (`src/index.css`) — verified against code 2026-10-24 (code is truth)
- Porcelain light: `--bg #f2f5f9` / `--bg-deep #e3e9f1` / `--surface #ffffff` /
  `--surface-tint #eef3fa`, ink `--ink #141b18` / `--ink-2 #5b6b7c` /
  `--ink-3 #8ba0b4`, hairline `--border #dce3ec` / `--border-strong #b4cbde`,
  enamel `--accent #1d52de` + `--accent-ink #164bd8` + `--accent-soft #e3ecfd`,
  secondary `--accent-2 #0e7c74`, craft gold `--craft #a06a12` (restrained
  markers only), status `--ok #177245` / `--warn #a05e10` / `--err #b03240` /
  `--info #2764b6` + `-soft` tints.
- Dark precision studio: `--bg #0c1220` / `--bg-deep #070b16`,
  `--surface #131b2e` / `--surface-tint #182238`, `--ink #eef3fa`,
  `--accent #6ea8f2` + `--accent-ink #cfe2fc`, `--accent-2 #4ad0c3`,
  same variable names — no per-component theme branches.
- Type: Persian-capable stack (`Vazirmatn` first); `.font-display` tight tracking for headings;
  `.tnum` LTR-isolate tabular mono for IDs/numbers/dates inside RTL.
- Rhythm: 4px scale (+sp-12); radii sm/md/lg/pill; shadows 1–2; 2px focus-visible accent ring.
- Motion: micro/std/panel durations + ease-out/spring; `prefers-reduced-motion` kills all movement.
- Helpers: `.eyebrow` caps labels, `.table-scroll` deliberate scroll boundary, status `.st-*` classes.
- z-layers: content < bottom-nav(40) < topbar(30, desktop sticky) < overlay(50) < toast(50).

## Themes (`theme/theme.tsx`)
light (Workspace, default) · dark (Precision Studio) · system (OS listener). Persisted `dl.theme`,
`<html data-theme>`; Tailwind dark variant bound to the attribute. Radial enamel glow on body,
stronger in dark studio.

## i18n/RTL (`i18n/`)
Typed fa/en dictionary (default fa); `<html lang dir>` switch; logical utilities throughout.
New keys: overview/attention/activity/modules, connected/planned, search, KPI definitions
(`kpiMembersDef/kpiInvitesDef/kpiAuditDef/kpiBranchesDef`), `studioHint`, `viewAll`.

## Shell (`components/layout.tsx`)
- Brand: enamel-ink tooth monogram + craft-gold seal (inline SVG, no assets).
- Desktop: sticky icon sidebar (Workspace/Organization/Digital groups, active enamel rail),
  contextual breadcrumb topbar + Ctrl+K command palette (real destinations only, Enter-to-go).
- Mobile: compact topbar (brand + theme + logout) · icon bottom nav (Home/Members/Studio/More,
  56px targets, safe-area) · motion drawer (brand header, autofocus close, Escape, dismiss).
- Nav lists ONLY implemented routes; server stays authoritative.
- M05 adds the Commercial group (Clinics/Catalog/Price lists) with the same icon+rail language;
  Home module map links them as connected.
- M06 adds Cases to the Commercial group (queue first) + `/org/:orgId/cases/:caseId` detail;
  sidebar scrolls (`overflow-y-auto`) so logout stays reachable at short viewport heights.
  Home drops Cases from the planned-domains strip (backend is real now).
- M07 adds the case **Files** panel: native file input (real multipart upload), metadata rows
  (name · content type · human size), authorized download (fetch → blob, bearer never in a URL)
  and delete with confirmation-free explicit action. Loading/error/empty states reuse
  `Skeleton`/`ErrorBox`/`Empty`; long names truncate instead of overflowing.

## Data patterns (`components/ui.tsx`)
Page (eyebrow/description/actions) · Section · Pill (6 tones) ·
Timeline (static dots, no overflow) · Skeleton (replaces spinner text) · Field/TextInput/Select (44px,
accent ring) · Button/SecondaryButton · Empty (dashed craft box) · ErrorBox (localized message+fields+retry,
via `i18n/errors.ts`) · Dialog (bottom-sheet mobile) · `useMutation` (busy/error/refresh-on-success).
Tables: sticky tinted header, row hover,
`table-scroll` boundary on desktop; same data as pill-cards on mobile.
(Retired 2026-10-21: `Stat`, `Toasts`/`useToasts` — dead exports removed, AUD-002 closed.)

## Auth (`components/AuthFrame.tsx`, `pages/`)
Split frame: brand story panel (desktop) + elevated form card; org-picker as rich buttons.
Login/Register/Org preserve every label/heading/error contract.

## Auth (`auth/`, `AuthFrame.tsx`, `Password.tsx`)
Split clinical-blue frame (local CSS/SVG panel, compact mobile strip); password visibility
toggles with exact accessible names; signed-out vs expiry notices; forgot/reset on real
endpoints. Session: tab-scoped storage, single-flight silent refresh, server-side logout
with offline honesty marker, `?next=` resume. No remote assets, no WebGL on auth routes.

## Executive dashboard (`pages/Home.tsx` + `Reveal`/`useCountUp` in `ui.tsx`)
Focal readiness band (deep-blue, attention count + actionable invites or calm state);
6 staggered count-up KPI cards with drill-downs, alert-tinted when pending work exists;
14-day audit activity bars (sampled, sr-only data table) + top-action meters; commercial
snapshot (category mix + price-list windows); planned-domains strip (no fake routes).
Motion: mount/stagger/whileInView reveals, count-ups landing exact, bar grows — all
transform/opacity, instant under `prefers-reduced-motion` (hook + global CSS kill).
No chart lib (SVG-only on real data), no Three.js on the dashboard, no new dependencies.

## Home overview (`pages/Home.tsx`)
Live stats (active members / pending invites / active branches / audit total — each with
`Definition: source`), attention queue (pending invitations), activity timeline (audit),
module map (connected pills + planned-hint honesty note). No fabricated cases/finance.

## Studio (`pages/Studio.tsx`)
Precision dark stage (`#0c0f12`), toolbar presets, sources/formats side panel, honest SAMPLE +
local-only + M07-dependency states. three.js still lazy-chunked to this route.

## Motion ownership
motion/react: tap, drawer/dialog/palette transitions only. GSAP: not installed (no
timeline-justified sequence — recorded). three.js: scene behavior only.

## Conventions
No new deps (none added). No `!important` except reduced-motion kill-switch. Farsi strings typed;
identifiers/codes stay `.tnum` LTR islands.

## Honestly unverified (NOT claimed)
- Contrast-meter readings + screen-reader passes: designed (focus/labels/live-regions), not measured.
- No vitest/eslint. No LCP/INP/CLS claims (build sizes only: main ~456kB, Studio ~585kB lazy).
- Case/production/finance modules: backend live since 2026-10-20/21 (cases, tasks/QC/rework,
  invoices/payments all on real endpoints); inventory/dispatch/notifications/AI: still planned
  states, no figures.

## Localization foundation (fa / en / ar / de)
- Fonts are LOCAL WOFF2 in `public/fonts` (no runtime CDN): Vazirmatn 400/500/700 (fa), Noto Sans Arabic 400/700 (ar), Inter 400/600/700 (en/de). 13 files, 764 KB total; `unicode-range` means a page fetches only the subset its script needs.`n- Per-language stacks live in `index.css` (`--font-sans`/`--font-ar`/`--font-latin`); negative display tracking is applied to Latin only - never to Persian/Arabic joins.
- `i18n/lang.tsx` separates **language**, **direction** and **locale**: `LANGS`, `dirOf` (fa/ar = rtl), `LOCALES` (fa-IR/en-US/ar-SA/de-DE), `tx()` for {placeholder} templates. Choice persists in `localStorage['dl.lang']`.
- `i18n/strings.ts` is typed: every language must define every key of `fa`, so a missing translation fails `tsc` instead of rendering a raw key.
- Dates/counts go through `i18n/format.ts` (Intl). Identifiers, codes, measurements and byte sizes stay Latin `.tnum` LTR islands by design.
- `scripts/check-i18n.mjs` audits key-set equality across fa/en/ar/de (610 keys 2026-10-21),
  dead keys, non-ASCII literals outside the dictionary, raw problem-prose rendering, and
  hardcoded error literals.
- No negative letter-spacing on fa/ar; drawer animation is direction-aware (enters from the inline-end edge).
- Verified: `e2e/locale.spec.ts` 12/12 (4 languages x landing/login, real font loading via `document.fonts.check`, no raw keys, German-to-Arabic in-app switch, persistence after reload, localized audit headers + dates), desktop + mobile.
- NOT done yet: full visual regression baselines; Arabic copy reviewed by a native reviewer (engineering-reviewed, not certified); German long-word sweep across every dense table.

## Marketing surface (midnight studio + porcelain, scoped)
- Public landing uses a scoped `.marketing` token layer: midnight blue-black `#081226`/`#0d2140`
  for the header glass, hero stage and security band; porcelain `#f6f8f7` body; brand teal
  `#007477` retained for light sections; restrained cyan `#5eead4` accent reserved for dark
  surfaces; 1.25rem radius, editorial section rhythm. The operational app keeps its own tokens.
- Display face: **Manrope** 400-800, locally hosted WOFF2 (10 files, OFL) with `unicode-range`; Persian/Arabic marketing copy falls back to Vazirmatn / Noto Sans Arabic. Negative tracking applies to Latin only.
- Structure: midnight-glass sticky header (scroll-solidify) + section nav, asymmetric hero
  (editorial copy + live 3D tooth + credibility strip with honest Live/Partial/Planned badges),
  demo workspace preview band, problems, two pillars, numbered showcases, four-step flow,
  integration status list, qualitative outcomes, roles, deep-teal security band, FAQ accordion
  (incl. inventory availability), closing CTA, footer.
- Hero 3D (`src/landing/`): procedural upper-incisor lathe mesh (no external model, no license
  surface, deterministic), MeshPhysicalMaterial porcelain + room environment, key/rim lighting,
  measurement ring, restrained particles, floor glow; idle spin + fine-pointer parallax;
  RAF pauses off-screen/hidden-tab; single static frame under reduced motion; lazy-loaded
  chunk (three.js off the critical path); WebGL-failure fallback panel. Product-concept chips
  reference the same demo case as the preview board (C-2026-0142), never live data.
- Honesty rules baked into the page: the product frame is labelled `Demo preview`; integrations show real states (STL/OBJ available, PLY import, GLB and CAD/CAM planned); capability strip shows verified Live/Partial/Planned states (cases/invoices live, inventory partial, dentist portal planned); no customer logos, counts, ROI figures, testimonials or certifications.
- Interaction: real anchor navigation (incl. a mobile disclosure menu with language + sign-in), FAQ accordion with `aria-expanded`/`aria-controls` and keyboard support, focus-visible rings (cyan on dark), staged hero entrance, reduced-motion respected.
- Verified: `e2e/landing.spec.ts` 30/30 (structure, anchors, FAQ mouse+keyboard, mobile menu, 4 widths overflow, fa RTL + Vazirmatn loading, de + Manrope loading, hero 3D canvas-or-fallback, reduced-motion hero); tsc + build clean.
- Not done: logged-in application restyle to this language, public sub-pages (/platform, /security as standalone routes), real demo-request backend, visual-regression baselines, Angle/premium tooth anatomy variants.
