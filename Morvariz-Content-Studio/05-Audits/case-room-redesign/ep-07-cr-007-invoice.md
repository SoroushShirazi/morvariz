# EP-07 — CR-007 «فاکتور بی‌شاهد» (Vol. 2, deep teal) — obsessive anti-AI-slop redesign audit

- Episode: `cr-007-invoice`, «فاکتور بی‌شاهد», مالی و صورت‌حساب, Vol. 2 «دفتر دوم».
- Slides inspected (read tool, full-size): `Morvariz-Content-Studio/03-Processed-Assets/posts/fa/case-room/cr-007-invoice/01.jpg` … `10.jpg` (1080×1350).
- Data: entry `2026-12-28-case-room-007-invoice` in `Morvariz-Content-Studio/00-Brand-System/templates/case-room-data.cjs` (lines 754–875).
- Draft: `tools/social-studio/content/drafts/2026-12-28-case-room-007-invoice.json` (fa/en/ar/de texts identical in substance to `case-room-data.cjs` captions; alt texts audited on slide 3/9 below).
- Method: `.agents/skills/anti-slop-instagram/SKILL.md` + `references/anti-slop-playbook.md`; skimmed `compose-case-room.cjs` + `case-room-zine-style.cjs`.
- **Implementation warning (verified in renderer):** `case-room-data.cjs` carries `accent: '#FF5B2E'`, but `compose-case-room.cjs` `frame()` ignores `ep.accent` in favour of `VOLUMES[Math.floor(epIndex/6)]`; episodes 7–12 get Vol. 2 `#0E6B63` (fg `#FBF3E4`). The renders are teal as assigned. Do **not** "fix" the data accent expecting a colour change — change `VOLUMES`/`ep._vol` if the accent must move.
- No blockers to the audit itself: all 10 JPGs, the data entry, and the draft were readable. Nothing outside this file was edited.

## Overall verdict

**NOT READY TO PUBLISH — concept sound, execution template-locked. Redesign pass required, not a polish.**

The one idea is real and specific enough to survive the playbook's tests: *a balance read from a personal sheet disagrees with the issued invoice because a half-payment was never recorded there, and a cash forecast is being read as if it were the definite balance.* No fake metrics, percentages, or amounts are invented anywhere (good C6 compliance), every slide carries the synthetic-data footer, and slide 9 (bench card) is a genuine saveable artifact. That is the honest core.

What betrays the episode is execution sameness, visible the moment the contact sheet is read as a stranger:

1. **Five slides (1, 2, 5, 7, 8, 10) park their content at the top and bottom edges and leave a 35–45% empty void in the middle** (`margin-top:auto` pinning in the zine CSS). A human art director filling a 4:5 page does not leave six near-identical holes; a template swapping nouns does.
2. **The same antithetical slogan shape repeats four times** («نه از حافظه», «نه ماندهٔ قطعی», «نه وصول… نه برنامه‌ریزی», «برآورد، برآورد است؛ مانده باید…») — playbook §5b "Not X, but Y" staging, stacked.
3. **Two factual/graphic errors a careful viewer catches:** the slide-2 clock does not show 10:05, and the scene says the personal sheet shows a *smaller* balance («مانده کمتر است») while its own mechanism (half-payment not recorded in the sheet) implies a *larger* one.
4. **Micro-copy below phone legibility on every slide** (16–20px at 1080px canvas ≈ 6–7px on a ~390px phone), compounded by the newsprint grain overlay (`opacity:.16`, `z-index:40`, above the text) sitting on top of small Shabnam glyphs.
5. **Teal-on-black contrast failure** on the two black slides' display words (~2.8:1 computed from `#0E6B63` on `#171512`), the exact slides that must read at thumbnail size.

Mean AI-tell severity across the 10 slides: **2.1 / 3** (scale below). Slide 9 is the only slide that reads as a made object rather than a filled template.

## AI-tell severity per slide (0 = none, 1 = mild, 2 = clear, 3 = severe/glaring)

| Slide | Beat | Sev. | One-line reason |
|---|---|---:|---|
| 01 | Cover | **2** | Strong title, but ~40% empty centre, cropped stamp render, ghost glyphs leaking as blocks behind the fact sheet, generic tick-receipt motif |
| 02 | Scene 10:05 | **2** | Generic clock with wrong hands, abstract lead instead of a scene, void above the dialogue strips |
| 03 | Evidence EX-01 | **3** | Grey skeleton bars as "invoice" = literal placeholder UI; tape floats off the sheet; widow title line |
| 04 | Compare | **3** | "Good" (سند) column highlighted danger-pink, "bad" (حافظه) column neutral — semantics inverted; columns 60% empty |
| 05 | Root-cause map | **2** | Four identical boxes in a row, 45% void, verdict duplicated verbatim on slide 7 |
| 06 | Cost poster | **2** | Rule-of-three impacts, widow «دفاع.», teal-on-black word at ~2.8:1, 40% black void |
| 07 | Rule | **2** | 40% void between statement and points, empty 4th grid quadrant, slogan repeats slide 5 |
| 08 | Morvariz record | **2** | Decorative English `RECORD` ghost cropped at the edge, widow «می‌گوید.», 35% void |
| 09 | Bench card | **1** | A real usable checklist (save trigger works); docked for pre-ticked first box, barcode filler, tape/punch-hole genericness |
| 10 | Closing | **2** | 45% black void, `CASE ROOM` appears 4× on one slide, teal-on-black next-episode line, tautological quote |

## Cross-cutting font/render findings (applies to all slides unless noted)

**What is correct — say so plainly:** ZWNJ (\u200c) joins render correctly everywhere observed (`صورت‌حساب`, `پیش‌بینی`, `نمی‌خواند`, `همه‌چیز`, `به‌عنوان`, `نیمه‌پرداخت`, `برنامه‌ریزی`); no broken letterforms, no tofu, no Latin-letter scrambling inside Persian sentences. Persian digits are used inside Persian text (times `۱۰:۰۵`, slide numbers `۱ / ۱۰`) and Latin digits are isolated in code pills (`CR-007 · EX-01`) — bidi is handled correctly. Letter-spacing on Persian is forced to 0 by the zine layer — correct.

**What fails:**

1. **Sizes below the skill's own floor.** SKILL.md requires body ≥22px (preferably 22–30px) at 1080px. This episode ships: rail-bottom/footer 16px, case-tag 19px, evidence subtitle 20px, node subs 20px, compare row labels 19px, ledger times 19px, pills 17–18px, bench footer 19px. At phone scale (×~0.36) these are 6–7px — the footer disclaimer «دادهٔ نمایشی · سناریوی ساختگی» is effectively decorative text nobody can read, which undermines the honest-labelling it exists to provide.
2. **The ۰ glyph + hamza collision.** Shabnam's Persian zero is a small dot/diamond. At 19px in «پروندهٔ ۰۰۷» (present on every slide), the sequence `ٔ ۰۰۷` renders as a speck cluster — hamza above ه, two tiny zeros — and reads as noise at thumbnail size. Same for node numbers `۰۱…۰۴` at 17px on slides 5/7 and rule numbers at slide 7 before their Lalezar enlargement. Fix is size (≥22px, weight 700), not a glyph swap.
3. **Diacritic crowding in Lalezar headlines.** Lalezar's dots are large and high; in «عدد معلق» (236px target, inline-computed 232px) the ق dots and ع tail are legible but the word's descenders crowd the rule below. In «فاکتور بی‌شاهد» the ZWNJ in `بی‌شاهد` renders with a visible gap at 132px that reads as a word space on a phone — acceptable, but at thumbnail size the title parses as three words («فاکتور بی شاهد»), slightly weakening the coinage. Shortening the gap is a font-metric issue; the practical mitigation is the hook carrying the meaning (done) — do not attempt a CSS letter-spacing hack on Persian (would break joins).
4. **Grain over glyphs.** `.slide:after` noise at `opacity:.16; mix-blend-mode:multiply; z-index:40` sits *above* all text (content is z-index 5). On large Lalezar it adds print texture; on 20–23px Shabnam it eats the dots of ی and the hamza. Reduce to `.10` on paper slides or drop z-index below content for body text blocks (see per-slide fixes).
5. **Latin in Lalezar.** The masthead and slide-8 kicker force Lalezar (single 400 weight, rounded ductus) for `CASE ROOM × MORVARIZ` / `MORVARIZ`. It renders cleanly but reads as a different brand voice from the Manrope the base CSS intended, and at 27px its strokes are thin against the 19px case-tag beside it. Either commit (keep, it's now the series look) or restore Manrope 800 for Latin-only elements — pick one per-element-type rule and state it; the current mix is accidental, not designed.
6. **Orphan/widow last lines on 7 of 10 slides** (detail per slide): a short final line right-aligned in RTL leaves a large empty left portion that reads as a rendering accident, especially in the big Lalezar statements. This is a max-width/font-size tuning failure per text block, fixable slide-by-slide below — there is no excuse for shipping all seven.

**Cover thumbnail hook (slide 1, judged at feed size):** The title «فاکتور بی‌شاهد» in black Lalezar on newsprint is genuinely strong and survives thumbnailing; the teal hook bar is the second focal point and its contrast (cream `#FBF3E4` on `#0E6B63`, ~5.6:1 computed) is good. But the eye path then falls into the empty beige centre (~40% of the frame) before reaching two competing bottom objects (fact sheet left, receipt motif right). At thumbnail size the bottom third reads as clutter, the fact-sheet rows (20px) are illegible, and nothing tells a lab finance reader *why this is for them* beyond the genre eyebrow. No swipe/next cue exists anywhere in the frame. Verdict: hook **title pass, frame fail** — restructure per slide 1 below.

**Save/share triggers:** Slide 9 bench card is a real save (four checks before a financial report) and slide 10 names the recipient («تیم مالی یا مدیر لابراتوار») — the two correct mechanisms, both present. Weaknesses: the save instruction «این اسلاید را نگه دار» is buried in slide 7's 19px footer; slide 9's first item is pre-ticked by CSS, which quietly teaches "already done"; and the caption asks only for a save, never the send that slide 10 promises. Fixes per slides 7/9/10 and caption below.

---

## Slide-by-slide findings

### Slide 01 — Cover — severity 2

**Renders as:** newsprint bg; eyebrow «مالی و صورت‌حساب · پروندهٔ ۰۰۷»; title «فاکتور بی‌شاهد» Lalezar 132px; teal hook bar rotated −1.2°; bottom: fact sheet (rotated 2°, teal hard shadow) left, ledger receipt motif right with teal circle-tick and «مانده؟» tag; stamp on the fact sheet's bottom edge.

**Findings:**
- Hook wraps to a widow: line 2 is only «دیگری داشت.» — the bar's right half is empty on line 2.
- The cover ghost «۰۰۷» (340px, opacity .13, rotated −7°) is almost entirely hidden behind the fact sheet; only the tops of the ۰ glyphs leak out as two pale mint rectangles above the sheet — reads as a rendering glitch, not collage. Deletion test: removing it loses nothing.
- The black cover stamp («پروندهٔ ۰۰۷ · اتاق پرونده») sits at `bottom:-14px` and is cropped by the content's `overflow:hidden`, overlapping the footer rail. A stamp that is clipped by its own slide looks like a bug.
- The motif's teal **checkmark** asserts "verified/approved" — the opposite of the episode's claim (an invoice figure with no witness). Generic success icon; semantically wrong.
- Fact sheet row «سندها · ۱۰ اسلاید · ۱۰ شاهد» is meta-filler (deletion test: nothing lost). Rows at 20px are illegible on a phone.
- Centre void ~40% of frame height between hook bar and bottom collage.

**Exact copy fix:**
- OLD: `مانده روی یک جدول دستی بود؛ صورت‌حساب در سامانه تاریخ دیگری داشت.`
- NEW: `مانده در جدول دستی بیشتر بود؛ صورت‌حساب سامانه پرداخت نیمه را نشان می‌داد.`
  (Also fixes the direction logic flagged on slide 2. Force the manual break after «بود؛» in the renderer — see design fix — so line 2 is not a widow.)

**Design changes (implementable):**
- `.cover-ghost`: `display:none` for this episode (or reposition fully visible behind the title at opacity .08 — prefer deletion).
- `.cover-stamp`: `bottom:-14px` → `bottom:6px`; `.cover-facts`: `padding-bottom:4px` → `padding-bottom:26px` so the stamp renders inside the content box, never clipped.
- Hook: font-size 28px → 30px, `max-width:790px` → `880px`, manual `<br>` after «بود؛»; keep `background:#0E6B63`, cream text, rotate −1.2°, shadow `6px 6px 0 #1A1713`.
- Fill the centre: insert the ledger motif as a centred torn receipt ~340px tall between hook and bottom strip, rotated −3°, instead of leaving the void; move the fact sheet to a full-width horizontal strip at the bottom (3 rows: ژانر / وضعیت / سری — delete the «سندها» row), row font 20px → 22px.
- Motif (`ledger` in `compose-case-room.cjs`): replace the tick path inside the teal circle with a Lalezar «؟» glyph, font-size 44px, fill `#0E6B63`, centred — "unverified amount?" instead of "approved". Keep the «مانده؟» tag. Raise the rough-filter displacement `scale="5"` → `scale="7"` for this motif only so the receipt lines stop looking like smooth vector bars at 392px.

### Slide 02 — Scene (۱۰:۰۵) — severity 2

**Renders as:** full-teal slide; kicker «شروع پرونده · صبح»; giant time «۱۰:۰۵» Lalezar 214px cream; thin CSS clock left; «اتاق مالی» sticker; cream lead card rotated .5°; three dialogue strips stepped in from the right at the bottom.

**Findings:**
- **The clock disagrees with the time.** Base CSS hands are `rotate(118deg)` (minute ≈ 20 min) and `rotate(205deg)` (hour ≈ 7). The graphic reads ~7:20 while the headline says ۱۰:۰۵. This is the single most "generated" tell in the episode — two elements asserting different facts.
- Lead is an analytic summary, not a scene («در نگاه اول همه‌چیز درست است. اما…») — playbook staging opener ("At first glance everything looks right") + abstract narration. No person, no action, no desk object despite «اتاق مالی» being the place.
- Widow last line «گرفته می‌شود.» alone on line 4.
- **Logic error:** مالی says «در جدول من مانده کمتر است» but the stated mechanism (half-payment missing from the sheet, slide 3–4) makes the sheet balance *higher*. Either the line or the mechanism is wrong; currently both are asserted.
- ~35% empty teal between lead card and dialogue strips (`margin-top:auto`).
- Staircase dialogue strips (margin-right 0/36/72px, alternating ±rotation) are identical across all 18 episodes — series template, acceptable as system, but here strip 3 (black) is the only one carrying new information.

**Exact copy fixes:**
- OLD: `در نگاه اول همه‌چیز درست است. اما مبلغی که به‌عنوان مانده در جدول شخصی نوشته شده، با صورت‌حساب‌های صادرشده نمی‌خواند. پیش‌بینی نقد هم برآورد است؛ وقتی این مرز پنهان بماند، تصمیم روی عدد لرزان گرفته می‌شود.`
- NEW: `ساعت ۱۰:۰۵، مالی می‌خواهد مانده را با صورت‌حساب چک کند. جدول شخصی بیشتر نشان می‌دهد، چون پرداخت نیمه آن‌جا ثبت نشده است. پیش‌بینی نقد هم برآورد است؛ اگر مرز این دو معلوم نباشد، تصمیم روی عددی لرزان می‌نشیند.`
- OLD (مالی): `در جدول من مانده کمتر است.`
- NEW: `در جدول من مانده بیشتر است.`
- OLD (مالی, line 3): `صورت‌حساب یک پرداخت نیمه را نشان می‌دهد.`
- NEW: `صورت‌حساب پرداخت نیمه دارد؛ جدولم ندارد.`

**Design changes:**
- Clock hands for 10:05: minute hand `transform:translate(-50%,-100%) rotate(30deg)`, hour hand `rotate(302deg)`; or replace the CSS clock with four Persian numerals (۱۲ top, ۳ right, ۶ bottom, ۹ left, Shabnam 700 20px) — numerals preferred, they also kill the generic-icon read.
- `.scene-lines`: `margin-top:auto` → `margin-top:28px`; add between lead and strips a two-stub torn strip (height ~170px): stub A «صورت‌حساب: پرداخت نیمه ثبت شده», stub B «جدول دستی: پرداخت نیمه ثبت نشده» with a dotted connector — the scene's evidence, previewing slide 3 with real content instead of void.
- Lead card: keep `#FBF5EA` bg, 2px `#1A1713` border, rotate .5°; font 30px/1.85 keep; with the shorter NEW text the widow disappears (verify after render: target 3 balanced lines).

### Slide 03 — Evidence EX-01 — severity 3

**Renders as:** tilted cream evidence sheet (`CR-007 · EX-01` pill), Lalezar title 58px, subtitle, three mini-invoice boxes with grey skeleton bars (middle box pink/`جدول دستی`), four key/value rows, two black note cards, «نیازمند تطبیق» stamp, two tape strips floating above the sheet.

**Findings:**
- **Skeleton bars are the worst AI tell in the episode.** Three identical grey `<i>` bars per box, same lengths across the series, standing in for invoice content in an episode *about numbers* — yet no amount appears anywhere in the 10 slides. The subtitle honestly says «مبالغ ساختگی», but there are no مبالغ at all.
- Tape strips at `top:52px/66px` fail to touch the sheet in the render — floating rectangles, physically impossible collage.
- Title widow: «نمی‌خواند» alone on line 2.
- Direction of the mismatch never stated in the rows («با سامانه اختلاف دارد») — the one fact the viewer needs (sheet higher, because the half-payment is missing there) is left vague.
- Top ~25% of the slide is empty newsprint above the sheet.
- Draft alt text for this slide contains only tag + title + subtitle; rows and notes (the actual evidence) are missing for screen-reader users.

**Exact copy fixes:**
- OLD (title): `جدول دستی با صورت‌حساب نمی‌خواند`
- NEW (manual break, same words, balanced): `جدول دستی` / `با صورت‌حساب نمی‌خواند`
- OLD (row): `پرداخت | نیمه‌پرداخت`
- NEW: `پرداخت | پرداخت نیمه روی صورت‌حساب ثبت شده`
- OLD (row): `مانده در جدول دستی | با سامانه اختلاف دارد`
- NEW: `ماندهٔ جدول دستی | از ماندهٔ صورت‌حساب بیشتر است`
- OLD (row): `پیش‌بینی نقد | برآورد است، نه ماندهٔ قطعی`
- NEW: `پیش‌بینی نقد | برآورد است؛ ماندهٔ قطعی نیست`
- OLD (note n1): `مرز برآورد و ماندهٔ قطعی باید معلوم باشد`
- NEW: `مرز «برآورد» و «ماندهٔ قطعی» را روی گزارش مشخص کن.`
- OLD (note n2): `هر عدد باید به یک صورت‌حساب وصل باشد`
- NEW: `هر مبلغ باید به یک صورت‌حساب وصل باشد`
  («عدد» is repeated 6× across the episode — سبک‌لرزان/عدد‌معلق/عدد‌بی‌سند/هر عدد — vary it.)

**Design changes:**
- Replace the grey bars entirely. Each mini-invoice stub gets one labelled synthetic amount line, explicitly marked نمونه:
  - «صورت‌حساب صادرشده — نمونه: ۴٬۸۰۰٬۰۰۰ تومان»
  - «جدول دستی — مانده: ۴٬۸۰۰٬۰۰۰ تومان» with a 4px `#9E2A0E` diagonal pencil strike (rotate −8°) across the پرداخت row
  - «پیش‌بینی نقد — برآورد: جدا از مانده»
  Font Shabnam 700 20px on the stub; stub bg `#EFE6D7`, border 2px `#1A1713`; hot stub keeps `#F7D3C4` bg + `#9E2A0E` text. Amounts must keep the «مبالغ ساختگی» subtitle (sub stays, raise 20px → 23px).
- Tape: move to `top:18px`, wide enough to overlap the sheet edge by ≥18px each (`right:120px` / `left:100px` relative to `.ev-wrap` with the sheet centred), rotate ∓3°, size 118×32px keep.
- `.ev-wrap`: `align-items:center` → `align-items:flex-start; padding-top:6px`; `.ev-rows .r`: padding 8px → 11px, font 23px → 25px.
- Expand slide-3 alt text to include all four rows and both notes.

### Slide 04 — Compare — severity 3

**Renders as:** two tilted paper columns (right: «جدول دستی» + tag «حافظه»; left: «صورت‌حساب‌های سامانه» + tag «سند»), dashed centre thread with teal «≠» disc, all three rows of the left (سند) column on pink; verdict bar «عدد بی‌سند، تصمیم را لرزان می‌کند»; note underneath. Ghost words «حافظه»/«سند» (Lalezar 190px outline) bleed off the columns' bottom edges. **Columns are ~60% empty below the third row.**

**Findings:**
- **Highlight semantics inverted (renderer logic, not data):** `compareSlide` applies class `bad` to the *right* column's rows (`r.b` values — the سند side), and `.cmp-col.right .cmp-row.bad` paints them danger-pink with red text. The trustworthy column screams alarm; the حافظه column stays calm white. A viewer reads the opposite of the verdict. This must be fixed in the highlight logic, not by swapping data columns.
- Row texts in the حافظه column are fragments («ثبت نشده», «با مانده قاطی شده») next to complete phrases in the سند column — reads as though the left side was written by a different (lazier) author. «قاطی شده» is colloquial against the formal register of every other row.
- Verdict + note repeat slide 2's «لرزان» and the «نه X» antithesis. Note's «پیش‌بینی نقد از وقایع می‌آید» is vague filler (from which events?).
- Ghost words clipped mid-glyph by column bottom borders — the «سند» ghost on the left is cut in half horizontally along its bottom; looks like overflow, not watermark.

**Exact copy fixes:**
- OLD (row a): `ثبت نشده` → NEW: `پرداخت نیمه ثبت نشده است`
- OLD (row a): `با مانده قاطی شده` → NEW: `با ماندهٔ قطعی مخلوط شده است`
- OLD (row b): `جدا و با مرز مشخص` → NEW: `جدا گزارش می‌شود؛ برچسب «برآورد» دارد`
- OLD (verdict): `عدد بی‌سند، تصمیم را لرزان می‌کند`
- NEW: `تصمیم روی عددی می‌نشیند که سندش معلوم نیست.`
- OLD (note): `پیش‌بینی نقد از وقایع می‌آید، اما برآورد است؛ نه ماندهٔ قطعی.`
- NEW: `پیش‌بینی نقد برآورد آینده است؛ ماندهٔ قطعی از صورت‌حساب خوانده می‌شود.`

**Design changes:**
- Renderer: move the pink wash to the حافظه (first/leftTitle) column — `.cmp-col.left .cmp-row.bad{background:#F7D3C4}` with `.v{color:#9E2A0E}`; سند column rows stay `#FBF5EA` with a 6px right-edge teal tick in RTL (`border-right:6px solid #0E6B63` on the column head only). Do not swap data `a/b`.
- Fill the columns: `.cmp-grid{flex:none}`; row padding 13px → 18px, value font 22px → 24px, label 19px → 22px; add under the rows in each column a ~170px evidence stub — حافظه side: torn mini-sheet with an empty dotted «پرداخت نیمه» cell; سند side: invoice stub with the «پرداخت نیمه» row filled. Content, not decoration.
- Ghosts: reduce to 150px, `bottom:-36px` → `bottom:10px`, opacity via stroke `rgba(26,23,19,.16)` → `.10`, so the full word sits inside the column or not at all.
- Verdict bar: keep teal fill/cream Lalezar 43px, rotate −.7°; with NEW text (longer) verify single line at 43px or drop to 38px — do not allow a wrap that orphans «نیست.».

### Slide 05 — Root-cause map — severity 2

**Renders as:** Lalezar statement 64px; ~45% empty newsprint; four node boxes pinned to the bottom (۰۱ سفارش / ۰۲ صورت‌حساب / ۰۳ جدول شخصی [teal, broken] / ۰۴ تصمیم مالی) with ← connectors and a teal ✕; dashed break band; teal verdict line.

**Findings:**
- Statement breaks mid-phrase: «…صورت‌حساب جدا» / «شدند و در جدول شخصی…» — verb «شدند» orphaned at line-2 start.
- Node 03 sub asserts the opposite of slide 4: «پرداخت ناقص ثبت شد» vs compare row «ثبت نشده». The break is supposed to be that the half-payment *was not* recorded in the sheet.
- «در جدول شخصی زندگی کردند» — poetic personification ("lived in a personal spreadsheet") is exactly the significance-inflation the playbook bans; a finance reader needs the filing fact, not the metaphor.
- Verdict «مالی را از صورت‌حساب بخوان، نه از حافظه.» is **verbatim slide 7's rule statement**, two slides later. Same slogan twice in 10 slides = padding tell.
- Node numbers ۰۱–۰۴ at 17px Shabnam — the ۰-speck problem; subs at 20px muted ≈ 7px on phone.
- The ✕ connector floats over both neighbouring box borders and reads as a stray mark at thumbnail size.

**Exact copy fixes:**
- OLD (statement): `وقایع مالی از پرونده و صورت‌حساب جدا شدند و در جدول شخصی زندگی کردند.`
- NEW: `وقایع مالی از پرونده جدا ماندند و فقط در جدول شخصی ثبت شدند.`
  (Manual break: line 1 `وقایع مالی از پرونده جدا ماندند` / line 2 `و در جدول شخصی ثبت شدند.`)
- OLD (node 03 sub): `پرداخت ناقص ثبت شد`
- NEW: `پرداخت نیمه در جدول ثبت نشد`
- OLD (node 04 sub): `روی عدد ناهمخوان`
- NEW: `روی مانده‌ای که سند ندارد`
- OLD (breakNote): `بین صورت‌حساب و تصمیم مالی، یک منبع موازی و بی‌سند ساخته شد.`
- NEW: `صورت‌حساب در سامانه بود؛ تصمیم مالی از جدول شخصی خوانده شد.`
- OLD (verdict): `مالی را از صورت‌حساب بخوان، نه از حافظه.`
- NEW: `تصمیم مالی خانهٔ دیگری پیدا کرد: جدول شخصی.`
  (Keep the slogan only where it belongs — slide 7's rule.)

**Design changes:**
- `.root-map`: `margin-top:auto` → `margin-top:36px`; statement 64px → 60px with the manual break above (verify no overflow at 60px/1.35).
- Nodes: min-height 206px → 238px; label 38px → 42px; sub 20px → 23px, colour `#5C5448` → `#4F473D`; number 17px → 24px Shabnam 700 (۰ legibility). Broken node (03): extra rotate 1.5deg vs ±1deg siblings, keep teal fill `#0E6B63` with cream fg.
- ✕ connector: font-size 42px → 34px, place inside the connector cell (not overlapping boxes): connector cell width 34px → 44px.
- Break band: padding 10px → 16px 18px; text 24px → 26px. Verdict 62px → 58px with NEW text (single line target: «تصمیم مالی خانهٔ دیگری پیدا کرد: جدول شخصی.» at 58px Lalezar ≈ fits 970px max-width — verify, else 54px).

### Slide 06 — Cost poster «عدد معلق» — severity 2

**Renders as:** black `#171512` slide; giant teal «عدد معلق» (232px inline); cream lead right; cream impacts card left rotated 1.2° with three dashed rows; «برآورد ≠ مانده» bottom-right. Bottom ~40% pure black.

**Findings:**
- **Contrast failure:** `#0E6B63` on `#171512` ≈ 2.8:1 (computed) — below the 3:1 minimum for large display text, and muddy at phone brightness/outdoor light. The episode's biggest word is its least legible element. (Cream lead and impacts card pass easily.)
- Widow: «دفاع.» alone on line 3 of the lead.
- Impacts are a rule-of-three stack of near-identical noun phrases (playbook §5 warns against triplet defaults), two of them (`قاطی شد`, «روی عدد اشتباه رفت») colloquial, and impact 2 merely restates the lead.
- Lead's «برنامه‌ریزی قابل دفاع» is bureaucratic abstraction; no concrete consequence (a phone call to the clinic for money already paid, a report nobody trusts at month-end) is named.
- «عدد» again — third use.

**Exact copy fixes:**
- OLD (lead): `وقتی مانده و برآورد قاطی شوند، نه وصول قابل پیگیری است و نه برنامه‌ریزی قابل دفاع.`
- NEW: `وقتی ماندهٔ قطعی و برآورد نقدی مخلوط شوند، نه وصول را می‌توان پیگیری کرد و نه برای پرداخت برنامه ریخت.`
- OLD (impact 1): `پیگیری پرداخت روی عدد اشتباه رفت`
- NEW: `پیگیری وصول روی ماندهٔ اشتباه انجام شد`
- OLD (impact 2): `پیش‌بینی با ماندهٔ قطعی قاطی شد`
- NEW: `برآورد نقدی جای ماندهٔ قطعی گرفته شد`
- OLD (impact 3): `اعتماد به گزارش مالی کم شد`
- NEW: `به گزارش مالی دیگر نمی‌شود استناد کرد`

**Design changes:**
- `.cost-word` colour on `.z-cost` only: `#0E6B63` → `#2FA89B` (≈6.2:1 on `#171512`, computed — still recognisably the Vol. 2 teal family). Keep `#0E6B63` where it is a *fill* behind cream text. Text-shadow `5px 5px` cream at .16 → reduce to .10 so the lighter word doesn't halo.
- Stack the grid: `.cost-grid{grid-template-columns:1fr; gap:26px}`; lead 31px → 34px, `max-width:100%`; impacts font 25px → 27px, row padding 10px → 14px.
- Fill the black void with the mnemonic as content, not halftone (the halftone layer is already `display:none` in the zine CSS): a dashed-border equation strip under the impacts, Lalezar 44px cream: `ماندهٔ قطعی = صورت‌حساب − پرداخت نیمه` with «برآورد» struck through in `#2FA89B` at the end. This is the slide a viewer screenshots — make it earn it.
- Keep note «برآورد ≠ مانده» but raise 26px → 28px and move directly under the equation strip (delete the far-bottom pinning).

### Slide 07 — Rule — severity 2

**Renders as:** newsprint; «قاعدهٔ ثابت» teal pill stamp top-left; Lalezar statement 106px two lines; ~40% void; points grid bottom (۰۱ سند / ۰۲ پرداخت top row, ۰۳ مرز alone bottom-right, bottom-left quadrant empty); footer «این اسلاید را نگه دار» at 19px.

**Findings:**
- Statement break «مالی را از صورت‌حساب» / «بخوان، نه از حافظه.» leaves a short second line — as a poster slogan this specific break is defensible, but at 106px the comma after «بخوان» hangs detached and the line pair reads unbalanced right-aligned. (Also duplicated from slide 5 — see slide 5 fix, which removes the duplicate there.)
- 3 points in a 2-column grid = one permanently empty quadrant; the eye lands on the hole.
- Point 3 grammar: «…جدا و برچسب «برآورد» داشته باشد» lacks its modal — subjunctive with no «باید».
- Point 2 wraps to a widow «ثبت شوند.» on line 2.
- The only explicit save instruction in the episode is this slide's 19px footer — the save trigger is set in the smallest type on the slide.

**Exact copy fixes:**
- OLD (point 2): `پرداخت‌های نیمه و مانده روی همان صورت‌حساب ثبت شوند.`
- NEW: `پرداخت نیمه و ماندهٔ باقی‌مانده روی همان صورت‌حساب ثبت شود.`
- OLD (point 3): `پیش‌بینی نقد از ماندهٔ قطعی جدا و برچسب «برآورد» داشته باشد.`
- NEW: `پیش‌بینی نقد باید از ماندهٔ قطعی جدا باشد و برچسب «برآورد» داشته باشد.`
- Statement: keep words; implement as one display line at reduced size (below). Optional shorter punch variant if one line cannot fit: OLD `مالی را از صورت‌حساب بخوان، نه از حافظه.` → NEW `مالی را از صورت‌حساب بخوان؛ از حافظه نه.` — only if the one-line fit fails render verification.

**Design changes:**
- `.rule-statement`: 106px → 88px, line-height 1.24 → 1.18, max-width 970px — target: `مالی را از صورت‌حساب بخوان،` on line 1… if two lines remain, force break after «بخوان،» and centre line 2 (`text-align:center` on a span) so the short line reads intentional. Verify by render, pick one, don't ship the accidental middle state.
- Points: `.rule-points{gap:18px 28px; margin-top:36px}` (remove `margin-top:auto`); point 03 `grid-column:1 / -1` full width with its text in one line at 23px. Number 34px keep; title 45px → 42px; desc 23px → 25px, colour `#4F473D`.
- Footer save cue: 19px → 22px Shabnam 700, text `این اسلاید را نگه دار` → `این اسلاید را نگه دار؛ کارت میز اسلاید ۹ است` — cross-reference the actual saveable artifact.

### Slide 08 — Morvariz record — severity 2

**Renders as:** «ONE CASE RECORD · CR-007 / MORVARIZ» kicker; Lalezar statement 60px, 3 lines ending in widow «می‌گوید.»; giant outlined English `RECORD` ghost (190px, rotated −4°, cropped at the left edge) floating mid-slide; ledger card pinned to the bottom (4 rows: ۹:۲۰ سفارش تحویل / ۹:۳۵ مالی صورت‌حساب / ۱۰:۰۰ مشتری پرداخت نیمه / ۱۰:۰۵ مدیریت گزارش); footer line.

**Findings:**
- Statement's «پیش‌بینی نقد مرز خودش را می‌گوید» is unnatural calque Persian — a forecast doesn't "say its boundary"; also the stranger test fails: nothing here is specific to a dental lab case record (any invoicing SaaS could paste this slide).
- `RECORD` ghost: pure decoration (deletion test: zero loss), cropped at the canvas edge (`left:-16px`), competing with the ledger in a second language. English ghost + Persian content = series template speaking, not this episode.
- Row 3 actor «مشتری» is generic; in this workflow the payer on the case is the clinic. Row 1 couples who «سفارش» with tag «تحویل» — redundant.
- Times at 19px teal Shabnam — the ۰-speck problem again (۱۰:۰۰ reads as dots at phone size).
- ~35% void between statement and ledger.

**Exact copy fixes:**
- OLD (statement): `صورت‌حساب‌ها، پرداخت‌ها و مانده کنار همان پرونده می‌مانند و پیش‌بینی نقد مرز خودش را می‌گوید.`
- NEW: `صورت‌حساب هر سفارش، پرداخت و مانده‌اش کنار همان پرونده می‌مانند؛ پیش‌بینی نقد جدا و با برچسب «برآورد» گزارش می‌شود.`
  (Manual breaks: `صورت‌حساب هر سفارش، پرداخت و مانده‌اش` / `کنار همان پرونده می‌مانند؛` / `پیش‌بینی نقد جدا گزارش می‌شود.`)
- OLD (row 3 who): `مشتری` → NEW: `کلینیک`
- Footer keep verbatim: `مرز «برآورد» و «ماندهٔ قطعی» روی گزارش معلوم است.` — the clearest sentence in the episode.

**Design changes:**
- `.mv-ghost`: `display:none` on `.z-mv` (delete the English ghost; if a ghost is required by the system, set `font-size:150px; left:40px; opacity:.18` so it sits fully inside the frame — prefer deletion).
- Statement 60px → 56px with the manual breaks above.
- `.mv-ledger`: `margin-top:auto` → `margin-top:30px`; row padding 13px → 19px; `.t` 19px → 22px; `.who` 22px → 24px; `.txt` 22px → 24px; pill 17px → 19px. The teal timeline rule (`right:127px`) must move with the wider time column: `right:131px`.
- `.mv-footer`: 25px → 27px, keep 7px teal right border.

### Slide 09 — Bench card — severity 1 (best slide)

**Renders as:** teal slide; centred cream card rotated −1.6° with tape and three punch holes; Lalezar title 64px; four checklist items 28px, first pre-ticked teal; barcode bottom-right; footer «اتاق پرونده · پروندهٔ ۰۰۷».

**Findings:**
- Genuine utility — this is the save/share artifact the whole carousel exists for, and its type sizes (28px items) are the most phone-legible body text in the episode. Protect this slide's sizes in any redesign.
- **First box is pre-ticked by CSS** (`.bench-item:first-child .box:after`) — a blank bench card that arrives half-completed teaches the opposite habit and undercuts the check. For a printable card, all four boxes must start empty.
- Title widow: «چک کن.» alone on line 2. Register: «چک کن» (colloquial imperative) against formal items («ثبت شده‌اند») — bench cards may speak plainly, but pick one register per card; items here are formal, title should match.
- Barcode is generic decoration (deletion test: zero loss; also implies a product label where none exists).
- Tape strip floats just above the card's top edge with a shadow gap in the render.
- ~25% teal void top and bottom — acceptable for a centred card artefact, unlike the text slides; do not "fix" by stretching the card.

**Exact copy fixes:**
- OLD (title): `قبل از گزارش مالی، این چهار خط را چک کن.`
- NEW: `قبل از گزارش مالی، این چهار خط را بررسی کن.`
  (Manual break: `قبل از گزارش مالی،` / `این چهار خط را بررسی کن.` — balanced lines, no widow.)
- Items 1–4: keep verbatim (they are precise and parallel — the one legitimate rule-of-four in the episode, because it is a checklist, not rhetoric).
- ADD (new line under items, Shabnam 700 21px, teal `#0E6B63`): `این کارت را ذخیره کن و روی میز بچسبان.` — the save instruction belongs on the artifact itself, not only in the caption.

**Design changes:**
- Remove the pre-tick: `.bench-item:first-child .box:after{content:none}` — all boxes empty.
- Title 64px → 58px, max-width 760px → 820px, with manual break above.
- Barcode: `.bench-foot .bar` width 180px → 0 (delete node in renderer for this slide); `.bench-foot{justify-content:flex-end}`.
- Tape: `top:-18px` → `top:-12px`, width 130px → 150px, so it visibly overlaps the card edge.
- Punch holes: keep (notebook artefact, motivated). Items 28px keep; item padding 13px → 15px to absorb the new save line.

### Slide 10 — Closing — severity 2

**Renders as:** black slide; cream Lalezar quote 92px «برآورد، برآورد است؛ مانده باید / سند داشته باشد.»; short teal rule; CTA «این را برای تیم مالی یا مدیر لابراتوار بفرست.»; outlined `CASE ROOM` ghost (236px) cropped by the bottom border and right edge; bottom row: next-episode «پروندهٔ بعدی: قفسهٔ خالی» teal, brand left.

**Findings:**
- Quote is a tautology in the banned antithesis shape («برآورد، برآورد است؛…») — it *sounds* like a maxim and *says* less than slide 6's note «برآورد ≠ مانده». As the final remembered line it wastes the strongest slot.
- «سند داشته باشد» short second line + 45% black void centre.
- **Teal-on-black again:** next-episode line in `#0E6B63` on `#171512` ≈ 2.8:1 at 39px — marginal-to-failing for its size.
- `CASE ROOM` appears four times on this one slide (masthead, ghost, close-brand, footer rail) — system repetition at maximum density on the least content-dense slide.
- CTA is the right mechanism but generic recipient; it doesn't name the behaviour that makes the share land (the colleague still reading balances from a personal sheet).

**Exact copy fixes:**
- OLD (quote): `برآورد، برآورد است؛ مانده باید سند داشته باشد.`
- NEW: `مانده باید به یک صورت‌حساب وصل باشد؛ برآورد، برچسب خودش را داشته باشد.`
  (Two concrete imperatives; the episode's whole rule in one line, no tautology.)
- OLD (cta): `این را برای تیم مالی یا مدیر لابراتوار بفرست.`
- NEW: `این را برای مسئول مالی لابراتوار بفرست که هنوز مانده را از جدول شخصی می‌خواند.`

**Design changes:**
- Quote 92px → 84px, max-width 950px, manual break after «باشد؛». Cream `#F4EDDF` keep.
- `.close-next b` colour `#0E6B63` → `#2FA89B` (same fix as slide 6; ≈6.2:1 on black).
- Ghost: 236px → 180px, `left:-18px` → `left:40px`, `bottom:78px` → `bottom:110px`, opacity .42 → .30 — fully inside the frame or deleted; prefer resized-in-frame so the slide keeps its texture without the cropped-letter read.
- CTA 28px → 30px, line-height 1.75 keep, max-width 860px → 900px (NEW text wraps to two balanced lines, filling part of the void honestly).
- Do not add filler to the void. With the longer quote + two-line CTA the black centre shrinks to an intentional poster pause — that is the correct amount of emptiness for a closing slide, unlike slides 5/7/8 where content still had to share the frame.

---

## Caption audit

**Current fa caption** (identical in draft and data):
> در نگاه اول همه‌چیز درست است: جدولی شخصی که مانده را نشان می‌دهد و صورت‌حساب‌هایی که در سامانه هستند. اما عدد جدول با صورت‌حساب صادرشده نمی‌خواند، چون پرداخت نیمه روی جدول ثبت نشده و پیش‌بینی نقد هم با ماندهٔ قطعی قاطی شده است. … اسلایدها را ورق بزن و کارت میز آخر را ذخیره کن.
> Hashtags: `#Morvariz #اتاق_پرونده #مدیریت_مالی` (3 — correct count, on-topic.)

**Faults:**
1. **First line wastes the hook.** «در نگاه اول همه‌چیز درست است» is the playbook's staged opener ("at first glance everything looks right") and repeats slide 2's lead almost verbatim. The concrete moment the episode owns — ۱۰:۰۵, finance opening the sheet before a collection decision — never appears.
2. **Caption repeats the slides instead of expanding them** (playbook: caption = the article, slides = the summary). Paragraphs 1–2 restate cover hook + scene + evidence in the same order with the same words («قاطی شده», «مرزش معلوم نیست»).
3. **Direction of the mismatch omitted** — «نمی‌خواند» without "بیشتر نشان می‌دهد، چون پرداخت نیمه آن‌جا ثبت نشده" (the caption actually states the cause but never the direction, so a reader cannot picture the two numbers).
4. **Only one action asked** (save the bench card). Slide 10's send-to-recipient trigger — the share — is absent from the caption where shares are actually decided.
5. No fault on form: no markdown headers, no emoji bullets, no hashtag wall, no medical/fake claims. The Morvariz capability sentence («صورت‌حساب، پرداخت و مانده کنار همان پرونده می‌مانند») is asserted in both caption and slide 8 — **implementer must verify this against the actual finance/invoice module before publish**; this audit can confirm the claim is consistently labelled as a demo scenario (footer + draft disclaimers) but cannot verify product truth from content files.

**Revised caption (fa) — drop-in replacement:**

```
ساعت ۱۰:۰۵، مسئول مالی لابراتوار ماندهٔ یک پرونده را چک می‌کند تا برای وصول تصمیم بگیرد. جدول شخصی‌اش بیشتر نشان می‌دهد: پرداخت نیمه روی صورت‌حساب ثبت شده، اما در جدولش نیست. پیش‌بینی نقد هم روی همان عدد نشسته و معلوم نیست کدام بخش برآورد است و کدام بخش ماندهٔ قطعی.

وقتی مانده از جدول شخصی خوانده شود، پیگیری وصول روی عدد اشتباه می‌رود و مکالمه با کلینیک روی مبلغی شروع می‌شود که سند ندارد. پیش‌بینی نقد بد نیست؛ به شرطی که برچسب «برآورد» داشته باشد و از ماندهٔ قطعی جدا گزارش شود.

در Morvariz صورت‌حساب هر سفارش، پرداخت و مانده کنار همان پرونده می‌مانند و مرز «برآورد» و «ماندهٔ قطعی» روی گزارش معلوم است.

کارت میز اسلاید ۹ را ذخیره کن؛ قبل از گزارش مالی همان چهار خط را چک کن. این پرونده را برای مسئول مالی‌ای بفرست که هنوز مانده را از جدول شخصی می‌خواند.

#Morvariz #اتاق_پرونده #مدیریت_مالی
```

Changes vs. original: concrete ۱۰:۰۵ opening (no staged opener), mismatch direction stated with its cause, caption adds the month-end/clinic-call consequence instead of restating slides, both actions (save slide 9 + send to the named colleague) present, hashtags unchanged (already correct).

---

## Top-5 must-fix list

1. **Teal-on-black contrast (slides 6 + 10).** `#0E6B63` display words on `#171512` ≈ 2.8:1 — fail. Change `.z-cost .cost-word` and `.close-next b` to `#2FA89B` (≈6.2:1). One-line CSS values; do not touch teal fills behind cream text.
2. **Slide 4's inverted highlight + empty columns.** Pink "bad" wash currently sits on the trustworthy سند column (renderer applies `bad` to `r.b`). Swap the wash to the حافظه column, un-pink سند, and fill both columns' empty 60% with the two evidence stubs specified above. This slide currently argues against its own verdict.
3. **Factual/graphic errors: clock + balance direction + cropped stamp.** Slide 2 clock hands must read 10:05 (minute rotate 30°, hour rotate 302° — or Persian-numeral dial). مالی's line must be «مانده بیشتر است» to match the half-payment mechanism (copy fixes on slides 1–3 above). Slide 1 stamp must sit inside the content box (`bottom:6px`, facts `padding-bottom:26px`), and the «۰۰۷» ghost leak behind the fact sheet must be deleted.
4. **Sub-legible micro-copy system-wide.** Raise every element below 22px: rail-bottom 16→19px, case-tag 19→22px, evidence subtitle 20→23px, node subs 20→23px, node numbers 17→24px, compare labels 19→22px, ledger times 19→22px, pills 17→19px, bench footer 19→21px; reduce grain over text (`.slide:after` opacity .16→.10 on paper slides). Fund the space by deleting decoration (ghosts, barcode, fact-sheet meta row) — not by shrinking the big type.
5. **Repetition and orphan lines.** Delete slide 5's duplicated verdict (NEW given) so the slogan lives only on slide 7; replace slide 10's tautology with the two-imperative quote; fix all seven widow lines via the per-slide manual breaks and size changes specified above (slides 1, 2, 3, 6, 8, 9, and slide 7's voiced choice). A carousel whose last lines keep dangling single words reads as auto-laid-out, however good the underlying copy is.

*Next tier (fix if time): slide 3 skeleton bars → labelled synthetic amounts (specified); slide 8 `RECORD` ghost deletion; slide 9 pre-tick removal (specified — arguably belongs in must-fix #5's honesty family); slide 2 centre evidence strip; slide 7 third-point full-width span.*
