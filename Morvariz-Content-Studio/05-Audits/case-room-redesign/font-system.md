# CASE ROOM — Font system audit (Agent 19/20)

Scope: 18 episodes / 180 slides at 1080×1350. Current system is the zine override in
`00-Brand-System/templates/case-room-zine-style.cjs` (Lalezar display + Shabnam body) layered over
`compose-case-room.cjs` (which declares Estedad 400–900, Vazirmatn-Arabic 400/500/700, Manrope).
All specimens rendered from font files already in this repo; nothing downloaded.
Shared renderer/style/data files were read-only for this audit; integration is main-agent work.

## Specimens (specimens-font/)

Rendered with Playwright `chromium.launch({channel:'chrome'})` (same pattern as compose-case-room.cjs:875),
1440px-wide sheets, RTL, on the zine paper colour. Labels are Latin specimen furniture only.

| File | What it proves |
|---|---|
| `01-headlines.png` | cr-001/009/013 cover lines at 96px + long statement at 64px + cover at 132px: Lalezar 400 vs Estedad 900/800 vs Vazirmatn 700 |
| `02-body.png` | Body paragraph at 38/28/22/20px: Shabnam 400/500, Vazirmatn 400/500, Estedad 400/500 (+700 row) |
| `03a-glyphs-32.png` | Dotted letters, ZWNJ words, vocalised (diacritic) text, punctuation at 32px, 7 faces |
| `03b-glyphs-20-digits.png` | Same at 20px (body faces), then Persian/Latin digits, mixed lines, ٪, and ۱۷:۵۰ vs 17:50 at 120px |
| `04-thumbnails.png` | Real cr-001/009/013 covers at 320/200/120px wide + 24px and 16px specimen headline/body text |
| `05-role-scale.png` | Current zine sizes per role, CURRENT vs Candidate A/B (corrected re-render) |
| `06-closeups.png` | One dotted sentence at 20px and 22px per body face + vocalised line at 20px |

## License inventory (repo files only)

- **Lalezar** — `00-Brand-System/fonts/lalezar/Lalezar-Regular.ttf` + OFL.txt (SIL OFL 1.1, BornaIz/Lalezar). Regular 400 only.
- **Shabnam** — `fonts/shabnam/Shabnam{,-Medium,-Bold}.woff2` + OFL.txt (OFL 1.1; Roboto glyphs Apache-2.0).
- **Estedad** — `fonts/estedad/Estedad-{Regular,Medium,Bold,ExtraBold,Black}.woff2` + OFL.txt (OFL 1.1, Estedad Project 2022). True 400/500/700/800/900 all present and already declared in compose.
- **Vazirmatn** — `frontend/public/fonts/Vazirmatn-{arabic,latin}-{400,500,700}.woff2`. OFL asserted in `frontend/src/index.css` comment; no standalone OFL.txt ships in that folder (provenance note for main agent). **No 800/900 files exist in the repo** — see Blockers.
- **Manrope** (Latin codes/labels) — `frontend/public/fonts/Manrope-latin-{400..800}.woff2`, already declared in compose.

## Per-font findings

### Lalezar 400 (current display)
- Narrow advance: at 96px «تکنسین جدید، پروندهٔ قدیمی» fits one line where Estedad Black wraps (01). Budget ~8% more characters per line than Estedad.
- Strong poster cut and the tightest, most harmonious ؤ hamza at display sizes (01, 05 cover rows) — its best trait.
- **Single weight.** No bold exists; anything needing emphasis at display size must change face, not weight.
- Dots merge below ~44px; at 16px specimen text it is the muddiest of the three headline faces (04). At 32px (03a) dotted words already look heavy and ZWNJ gaps read wide («می‌شود» looks almost spaced).
- Latin is a condensed display cut: fine for the CASE ROOM masthead and poster digits, wrong for data/labels.
- Voice risk: Lalezar is the most recognisable "Persian poster template" face in current social design. Used on every headline it is the single largest AI-template tell in the set, ahead of any layout issue.

### Estedad 800/900 (recommended display)
- True ExtraBold 800 and Black 900 present; 900 is the heaviest face tested at equal px and the most legible headline at 24px and 16px (04) — dots and counters survive thumbnail text sizes best.
- Wider advance than Lalezar: wraps earlier (01 CR013 @96px). Same copy needs ~8% smaller px or one extra line. All FINAL sizes below already budget for this.
- ؤ/ئ hamza floats noticeably high at display sizes (05 cover rows: detached ٔ between lines). Mitigate with line-height ≥1.18 on any line containing ؤ ئ أ (see line-height rules); do not set such lines at 1.14.
- گ، ژ، چ forms clean at all tested sizes; Persian digits at 120px are poster-strong (03b TIME-FA).
- Body use (500): largest, clearest dots at 20px (06) — technically the best small-text face tested. Rejected as body face only on voice grounds: Estedad-everywhere turns slides into product-UI screenshots and removes the editorial second voice. Keep as display + fallback.

### Vazirmatn 700 (max weight in repo)
- Cleanest neutral joins; dots and diacritics fine at ≥20px (03a, 06); Persian and Latin digits both correct **when both subsets are declared** (03b; see Blocker 3).
- Lightest "headline" of the three at equal px (01): at poster sizes it reads as emphasized UI text, not a poster cut. Compensating +8% px still reads flatter than Estedad 900.
- Voice: Vazirmatn is DentalLab OS's product sans and the default Persian web face — maximum continuity with the app, minimum distinctiveness on a poster. Wrong tool for anti-template covers; acceptable fallback for statements if product continuity ever outranks poster voice.
- **800/900 could not be tested: the files do not exist in this repo** (index.css deliberately maps 600–700 onto the 700 face to prevent fake-bold smearing).

### Shabnam 400/500/700 (recommended body — unchanged)
- Best body texture: humanist joins, crisp dots at 20px (06), diacritics retained and well-placed on the vocalised line (06 bottom rows, 03a VOCAL).
- Latin digits/code glyphs are present and clean in the shipped woff2 (03b LAT-DIGITS, MIXED) — no fallback surprises for A1/A2/16:05 inside Shabnam text.
- Weakest of the three body faces at 16px (04 thumb-text): counters thin out. Hence the 17px footer floor below; current 16px rail is under the floor.
- 500 (Medium) is the right default body weight on cream paper; 700 stays reserved for kickers/labels so bold still signals hierarchy.

## Thumbnail legibility (04)

Real covers: at **320px** wide the Lalezar headline is fully readable, the hook band is not. At **200px** (grid thumbnail) the headline is the only readable element — mass, colour and 2–4 headline words survive. At **120px** only colour blocks remain. This is font-independent at the hook/body sizes: no face rescues 28px text scaled to 0.19×.

Consequences (apply at integration, not by font choice):
1. Cover title must carry the whole promise alone: ≤7 words, no unique information in the hook band.
2. At 16px-equivalent text the order is Estedad 900 > Vazirmatn 700 > Lalezar (04) — one more reason display text must never be set in Lalezar small.
3. Scene/evidence slides must keep their one-sentence takeaway in the ≥44px statement, never only in body rows.

## Digit handling (03b)

- All four families render Persian digits (۰–۹), Arabic percent ٪, decimal ٫ and the clock colon correctly; none substitutes Latin digits inside Persian strings. Persian digits are lining-height in all tested faces — no old-style/text-figure traps.
- Latin digits are designed (not fallback) in Shabnam, Estedad and Lalezar files. Vazirmatn Latin digits require the latin-subset @font-face (present in index.css, used in specimens; **absent from compose-case-room.cjs declarations** — Blocker 3).
- Data already follows a sane pattern (case-room-data.cjs: scene times `۱۷:۵۰`, chat times Persian digits, codes `A2`/`V3`/`CR-001` Latin). Frozen rules:

**Rules — digits**
1. Persian digits in Persian prose: hours, dates, counts, prices, page numbers (`۱۷:۵۰`, `۱۴۰۳`, `۱۰ / ۱`).
2. Latin digits allowed **only** for copy-paste identifiers: `CR-001`, `EX-01`, shade codes `A1/A2/B1`, `V3`, Latin masthead `CASE ROOM`, and timestamps quoted as system/log artifacts.
3. Never mix systems inside one number: `17:۵۰` and `۱۷:50` are both forbidden. Pick per string, per rule 1–2.
4. ٪ with Persian digits in prose; `%` only inside Latin/code strings.
5. Latin digit strings get `direction:ltr; unicode-bidi:isolate` (existing `.mono` pattern) — never let RTL reorder a clock time.

## Line-height & tracking

**Tracking:** `letter-spacing: 0` on every Persian/Arabic-script string, always — any positive tracking breaks cursive joining (the classic tell). Latin-only strings may track: masthead `.08em`, codes `.06em`, the `CUT HERE · SAVE THIS CARD` rail `.14em` (Latin content — legal as-is). Current zine display rule already forces `letter-spacing:0 !important` on display classes; keep that, and extend the zero to `.rnode .l`, `.bench-title` successors below. No other tracking changes needed.

**Line-height (Persian):**
- Display, hamza-free lines: 1.15–1.22. Lines containing ؤ ئ أ in Estedad: **≥1.18** (floating-hamza headroom, 05).
- Multi-line statements (root/rule/close quotes): 1.35–1.45 — below 1.3, Shabnam/Estedad ascenders and below-baseline dots collide across lines.
- Body: **1.65–1.85**. Current bench-item 1.55 and evidence-row ~1.45 are tight for Shabnam's tall ascenders; raise per table. Single-line footer: 1.5.
- Scene-time/cost-word single strings: 0.95–1.0 (no wrap, no collision risk).

## FINAL pairing & size scale (1080×1350 canvas)

**Display: Estedad — Black 900 for short/poster lines, ExtraBold 800 for multi-line statements.
Body: Shabnam — 500 default, 400 secondary, 700 labels only.
Latin codes/labels: Manrope 600/700/800.
Reserved: Lalezar only for single-word poster/ghost moments ≥120px (cost word, ghost backgrounds) — never informational text, never below 44px.**

| Slide role | Current (zine) | FINAL |
|---|---|---|
| Masthead `CASE ROOM × MORVARIZ` (Latin) | Lalezar 27px | Manrope 800, 26px, ls .08em, ltr-isolate |
| Cover title | Lalezar 132px / 1.14 | **Estedad 900, 124px / 1.16**, ls 0, ≤2 lines |
| Cover hook band | Shabnam 500, 28px / 1.75 | Shabnam 500, **30px / 1.75** |
| Scene time (`۱۷:۵۰`) | Lalezar 214px / .86 | **Estedad 900, 180px / .95** (tested at 140px; verify overflow at integration) |
| Scene lead / q-strip | Shabnam 400 30px/1.85, 500 27px/1.55 | Shabnam 400 30px/1.8; q-strip Shabnam 500 28px/1.65 |
| Evidence title | Lalezar 58px / 1.22 | **Estedad 900, 54px / 1.25** |
| Evidence body rows | Shabnam 23px | Shabnam 400, **24px / 1.65** |
| Root statement | Lalezar 64px / 1.35 | **Estedad 800, 60px / 1.38** |
| Build-node label (`.rnode .l`) | Lalezar 38px | **Estedad 800, 36px / 1.25** (Lalezar forbidden <44px) |
| Cost word (single word) | Lalezar 236px / 1.0 | **Keep Lalezar 236px / 1.0** — its one retained role |
| Rule statement | Lalezar 106px / 1.24 | Estedad 900, **92px / 1.22** |
| Rule points `.pt` | Lalezar 45px / 1.2 | Estedad 800, **42px / 1.28** |
| Morvariz statement | Lalezar 60px / 1.42 | Estedad 800, **56px / 1.42** |
| **Bench card title** | Lalezar 64px / 1.22 | **Estedad 900, 58px / 1.28** |
| **Bench card items (body)** | Shabnam 500, 28px / 1.55 | Shabnam 500, **28px / 1.65** |
| Bench foot / side rail | Shabnam 19px; rail ls .14em | Shabnam 400 19px; rail **Manrope 800 Latin ls .14em** |
| Closing quote | Lalezar 92px / 1.24 | Estedad 900, **84px / 1.28** |
| Kicker | Shabnam 700, 22px | Shabnam 700, 22px / 1.4, ls 0 (unchanged) |
| **Footer (`rail-bottom`)** | Shabnam 16px, page 18px/700 | **Shabnam 400, 17px / 1.5**; page number Shabnam 700 **19px**, Persian digits; Latin `CR-001 · CASE ROOM` Manrope 700 15px ls .06em ltr-isolate |
| Ghost words | Lalezar 190–340px | Unchanged (decorative only, Lalezar retained) |

Sizes are −8% vs current Lalezar px where Estedad replaces it (advance-width budget from 01), except scene-time and cost word as noted. Every size above was rendered at/near its px value in 01/03b/05; integration re-render + existing compose overflow check remains mandatory.

## Rules (freeze for integration)

1. **No letter-spacing on Persian/Arabic script — ever.** Latin-only strings may track (masthead, codes, CUT HERE rail).
2. Display voices: Estedad 900 (short) / 800 (multi-line). Lalezar only ≥120px single-word poster/ghost; never <44px, never for information.
3. Body voice: Shabnam 400/500/700 only. Estedad/Vazirmatn body text is a fallback, not a third voice.
4. Digit systems per the five digit rules above; codes Latin+ltr-isolate, prose Persian digits.
5. Footer floor 17px Shabnam; nothing informational below 19px anywhere (16px specimen text fails in 04 for every face).
6. Hamza lines (ؤ ئ أ) in Estedad display: line-height ≥1.18, and check the gap between lines at proof size.
7. One display idea per slide: statement ≥44px carries the takeaway; body rows support it. Covers: title alone must survive at 200px wide.

## Blockers & honest limits

1. **Vazirmatn 800/900 do not exist in this repo** (only 400/500/700; index.css maps 600–700→700 face). The requested 800/900 comparison was therefore run at true 700, labelled as such in every specimen. Testing true 800/900 requires adding OFL files — a main-agent decision; this audit downloaded nothing, per assignment.
2. **Scene-time 180px is extrapolated** from the 140px test in 03b/05 (Estedad 900 digits at 180px ≈ 660px wide, inside the 1000px content box, but not itself rendered). Integration must confirm with the compose overflow check before freezing.
3. **Vazirmatn Latin subsets:** specimens declared both arabic+latin subsets (as in frontend index.css); `compose-case-room.cjs` currently declares Arabic subsets only. If Vazirmatn is ever used for Latin codes in Case Room, the latin @font-face lines must be added or digits fall back to a system font. Not applied here (shared files read-only); moot under the FINAL pairing, which uses Manrope for Latin.
4. Specimen labels and sheet furniture are not slide copy; only the Persian specimen lines carry font evidence. Full-page PNGs are tall — 03b's 20px section is best judged together with the dedicated 06 closeups at full resolution.
5. No font-weight synthesis was used anywhere: every specimen weight maps to a real shipped file, except the documented Vazirmatn-700 ceiling.
