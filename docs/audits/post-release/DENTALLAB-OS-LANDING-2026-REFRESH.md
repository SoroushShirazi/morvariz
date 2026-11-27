# Morvariz — Landing 2026 Refresh & Human-Copy Pass

**Date:** 2026-11-09 · **Branch:** `feat/human-copy` (merged to `master`)

The public landing page was rebuilt to product-owner direction: fully human,
colloquial copy across the whole application, and a landing page polished to a
"best of 2026" bar with zero known bugs.

## 1. Copy humanization (all 4 locales)

- `frontend/src/i18n/strings.ts` rewritten by 4 parallel passes (fa/en/ar/de),
  ~1,070 keys changed: spoken second person (تو / you / أنت / du), short
  sentences, feature-dumps split, administrative verbs removed
  (میباشد/گردید, تمّ/يتم, Sie → du), robot-speak errors replaced with
  problem + next step in plain words.
- Honesty preserved: no invented claims/statuses; dental terms, status codes,
  units, month/day names, audit/legal disclaimers left precise.
- e2e-sensitive labels (`Sign in`, `Password`, …) deliberately frozen; new
  `menu` key added to all 4 locales.
- Tone guide: `docs/ux-writing/COPY-TONE-GUIDE.md`.

## 2. Landing pass (5 specialized agents)

| Area | Highlights |
|---|---|
| Visual design lead (`Landing.tsx`) | Night-studio mobile menu sheet (full-viewport, staggered entrance, focus/scroll management), dental-arch hairline motif at hero exit, section rhythm `py-24`, sentence-case eyebrows, unified night tokens, caption layout bug fixed |
| 3D hero (`HeroTooth`, `toothGeometry`, `SectionMotif`) | Anatomical lofted tooth (CEJ, palatal fossa, mamelons), transmission-free porcelain hull, pendulum idle motion, one-time "specimen reveal" (~2.7s), crafted SVG motifs (SMIL, reduced-motion gated) |
| Interactive scenes (`JourneyScenes`, `ArchViewport`, `StudioShowcase`, `bodyPartsArch`) | Per-step camera homes, dip-transition on swap, tuned OrbitControls, tooth-picking hover pass, render-once fixes under reduced motion, world-anchored marker, dirty-flag rendering |
| CSS hardening (`index.css`) | RTL letter-spacing bug fixed (Persian/Arabic joins), `text-wrap: balance`, German hyphenation, safe-area insets, ≤379px header squeeze, focus rings on dark surfaces, `color-scheme: light` |
| SEO/metadata (`SeoHead`, `index.html`, `public/`) | html lang/dir sync, canonical + hreflang ×4, OpenGraph/Twitter (og-cover 1200×630), JSON-LD WebSite+Organization+FAQPage, sitemap.xml, robots.txt, `VITE_SITE_URL` override |

## 3. UX bugs found and fixed during review

- Journey stepper grid blowout at ≤390px in all languages (implicit `auto`
  track + nowrap `truncate` titles) — `grid-cols-[minmax(0,1fr)]` + `min-w-0`.
- Header overflow at 390px (language select + CTA crowding) — language select
  inline only ≥480px, tighter CTA padding below `sm`.
- Hero step-separator arrows pointed LTR in RTL — `rtl:rotate-180`.
- Mobile language switcher was buried in the hamburger menu.
- Journey step selection updated the panel off-screen on mobile — smooth
  scroll-into-view (reduced-motion aware).
- Escape did not close the mobile menu; hamburger label was "More" (duplicate
  accessible name) — now `t.menu` + shared Escape handling.

## 4. Verification (all executed, all green)

- `check:i18n` — 4,330 keys × 4 locales, 0 problems.
- `tsc --noEmit` — 0 errors (frontend), incl. e2e specs.
- Frontend unit — 27/27 passed.
- `vite build` — succeeded.
- `dotnet build -c Release` — 0 errors (65 pre-existing analyzer warnings in tests).
- Playwright `e2e/landing.spec.ts` — **23/23 passed** (spec synced to the new
  copy: journey heading, AI body, JSON-LD Organization/@graph, og:image URL).
- Cross-device sweep (custom): 6 widths (320/390/768/1024/1440/1920) × 4
  languages = 24/24 no horizontal overflow, 0 console errors, menu/FAQ/language
  interactions verified. Evidence in
  `docs/audits/post-release/evidence/landing-2026/`.

## 5. Note on concurrent workstreams

A parallel quality workstream (Phase 35 CAPA effectiveness gate) had uncommitted
changes in the shared working tree (backend Quality services, `QualityCenter`,
`qualityCenterStrings`); they are included in this consolidation commit and
compile clean (Release build). That session continues independently on master.
