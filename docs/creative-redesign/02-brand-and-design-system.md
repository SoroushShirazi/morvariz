# MORVARIZ CASE ROOM — Brand & Design System (Agent 02/20, Brand Strategist)

Scope: brand positioning, colour verdict, exact palette, contrast evidence, logo rules,
logo-free identity, and the volume-accent system for the Case Room redesign.
This file is a specification for the v2 renderer/layout agents; it edits no shared file.

Sources read (read-only, cited inline as `[file §/line]`):

- `docs/creative-redesign/EXECUTION-PLAN.md` — freeze rules, agent ownership, 1080×1350 canvas.
- `artifacts/instagram/report/BRAND-SYSTEM.md` — canonical marketing palette (§1), logo/wordmark (§5), voice (§6).
- `frontend/src/index.css` — product tokens (`:root` lines 596–630), marketing tokens (`.marketing` lines 1273–1313), sepia theme (lines 810–824), status rule (lines 1205–1211).
- `Morvariz-Content-Studio/00-Brand-System/templates/case-room-zine-style.cjs` — current zine paper/ink/accent usage (lines 20–25, 45, 187).
- `Morvariz-Content-Studio/00-Brand-System/templates/compose-case-room.cjs` — base themes (lines 58–62), volume table (lines 878–882), `ICON` path, frame/folio (lines 579–589).
- `Morvariz-Content-Studio/00-Brand-System/templates/case-room-data.cjs` + `case-room-data-extra.cjs` — per-episode legacy accents.
- `Morvariz-Content-Studio/05-Audits/case-room-redesign/font-system.md` — FINAL type pairing (Estedad/Shabnam/Manrope); typography itself is Agent 03's owned output.
- `frontend/public/icons/` — `icon-192.png`, `icon-512.png`, `maskable-192.png`, `maskable-512.png`, `apple-touch-icon.png` (mark inspected visually, §5 below).

Contrast ratios in §4 were computed locally (WCAG 2.x relative-luminance formula, Node script,
session date 2026-12-27) from the exact HEX values quoted. No downloads, no invented brand facts:
every HEX below already exists in a repo file above, except where a row is explicitly marked *(v2 rule)*.

---

## 1. Positioning — a serious dental-lab technology brand

Morvariz is positioned in the repo's own documents as a **dental lab operating system / technology
product**, not as a craft journal:

- BRAND-SYSTEM template A footer: `MORVARIZ · DENTAL LAB OPERATING SYSTEM`; template B footer:
  `MORVARIZ · LIVE PRODUCT CAPTURE` `[BRAND-SYSTEM.md §7]`. Product screenshots in marketing posts
  are "the real running app" with authenticity rules (no fake metrics, no beautified UI) `[§4]`.
- Voice rules `[BRAND-SYSTEM.md §6]`: short declarative headlines, one idea per post, concrete nouns
  over abstractions, admitted limits ("one warning remains", "demo data"), no exclamation marks,
  no "revolutionary", no "AI magic", no emoji in the visual.
- The product UI itself is a "Clinical Blue identity: cool porcelain workspace + deep navy studio"
  `[frontend/src/index.css:1]`, with explicit contrast engineering (e.g. `--ink-3` darkened so tinted
  cards clear 4.5:1, lines 606–609).

**Positioning statement for Case Room v2** (derived from the above, not new claims):
Morvariz = the serious record-keeping layer of the dental laboratory — intake, design, production,
quality, delivery, finance on one case file. Case Room episodes are *evidence dossiers*: a stated
problem, a real surface or schematic diagram, a verdict, and an honest limit. Visual register must
read **clinical-editorial** (porcelain, midnight, teal, ruled ledgers) with the zine's paper texture
kept only as controlled "case paper" stock — never as the dominant brand field.

What this positioning forbids (already forbidden by repo rules, restated for v2):

- No fabricated capabilities, metrics, testimonials, or competitor "before" screenshots
  `[BRAND-SYSTEM.md §4, §7D; EXECUTION-PLAN freeze rules]`.
- No fake browser chrome, fake cursor/tooltip/chart on product captures `[BRAND-SYSTEM.md §4]`.
- No exclamation-mark hype voice `[BRAND-SYSTEM.md §6]`.

## 2. Verdict on the current beige / orange / teal — **REFINE**

| Colour family | Current state (evidence) | Verdict | v2 role |
|---|---|---|---|
| **Beige paper** | Zine slide ground `#F3EBDD`, card stock `#FBF5EA`, ink `#1A1713` `[case-room-zine-style.cjs:20-25]`. Base (pre-zine) renderer already had a bone theme `#EFE5D4`/`#10151A` `[compose-case-room.cjs:62]`. | **REFINE — retain as restricted stock, demote as brand field** | `#FBF5EA` survives only as evidence-sheet / bench-card / ledger stock inside porcelain or midnight slides. It must not be the cover or default slide ground: beige-everywhere reads craft-zine/fanzine and collides with the product's porcelain identity. The app's sepia theme (`#f4eee1` etc., `index.css:810-824`) is an optional user theme, not the brand lead — do not promote it. |
| **Orange** | Volume 1 accent `#E4491F` `[compose-case-room.cjs:879]`; older episode data used brighter `#FF5B2E` `[case-room-data.cjs:13]`. Used everywhere as `--acc`: stamps, verdicts, broken nodes, full-bleed scene/bench grounds `[case-room-zine-style.cjs:22,25]`. | **DEMOTE — volume chapter colour only** | Orange becomes Vol.1's chapter tab and single focal accent (stamp, verdict band, broken node). It never leads covers, never sets body copy, and its solid fill never carries body text (3.61:1, §4). Brand-level attention on dark fields is taken over by cyan `#5EEAD4`. |
| **Teal** | Present in every system layer: marketing `--m-teal #007477` / `--m-teal-deep #0D4E51` `[index.css:1276-1277]`; BRAND-SYSTEM "Quality / trust posts" canvas `[§1]`; product clinical teal `#0E7C74` `[index.css:616]`; base `teal` slide theme `[compose-case-room.cjs:59]`; Vol.2 accent `#0E6B63` `[compose:880]`. | **RETAIN + PROMOTE to brand secondary** | Teal is the trust/quality secondary colour of the whole series: eyebrows, diagram structure, quality/verdict slides. Vol.2's deeper `#0E6B63` remains its chapter colour (§7). |

Why not RETAIN as-is: the zine layer inverted the repo's own hierarchy — beige became the default
ground and orange the default signal, while midnight/teal (the colours of the app icon field, the
marketing surface, and BRAND-SYSTEM) were pushed out. Why not REPLACE outright: the beige paper +
volume chapter colours are the series' existing recognisable memory (18 episodes shipped); §6 keeps
that memory in subordinate roles so v2 is a correction, not a rebrand.

Consistency debt found while auditing (for main-agent integration, not fixed here):
episode data accents drift between files — `case-room-data.cjs` uses `#FF5B2E` / `#7FE0D4` / `#F2B35C`
(lines 13, 136, 260), while `case-room-data-extra.cjs` already uses the renderer `VOLUMES` values
`#E4491F` / `#0E6B63` / `#C8891B`. The renderer overrides data via `ep._vol = VOLUMES[…]` with
`ep.accent` only as fallback `[compose-case-room.cjs:580, 886]`. v2 must delete the legacy data
accents so one source (`VOLUMES`) owns chapter colour.

## 3. Canonical palette (exact HEX) and usage rules

All HEX values below are taken verbatim from the cited repo files. "v2 rule" rows are new
*restrictions* on existing values, not new colours.

### 3.1 Brand fields

| Token | HEX | Source | Usage rule |
|---|---|---|---|
| Midnight (primary field) | `#081226` | `[BRAND-SYSTEM §1; index.css --m-night:1288]` | Covers, hero/poster slides, closing band. Full-bleed dark field. Never a text colour on light. |
| Midnight 2 (secondary dark) | `#0D2140` | `[BRAND-SYSTEM §1; index.css:1289]` | Gradient end / panel field on midnight slides only. |
| Deep Teal (secondary) | `#0D4E51` | `[BRAND-SYSTEM §1; index.css --m-teal-deep:1277]` | Quality/trust slides, diagram structure colour, solid field with white/cyan text. |
| Teal (eyebrow/link accent) | `#007477` | `[BRAND-SYSTEM §1; index.css:1276]` | Eyebrows, kickers, small labels, rules on light grounds (5.23–5.58:1, §4). On midnight use Cyan instead (Teal on Midnight is 3.35:1 — large only). |
| Cyan (dark-field accent) | `#5EEAD4` | `[BRAND-SYSTEM §1; index.css --m-cyan:1293]` | Accent text/rules/highlights **on Midnight/Deep Teal only** (12.62:1 / 6.38:1). Forbidden on light grounds (1.39–1.48:1, §4). Decorative rules may use it on dark; body copy on dark uses Night Body. |
| Cyan Deep | `#0EA5A4` | `[index.css --m-cyan-deep:1294]` | Secondary dark-field accent (diagram highlights, focus glow). 6.17:1 on Midnight. |

### 3.2 Backgrounds (light system)

| Token | HEX | Source | Usage rule |
|---|---|---|---|
| Porcelain (default light canvas) | `#F6F8F7` | `[BRAND-SYSTEM §1; index.css --m-cream:1282]` | Default interior slide ground in v2. Replaces beige as the everyday field. |
| Paper (card white) | `#FFFFFF` | `[BRAND-SYSTEM §1; index.css --m-paper:1281]` | Screenshot/evidence cards. Keep ≥80px gap between headline and card `[BRAND-SYSTEM §3]`. |
| Case Paper (restricted stock) | `#FBF5EA` | `[case-room-zine-style.cjs:20]` | Evidence sheets, bench cards, ledger interiors **only**, always bordered by Ink. Never a full slide ground in v2. |
| Zine Ground (legacy) | `#F3EBDD` | `[case-room-zine-style.cjs:21]` | Legacy slide tint. Retire as slide ground; may remain as a thin chapter-paper band if Agent 10 keeps the paper metaphor. Text on it must use Ink/Body below. |
| Panel tint (light) | `#EEF3FA` | `[index.css --surface-tint:602]` | Diagram plot panels / tinted cards inside screenshots. With Ink-2/Ink-3 text it holds AA per the repo's own note `[index.css:606-609]`. |

### 3.3 Text

| Token | HEX | Source | Usage rule |
|---|---|---|---|
| Ink (headlines on light) | `#0A0A0A` | `[BRAND-SYSTEM §1; index.css --m-ink:1274]` | Headlines/body on Porcelain/Paper/Case Paper. |
| Body (copy on light) | `#404D4D` | `[BRAND-SYSTEM §1; index.css --m-body:1275]` | Body copy on light grounds (8.25–8.80:1). |
| Muted on light | `#5B6B7C` (`--ink-2`) / `#5A6A7B` (`--ink-3`) | `[index.css:605,609]` | Secondary labels/footers on white-family grounds (5.47:1 / 5.55:1). Do not use below 19px equivalents (font-system floor). |
| Paper Ink / Paper Muted | `#1A1713` / `#5C5448` (alt `#6B6254`) | `[case-room-zine-style.cjs:20-21]` | Text **inside Case Paper stock only** (16.46:1 / 6.87:1 on `#FBF5EA`). `#6B6254` on Zine Ground is 5.07:1 — labels only. |
| Night Ink (headlines on dark) | `#EEF4FF` | `[index.css --m-night-ink:1290]` | Headlines on Midnight (16.91:1). |
| Night Body (copy on dark) | `#B9C7E2` | `[BRAND-SYSTEM §1; index.css:1291]` | Body on Midnight/Midnight 2 (10.96:1 / 9.42:1); on Deep Teal 5.54:1. |
| Cream on Ink (poster slides) | `#F4EDDF` on `#171512` | `[case-room-zine-style.cjs:23]` | Cost/closing poster slides only (15.64:1). Muted companion `#BDB2A2` = 8.72:1 on `#171512`. |

### 3.4 Neutrals & diagram colour

| Token | HEX | Source | Usage rule |
|---|---|---|---|
| Line (hairline) | `#E2E9E8` | `[BRAND-SYSTEM §1; index.css --m-line:1283]` | Hairlines only — 1.15:1 vs Porcelain, i.e. **never** text or a meaningful boundary alone; pair with Ink borders where meaning matters (evidence sheets, bench cards). |
| Diagram ink (light grounds) | `#0A0A0A` strokes + `#0D4E51` structure + `#007477` labels | §3.1/3.3 | Schematic diagrams: Ink outlines, Deep Teal structure, Teal labels. Exactly one focal node may take the volume accent (§7). Diagrams must be labelled schematic, never presented as live screenshots `[BRAND-SYSTEM §7E]`. |
| Diagram ink (dark grounds) | `#EEF4FF` strokes + `#5EEAD4`/`#0EA5A4` highlights | §3.1 | On Midnight/Deep Teal diagrams. Cyan highlights are decorative/focal only; any text label uses Night Ink/Body. |

### 3.5 Status colours (diagram + screenshot semantics only)

From product semantics `[BRAND-SYSTEM §1]` = app tokens `[index.css:612-627]`. Rule from the repo:
"color + weight, never color alone" `[index.css:1205]`; marketing must not use these as decoration `[BRAND-SYSTEM §1]`.
In Case Room diagrams they may appear **only with a text label** (and, where the renderer supports it, an icon/word).

| Status | HEX (text on white) | Soft tint | Pairing (computed, §4) |
|---|---|---|---|
| Pass / OK | `#177245` | `#E2F2E8` | 5.95:1 on white, 5.13:1 on tint |
| Warning | `#95570F` | `#F9ECD6` | 5.76:1 on white, 4.93:1 on tint |
| Error | `#B03240` | `#F9E3E6` | 6.22:1 on white, 5.08:1 on tint |
| Action / Info | `#1D52DE` | `#E3ECFD` | 6.34:1 on white, 5.34:1 on tint |
| Clinical teal (in-product) | `#0E7C74` | — | 5.06:1 on white; screenshots only |

On Case Paper the same status HEXes still pass body (5.30–5.84:1, §4), so labelled status chips may
sit on evidence sheets. Status colour must never be the volume accent's job and vice-versa:
a broken/wrong node is Ink + volume accent + label, not status red, unless it literally reports a product state.

### 3.6 Proportion rule (v2 rule)

Per slide, approximate field budget: **~60% Porcelain/Paper** (interiors), **~25% Midnight or Deep Teal**
(cover, scene, cost, close), **~10% Case Paper stock** (evidence/bench interiors), **≤5% volume accent**
(stamp, verdict, focal node, chapter tab). Accent is a signal, not a ground — with the single
exception of Vol.2/Vol.3 scene floods constrained in §7.3.

## 4. Contrast evidence (computed)

Method: WCAG relative luminance `L = 0.2126R + 0.7152G + 0.0722B` (sRGB-linearised),
ratio `(L1+0.05)/(L2+0.05)`. Thresholds applied as **v2 rule**: body/label/kicker text ≥ **4.5:1**;
display text (≥40px on the 1080 canvas, or poster words) ≥ **3:1**. Everything ≤28px regular must
meet 4.5:1 regardless of bold.

### 4.1 Core pairs — all PASS at body size

| Foreground on Background | Ratio | Verdict |
|---|---|---|
| Ink `#0A0A0A` on Porcelain `#F6F8F7` | 18.56:1 | PASS body |
| Body `#404D4D` on Porcelain / on Paper `#FFFFFF` | 8.25:1 / 8.80:1 | PASS body |
| Teal `#007477` on Porcelain / on Paper | 5.23:1 / 5.58:1 | PASS body (eyebrows/labels) |
| Deep Teal `#0D4E51` on Porcelain | 8.85:1 | PASS body |
| Night Ink `#EEF4FF` on Midnight `#081226` | 16.91:1 | PASS body |
| Night Body `#B9C7E2` on Midnight / on Midnight 2 `#0D2140` / on Deep Teal | 10.96:1 / 9.42:1 / 5.54:1 | PASS body |
| Cyan `#5EEAD4` on Midnight / on Deep Teal | 12.62:1 / 6.38:1 | PASS body (dark fields only) |
| Cyan Deep `#0EA5A4` on Midnight | 6.17:1 | PASS body |
| White `#FFFFFF` on Deep Teal / on Teal | 9.44:1 / 5.58:1 | PASS body |
| Paper Ink `#1A1713` on Case Paper `#FBF5EA` / on Zine Ground `#F3EBDD` | 16.46:1 / 15.09:1 | PASS body |
| Paper Muted `#5C5448` on Case Paper | 6.87:1 | PASS body |
| Zine Muted `#6B6254` on Zine Ground / on Case Paper / on Porcelain | 5.07:1 / 5.53:1 / 5.62:1 | PASS body (labels) |
| Cream `#F4EDDF` on Ink ground `#171512`; muted `#BDB2A2` on `#171512` | 15.64:1 / 8.72:1 | PASS body |
| Status on white: Pass / Warn / Err / Action / Clinical | 5.95 / 5.76 / 6.22 / 6.34 / 5.06 :1 | PASS body (with labels) |
| Status on soft tints: Pass/Warn/Err/Action | 5.13 / 4.93 / 5.08 / 5.34 :1 | PASS body (with labels) |
| Status on Case Paper: Pass / Warn / Err / Action | 5.48 / 5.30 / 5.73 / 5.84 :1 | PASS body (with labels) |

### 4.2 Restricted pairs — permitted only as stated

| Pair | Ratio | Permitted use |
|---|---|---|
| Vol.1 solid `#E4491F` with cream fg `#FBF3E4` | **3.61:1** | Display/poster text only (≥40px). Body copy on Vol.1 solid is forbidden. |
| Vol.1 solid `#E4491F` with white `#FFFFFF` | **3.98:1** | Display only. |
| Vol.1 solid `#E4491F` with Ink `#1A1713` | **4.48:1** | Display only (just under 4.5 — do not round up to "body"). |
| Teal `#007477` on Midnight `#081226` | **3.35:1** | Large display only; eyebrows on dark must be Cyan. |
| Vol.2 on-dark `#2FA89B` on Deep Teal `#0D4E51` | **3.23:1** | Large/focal only; body on Deep Teal uses Night Body or `#D7F0F1` (7.92:1). |
| Line `#E2E9E8` vs Porcelain | **1.15:1** | Hairline decoration only; never conveys meaning alone. |

### 4.3 Forbidden pairs (computed failures — must not ship)

| Pair | Ratio | Why it matters |
|---|---|---|
| Cyan `#5EEAD4` on Porcelain / on Paper | **1.39:1 / 1.48:1** | Cyan is invisible as text on light. Dark fields only. |
| Vol.3 solid `#C8891B` with cream fg `#FBF3E4` | **2.70:1** | Vol.3 fills must use dark fg `#1B1712` (5.99:1). The current `VOLUMES` table already does this `[compose:881]` — keep it. |

## 5. Logo usage rules

The mark is the official PWA icon: white molar + white dot on a blue radial-gradient rounded-square
field, inspected in `frontend/public/icons/icon-192.png` and `icon-512.png` (identical artwork,
512 is the higher-resolution rendering of the same mark). Renderer already points at it:
`ICON = …/frontend/public/icons/icon-192.png` `[compose-case-room.cjs]`. BRAND-SYSTEM §5 is normative:
"use the actual PWA icon", minimum 40px on a 1080 canvas, never recolour, never invent a new logo.

Rules for v2:

1. **Use the file as-is.** Place `icon-192.png` (masthead/small placements) or `icon-512.png`
   (placements rendered above ~96px, covers) as a plain `<img>`. Preserve aspect ratio exactly;
   never recolour, grayscale, outline, shadow, stretch, or re-crop into a circle/badge.
   - **Current violations to remove at integration:** zine masthead applies
     `filter:grayscale(1) contrast(1.2)` + `border-radius:50%` at 24px
     `[case-room-zine-style.cjs:45]`, and the Morvariz-record slide repeats grayscale+circle at 26px
     `[case-room-zine-style.cjs:187]`. The base renderer rounds 7px at 28px `[compose:68]` — a small
     radius matching the icon's own rounded field is acceptable; a circle crop is not.
2. **Minimum size 40px** (mark width) on the 1080×1350 canvas `[BRAND-SYSTEM §5]`. Both current
   mastheads (24px zine, 28px base) are **below minimum** — v2 mastheads must render the mark at
   ≥40px, or drop the mark from the masthead entirely and rely on the wordmark + §6 identity.
   Never render below 40px to "fit" a rail.
3. **Clear space (v2 rule):** keep ≥25% of mark width empty on all four sides (50% preferred);
   nothing (type, rules, tape, halftone, screenshot edges) enters that zone. On dark fields the
   icon's own blue field provides separation — still keep the clear space.
4. **Placement:** top rail next to the wordmark only (existing lockup `[compose:583]`). Never on a
   busy screenshot area, never centred as a hero emblem, never repeated as a pattern/watermark.
   Decorative-only in alt terms: adjacent `MORVARIZ` text carries the name, so `alt=""` (current
   behaviour, `[compose:583]`) is correct — do not give the mark a competing text alternative.
5. **Wordmark:** `MORVARIZ` in Manrope 800, uppercase, tracking `−0.02em` `[BRAND-SYSTEM §5]`.
   The zine masthead's `0.08em` tracking `[case-room-zine-style.cjs:44]` belongs to the Latin
   masthead furniture (`CASE ROOM × MORVARIZ`), not the wordmark; v2 must not widen the wordmark
   itself. Persian text is never tracked (zero letter-spacing) `[BRAND-SYSTEM §2; font-system.md]`.
6. **Never fabricate a logo.** Renderer tooth SVGs, bench icons, and ghost letters are diagram/poster
   artwork — they must never be presented as the Morvariz logo, placed in the masthead lockup, or
   recoloured to imitate the icon. No traced/redrawn molar, in any colourway, is permitted.

## 6. Recognisable without the logo

A v2 slide must read as Morvariz Case Room with the mark removed. The identity carriers
(all already present in the current frame `[compose:582-588]` and zine layer) are:

1. **Folio system:** Latin masthead `MORVARIZ × CASE ROOM` (Manrope, LTR-isolated) opposite the
   Persian case-tag `دفتر {volume} ● پروندهٔ {CR-###}`; footer folio
   `{page} / {10}` in Persian digits + honestly-labelled data note (`دادهٔ نمایشی · سناریوی ساختگی`)
   + Latin series code. Digit rules per `font-system.md` (Persian digits in prose, Latin only for
   copy-paste identifiers, never mixed in one number).
2. **Field rhythm:** Midnight cover → Porcelain interiors → Ink cost/close posters, with Deep Teal
   reserved for quality/verdict slides. This midnight/porcelain skeleton is the BRAND-SYSTEM
   template rhythm `[§7A/B]` and the app's "deep navy studio + porcelain workspace" `[index.css:1]`.
3. **Case-paper evidence sheet:** Ink-bordered sheet on Porcelain/Midnight, dashed ledger rules,
   hard offset shadow in Deep Teal or the volume accent (≤5% field budget, §3.6). Zine devices
   (tape, rotation, halftone) survive only as subordinate texture on this stock — never on covers
   or over the logo clear space.
4. **Eyebrow device:** short Teal (light) / Cyan (dark) bar + Persian kicker at zero tracking,
   one idea per slide `[BRAND-SYSTEM §6]`. Type pairing itself (Estedad display / Shabnam body /
   Manrope Latin) is owned by Agent 03 `[font-system.md FINAL]` — colour must not fight it:
   display Ink/Night Ink, body Body/Night Body, labels Teal/Muted.
5. **Chapter signal:** the volume accent as a small, consistent tab/stamp/rule (§7) — recognisable
   as "which دفتر" even at thumbnail size, without ever becoming the slide ground (except §7.3).

Test (v2 rule): crop the top-left 120×120px of any slide; if a viewer cannot still name the series
from folio + field colour + chapter tab, the slide fails brand QA (Agent 16/18 to verify).

## 7. Volume accent system (retained, constrained)

Source of truth in the renderer `[compose-case-room.cjs:878-882]` (6 episodes per volume):

| Volume | Accent (solid) | fg on solid | Text variant (on paper) | On-dark variant | Computed checks |
|---|---|---|---|---|---|
| Vol.1 اول (CR-001–006) | `#E4491F` | `#FBF3E4` | `#A62B0C` | `#E4491F` | Solid+fg **3.61:1 display only**; text on Case Paper 6.51:1, on Zine Ground 5.97:1 PASS body; on-dark on `#171512` 4.57:1 PASS body |
| Vol.2 دوم (CR-007–012) | `#0E6B63` | `#FBF3E4` | `#0B4F48` | `#2FA89B` | Solid+fg **5.77:1 PASS body**; text on Case Paper 8.69:1 PASS; on-dark on `#171512` 6.24:1 PASS (on Deep Teal only 3.23:1 — display only) |
| Vol.3 سوم (CR-013–018) | `#C8891B` | `#1B1712` (dark — mandatory) | `#7A4D0B` | `#C8891B` | Solid+dark fg **5.99:1 PASS body**; solid+cream 2.70:1 FORBIDDEN; text on Case Paper 6.69:1 PASS; on-dark on `#171512` 6.12:1 PASS |

### 7.1 Permitted jobs (any volume)

Chapter tab in the case-tag, stamp fill, verdict band, cost rule, single broken/focal diagram node,
ledger time/dot accents — i.e. the current `--acc` jobs `[case-room-zine-style.cjs:54-60]`, capped
by the §3.6 field budget. Body/label text in accent colour must use the **text variant** on light
grounds, never the solid.

### 7.2 Forbidden jobs

- Accent as body-text colour on its own solid (Vol.1, §4.2), or Vol.3 solid with cream text (§4.3).
- Accent floods on covers/posters (covers are Midnight; posters are Ink `#171512`).
- Mixing volume accents within one episode, or using status colours as chapter colours (§3.5).
- The legacy data accents `#FF5B2E` / `#7FE0D4` / `#F2B35C` `[case-room-data.cjs]` — superseded by
  `VOLUMES`; main agent to remove at integration (§2 debt note).

### 7.3 Full-bleed accent grounds (scene/bench slides)

Current zine floods `.z-scene`/`.z-bench` with `var(--acc)` `[case-room-zine-style.cjs:22,25]`.
Under v2 this is permitted **only** as: Vol.2 solid `#0E6B63` + cream fg (5.77:1 PASS), or Vol.3
solid `#C8891B` + dark fg `#1B1712` (5.99:1 PASS), with all small text switched to fg/muted-safe
pairs computed above. Vol.1 floods (`#E4491F`) are permitted only where every text element is
display-sized (≥40px) — otherwise the scene ground becomes Deep Teal/Midnight with Vol.1 as the
focal accent. Bench cards always sit on Case Paper with Ink text (§3.2), whatever the slide ground.

## 8. Handoff notes for integration (main agent + Agents 08/10/15/16)

1. Remove logo grayscale/circle treatments and raise masthead mark to ≥40px or drop it (§5.1–5.2).
2. Delete legacy per-episode accents in `case-room-data.cjs`; renderer `VOLUMES` is sole owner (§2, §7.2).
3. Replace default light ground `#F3EBDD` with Porcelain `#F6F8F7`; confine `#FBF5EA` to evidence/bench stock (§3.2).
4. Enforce §4 forbidden pairs in QA script (Agent 15): Cyan-on-light, Vol.3-cream, Vol.1-solid body text.
5. Wordmark tracking `−0.02em` vs masthead furniture tracking — keep distinct (§5.5).
6. No HEX in this spec requires new brand facts; any future token change must re-run the §4 computation before shipping.
