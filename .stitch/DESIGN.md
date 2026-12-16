# Morvariz — Design System

> **Source of truth for every AI design agent.**
> Read this file before generating, editing, or converting any screen for
> Morvariz. Code tokens live in `frontend/src/index.css`; this document is
> the semantic layer Google Stitch can reason about.
>
> Product: a dental-laboratory operating system that runs a case from intake to
> delivery on one auditable record. Product voice: calm, clinical, precise,
> accountable. It never invents data, certifications, or availability.

---

## 1. Atmosphere

Morvariz is **clinical calm with editorial confidence** — not a generic
SaaS dashboard.

- The operational workspace is a cool, porcelain workplace: white surfaces,
  pale blue-gray wells, deep ink text, navy navigation, and a restrained blue
  accent. It should feel like a well-lit laboratory bench and a trustworthy
  ledger at the same time.
- Public marketing pages are warmer and more editorial: a porcelain/cream paper
  surface, deep teal ink, and a full-bleed midnight studio stage reserved for
  the hero, the 3D viewer, and security. Cyan is a material accent, not a
  decorative gradient.
- Density is **balanced** (4–6/10): generous enough for clinical reading, tight
  enough for real queues, tables, and side-by-side panels.
- Every screen must show a real state: draft, loading, empty, blocked, error,
  permission-denied, or success. Decorative statistics are forbidden.

**Design keywords:** clinical, porcelain, deep teal, midnight laboratory,
auditable, precise, quiet confidence, dental anatomy, mesh geometry,
measurement, RTL-first, professional.

---

## 2. Color

### 2.1 Operational app (light theme — default)

| Token | Value | Semantic use |
| --- | --- | --- |
| `--bg` | `#f2f5f9` | app canvas / cool porcelain |
| `--bg-deep` | `#e3e9f1` | recessed wells, table rails |
| `--surface` | `#ffffff` | cards, forms, sheets |
| `--surface-elevated` | `#ffffff` | dialogs and popovers |
| `--surface-tint` | `#eef3fa` | selected rows, soft headers |
| `--surface-2` | `#e4ecfa` | hover of tinted rows |
| `--ink` | `#141b18` | primary text |
| `--ink-2` | `#5b6b7c` | secondary text |
| `--ink-3` | `#5f6f81` | muted metadata |
| `--border` | `#dce3ec` | default hairlines |
| `--border-strong` | `#b4cbde` | emphasized outlines / focus support |
| `--accent` | `#1d52de` | primary action, active navigation |
| `--accent-ink` | `#164bd8` | accent text on light |
| `--accent-soft` | `#e3ecfd` | selected background |
| `--accent-2` | `#0e7c74` | clinical teal secondary |
| `--ok` / `--ok-soft` | `#177245` / `#e2f2e8` | pass, delivered, settled |
| `--warn` / `--warn-soft` | `#95570f` / `#f9ecd6` | due soon, partial, attention |
| `--err` / `--err-soft` | `#b03240` / `#f9e3e6` | rejected, failed, destructive |
| `--craft` / `--craft-soft` | `#8a5a0d` / `#f7ecd4` | craft / material cues |
| `--info` / `--info-soft` | `#2764b6` / `#e3ecfd` | neutral information |

**Navigation shell (constant in both themes):**

| Token | Value | Use |
| --- | --- | --- |
| `--side-bg` | `#0d1a30` | sidebar |
| `--side-bg-deep` | `#0a1425` | sidebar footer / rail |
| `--side-ink` | `#e9eff7` | sidebar primary text |
| `--side-faint` | `#93a7c2` | sidebar section labels |
| `--side-line` | `rgb(255 255 255 / 0.09)` | sidebar dividers |
| `--side-hover` | `rgb(255 255 255 / 0.06)` | sidebar hover |
| `--side-active` | `rgb(255 255 255 / 0.10)` | sidebar active |

### 2.2 Dark operational theme

Dark mode is a **deep navy-graphite studio**, not pure black. Keep semantic
colors (ok/warn/err) recognizable; do not simply invert the light palette.
Surfaces step from `#0c1220` upward, borders from translucent white, text from
a cool off-white. The navy sidebar remains the same identity.

### 2.3 Marketing surface (`.marketing`)

| Token | Value | Use |
| --- | --- | --- |
| `--m-ink` | `#0a0a0a` | editorial ink |
| `--m-body` | `#404d4d` | body copy |
| `--m-teal` | `#007477` | primary teal action / links |
| `--m-teal-deep` | `#0d4e51` | hover, emphasis |
| `--m-teal-darker` | `#083b3d` | security band |
| `--m-teal-soft` | `#d7f0f1` | tinted cards |
| `--m-teal-mid` | `#77c8cc` | hairlines, ticks |
| `--m-paper` | `#ffffff` | paper sheet |
| `--m-cream` | `#f6f8f7` | alternating editorial band |
| `--m-line` | `#e2e9e8` | light rules |
| `--m-night` | `#081226` | midnight stage |
| `--m-night-2` | `#0d2140` | midnight secondary |
| `--m-night-ink` | `#eef4ff` | text on midnight |
| `--m-night-body` | `#b9c7e2` | body on midnight |
| `--m-night-line` | `rgb(148 197 255 / 0.16)` | midnight rules |
| `--m-cyan` | `#5eead4` | luminous studio accent |
| `--m-cyan-deep` | `#0ea5a4` | cyan hover / graphics |
| `--m-cyan-soft` | `rgb(94 234 212 / 0.12)` | cyan tint |

**Sign-in gateway (public, theme-independent):** the auth frame reuses the
marketing midnight/teal voice on a porcelain page. Its stage tokens live in the
root block so a dark-mode session signs out into the same identity:

| Token | Value | Use |
| --- | --- | --- |
| `--auth-stage-ink` | `#eef4ff` | stage headline / brand |
| `--auth-stage-body` | `#b7c7e1` | stage body and trail copy |
| `--auth-stage-line` | `rgb(148 197 255 / 0.16)` | stage rules and connectors |
| `--auth-teal` | `#5eead4` | numbered trail, calibration marks |
| `--auth-teal-deep` | `#0ea5a4` | teal hairlines on light surfaces |

The form card keeps app tokens (`--surface`, `--ink`, `--accent`), because
sign-in is an operational action gateway. The stage is always midnight; the
page and card follow the active theme.

**Color rules**

1. Never introduce a new brand hue. Teal/cyan belong to the material/studio
   world; blue belongs to operational actions.
2. Gradients are allowed only as atmosphere (midnight stage, subtle light pool).
   Never use purple-pink “AI” gradients.
3. Text on tinted surfaces uses the darker semantic ink, never pure black.
4. Status color is paired with a label or icon, never color alone.
5. Contrast targets: 4.5:1 for body text, 3:1 for large text and controls.

---

## 3. Typography

### Families

| Language / role | Family | Notes |
| --- | --- | --- |
| Persian UI | **Vazirmatn** | 400/500/700; local WOFF2 |
| Arabic UI | **Noto Sans Arabic** | 400/700; local WOFF2 |
| English / German UI | **Inter** | 400/600/700 |
| Marketing display | **Manrope** | 400/500/600/700/800 |
| Code / dimensions | **Cascadia Mono**, Consolas | tabular numerals, LTR |

Font stacks:

```css
--font-sans: "Vazirmatn", "Segoe UI", Tahoma, Arial, sans-serif;
--font-ar: "Noto Sans Arabic", "Vazirmatn", "Segoe UI", Tahoma, Arial, sans-serif;
--font-latin: "Inter", "Segoe UI", system-ui, Arial, sans-serif;
--font-mono: "Cascadia Mono", Consolas, monospace;
```

### Scale

| Role | Size / line-height | Weight | Rules |
| --- | --- | --- | --- |
| Display H1 (marketing) | 2.7–4rem / 1.03–1.25 | 800 | Manrope for Latin; Vazirmatn/Noto for fa/ar |
| Section H2 | 1.85–2.8rem / 1.15 | 800 | tight Latin tracking only |
| Page title (app) | 1.6–2rem / 1.2 | 700 | clear, not decorative |
| Card title | 0.98–1.2rem / 1.35 | 700 | sentence case |
| Body | 0.9–1rem / 1.65–1.8 | 400 | max 68ch for reading |
| Metadata | 0.72–0.82rem / 1.45 | 600 | tabular numerals where numeric |
| Micro label | 0.62–0.7rem / 1.3 | 700 | sentence case, not tracked ALL-CAPS in fa/ar |

**Non-negotiable RTL typography:** never apply letter-spacing to Persian or
Arabic. `html[lang="fa"]` and `html[lang="ar"]` set `letter-spacing: 0` and a
roomier display line-height (1.25). Use logical properties (`ms-*`, `me-*`,
`ps-*`, `pe-*`, `start-*`, `end-*`) — never physical `left/right` for layout.

---

## 4. Space, radius, elevation, layering

```css
--sp-1: 0.25rem;  --sp-2: 0.5rem;  --sp-3: 0.75rem;
--sp-4: 1rem;     --sp-6: 1.5rem;  --sp-8: 2rem;  --sp-12: 3rem;

--r-sm: 0.4375rem; --r-md: 0.75rem; --r-lg: 1.125rem; --r-pill: 999px;
--m-radius: 1.25rem; /* marketing cards */

--shadow-1: 0 1px 2px rgb(29 33 38 / 0.07);
--shadow-2: 0 10px 32px -12px rgb(29 33 38 / 0.25);

--z-base: 0; --z-sticky: 1; --z-nav: 40; --z-overlay: 40;
--z-popover: 50; --z-modal: 50; --z-toast: 60; --z-critical: 70;
```

- Use 4/8px rhythm. Card padding: 16–24px. Page gutters: 16px mobile, 24px
  tablet, 32px desktop.
- Operational cards use `--r-md`–`--r-lg`; pills only for status/filters, not
  every control.
- Marketing sections may use `--m-radius` and editorial hairlines; never give
  every block the same rounded-card treatment.
- Elevation is restrained: one hairline, one soft shadow. No neon glows.

---

## 5. Components

### Navigation

- Desktop app shell: fixed navy sidebar + compact top bar. Sidebar groups:
  workspace, dental cases, production & operations, organization, commercial.
- Public header: one static, opaque midnight bar, 64–72px tall. No scroll-driven
  resize, no blur, no layout shift. Links animate opacity only.
- Active navigation: accent tint + 2px accent indicator or solid accent, plus
  `aria-current`. Never rely on color alone.
- Mobile: full-screen sheet, large touch targets (≥44px), Escape closes, focus
  returns to the trigger.

### Buttons

- Primary: solid accent (app) or `--m-teal` / `--m-cyan` teal/cyan (marketing), white text.
- Secondary: transparent with 1.5px border; hover fills or darkens.
- Ghost: text + optional icon; used for tertiary actions.
- Danger: `--err` only for destructive actions, always with a confirmation.
- Minimum height 40px (app) / 44px (touch); visible focus ring 2–3px offset.

### Forms and inputs

- Labels above fields, sentence case, persistent (not placeholder-only).
- 44px minimum control height; 12px radius; 1px `--border`.
- Hint text below the field; error text replaces hint and includes an icon.
- Required fields are marked in text; validation is specific and actionable.
- Never use color alone to mark invalid; pair with message and `aria-invalid`.

### Tables and data grids

- Header row: pale tint, 0.72–0.8rem semibold, sticky when scrolling.
- Row height 44–52px; numeric cells tabular and end-aligned.
- Status cell: compact chip + label; no oversized badges.
- Empty state: one sentence explaining what will appear, plus the primary action.
- Bulk selection: persistent action bar, count, and clear cancel.
- On narrow viewports, transform into stacked record cards rather than
  horizontal scrolling for primary data.

### Cards and panels

- One clear hierarchy: title, supporting metadata, body, action.
- Use `Section`/`Card` patterns; avoid nested cards more than one level.
- Hairline separators instead of heavy shadows.
- Right/left padding mirrors in RTL via logical properties.

### Status and trust

- Status vocabulary is fixed: draft, submitted, accepted, in progress, blocked,
  completed, rejected, cancelled, planned, partial, live.
- Every status carries a readable label; color is secondary.
- Do not invent availability, customer counts, certifications, or ROI numbers.
- Demo content is explicitly labeled “Demo preview” / «پیش‌نمایش نمایشی».

### Dialogs, drawers, popovers

- Focus trap, Escape to close, restore focus to trigger.
- Title + short description; destructive actions require explicit confirmation.
- Drawers may be full-height on mobile; keep primary action at the thumb edge.
- Backdrop is a calm tint, not a heavy blackout.

### Loading, empty, error, permission

Every data surface is designed in five states:

1. **Loading** — skeleton with the same footprint as the final content.
2. **Empty** — explain the empty state and offer the next real action.
3. **Error** — plain-language message, retry, and a support path.
4. **Permission denied** — explain the missing scope without leaking data.
5. **Success** — confirm the state change and keep the updated data visible.

---

## 6. Motion

```css
--dur-micro: 120ms; --dur-std: 200ms; --dur-panel: 280ms;
--ease-out: cubic-bezier(0.2, 0.7, 0.3, 1);
--ease-spring: cubic-bezier(0.34, 1.3, 0.5, 1);
```

- Prefer `opacity` and `transform`; avoid animating layout, width, top/left,
  box-shadow, or background-position on scroll.
- Header and static chrome never animate on scroll. Sticky positioning only.
- One-shot entrances: 200–280ms ease-out, small 8–16px rise. No long parallax
  on operational data.
- Respect `prefers-reduced-motion`: all decorative motion becomes static.
- Perpetual micro-motion is reserved for the marketing 3D stage; never in
  tables, forms, or clinical data.

---

## 7. Accessibility

- Keyboard-first: every action reachable, visible focus ring, logical tab order.
- 44×44px minimum target on touch; 40px on desktop.
- Use semantic landmarks (`header`, `nav`, `main`, `aside`, `footer`), real
  headings, and one `h1` per page.
- Forms: label, description, error linked with `aria-describedby`.
- Charts: provide text/table equivalents; never encode meaning by color alone.
- Live regions for async status and queue changes.
- RTL: verify focus order and icons in `dir="rtl"`; mirror directional icons,
  not anatomical charts or measurements.

---

## 8. Data honesty

Morvariz is a regulated-adjacent operational product. Design must not
overclaim.

- No fabricated customer logos, counts, certifications, or success metrics.
- Status labels must reflect the real server state.
- Planned capabilities are named in prose; do not imply they ship today.
- File formats are named as capabilities, not as “integrations” with vendors.
- Every demo screen is labeled as a demo.
- Audit trails show who, when, and what; do not paraphrase away the facts.

---

## 9. Anti-patterns (reject)

- Generic AI dashboard: purple/indigo gradients, glass cards everywhere,
  floating orbs, meaningless sparklines.
- Badge soup: rows of “New / AI / Beta / Live / Planned” pills that do not
  change behavior.
- Oversized marketing metrics with no source.
- All-caps tracked labels in Persian or Arabic.
- Center-aligned long body copy.
- Icons from mixed families or emoji used as functional icons.
- Cards nested inside cards; every section in a rounded container.
- Horizontal scrolling as the primary mobile table strategy.
- Hover-only affordances; invisible focus states.
- Scroll listeners that resize or restyle the header.
- Backdrop blur on large scrolling surfaces.
- Lorem ipsum or English placeholder copy in a Persian/Arabic screen.

---

## 10. Page recipes

### Marketing landing

One thesis per screen, generous negative space, one midnight 3D stage, one
product gallery, one capability catalogue. Real software screenshots, no badge
rails. Deep teal/porcelain; midnight reserved for hero/studio/security.
Major bands stack as overlapping sheets (`.m-sheet`: rounded top
1.5rem/mobile, 2.5rem/desktop, negative margin over the previous band) instead
of hairline dividers at high-contrast boundaries: gallery over hero, studio
over tour, security over pricing, closing over FAQ. Section tags are small
teal-tint pills with a state dot, sentence case, never tracked uppercase.

### Operations dashboard

Answer “what needs attention now?” in the first viewport: open cases, overdue
work, blocked tasks, awaiting inspection, due today. Metric definitions are
visible; every number links to its filtered queue. Charts are secondary.

### Case detail

The case record is the hero: status, next action, readiness, prescription,
teeth, tasks, files, QC, invoices, shipments, history. Sticky section tabs;
never hide the next action below the fold.

### Digital studio

A dark, distraction-free viewport. Camera presets are explicit; measurements
show units and provenance; section views are labeled review-only when they are.
Sample geometry is labeled as a sample, never a patient case.

### Dentist portal

Clinic-facing, calm, and branded by the lab. Show case progress, milestones,
files, prescriptions, and delivery. No lab-internal cost or staff data.

### Sign-in gateway

One cinematic midnight-azure stage + one porcelain sheet. The stage carries
the brand, an original stylized molar specimen (glossy enamel, three roots, a
crossed light ribbon), a baked ribbon field, a 64px measurement grid, film
grain and a vignette; it is explicitly captioned as an illustration, not a
clinical model. The specimen and ribbons are local, filter-baked SVGs — no
WebGL, no runtime filters, no licensed assets — so the hero renders identically
on machines without hardware acceleration. The stage is `aria-hidden`
decoration, never the only copy for an action. The form card owns the `h1`,
keeps every auth control (password/SMS/email-code tabs, org picker, resend
confirmation) and never pushes the primary action below the fold on a 390px
phone. Method tabs use short one-line labels; the panel area keeps the tallest
method's height so switching tabs never moves the sheet. No fake metrics, no
testimonials, no badge rails, no encryption claim the install cannot support.

---

## 11. Implementation notes for agents

- Read `frontend/src/index.css` before inventing a token. If a token is missing,
  add it to the appropriate token block, not as a one-off hex value.
- React 19 + Vite + Tailwind 4. Reuse `components/ui` primitives and existing
  page patterns before creating a new component.
- All four locales must be dictionary-backed (`fa`, `en`, `ar`, `de`).
- Run `npm run verify` and `npm run build`; run the relevant Playwright spec for
  changed surfaces.
- Keep the design system in this file and in `frontend/src/index.css` in sync.
