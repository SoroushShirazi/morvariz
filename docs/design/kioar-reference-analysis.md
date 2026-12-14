# Kioar.com — Reference Analysis for Morvariz

**Status:** reference only. It records what a shipped Persian business-page SaaS actually does so mechanics can be
borrowed without importing its brand; it does not override `.stitch/DESIGN.md` or `.stitch/SITE.md`.

**Inspected:** 2026-11-16 · `https://kioar.com/` and `https://kioar.com/pricing` · Next.js App Router, React server
components, Tailwind v4.3.1, Base UI sheet, `dir="rtl"` on `<html>`.

**Artifacts:** `/_next/static/css/9e78b1fd6d68961f.css` (13,418 B, landing layer) and
`/_next/static/css/e809ac6e793e23a5.css` (300,634 B, theme + utilities). Selectors, clamps, keyframes and token values
are quoted verbatim; nothing is inferred from screenshots. CSS names are content-hashed and change on deploy, so treat
every number as a snapshot of that build. Where marketing copy and the artifact disagree, the artifact wins.

## 1. Design philosophy

The page is a **stack of physical sheets**, not a grid of cards. A loud brand strip sits on top, a near-black chrome
sheet is tucked under it with a negative margin, and a white paper sheet is tucked under that:

```html
<div class="bg-brand pb-6 md:pb-12"> … free-trial strip … </div>
<header class="relative -mt-6 w-full rounded-t-[1.5rem] bg-zinc-950 pb-6 md:-mt-12 md:rounded-t-[3rem]">
<section class="… bg-[var(--landing-paper)] -mt-6 rounded-t-[1.5rem] md:-mt-12 md:rounded-t-[3rem]">
```

Each overlap equals the radius of the sheet below (`-mt-6` with `1.5rem` mobile, `-mt-12` with `3rem` desktop), so the
page reads as a green tab, a black card, a white sheet — three materials, one stack. The footer repeats the device
(`-mt-6 rounded-t-[1.5rem] bg-zinc-950`), so the white content sheet tucks into the dark footer.

1. **Sheets over cards.** Two radii at every sheet edge create depth; page-scale shadows are almost absent. Elevation is
   reserved for small floating objects.
2. **Monochrome chrome, coloured content.** `--landing-accent`, `--landing-accent-deep` and `--landing-accent-quiet`
   all alias `--foreground` / `--muted`. The landing layer has no accent hue of its own; colour enters only through the
   brand strip, pastel panels and CTA.
3. **Alias, don't fork.** Every `--landing-*` token resolves to a product token: `--landing-paper: var(--background)`,
   `--landing-ink: var(--foreground)`, `--landing-line: var(--border)`. Marketing inherits the app palette.
4. **Proof before explanation.** Sample gallery first, feature walkthrough second; claims are followed by artefacts.
5. **One idea per band.** Section padding does the grouping; sections are not wrapped in cards.
6. **Persian is the source language.** `dir="rtl"` on the document, Persian digits and thousands separator (`۹۹۹٬۰۰۰`),
   Latin fragments isolated with `dir="ltr"` rather than flipping the page.

Motion follows the same logic: it exists to **demonstrate the product** (a cursor clicking a pill, a word rotating),
not to decorate headings.

## 2. Color

| Token | Value | Role |
| --- | --- | --- |
| `--background` / `--paper` | `oklch(100% 0 0)` | page paper, hero sheet |
| `--foreground` | `oklch(14.7% .004 49.25)` | default ink |
| `--ink` | `oklch(16% .005 270)` | landing ink (cooler) |
| `--ink-soft` | `oklch(55% .005 270)` | body copy on paper |
| `--hairline` | `oklch(91% .004 270)` | rules, card borders |
| `--paper-soft` | `oklch(97.2% .002 270)` | recessed bands |
| `--muted` | `oklch(97% .001 106.424)` | chips, carousel controls |
| `--border` | `oklch(92.3% .003 48.717)` | default border |
| `--primary` | `oklch(21.6% .006 56.043)` | in-product and pricing CTA |
| `--primary-foreground` | `oklch(98.5% .001 106.423)` | text on primary |
| `--brand` | `#1ed760` | acquisition CTA, top strip, hero pill |
| `--brand-foreground` | `#000` | text on brand — never white |
| `--radius` | `.625rem` | base radius (10px) |
| `--landing-panel-grey` | `oklch(93% .012 260)` | neutral panel token (defined, not observed in the inspected markup) |
| dark chrome | `oklch(14.1% .005 285.823)` | header/footer sheet (`zinc-950`) |
| `--mint` / `--butter` / `--blush` / `--clay` | `oklch(86% .073 162)` / `oklch(92% .082 92)` / `oklch(88% .058 32)` / `oklch(78% .078 50)` | shipped accents, not seen on inspected sections |

The green is the only non-OKLCH core colour: neutrals are OKLCH, the brand is a fixed sRGB value that must not drift
with gamut mapping.

**The pastel recipe.** Tiles and the desktop preview panel share one recipe with only hue changing:
`background-color: oklch(0.93 0.035 <hue>)`. Eleven hues appear in the markup: `50, 70, 145, 220, 230, 250, 265, 293,
308, 322, 340`. Lightness and chroma are fixed, so every tile keeps identical contrast under its black icon. This is
the most transferable colour idea on the site: **one tint recipe, many hues**.

**Rules observed.**

- **Black on green.** `--brand-foreground: #000`; the green never carries white text.
- **Two CTAs, two colours.** Acquisition uses `bg-brand` (hero, sample CTA, final CTA); pricing purchase uses
  `bg-primary` near-black. Green means "start", ink means "transact".
- **Eyebrows are neutral.** Pills default to grey-on-grey via `--landing-accent-quiet/deep`; the single exception is the
  trust pill (`bg-blue-50 text-blue-700`).
- **Hue is content, not chrome.** The only saturated chrome colours are nine rotating hero keys
  (`blue/emerald/orange/violet/red/amber/pink/fuchsia/indigo-500`) and six row progress rules.
- **No decorative gradients.** Only the conic border, a 99.8%→98.5% lightness drift in `hero-mockup-bg`, and the
  shipped-but-unused `.grain` dot overlay.

## 3. Type scale

| Role | Family / formula | Detail |
| --- | --- | --- |
| Persian UI | **IRANYekanXVF** | variable, `font-weight: 100 1000`, `font-display: swap` |
| Latin / digits | **KioarLatinAlt** | `300 700`, `unicode-range: u+30-39, u+41-5a, u+61-7a` — digits and A–Z only |
| Mono | system mono | handles (`kioar.com/aram`), 11px |

The Latin face is restricted by `unicode-range`, so it never takes over Persian shaping — cleaner than one
Pan-European family with fallback chains.

| Class / role | Formula | LH | Weight | Notes |
| --- | --- | --- | --- | --- |
| `.landing-hero-title` | `clamp(1.75rem, 8.4vw, 5rem)` | 1.15 | 700 | `-.02em`; floor below ~333px, cap at ~952px |
| `.landing-display` | `clamp(1.6rem, .66rem + 4.6vw, 3.75rem)` | 1.14 | 700 | `text-wrap: balance`; 28.5px @390, 45.9px @768, cap ~1075px |
| Sample H2 | `2rem` → `2.75rem` @md | 1.2 → 1.15 | 700 | `tracking-tight` |
| Desktop feature title | `1.25rem` (`text-xl`) | default | 600 | row heading |
| Mobile feature title | `1.125rem` (`text-lg`) | default | 600 | tile heading |
| Section lede | `1rem` / `1.75` | 1.75 | 400 | `max-w-[38rem]`, `text-pretty` |
| Card body | `.875rem` / 1.5 | 1.5 | 400 | feature descriptions |
| Eyebrow pill | `.75rem` | 1.5 | 600 | `px-3 py-1.5 rounded-full` |
| Sticker label | `.8rem` | snug | 500 | "start free" tooltip |
| Table row | `.8125rem` → `.9375rem` @sm | default | 500 | comparison matrix |
| Price | `1.5rem` | tight | 800 | unit `.75rem`, muted |
| Plan name | `1.125rem` | default | 800 | per-plan hue |
| Pricing H1 | `text-3xl` → `text-4xl` @sm | tight | 800 | `tracking-tight`, `text-balance` |

- The hero is **the only 5rem type**; section headings cap at 2.75rem, so hierarchy survives a 390px screen.
- Weight carries hierarchy: 600/700/800 for titles and controls, 400 only for prose.
- Persian prose uses generous leading (1.75) and `text-pretty`, which matters more in RTL than tracking does.
- **Deviation:** the hero applies `-.02em` to Persian. Our system forbids letter-spacing on `fa`/`ar` (see §9).

## 4. Spacing and layout math

| Utility | Value | Behaviour |
| --- | --- | --- |
| `.landing-container` | `max-width: 75rem; margin-inline: auto; padding-inline: 1.25rem` | `2rem` from 768px |
| `.landing-navbar-container` | `padding-inline: 1.5rem` | overrides container at all widths |
| `.landing-section` | `padding-block: 4.5rem` | `7.5rem` from 768px |
| `.landing-marquee-section` | `padding-block: 3rem` | `5rem` from 768px |
| Hero sheet | `py-12 md:py-16` | 48 / 64px |
| Hero copy → form | `mt-10 md:mt-12` | 40 / 48px |
| Desktop showcase | `lg:grid-cols-12 lg:gap-14` | 7-col rail / 5-col preview, 56px gap |
| Footer head | `pb-12 md:pb-14` | separated by `border-white/10` |

At 390px content width is `390 − 40 = 350px`; at 1440px it is `min(1200, 1440 − 64) = 1200px`. Section rhythm goes
72px → 120px (1.67×), which keeps phones airy without giant gaps. The navbar gutter (`1.5rem`) is **not** the container
gutter (`1.25rem` / `2rem`): nav content sits 4px outside section content on mobile and 8px inside it on desktop.
Normalise that.

**Full-bleed and carousel gutters.** `.landing-bleed { width: 100vw; margin-inline: calc(50% - 50vw) }` is the escape
hatch; the carousel then recreates the content edge by formula instead of nesting:

```css
--landing-carousel-gutter: max(1.25rem, calc((100vw - 75rem) / 2 + 1.25rem));
padding-inline: var(--landing-carousel-gutter);
scroll-padding-inline: var(--landing-carousel-gutter);
```

At 1440px: `max(32px, (1440 − 1200)/2 + 32) = 152px` = centering margin (120) + padding (32). At 1024px the term goes
negative, `max()` falls back to 32px, and the first card still aligns with the container while the track scrolls edge
to edge. This is the right pattern — but `100vw` includes the classic scrollbar, so use `100dvw` or an
`overflow-x: clip` guard on Windows.

Cards are viewport-relative then capped: `w-[74vw] max-w-[320px] sm:w-[300px] lg:w-[380px] lg:max-w-none`. At 390px
that is 289px, so the next card peeks ~65px — enough to signal swiping without a scrollbar (`no-scrollbar`). The track
uses `snap-x snap-mandatory`, `cursor-grab`, `touch-pan-x touch-pan-y`, `overscroll-x-contain`, and `size-11` arrows
with `disabled:opacity-40`.

**The sticky showcase.** The desktop feature section is a scroll-synced two-column layout, not a tab bar:

- 7-column rail with the heading and six `role="radio"` buttons, each `border-b py-5`.
- 5-column panel, `lg:sticky lg:top-28` (112px); the rail sticks at the same offset.
- Six invisible `h-[45vh] min-h-[20rem]` spacers create 2.7 viewport heights of scroll.
- Active row shows `.landing-feature-progress { width: calc(var(--feature-progress,0) * 100%); bottom: -2px;
  height: 2px }` in the row's colour.

Keep the rail/preview pairing and the 2px progress rule. Change two things: 45vh spacers make the page long for no
reading benefit, and `role="radiogroup"` describes selection while the control actually drives scroll position — tabs
or anchors are honest.

**Pricing layout.** `<main class="landing-container space-y-6 pb-6 pt-6 sm:pb-10 sm:pt-10">`, selector and purchase
block at `max-w-2xl` (42rem), comparison table allowed the full 1200px. Mobile-first order: billing cycle → plan →
price → one CTA → full matrix.

## 5. Radius, shadow, surface

| Surface | Value | Source |
| --- | --- | --- |
| Sheet top (mobile / desktop) | `1.5rem` / `3rem` | `rounded-t-[1.5rem] md:rounded-t-[3rem]` |
| Desktop preview panel | `1.75rem` | `rounded-[1.75rem]` |
| Sample card / plan card / table shell | `1.5rem` | `rounded-3xl` |
| Phone mock inside panel | `1.25rem` | `rounded-[1.25rem]` |
| Inner preview block, mobile tile | `1rem` | `rounded-2xl` |
| Icon tile, social button | `.75rem` | `rounded-xl` |
| Button, pill, chip, toggle | fully round | `rounded-full` |

`--radius: .625rem` feeds the product scale: `--radius-xl = calc(var(--radius) + 4px)` = 14px, `--radius-3xl =
calc(var(--radius) * 2.2)` = 22px, `.marketing-card = calc(var(--radius) * 2.6)` = 26px. Their "cowboy" radius (fully
round) does not survive as a custom property: Tailwind compiles it to `border-radius: 3.40282e+38px` in
`.marketing-primary-button`, `.marketing-secondary-button` and `.marketing-pill`. That is **seven radii** on one
marketing page. It works because they group by surface class (sheet / panel / card / inner / control), but it exceeds
our product radius scale (`--r-sm` → `--r-lg` plus `--m-radius`); consolidate rather than port all seven.

| Shadow | Value |
| --- | --- |
| Sample card, rest → hover | `0 1px 4px rgba(15,23,42,.08)` → `0 4px 14px rgba(15,23,42,.12)` |
| Claim form halo | `0 20px 60px -20px #065f4659` |
| Phone mock | `0 16px 36px -14px rgba(17,17,17,.2)` |
| Pastel panel | `inset 0 1px 0 rgba(255,255,255,.6), inset 0 -40px 56px -24px rgba(0,0,0,.06)` |
| `.shadow-paper` (shipped, not seen applied) | `inset 0 1px #ffffffb3, 0 1px #0000000a, 0 24px 48px -28px #281e0a2e` |

Only the sample card animates its shadow, and only between two close values. The pastel panel gets depth from **inset**
light, which is why large coloured surfaces do not look like floating cards. There are three surface classes: paper
(white), sunken (muted grey), panel (pastel). Dark chrome is never used for content — only header and footer sheets.
Borders are one hairline everywhere; `border-2` appears on selection controls (plan cards, radio dots), where the
border is the state.

## 6. Components

**Strip → header → hero.** Strip: `h-10` link, `text-xs sm:text-sm font-semibold`, `text-brand-foreground`; trailing
arrow translates `-translate-x-1` on hover (RTL-correct outward motion). Header: `h-16 md:h-18` nav in a `bg-zinc-950`
sheet, white logo + wordmark, three links at `min-h-11`, one white `h-11` pill CTA, one bordered `size-11` sheet
trigger on mobile. Hero: `sr-only` stable sentence plus `aria-hidden` visual line, so the rotating headline does not
spam assistive tech. The stage is `inline-grid; overflow: hidden; padding-block: .12em`; all words occupy one grid cell
and move ±110%.

**Claim pill form.** The hero's only conversion control is a pill form with an animated conic border:

```css
.hero-claim-border{ background: var(--brand); border-radius: 9999px; padding: 2px;
  box-shadow: 0 20px 60px -20px #065f4659; overflow: hidden; }
.hero-claim-border:before{ content:""; position:absolute; inset:-80%;
  background: conic-gradient(from var(--claim-angle), transparent 0,
    oklch(72% .19 150/.35) 20%, oklch(62% .17 152) 40%, var(--brand) 50%, …);
  animation: claim-border-rotate 4s linear infinite; }
```

with `@property --claim-angle { syntax: "<angle>"; initial-value: 0deg }`. The form sits at `z-index: 1` on white,
`rounded-full p-2 md:p-2.5`; prefix `kioar.com/` is muted; the field row is `h-12 md:h-14` with a 1px pulsing fake
caret; submit is a `h-12 md:h-14` brand pill that ships `disabled` while the field is empty. A sticker ("start free!")
with a hand-drawn SVG arrow points at the field from `left: 25%`. Inner-page variant `.claim-form-wrapper` uses `1rem`
radius, `1.5px` padding, a 6s rotation that speeds to 2.5s and gains a 3px brand-tinted ring on `:focus-within`. Both
stop the animation under `prefers-reduced-motion` while keeping a static border.

**Sample cards.** `aspect-[4/5]` cover, `rounded-3xl`, 1px → 4px shadow on hover, title `text-base lg:text-xl
font-extrabold`, category `text-xs lg:text-sm text-muted-foreground`, and a `bg-muted` view pill with an eye icon that
darkens on group hover. One link per card with a single accessible name; the icon is `aria-hidden` and the pill
carries text.

**Feature rows and pastel tiles.** Desktop rows: `flex items-start gap-4 border-b py-5`, icon first, title `text-xl
font-semibold`, description collapsed via `grid-template-rows: 0fr` + `opacity: 0`, expanded to `1fr` over 500ms.
Mobile uses a separate `lg:hidden` list of `rounded-2xl border p-4` cards with a `size-12 rounded-xl` pastel tile. The
tile recipe is worth keeping; the duplicated DOM is not.

**Pricing selector and comparison table.**

- Billing cycle: `role="radiogroup"` over `grid grid-cols-2 gap-1 rounded-full bg-zinc-200/70 p-1`; options are `h-11
  rounded-full text-sm font-bold`, active white + `shadow-sm`; annual carries an 11px emerald "save 50%" chip.
- Plan choice: two `min-h-40 rounded-3xl border-2 p-4` cards; selected `border-emerald-600 ring-4
  ring-emerald-600/10`, unselected `border-zinc-200`. Price `text-2xl font-extrabold` + `text-xs text-zinc-500` unit.
- Table: `border-separate border-spacing-0`, `thead` `sticky top-0 z-10 bg-white/95 backdrop-blur-sm`, group rows
  spanning four columns on `bg-zinc-50/70`, cells `border-zinc-100`.
- Three cell states: absent (`minus`, `text-zinc-300`), included (muted `bg-zinc-100` circle, `text-zinc-400`),
  emphasised (`bg-emerald-100` / `bg-purple-100`). The column already encodes the plan, so colour is redundant.
- Copy promises "no footnote asterisks"; the matrix is the whole feature list.

**Footer.** `-mt-6 rounded-t-[1.5rem] bg-zinc-950 pt-14 pb-8 md:-mt-12 md:rounded-t-[3rem] md:pt-20`, so the white
sheet overlaps it. Top band: logo plus exactly one primary CTA (`h-14` white pill). Body:
`lg:grid-cols-[minmax(0,18rem)_1fr]` — contact block plus four link columns on `grid-cols-2 sm:grid-cols-4`. Every
link is `min-h-11`; social buttons are `size-11 rounded-xl border border-white/20` inverting to white on hover. Bottom
bar: copyright + trust seal on `border-t border-white/10`. One CTA in the footer; the other 12 links are navigation.

**Mobile navigation.** A `size-11 rounded-full border border-white/20` trigger opens a Base UI sheet
(`aria-haspopup="dialog"`, `aria-expanded`, `data-slot="sheet-trigger"`) inside a `tap-target` utility that enforces
`min-width/min-height: 44px`.

**Accessibility details worth copying.** `.tap-target { min-width: 44px; min-height: 44px }` plus `min-h-11` on nav
and footer links; stable `sr-only` sentence next to the decorative rotating line (`aria-hidden="true"`); decorative
emoji wrapped in `aria-hidden` spans; carousel is a labelled `<ul tabindex="0" aria-label="…">` with `aria-label`
arrows and real `disabled`; visible focus via `focus-visible:outline-2 outline-offset-2` (CTAs) and
`focus-visible:ring-2 ring-ring` (controls).

**Landmark bug:** the home page's only `h1` sits in a `<section>` *outside* `<main>`. Do not reproduce that; page
headings belong inside `main`.

## 7. Motion principles

```css
--landing-ease: cubic-bezier(.22,.61,.36,1);        /* standard, decisive exit */
--landing-ease-heavy: cubic-bezier(.16,1,.3,1);     /* long, soft landing */
```

Two curves and six transition durations (200, 260, 400, 500, 650, 900ms) cover the UI layer; loop timings are listed
below. Long animations use `ease-heavy`; UI feedback uses `ease` at 200–260ms.

| Name | Duration / easing | Property | Reduced-motion guard |
| --- | --- | --- | --- |
| `.landing-reveal` | `.5s` ease | `opacity`, `translateY(1rem)` | Yes — forced visible |
| `.landing-reveal-heavy` | `.9s` ease-heavy | `opacity`, `translateY(2.5rem)`, `blur(6px)` | Yes |
| `.landing-hero-word` | `.65s` ease-heavy | `translateY(±110%)`, `opacity` | Yes — `transition: none` |
| `.hero-claim-border:before` | `4s` linear infinite | rotating conic (`--claim-angle`) | Yes — `animation: none` |
| `.marquee-track` / `-fast` | `38s` / `22s` linear infinite | `translate(0 → 50%)`, pauses on hover | **No** |
| `.float-slow*` | `6s` / `8s` / `9s` ease-in-out | `translateY(-8px)` | **No** |
| `.radar-cursor-badge` | `4.2s` ease infinite | translate/scale/opacity | Yes — hidden |
| `.radar-pill-click` | `4.2s` ease infinite | `box-shadow` | Yes |
| `.radar-chip` | `7s` ease infinite | `scale(1 → 1.045)` | Yes |
| `.radar-traffic-line` | `1.1s` linear infinite | `stroke-dashoffset` | Yes — static at .35 |
| `.hero-scenario-overlay` | `.4s` ease | `opacity`, card `scale(.92)` | Yes |
| `.landing-action-card` / `-source-card` | `.26s` ease | border, background, `translateY(-2px)` | Yes |
| `.landing-preview-block` | `.26s` ease | `box-shadow`, `scale(1.015)` | Yes |
| `.editorial-link:after` | `.22s` | `scaleX` underline | n/a (hover only) |
| Nav / CTA press | `.2s` ease | background, `translate-y-px` | n/a |

1. **Micro-motion proves interactivity.** The radar sequence is a 4.2s loop: cursor travels to a pill, the pill flashes
   a ring, a chip pulses. It is the only place colour and motion collide.
2. **Entrances are one-shot and directional.** 16px rise for content, 40px + 6px blur for heavy panels; nothing
   repeats after entry. Press states are 1px (`active:translate-y-px`), not a scale bounce.
3. **Hover pauses perpetual motion.** `.marquee-track:hover { animation-play-state: paused }`.
4. **Reduced motion is mostly honoured, not universally.** Every scroll, hover and reveal animation has an off-switch;
   the marquees and floats ship without one. Close that gap rather than copy it.
5. **Two implementation smells:** `grid-template-rows: 0fr → 1fr` animates layout, and `hero-mockup-bg` animates
   `background-position` for 10s. Use `clip-path`/`max-height` and a static gradient instead.

## 8. Conversion strategy

| Placement | Offer | Mechanism |
| --- | --- | --- |
| Persistent top strip | "7 days free, all features" | full-width brand bar, no card required |
| Hero | claim your page handle | one field, prefix shown, submit disabled until valid |
| After sample gallery | build your page | brand pill CTA with arrow |
| After use-case examples | build your page | repeats the hero claim form verbatim |
| Footer top band | start free | one white pill, the only CTA in the footer |
| Pricing | start free trial | plan preselected (Plus, monthly), secondary "or start free" |

- **Identity before account.** The first ask is a public handle (`kioar.com/<name>`), not an email. The user invests in
  a name before creating a login — a strong endowment hook.
- **The CTA is instrumented.** The RSC payload shows `event="cta_signup_click"` and a `placement` prop per instance
  (`top_banner`, `sample_pages`, `footer`, …). The funnel is measured per placement, not as one blob.
- **Proof is clickable.** Gallery items link to live customer pages with `target="_blank"`, labelled "view". No
  invented logos, ratings or customer counts.
- **One price table, no asterisks.** Three plans, two feature groups (business tools / core), explicit absences,
  nothing hidden in footnotes. "No data lock-in" appears in the pricing lede and meta description; the annual discount
  is a chip on the toggle, not a banner.
- **Default is the middle plan.** Plus is `aria-checked="true"` on load; Premium sits one click away at roughly 3× the
  price (as displayed: 999,000 vs 2,999,000 Toman/month on inspection).
- **No dark patterns observed.** No countdown, exit modal, fake scarcity or chat widget. The page relies on product
  evidence.

## 9. What NOT to copy

1. **The green.** `#1ed760` with black text is a consumer-audio signature. It fights our porcelain/teal/midnight
   palette and reads "music app", not "clinical lab".
2. **The triple sheet stack as a global shell.** It costs vertical space, complicates sticky positioning and invites
   layout shift. Use it on marketing/auth only, never in the workspace.
3. **Nine hero hues plus per-feature and per-plan colours.** Four independent colour systems on one page. Our rule is
   one accent hue plus semantic status colours.
4. **Negative letter-spacing on Persian.** `-.02em` is applied regardless of script; we set `letter-spacing: 0` for
   `fa`/`ar`.
5. **Fake typing caret.** A 1px `animate-pulse` bar in an empty input implies a state that does not exist.
6. **Unguarded marquees and floats.** 38s/22s loops and 6–9s float cycles with no `prefers-reduced-motion` rule.
7. **Layout-animating reveals.** `grid-template-rows: 0fr → 1fr` and 10s `background-position` drift are expensive on
   low-end lab hardware.
8. **`role="radiogroup"` for scroll-synced content.** It announces a selection widget that tracks scroll.
9. **Blurred sticky table header.** `backdrop-blur-sm` across a full-width `thead` is a large blurred surface; use
   opaque porcelain with a hairline.
10. **Hero outside `<main>`.** The only `h1` on the home page is outside the main landmark.
11. **Their commercial copy and numerals.** "7 days free", "save 50%", "no data lock-in", Toman prices and the
    `kioar.com/<handle>` prefix are their terms. Reuse the mechanism, never the words or numbers.
12. **Duplicate mobile/desktop feature DOM.** Two copies of six features doubles the maintenance and accessibility
    surface.

## 10. Mapping onto Morvariz

| Kioar principle | Dental-lab application | Where it lands | Guardrail |
| --- | --- | --- | --- |
| Sheets, not cards | One porcelain sheet over a midnight band on landing and sign-in; no stack in the app shell | `--m-paper`, `--m-night`, `1.25rem` marketing radius | Header static and opaque; no negative margins in the workspace |
| Monochrome chrome, colour in content | Navy sidebar + porcelain canvas; colour only for case status, stage and material | `--accent`, `--accent-2`, status tokens | One accent hue; status always paired with label or icon |
| One pastel recipe (`L .93 / C .035 / hue`) | Stage and category tiles in production boards, equipment groups, material families | new `--tile-*` tokens from status hues | Fixed L/C so contrast is constant; hue never the only signal |
| Claim-your-handle hero | "Claim your lab workspace" — one field with fixed suffix | `lab.dentallab.os/<slug>` | No fake caret; disabled submit states why; 44px targets |
| Identity-first signup | Invite code or lab-name claim, then SSO or email | onboarding step 1 | B2B needs a second path: "book a walkthrough" beside the primary CTA |
| Proof before explanation | Real prosthetic case gallery (crown, bridge, aligner, shade) with clinic consent | marketing `/cases`; `aspect-[4/5]` → `3/2` for arch photos | No patient identifiers; label demo cases; never invent case counts |
| Sticky rail + sticky preview | Case detail: sticky summary (patient ref, stage, due date, assignee) beside the production timeline | `aside` + `section`, `top: calc(var(--header-h) + 1rem)` | No 45vh spacers; drive the active step from section geometry |
| Feature rows with icon tiles | Capability rows in settings, equipment detail, material library | `12px` tile, `1.25rem` title, `1rem/1.75` body | One responsive list, not duplicated DOM |
| Comparison table | Plan matrix for labs (seats, cases/month, QC, integrations), sticky opaque header | `table` + `thead sticky` | Group rows, three explicit states, no asterisks, no blur |
| Dark footer, one CTA | Marketing footer only: contact, product, resources, legal, one demo CTA | `--m-night`, hairline `rgb(... / .16)` | In-app footer is a slim status strip, not link soup |
| Motion vocabulary | Adopt two curves and four durations as `--ease-paper` / `--ease-sheet` | `200/260/500/900ms` | Transform/opacity only; every loop has an off-switch; no motion in case tables |
| Fluid type | Keep the clamp approach, drop the tracking | hero `clamp(1.75rem, 8.4vw, 5rem)`; section `clamp(1.6rem, .66rem + 4.6vw, 3.75rem)` | Vazirmatn/Noto with `letter-spacing: 0` for fa/ar; cap section heads at 3.75rem |
| RTL discipline | Logical properties; Latin islands for handles, emails, dimensions | `padding-inline`, `inset-inline-start`, `ms/ps` | Persian digits for customer prices, tabular Latin digits in finance; mirror chevrons |
| Accessibility | 44px targets, `min-h-11` links, stable `sr-only` sentence for rotating text | `tap-target`, `sr-only` | `h1` inside `main`; no radiogroup-for-scroll |

### Adoption checklist

- [ ] Define `--tile-*` from one `oklch(L C H)` recipe and prove contrast for every hue.
- [ ] Replace the hero's fake caret with a real placeholder and a visible disabled reason.
- [ ] Implement the carousel gutter formula with `100dvw` + `overflow-x: clip`.
- [ ] Use tabs (or anchors) with `aria-controls` for the sticky feature rail.
- [ ] Add `prefers-reduced-motion` blocks for every loop, including marquees and floats.
- [ ] Keep one radius per surface class; do not ship seven.
- [ ] Move every page `h1` inside `main` and verify landmarks in all four locales.
- [ ] Screen-read the plan matrix: three states must be announced, not only coloured.

## Source notes

- Selectors, clamps, keyframes and token values are quoted from `9e78b1fd6d68961f.css` (landing utilities, reveal,
  marquee, radar, claim form) and `e809ac6e793e23a5.css` (`:root` tokens, font faces, `.tap-target`, Tailwind theme
  values). DOM structure, ARIA attributes, copy and component classes come from the two fetched pages.
- Prices, plan names and promotional terms are quoted only to explain mechanics; they are not inputs to our own pricing
  or copy.
- No analytics, conversion rate, customer count or performance metric is claimed here. The only instrumentation
  referenced is the `cta_signup_click` event name and `placement` prop visible in the shipped RSC payload.
