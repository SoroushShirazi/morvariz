# CR-014 — Obsessive Anti-AI-Slop Redesign Audit

Episode: `cr-014-status` · «کلینیک زنگ می‌زند: کارم کجاست؟» · CASE ROOM / اتاق پرونده ۰۱۴ · Vol 3 ochre (`#C8891B`, fg `#1B1712`) · motif `phone` · 1080×1350, 10 JPGs.

Inspected (read-only): all 10 renders in `03-Processed-Assets/posts/fa/case-room/cr-014-status/01.jpg…10.jpg` at full size; episode entry `case-room-data-extra.cjs:633-757`; draft `tools/social-studio/content/drafts/2026-12-29-case-room-014-status.json`; `.agents/skills/anti-slop-instagram/SKILL.md` + `references/anti-slop-playbook.md`; skimmed `compose-case-room.cjs` (base CSS, motifs, `frame`/`coverSlide`…`closingSlide`, VOLUMES) and `case-room-zine-style.cjs` (Lalezar/Shabnam overrides). No shared file was edited; nothing was re-rendered or invented.

**Blockers found by this audit:** none to the audit itself. One product-truth item cannot be settled from files and is flagged, not assumed: whether the clinic itself can read case status (see §6).

Severity scale used per slide: **0** = clean · **1** = minor polish · **2** = moderate template/legibility damage, revise before publish · **3** = slide misreads or is broken, must fix.

---

## 1. Overall verdict: REVISE BEFORE PUBLISH — concept passes, rendering is template-bound

Do not publish as-is. Do not reconceptualize either: the episode has a real audience moment (clinic calls reception, reception interrogates three people), specific workflow nouns (پذیرش / تکنسین / مسئول تولید / انبار, مرحله / قدم بعدی / برآورد), no fake metrics, and the synthetic-data label is present on every slide footer and on slide 3. It passes the playbook's deletion/stranger tests in most beats (C1, C3, C4, C7).

What fails is execution repetition, which is exactly the AI-tell the series exists to avoid:

| # | Slide verdict (severity) |
|---|---|
| 01 cover | **2** — headline hook strong; bottom third broken (clipped stamp, unreadable motif, dead void) |
| 02 scene | **2** — clock hands contradict ۱۰:۴۰; ~40% dead ochre void; ochre speaker labels low contrast |
| 03 evidence | **2** — tape and margin notes float in empty space, detached from the sheet; steps semantics ambiguous |
| 04 compare | **3** — pink "bad" highlight is applied to the *good* column; columns 60% empty; ghost words clipped |
| 05 root | **2** — ~45% void; verdict repeats slide 7 verbatim; node widows (شد alone) |
| 06 cost | **2** — poster word works; third impact orphans «شد»; ~50% black void below |
| 07 rule | **2** — 3 points in a 2-col grid leaves a fourth empty quadrant; descriptions orphan «باشد.» / «شود.» |
| 08 Morvariz | **2** — generic ledger skeleton (same as every episode), 17px pills, RECORD watermark, void |
| 09 bench | **1** — strongest save artifact; template furniture (barcode, punch holes, clipped side text) |
| 10 closing | **2** — ~45% void; ghost CASE ROOM clipped at right edge; stock "not X, but Y" quote |

Overall AI-tell severity: **2 (moderate–severe)**. The fixes in §4–§5 are implementable in the two renderer files plus data strings; no new concept is needed.

### The five systemic tells (evidence)

1. **Identical top-heavy + bottom-anchored rhythm.** Slides 2, 5, 6, 7, 8, 10 all push their lower block to the footer with `margin-top:auto` (base CSS: `.scene-lines`, `.root-map`, `.rule-points`, `.mv-ledger`, `.cost-note`, `.close-bottom`), leaving a 330–600px empty band mid-slide. The zine override layer never removes these anchors. This is the single most visible template tell: five different beats, one skeleton.
2. **Cosmetic rotation instead of real asymmetry.** Sheets/cards rotate ±0.5–2° (`.ev-sheet -1.2deg`, `.bench-card -1.6deg`, `.cmp-col ±1.3deg`) but every grid inside is perfectly aligned: root nodes, compare rows, rule points, ledger rows, fact rows. Playbook §4: "same container width, same section anatomy… do not repeat the same slide anatomy consecutively" — rotation on identical anatomy is decoration, not variation.
3. **Repeated furniture in identical positions.** Tape strips (slide 3, but floating — §2.03), hard offset shadows, barcode (slide 9), ghost watermark word (slides 4, 8, 10 — پرس‌وجو/شفاف, RECORD, CASE ROOM), pill stamp top-corner (slides 3, 7), footer folio. A viewer who has seen any other episode can predict every slide of this one before swiping.
4. **The rule sentence is said three times.** Slide 4 verdict «وضعیت را جایی بنویس که کلینیک بخواند», slide 5 verdict (full sentence), slide 7 statement (same full sentence again), then slide 10 restates it as «دنبال راز نیست؛ دنبال وضعیت است». Deletion test: remove slide 5's verdict and nothing is lost; remove slide 7's statement and slide 5's verdict still carries it.
5. **Generic motif for a specific story.** The `phone` motif (`compose-case-room.cjs:496-505`) draws a closed bean/pear blob, a dotted arc and a «؟» circle. It does not read as a handset, a ringing phone, or a call at any size, and on the cover it is cropped by the fact sheet (§2.01). Slide 2 uses a generic wall clock whose hands (fixed `rotate(118deg)`/`205deg` in base CSS) point to roughly 7:20 while the headline says ۱۰:۴۰. A specific moment deserves a drawn artifact, not clip-art furniture (playbook C4).

### Cover thumbnail hook (slide 1)

Pass/fail split. The two-line Lalezar title at 132px («کلینیک زنگ می‌زند:» / «کارم کجاست؟») survives thumbnail size: at ~120px feed width the glyphs are ~13px-equivalent, strokes are heavy, contrast ink-on-newsprint is ~12:1. The hook is concrete and spoken, not aspirational. Failures at thumbnail: (a) the ochre hook box (28px Shabnam → ~3px at thumbnail) is illegible filler — acceptable as colour block, mis-sold as text; (b) the phone motif is an abstract blob with a «؟» — nothing to stop a thumb; (c) the eyebrow «وضعیت و همکاری با کلینیک · پروندهٔ ۰۱۴» is ochre on cream at 24px (≈2.5:1, §3) and vanishes. Fix the motif and bottom-third crop (§4 D1) and the cover passes; today it is a strong headline carrying a broken bottom.

### Save / share triggers

Present but mis-weighted. Slide 7 buries «این اسلاید را نگه دار» in a 19px muted footer line (`.rule-foot`). Slide 9 (bench card) is genuinely saveable — checkbox list on cream card, ink on cream, best contrast in the episode — but the card itself never says «ذخیره کن»; the only save instruction lives in the caption, and the rotated side text `CUT HERE · SAVE THIS CARD · CR-014` is positioned `right:-34px` and clipped off-canvas (not visible in the render). Slide 10's CTA is specific and good («این را برای پذیرش و مدیر ارتباط با کلینیک بفرست»). Net: save trigger = slide 9 artifact (works), share trigger = slide 10 roles (works), explicit save words = buried or clipped (fix in D6/D12).

---

## 2. Typography: Lalezar headlines, Shabnam body

Renderer facts: zine layer forces `.slide *{font-family:'Shabnam'}` then reassigns display selectors to Lalezar 400 (`case-room-zine-style.cjs:16,28-36`); letter-spacing is zeroed on Persian display/mono selectors (good, playbook §6). Sizes below are the zine overrides at 1080px canvas. Phone scale: Instagram feed renders ~360–430 CSS px wide, i.e. a **0.33–0.40× reduction** — a 22px body becomes ~7–9px on screen, 28px becomes ~9–11px, 132px headline ~44–53px.

**What renders correctly**
- ZWNJ joins are right throughout: می‌کند، می‌زند، نمی‌شود (new copy must keep ‌), به‌عنوان، مرحلهٔ، قدم بعدی compounds, دیدن‌اند (slide 9). No broken joins, no tatweel, no space-where-ZWNJ-belongs found in any of the 10 renders.
- Persian digits are used inside Persian sentences everywhere they should be: ۰۱۴، ۱۰:۴۰، ledger times ۰۹:۲۰…, page numbers. Latin is isolated to intended identifiers (`CR-014`, `EX-01`, `CASE ROOM`, `10 EXHIBITS`) inside LTR pills — bidi does not scramble.
- Lalezar at display sizes (58–236px) keeps counters open; dots of ت/پ/چ are distinct diamonds at full size. Shabnam body has clean joins at 25–31px (slides 2 lead, 6 lead, 9 items).

**Where it breaks down**
- **Ochre text on cream ≈ 2.5:1 — fails even the 3:1 large-text floor.** `#C8891B` on `#F3EBDD`/`#FBF5EA`. Affected at small sizes: cover eyebrow (24px), slide 2 `.who` labels (20px bold on cream strips), slide 3 current-step label «در تولید» (red is used there, ok, but see §2.03), slide 5 node numbers ۰۱–۰۴ (17px) and verdict (62px Lalezar — large, still under 3:1), slide 7 point numbers ۰۱–۰۳ (34px), slide 8 ledger times (19px) and `MORVARIZ` kicker word, slide 10 «پروندهٔ بعدی» is ochre on ink (≈6:1, passes — keep). Ink on ochre (≈6:1) and ochre on ink (≈6:1) pass; ochre *type* on cream does not. Fix D5.
- **Microtext below the house 22px floor** (skill: body ≥22–30px at 1080). Inventory in current renders: rail-bottom 16px, page number 18px, case-tag («دفتر سوم · پروندهٔ ۰۱۴») 19px, evidence subtitle 20px, root node subs 20px, fact-sheet rows 20px, rule footer 19px, ledger pills 17px, ledger times 19px, bench footer 19px, closing «قسمت بعد» label 18px, cover art-index 15px / art-cap 16px. At phone scale these are 5–8px: the folio, the synthetic-data disclaimer and the slide-7 save line are effectively unreadable in feed. The disclaimer must stay present (honesty), so raise it, don't shrink it (D6).
- **Page-number bidi reversal.** Footer renders `${fa(page)} / ${fa(10)}` inside RTL (`compose-case-room.cjs:581`); visually it reads «۱۰ / ۱» left-to-right on slide 1. Fix: add `direction:ltr;unicode-bidi:isolate` to `.rail-bottom .pg`, or swap operands.
- **Hamza collapse at small sizes.** «پروندهٔ» at 15–19px (folio, fact sheet, bench footer): the ٔ merges with the ه counter and reads as «پرونده ۰۱۴» with a smudge. Acceptable at ≥22px (D6 sizes), smudgy below.
- **Orphan line breaks (the recurring copy-length bug).** Slide 6 impact 3 ends alone with «شد»; slide 7 point 2 ends alone with «باشد.», point 3 with «شود.»; slide 8 footer ends alone with «می‌شود.»; slide 3 title strands «می‌شود» on line 2; slide 5 node 1 strands «شد»; slide 8 statement strands «پیگیری است.». Six orphans in ten slides — this is a column-width/copy-length problem, fixed by the shortenings in §5 plus D7/D8 widths, not by font shrinking.
- **Cover colon detachment.** In «کلینیک زنگ می‌زند:» at 132px the colon dots sit far left at line end (correct RTL position) but separated from «د» by the ZWNJ gap, reading as two stray dots at thumbnail. Removing the colon (line break already separates the clauses) is cleaner (§5, row 1).
- **Slide 2 time colon** in Lalezar 214px is fine (dots are the glyph), but the Persian ۴ at 214px in Lalezar is easily misread as «F»-like by non-Persian-primed viewers; acceptable for the fa audience, noted for completeness.

---

## 3. Slide-by-slide findings

### 01 — Cover · severity 2
Renders: newsprint bg, eyebrow (ochre, see §2), two-line 132px title, ochre hook box rotated −1.2°, bottom row = `phone` motif (right) + fact sheet (left), ink stamp pill overlapping the sheet's bottom-left corner, footer folio.
Defects: (1) **Stamp clipped** — `.cover-stamp{bottom:-14px}` (`case-room-zine-style.cjs:77`) pushes «پروندهٔ ۰۱۴ · دفتر سوم» below the facts block into the rail-bottom rule; in the render the pill is cut horizontally by the footer line and its text is half-height. (2) **Motif cropped/unreadable** — bean blob + «؟» circle inside a 392px art box; the art-cap «سند مصور · دادهٔ نمایشی» (16px, muted) is squeezed between motif and the rotated fact sheet and partially overlapped. (3) **Dead void** — ~330px of empty newsprint between hook box and bottom row because `.cover-bottom` uses `margin-top:auto`. (4) Fact-sheet row «۱۰ اسلاید · ۱۰ شاهد» repeats the same number twice for no information (hardcoded in `coverSlide`, line 687 — series-wide, flagged here once). (5) Ghost «۰۱۴» in ochre at 13% opacity behind the sheet reads as a stain, not a watermark.
Keep: title lockup, hook-box ink-on-ochre, fact sheet as object. Fixes: D1 + §5 rows 1–2.

### 02 — Scene (۱۰:۴۰ · پذیرش) · severity 2
Renders: full ochre, giant Lalezar time, place chip, cream lead card (30px Shabnam), three dialogue strips bottom-anchored (third strip ink-filled).
Defects: (1) **Clock contradicts the headline** — hands fixed at ~7:20 vs printed ۱۰:۴۰ (base CSS `.scene-clock i{rotate(118deg)}`, `i+i{rotate(205deg)}`; zine only recolours). (2) **~40% void** between lead card and strips (`.scene-lines{margin-top:auto}`). (3) Speaker labels کلینیک/پذیرش in ochre 20px on cream ≈2.5:1 with a currentColor underline — the who/whom of the scene is the lowest-contrast text on the slide. On the ink third strip the ochre label is also weak (≈6:1 for ochre-on-ink passes, but at 20px with underline it competes with the cream text). (4) Lead copy «در حالی که…» formal hinge + vague «پاسخ‌دهنده» (who? reception is named one line earlier in the chip) — §5 row 3. Dialogue itself is the best writing in the episode: spoken, specific, ends on the clinic's «دیروز هم همین را گفتید.» Keep verbatim.
Fixes: D2 (delete clock or compute hands), D5 (labels to `#8A5A08` or ink), D7 void.

### 03 — Evidence سند ۱ · severity 2
Renders: centred cream sheet (rotated −1.2°, ochre hard shadow), black note cards top-right and bottom-left, ochre stamp «جواب تلفنی» top-left, tape strips floating above the sheet, steps row + 4 KV rows inside.
Defects: (1) **Tape floats detached** — tape divs are placed at `top:52px/66px` inside `.ev-wrap` (`compose-case-room.cjs:725-726`) while the sheet is vertically centred (~160px below the wrap top); in the render two beige rectangles hover in empty newsprint, touching nothing. (2) **Notes float detached** — `.ev-note.n1{top:96px}` / `.n2{bottom:44px}` relative to the full-height wrap, so note 1 sits above the sheet's top-right corner and note 2 sits alone at bottom-left, ~200px from the sheet. Reading order (n1 then n2) must be guessed. (3) **Steps semantics ambiguous** — `.mini-ship` classes: steps 1–2 filled («done»), step 3 «در تولید» hollow red (`.missing` — i.e. styled as *missing*, but it means *current*), step 4 hollow ink (future) — current and future differ only by colour, no connector line, no «شما اینجا هستید» cue. (4) Title orphan «می‌شود» alone on line 2 at 58px. (5) Count inconsistency: title says «چند تماس», note 1 says «سه تماس» — pick one (§5 row 4). (6) Rows are passive and vague («در تماس تلفنی معلوم شد») where the scene already established the channel.
Keep: sheet-as-evidence, stamp, synthetic subtitle. Fixes: D3, §5 rows 4–5.

### 04 — Compare سند ۲ · severity 3 (only must-fix-before-anything slide)
Renders: two cream columns (screen-right = «تماس برای هر پرسش» پرس‌وجو; screen-left = «وضعیت قابل خواندن» شفاف), ≠ medallion centre, ochre verdict bar, note below. Columns are ~60% empty below row 4; ghost outline words («پرس‌وجو» / «شفاف») are clipped by the column bottoms.
**Defect (severity driver): the highlight inverts the meaning.** In `compareSlide` (lines 749–758) the left/bad values (`r.a`, تماس column) get no class, while the right/good values (`r.b`, وضعیت column) get `class="bad"` on rows 1–3, styled pink `#F7D3C4` with red `#9E2A0E` text (`.cmp-col.right .cmp-row.bad`, zine line 129–130). Because the DOM-first column renders on the right in RTL, the pink error wash lands on «روی پرونده معلوم است / نوشته‌شده کنار همان مرحله / برآورد ثبت‌شده» — the three *good* answers look like errors, and the bad column (شفاهی، وعدهٔ تلفنی) is clean white. The `bad` flag in data describes column A; the renderer applies it to column B. Any viewer reading colour-first gets the verdict backwards. Row 4 (`bad:false`) then highlights nothing, breaking the pattern mid-column.
Secondary: headline asymmetry by accident («تماس برای هر / پرسش» wraps پرسش alone; «وضعیت قابل خواندن» fits one line) — reserve two-line height on both (D4). Row 4 right value «فقط موارد استثنایی» is a fragment (exceptions to what?) — §5 row 7. Ghost words: delete or shrink (D4).
Fixes: D4 (invert class application + pale-ochre good tint `#F1E2B8`, or no fill on good column), §5 rows 6–7.

### 05 — Root-cause map · severity 2
Renders: 64px Lalezar statement, 4 equal nodes bottom-anchored, ochre broken node 03 («تماس کلینیک»), dashed break band, ochre verdict.
Defects: (1) **~45% void** between statement and `.root-map` (`margin-top:auto`). (2) Four identical boxes in a perfect row; the ±1° alternate rotation is invisible at phone size. Numbers ۰۱–۰۴ sit top-left (LTR corner) in 17px ochre on cream — lowest-contrast numerals in the episode, and visually detached from their RTL labels. (3) Node 1 label orphans «شد» («سفارش ثبت / شد»). (4) The ✕ connector between nodes 02–03 is correct placement (progress known only to technician → call) but 26px ochre on cream, nearly invisible; arrows elsewhere are thin ink. (5) Verdict = slide 7 statement verbatim (see §1 tell 4).
Keep: statement, broken-node ochre fill with ink text (passes contrast), break band. Fixes: D5, D7, D9, §5 rows 8, 11.

### 06 — Cost poster «تماس‌های تکراری» · severity 2
Renders: ink bg, auto-fit Lalezar word in ochre (computed ~164px, edge-to-edge, no clipping — the auto-fit works), rule, lead right / impacts card left, equation note bottom.
Defects: (1) Impact 3 orphans «شد» on its own line (card inner width ~416px at 25px). (2) ~50% of the slide below the grid is empty black; `.cost-note` is margin-auto anchored to the footer, marooned from the content it concludes. (3) Copy: lead «تیم تولید مدام قطع می‌شود» — subject ambiguity (the team? the work?) and «کلینیک حس بی‌خبری گرفت» is translation-ese (حس … گرفت). (4) «وضعیت شفاف = تماس کمتر» — Latin `=` formula poster; acceptable as zine shorthand but it is the same equation-note furniture as other episodes, and «شفاف» was already slide 4's tag.
Keep: the giant word, ink/ochre palette, impacts card with dashed rules. Fixes: D7/D10, §5 rows 9–10.

### 07 — Rule · severity 2
Renders: 106px three-line statement, 2-col points grid (۰۱ top-right, ۰۲ top-left, ۰۳ bottom-right), footer with save line.
Defects: (1) **Empty fourth quadrant** bottom-left — a 3-point rule in a 4-cell grid reads as a missing point ۴. (2) Descriptions orphan «باشد.» (point 2) and «شود.» (point 3) — column width ~470px at 23px. (3) Point numbers ochre on cream (34px, ~2.5:1). (4) Statement line 3 «لابراتوار.» alone — as a deliberate poster widow this one is *almost* defensible (it lands the punch word), but identical wording already ran as slide 5 verdict, so by slide 7 it reads as repetition, not emphasis. (5) Save line «این اسلاید را نگه دار» at 19px muted in the footer — the episode's only on-slide save instruction is its smallest text.
Keep: statement scale, stamp pill. Fixes: D5, D6, D7, D8 (single-column points), §5 rows 12–13.

### 08 — Morvariz record · severity 2
Renders: Latin kicker `ONE CASE RECORD · CR-014 / MORVARIZ`, 60px statement, outlined RECORD ghost behind, 4-row ledger (time/dot/who/text/pill), footer.
Defects: (1) **Generic skeleton** — this ledger is byte-identical in structure to every other episode's Morvariz slide; swap the nouns and it is any episode. Playbook C3 fails here specifically: nothing in the rows is Morvariz- or clinic-specific except the words مرحله/برآورد. (2) Smallest text in the episode: pills 17px, times 19px ochre-on-cream (2.5:1), row text 22px. (3) RECORD ghost at 28% opacity, clipped at left edge, behind the ledger — pure template watermark. (4) Statement orphans «پیگیری است.»; footer orphans «می‌شود.». (5) Row 4 «جواب بدون تماس با تولید ثبت شد» is grammatically stranded (جواب ثبت شد ≠ reception answered without asking) and row 3 implies the clinic sees the stage directly — see §6. (6) ~35% void above the ledger (`margin-top:auto`).
Keep: time-ordered record idea (it contradicts the call-and-ask story concretely). Fixes: D6, D7, D11, §5 rows 14–17.

### 09 — Bench card · severity 1
Renders: ochre field, centred cream card rotated −1.6° with tape top-right, 3 ochre punch dots top-centre, Lalezar title, 4 checklist items (first box ticked in ochre), barcode bottom-right, footer left.
Defects (minor): (1) Side text `CUT HERE · SAVE THIS CARD` clipped off-canvas (see §1). (2) Barcode is decorative bars with no number — fake-specificity furniture; harmless but pure template. (3) Punch dots centred while tape is right — two unrelated fasteners on one card. (4) Item 3 synonym stack «زمان تخمینی به‌عنوان برآورد» (تخمینی ≈ برآورد, said twice) and wording drifts from slide 7 point 3. (5) ~25% ochre void top and bottom (card centred) — acceptable for a tear-off card, the one void that has a physical excuse.
Keep: everything functional — 28px Shabnam ink-on-cream is the most legible body text in the episode; first-item tick creates asymmetry. Fixes: D12, §5 row 18. Alt text for this slide in the draft only repeats the title, omitting the four checklist lines that are the entire save value — replacement alt in §6.

### 10 — Closing · severity 2
Renders: ink bg, cream 92px quote, ochre rule, CTA with ochre side-bar, giant outlined CASE ROOM ghost clipped at right (final M cut), next-episode line bottom-right.
Defects: (1) ~45% void mid-slide (`.close-bottom` auto-anchored). (2) Ghost clipped — `left:-18px` + 236px letters + 100%-width slide overflow hidden crops the last letter; a watermark that doesn't fit reads as a rendering error, not a watermark. (3) Quote is stock contrast staging: «دنبال راز نیست؛ دنبال وضعیت است» = playbook §5/§5b "not X but Y" with parallel دنبال/دنبال repetition, restating slides 5+7 a third time. (4) Footer stack duplicates CASE ROOM twice in 40px (ghost + brand line) plus foot line — three brand repetitions in the bottom 200px.
Keep: CTA specificity (named roles), next-episode pointer, ink closing field. Fixes: D12, §5 row 19.

---

## 4. Exact design changes (implementable values)

Targets: `Z` = `case-room-zine-style.cjs`, `C` = `compose-case-room.cjs`, `D` = episode data in `case-room-data-extra.cjs` (all read-only for this audit; values below are the spec for whoever implements).

- **D1 — Cover (Z §01 + C motif `phone`).** (a) `.z-cover .cover-bottom{margin-top:44px}` and remove auto-anchoring effect by `.z-cover .cover{justify-content:flex-start}`; `.cover-art{width:430px;height:430px}`; `.fact-sheet{padding:24px 26px 20px}`. Dead zone ≈330px → <120px. (b) Stamp: `.cover-stamp{bottom:12px;left:12px;z-index:6}` + `.cover-facts{padding-bottom:30px}` so it can never cross the rail. (c) Replace `motif.phone` drawing with a recognisable ringing phone — smartphone, drawn with rects in the existing 600 viewBox: body `rect x=185 y=70 w=225 h=420 rx=30 stroke-width=6`, screen inner rect + 3 ink lines, speaker slit, home bar; ringing arcs top-right `path M430 120 a90 90 0 0 1 60 110` ×2 (stroke `var(--acc)`, width 7, dasharray `2 14`); speech bubble circle `cx=445 cy=300 r=52` fill `var(--bg)` stroke acc width 5 with «؟» in Shabnam 700 68px fill acc. Delete the bean path entirely. (d) `.art-cap{font-size:19px}` (see D6) and move to `bottom:6px;left:2px` clear of the sheet.
- **D2 — Scene (C `sceneSlide` + Z §02).** Delete `.scene-clock` node (deletion test: duplicates the 214px time, carries no beat). If a clock must stay, compute hands from `s.time`: minute `rotate(min*6deg)`, hour `rotate(((h%12)+m/60)*30deg)` inline (for ۱۰:۴۰ → 240° / 320°). `.z-scene .scene-lines{margin-top:34px}`; `.qstrip{font-size:30px;padding:16px 22px 14px}`; `.scene-lead{margin-top:30px}`.
- **D3 — Evidence (C `evidenceSlide` + Z §03).** Move tape divs inside `.ev-sheet` (absolute, `top:-16px`, first `right:70px`, second `left:70px`) so they physically tape the sheet. Notes: `.ev-note.n1{top:150px}` / `.n2{bottom:130px}` tuned to overlap sheet corners by ~24px (verify against sheet height after copy edits; invariant: note edge must cross sheet edge). Steps: `.mini-ship{position:relative}` + `.mini-ship:before{content:'';position:absolute;top:20px;left:10%;right:10%;border-top:3px dashed rgba(26,23,19,.35)}`; current step (index 2, «در تولید»): dot `background:var(--acc);transform:scale(1.35)`, label ink `#1A1713` weight 700 (not red-hollow); done dots ink-filled; future dot paper-filled. Rename class intent in C: `i===2?'current':''` instead of `'missing'`.
- **D4 — Compare (C `compareSlide` + Z §04) — severity-3 fix.** Apply `bad` class to the **left/bad column** rows: in the `cmp-col left` map use `${r.bad?'bad':''}`; remove `bad` from right column map. CSS: replace `.cmp-col.right .cmp-row.bad` rules with `.cmp-col.left .cmp-row.bad{background:#F7D3C4}` + `.v{color:#9E2A0E}`; right column when `r.bad` gets pale-ochre tint `.cmp-col.right .cmp-row.good{background:#F1E2B8}` (add `good` class there). Headline reserve: `.cmp-head{min-height:112px}` both columns. Row rhythm: `.cmp-row{font-size:24px;padding:17px 0}`. Ghost: `.cmp-ghost{font-size:150px;bottom:14px;opacity:.55}` with stroke alpha `.16→.10` so it sits fully inside the column (it has `overflow:hidden`).
- **D5 — Ochre text on cream (Z, global for z-paper/z-ev/z-cmp/z-root/z-rule/z-mv).** Introduce `--acc-ink:#8A5A08` (≈4.6:1 on cream) and apply to: `.z-paper .kicker`, `.qstrip .who` (on cream strips), `.rnode .n`, `.break-band .bl`, `.rule-point .num`, `.mv-row .t`, `.z-mv .mv-kicker span`, `.root-verdict` (62px — large text, #8A5A08 gives margin), `.cover .eyebrow`, `.stamp` text when on cream. Keep `#C8891B` for fills, dots, shadows, verdict bars, broken node, and all ochre-on-ink uses.
- **D6 — Microtext floors (Z).** `.rail-bottom{font-size:20px}` `.rail-bottom .pg{font-size:20px;direction:ltr;unicode-bidi:isolate}` `.case-tag{font-size:22px}` `.ev-sheet .esub{font-size:22px}` `.fact-sheet .row{font-size:22px}` `.rnode .s{font-size:22px}` `.rule-foot{font-size:22px;color:#1A1713;font-weight:700}` (save line becomes ink, not muted) `.mv-row .t{font-size:22px}` `.mv-row .pill{font-size:20px;padding:3px 12px 2px}` `.bench-foot span{font-size:22px}` `.close-next span{font-size:21px}` `.cover-art .art-index{font-size:17px}` `.cover-art .art-cap{font-size:19px}` `.bench-side{font-size:15px}` (Latin, decorative). Re-check overflow after raising (renderer warns >2px).
- **D7 — Kill the auto voids (Z, per page).** `.z-root .root-map{margin-top:30px}` `.z-mv .mv-ledger{margin-top:32px}` `.z-cost .cost-note{margin-top:30px}` `.z-cost .cost{justify-content:flex-start}` `.z-cost .cost-grid{margin-top:10px}` `.z-close .close-bottom{margin-top:34px}` `.z-close .close{justify-content:flex-start}`. Remaining slack goes to type size/padding in D2/D4/D9/D12, not blank middle.
- **D8 — Rule points single column (Z §07).** `.rule-points{grid-template-columns:1fr;gap:24px;margin-top:36px}` `.rule-point{display:grid;grid-template-columns:200px 1fr;column-gap:30px;align-items:baseline}` (RTL: title block right, description wide left ≈700px → descriptions fit one line at 23px). Num+title stacked in first cell. Empty quadrant eliminated for all 3-point episodes.
- **D9 — Root nodes (Z §05 + D copy).** `.rnode{min-height:224px}` `.root-nodes .rnode:nth-child(even){transform:rotate(1deg) translateY(14px)}` `.root-nodes .rnode:nth-child(odd){transform:rotate(-1deg) translateY(-6px)}` (connectors are siblings — verify selectors against DOM: children alternate rnode/rconn). `.rnode .n{font-size:19px;color:var(--acc-ink)}` (D5). `.rconn.broken{font-size:52px}` so the ✕ registers.
- **D10 — Cost fill (Z §06).** `.z-cost .halftone{display:block;opacity:.32;left:auto;right:-24px;bottom:110px;width:560px;height:250px}` (zine currently `display:none` globally, line 55) to give the lower field a printed texture instead of void; keep `.cost-word` auto-fit as-is.
- **D11 — Morvariz slide (Z §08).** Delete `.mv-ghost` (RECORD) — or, if the series insists, `.mv-ghost{opacity:.10;font-size:150px;bottom:430px}`. Recommended: delete (deletion test passes, tell removed). `.mv-row{padding:16px 18px}` `.mv-row .txt{font-size:24px}` `.mv-row .who{font-size:24px}`.
- **D12 — Closing + bench (Z §09/§10).** `.close-ghost{font-size:180px;left:24px;right:auto;bottom:128px;opacity:.30}` (whole word inside canvas, no cropped M). `.close-quote{font-size:98px}`. Bench: `.bench-side{right:4px}` + `.bench-wrap{padding-right:26px}` so `CUT HERE · SAVE THIS CARD` is visible in the right margin instead of clipped; `.bench-punch{left:26px;transform:none}` aligned with tape side or remove punch dots (recommend remove — one fastener per card). Delete decorative `.bench-foot .bar` barcode or keep (harmless; deletion preferred).

---

## 5. Exact Persian replacement strings (old → new)

Apply in `case-room-data-extra.cjs` entry 014 (fields noted). ZWNJ = ‌. Lengths are chosen against the measured column widths above.

| # | Field | Old | New |
|---|---|---|---|
| 1 | `coverTitle` | کلینیک زنگ می‌زند: کارم کجاست؟ | کلینیک زنگ می‌زند؛ کارم کجاست؟ |
| 2 | `coverHook` | هر کلینیک یک تماس می‌کند؛ هر بار یک نفر در لابراتوار دنبال جواب می‌گردد. | کلینیک زنگ می‌زند؛ جواب را باید از سه نفر جمع کرد. |
| 3 | `scene.lead` | کلینیک تلفن می‌کند و می‌پرسد کار کجاست. پاسخ‌دهنده باید از تکنسین، مسئول تولید و انبار بپرسد؛ در حالی که کلینیک فقط می‌خواهد بداند کار در چه مرحله‌ای است و قدم بعدی چیست. | کلینیک زنگ می‌زند: کار کجاست؟ پذیرش باید از تکنسین، مسئول تولید و انبار بپرسد تا جواب بدهد. کلینیک فقط مرحلهٔ کار و قدم بعدی را می‌خواهد. |
| 4 | `evidence.title` | وضعیت فقط در چند تماس پیدا می‌شود | وضعیت در سه تماس پیدا می‌شود |
| 5 | `evidence.rows[0].v` | در تماس تلفنی معلوم شد | با تماس تلفنی معلوم شد |
| 6 | `compare.note` | وقتی وضعیت قابل خواندن باشد، تماس‌ها از «پرس‌وجو» به «هماهنگی» تبدیل می‌شوند. | وضعیتِ خوانا، تماس را از پرس‌وجو به هماهنگی می‌برد. |
| 7 | `compare.rows[3].b` | فقط موارد استثنایی | تماس فقط برای مورد خاص |
| 8 | `root.nodes[1].sub` | فقط در حافظهٔ تکنسین | فقط تکنسین می‌داند |
| 9 | `cost.lead` | وقتی وضعیت معلوم نباشد، پذیرش تبدیل به مرکز تلفن می‌شود و تیم تولید مدام قطع می‌شود. | وقتی وضعیت معلوم نباشد، پذیرش می‌شود مرکز تلفن و کار تولید مدام وسط می‌افتد. |
| 10 | `cost.impacts[1]` | کلینیک حس بی‌خبری گرفت | کلینیک بی‌خبر ماند |
| 11 | `cost.impacts[2]` | وعده‌های ناهمخوان بین تیم‌ها پخش شد | وعده‌ها با هم نمی‌خواند |
| 12 | `root.nodes[0].label` | سفارش ثبت شد | ثبت سفارش |
| 13 | `rule.points[1].text` | قدم بعدی و مسئولش برای تیم و کلینیک معلوم باشد. | قدم بعدی و مسئولش مشخص باشد. |
| 14 | `rule.points[2].text` | زمان تقریبی به‌عنوان برآورد و با تاریخ به‌روزرسانی ثبت شود. | زمان تحویل برآورد است و تاریخ به‌روزرسانی دارد. |
| 15 | `morvariz.statement` | وضعیت و تغییرهای پرونده کنار هم می‌مانند و همکاری با کلینیک روی همان پرونده قابل پیگیری است. | مرحله و قدم بعدی روی پرونده می‌مانند تا جواب از همان‌جا خوانده شود. |
| 16 | `morvariz.rows[2].text` | درخواست وضعیت داشت؛ مرحله دیده شد | پرسید کار کجاست؛ جواب از پرونده خوانده شد |
| 17 | `morvariz.rows[3].text` | جواب بدون تماس با تولید ثبت شد | بدون پرسیدن از تولید جواب داد |
| 18 | `morvariz.footer` | وقتی پرونده وضعیت دارد، پاسخ دادن به کلینیک کار سختی نیست؛ فقط از همان پرونده خوانده می‌شود. | وقتی وضعیت روی پرونده باشد، جواب از همان‌جا خوانده می‌شود. |
| 19 | `bench.items[2]` | زمان تخمینی به‌عنوان برآورد و با تاریخ ثبت است | زمان تحویل برآورد است و تاریخ دارد |
| 20 | `closing.quote` | کلینیک وقتی می‌پرسد کارم کجاست، دنبال راز نیست؛ دنبال وضعیت است. | پرسش کلینیک یک چیز است: کارم در چه مرحله‌ای است، قدم بعدی چیست؟ |

Notes: #2 also removes the هر…هر بار repetition and aligns the count (سه نفر) with scene + slide 3. #4 aligns چند→سه with note n1. #11 removes the «شد» orphan at 25px in the ~416px card. #13/#14 assume D8 single-column width (~700px descriptions); without D8 they still shorten. #20 deletes the not-X staging and the third repetition of the rule sentence; the question form echoes the cover without copying it. No banned-vocabulary words (جامع/یکپارچه/هوشمند/بهینه) exist in the current copy — keep it that way in the replacements (none introduced above).

---

## 6. Caption audit + revised caption

Current fa caption (draft = data, identical): hook «کلینیک زنگ می‌زند: «کارم کجاست؟»» is concrete and earns the tap — keep. Failures: (1) «مشکل بی‌ادبی نیست» — arguing with no one (playbook §5b staging); nobody accused anyone of rudeness, and the inversion test fails. (2) Speaker drift: caption says «دکتر گفت دیروز هم همین را شنیده» but slide 2's speakers are کلینیک/پذیرش — pick one voice. (3) «حس می‌کند در تاریکی مانده» — translated cliché. (4) «نه از حافظهٔ سه نفر» — second not-X contrast. (5) «کارت میز آخر» is wrong: the bench card is slide 9 of 10; slide 10 is the closing. (6) Paragraph 2 largely re-lists slides 4/7 (مرحله، قدم بعدی، زمان تخمینی) — caption should expand, not re-transcribe. Hashtags (3, topical) pass; no emoji/headers/banned words — pass.

**Evidence boundary (verify before publish):** slides 4 («وضعیت قابل خواندن» for the clinic), 8 row 3 (clinic sees the stage) and the caption imply the clinic reads status itself. The files do not establish a clinic-facing portal/view as a real Morvariz capability. Until verified, use the lab-side phrasing in the replacements above («جواب از پرونده خوانده شد» — by the team) and do not claim direct clinic visibility. The synthetic-data footer/disclaimer is present and correct on all slides and in the draft.

**Revised fa caption (replacement for `caption.fa` in data + `texts.fa.text` in draft):**

> کلینیک زنگ می‌زند: «کارم کجاست؟»
>
> پذیرش باید از تکنسین، مسئول تولید و انبار بپرسد تا جواب بدهد؛ دیروز هم همین تماس تکرار شده. سؤال کلینیک ساده است: کار در چه مرحله‌ای است و قدم بعدی چیست؟
>
> جواب وقتی آماده است که مرحله، قدم بعدی و برآورد تحویل روی همان پرونده ثبت شده باشد. وگرنه هر پرسش یک تماس می‌شود و پذیرش وسط تماس‌های تکراری می‌ماند.
>
> در Morvariz وضعیت پرونده و تغییرهایش کنار هم روی همان پرونده می‌مانند و تیم لابراتوار جواب را از همان پرونده می‌خواند و به کلینیک می‌گوید.
>
> کارت میز اسلاید ۹ را ذخیره کن و برای پذیرش بفرست.
>
> #Morvariz #اتاق_پرونده #ارتباط_با_کلینیک

Alt-text fix worth doing with the same pass (draft asset 09): current alt repeats only the bench title. Replacement: «کارت میز پروندهٔ ۰۱۴: قبل از جواب دادن به کلینیک، این چهار خط را چک کن: مرحلهٔ فعلی روی پرونده به‌روز است؛ قدم بعدی و مسئولش نوشته شده؛ زمان تحویل برآورد است و تاریخ دارد؛ تغییرهای قبلی قابل دیدن‌اند.»

---

## 7. Top-5 must-fix (in order)

1. **Slide 4 inverted highlight (severity 3).** Pink/red "bad" wash sits on the good column's answers (`compareSlide` applies `bad` to column B; data flag describes column A). Implement D4 exactly: class to left column, pale-ochre `#F1E2B8` (or no fill) on the right. Until fixed, the slide teaches the opposite of its verdict.
2. **Cover bottom third.** Stamp clipped by the footer rule, `phone` motif an unreadable cropped blob, ~330px void. D1 (motif redraw, stamp `bottom:12px`, bottom row anchored at 44px not auto). Thumbnail hook currently = strong title over a broken base.
3. **Dead-space template rhythm + floating collage (slides 2, 3, 5, 6, 7, 8, 10).** Remove `margin-top:auto` anchors per D7; attach tape/notes to the sheet per D3; delete or contain the three clipped ghosts (D4/D11/D12). This is the difference between "zine episode" and "same template, new subtitle".
4. **Ochre-on-cream contrast + microtext floors.** `#C8891B` type on cream ≈2.5:1 fails at every small size (§2); introduce `--acc-ink:#8A5A08` for text-on-cream (D5) and raise the sub-22px inventory (D6), including making slide 7's save line ink/bold instead of 19px muted.
5. **Copy orphans, repetition and staging.** Apply §5 rows 1–20 (kills six widows — شد/باشد/شود/می‌شود orphans — the triple rule-sentence repetition, the closing not-X quote, and the caption's بی‌ادبی/تاریکی/«کارت میز آخر» errors), adopt the revised caption in §6, and verify the clinic-facing visibility claim before keeping any "clinic reads the status" phrasing.

With 1–5 done, expected severities: 01→1, 02→1, 03→1, 04→1, 05→1, 06→1, 07→1, 08→1 (ledger genericness remains a series-level note, not an episode defect), 09→0/1, 10→1. Re-render `cr-014-status` only (`--only=cr-014-status`), inspect all 10 at full size plus a contact sheet, and confirm zero overflow warnings before re-staging the existing draft.
