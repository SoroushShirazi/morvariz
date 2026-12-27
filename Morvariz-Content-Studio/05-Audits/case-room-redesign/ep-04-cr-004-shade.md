# CR-004 «رنگ A2 که A1 شد» — obsessive anti-AI-slop redesign audit (Vol 1, vermilion)

- Episode: `cr-004-shade` (case `CR-004`, «۰۰۴»), motif `shades`, 10 slides 1080×1350.
- Read: all 10 JPGs in `Morvariz-Content-Studio/03-Processed-Assets/posts/fa/case-room/cr-004-shade/` at full size, plus 2× crops of slides 01 (fact sheet/stamp), 02 (time/clock), 03 (title/shade tabs), 04 (headers), 05 (nodes), 08 (ledger); data entry in `case-room-data.cjs` (lines 378–502); draft `tools/social-studio/content/drafts/2026-12-28-case-room-004-shade.json`; `SKILL.md` + `references/anti-slop-playbook.md`; `compose-case-room.cjs` and `case-room-zine-style.cjs`.
- Contrast ratios below were computed with the WCAG relative-luminance formula, not eyeballed.
- Honest limit: no re-render was performed (renderer/data/drafts are read-only under this assignment) and `validate.mjs`/`slop-audit.mjs` were not run. Every recommendation must be re-rendered and re-checked at full size and as a contact sheet by the implementer. Nothing below claims a re-render result.

## Overall verdict

**REVISE — do not publish as-is.** The concept is publishable and specific (code A2 in a message, reference photo stuck in the doctor's phone gallery, verbal-only approval — a real lab/clinic moment, no fake numbers, demo data labelled on every slide footer). The copy core passes the playbook's deletion/stranger tests on slides 2, 6, 9. But the episode ships with functional defects that a phone reader hits immediately: a clipped cover stamp, four orphaned display lines, an A1/A2 pair that cannot be told apart on the evidence slide that exists to compare them, a clock pictogram that contradicts the headline time, a ledger whose word order is reversed in most rows, and a caption that counts four actions as «این سه» and reuses the ambiguous word «پرداخت». Underneath, the visual system is one skeleton repeated ten times: identical masthead/footer rails, identical hard 45° offset shadows, dashed separators on eight slides, pill stamps everywhere, ghost words on four slides, and bottom-pinned content clusters leaving a 30–45% dead zone in the middle of slides 2, 5, 6, 7, 8 and 10. It reads as a well-dressed series template, not as ten hand-made exhibits — exactly the "identical slide rhythm" tell the playbook §4 warns about, even though each individual slide is on-brand.

Accent note: `case-room-data.cjs` sets `accent: '#FF5B2E'`, but `compose-case-room.cjs` `frame()` ignores `ep.accent` and renders Vol 1 as `#E4491F`. All ratios below use the rendered `#E4491F`. Do not "fix" the render toward `#FF5B2E` — on cream it is only 2.61:1.

## AI-tell severity per slide (0 = none … 3 = severe)

| Slide | Beat | Severity | One-line reason |
|---|---|---:|---|
| 01 | Cover | 2 | Huge empty middle, perfect shade-fan clip-art, stamp clipped by footer rail |
| 02 | Cold open | 2 | Bottom-pinned stacked cards over a vermilion void; clock pictogram contradicts ۱۱:۲۰ |
| 03 | Evidence 1 | 3 | Shade "tabs" are flat CSS bars (A1 invisible), tape floats free of the sheet, title orphan «است» |
| 04 | Evidence 2 | 2 | Generic two-column compare grid, both columns ~50% empty, ghost text clipped at card edge |
| 05 | Cause map | 2 | Four identical boxes in a bottom strip; same rule sentence repeated on 05/07/09 |
| 06 | Cost poster | 1 | Strongest idea in the episode (typographic poster); defect is whitespace + orphan, not sameness |
| 07 | Rule | 2 | Textbook 2×2 SaaS grid; three of four body texts end in a one-word orphan line |
| 08 | Morvariz record | 2 | Hollow «RECORD» ghost decor; ledger word order reversed in rows 1/2/4 (see slide 8) |
| 09 | Bench card | 1 | Checklist sameness is intentional here (printable card); tape/punch/barcode are the only tells |
| 10 | Closing | 2 | 45% black void, clipped ghost, «not X; Y» slogan formula repeated from slides 1/3/6 |

## Cross-cutting findings (all slides)

1. **Identical rails.** Every slide carries the same top mast («CASE ROOM × MORVARIZ» + «دفتر اول ● پروندهٔ ۰۰۴») and bottom folio («۰۱ / ۱۰»، «دادهٔ نمایشی · سناریوی ساختگی», «CR-004 · CASE ROOM») at ~16–27px. As a folio system this is legitimate series identity, but it consumes ~9% of every frame and the micro-copy (16px rail-bottom, 18px page number, 19px case tag) renders at ≈6px on a 390px-wide phone — below any reading threshold. It is decoration pretending to be information.
2. **One shadow language.** Every paper object uses the same solid offset shadow at 45° (fact sheet 9px, evidence sheet 12px, compare columns 8px, cost card 8px, ledger 10px, bench card 14px, plus rotated «risograph misregistration» text-shadows on slides 2/6). Same direction, same hardness, same distance class on all ten slides = smooth-vector sameness. The tiny rotations (−1.6°…+2°) are the same controlled jitter constants in `case-room-zine-style.cjs` for every episode, so the "hand-placed collage" is algorithmically uniform.
3. **One separator language.** Dashed rules appear on slides 1, 3, 4, 6, 7, 8, 9 (fact rows, evidence rows, compare headers, cost impacts, rule foot, ledger rows, bench items). One motif doing all the structural work stops reading as paper and starts reading as a CSS utility class.
4. **Pills everywhere.** Zine override turned stamps, tags, codes and ledger pills into `border-radius:999px` vermilion/black lozenges (slides 1, 3, 4, 7, 8). That is SaaS pill language wearing a zine costume, and it works against the torn-paper claim.
5. **Ghost words.** Hollow outline words on slides 1 («۰۰۴»), 4 («A2», «A2 + عکس»), 8 («RECORD») and 10 («CASE ROOM») are the same decorative move four times; on slides 1 and 4 they are clipped by cards so they read as accidents, not watermarks.
6. **Grain over glyphs.** `.slide:after` noise sits at `z-index:40`, above all text, at opacity .16 (multiply) / .13 (screen on dark). At JPEG quality this speckles exactly the features Persian readers need most — ی dots, ش dots, hamze, ZWNJ joins. The riso texture is being paid for with legibility.
7. **Dead-zone rhythm.** Slides 2, 5, 6, 7, 8, 10 all push their load-bearing content to the bottom (`margin-top:auto` on `.scene-lines`, `.root-map`, `.rule-points`, `.mv-ledger`, `.cost-note`) under a top headline. The middle third is empty on six of ten slides. A viewer thumbing the carousel feels the same drop six times; that repetition is the episode's loudest AI tell.
8. **Term drift (copy-level sameness in reverse).** The same object is named four ways across the episode: «عکس مرجع»، «تصویر مرجع»، «مرجع رنگ»، «مرجع تصویری». And the same anchor is named two ways: «عکس دیروز» (slide 2) vs «عکس قبلی»/«همان قبلی» (slides 3, 10). And the valid case version is «نسخهٔ معتبر پرونده» (slides 4, 7; caption) vs «نسخهٔ فعال» (slide 9). A human lab writer reusing one bench term is replaced here by synonym variation — a classic paraphrase tell. Fix in §Exact Persian replacements.
9. **The rule sentence is spent three times.** «رنگ را با کد و تصویر مرجع ببند.» is the verdict on slide 5, the statement on slide 7, and near-verbatim the title on slide 9 («…مرجع رنگ را این‌طور ببند.»). One of the three must go (recommendation under slide 5).

## Font findings (Lalezar display + Shabnam body)

Rendered reality (from `case-room-zine-style.cjs`): Lalezar (400 only, forced with `!important`) on display classes; Shabnam 400/500/700 everywhere else, including Latin codes, times and page numbers.

- **Lalezar Persian letterforms at phone size.** At 390px phone width the 1080px canvas scales ×0.36, so 60px Lalezar (slide 8 statement) lands at ≈22px, 43px (slide 4 verdict) at ≈15px, 38px node labels (slide 5) at ≈14px. Lalezar's counters are tight and its ی dots sit close under the bowl; in «می‌ماند» (slide 8, 60px) and «سلیقه‌ای» (slide 4, 43px) the two dots under ی merge into a dash-like blob after JPEG + grain, and ی can misread as ب at a glance. ش three-diamond dots survive well (cover «شد» is clear). گ in «رنگ» has a heavy top stroke; at slide 6's ~190px it collides visually with the ر tail, and at thumbnail «اختلاف رنگ» can misread its last word.
- **Persian digits in Lalezar (slide 2 time).** «۱۱:۲۰» at 214px: ۱ is a plain vertical slab indistinguishable from Latin `1`/`I`, ۲ is an angular arch, and the colon dots are near-digit-sized circles. It reads as Latin "11:20" — intelligible, but the Persian digit shapes are lost and the giant colon competes with the numerals. Shabnam's digits are equally plain at small sizes: in slide 8 ledger times (19px) «۱۰:۴۰» has ۱ = vertical bar, ۴ = box-with-tail; at phone size ≈7px these are guesses, not reads. Latin digits in codes (A1/A2/CR-004) are fine and correctly LTR-isolated everywhere except the two bidi notes below.
- **ZWNJ joins.** Two different metrics are visible across the episode. Shabnam body ZWNJ (matches data: می‌شود، نمی‌شود، هیچ‌کدام) renders as a short gap stroke — acceptable Persian typography, reads as «می‌شود» correctly at 25–30px, but at 20–23px (slides 4/7/8 secondary text) «می‌شود/می‌ماند» can split into two words in the reader's eye. Lalezar ZWNJ is much tighter: «این‌طور» (slide 9) and «سلیقه‌ای» (slide 4) look almost joined. The inconsistency itself is visible when flipping slides 4→8. No actual join breakage (no letter-spacing on Persian anywhere — correct; `.slide *` does not add tracking) and no dropped hamze: «پروندهٔ» hamze is legible at ≥30px (slide 1 fact head) but muddy at the 19px case-tag size.
- **Hamze/diacritics.** ؤ in «سؤال» (slide 8 row 3, 22px) is correct and visible in crop. ٔ in «نسخهٔ/لبهٔ/قاعدهٔ» at 20–24px sits high and right and can be mistaken for a ؤ ending («پروندؤ»). Raising the size floor (below) fixes most of this; do not delete the hamze — it is correct Persian.
- **Quotes.** «» in Shabnam/Lalezar render as (( )) pairs. In RTL setting they are placed correctly, but at small sizes they read as parentheses; slide 10's opening « at the right edge (««همان قبلی»…») looks like a double bracket glitch at thumbnail. Acceptable if sizes rise; do not switch to English quotes.
- **Orphan line breaks (systemic).** Lalezar display lines have no widow control. Confirmed orphans: slide 3 title last word «است» alone on line 2; slide 6 lead «می‌شود.» alone on line 3; slide 7 statement «ببند.» alone on line 2 and body orphans «گوشی.» / «داده شود.» / «تماس.» in points 2/3/4; slide 9 title «ببند.» alone on line 2. Balanced breaks (good): slides 5 statement, 8 statement, 10 quote, 4 verdict (single line). Fix with manual breaks + `text-wrap:balance` (§Design changes G3).
- **Sizes on phone — the floor is breached.** Skill minimum is body ≥22px at 1080. Actual load-bearing text below/at the floor: fact rows 20px, evidence subtitle 20px, compare row keys 19px, compare note 23px, root subs 20px, rule body 23px, ledger text 22px, ledger pills 17px, bench footer 19px, art caption 16px, rail-bottom 16px, page number 18px, qstrip speaker labels 20px. At ×0.36 phone scale, 17–20px = 6–7px. Headlines (92–214px) are fine; everything secondary is one size-notch too small. Exact minimums in G1.
- **Contrast (computed).**
  - Vermilion `#E4491F` on cream `#F3EBDD`: **3.36:1** — passes only as large text (≥24px, or ≥18.66px bold). It is currently used at 20–27px for kickers, speaker labels, node numbers, eyebrow and page furniture — i.e. exactly the sizes where it fails. Darkened vermilion `#B93412` on cream = **4.98:1**, `#A62B0C` on cream = **5.97:1** (both pass normal text).
  - Cream `#FBF3E4` on vermilion `#E4491F`: **3.61:1** — cover hook (28px Shabnam) qualifies as large and passes, but ledger pills at 17px do not. On darkened `#C63A14` the same cream = **4.74:1** (passes normal text).
  - Muted greys are fine: `#6B6254` on cream 5.07:1, `#645B4F` on paper `#FBF5EA` 6.14:1, `#4F473D` on paper 8.41:1.
  - On black `#171512`: vermilion 4.57:1 (large display OK; small vermilion text on slides 6/10 would fail), cream 15.64:1, `#BDB2A2` 8.72:1.
  - Highlight salmon `#F7D3C4` with `#9E2A0E`: 5.40:1 — passes.
  - Shade swatches vs their container `#EFE6D7`: A1 `#F3E6CF` = **1.00:1 (invisible)**, A2 `#EFD8B2` = **1.12:1**. The A1→A2 step, the entire point of the episode, is the least visible transition on slide 3. See D3.

## Bidi / reading-order findings (verified in 2× crops)

- **Slide 8 ledger (rows 1, 2, 4 reversed).** In the 2× crop, the token at the reading-start (right) edge of the text cell is «شد» in rows 1 («کد A2 ثبت شد»), 2 («عکس مرجع پیوست شد») and 4 («تأیید نهایی ثبت شد») — e.g. row 4 shows the long token «تأیید» at the left edge and short «شد» at the right edge, i.e. visual LTR word order: a Persian reader starting at right meets «شد ثبت نهایی تأیید». Row 3 («عکس را دید و سؤال پرسید») appears correctly ordered in the same crop, so the four source strings are not stored consistently. Fix in D8; this must be verified after re-render, row by row.
- **Slide 4 tag pill.** Data `rightTag: 'A2 + عکس'` displays (crop) as visual L→R `A2 + عکس`, which an RTL reader meets as «عکس + A2» — the reverse of the intended formula and of the column title «کد + تصویر مرجع». Minor, but fix by renaming the tag to «عکس + A2» in data or isolating with `unicode-bidi:isolate` and keeping logical order. Timings in slide 8 (`۱۰:۴۰` etc., `.t{direction:ltr}`) display correctly as LTR numeric strings — keep that.
- **Slide 1 title is correct.** «رنگ A2 که A1 شد» displays visual L→R `شد A1 که A2 رنگ` — correct RTL. The thumbnail risk is only that Latin `A2`/`A1` are the first glyphs a Latin-skilled eye lands on, not a bidi bug. Slide 1 fact row «سری: CASE ROOM / اتاق پرونده» mixes scripts awkwardly (Latin before Persian inside one value) — minor.

## Slide-by-slide findings

### 01 — Cover (severity 2)
What works: concrete A2→A1 hook; vermilion hook bar is the one element visible at thumbnail; shade-fan motif (bottom right) is recognisable as a shade guide even tiny; دم دست fact sheet gives series furniture.
Defects: (a) ~40% of the frame is empty newsprint between hook bar and bottom cluster (`.cover-bottom{margin-top:auto}`); (b) cover stamp is clipped — black pill straddles the fact-sheet bottom edge and the footer rail cuts through its lower half (crop confirms text sliced); (c) ghost «۰۰۴» at 340px/opacity .13 sits behind the fact sheet, leaving two pale peach trapezoids poking above it — reads as stray paper scraps, not a watermark; (d) fact rows at 20px and art caption at 16px are sub-floor; (e) motif star-badge is generic clip-art unrelated to shade, tabs' inner windows are empty rectangles, A1 tab fill #F3E6CF nearly vanishes on cream; (f) eyebrow vermilion 24px on cream (3.36:1) is large-text-marginal and invisible at thumbnail anyway.
Thumbnail: title's Latin codes read, Persian words become black masses, hook bar is an orange smudge with illegible white text, bottom shade fan survives. Net: hook concept passes, execution at thumbnail is 50% — see D1/D2.

### 02 — Cold open (severity 2)
What works: best scene writing in the episode (see replacements); lead card at 30px Shabnam is fully legible; stepped black third strip gives the punchline hierarchy.
Defects: (a) clock pictogram shows ≈7:20 (hour hand rotated 205° pointing down-left; minute 118° correct for :20) against the giant «۱۱:۲۰» headline — a careless-object tell every viewer with a watch habit will catch; (b) middle ~35% is flat vermilion void between lead card and bottom-pinned dialogue strips; (c) third strip has no speaker, so the template drops a naked «▸» glyph (tiny orange triangle + underline, crop/full-size artifact); (d) kicker cream-on-vermilion at 22px (3.61:1, opacity .9) and speaker labels vermilion-on-cream at 20px (3.36:1) are small-text contrast failures; (e) Lalezar time digits read as Latin (see Fonts); (f) ۱-hour clock hands are both cream thin lines with a tiny outlined centre — generic icon, no numbers, no tick marks (the `clock` motif used elsewhere in the series has ticks; this inline `.scene-clock` does not).
Copy: strong, two fixes in §Replacements (2.1, 2.2).

### 03 — Evidence 1 / shade card (severity 3)
What works: structure is right (code registered, photo missing, light + verbal approval rows); vermilion-outlined A2 tab is findable.
Defects: (a) **A1/A2 indistinguishable**: swatch-vs-container 1.00:1 / 1.12:1, and the A1→A2 fill step is smaller than A2→A3 — the evidence for an A2-becomes-A1 story cannot show A1 vs A2; (b) tabs are wide horizontal CSS bars (height 38px, ~2.8:1) inside white cards — a physical shade guide tab is tall/narrow with a hanging hole, so the central evidence object is unrealistic in orientation and finish (no hole, no tab stem, no surface texture, perfectly equal widths); (c) title orphan: «…عکس مرجع گم» / «است» alone at 58px; (d) both tape pieces float in empty space above the sheet (one over the top-right note, one at mid-left) adhering to nothing — the single most "AI collage" tell in the episode; (e) both black notes float in corners with no pointer to the card they comment on, ~25% of frame height from the sheet; (f) row values sit mid-cell with no leader, so label↔value pairing must be inferred from dashed rows alone; (g) stamp pill «بدون مرجع» top-left is disconnected from the card it stamps.
This slide carries the episode's evidence and fails on realism of its hero object. Severity 3.

### 04 — Evidence 2 / compare (severity 2)
What works: pink-highlighted right-hand (visual left) column rows pass contrast (5.40:1); verdict bar single-line; ≠ medallion reads instantly.
Defects: (a) both columns are ~50% empty paper below the four rows — the flex-stretched cards waste half the slide; (b) ghost «A2 + عکس» (190px, bottom:-36px) is clipped by the card's bottom border, strokes sliced mid-letter (full-size image confirms); (c) the comparison is the canonical SaaS two-box table (identical anatomy, centred ≠, dashed thread) — zine dressing does not change the skeleton; (d) tag pill order flip «عکس + A2» (see Bidi); (e) pink block is a hard-edged slab covering three rows with no label explaining why those three rows are highlighted (it is the `bad` flag, invisible as logic); (f) row keys at 19px muted are sub-floor.
Copy: terminology fixes in §Replacements (4.x).

### 05 — Root cause (severity 2)
What works: statement breaks balanced; right-to-left node order (۰۱ at right) correct; arrows point left with reading flow; broken node filled vermilion is a clear break marker.
Defects: (a) node strip pinned to bottom under a ~40% void; nodes are four identical rectangles baseline-aligned (rotations ±1° cancel out) — a process-row template; (b) break connector is a floating red «✕» between nodes 2–3 with no snapped thread, so the "break" is asserted by colour, not drawn; (c) node numbers ۰۱–۰۴ at 17px vermilion Shabnam (≈6px on phone) are illegible; sub on broken node (cream 20px on vermilion, 3.61:1) fails small-text contrast; (d) verdict repeats slide 7's statement verbatim and slide 9's title — the episode says its rule three times in five slides (deletion test: slide 5's verdict carries nothing slide 7 doesn't).
Copy: «یک نفر» vagueness and formal «ارجاع/پیوست نشد» in §Replacements (5.x).

### 06 — Cost poster (severity 1)
What works: the episode's one genuinely distinctive composition — giant Lalezar «اختلاف رنگ» on ink black, cream impacts card rotated against it. No other slide in a generic lab-app feed looks like this. Impacts card text at 25px on cream is legible.
Defects: (a) bottom ~55% is pure black; impacts card + lead occupy only the top-left/top-right quadrant; (b) lead orphans «می‌شود.» alone on line 3; (c) auto-sized word (~190–236px via `costSlide` calculation + zine 236px) — the final «ر» tail of «رنگ» hangs detached at bottom-left and گ-stroke crowds it; at thumbnail the word is a strong shape but its last word is the least readable part; (d) red rule under the word is short and right-aligned, floating disconnected from both word and text block; (e) copy ambiguity «پرداخت» (see 6.2) — in this sentence a general reader parses payment, not polishing.
Severity 1 because the sameness tell is low; the failures are whitespace and one ambiguous word, both fixable without changing the idea.

### 07 — Rule (severity 2)
What works: four points are the episode's real utility (code / photo / conditions / approval); footer «این اسلاید را نگه دار» is the right save instinct.
Defects: (a) statement orphan «ببند.» alone on line 2 at 106px — the third huge one-word line in the episode; (b) three of four body texts orphan their last word («گوشی.»، «داده شود.»، «تماس.»); (c) 2×2 grid with oversized single-word titles (45px) over 23px bodies is the SaaS feature-grid skeleton; (d) middle ~35% void (points pinned with `margin-top:auto`); (e) numbers ۰۱–۰۴ Lalezar vermilion 34px at cell corners are findable but the save instruction in the foot (19px muted) is the weakest-rendered load-bearing text in the episode; (f) «نسخهٔ معتبر» jargon (see 7.1).

### 08 — Morvariz record (severity 2)
What works: statement break balanced; timeline dots + vertical rule give real chronology; row 3 («عکس را دید و سؤال پرسید») is the most human sentence in the episode.
Defects: (a) **ledger word order reversed in rows 1/2/4** (see Bidi — functional defect, must fix); (b) hollow «RECORD» ghost at 190px vermilion stroke, opacity .28, rotated −4°, floating in the void — pure decor, clipped by nothing and meaning nothing in Persian; (c) rows have a ~300px empty gap between text and pill (pill pinned to far-left edge, text right-aligned mid-cell) — dead space inside every row; (d) pill text 17px cream-on-vermilion (3.61:1 at 17px = fail); times 19px vermilion on cream (3.36:1 at 19px = fail for non-bold); (e) **narrative contradiction**: ledger times 10:40–11:00 show the technician seeing the photo at 10:45, but the scene (11:20) says he never saw it. As drawn, the ledger reads as the same case's history, not the counterfactual correct record. The slide needs an explicit «اگر روی پرونده بود» framing (see 8.1); (f) data field `morvariz.label: 'در Morvariz'` is never rendered (`morvarizSlide` hardcodes the kicker) — dead copy that should carry the framing.
Severity 2 for tells; the word-order bug is a must-fix regardless of score.

### 09 — Bench card (severity 1)
What works: best save/share object in the episode — one centred printable card, imperative checklist, first item pre-ticked vermilion. Vermilion field makes the cream card pop at thumbnail.
Defects: (a) title orphans «ببند.» on line 2 (64px); (b) three punch-hole dots float inside the card's top margin, not on an edge — binder holes that hold nothing; (c) tape only touches the card's top-right corner (acceptable, but identical beige rectangle to slide 3's floating tapes); (d) barcode footer is generic stripes with no number — tech decor; (e) the pre-ticked first box is unexplained: viewer cannot tell if it means "example" or "you are here"; (f) vertical side instruction «CUT HERE · SAVE THIS CARD · CR-004» (16px, rotated, at the right edge) is effectively invisible/clipped in the render — the save instruction exists but cannot be read; (g) checklist verbs inconsistent («ثبت است» / «پیوست شده» / «توضیح داده شده» / «ثبت است»).
Severity 1: a bench checklist is supposed to be templated; the tells are garnish-level.

### 10 — Closing (severity 2)
What works: cream-on-black quote at 92px Lalezar is the second-strongest type moment; CTA at 28px cream on black (15.64:1) is fully legible; next-episode pointer («ترخیص با یک هشدار») correctly matches CR-005's cover title — real series continuity.
Defects: (a) middle ~45% black void between CTA and ghost; (b) «CASE ROOM» ghost (236px) clipped mid-«M» at the right edge — bleed reads as accident rather than design at this crop; (c) quote is the stock negation formula (««همان قبلی» مرجع نیست؛ …») — the same not-X-is-Y shape as slide 6's note and slide 1's hook coda (playbook §5b staging tell, translated); (d) opening «» at 92px looks like «((» at thumbnail; (e) share trigger is specific and good («تیمی بفرست که رنگ را فقط تلفنی تأیید می‌کند») but no save ask accompanies it — save was asked weakly on 7 (19px foot) and invisibly on 9 (side text).

## Exact Persian replacements (old → new)

Standardisation applied throughout: object term = **«عکس مرجع»** everywhere; anchor = **«عکس دیروز»** everywhere; valid case = **«پروندهٔ فعال»** everywhere. Strings are quoted exactly as in `case-room-data.cjs`/draft.

### Slide 1 — cover
1. `کد رنگ در یک پیام بود؛ عکس مرجع در گالری گوشی دیگری. هیچ‌کدام روی پرونده نبود.`
   → `کد رنگ در یک پیام بود؛ عکس مرجع در گوشی دکتر ماند. هیچ‌کدام روی پرونده نبود.`
   (گوشی دیگری misdirects: scene 2 establishes it is the doctor's phone the technician never saw. Name him.)
2. Cover title `رنگ A2 که A1 شد` — keep (correct RTL, concrete). Do not reorder for Latin scanners.

### Slide 2 — scene
2.1 `کار ساخته شده و رنگش با آنچه دکتر در ذهن داشته یکی نیست.`
   → `کار ساخته شده و رنگش آن رنگی نیست که دکتر در ذهن داشت.`
   («یکی نیست» with «با آنچه…» is translated stiffness; the new form is how a technician actually says it.)
2.2 `…و کسی که لبهٔ کار را ساخته، آن عکس را ندیده.`
   → `…و تکنسینی که کار را ساخته بود، آن عکس را ندیده بود.`
   («لبهٔ کار» is unexplained jargon; past-perfect sequence fixes the timeline. Full lead becomes: `کار ساخته شده و رنگش آن رنگی نیست که دکتر در ذهن داشت. کد A2 روی برگه هست، اما کدام عکس مرجع؟ «همان عکس دیروز» در گوشی دکتر است و تکنسینی که کار را ساخته بود، آن عکس را ندیده بود.`)
2.3 Doctor line `رنگ همان A2 با عکس دیروز است.`
   → `رنگ همان A2 است؛ همان عکس دیروز.`
   (Current order reads as a compound «A2-with-yesterday's-photo»; new form matches spoken insistence.)
2.4 Technician line `من A2 روی برگه را دیدم.` — keep verbatim (best line on the slide).
2.5 Third strip `عکس مرجع در پرونده نبود.` — keep text; fix the missing-speaker glyph in design (D5), do not invent a speaker.

### Slide 3 — evidence 1
3.1 Title `A2 ثبت شده؛ عکس مرجع گم است` — keep words, force break (D3): line 1 `A2 ثبت شده؛` / line 2 `عکس مرجع گم است`. (Optional shorter alternative if one line is required: `A2 ثبت‌شده؛ بی‌عکس مرجع`.)
3.2 Row value `فقط در گالری گوشی` → `فقط در گوشی دکتر` (consistent owner, matches 1.1/2.2).
3.3 Row value `زیر لامپ گرم` → `زیر نور گرم لامپ` (لامپ alone reads as street lamp; نور is the operative word — the dispute is about light).
3.4 Note 1 `کد بدون تصویر مرجع، دو معنی دارد` → `کدِ تنها را هر کسی یک جور می‌خواند` (two people reading differently is the actual failure; «دو معنی دارد» is abstract. Also removes تصویر→عکس drift.)
3.5 Note 2 `«همان عکس قبلی» روی پرونده نیست` → `«همان عکس دیروز» روی پرونده نیست` (anchor standardisation).

### Slide 4 — compare
4.1 `rightTitle: 'کد + تصویر مرجع'` → `کد + عکس مرجع`; `rightTag: 'A2 + عکس'` → `عکس + A2` (matches rendered RTL order; see Bidi).
4.2 Row `تصویر مرجع / در گوشی شخصی` → label `عکس مرجع`, value `در گوشی دکتر` (owner named, term standardised).
4.3 Row `نور و شرایط / نامعلوم` → value `معلوم نیست` (spoken register consistent with the rest of the comparison).
4.4 Row `تأیید نهایی / ثبت‌شده روی نسخه` → `ثبت‌شده روی پرونده` («نسخه» alone is software jargon imported from CR-001; on this slide the contrast is برگه vs پرونده).
4.5 Verdict `رنگ بدون مرجع، سلیقه‌ای می‌شود` → `وقتی مرجع نباشد، رنگ سلیقه‌ای می‌شود` (subject restored; current form dangles).
4.6 Note `دو نفر که یک کد را دیده‌اند، لزوماً یک تصویر در ذهن ندارند.` → `دو نفر یک کد را می‌بینند، اما یک عکس در ذهنشان نیست.` (لزوماً/تصویر formality out; عکس standardised.)

### Slide 5 — root cause
5.1 Statement `مرجع رنگ از پرونده جدا بود و در گالری شخصی یک نفر ماند.`
   → `عکس مرجع روی پرونده نبود؛ در گوشی دکتر ماند و دست تکنسین به آن نرسید.`
   («یک نفر» is the vaguest possible agent — playbook C3/stranger test fails. New form names doctor + technician and the failed handoff.)
5.2 Node 02 sub `ارجاع به عکس دیروز` → `گفتنِ «عکس دیروز»` (ارجاع is memo-speak).
5.3 Node 03 label `ساخت روی برگه` → `ساخت از روی برگه` (clearer source).
5.4 Node 04 sub `رنگ A1 دیده شد` → `رنگ A1 بود، نه A2` (active, states the mismatch instead of passive دیده شد).
5.5 Break note `بین انتخاب رنگ و میز ساخت، تصویر مرجع پیوست نشد.` → `بین انتخاب رنگ و میز ساخت، عکس مرجع به پرونده نرسید.`
5.6 Verdict `رنگ را با کد و تصویر مرجع ببند.` → **delete from slide 5** (keep the sentence once, on slide 7). Replacement closing line for slide 5: `عکس مرجع نرسید؛ کار بی‌مرجع ساخته شد.` (consequence, not a third repetition of the rule).

### Slide 6 — cost
6.1 Lead `وقتی مرجع تصویری روی پرونده نباشد، هر دو طرف حق دارند و کار دوباره ساخته می‌شود.`
   → `وقتی عکس مرجع روی پرونده نباشد، دکتر و تکنسین هر کدام کار خودشان را درست می‌دانند و کار از نو ساخته می‌شود.`
   («دو طرف» is legal register; naming دکتر/تکنسین is the specific bench detail the playbook asks for. Also fixes the می‌شود orphan by length — verify break after re-render, target: line 1 `وقتی عکس مرجع روی پرونده نباشد،` / line 2 `دکتر و تکنسین هر کدام کار خودشان را درست می‌دانند` / line 3 `و کار از نو ساخته می‌شود.`)
6.2 Impact 1 `پروتز دوباره رنگ و پرداخت شد` → `پروتز را دوباره ساختند و رنگ کردند`
   («پرداخت» without qualification parses as payment to a general reader — the caption (§Caption) already proves the ambiguity. If polishing must be named: `پروتز دوباره رنگ و پرداخت پایانی شد` still parses badly; the remake form is unambiguous.)
6.3 Impact 2 `نوبت بیمار جابه‌جا شد` — keep. Impact 3 `بحث «من گفتم، تو گفتی» شروع شد` — keep (specific voice, anti-slop-positive).

### Slide 7 — rule
7.1 Point 01 text `کد رنگ روی همان نسخهٔ معتبر پرونده ثبت شود.` → `کد رنگ روی پروندهٔ فعال ثبت شود.` (one term for the valid case; see 9.1.)
7.2 Point 02 title `تصویر` → `عکس`; text `عکس مرجع به خود پرونده پیوست شود، نه به گالری گوشی.` → `عکس مرجع به همان پرونده پیوست شود، نه به گالری شخصی.` (خود is filler emphasis; گوشی needs its owner class — شخصی.)
7.3 Point 03 text `اگر نور یا شرایط عکس مهم است، همان‌جا توضیح داده شود.` → `اگر نورِ عکس مهم است، همان‌جا بنویسید زیر چه نوری گرفته شده.` (شرایط عکس is vague; the actionable fact is the light the photo was taken under. Imperative بنویسید matches bench voice better than passive داده شود.)
7.4 Point 04 text `تأیید نهایی رنگ روی پرونده ثبت شود، نه فقط در تماس.` → `تأیید نهایی رنگ روی پرونده ثبت شود، نه فقط با یک تماس تلفنی.` (تماس alone is elliptical; slides 2/10 already established the phone call.)
7.5 Statement `رنگ را با کد و تصویر مرجع ببند.` → `رنگ را با کد و عکس مرجع ببند.` + forced break (D7): line 1 `رنگ را با کد` / line 2 `و عکس مرجع ببند.`

### Slide 8 — Morvariz record
8.1 Framing (currently missing; `morvariz.label` unused): statement `کد رنگ، عکس مرجع و تأیید نهایی کنار هم روی همان پرونده می‌مانند.` → prefix counterfactual: `اگر روی پرونده بود، کد رنگ، عکس مرجع و تأیید نهایی کنار هم می‌ماندند.` — or, less invasive, set the kicker text to `ثبت درست روی پرونده · CR-004` and keep the statement. Either makes the 10:40–11:00 ledger readable as the correct-path record rather than contradicting slide 2. (Plural agreement: with «اگر روی پرونده بود» the verbs/list should read می‌ماندند if the subject is the three items — use exactly: `اگر روی پرونده بود: کد رنگ، عکس مرجع و تأیید نهایی کنار هم می‌ماندند.`)
8.2 Row texts — keep wordings (`کد A2 ثبت شد` / `عکس مرجع پیوست شد` / `عکس را دید و سؤال پرسید` / `تأیید نهایی ثبت شد`), fix storage/bidi in D8. Do not rewrite Persian to work around a rendering bug.
8.3 Footer `مرجع رنگ جای گالری شخصی، روی خود پرونده است.` → `عکس مرجع، به‌جای گالری شخصی، روی خود پرونده است.` (current sentence drops «به» and flips the term order; به‌جای is required grammar.)

### Slide 9 — bench card
9.1 Item 1 `کد رنگ روی نسخهٔ فعال ثبت است` → `کد رنگ روی پروندهٔ فعال ثبت شده`
9.2 Item 2 `عکس مرجع به همان پرونده پیوست شده` — keep (will parallel after 9.1/9.3/9.4).
9.3 Item 3 `نور و شرایط عکس توضیح داده شده` → `نور عکس توضیح داده شده` (match 7.3's narrowed claim).
9.4 Item 4 `تأیید نهایی رنگ روی پرونده ثبت است` → `تأیید نهایی رنگ روی پرونده ثبت شده`
   (Uniform «…شده» checklist fragments; drops the است/شده alternation.)
9.5 Title `قبل از ساخت، مرجع رنگ را این‌طور ببند.` → `قبل از ساخت، عکس مرجع را به پرونده ببند.` + forced break (D9): line 1 `قبل از ساخت، عکس مرجع را` / line 2 `به پرونده ببند.` (also removes the third verbatim rule repetition; ببند now appears only on 7 and 9, with different objects.)

### Slide 10 — closing
10.1 Quote `«همان قبلی» مرجع نیست؛ کد و تصویر مرجع‌اند.` → `«همان دیروز» کافی نیست؛ کد و عکس مرجع لازم است.`
    (Anchor standardised to دیروز; «مرجع‌اند» enclitic slogan dropped. Still a negation frame — accepted here once, since slides 1/3/6 negations are situational, not slogan-copy. If the series wants zero stock contrasts, alternative positive form: `مرجع یعنی کد و عکس مرجع؛ «همان دیروز» کافی نیست.` — prefer this one if only one of 10.x is adopted.)
10.2 CTA `این را برای تیمی بفرست که رنگ را فقط تلفنی تأیید می‌کند.` → `این را برای دکتری بفرست که رنگ را فقط تلفنی تأیید می‌کند.`
    (تیمی is indefinite; forwarding happens person-to-person. دکتری names the exact recipient the episode is about. If the lab-side recipient must be included: `برای دکتر یا تکنسینی بفرست که رنگ را فقط تلفنی تأیید می‌کند.` — pick one, do not keep تیمی.)

## Exact implementable design changes

Selectors refer to `case-room-zine-style.cjs` (zine override) unless a `compose-case-room.cjs` function/CSS block is named. Values are drop-in replacements.

### Global
- **G1 — size floor.** No load-bearing Shabnam text below 22px at 1080px. Exact bumps: `.fact-sheet .row` 20px→**24px** (line-height 1.5→1.55); `.ev-sheet .esub` 20→**24px**; `.cmp-row .k` 19→**22px**, `.cmp-row` 22→**24px**; `.rnode .s` 20→**22px**, `.rnode .n` 17→**22px**; `.rule-point .pd` 23→**26px**; `.mv-row .txt` 22→**26px**, `.mv-row .who` 22→**24px**, `.mv-row .pill` 17→**20px**; `.bench-foot span` 19→**22px**; `.qstrip .who` 20→**24px**; `.rail-bottom` 16→**20px**, `.rail-bottom .pg` 18→**22px**, `.case-tag` 19→**22px**. Delete `.cover-art .art-cap` (16px) or raise to 22px and move inside the art box (see D1). Lalezar two-line statements: `line-height ≥1.35` when `font-size ≤84px` (`.rule-statement` at new 88px, `.bench-title` 64px) to keep ی/ش dots clear of the next line.
- **G2 — small-text colour.** Introduce a text vermilion distinct from display vermilion: ` --acc-text:#B93412` (4.98:1 on cream) for ≥20px bold, `#A62B0C` (5.97:1) below that. Apply to: `.kicker` (slides 1,3,4,5,7), `.qstrip .who`, `.rnode .n`, `.mv-row .t`, `.rule-point .num`, `.cover .eyebrow`. Keep display fills `#E4491F` for large words/bars (slides 2 field, 6 word, 9 field, verdict bars). Cover hook bar: background `#E4491F`→**`#C63A14`** (cream on it = 4.74:1, passes normal text; still reads vermilion). Ledger pills: background `#C63A14` instead of `--acc`, or ink text on cream — do not keep cream-on-#E4491F at 17px.
- **G3 — widow control.** Add `text-wrap:balance` to `.root-statement,.rule-statement,.mv-statement,.close-quote,.cost-lead,.scene-lead,.bench-title,.cover-title`. Manual `<br>` breaks (in data strings, rendered literally) override balance where specified per slide below. Acceptance check: no display line may contain a single word that can move up.
- **G4 — grain.** `.slide:after` opacity .16→**.07** (light slides), `.z-cost:after/.z-close:after` .13→**.08**. Texture stays visible on paper fields without speckling ی/ش dots.
- **G5 — pills to paper.** `.stamp,.stamp-ink,.cmp-head .tag,.ev-sheet .code`: `border-radius:999px`→**2px**. Keep 999px only for `.mv-row .pill` (status chips in a ledger). This single change removes most of the SaaS-lozenge read.
- **G6 — shadow variety.** Per-surface offsets (keep 45° family, vary magnitude so cards stop looking stamped from one CSS rule): `.fact-sheet` shadow 9px→**7px**; `.ev-sheet` 12px keep; `.cmp-col` 8px→**6px** (left/visual-right) and **10px** (visual-left); `.mv-ledger` 10→**8px**; `.bench-card` 14→**11px**. No other shadow changes.

### Slide-specific
- **D1 (S01 cover — fill + clip).** `.cover-bottom{margin-top:auto}` → `margin-top:28px`; compensate height: `.cover-art` 392×392→**500×500px**; `.cover-facts .fact-sheet` padding 22/24/16→**26px 28px 20px**, rows padding 7px→**10px**; `.cover-ghost` bottom:38px→**210px**, opacity .13→**.20**, so «۰۰۴» sits in the middle void as a deliberate watermark instead of hiding behind the fact sheet. `.cover-stamp` bottom:-14px→**8px** (inside the card, clear of `.rail-bottom`); `.cover-facts{padding-bottom:4px}`→**30px**. Delete or raise `.art-cap` per G1. Motif `shades` in compose (`motif.shades`): tabs 104×186→**88×208**, `rx=8`→**rx=16** (rounded top only in effect is fine at this size), add hanging hole `<circle r=9>` near top centre of each tab, fills → A1 `#F1E3C8`, A2 `#E8CE9F`, A3 `#DFB57E`, B1 `#D29F66`, B2 `#BE8552` (adjacent steps ≈1.20–1.25:1 vs 1.00–1.12 now), A2 stroke stays vermilion 7px, others stroke ink 3px; **remove the star badge** and reuse its circle as a hand-drawn ring around the A2 tab (`stroke-dasharray:9 7`). Per-episode rough seed: `svgWrap(inner, seed)` with seed = episode index + 3 (currently fixed seed 7 for every episode's motif).
- **D2 (S01 thumbnail).** After D1 the shade fan is 500px (≈28% larger) and the ghost occupies the void; additionally set `.cover-title` letterforms unchanged (132px) but add `margin-top:6px` breathing from eyebrow. Do not enlarge the title further — it already fits one line at 960px max-width.
- **D3 (S03 evidence — hero object + orphan + tape).** (a) Title break: render `A2 ثبت شده؛<br>عکس مرجع گم است`. (b) `.mini-shades` restyle as a shade strip on ink: container `background:#EFE6D7`→**`#1A1713`**, padding 12/16→**14px 16px**; `.shade-tab` background `#F7F0E4`→**`#FBF5EA`**, border→**`2px solid #1A1713`** all tabs; tab swatch `<i>`: `height:38px`→**`62px`**, `border-radius:10px 10px 2px 2px`, add `::after` hole (10px circle, paper colour, top-centre) so tabs read as physical tabs standing on the black strip; fills in `evidenceVisual('shades')` array → same D1 values (`#F1E3C8 #E8CE9F #DFB57E #D29F66 #BE8552`); hot tab: border `#E4491F`→**4px**, keep `translateY(-4px)`→**-6px**. On ink, even A1 `#F1E3C8` is unmissable and A1↔A2 step is visible. (c) Tape: move both `.tape` divs **inside** `.ev-sheet` (compose `evidenceSlide`), positioned `top:-16px;right:52px;transform:rotate(-4deg)` and `top:-14px;left:64px;transform:rotate(3deg)`, size 118×32→**96×26px**, colour `#F2D486` at opacity .88. A tape that touches nothing must not render. (d) Notes: keep positions but pull toward the sheet: `.ev-note.n1{top:96px}`→relative to sheet top-right corner overlapping edge by 18px; `.n2` bottom-left overlapping by 18px (implement via offsets on `.ev-wrap`, verify no overlap with rows). (e) Row leaders: `.ev-rows .r b{min-width:170px}` keep, add `.ev-rows .r{gap:18px}`→**`gap:14px`** is not the fix — instead give `.r span{margin-inline-start:auto}` removed and let value sit adjacent to label with a dotted leader (`border-bottom` already dashed per-row; add `flex:1` spacer `<i class="leader">` only if re-render shows pairing still ambiguous — test first).
- **D4 (S04 compare — fill columns, unclip ghost).** `.cmp-row{padding:13px 0}`→**`padding:20px 0`**, font 22→**24px** (G1), `.cmp-head h3` 43px keep. `.cmp-ghost` for Persian-containing tags: `bottom:-36px`→**`bottom:6px`**, `font-size:190px`→**150px**, and if `rightTag` contains Arabic-script characters set ghost `opacity:.55`→ effectively hide by `display:none` for that column only (data-driven: skip ghost when tag contains `[\u0600-\u06FF]`). Add a bottom-anchored mini shade strip inside the visual-left (good) column under the rows: reuse D3 tab strip at 60% width so the empty half carries the episode's object instead of blank paper. Rename tag per 4.1.
- **D5 (S02 scene — clock, void, ▸).** (a) Clock hands (compose CSS `.scene-clock i`): hour hand `rotate(205deg)`→**`rotate(330deg)`** (11 o'clock), height 56px keep; minute hand `rotate(118deg)`→**`rotate(120deg)`** (:20), height 76px keep; make hour hand thicker (4px→6px) so hour/minute are distinguishable without numbers. (b) Time type: `.z-scene .scene-time{font-family:'Shabnam',sans-serif;font-weight:700;font-size:172px}` (override the Lalezar 214px) — Persian digits become Shabnam's, colon shrinks to text size, height still monumental. If series consistency forbids a non-Lalezar numeral, fallback: keep Lalezar but `font-size:214px→186px; letter-spacing:0` and accept Latin-like digits — prefer the Shabnam option. (c) Third strip: in `sceneSlide`, render no-who lines **without** the `▸` span (delete the fallback) and add class `condemn` already implied by black styling; strip keeps `padding:13px 20px 11px`. (d) Void: `.scene{gap:0}` → add `.scene-lead{margin-top:20px}` keep, `.scene-lines{margin-top:auto}`→**`margin-top:44px`**, and enlarge: `.scene-lead` 30px→**33px/lh1.8**, `.qstrip` 27px→**29px**, padding 13/20/11→**16px 22px 14px**, strip gaps 12→**16px**. Remaining slack moves below the strips (near footer) where the folio rail already sits, instead of a hole mid-slide.
- **D6 (S05 root — void, break drawing, verdict).** `.root-map{margin-top:auto}`→**`margin-top:40px`** approx via `.root{display:flex;flex-direction:column}` + `.root-map{margin-top:48px}` and `.root-verdict{margin-top:28px}` (remove auto). Enlarge: `.rnode{min-height:206px}`→**252px**, `.rnode .l` 38px keep, `.rnode .s` 20→**22px** (G1), `.break-band{margin-top:20px}`→**26px**, padding 10/18→**14px 20px**. Break connector: replace lone «✕» with a snapped thread — `.rconn.broken` content `✕`→**`⚡`? No.** Implementable without new assets: two short dashed segments (↑ from node 2 bottom-right, ↓ into node 3) via existing `.thread` repeating-gradient rotated 90°, plus keep «✕» at 28px vermilion **on** the thread midpoint. If that cannot be done cleanly in the shared renderer, minimum fix: «✕» font-size 42px→**30px** and colour `--acc-text` (G2) so it stops shouting as a multiplication sign. Verdict text per 5.6.
- **D7 (S06 cost + S07 rule breaks/sizes).** S06 lead break per 6.1 (target lines given there; also add `text-wrap:balance` per G3). `.cost-word` — cap auto-size: in `costSlide` change `Math.min(232,…)`→**`Math.min(196,…)`** and zine `.cost-word{font-size:236px}`→**196px**, so «رنگ» tail sits inside the frame with margin. `.cost-rule` width 130px height7 keep but add `margin-inline-start:auto`? No — align rule to the right edge under «اختلاف» (RTL start): add `align-self:flex-start` is LTR-biased; simplest: leave position, widen to **180px** so it connects word→text. Fill void: add bottom shade-pair motif — two 150×110px swatch chips (`#F1E3C8` labelled A1 with vermilion slash, `#E8CE9F` labelled A2) centred under impacts card, `margin-top:36px` — implement as `.cost-swatches` div in `costSlide` (episode-specific, guarded by `ep.motif==='shades'`? costSlide is generic; gate on `c.word` containing رنگ is hacky — better: add optional `cost.swatches:['A1','A2']` to this episode's data and render if present). S07: statement size 106→**88px**, lh 1.24→**1.32**, manual break per 7.5; `.rule-points{margin-top:auto}`→**`margin-top:44px`**, `.rule-point .pt` 45→**42px**, `.pd` 23→**26px** (G1), gap 14/28→**22px 28px**. Save line: `.rule-foot{font-size:19px}`→**24px**, colour `#5C5448`→**`var(--acc-text)`**, weight 700 — «این اسلاید را نگه دار» must be findable without zooming.
- **D8 (S08 ledger — bidi, gap, ghost, framing).** (a) Bidi: normalise the four `morvariz.rows[].text` strings to logical order in data (they must be exactly the strings in 8.2) **and** harden CSS: `.mv-row .txt{direction:rtl;text-align:right;unicode-bidi:plaintext}`; `.mv-row .t{unicode-bidi:isolate}` (keep `direction:ltr`). Re-render and verify each row starts (rightmost) with its first logical word — acceptance test written out because rows 1/2/4 currently fail it. (b) Gap: `.mv-row` grid `92px 26px 126px 1fr 88px`→**`84px 24px 118px 1fr auto`**; add dotted leader: `.mv-row .txt{position:relative}` + `.txt::after{content:'';position:absolute;top:60%;inset-inline-start:calc(100% + 14px);width:120px;border-bottom:2px dotted rgba(26,23,19,.35)}` — only if pill still floats; simpler acceptable alternative: move pill directly after text by making the txt+pill a flex pair (`.mv-row{grid-template-columns:84px 24px 118px 1fr auto}` + `.pill{justify-self:start;margin-inline-start:14px}` in RTL start=right, adjacent to text end… verify visually; leaders are safer). (c) Ghost: `.mv-ghost{opacity:.28}`→**`opacity:0`** on `.z-mv` for this episode (remove «RECORD» entirely; the ledger is the visual). If series requires a ghost slot, set `font-size:190px→150px;opacity:.10;-webkit-text-stroke:1.5px`. (d) Framing text per 8.1 (data `label` wired into `morvarizSlide` kicker or statement prefix). (e) Times/pills colour per G2 (`#B93412` times, `#C63A14` pill bg).
- **D9 (S09 bench).** Title break per 9.5; `.bench-title` 64px lh1.22→**1.3**. Punch holes: `.bench-punch{top:16px}`→**`top:-8px`** (straddling the top edge like real binder holes) — or remove if straddle clips; do not leave them floating inside. Side text: `.bench-side{right:-34px}`→ move inside frame: `right:6px; font-size:16px`→**22px**, `opacity:.75`→**1**, colour `--acc-fg` already; verify the rotated string is fully inside the 1080px frame after re-render (currently effectively invisible). Add horizontal save line under items (above `.bench-foot`): `ذخیره کن؛ قبل از هر سفارش رنگ نگاهش کن.` at **24px Shabnam 700 ink**, `margin-top:16px`. Barcode: keep (series furniture) but add number under bars? Skip — removing the save-line invisibility matters more; barcode is severity-1 garnish.
- **D10 (S10 closing).** Quote per 10.1, size 92px keep, lh 1.24→**1.3**. Ghost: `.close-ghost{left:-18px}`→**`left:auto;right:-24px`** is still clipped; instead `font-size:236px`→**188px** and `left:24px` so «CASE ROOM» fits as a deliberate footer watermark above `.close-bottom` rather than a sliced banner. Void: `.close-cta` max-width 860 keep; add `margin-top:28px` after rule; move `.close-bottom` up by removing spacer behaviour — `.close{display:flex;flex-direction:column}` already; insert shade-pair reminder chips (same D7 swatches, smaller 110×80) between CTA and bottom block, `margin:32px 0` — closing then ends on the episode's object, not on black emptiness.

## Caption audit

Current fa caption (draft = data `caption.fa`, identical): three paragraphs + save instruction; hashtags `#Morvariz #اتاق_پرونده #کیفیت_ساخت` (3 tags — house style ✓; no emoji bullets ✓; no markdown ✓; no banned lexicon ✓).

Defects:
1. **Count error (trust-breaking).** Paragraph 3 lists four actions (code on valid version / attach photo / describe light / record approval) then concludes «در Morvariz این سه کنار هم روی یک پرونده می‌مانند» — این سه refers to three things that do not exist. Must be «هر چهار تا» / «همهٔ این‌ها». (Slides present four rule points; slide 8 statement names three objects — کد، عکس، تأیید — which is probably where «سه» leaked from. Align caption to four actions.)
2. **«پرداخت دوباره» ambiguity** in paragraph 2 («نتیجه می‌شود اختلاف رنگ، پرداخت دوباره و بحث…») — general readers parse "paying again". Same defect as slide 6 (6.2). Replace with «ساختن دوبارهٔ کار».
3. **Verbatim slide repeat.** Paragraph 1 is slide 2's lead re-typed («یکی نیست» included). Playbook: caption expands the idea, slides summarise it. Open with the cover hook instead (1.1's corrected form), which is stronger and not used as body copy anywhere.
4. **«کارت میز آخر» is wrong.** The bench card is slide 9 of 10; slide 10 (closing) is last. «کارت میز اسلاید ۹» is accurate and also tells the reader where to swipe back to.
5. **Register mix.** Paragraph 3 mixes formal passives («ثبت شود»، «پیوست کن» imperative, «توضیح بده») — unify to the bench imperative (بنویس / بچسبان / توضیح بده / ثبت کن) which matches slides 7/9 voice.
6. **Hashtag relevance.** `#کیفیت_ساخت` is generic series filler; the episode's searchable topic is shade/reference. Recommend fa tags: `#Morvariz #اتاق_پرونده #رنگ_و_مرجع` (keep 3). en/ar/de tags in draft are acceptable, out of scope here.
7. **Disclosure check (not a proven defect).** Every slide footer carries «دادهٔ نمایشی · سناریوی ساختگی» and the draft has a `disclaimers.fa` field; whether the pipeline appends it to the published caption could not be verified from the draft JSON alone (read-only audit, no pipeline run). Implementer: confirm the disclaimer renders in the staged caption; if not, add one short line `این پرونده نمایشی است؛ اطلاعات بیمار واقعی در آن نیست.` before hashtags. Do not claim it is currently missing from the live post without that check.

### Revised fa caption (drop-in for `caption.fa` / draft `texts.fa.text`)

```
کد A2 روی برگه بود؛ عکس مرجع در گوشی دکتر ماند و تکنسینی که کار را ساخته بود آن را ندیده بود.

وقتی فقط کد ثبت شود و عکس و نورش معلوم نباشد، هر کسی یک رنگ در ذهنش دارد. آخرش می‌شود اختلاف سر تحویل، ساختن دوبارهٔ کار و بحث «من گفتم، تو گفتی».

رنگ را این‌طور ببند: کد را روی پروندهٔ فعال بنویس، عکس مرجع را به همان پرونده بچسبان، نور عکس را همان‌جا توضیح بده و تأیید نهایی را ثبت کن. در Morvariz هر چهار تا روی یک پرونده می‌مانند.

این را بفرست برای هر دکتری که رنگ را فقط تلفنی تأیید می‌کند، و کارت میز اسلاید ۹ را ذخیره کن؛ قبل از سفارش بعدی دم دستت است.
```

Hashtags (fa, separate field): `#Morvariz #اتاق_پرونده #رنگ_و_مرجع`

What changed and why, line by line: opener = corrected cover hook (names doctor/technician, past-perfect sequence — fixes defects 3, 2.1, 2.2); «پرداخت دوباره»→«ساختن دوبارهٔ کار» (defect 2); «این سه»→«هر چهار تا» (defect 1); «نسخهٔ معتبر»→«پروندهٔ فعال» and «پیوست کن»→«بچسبان» (defect 5, matches bench card's own label «ببر و بچسبان»); «کارت میز آخر»→«کارت میز اسلاید ۹» (defect 4); closing action now carries both share (forward to the doctor) and save (slide 9) because the slides themselves ask weakly (slides 7/9) — if the implementer strengthens D7/D9 save lines, the caption's last sentence can drop the save clause and keep only the forward action.

## Save / share trigger assessment

- **Save:** intended on slide 7 («این اسلاید را نگه دار», 19px muted foot — weakest placement in the episode), slide 9 (bench card object itself + invisible side instruction). The bench card is genuinely saveable (printable checklist) — the trigger fails typographically, not conceptually. D7+D9 fix placement/size.
- **Share:** slide 10 CTA is concrete, audience-specific and imperative («بفرست برای … که رنگ را فقط تلفنی تأیید می‌کند») — the strongest trigger in the episode after 10.2 names the recipient. No engagement-bait phrasing («Agree?», comment-bait) — playbook-clean.
- **Cover→save promise:** cover never hints a bench card exists at the end. One cheap addition: cover hook bar second line is currently two sentences; do not lengthen it. Instead the slide-9 save line (D9) + caption last sentence carry the promise at the moment of value. Acceptable.

## Top-5 must-fix list (in order)

1. **Kill the orphans.** Manual breaks: S03 title (3.1/D3a), S06 lead (6.1/D7), S07 statement (7.5/D7), S09 title (9.5/D9); `text-wrap:balance` globally (G3). Acceptance: no single-word display line on slides 3, 6, 7, 9 after re-render; slide 7 body orphans (گوشی./داده شود./تماس.) gone via longer lines at 26px (G1/D7).
2. **Fix slide 8 ledger order + framing.** Normalise row strings (8.2) + `.txt{direction:rtl;unicode-bidi:plaintext}` (D8a); verify each row's rightmost token is its first logical word; add counterfactual framing (8.1/D8d) so 10:45 doesn't contradict slide 2. This is the only must-fix that changes meaning, not just polish.
3. **Make A1 vs A2 visible (S03 + cover motif).** Ink strip + bordered standing tabs + darkened stepped fills (D1/D3b). Acceptance: at arm's-length phone view, A1/A2/A3 steps are distinguishable without reading labels; hot A2 ring/border still locates the registered code.
4. **Caption truth fixes.** «این سه»→«هر چهار تا», «پرداخت دوباره»→«ساختن دوبارهٔ کار», «کارت میز آخر»→«کارت میز اسلاید ۹», opener hook (revised caption above). Also fix the same «پرداخت» word on slide 6 (6.2) — caption and slide must change together.
5. **Object integrity pass.** Cover stamp unclipped (D1), slide-3 tapes moved onto the sheet (D3c), slide-2 clock hands corrected to 11:20 (D5a), slide-4 ghost unclipped/hidden (D4), slide-9 punch holes on the edge + side save text inside frame (D9). Acceptance: every decorative object touches/points at the thing it decorates; clock time == headline time.

Next tier (do in same re-render, not blocking alone): G1 size floor, G2 dark-vermilion text colour, G5 pill radius, G4 grain reduction, D7/D10 void-fill swatches, term standardisation replacements (§Replacements throughout).
