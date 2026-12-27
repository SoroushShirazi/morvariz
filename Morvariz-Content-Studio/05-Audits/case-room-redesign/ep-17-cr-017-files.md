# EP-17 — CR-017 «فایلی که فقط در گوشی توست» — obsessive anti-AI-slop redesign audit

- Episode: `cr-017-files`, پروندهٔ ۰۱۷, Vol 3 ochre (`#C8891B`, fg `#1B1712` — `VOLUMES[2]` in `compose-case-room.cjs:881`)
- Sources read in full: all 10 renders `03-Processed-Assets/posts/fa/case-room/cr-017-files/01.jpg…10.jpg`; episode entry `case-room-data-extra.cjs:1009-1132`; draft `tools/social-studio/content/drafts/2026-12-29-case-room-017-files.json`; `.agents/skills/anti-slop-instagram/SKILL.md` + `references/anti-slop-playbook.md`; `compose-case-room.cjs` (motifs `filephone:536`, `chatrows:592`, frame/volumes) and `case-room-zine-style.cjs` (all 225 lines).
- Shared files were read-only. Nothing else was edited. This file is the only output.
- Phone-size math used below: a 1080px slide shown at ~390px feed width scales ×0.36. So 28px ≈ 10px on screen, 22px ≈ 8px, 20px ≈ 7px, 17px ≈ 6px, 16px ≈ 6px.

## 1. Overall verdict

**Verdict: DO NOT SHIP AS-IS — one redesign pass required. Concept 8/10, execution 4/10.**

The idea is genuinely good and episode-specific: a file that lives only on one person's phone is not part of the case. The bench card (slide 9) is a real saveable artifact, the cover title and the «دنبال فایل» poster (slide 6) land, and the palette discipline (ink on ochre, cream on ink) works at display sizes.

But the execution is the series template wearing ochre, and at episode level it fails the playbook's own tests:

1. **The rule sentence is printed four times.** Slide 3 note n1 («فایلی که به پرونده پیوست نشده، بخشی از کار نیست»), slide 5 verdict and slide 7 statement are the *same verbatim sentence*, and slide 4's note is a fifth paraphrase. Repetition is doing the work that new evidence should do. This is the single strongest AI tell in the episode.
2. **Every slide is bottom-pinned with a vacant centre.** Slides 2, 3, 5, 6, 7, 8, 10 all push their content into the top and bottom thirds and leave 40–55% of the frame empty ochre/cream/black. One void is negative space; eight is a layout formula (`margin-top:auto` on every block). The eye learns the rhythm by slide 4 and stops reading.
3. **Two rendering defects shipped because QA exempts them.** Slide 1's fact-sheet and stamp are clipped at the bottom edge, and slide 10's ghost reads «CASE ROOM» with the M cropped off-canvas («CASE ROON»). `compose-case-room.cjs:905-909` sets `contentOverflow` to 0 for cover/close pages, so the check that should catch exactly this is switched off for exactly these two slides.
4. **Slide 4 highlights the wrong column.** The pink `.bad` wash (`case-room-zine-style.cjs:129`, `.cmp-col.right .cmp-row.bad`) lands on the *good* («متمرکز») column because DOM-right is visual-left in RTL. The correct side looks like the error.
5. **Ochre text on cream fails contrast everywhere it is used small.** `#C8891B` on `#FBF5EA`/`#F3EBDD` ≈ **2.6:1** — below the 3:1 large-text floor, far below 4.5:1 for body. Affected: slide 2 speaker labels, slide 5 verdict (62px!), slide 5 node numbers, slide 7 point numbers, slide 8 ledger times and kicker. (Ink on ochre ≈ 5.9:1 and ochre on near-black ≈ 6.0:1 both pass — the palette is fine, the *usage on paper* is not.)
6. **Micro-type is below phone legibility on nearly every slide** (see §3): footer 16px, timestamps 17px, pills 17px, fact rows 20px. At ×0.36 these are 6–7px — texture, not text.

What survives the deletion test: cover title, slide 2 scene-time, slide 5 statement, slide 6 word + lead, slide 7 statement (once), slide 9 checklist, slide 10 quote. What could be deleted without loss: slide 3's two black sticky notes (they restate the rule), slide 8's «تصمیم‌ها» claim (never set up), every ghost watermark, and the footer of slide 7.

## 2. AI-tell severity per slide (0 = editorial/human, 1 = mild, 2 = clear template/AI, 3 = severe slop or publish-blocking defect)

| Slide | Beat | Severity | One-line reason |
|---|---|---:|---|
| 01 | Cover | **2** | Strong title over a clipped fact-sheet, cropped stamp and a stock phone icon in a void |
| 02 | Cold open | **2** | Clock hands contradict ۱۷:۱۰; «سه… سه… سه» chant; 45% empty ochre centre |
| 03 | Evidence 1 | **2** | Chat rows squeezed into the right third of an empty sheet; rule restated as a sticky note |
| 04 | Comparison | **3** | Pink error-wash on the *correct* column; columns 60% empty with cropped ghost words |
| 05 | Cause map | **2** | Perfect 4-box flow grid; verdict repeats slide 7 verbatim, in failing ochre-on-cream |
| 06 | Cost poster | **2** | Equation-slogan note («= زمان دوباره»), widow line, bottom half pure black void |
| 07 | Rule | **3** | Statement is slide 5's verdict word-for-word; third point orphaned in a 2-col grid; «این اسلاید را نگه دار» save-bait |
| 08 | Morvariz record | **2** | Generic perfect ledger table; «تصمیم‌ها» scope-creep; ghost RECORD watermark; owners contradict slide 2 |
| 09 | Bench card | **1** | Best slide: real checklist. Only the pre-ticked box and stock barcode read generic |
| 10 | Closing | **2** | Giant ghost cropped to «CASE ROON»; 45% void; CTA omits the manager who asked the question |

**Episode severity: 2/3, publish-blocking on slides 1, 4, 7, 10.**

## 3. Cross-cutting typography findings (applies to all slides)

**Fonts are correctly applied** — Lalezar display + Shabnam body via the zine override (`case-room-zine-style.cjs:16,28-37`), no Estedad/Vazirmatn regression in the visuals. ZWNJ joins render correctly everywhere I checked: «می‌مانند» (08), «برنمی‌دارد» (09), «هیچ‌کس» (10), «گوشی‌ها», «نسخهٔ». Shabnam's ezafe hamza in «پروندهٔ» is crisp at body sizes. No broken letter joins, no bidi scrambled words except the deliberate Latin islands noted below.

**Lalezar at text sizes is the problem, not Lalezar at display sizes.** Lalezar's Persian digits are Latin-shaped sticks: at 214px «۱۷:۱۰» reads by context, but the node numbers «۰۱…۰۴» (slide 5, Shabnam 17px) and point numbers «۰۱…۰۳» (slide 7, Lalezar 34px ochre) collapse to orange specks at phone size — the ۰ is a dot, the ۱ is a hairline. Lalezar's چ dots and پ dots also merge into single blobs below ~40px. Shabnam digits («۱۷:۰۲» in slides 3/8) are unambiguous Persian at the same nominal size, which makes the episode's digit system feel like two fonts arguing.

**Digit-system inconsistency:** headers/pagination use Persian digits (Shabnam, clear); scene-time and rule numbers use Lalezar (muddy); `CR-017` Latin appears isolated in pills (correct) but also mid-sentence in slide 7's footer («اتاق پرونده · CR-017 · این اسلاید را نگه دار») where it should be «پروندهٔ ۰۱۷». Pagination «۱۰ / ۷» reads correctly for a Persian viewer but will be screenshotted as «10/1» by anyone reading LTR — acceptable, house style, do not change.

**Sizes that fail on a phone (all from `case-room-zine-style.cjs`):**

| Element | Current | On phone | Fix |
|---|---:|---:|---|
| `.rail-bottom` footer (incl. «دادهٔ نمایشی» disclaimer) | 16px | ~6px | 20px |
| `.case-tag` header | 19px | ~7px | 22px |
| `.fact-sheet .row` (slide 1) | 20px | ~7px | 24px, or cut rows (§4.1) |
| `.ev-sheet .esub` | 20px | ~7px | 23px |
| `.chatline .t` timestamps | 17px | ~6px | 21px |
| `.cmp-row .k` | 19px | ~7px | 23px |
| `.rnode .n` numbers | 17px | ~6px | 22px |
| `.mv-row .t` times / `.mv-row .pill` | 19px / 17px | ~7/~6px | 22px / 20px |
| `.bench-foot span`, `.close-next span` | 19px / 18px | ~7px | 22px / 21px |
| `.art-cap` (slide 1) | 16px | ~6px | 20px or delete |

**Ochre-on-cream text fix (one token, many slides):** introduce a dark-ochre text token `#7A4E00` (≈6.3:1 on `#F3EBDD`) and use it for *text* on paper surfaces only — `.kicker` on `.z-paper`, `.qstrip .who` on cream strips, `.rnode .n`, `.rule-point .num`, `.mv-row .t`, `.break-band .bl`, `.mv-kicker span`. Keep `#C8891B` for fills, rules, shadows, and text on ink/ochre. Slide 5 verdict needs the stronger treatment in §4.5.

**Orphan/widow line-breaks (all must be fixed or explicitly accepted):** slide 3 «نسخهٔ مرجع» wraps «مرجع» alone; slide 5 verdict leaves «نیست.» alone on line 2; slide 6 lead leaves «بفرستند.» alone; slide 7 statement leaves «نیست.» alone on line 3; slide 8 statement leaves «می‌شوند.» alone on line 3. Three consecutive slides (5, 7, 8) ending on a lone right-aligned word is a rhythm tell in itself.

**Formulaic fake collage:** rotations are applied by component formula, not by composition — `.rnode:nth-child(even/odd)` ±1° (`zine-style:141-142`), `.qstrip:nth-child` rotations (`:90-92`), every sheet `-1.2°`, every card `rotate(-1.6°)`. At <1° the tilt is invisible at phone size, so the strips read as *misaligned*, not *pasted*. Either commit (≥2° with tape actually touching the element) or straighten. Slide 3's two tape pieces float in empty air not touching the sheet or either note — pure decoration, fails the deletion test.

## 4. Slide-by-slide findings

### 4.1 Slide 01 — Cover (severity 2)

**Hook:** Thumbnail-legible. «فایلی که فقط در» / «گوشی توست» in Lalezar 132px survives a 180px grid crop; ink on newsprint has huge contrast. This is the best headline in the episode and the only element doing thumbnail work.

**Defects:**
- The middle ~35% of the frame (below the ochre hook bar, above the bottom block) is empty newsprint. The eye falls off the cover here.
- **Bottom block is clipped.** The fact-sheet runs into the footer rail; the black stamp «پروندهٔ ۰۱۷ · دفتر سوم» is half-hidden behind the sheet and the rail; caption «سند مصور · دادهٔ نمایشی» (`.art-cap`, 16px) is cut by the sheet edge. Root cause is the QA exemption in §1.3, not the data.
- The `filephone` motif (slide-1 bottom-right) is a stock icon-cloud drawing: perfect rounded rect `rx=26`, image-mountain glyph inside, three grey lines. At thumbnail size it is a 20px smudge; at full size it is the most generic object in the episode. The rough filter (`svgWrap`, scale 5) does not save a shape this simple.
- Fact-sheet rows («ژانر / سندها / وضعیت / سری») are series boilerplate at 20px — unreadable at thumbnail, low-information at full size. They identify the series to someone already looking at the series.
- Cover-hook copy: «پرونده چند تکه بود، نه یک پرونده» is the stock «نه X» contrast the playbook bans (§5b), and «در گالری بود، اسکن در پیام» drops every owner, making it vaguer than the caption version of the same sentence.
- Pale ghost «۰۱۷» (340px, opacity .13) peeks behind the sheet as three unexplained beige blocks.

**Text fix:**
- old: `عکس رنگ در گالری بود، اسکن در پیام، فرم در لپ‌تاپ شخصی. پرونده چند تکه بود، نه یک پرونده.`
  new: `عکس رنگ در گالری گوشی تکنسین، اسکن در پیام پذیرش، فرم روی لپ‌تاپ پذیرش. برای یک کار، هر تکه یک جا بود.`

**Design changes (exact values):**
- `.cover-title` 132px → **118px**, line-height 1.14 → **1.08** (buys back ~90px of vertical room; title stays thumbnail-legible).
- `.cover-art` 392×392 → **344×344**; replace the `filephone` phone with three torn slips (see motif note below) or crop the phone: `rx 26 → 6`, add a hand crack polyline `M380 120 L430 200 L408 262` stroke-width 5, and a low-battery rect. Preferred: new motif — three rotated paper slips labelled عکس رنگ / اسکن / فرم converging on a folder outline with a broken (✕) link, same ink/ochre strokes.
- Fill the void with content, not decoration: three torn slips between hook bar and bottom block, each ~260×64px, cream `#FBF5EA`, 2px ink border, ochre left bar 8px, Shabnam bold 24px ink text (عکس رنگ ـ گالری گوشی / اسکن ـ پیام شخصی / فرم ـ لپ‌تاپ شخصی), rotations −3°/+2°/−1°, overlapping by 12px.
- `.fact-sheet` padding 22/24 → **18/20**, `.row` padding 7px → **5px**, font 20px → **23px**; delete the «سندها» row (redundant with the footer pagination on every slide).
- `.cover-stamp`: `bottom:-14px` → **`bottom:10px`** with `z-index:6` so the full pill sits inside the sheet area, never touching the rail. `.art-cap`: font 16px → **20px**, `bottom:0` → **10px**, and give it `background:#FBF5EA; padding:2px 8px` (same treatment as `.art-index`) so the sheet can never slice through it.
- `.cover-ghost`: delete for this episode, or `opacity:.13 → .08` and move fully behind the title block (`bottom:38px → top:120px`) so it stops reading as stray tape.

### 4.2 Slide 02 — Cold open, ochre scene (severity 2)

**What works:** «۱۷:۱۰» at 214px Lalezar on ochre is a genuine poster moment; ink-on-ochre contrast ≈5.9:1; the cream lead card (30px Shabnam) is the most legible body text in the episode.

**Defects:**
- **The clock disagrees with the time.** CSS rotations are 118°/205° (`compose:119-120`); 17:10 needs hour ≈155° and minute = 60°. The drawn hands show roughly 4:35. Nobody who reads the big time and glances at the clock will trust the scene — a classic generated-image inconsistency, here in CSS.
- Chant rhythm: «سه نفر سه فایل مختلف را از سه کانال» — three identical quantifiers in one clause is the rule-of-three default the playbook flags. The content *is* three things; name them instead of counting them.
- «هیچ‌کدام روی پرونده نبوده» — singular auxiliary against a plural antecedent; spoken Persian tolerates it, print should not.
- Centre void: lead card ends at ~40% height, speaker strips are pinned to the bottom. ~450px of flat ochre between them.
- Speaker labels تکنسین/پذیرش in ochre on cream ≈2.6:1 at 20px — fail. Manager strip (cream on ink) passes and is the only strip whose label colour was thought about.
- The three `qstrip`s are identical rectangles with invisible <1° rotations; the stagger (`margin-right:36/72px`) reads as a rendering offset, not collage.

**Text fixes:**
- old: `برای ساختن یک کار، سه نفر سه فایل مختلف را از سه کانال فرستاده‌اند. هیچ‌کدام روی پرونده نبوده. وقتی نسخهٔ جدید می‌رسد، معلوم نیست کدام تکه مال کدام نسخه است.`
  new: `برای یک کار، سه فایل از سه راه آمد: عکس رنگ از گوشی، اسکن از پیام، فرم از لپ‌تاپ. هیچ‌کدام روی پرونده نبود. نسخهٔ جدید که رسید، معلوم نبود هر تکه مال کدام نسخه است.`
- old: `کدام‌شان مال نسخهٔ آخر است؟` new: `کدام فایل مال نسخهٔ آخر است؟` (gives «کدام‌شان» an explicit antecedent; the manager now asks about files, not people)

**Design changes:**
- Clock: hour hand `height:56px; transform:…rotate(155deg)`, minute hand `height:76px; rotate(60deg)` (swap the current lengths — minutes are longer), centre dot keep. One-line CSS change in `.scene-clock i`.
- `.qstrip .who` colour on cream strips → **`#7A4E00`**; strip rotations −.5°/.7°/−.3° → **straighten to 0°** and keep only the stagger, or commit to −1.8°/+1.4°/−1.2°. Straight is cleaner here because slide 9 already carries the tilted-card beat.
- Pull `.scene-lines` up: `margin-top:auto` → **`margin-top:56px`**, and grow `.scene-lead` 30px → **32px** line-height 1.85 → **1.9** so the card occupies the space the auto-margin was wasting. The thinning ochre field at the bottom then reads as the desk surface the strips sit on.
- `.scene-time` keep Lalezar 214px, but add `font-feature-settings` nothing — instead accept it: at 214px the Persian digits read by the colon. Do not shrink it.

### 4.3 Slide 03 — Evidence 1, «فایل‌ها رسیدند، به پرونده نرسیدند» (severity 2)

**What works:** the title is a real antithesis with episode-specific nouns, and «پیوست‌های نمایشی — بدون داده واقعی» honestly labels the demo (keep).

**Defects:**
- The `chatrows` block occupies only the right ~45% of the sheet; the left 55% is blank paper inside a bordered sheet. A sheet that is half empty looks unfinished, not minimal.
- Timestamps at 17px Shabnam grey are ~6px on a phone — the one column that carries the «timeline of neglect» story is illegible.
- Last row key wraps: «نسخهٔ» / «مرجع» alone on line 2 (orphan, §3).
- Both black sticky notes restate conclusions already on slides 1, 2, 4, 5, 7. Note n1 is the rule sentence verbatim (§1.1). Notes that only summarise are decoration.
- Two tape rectangles float off-sheet in the empty top area; neither touches paper.
- «چند تکه» ochre pill at top-left floats opposite the kicker with nothing to anchor it.

**Text fixes:**
- old (row key): `نسخهٔ مرجع` → new: `نسخهٔ درست`; old (row value): `قابل تشخیص نیست` → new: `معلوم نیست` (shorter: kills the wrap, echoes slide 2's natural verb)
- old (note n1): `فایلی که به پرونده پیوست نشده، بخشی از کار نیست` → new: `پیام شخصی، جای پرونده نیست` (evidence-specific; the rule now appears once, on slide 7)
- old (note n2): `پیام شخصی با رفتن گوشی از بین می‌رود` → new: `با عوض‌شدن گوشی، اسکن هم از بین می‌رود`

**Design changes:**
- `.chatline` → `width:100%`; `.chatline .b` add **`flex:1; white-space:nowrap`**; `.chatline .t` font 17px → **21px**, width 56px → **72px**, colour `#645B4F` → **`#4F473D`**.
- `.ev-sheet` width 884px keep; add `min-height:520px` so the sheet itself stops looking like a title with a footnote.
- Delete both `.tape` divs on this slide (or move them onto the sheet's top corners with `z-index:6` and rotations −4°/+3° so they visibly hold paper). Deletion is the honest fix.
- Sticky notes: keep n1's position, change n2 rotation −2° → **−3.5°** and offset `left:-22px → -34px` so the two notes stop forming a symmetrical pair — symmetry is the tell.

### 4.4 Slide 04 — Comparison, «دو جای نگه‌داشتن فایل» (severity 3)

**Defects (worst slide in the episode):**
- **Wrong-side error wash** (§1.4): pink `#F7D3C4` + `#9E2A0E` text currently marks «پیوست نسخهٔ فعال / روی همان پرونده / قابل دیدن برای تیم» — the good states — as alarming. A viewer who reads colour before words learns the opposite of the slide.
- Both columns are ~950px tall with content in the top third. The bottom 60% of each column is blank paper with a giant cropped ghost word («پراکنده» right, «متمرکز» left, 190px Lalezar outline, sliced by the column edge). It looks like a page that failed to load.
- Row labels are duplicated verbatim down both columns (عکس رنگ / اسکن / فرم / نسخهٔ مرجع ×2) — eight lines to say four things.
- Owner drift: slide 3 said فرم is on «لپ‌تاپ پذیرش»; this slide says «لپ‌تاپ یک نفر». The caption says «لپ‌تاپ یک نفر دیگر». Pick one canonical owner map (see §6) — the episode currently has three.
- The ≠ medallion is good; the verdict bar is good. Everything between the heads and the verdict is wasted frame.

**Text fix:**
- old (row فرم, scattered value): `لپ‌تاپ یک نفر` → new: `لپ‌تاپ پذیرش` (matches slide 3's log; see caption harmonisation in §6)

**Design changes:**
- **Fix the wash side:** in `case-room-zine-style.cjs:129` change `.cmp-col.right .cmp-row.bad` → **`.cmp-col.left .cmp-row.bad`** (DOM-left renders visual-right = the «پراکنده» column), and set the corresponding good-side text colour explicitly `#1A1713` so nothing else inherits the red.
- Kill the void: `.cmp-grid{flex:1}` → **`flex:0 0 auto`**; `.cmp-col{min-height:560px}`; `.cmp-row` font 22px → **27px**, padding 13px → **20px 0**, `.k` 19px → **23px** colour `#7A4E00`? No — `.k` is muted ink `#645B4F`, keep, just enlarge. `.cmp-head h3` 43px → **48px**.
- Ghosts: `.cmp-ghost` font 190px → **118px**, `bottom:-36px` → **`bottom:14px`**, stroke opacity .16 → **.10**, `left:14px` → keep so «پراکنده» is fully inside the column (it is ~7 glyphs × ~95px ≈ 665px > column ~430px, so it *will* crop — set `font-size:clamp` alternative: 118px still crops; use **96px** ≈ 540px… still crops. Honest fix: `.cmp-ghost{display:none}` on `z-cmp` for this episode. A cropped ghost is worse than no ghost.)
- Verdict bar: keep, but `transform:rotate(-.7deg)` → **rotate(-1.4deg)** so it reads as pasted over the columns rather than aligned under them.

### 4.5 Slide 05 — Cause map (severity 2)

**What works:** statement is strong («…هیچ‌کدام به نسخهٔ پرونده گره نخوردند» — «گره خوردن» is a real workshop metaphor, keep the verb family); broken node in ochre with ink text passes contrast; break-band is well set.

**Defects:**
- Verdict repeats slide 7 word-for-word (§1.1) **and** prints it in ochre on cream at 62px ≈ 2.6:1 — the episode's most important sentence on this slide is its least legible.
- 40% void between statement and node row (`margin-top:auto` again).
- Nodes are a perfect 4-up grid with formula ±1° tilts; arrows are bare system glyphs «←»/«✕» at 42px — the ✕ between nodes 02–03 is ochre on cream (2.6:1) at small size.
- Node 02 collapses two files («اسکن و فرم») into one box with a conflated sub, breaking the 1-file-1-box logic the map claims.
- Node numbers ۰۱–۰۴ at 17px ochre-on-cream: illegible (§3).
- Verdict orphan: «نیست.» alone on line 2.

**Text fixes:**
- old (statement): `فایل‌ها از کانال‌های شخصی آمدند و هیچ‌کدام به نسخهٔ پرونده گره نخوردند.` → new: `هر فایل از یک کانال شخصی آمد و به نسخهٔ پرونده وصل نشد.`
- old (verdict): `هر فایل تا به پرونده پیوست نشود، بخشی از کار نیست.` → new: `هیچ‌کدام از فایل‌ها به یک نسخهٔ مشخص وصل نبودند.` (mechanism, not the rule — the rule now lives only on slide 7)
- old (node 02 sub): `پیام و لپ‌تاپ شخصی` → new: `پیام شخصی و لپ‌تاپ شخصی`
- old (node 03 sub): `کدام تکه مال کدام؟` → new: `کدام فایل، مال کدام نسخه؟`

**Design changes:**
- `.root-verdict`: colour `var(--acc)` → **`background:#C8891B; color:#1B1712; padding:14px 20px 10px; display:inline-block`** (same treatment as the broken node — the verdict *is* the broken link). Contrast becomes ≈5.9:1 and the orphan «نیست.» problem disappears with the new shorter text.
- `.root-map` `margin-top:auto` → **`margin-top:72px`**; `.rnode` min-height 206px → **188px**; broken node add `transform:translateY(14px) rotate(-1deg)` so the break physically drops out of line.
- `.rnode .n` colour → **`#7A4E00`**, font 17px → **22px**; `.rnode .s` 20px → **23px**.
- `.rconn` replace text glyphs with inline SVG 34×34, stroke `#1A1713` width 5 round caps (arrow) / stroke `#C8891B` width 6 (✕ on cream is still low contrast at 5px stroke — use ink stroke with ochre ✕? No: draw ✕ in `#7A4E00`).

### 4.6 Slide 06 — Cost poster, «دنبال فایل» (severity 2)

**What works:** 236px ochre Lalezar on near-black is the second-best poster moment in the episode; lead in cream 31px is clean. The three consequences are real workflow costs, not invented numbers (no fake specificity — good).

**Defects:**
- Bottom ~55% of the frame is empty black. Unlike slide 2 (ochre field reads as desk), black void reads as missing content.
- Lead widow: «بفرستند.» alone on line 3, right-aligned — an orphan word carrying the whole action of the sentence.
- Note «فایل گم‌شده = زمان دوباره» — «زمانِ دوباره» is not a Persian noun phrase anyone says (AI equation-slogan grammar), and the `=` imports spreadsheet logic into a poster.
- Impacts card is small relative to its column and floats top-left; «مجبور شد» is bureaucratic filler.

**Text fixes:**
- old (lead): `وقتی فایل‌ها در گوشی‌ها پخش باشند، هر بار باید از چند نفر خواست دوباره بفرستند.` → new: `وقتی فایل‌ها پیش چند نفر جداست، هر بار یکی باید دوباره بفرستد.`
- old (impact 3): `کلینیک مجبور شد فایل را دوباره بفرستد` → new: `کلینیک فایل را دوباره فرستاد`
- old (note): `فایل گم‌شده = زمان دوباره` → new: `فایلِ گم‌شده یعنی جست‌وجوی دوباره`

**Design changes:**
- `.cost-lead` max-width → **480px**, font 31px → **33px** (new shorter text + wider measure kills the widow).
- `.imp` font 25px → **29px**, padding 10px → **16px 0**; `.cost-impacts` padding 18/22 → **24px 26px 18px**.
- Fill the black: re-enable halftone for cost only — `.z-cost .halftone{display:block; opacity:.16}` (base class already positioned `left:-20px; bottom:70px; 520×220`, dots `var(--acc)` 11px grid). It is currently suppressed globally at `zine-style:55`.
- `.cost-note` keep at bottom but add the ochre rule already present (`border-top`) — no change except text.

### 4.7 Slide 07 — Rule (severity 3)

**Defects:**
- Statement is slide 5's verdict **verbatim** (§1.1). Two poster lines saying the identical sentence three slides apart is the episode announcing it has run out of evidence.
- 45% void between statement and points (`margin-top:auto`).
- Points grid: 2 columns, 3 points → point 03 drops to row 2 right alone, leaving the bottom-left quadrant empty. It reads as a missing fourth point, not as asymmetry.
- Point numbers ۰۱/۰۲/۰۳ ochre-on-cream at 34px Lalezar ≈2.6:1 — large-size floor failed.
- Footer «اتاق پرونده · CR-017 · این اسلاید را نگه دار» — Latin CR-017 mid-Persian-sentence, plus a generic save instruction that competes with slide 9's save trigger (§5). Two different slides asking to be saved = neither is the save.
- «ذخیره شوند» (point 01) is passive SaaS voice; point 02 «وصل شود» repeats point 01's verb.

**Text fixes:**
- Statement: **keep here, delete from slide 5** (see §4.5). No change to the string itself — it is the best sentence in the episode.
- old (point 01 text): `عکس، اسکن و فرم روی همان پرونده ذخیره شوند.` → new: `عکس، اسکن و فرم، روی همان پرونده بمانند.`
- old (point 02 text): `هر فایل به نسخهٔ مشخصی از پرونده وصل شود.` → new: `هر فایل به شمارهٔ نسخه‌اش وصل شود.`
- old (point 03 text): `کسی که کار را می‌سازد همان پیوست درست را ببیند.` → new: `کسی که کار را می‌سازد، فایلِ همان نسخه را ببیند.`
- old (rule footer, renderer string): `اتاق پرونده · CR-017 · این اسلاید را نگه دار` → new: `اتاق پروندهٔ ۰۱۷` (delete the save bait and the Latin island; slide 9 owns the save)

**Design changes:**
- `.rule-points` → **`grid-template-columns:repeat(3,1fr); gap:18px 28px`**; `.rule-point .pt` 45px → **40px**; `.pd` 23px → **22px** line-height 1.65 keep.
- `.rule-points` `margin-top:auto` → **`margin-top:64px`**; `.rule-statement` 106px → **96px** line-height 1.24 keep — statement + points now occupy the upper two-thirds and the bottom third is honest breathing room above the footer, instead of a hole in the middle.
- `.rule-point .num` colour → **`#7A4E00`**.
- Add a hand underline under the statement: element after `.rule-statement`, `width:46%; height:6px; background:#C8891B; transform:rotate(-1deg); margin-top:22px` — fills the gap with one deliberate stroke instead of nothing.

### 4.8 Slide 08 — Morvariz record (severity 2)

**Defects:**
- Kicker is Latin micro-copy («ONE CASE RECORD · CR-017 / MORVARIZ») — engineering-dossier vestige from the base CSS, in ochre at 32px on cream (contrast fail, §3), switching language mid-episode for no content reason.
- «تصمیم‌ها» appears here for the first time: the episode is about *files*; decisions were never shown, sent, or lost. Scope-creep by template (the ledger slot always claims files+versions+decisions).
- «از کانال‌های شخصی جدا می‌شوند» — vague passive; جدا شدن از کانال is not an observable state.
- Footer tautology: «فایل‌های کار روی خود کار می‌مانند» — کار روی کار. The subject should be پرونده.
- Ledger is a perfect 4-row SaaS table with formulaic pills. Row owners contradict slide 2: slide 2's scan lives in پذیرش's phone; slide 8 has کلینیک attaching both scan and shade photo. In the corrected world the clinic *sending* is plausible, but the episode never marks the change of hands.
- Ghost «RECORD» outline at bottom:320px, rotated −4°, stroke ochre opacity .28 — a stock watermark sitting in the void, cropped close to the left edge. It says «template» louder than any word on the slide.
- Times in ochre 19px on cream ≈2.6:1; pills 17px ≈6px on phone.
- Statement orphan: «می‌شوند.» alone on line 3.

**Text fixes:**
- old (statement): `فایل‌ها، نسخه‌ها و تصمیم‌ها روی همان پرونده می‌مانند و از کانال‌های شخصی جدا می‌شوند.` → new: `فایل‌ها روی همان پرونده می‌مانند؛ عکس، اسکن و فرم کنار نسخهٔ خودشان.`
- old (footer): `فایل‌های کار روی خود کار می‌مانند، نه در گالری و پیام شخصی.` → new: `فایلِ کار روی خودِ پرونده می‌ماند، نه در گالری و پیام شخصی.`
- old (row 2 who): `کلینیک` → new: `تکنسین`; old (row 2 text): `عکس مرجع رنگ پیوست شد` → new: `عکس رنگ به پرونده پیوست شد`
- old (row 4 text): `فقط نسخهٔ فعال و پیوست‌هایش را دید` → new: `نسخهٔ فعال و پیوستش را دید`

**Design changes:**
- Kicker: replace Latin string with Persian `ثبت روی پرونده` in Shabnam bold **24px**, colour `#1A1713`, keeping only «MORVARIZ» as the brand word. (Renderer change in `mvSlide` label field — data already has `label:'در Morvariz'`; the Latin line is generated, check `compose:800s` mvSlide.)
- `.mv-ghost` → **`display:none`** for `z-mv` when the statement is ≥3 lines. If the series needs the ghost, move it to `bottom:210px`, font 190px → **150px**, opacity .28 → **.16**, `left:-16px` → **24px** so R is never near the crop.
- `.mv-row` padding 13px → **17px 18px**; `.txt` 22px → **24px**; `.who` 22px → **23px**; `.t` colour → **`#7A4E00`**, font 19px → **22px**; `.pill` font 17px → **20px**, padding 2/11 → **4px 12px**.
- `.mv-statement` 60px → **64px** line-height 1.42 → **1.35** (new shorter text should now fit 2 lines, killing the «می‌شوند.» orphan by construction).
- Pull `.mv-ledger` up: `margin-top:auto` → **`margin-top:48px`**; the freed bottom space goes to the footer line, which is the slide's actual conclusion.

### 4.9 Slide 09 — Bench card (severity 1 — best slide)

**What works:** the only slide designed to be saved, at the moment of use («قبل از شروع ساخت»). Ochre field + cream card + ink type has the best contrast discipline in the episode; checklist items are concrete, checkable, and episode-specific (shade photo / scan+design file / form+approval / no personal-chat files). This is the utility the whole carousel earns.

**Defects (minor but real):**
- First box is pre-ticked in ochre, other three empty. As an instruction card («چک کن» = *you* check) a pre-ticked first item reads as «someone already did item 1 only» — a state, not a template. As a completed example it should tick all four. Currently it is neither.
- Item 3 is a fragment («فرم و تأیید به نسخهٔ درست وصل است» — nominal, no verb agreement with items 1/2/4 which are clauses). Item 4 «تیم از پیام شخصی فایل برنمی‌دارد» lacks the را, so «فایل برنمی‌دارد» momentarily parses as «doesn't lift a file».
- Barcode strip bottom-right is stock decoration (perfect repeating gradient) with no content reason.
- Title verb «چک کن» is workshop anglicism — acceptable lab register, but «ببین» is more natural print Persian and sets up the save action better. (Judgment call; flagged, not forced — see replacement below.)
- Tape piece at top-right is correctly attached here (unlike slide 3) — keep.

**Text fixes:**
- old (title): `قبل از شروع ساخت، این چهار خط را چک کن.` → new: `ساخت را شروع نکن؛ اول این چهار خط را ببین.`
- old (item 2): `اسکن و فایل طراحی روی همان پرونده است` → new: `اسکن و فایل طراحی، هر دو روی همان پرونده‌اند`
- old (item 3): `فرم و تأیید به نسخهٔ درست وصل است` → new: `فرم به نسخهٔ درست وصل است و تأیید شده`
- old (item 4): `تیم از پیام شخصی فایل برنمی‌دارد` → new: `تیم فایل را از پیام شخصی برنمی‌دارد`

**Design changes:**
- Untick all boxes for this episode: override `.bench-item:first-child .box:after` → **`display:none`** under a `z-bench-files` class (blank card = the reader's own checklist = the save). If the integrator prefers the «completed example» reading instead, tick all four — but pick one; the current 1-of-4 is the worst reading.
- Replace `.bench-foot .bar` barcode with a rotated stamp: Shabnam bold **20px**, text `قبل از ساخت`, border 3px solid `#C8891B`, ink text, `transform:rotate(-6deg)`, padding 4px 12px. Same visual weight, now carrying content.
- `.bench-item .bt` 28px keep; `.bench-foot span` 19px → **22px**.

### 4.10 Slide 10 — Closing (severity 2)

**What works:** quote «فایلی که در گوشی توست، فردا مال هیچ‌کس نیست.» mirrors the cover exactly — a real bookend. Cream on ink contrast is excellent; the ochre rule + right-border CTA are clean.

**Defects:**
- **Ghost cropped:** «CASE ROOM» outline at 236px nowrap runs off the right edge; M is missing, leaving «CASE ROON» — reads as a typo on the final slide of the episode. Same QA-exemption root cause as slide 1 (§1.3).
- 45% void between CTA and ghost; the slide's bottom half is a watermark, not content.
- CTA «این را برای پذیرش و تکنسین‌ها بفرست.» omits مدیر — the person who asked the episode's central question on slide 2. The share instruction blames the two roles who *hold* the files and excludes the role who *owns* the problem (and who is likeliest to be the account's viewer).
- «قسمت بعد» teaser at 18px grey («پروندهٔ پایانی: پرونده‌ای که فردا هم هست») — ochre title on black passes, but the label is ~6px on a phone.

**Text fix:**
- old (cta): `این را برای پذیرش و تکنسین‌ها بفرست.` → new: `این را برای پذیرش، تکنسین و مدیر بفرست.`

**Design changes:**
- `.close-ghost` font-size 236px → **118px**, `left:-18px` → **`left:24px`** (≈9 glyphs × ~105px ≈ 945px < 1000px content width — fits with margin). Verify by eye after re-render; the acceptance test is «the M is fully inside the frame».
- `.close-quote` 92px → **100px**, line-height 1.24 → **1.3**, max-width 950px → **880px** (new CTA is one line; quote keeps 2 lines, no orphans).
- `.close-cta` 28px → **32px**.
- `.close-next span` 18px → **21px** colour keep `#BDB2A2`.
- Optional, only if the void still bothers after resizing: move the ghost up behind the CTA (`bottom:78px → 300px`, opacity .42 → **.22`) so the empty middle has a faint ground instead of nothing.

## 5. Save / share trigger audit

The episode currently has **three competing actions**: slide 7 footer («این اسلاید را نگه دار» — save), slide 9 checklist (implicit save, named in caption), slide 10 CTA (send). Playbook: one natural action per surface, and the bench card is the only genuinely saveable object in the set.

Consolidated instruction:
- **Slide 7:** delete the save text (§4.7). The rule is for reading now.
- **Slide 9:** the save. Caption names it (§6). Blank checkboxes (§4.9) make it *usable*, which is what gets saved.
- **Slide 10:** the send, expanded to include مدیر (§4.10). Forwarding to the person who hoards the file is the loop the whole episode describes — the CTA should model it.

Cover thumbnail hook, summarised: title passes, everything else on slide 1 fails at thumbnail size (hook bar text 28px → ~5px at grid size; phone motif → smudge; fact rows → noise). That is acceptable *if* the title carries it — it does — but the clipped bottom block is visible even at thumbnail size as a black bar eating the stamp, which reads as a rendering error in the feed. Fix priority is the clip, not the motif.

## 6. Caption audit (fa) + revised caption

**Current fa caption** (data `caption.fa`, identical in draft `texts.fa.text`):

> عکس رنگ در گالری گوشی تکنسین است، اسکن در پیام شخصی پذیرش و فرم در لپ‌تاپ یک نفر دیگر. برای ساختن یک کار سه فایل از سه کانال رسیده، اما هیچ‌کدام به خود پرونده وصل نیست. وقتی نسخهٔ جدید می‌رسد، معلوم نیست کدام تکه مال کدام نسخه است.
>
> فایلی که به پرونده پیوست نشود، با عوض شدن گوشی یا رفتن یک نفر از بین می‌رود و بقیه مجبورند دوباره دنبالش بگردند. نسخهٔ اشتباه هم راحت‌تر وارد تولید می‌شود.
>
> در Morvariz عکس‌ها، اسکن‌ها و فرم‌ها به همان نسخهٔ پرونده پیوست می‌شوند تا کسی که کار را می‌سازد همان نسخهٔ درست را ببیند.
>
> اسلایدها را ببین و کارت میز آخر را ذخیره کن.
>
> `#Morvariz #اتاق_پرونده #پیوست_پرونده`

**Findings:**
1. **No hook.** Line 1 is the slide-2 lead retyped (and line 1's first clause is the cover hook retyped). Per playbook §4/§7 the caption must *expand* the slides, not repeat them; the first line must earn the tap on its own. A reader who saw the cover has already read this caption.
2. **«سه فایل از سه کانال» again** — the same chant as slide 2. Counting is not specificity; naming the three owners/channels is.
3. **Owner contradiction:** caption says فرم is on «لپ‌تاپ یک نفر دیگر»; slide 3's log says «لپ‌تاپ پذیرش». Canonical map for the whole episode (adopt everywhere): **عکس رنگ ← گالری گوشی تکنسین · اسکن ← پیام پذیرش · فرم ← لپ‌تاپ پذیرش.**
4. **«کارت میز آخر» is factually wrong** — the bench card is slide 9, not the last slide. Sloppy referent in the one line that asks for the save.
5. **Double imperative ending** («اسلایدها را ببین و … ذخیره کن») — generic engagement phrasing; also competes with slide 10's send (§5). One action: save the card.
6. **Unverified capability claim (flag, do not silently keep):** «به همان نسخهٔ پرونده پیوست می‌شوند» asserts attachment *to the exact case version*. I cannot verify from content files whether Morvariz attachments bind to a version or only to a case. Before publishing, check against the product; if it is case-level only, the honest sentence is «روی همان پرونده می‌مانند». The revised caption below uses the case-level phrasing — swap back only if version-binding is a real, demonstrable capability.
7. Hashtags: 3, house style, topically exact («پیوست_پرونده» is the episode's keyword). **Keep unchanged.** No emoji, no markdown — compliant.
8. Alt texts (draft): slides 3 and 9 alt texts omit their actual content (slide 3 alt carries only title/subtitle, not the four rows; slide 9 alt carries only the title, not the checklist — the one slide a screen-reader user most needs verbatim). Expand both when re-rendering. (Listed here because the integrator will touch the draft anyway; alt-text strings themselves are inside the read-only draft.)

**Revised fa caption (replacement for `caption.fa` / draft `texts.fa.text`, hashtags unchanged):**

> ساعت ۱۷:۱۰، عکس رنگ هنوز در گالری گوشی تکنسین است؛ اسکن در پیام پذیرش، فرم روی لپ‌تاپ او. کار شروع شده، اما پرونده هنوز هیچ‌کدام از این سه فایل را ندیده است.
>
> نسخهٔ جدید که می‌رسد، کسی نمی‌داند عکسِ دیروز مال کدام نسخه است. فایلِ وصل‌نشده به پرونده با عوض‌شدن گوشی یا نبودنِ یک نفر گم می‌شود و کلینیک باید آن را دوباره بفرستد؛ گاهی هم نسخهٔ اشتباه وارد تولید می‌شود.
>
> برای همین در Morvariz عکس، اسکن و فرم روی همان پرونده می‌مانند، تا کسی که کار را می‌سازد فایلِ همان نسخه را ببیند — نه فایلی که در گوشیِ یک نفر جا مانده است.
>
> کارتِ میزِ اسلاید ۹ را ذخیره کن؛ قبل از ساخت، همان چهار خط را یک بار نگاه کن.

What changed and why: line 1 is now a scene with a clock and three named owners (hook + canonical map, no counting chant); paragraph 2 keeps the two real consequences (lost file, wrong version to production) in causal order; paragraph 3 states the Morvariz behaviour at case level (see finding 6) with the contrast the episode actually earned; the close is one action, names the correct slide (۹, Persian digit), and ties the save to the bench-card verb («نگاه کن») used on slide 9 itself.

## 7. Consolidated old → new Persian strings (for the integrator's data edit)

| # | Where | Old → New |
|---|---|---|
| 1 | 01 hook | `عکس رنگ در گالری بود، اسکن در پیام، فرم در لپ‌تاپ شخصی. پرونده چند تکه بود، نه یک پرونده.` → `عکس رنگ در گالری گوشی تکنسین، اسکن در پیام پذیرش، فرم روی لپ‌تاپ پذیرش. برای یک کار، هر تکه یک جا بود.` |
| 2 | 02 lead | `برای ساختن یک کار، سه نفر سه فایل مختلف را از سه کانال فرستاده‌اند. هیچ‌کدام روی پرونده نبوده. وقتی نسخهٔ جدید می‌رسد، معلوم نیست کدام تکه مال کدام نسخه است.` → `برای یک کار، سه فایل از سه راه آمد: عکس رنگ از گوشی، اسکن از پیام، فرم از لپ‌تاپ. هیچ‌کدام روی پرونده نبود. نسخهٔ جدید که رسید، معلوم نبود هر تکه مال کدام نسخه است.` |
| 3 | 02 line مدیر | `کدام‌شان مال نسخهٔ آخر است؟` → `کدام فایل مال نسخهٔ آخر است؟` |
| 4 | 03 row key/value | `نسخهٔ مرجع` / `قابل تشخیص نیست` → `نسخهٔ درست` / `معلوم نیست` |
| 5 | 03 note n1 | `فایلی که به پرونده پیوست نشده، بخشی از کار نیست` → `پیام شخصی، جای پرونده نیست` |
| 6 | 03 note n2 | `پیام شخصی با رفتن گوشی از بین می‌رود` → `با عوض‌شدن گوشی، اسکن هم از بین می‌رود` |
| 7 | 04 row فرم (a) | `لپ‌تاپ یک نفر` → `لپ‌تاپ پذیرش` |
| 8 | 05 statement | `فایل‌ها از کانال‌های شخصی آمدند و هیچ‌کدام به نسخهٔ پرونده گره نخوردند.` → `هر فایل از یک کانال شخصی آمد و به نسخهٔ پرونده وصل نشد.` |
| 9 | 05 node 02 sub | `پیام و لپ‌تاپ شخصی` → `پیام شخصی و لپ‌تاپ شخصی` |
| 10 | 05 node 03 sub | `کدام تکه مال کدام؟` → `کدام فایل، مال کدام نسخه؟` |
| 11 | 05 verdict | `هر فایل تا به پرونده پیوست نشود، بخشی از کار نیست.` → `هیچ‌کدام از فایل‌ها به یک نسخهٔ مشخص وصل نبودند.` |
| 12 | 06 lead | `وقتی فایل‌ها در گوشی‌ها پخش باشند، هر بار باید از چند نفر خواست دوباره بفرستند.` → `وقتی فایل‌ها پیش چند نفر جداست، هر بار یکی باید دوباره بفرستد.` |
| 13 | 06 impact 3 | `کلینیک مجبور شد فایل را دوباره بفرستد` → `کلینیک فایل را دوباره فرستاد` |
| 14 | 06 note | `فایل گم‌شده = زمان دوباره` → `فایلِ گم‌شده یعنی جست‌وجوی دوباره` |
| 15 | 07 point 01 text | `عکس، اسکن و فرم روی همان پرونده ذخیره شوند.` → `عکس، اسکن و فرم، روی همان پرونده بمانند.` |
| 16 | 07 point 02 text | `هر فایل به نسخهٔ مشخصی از پرونده وصل شود.` → `هر فایل به شمارهٔ نسخه‌اش وصل شود.` |
| 17 | 07 point 03 text | `کسی که کار را می‌سازد همان پیوست درست را ببیند.` → `کسی که کار را می‌سازد، فایلِ همان نسخه را ببیند.` |
| 18 | 07 footer (renderer) | `اتاق پرونده · CR-017 · این اسلاید را نگه دار` → `اتاق پروندهٔ ۰۱۷` |
| 19 | 08 statement | `فایل‌ها، نسخه‌ها و تصمیم‌ها روی همان پرونده می‌مانند و از کانال‌های شخصی جدا می‌شوند.` → `فایل‌ها روی همان پرونده می‌مانند؛ عکس، اسکن و فرم کنار نسخهٔ خودشان.` |
| 20 | 08 footer | `فایل‌های کار روی خود کار می‌مانند، نه در گالری و پیام شخصی.` → `فایلِ کار روی خودِ پرونده می‌ماند، نه در گالری و پیام شخصی.` |
| 21 | 08 row 2 who/text | `کلینیک` / `عکس مرجع رنگ پیوست شد` → `تکنسین` / `عکس رنگ به پرونده پیوست شد` |
| 22 | 08 row 4 text | `فقط نسخهٔ فعال و پیوست‌هایش را دید` → `نسخهٔ فعال و پیوستش را دید` |
| 23 | 09 title | `قبل از شروع ساخت، این چهار خط را چک کن.` → `ساخت را شروع نکن؛ اول این چهار خط را ببین.` |
| 24 | 09 item 2 | `اسکن و فایل طراحی روی همان پرونده است` → `اسکن و فایل طراحی، هر دو روی همان پرونده‌اند` |
| 25 | 09 item 3 | `فرم و تأیید به نسخهٔ درست وصل است` → `فرم به نسخهٔ درست وصل است و تأیید شده` |
| 26 | 09 item 4 | `تیم از پیام شخصی فایل برنمی‌دارد` → `تیم فایل را از پیام شخصی برنمی‌دارد` |
| 27 | 10 cta | `این را برای پذیرش و تکنسین‌ها بفرست.` → `این را برای پذیرش، تکنسین و مدیر بفرست.` |
| 28 | caption fa | whole-text replacement — see §6 revised caption (hashtags `#Morvariz #اتاق_پرونده #پیوست_پرونده` unchanged) |

Unchanged on purpose: cover title, slide 3 title/subtitle, slide 4 verdict + note, slide 6 word «دنبال فایل», slide 7 statement (now the *only* printing of the rule), slide 9 item 1, slide 10 quote.

## 8. Top-5 must-fix list

1. **Stop printing the rule four times.** Keep «هر فایل تا به پرونده پیوست نشود، بخشی از کار نیست.» only on slide 7; replace slide 5's verdict (§4.5 #11) and slide 3 note n1 (§4.3 #5). This one change removes the episode's loudest AI tell.
2. **Fix the two clipped slides and the QA hole that hid them.** Slide 1: cover-title 132→118px, cover-art 392→344px, stamp/art-cap inside the frame (§4.1). Slide 10: ghost 236→118px at left:24px so «CASE ROOM» fits (§4.10). Then remove or narrow the cover/close `contentOverflow` exemption in `compose-case-room.cjs:905` — decorative pages are exactly where overflow does damage.
3. **Fix slide 4's wrong-side pink wash** (`.cmp-col.right` → `.cmp-col.left` for `.bad`, `zine-style:129`) and collapse the 60%-empty columns (`flex:0 0 auto`, min-height 560px, rows 27px/20px padding, ghost deleted) (§4.4). As rendered, the slide teaches the opposite of its verdict.
4. **Give ochre-on-cream text a darker token and raise the micro-type floor.** `#7A4E00` for all ochre *text* on paper (kickers, speaker labels, node/point numbers, ledger times, verdict) — slide 5's verdict becomes an ochre fill band with ink text. Raise footer 16→20px, timestamps 17→21px, pills 17→20px, fact rows 20→23px (§3 table). Half the episode's body text is currently illegible at phone size.
5. **End the vacant-centre rhythm and synonym drift.** Replace `margin-top:auto` pinning on slides 2/5/7/8 with fixed 48–72px gaps and slightly larger type (§§4.2, 4.5, 4.7, 4.8); adopt the canonical owner map (عکس رنگ ← گوشی تکنسین، اسکن ← پیام پذیرش، فرم ← لپ‌تاپ پذیرش) in slides 3/4/8 and the caption (§6). Fix the slide-2 clock hands (155°/60°) while there — it is a one-line CSS change and the scene's credibility depends on it.

*Blockers honest note:* none encountered reading the sources — all 10 JPGs, the data entry, and the draft were legible and complete. The two items I could not verify from content files are flagged rather than asserted: (a) whether Morvariz attachments truly bind to a case *version* (§6 finding 6 — verify against the product before keeping the stronger caption claim), and (b) contrast ratios are computed from the hex values in the templates, not measured from the JPEGs. No files besides this audit were modified; no validation or render was run, per the read-only constraint.