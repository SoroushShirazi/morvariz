# Review 019 — Visual Designer / Composition Critic (Agent 06)

**Episode:** CASE ROOM CR-019 «دسترسی‌ها و نقش‌ها» — *کلید کار دست کیست؟*
**Scope:** Composition only — balance, dead space, hierarchy, focal point, rhythm across the 10 slides, colour/contrast, `access` motif quality, intentionality of evidence/compare/rule/bench layouts, slide 06 cost word, slide 10 ghost/footer, mobile-equivalent legibility.
**Inspected:** `Morvariz-Content-Studio/03-Processed-Assets/posts/fa/case-room/cr-019-access/01.jpg … 10.jpg` at full size (1080×1350) and downscaled to 375 px wide (mobile-equivalent, 375×469). Pixel measurements below are from the rendered JPEGs, not estimates.
**Series baseline compared:** `cr-018-finale` (01, 04, 06, 10), `cr-017-files` (03), `cr-012-count` (06), `cr-010-price` (06), plus `compose-case-room.cjs` (incl. `motif.access` L559–572, `costSlide` L798–817, frame L593–603) and `case-room-zine-style.cjs`.
**Note:** No repo files were edited except this document.

---

## 1. Bottom line

**Visual design score: 7.5 / 10.**

The set is recognisably CASE ROOM and the editorial voice is intact: bone paper, one vermilion accent, ink text, Lalezar poster word, taped sheets, dashed rules. 06 (cost poster), 07 (rule), 09 (bench card) and 08 (ledger) are the strongest compositions. The failures are local and mostly measurable:

1. **06 cost word is now the outlier of the series** — 1018 px wide, only **15 px** from the left trim (series peers leave 230–345 px of left negative space). It is not conceptually overpowering, but it is physically oversized for the frame and erases the series' left-hand breathing room.
2. **01 `access` motif: the key collides with the padlock body** — the rotated key shaft/teeth are buried in the lock's right-bottom corner; the lock keyhole reads as a pin/magnifier. The padlock alone reads fine at 375 px.
3. **10 closing bottom-left is congested and repetitive** — ghost `CASE ROOM` ends ~20 px above the dashed rule, and the string `CASE ROOM` appears **four times** in the bottom 150 px (ghost, brand, brand-foot, rail); `قسمت بعد` appears twice (micro-label + headline prefix).
4. **03 evidence sheet is half-empty with wrapped role labels** — `تکنسین جدید` and `لیست قیمت` break onto two lines inside a 64 px column that was sized for timestamps (`۱۷:۰۲`), and ragged right-aligned bubbles leave 35–45 % of the sheet blank on the left.
5. **04 compare has 260 px voids top and bottom, and ghost words brush the last-row dividers.**
6. **Orange slides 02 / 09 have weak footer + case-tag contrast on mobile** — blended `rgba(26,23,19,.6)` on `#E4491F` measures ≈ **2.7:1**, below AA for 17–19 px text.

None of these are concept-level; with the five CSS/data tweaks in §4 the set is an 8.5+.

### Dimension scores

| Dimension | Score | Verdict |
|---|---|---|
| Balance & dead space | **6.5 / 10** | 01, 04, 06 and 10 each carry a 200–340 px empty band that isn't earning its space the way 09's centred card does. 05 and 07 distribute their gaps as intentional three-beat posters. |
| Hierarchy & focal point | **8.5 / 10** | Every slide has one unambiguous focal element; type scale is consistent and phone-readable. 06's focal element is *too* large relative to its frame; 04's focal point (pink column vs verdict) is slightly split. |
| Rhythm across the 10 | **8.0 / 10** | Paper → orange → paper×3 → ink → paper×2 → orange → ink. Three consecutive paper slides (03–05) are carried by the orange broken node and red verdict; 06/09 orange and 10 ink give clear beats. |
| Colour & contrast | **7.0 / 10** | Cream-on-orange is 3.6:1 — passes only as large text; the small footers and case-tags on 02 and 09 fall to ≈2.7–3.1:1. Everything on paper and ink is 4.6–9:1. |
| `access` motif quality | **6.0 / 10** | Padlock silhouette is bold and legible at 375 px; key is tangled with the lock body, the keyhole reads as an orange pin, and the dashed arc on the lock flank is unmotivated. Motif appears only on 01 although the rule slide literally says «کلید». |
| Evidence / compare / rule / bench intentionality | **6.5 / 10** | **Rule 8.5** (clean 2×2, only orphan lines + duplicate brand stamp), **Bench 8.5** (best card of the set), **Compare 6.5** (works, but voids + ghost collision + highlight stops a row early), **Evidence 5.5** (reads as an unfinished chat mock, not an access log). |
| Mobile-equivalent scale (375 px) | **7.0 / 10** | Titles and verdicts hold up very well. 06 word touches the edge (5 px margin), 02/09 footer is murky, 08 ledger rows drop to ≈8 px, 04 row text ≈7.6 px, 03 role labels wrap. |

---

## 2. Slide-by-slide verdict

| # | Slide | Visual score | Pass / Fix | Findings (measured) |
|---|---|---|---|---|
| 01 | Cover | **6.5** | **Fix** | Title, orange hook band and fact sheet are strong; hierarchy is textbook. **Failures:** (a) **key/lock collision** — key bow overlaps the lock's right border, shaft bottom lands ≈(439,491) inside the lock rect (152–448 × 280–512), teeth poke out at the corner, reads as a lollipop jammed into the padlock; (b) **cover-stamp vs `CR-019`** — stamp bottom/shadow at y≈1018 grazes the cap-height of `CR-019` at y≈1022; (c) **ghost `۰۱۹`** is 90 % hidden behind the fact sheet, leaving only a pale half-dome at x≈290–385, y≈955–1015 that reads as a stray blob; (d) ~345 px dead band between hook (ends y≈590) and art top (y≈938) — series-typical on cr-018, but amplified here by the 2-line title. |
| 02 | Scene | **7.0** | Pass with fixes | Poster energy is right: 180 px time + clock reads at a glance, cream lead card and three staggered qstrips read clearly, dark third strip is a good punchline. **Weaknesses:** two ~230 px orange voids (place chip y≈358 → lead box y≈588; lead box bottom y≈800 → first qstrip y≈1034) make the middle feel uncomposed rather than deliberate. **Contrast:** rail-bottom (17 px) and `.end` (15 px) on orange ≈2.7:1; case-tag cream @ 0.85 opacity on orange ≈3.1:1 at 19 px/500 — both under AA and visibly faint at 375 px. |
| 03 | Evidence | **5.5** | **Fix** | Sheet tilt, tape, pill stamp `بی‌نام` and the two black notes with orange drop shadow are good collage. **Failures:** (a) `.chatline .t` is 64 px wide, so `تکنسین جدید` and `لیست قیمت` wrap to 2 lines (`پذیرش`, `ترخیص` stay 1 line) — ragged label column, obvious at 375 px; (b) bubbles are content-width, so the left ~40 % of the sheet interior is blank and the bubble edges end at five different x positions — looks like a half-built chat mock, not a dossier exhibit; (c) the visual metaphor is wrong for «حساب‌های مشترک» (an access log / account history, not a conversation). |
| 04 | Compare | **6.5** | **Fix** | Correct RTL order (bad column right), pink highlight rows + red values pop, `≠` medallion works, orange verdict bar is the strongest element. **Failures:** (a) **260 px dead band** between kicker (y≈103) and cards top (y≈380), and **265 px** between card bottom (y≈890) and verdict (y≈1157) — the grid is `flex:none` inside `space-between`, so it floats as a narrow strip; (b) ghost `مشترک` / `شخصی` (Lalezar 110 px, `bottom:6px`) top strokes collide with the last-row dashed divider and the descenders of `دسترسی نامشخص` / `فقط امکانات پرتال` (milder than cr-018's 170 px ghost, still noisy); (c) pink highlight column stops after row 3 while row 4 is still the "worse" option (`bad:false`) — highlight logic looks unfinished. |
| 05 | Root | **8.0** | Pass | Best information slide. Statement (3 lines, 60 px) → 4-node chain → dashed break band → red verdict reads as three intentional beats with ~130–180 px gaps that feel rhythmic, not empty. Broken orange node is an instant focal point, `✕` connector placement matches the broken flag, arrows read right-to-left correctly. **Polish:** node 02 `ورود تکنسین جدید` wraps to **3 lines** (`ورود / تکنسین / جدید`) and makes that node the type outlier; node 03 wraps to 2. 33 px label size or a 2-word label fixes it. |
| 06 | Cost poster | **7.5** | **Fix** | Loud, confident, on-brand. Lalezar vermilion on `#171512` = 4.6:1, passes as large text; impact card tilt, cream drop shadow and halftone dots read well. **See §3(a):** word bbox x=15…1033 (1018 px) — 15 px left margin, 31 px inside the slide padding — while cr-010/cr-012/cr-018 leave 235/285/345 px. Also a ~140 px black void between the orange rule (y≈610) and the lead/card block (y≈755), and impact-card second lines (orphan `شد` / `گذاشت` / `شد`) start flush under the bullet instead of hanging-indented. |
| 07 | Rule | **8.0** | Pass with fixes | Strongest typographic poster after 06: balanced 2-line statement (92 px), clean 2×2 grid with orange numerals, good paper/ink contrast. **Fixes:** (a) `CASE ROOM` is printed twice in the bottom-left corner — rule-foot `b` (24 px, y≈1254) directly above rail-bottom `CR-019 · CASE ROOM` (y≈1304); (b) orphan single words end three of four descriptions (`شود.`, `دارند.`, `…لابراتوار.`) — `text-wrap:balance` or a tighter sentence fixes all four. |
| 08 | Morvariz record | **7.5** | Pass with polish | Ledger is credible and dense in a good way: timeline rail through dots, role pills, orange times, strong statement. **Issues:** (a) `.mv-ghost` (`RECORD`, bottom:340px) sits entirely behind the opaque ledger card — invisible, dead decoration; (b) ~190 px gap kicker→statement and ~178 px statement→ledger (series airy rhythm, acceptable); (c) mobile legibility watch: ledger copy renders at 24 px → ≈8.3 px at 375 px, the densest text in the set. |
| 09 | Bench card | **8.5** | Pass with polish | Best-composed card: centred tilted sheet on flat vermilion with tape at top-right, checkboxes, 4 single-line items, bold 2-line title. The ~270 px orange space above and below reads as intentional poster margin because the card is symmetric and full-bleed within its frame. **Nits:** `.bench-side` side-strip is effectively invisible (clipped at right edge + cream at 0.75 opacity on orange); bench-foot is right-heavy (short text only, empty left half after `.bar` was hidden); orange footer contrast same as 02. |
| 10 | Closing | **6.5** | **Fix** | Quote (84 px, 3 lines) and CTA are strong; dark spread closes the episode with weight. **See §3(b):** bottom 150 px is crowded and repetitive — ghost `CASE ROOM` ends y≈1200, only ~20 px above the dashed rule at y≈1222, sits directly above brand `CASE ROOM` (y≈1232) and foot `CASE ROOM / اتاق پرونده · ۰۱۹` (y≈1272), and rail `CR-019 · CASE ROOM` (y≈1304). Headline `قسمت بعد: پرونده‌های تازه از اتاق پرونده` repeats the micro-label `قسمت بعد` and runs 31 chars at 36 px. ~200 px void between quote (ends y≈590) and rule (y≈808) is the price of `space-between` with a short quote. |

**Slides ≥ 8.0:** 05 (8.0), 07 (8.0), 09 (8.5). **Borderline 7.5:** 06, 08, 10. **Below 7:** 01 (6.5), 03 (5.5), 04 (6.5) — 03 is the weakest slide visually.

---

## 3. Direct answers to the three targeted questions

### (a) Is the slide 06 cost word overpowering?

**Verdict: right idea, wrong size for this frame — it is not "too loud", it is too wide.**

Measured on `06.jpg` (orange pixel bbox, y 250–520): **x = 15…1033, width 1018 px**, height 270–462.

| Episode | Cost word | Visible chars | Rendered width (from JPEG) | Free left negative space |
|---|---|---|---|---|
| cr-019 | `حساب مشترک` | 10 | **≈1018 px** | **≈15 px** (breaks 40 px padding) |
| cr-010 | `فاکتور سؤال‌دار` | 14 | ≈805 px | ≈235 px |
| cr-012 | `اختلاف آخر ماه` | 14 | ≈750 px | ≈285 px |
| cr-018 | `ایستادن` | 7 | ≈700 px | ≈345 px |

Root cause: `compose-case-room.cjs` L800–801 computes `wordSize = 940 / (visible × 0.44)` (a metric calibrated for Estedad), emits an inline `!important` size of **213 px**, and the zine layer then renders the word in **Lalezar**, whose measured advance is **0.472 em/char** (`حساب مشترک` = 472.3 px at 100 px → 1006 px at 213 px). At 375 px wide the word spans x≈5…361: it literally touches the left edge on mobile. The 236 px rule in `case-room-zine-style.cjs` L164 is overridden by the inline size here, so this is a JS auto-fit bug, not a CSS one.

- **Is the orange word itself overpowering the message?** No. 4.6:1 contrast passes for large text, the shadow is subtle, the rule anchors it, and 06 is supposed to be the poster beat of the set. The body copy below is still legible at 375 px.
- **What does hurt:** (1) edge-to-edge bleed kills the series' signature left negative space; (2) ~140 px empty black between rule (y≈610) and body (y≈755) while the top half is wall-to-wall letters makes the slide top-heavy; (3) orphan second lines in the impact card (`شد`, `گذاشت`, `شد`) start flush under the bullet instead of hanging under the text.

**Fix:** change the factor in `compose-case-room.cjs` L801 from `0.44` to **`0.50`** (`940 / (visible × 0.50)`): 10 chars → **188 px** → width ≈ 888 px, left margin ≈ 150 px, right margin 40 px — lands between cr-010 and cr-018, and scales safely for 14-char words (134 px → ≈ 706 px). Optionally reduce `.z-cost .cost-rule{margin:14px 0 0}` and let the void sit in one place (`grid` → note) rather than three.

### (b) Does the slide 10 ghost `CASE ROOM` text or footer clash?

**Verdict: yes — not an overlap, but a crowding + repetition clash that is worst at 375 px.**

Full-size measurements (crop 0–1080 × 980–1350):

- Ghost glyph box: y ≈ 1065–1200, x ≈ 55–820 (`bottom:110px`, `opacity:.42` on `#E4491F`).
- CTA: y ≈ 990–1045 (ends 20 px above ghost top — okay).
- Dashed `close-bottom` rule: y ≈ 1222 → **only ~20 px clear gap** under the ghost; the ghost's baseline sits in the same visual band as the footer.
- Bottom-left stack, top to bottom: ghost **`CASE ROOM`** → brand **`CASE ROOM`** (24 px) → brand foot **`CASE ROOM / اتاق پرونده · ۰۱۹`** (starts with `CASE ROOM` again) → rail **`CR-019 · CASE ROOM`**. Four `CASE ROOM` strings in 235 px of vertical space; at 375 px they collapse into one grey-orange clump.
- Right side: micro-label `قسمت بعد` sits directly above headline `قسمت بعد: پرونده‌های تازه از اتاق پرونده` — the prefix is printed twice, and the 36 px orange line is long enough to fill the whole right column at 375 px, visually competing with the brand block.

**Fix (CSS + data, both cheap):**
- `case-room-data.cjs` L1113: `next: 'پرونده‌های تازه از اتاق پرونده'` (drop `قسمت بعد: `); optionally shorter `'پرونده‌های تازهٔ اتاق پرونده'`.
- `case-room-data.cjs` L1114: `foot: 'اتاق پرونده · پروندهٔ ۰۱۹'` (drop the leading `CASE ROOM / `).
- `case-room-zine-style.cjs` L220: `.close-ghost{font-size:120px !important; bottom:134px !important; opacity:.28 !important; left:14px !important}` → glyph box ≈ y 1044–1152, giving ~70 px clear gap above the dashed rule and no competition with the orange headline. (Raising `bottom` without shrinking would collide with the CTA at x 600–820.)

### (c) Motif quality — the new `access` padlock/key SVG

- **Padlock (`compose-case-room.cjs` L561–565):** shackle + rounded body + accent keyhole reads cleanly at 1080 and 375 px, sits centred with the series' rough-edge filter, and the hand-drawn weight matches `filephone` / `record`. Good.
- **Key (L566–569):** **broken.** Drawn after the lock but rotated `+24°` about `(472,418)`; the shaft runs from `(472,410)` to ≈`(439,491)`, which lands *inside* the lock rectangle (x 152–448, y 280–512), so the lower shaft disappears into the padlock's bottom-right corner while two teeth nubs poke out to the right. The bow (r=32) also overlaps the lock's right border. Result: key reads as a second small magnifier/lollipop attached to the lock rather than a key. The reference motif language (e.g. `sign`, `filephone`, `ledger`) keeps props *separated* with a dashed connector; the `access` key is the only one that intersects its main object.
- **Keyhole (L563–564):** circle r=30 + 72 px vertical stroke in accent reads as an orange pin/magnifier handle at small size; a shorter stem with a flared base (classic keyhole) or a filled keyhole shape would read faster.
- **Dashed arc (L570):** `M196 292 Q150 338 198 386` is a 110 px dotted "C" on the lock's left flank with no informational job — it reads as a stray smile. Remove, or replace with something meaningful: **open the shackle** (right leg stops ~60 px above the body) so the padlock reads "unlocked / shared login" — a one-line change that turns a closed lock icon into the episode's actual risk.
- **Placement / series role:** motif only appears on 01. That is series convention, but 07's headline «هر نقش، فقط کلید کار خودش را دارد» is the one slide begging for a small 40–56 px key glyph inline beside the statement or as a watermark — a cheap cross-slide callback that would raise the motif score from 6 to 7+.

**Suggested replacement for the key group (SVG coords in the 600×600 viewBox, keep clear of the lock x≤448 and of art-cap top y≥505):**

```svg
<!-- key to the right of the padlock, bow at (502,352), shaft swings away from the lock -->
<g transform="rotate(-14 502 352)">
  <circle cx="502" cy="352" r="30" fill="none" stroke="var(--acc)" stroke-width="7"/>
  <path d="M502 382 V510 M502 468 H542 M502 492 H530" fill="none" stroke="var(--acc)" stroke-width="7"/>
</g>
```

At −14° the shaft end lands at ≈(541,507) and the bit tip at ≈(581,505) — inside the 600 viewBox, 40 px clear of the lock body, and the accent colour separates key from lock at 375 px. (Verify right-edge clipping after render; if tight, use bow `(490,346)`, r=28 and −12°.)

---

## 4. Top fixes, ranked by score impact

All line numbers are in `Morvariz-Content-Studio/00-Brand-System/templates/`.

### 1. Slide 06 — right-size the cost word (JS, one number)
- `compose-case-room.cjs` L801: `* 0.44` → `* 0.50`. Result 188 px / ≈888 px wide / ≈150 px left margin.
- Optional: `.z-cost .cost-impacts .imp{padding-inline-start:20px; text-indent:-20px}` equivalent for the bullet hanging indent (or `align-items:baseline` with the dot as a positioned marker) so wrapped lines hang under the text, not under the bullet.

### 2. Slide 01 — unjam the key, open the lock, clean the cover furniture
- `compose-case-room.cjs` L559–572: replace key group with the −14° accent key above; delete the dashed arc (L570) or open the shackle; optionally swap keyhole stem for a flared keyhole.
- `case-room-zine-style.cjs` L81: `.cover-stamp{top:-24px !important}` (and/or `.fact-sheet .fhead{padding-top:8px}`) so the stamp stops grazing `CR-019`.
- `case-room-zine-style.cjs` L70: the ghost `۰۱۹` blob above the fact sheet — either move the ghost into the empty middle band (e.g. `top:640px; bottom:auto; right:36px; left:auto; font-size:250px; opacity:.09`) which simultaneously dresses the 345 px dead band, or hide it for this episode. Series-wide benefit for cr-018 too.

### 3. Slide 10 — de-duplicate the footer and pull the ghost back
- Data L1113/L1114 as in §3(b); CSS L220 as in §3(b). Removes 2 of 4 `CASE ROOM` strings, removes 1 of 2 `قسمت بعد` strings, opens ghost-to-rule gap from ~20 px to ~70 px.

### 4. Slide 03 — make the evidence sheet look finished
- CSS (add to zine layer): `.z-ev .chatline .t{width:104px !important; white-space:nowrap; font-size:18px !important}` and `.z-ev .chatline .b{flex:1; text-align:right}` → role labels stop wrapping, bubbles become full-width log rows with one clean left edge and the sheet interior is filled.
- Data alternative (L1035, L1037): shorten `تکنسین جدید` → `تکنسین` and `لیست قیمت` → `قیمت` (fits 64 px), but still apply `flex:1` to the bubble.
- Longer term: replace `visual:'chatrows'` with a proper log/`steps`-style visual so the metaphor matches «حساب‌های مشترک».

### 5. Slide 04 — kill the two 260 px voids and the ghost collision
- CSS: `.z-cmp .cmp-grid{flex:1 1 auto !important; align-items:center}` + `.z-cmp .cmp-col{min-height:560px !important}` + `.z-cmp .cmp-row{padding:24px 0 !important}` → cards grow ~50 px and centre in the freed space; top/bottom voids drop from ~260 px each to ~100–120 px.
- CSS L137: `.cmp-ghost{bottom:-28px !important; font-size:100px !important; -webkit-text-stroke-color:rgba(26,23,19,.12) !important}` → ghost tucks under the card edge with `overflow:hidden` cleanly cutting it, no contact with last-row dividers.
- Data L1054: set the `پرتال کلینیک` row `bad: true` so the pink block runs the full height of the bad column (matches the 3-of-4 highlighted rhythm and removes the "why did the highlight stop?" beat).

### 6. Slides 02 / 09 — fix contrast on orange surfaces
- `case-room-zine-style.cjs` after L236: `.z-scene .rail-bottom, .z-bench .rail-bottom{color:rgba(26,23,19,.88) !important}` and `.z-scene .case-tag, .z-bench .case-tag{color:#1A1713 !important; opacity:.88 !important}`. Dark ink on `#E4491F` is 4.5:1 — the disclaimer `دادهٔ نمایشی · سناریوی ساختگی` is the last thing that should be faint on mobile.

### 7. Slide 07 — drop the duplicate brand, balance the orphans
- `.z-rule .rule-foot b{display:none !important}` and `.z-rule .rule-foot{justify-content:flex-start !important}` (or keep label at right only).
- `.z-rule .rule-point .pd{text-wrap:balance}` → removes `شود.`, `دارند.` single-word line endings.

### 8. Slide 05 — tame node 02's 3-line wrap
- `.z-root .rnode .l{font-size:33px !important}` or data L1064: `ورود تکنسین جدید` → `ورود تکنسین` (the sub already says `با حساب همکار`).

### 9. Slide 08 — make the ghost visible and useful
- `.z-mv .mv-ghost{top:148px !important; bottom:auto !important; left:14px !important; font-size:116px !important; opacity:.24 !important}` → sits in the 190 px gap between kicker and statement as intentional texture instead of hiding behind the ledger.
- Optional data trim for mobile density: row 4 text → `حساب پرتال فقط امکانات پرتال را دارد` (the internal-lab clause already lives in 07 pt 4).

### 10. Slide 09 — tidy the two dead nits
- `.z-bench .bench-side{right:6px !important; color:#1A1713 !important; opacity:.65 !important}` (or `display:none`) so the strip is either visible on orange or gone.
- `.z-bench .bench-foot{justify-content:flex-end !important}` so the single footer line doesn't float against a blank left half.

---

## 5. What works — keep

- **Type system:** Estedad display / Shabnam body / Lalezar poster word is disciplined; no slide has more than two type colours plus accent.
- **Slide 06 as concept:** giant Lalezar word + tilted impact card + cream shadow is the best poster beat in the set; only the measure needs fixing.
- **Slide 07 statement:** `هر نقش، فقط کلید کار خودش را دارد.` at 92 px with balanced two-line break is the visual and verbal high point of the episode.
- **Slide 09 bench card:** centred, taped, checkboxes, single-line items, generous symmetric margin — the most "save this" object.
- **Slide 05 chain:** broken orange node + `✕` + dashed break band + red verdict explains the whole failure in one glance; the 4-up strip still reads at 375 px.
- **Slide 08 ledger:** timeline rail, dots, time / who / what / pill columns are coherent and instantly scannable at full size.
- **Palette rhythm:** two orange anchor slides (02, 09) and two ink slides (06, 10) keep the five paper slides from feeling flat.

---

## 6. Regenerate & verify

```powershell
node Morvariz-Content-Studio/00-Brand-System/templates/compose-case-room.cjs --only=cr-019-access
# expect: cr-019-access: 10 slides, <KB>  (no OVERFLOW WARNINGS; exit code 0)
```

Checklist after fixes (re-inspect 06, 01, 10, 03, 04 at 1080 and 375 px):
- [ ] 06 word bbox left edge ≥ 100 px at 1080 (currently 15 px); no overflow warning.
- [ ] 01 key fully clear of lock rect (x > 470 in viewBox); no glyph clipped at right edge; `CR-019` has ≥8 px clearance under the stamp; no pale ghost dome behind/above the fact sheet.
- [ ] 10 ghost bottom ≥ 60 px above dashed rule; `CASE ROOM` visible at most twice (ghost texture + brand sign-off); `قسمت بعد` appears once.
- [ ] 03 no role label wraps to a second line; bubble left edges align (or full-width rows).
- [ ] 04 cards sit within ~120 px of kicker and verdict; ghosts do not touch last-row divider; row 4 highlight decision applied consistently.
- [ ] 02 / 09 footer + case-tag sampled ≥ 4.5:1 against orange.
- [ ] 07 single brand in bottom-left; no single-word orphans in rule points.
