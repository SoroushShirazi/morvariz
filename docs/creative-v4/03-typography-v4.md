# 03 — Typography V4 (Agent 03, Persian typography authority)

Canon: 1080×1350 slides, safe margins 72px sides / 60px top / 52px bottom (936px content box).
Builds on `docs/creative-redesign/03-typography-system.md` (specimen + exported-JPG evidence)
and V3 shipped QA (`docs/morvariz-creative-v3/04-DESIGN-SYSTEM.md`, `06-VISUAL-QA-REPORT.md`).
No downloads, no other files edited. Glyph verdicts below are carried from those two evidence
sets — no new specimens were rendered for V4. Where V3 changed a font without a glyph audit,
that gap is treated as *unproven*, not as approval.

## Decision (one system, frozen)

> **Persian display/editorial = Estedad · Persian body/label = Shabnam · Latin display,
> wordmark, codes and Latin numerals = Space Grotesk (Variable) · Persian digits live in the
> Persian host voice · Lalezar = restricted single-word poster/ghost only.**
> Vazirmatn, Manrope, Inter and Noto Sans Arabic carry **no slide role** in V4 (product-UI
> faces only). Masthead is **typography-only: the word `MORVARIZ` in Space Grotesk — no icon asset.**

Why restore Estedad/Shabnam over V3's Vazirmatn single-family engine: the prior audit is the
only fresh-specimen evidence on hamza float, ZWNJ width and ک ی گ پ چ ژ forms, and it found
Estedad 900 the strongest poster cut and Shabnam the best body cut in the repo. V3 dropped
them for weight-coverage convenience (its own words: "Vazirmatn covers 400–900 natively") and
never re-audited shaping at Vazirmatn 800/900 — the weights that were missing when Vazirmatn
700 tested as "emphasized UI text, not a poster cut; hamza floats like Estedad's". Single-family
convenience is an engine concern, not glyph superiority. If a future engine wants one family
back, it must first specimen Vazirmatn 800/900 for hamza/ZWNJ/digits (§2) — not assumed here.

Why Space Grotesk over Manrope for Latin (reverses the prior audit's Manrope choice): the prior
masthead was an icon lockup (`CASE ROOM × MORVARIZ`, Manrope 800 26px). V4 brand is wordmark-only,
so the Latin face must carry the brand alone — Space Grotesk is the distinctive cut, already
proven as the V3 masthead (600, .32em) across 180 shipped slides, and its Variable file covers
300–700 in one declaration. Manrope remains the product marketing face; it does not enter slides.

## 1. Font inventory (files actually inspected)

| Family | Weights / forms present | Source & license on disk | V4 usable? |
|---|---|---|---|
| **Estedad** | woff2 static: Regular 400, Medium 500, Bold 700, ExtraBold 800, Black 900 (`Morvariz-Content-Studio/00-Brand-System/fonts/estedad/`, ~79KB each) | Brand System, `OFL.txt` in folder (SIL OFL 1.1, Estedad Project 2022) | **YES — Persian display/editorial** |
| **Shabnam** | woff2 static: Regular 400 (`Shabnam.woff2`), Medium 500, Bold 700 (`…/fonts/shabnam/`, ~37KB each) | Brand System, `OFL.txt` in folder (SIL OFL 1.1; Roboto-derived glyphs under Apache-2.0 per license header) | **YES — Persian body/labels** |
| **Lalezar** | TTF static: Regular 400 only (`…/fonts/lalezar/Lalezar-Regular.ttf`, 290KB) | Brand System, `OFL.txt` in folder (SIL OFL 1.1, Lalezar Project 2015) | **RESTRICTED — single-word poster/ghost ≥120px only (§2, §5)** |
| **Vazirmatn** (V3 engine) | TTF static: Regular 400, Medium 500, Bold 700, ExtraBold 800, Black 900 **+ Variable** (`docs/morvariz-creative-v3/fonts-src/`, ~123KB statics). **No static 600 (SemiBold) file** — 600 exists only inside the Variable file | Downloaded OFL per V3 docs, but **no license text file in `fonts-src/`** — provenance weaker than Brand System; full TTF covers Arabic+Latin in one file (unlike the split frontend subsets) | **NO slide role (fallback/product continuity only)** — unproven hamza/ZWNJ at 800/900, see decision above |
| **Space Grotesk** | TTF Variable only, axis 300–700 (`fonts-src/SpaceGrotesk-Variable.ttf`, 137KB) | Downloaded OFL per V3 docs, **no license text file alongside** | **YES — sole Latin display/wordmark/code face.** Latin glyphs only: **no Persian digits** (§2) |
| Vazirmatn (frontend subsets) | woff2 arabic + latin splits: 400/500/700 only (`frontend/public/fonts/`, declared in `frontend/src/index.css` as OFL) | Product UI | NO — no 800/900; using it for poster weights would synthesize |
| Manrope (frontend subsets) | woff2 latin + latin-ext: 400/500/600/700/800 | Product marketing UI, OFL | NO slide role (demoted; Space Grotesk carries Latin on slides) |
| Inter (frontend subsets) | woff2 latin 400/600/700 (no latin 500), cyrillic/-ext 400–700 | Product UI | NO |
| Noto Sans Arabic (frontend) | woff2 arabic + latin: 400/700 | Product `ar` locale UI | NO (not a fa voice; Arabic-locale copy only, in product) |

Notes: (a) weights are only real where a distinct file exists — Estedad 800≠900≠700,
Shabnam 500≠700; never synthesize bold. (b) Peyda/Dana/IRANSansX were already confirmed absent
from the repo in the prior audit and remain absent — not proposed, not downloaded.
(c) Before any external distribution, add the OFL texts for the two `fonts-src/` families into
the Brand System folder; internal slide rendering from the existing files is unaffected.

## 2. Glyph behaviour audit (carried evidence)

Test strings behind the prior verdicts: «تکنسین جدید، پروندهٔ قدیمی را کی دید؟» ·
«پژوهشِ تازه، چرخهٔ ژرفِ گپ‌وگفت را گشود؟» (پ ژ چ گ ک ی) · «سؤالِ تأیید و رأیِ مؤسسه…
کجاست؟» (ؤ ئ أ، ةٔ) · «می‌شود، نمی‌شود، دوباره‌کاری…» (ZWNJ) · «ساعت ۱۷:۵۰…
کد CR-013 و رنگ A2…». V3 adds shipped-slide evidence: 180 slides, 0 collisions after fixes,
with one typographic defect class recorded (Latin-font digits, below).

- **Shaping / specific letters — PASS in Estedad & Shabnam:** گ (رنگ، گشود), پ dots
  (پرونده), چ three-dot hook (هیچ‌کس، تاریخچه), ژ (ژرف), Persian ک/ی forms, and
  ،؛؟ placement all correct in exported JPGs at 20–140px. Required codepoints (fa copy):
  ک U+06A9 · ی U+06CC · گ U+06AF · پ U+067E · چ U+0686 · ژ U+0698. Arabic ك U+0643 /
  ي U+064A in fa copy = reject (visibly wrong forms). Arabic-Indic digits ٠–٩ only in `ar:` copy.
- **ZWNJ (U+200C) — the Lalezar trap:** correct and narrow in Shabnam/Estedad body and display
  (می‌شود، نمی‌شود، هیچ‌کدام، پرونده‌ای، همه‌چیز). In **Lalezar the ZWNJ gap is wider than a
  space at every size tested** (گپ‌وگفت; «دوباره‌کاری» shattered into three islands at 150px
  specimen and 236px on a shipped slide). Therefore: ZWNJ-bearing words are **forbidden in
  Lalezar**; ZWNJ is never replaced by a space, never removed, in any face. No kashida/tatweel (ـ).
- **Hamza / diacritic clipping — line-height is the only lever, and it is limited:** Estedad's
  hamza floats high and detached on ةٔ (پروندهٔ، نسخهٔ), ؤ (سؤال، مسئول), ئ (تأیید، رأی).
  At lh 1.16 a shipped cover put line-2's ةٔ directly under line-1's ی-dots (reject); lh 1.25
  separates, lh 1.38 still cannot reattach the mark to its base. Shabnam's hamza sits closer
  but تأیید/لبۀ still needs a 100% proof at ≤24px. Production copy carries **no vocalisation
  diacritics** (fatha/kasra/damma clutter at slide sizes); the ةٔ ezafe hamza is the sole
  permitted mark. Floors are frozen in §4/§5. Lalezar has the tightest hamza of all faces —
  but nothing outweighs its ZWNJ failure.
- **Numerals — fa digits in Latin fonts BREAK (hard fact, twice hit in V3):** Space Grotesk
  has no U+06F0–06F9 glyphs; Persian digits set in it rendered as broken fallback glyphs on
  pilot slides 02/05/06/07/08 and all 11 typographic covers, and had to be converted to Latin
  digits in Latin-font elements (V3 engine `lat()` conversion). Same prohibition applies to
  Manrope/Inter (no slide role anyway) and to any Latin-only face. Conversely Estedad's Persian
  digits are poster-strong, with **۹ descending below the baseline** — clear space is owed
  below every Persian clock/number (never flush to a rule).
- **Mixed fa/Latin (A2 codes) — isolate or reorder:** Latin codes `A1/A2/B1`, `CR-013`,
  `EX-01`, `V3` inside RTL lines render correctly **only** as their own `direction:ltr;
  unicode-bidi:isolate` spans (proven in specimens and shipped slides). Shabnam carries
  designed-in Latin glyphs, but V4 still sets codes in Space Grotesk spans for one consistent
  Latin voice — an un-isolated code is a reject. Persian punctuation in fa runs:
  ، U+060C · ؛ U+061B · ؟ U+061F · «» — ASCII `, ; ?` in a Persian run = reject.
- **Vazirmatn (why "unproven", not "bad"):** at 700 it joined cleanly, ZWNJ was correct at
  20–32px, and hamza floated like Estedad's; mixed runs worked only with the latin subset
  declared. 800/900 hamza behaviour, ی-dot smear at 900, and ZWNJ width at poster sizes were
  never specimen-tested, and no shaping reject was recorded across V3's 180 slides — that is
  absence of a complaint at lh 1.3–1.5, not a glyph audit. Hence fallback-only in V4 (§ Decision).

## 3. Chosen V4 system

**Voices (complete list — anything else on a slide is a reject):**

| Voice | Face / weights | Carries |
|---|---|---|
| Persian display | Estedad 900 (poster/cover/clock), 800 (editorial/statement) | Cover titles, poster numerals, statements, editorial headings |
| Persian body | Shabnam 400 (body), 500 (emphasis/leads), 700 (labels only) | Leads, rows, lists, kickers, stamps, footers, page numbers (Persian digits) |
| Latin display | Space Grotesk Variable 600–700 | `MORVARIZ` wordmark, Latin labels, codes (`A2`, `CR-013`), Latin numerals/log timestamps |
| Poster ghost (exception) | Lalezar 400 | Single ZWNJ-free word ≥120px, or decorative ghost — never informational |

**Masthead (typography-only, no icon):** `MORVARIZ` in Space Grotesk **700, 25px, line-height 1.2,
letter-spacing .30em**, `direction:ltr`, never an image/icon file, never a dot/divider glyph dressed
as a logo. (V3's proven spec was 600/24px/.32em beside a 44px icon; +1 weight step compensates for
the removed icon.) The Persian subject/genre line opposite it is Shabnam 700 21px, ls 0.

**Numeric rules (freeze):**
1. Persian prose numbers use Persian digits ۰–۹ (U+06F0–06F9) in the Persian host voice:
   hours `۱۷:۵۰`, dates, counts, prices, page numbers. Poster clocks = Estedad 900 Persian digits.
2. Latin digits only in Space Grotesk elements: codes `CR-001`, `EX-01`, `A1/A2/B1`, `V3`,
   masthead furniture, and timestamps quoted as system/log artifacts (converted via the V3
   `lat()` rule). Latin digits always in ltr-isolated spans inside RTL lines.
3. Never mix digit systems in one number (`17:۵۰`, `۱۷:50` both reject). `٪` U+066A and decimal
   `٫` U+066B belong to Persian runs; `%`/`.` only inside Latin/code strings.

**Label rules (freeze):**
- Persian labels/kickers/stamps: Shabnam 700, **letter-spacing 0, always** — any positive tracking
  on Arabic script breaks cursive joining, and tracking must never inherit from a Latin parent into
  a Persian run. Latin labels: Space Grotesk 600, uppercase, tracking .12em–.30em as sized in §4 —
  tracking is legal on Latin-only strings only.

## 4. Type scale — 1080×1350 (content box 936px)

| Role | Family / weight | Size / line-height | Letter-spacing | Max-width |
|---|---|---|---|---|
| Masthead wordmark `MORVARIZ` | Space Grotesk 700 | 25px / 1.2 | .30em (Latin) | 936 (single line) |
| Masthead subject (fa) | Shabnam 700 | 21px / 1.4 | 0 | 400 |
| Cover title (display) | Estedad 900 | 124px / 1.16 (**1.25 if line has ؤ ئ أ or ةٔ**) | 0 | 920 |
| Cover hook / lead (editorial-body) | Shabnam 500 | 30px / 1.75 | 0 | 840 |
| Poster clock `۱۷:۵۰` (numeric) | Estedad 900, Persian digits | 160px / 0.95, clear space below (۹ descender) | 0 | 936 (overflow-check at render) |
| Scene lead | Shabnam 400 | 30px / 1.8 | 0 | 910 |
| Scene/Q lines | Shabnam 500 (who-label Shabnam 700 21px) | 28px / 1.65 | 0 | 936 |
| Editorial title | Estedad 900 | 54px / 1.25 (1.3 if hamza) | 0 | 880 |
| Statement (editorial) | Estedad 800 | 60px / 1.38 | 0 | 920 |
| Verdict / closing quote (display) | Estedad 800 / 900 | 56px / 1.3 · 84px / 1.28 (1.32 if hamza) | 0 | 920 |
| Node/build label | Estedad 800 | 36px / 1.25 (1.3 if hamza) | 0 | 440 per column |
| Body primary | Shabnam 400 | 26px / 1.7 | 0 | 880 |
| Body emphasis / bench items | Shabnam 500 | 28px / 1.65 | 0 | 936 |
| Support / detail rows | Shabnam 400 | 22px / 1.65 | 0 | 880 |
| Kicker / eyebrow (label) | Shabnam 700 | 22px / 1.4 (cover 24px) | 0 | 936 |
| Stamp / pill (label) | Shabnam 700 | 20px / 1.4 | 0 | content |
| Latin label / code | Space Grotesk 600 | 19–21px / 1.3 | .14em (Latin) | content |
| Latin numeral (rules/nodes) | Space Grotesk 700 | 24–32px / 1.2 | .06em | content |
| Footer furniture | Shabnam 400 19px/1.5 · page no. Shabnam 700 19px Persian digits · code `CR-001` Space Grotesk 600 16px/.12em ltr-isolated | as stated | fa 0 · Latin .12em | 936 |
| Cost/poster word (single word, **no ZWNJ**) | Lalezar 400 | 236px / 1.0 | 0 | 936 |
| Ghost word (decorative only) | Lalezar 400 | 150–340px / 1.0 | 0 | 936, never informational |

Line-height law: display hamza-free 1.15–1.22 · **display with ؤ ئ أ / ةٔ ≥1.25** ·
multi-line statements 1.3–1.45 · body multi-line ≥1.65 (up to 1.85 for leads) · single-line
furniture 1.4–1.5 · poster clock 0.95–1.0 (single line, no wrap) · Lalezar poster 1.0.

## 5. Hard rules (any violation = reject the slide, no tolerance)

1. **Zero overlap, zero clipping:** 0px tolerance for text-box overlap, out-of-canvas text, glyph
   collision between lines (hamza/dot touching the line above), and diacritic/ascender clipping
   at slide edges. Detector-clean in the render DOM **and** proofed at 100% in the exported JPG —
   browser-only approval is not acceptance.
2. **Letter-spacing:** `0` on every Persian/Arabic-script string, always (computed style checked).
   Tracking only on Latin-only Space Grotesk strings, only at §4 values, never inherited into fa runs.
3. **Hamza lines:** any display/editorial line containing ؤ ئ أ or ةٔ runs lh ≥1.25 (≥1.3 at
   ≤60px per §4) and is proofed word-by-word at 100%; the ةٔ gap vs. its base is accepted as-is —
   never faked with spacing, kashida, or inserted spaces.
4. **Minimum sizes (canvas px; a phone renders the 1080 canvas at ≈×0.37, so these are floors,
   not targets):** informational text **≥19px** (body/support per §4 sit at 22–30px); nothing
   informational in Shabnam below 19px; footer furniture ≥17px is the single exception and the
   absolute floor — nothing, anywhere, below 17px except the 16px Latin footer code token.
   Lalezar dots merge below ~44px: Lalezar is never set below 120px and never informational.
5. **Codepoints:** fa copy uses ک ی گ پ چ ژ and ،؛؟«» only; ZWNJ = U+200C (never space, never
   deleted); zero ASCII `,;?` and zero Arabic ك/ي or ٠–٩ digits in fa fields (grep-checked).
   No vocalisation diacritics in production copy except ةٔ. No kashida/tatweel anywhere.
6. **Digits:** §3 numeric rules. Persian digits in any Latin-only face (Space Grotesk above all)
   = reject. No mixed-system numbers. Persian clock ۹ descender keeps clear space below.
7. **Mixed runs:** every Latin token (`A2`, `CR-013`, `17:50` log form) in its own ltr-isolated
   Space Grotesk span; RTL flow before/after the span is untouched.
8. **No synthetic weight:** only shipped distinct files (§1). In particular no Vazirmatn 600 from
   statics, no synthesized 800/900 — and under V4 those faces are not on slides at all. Every
   `@font-face` must resolve to a repo file listed in §1; Vazirmatn/Manrope/Inter/Noto on a slide
   = reject.
9. **Lalezar containment:** single ZWNJ-free word (or decorative ghost) at ≥120px only; any
   ZWNJ compound (دوباره‌کاری، گپ‌وگفت، می‌شود…) set in Lalezar = reject, however large.
10. **Orphans & breaks:** no single orphan word (را، کی، شد…) alone at a display line end/start —
    re-break the line before shrinking type. No hyphenation, no word split across lines.
11. **Masthead purity:** wordmark is Space Grotesk text only (§3) — no icon/image asset, no
    substituted glyph logo, on any slide.
12. **Acceptance proof:** final contact sheet + 100% JPG inspection of every hamza-bearing display
    slide and every Shabnam line ≤24px; poster-clock overflow check passes in the renderer.

### Honest limits
Poster clock 160px is interpolated between the prior audit's proven 140px render and its
180px extrapolation — the renderer overflow check must confirm it before freeze (rule 12).
Vazirmatn 800/900 and Space Grotesk's full Latin coverage were not re-specimen'd here; the
Space Grotesk verdict rests on V3's 180 shipped slides plus its two recorded digit defects,
which §3/§5 now prohibit structurally. All other glyph verdicts inherit the prior audit's
specimens (`docs/creative-redesign/specimens/01–04`) unchanged.
