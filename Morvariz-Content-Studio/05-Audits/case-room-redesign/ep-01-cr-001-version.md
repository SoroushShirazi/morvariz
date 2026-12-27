# CASE ROOM redesign audit — EP-01 / CR-001 «نسخهٔ سوم را کی دید؟»

- **Episode:** `cr-001-version`, Vol 1 vermilion, 10 slides, 1080×1350
- **Images audited:** `Morvariz-Content-Studio/03-Processed-Assets/posts/fa/case-room/cr-001-version/01.jpg` … `10.jpg` (all 10 read)
- **Data audited:** `Morvariz-Content-Studio/00-Brand-System/templates/case-room-data.cjs` lines 6–127
- **Draft audited:** `tools/social-studio/content/drafts/2026-12-27-case-room-001-version.json` (note: the assignment glob `*cr-001-version*` does not literally match this filename; located by slug search in the drafts folder and `content/assets/2026-12/case-room/cr-001-version/`)
- **Skill/playbook:** `.agents/skills/anti-slop-instagram/SKILL.md`, `references/anti-slop-playbook.md`
- **Renderer skimmed:** `compose-case-room.cjs` (934 lines), `case-room-zine-style.cjs` (225 lines). Shared files were **not** edited; every fix below is a specification for the integrator.
- **Method/honesty:** Slides were judged from the rendered JPGs as returned by the read tool plus exact CSS/data values read in source. No re-render was performed (shared files are read-only for this audit), so proposed sizes are anchored to the existing renderer values, not to a new proof. Contrast ratios below are computed from the hex values in code (WCAG relative-luminance formula). No reach/save figures are claimed or invented.

---

## 1. Overall verdict

**Conditional pass — do not publish as-is; one fix round on the items in §8 makes it publishable.**

The concept is genuinely anti-slop at the copy level: a specific Tuesday 16:42 phone call, A2 vs A1, a sharper edge, a slip of paper by the bench, and a production queue still building version 1. That is exactly the «نسخهٔ جدید در واتساپ، برگهٔ کنار میز و صف تولید» specificity the playbook demands (C3/C5), and the synthetic-data boundary is honestly labelled in every footer («دادهٔ نمایشی · سناریوی ساختگی»). Slide 6 even refuses fake numbers («هیچ عددی در گزارش نیامد»), which is the correct C6 behaviour.

What betrays the episode is **execution-template residue**, concentrated in five things:

1. **A load-bearing numbering contradiction.** The cover asks about a *third* version and the motif is stamped `v3`, but the body only ever contains V1 (production), an unregistered A2 change, and Morvariz registering it as **V2**. No slide ever shows, explains, or resolves a V3. The title promises a mystery the episode does not keep.
2. **Clipping defects the renderer deliberately does not check.** The cover stamp and caption are sliced by the bottom rail (slide 1), and the closing ghost word is sliced at the right edge (slide 10). `compose-case-room.cjs:905` explicitly exempts cover/closing from the content-overflow check (`decorativePage`), so these shipped silently.
3. **Dead vertical space repeated on slides 1, 2, 5, 6, 7, 8, 10.** Content is pinned to the top and bottom rails with a 35–50% empty band in the middle. Repeated across episodes this becomes the recognisable template rhythm — the carousel equivalent of "same card, different slide".
4. **A wrong clock.** Slide 2's decorative clock does not show 16:42. A generic outline-clock icon that disagrees with the giant time next to it is a pure AI-stock tell — and it fails the deletion test, since the big «۱۶:۴۲» already carries the information.
5. **Inconsistent digit systems.** The same timeline is Persian digits on slide 8 («۱۶:۰۵») and Latin digits on slide 3 («16:05», hardcoded in the shared `chat` visual at `compose-case-room.cjs:604-606`), while the footer page counter renders visually as «۱۰ / ۱».

Two further structural notes for the integrator:

- **The episode `accent: '#FF5B2E'` in `case-room-data.cjs:13` is dead config.** The renderer overwrites it with `VOLUMES[0] = { color: '#E4491F', fg: '#FBF3E4' }` (`compose-case-room.cjs:878-886`). All audit colour values below therefore refer to the *rendered* `#E4491F`. Editing the data file's `accent` alone will change nothing.
- **Lalezar headlines vs Shabnam body is working.** Persian letter joins, ZWNJ in «می‌شود / نمی‌کند / گفت‌وگو», and Persian ی/ک forms render correctly at display sizes. The font problems are *sizes and line breaks*, not shaping: four headlines end in a single orphaned word («دید؟», «معتبر.», «کن.», «نیست.») because titles wrap by width with no manual-break support.

### Cover thumbnail test (slide 1 at feed size)

The hook survives shrinkage: the 132px Lalezar title and the rotated vermilion hook bar read in under a second, and «نسخهٔ اول است» lands as the punchline. Three things degrade it: (a) the orphaned «دید؟» makes line 2 look like a layout accident rather than a punch; (b) the bottom-left stamp is visibly cut off, which reads as a rendering error and undermines trust in an otherwise careful object; (c) the fact-sheet micro-rows (20px) are illegible at thumbnail and compete with the motif instead of supporting it. Fix the break and the clipping and the cover is strong.

### Save / share triggers

- **Save:** slide 9 is a real save artifact — a four-line bench checklist with a «کارت میز · ببر و بچسبان» label. This is the correct utility (playbook §1: checklist, not awareness). It is undermined by the pre-ticked first box (implies the job is partly done) and by the caption calling it «کارت میز آخر» when it is slide 9 of 10.
- **Share:** slide 10's «این را برای تیمی بفرست که نسخه‌ها را در گفت‌وگو نگه می‌دارد» is audience-specific, not generic engagement bait. Good. The caption then asks for *both* save and send in its last paragraph — two asks dilute each other; see §7.

---

## 2. AI-tell severity per slide (0 = none, 3 = blatant)

| Slide | Beat | Severity | Dominant tells |
|---|---|---|---|
| 01 | Cover | **2** | Clipped stamp/caption, orphaned «دید؟», smooth stacked-paper motif with `v3` label, dead middle band |
| 02 | Cold open | **2** | Wrong decorative clock, ~40% empty vermilion band, detached staircase strips |
| 03 | Evidence A | **2** | Tape rectangles floating off the sheet, disconnected black notes, hardcoded chat template, Latin times |
| 04 | Comparison | **3** | Two near-empty mirrored columns, generic outlined V1/V2 ghosts, perfect symmetry |
| 05 | Cause map | **2** | Four identical perfect cards in a grid; cause logic itself is good |
| 06 | Cost poster | **1** | Bold word carries it; remaining tells are the empty lower half and the rule-of-three list |
| 07 | Rule page | **1** | Editorial and calm; tells are the central void and the imperative triplet |
| 08 | Morvariz record | **2** | Generic English `RECORD` ghost watermark, perfectly regular ledger table |
| 09 | Bench card | **1** | Concrete utility; tells are the fake barcode, meaningless punch dots, orphaned «کن.» |
| 10 | Closing | **1** | Strong quote; tells are the cropped ghost word, empty lower-middle, tripled branding |

Systemic tells across the episode (counted once here, not per slide): identical masthead/footer rails on all 10 slides; kicker pinned top-right on every slide; content pinned to opposite rails creating the repeated dead band; outline-Latin ghost words (V1/V2, RECORD, CASE ROOM) doing decoration instead of work; rotation applied mechanically (±0.5–2.4°) to almost every paper element, which reads as a *setting* rather than a hand.

---

## 3. Typography findings (cross-slide, precise)

### 3.1 Lalezar headlines — legibility, dots, hamza

- Lalezar at 58–236px is legible and distinctive; letter joins are correct, including «دوباره‌کاری» on slide 6 (the apparent breaks at و/ا/ر are correct non-joining behaviour, not errors).
- The hamza on «نسخهٔ / پروندهٔ» renders as a small mark over ه. At headline sizes it is readable; at thumbnail size it merges into the ه and the word simply reads «نسخه». Acceptable — do not attempt to fix by removing the hamza (that would be a spelling regression for a cosmetic gain).
- **Orphan line breaks (the real defect).** Because titles wrap purely by `max-width`, four headlines strand one word on line 2: slide 1 «دید؟», slide 7 «معتبر.», slide 9 «کن.», slide 10 «نیست.». A single short final word at display size reads as a wrap accident. Fix by supporting a manual break in title strings (see §6, T-1) and breaking *before* the final two words, not before the last one.
- Slide 9's orphan is the worst case: «کن.» alone on line 2 at 64px looks like a typo. Slide 10's «نیست.» is a deliberate punch-word and is the only defensible orphan; even there, breaking as «حافظهٔ آدم‌ها جای» / «نسخه‌ها نیست.» balances better.

### 3.2 Shabnam body — ZWNJ, joins, sizes at phone width

- Joining is correct throughout: «می‌گوید», «نمی‌کند», «می‌شود», «گفت‌وگو», «نمی‌ماند» all shape properly, ZWNJ included. No letter-spacing is applied to Persian (`.slide *` reset + explicit `letter-spacing:0`), which complies with the playbook §6.
- **Sizes below the house minimum.** SKILL.md §3 sets body ≥22–30px at 1080px canvas. Violations in the rendered episode: rail-bottom 16px (`case-room-zine-style.cjs:48`), case-tag 19px (`:45`), cover art caption 16px (`:71`), art index 15px (`:70`), evidence subtitle 20px (`:105`), chat timestamps 17px (`:113`), compare row labels 19px (`:127`), Morvariz pill tags 17px (`:192`), bench footer 19px (`:209`). At a typical 390px phone width (scale ≈0.36), 16–20px canvas text renders at 6–7px — illegible. These are the elements a rescuer must squint at: timestamps, row labels, pill tags, footers.
- Dots/diacritics in Shabnam are distinct at ≥22px; at 17–20px they blur in the JPEG (quality 93) — another reason the timestamps and labels must go up, not merely be bolder.

### 3.3 Digits — three systems in one episode

| Where | System | Problem |
|---|---|---|
| Slide 3 chat times «16:05» | Latin | Same 16:38 event is «۱۶:۳۸» on slide 8. Hardcoded in shared renderer, not episode data |
| Slide 8 ledger times, slide 2 hero time, node numbers, rule numbers, page counter | Persian | Correct for Persian sentences |
| `CR-001`, `V1/V2`, `A1/A2`, `10 EXHIBITS`, `EX-01` | Latin | Correct — technical Latin isolated per playbook §6 |
| Footer page counter «۱۰ / ۱» (bottom-right, all slides) | Persian but bidi-flipped | In RTL the logical `${page} / ${10}` renders visually as total/page. A reader scanning RTL-first reads "10 / 1". Ambiguous on every slide |

Fix: Persian digits for all *times* (they sit inside Persian narration), Latin only for codes (`CR-001`, `A1/A2`, `V1/V2`), and force the page counter LTR so it reads «۱ / ۱۰».

### 3.4 Contrast (computed from code hex values)

Rendered accent is `#E4491F` on newsprint `#F3EBDD` = **3.36:1**; cream `#FBF3E4` on `#E4491F` = **3.61:1**; `#E4491F` on paper `#FBF5EA` = **3.67:1**; ink `#1A1713` on newsprint = **15.09:1**; cream `#F4EDDF` on near-black `#171512` = **15.64:1**.

- Headlines and bold ≥19px text in vermilion-on-paper pass WCAG AA *large text* (≥3:1). Kickers (22px/700) and speaker labels (20px/700) qualify as large-bold and pass, barely.
- **Failures:** Morvariz pill tags are 17px/700 cream-on-vermilion (3.61:1) — below the large-text threshold (18.66px bold) and below AA-normal 4.5:1. Footer/case-tag text on the vermilion slides (2 and 9) uses `--zmuted: rgba(26,23,19,.6)` (dark ink at 60%) on `#E4491F` at 16–19px — visibly murky in the renders (top-left «دفتر اول · پروندهٔ ۰۰۱» and bottom-left `CR-001 · CASE ROOM` on slides 2/9).
- Dark slides (6, 10) are excellent: cream on `#171512` at 15.6:1, muted `#BDB2A2` at 8.7:1.
- The pink "bad row" text `#9E2A0E` on `#F7D3C4` = 5.40:1 passes. Keep.

### 3.5 Colour bookkeeping

`case-room-data.cjs:13` declares `accent: '#FF5B2E'` (2.85:1 on paper — would have failed even large text). The renderer silently substitutes `#E4491F`. The rendered colour is the better one and matches SKILL.md's Vol 1 spec, but the dead value is a trap for the next editor. The integrator should either delete `accent` from episode data or make the renderer honour it; leaving both invites a future "fix" that recolours the volume to the weaker orange.

---

## 4. Slide-by-slide findings

### Slide 01 — Cover · severity 2

**What works:** Title and hook bar read instantly at thumbnail size. The vermilion hook («…صف تولید هنوز روی نسخهٔ اول است») is specific and lands the story's tension. Lalezar at 132px is the right display voice.

**Defects:**
1. **Numbering contradiction (must-fix).** Title «نسخهٔ سوم را کی دید؟», hook «دو نسخه در گفت‌وگو، یک نسخه روی میز», motif stamped `v3` — but the episode contains only V1, one unregistered change, and a Morvariz-created V2. There is no third version anywhere in slides 2–10.
2. **Clipped stamp.** The black cover-stamp («پروندهٔ ۰۰۱ · اتاق پرونده») is positioned `bottom:-14px` and sliced by the slide edge/rail; the motif caption («سند مصور · دادهٔ نمایشی») is likewise half-swallowed at the bottom edge. This is the single most visible "broken render" cue on the cover.
3. **Orphaned «دید؟».** Line 2 is one word. See §3.1.
4. **Dead middle band.** Roughly the middle third of the canvas is empty newsprint between the hook bar and the bottom block.
5. **Generic motif.** The stacked-papers SVG is smooth-vector sameness: three perfect rounded rectangles, two dotted arc arrows, three ruled lines. The `feTurbulence` rough filter (`compose-case-room.cjs:566`) is too weak at scale 5 to register as hand-drawn at phone size.
6. Fact-sheet rows at 20px are illegible on a phone and duplicate what the hook already said (deletion test: the sheet's «وضعیت: سناریوی نمایشی» row carries the synthetic label, which the footer already carries).

**Copy fix:** §5 items C-1, C-2. **Design fix:** §6 items D-01…D-04.

### Slide 02 — Cold open, «۱۶:۴۲» · severity 2

**What works:** Full vermilion field, giant Persian time, the lead paragraph on a paper card, and three speaker strips with a staircase offset give this slide real poster energy. The copy is the best in the episode: «هیچ‌کس اشتباه نمی‌کند؛ هر کس فقط تکه‌ای از پرونده را در جیب خودش دارد» is a point of view (C5), not marketing.

**Defects:**
1. **The clock is wrong.** The outline clock at left shows approximately 7:20, not 16:42 (hour hand should sit just past the 4; minute hand at 42 minutes). Whether by CSS rotation values or hand-drawing, a viewer who checks — and this slide *invites* checking by printing the time at 214px — catches it instantly. It is also redundant: the hero time already says 16:42.
2. **Dead band.** Lead card ends near 45% height; speaker strips begin near 78%. The middle third is flat vermilion.
3. **Detached strips.** The three strips float ~300px below the paragraph they dramatise, so the eye must travel across void to connect quote to scene. The staircase (`margin-right` 0/36/72px) also breaks on the third strip, which goes full-bleed black — a rhythm change with no content reason.
4. **Footer/muted contrast** on vermilion (see §3.4): top-left case tag and bottom rail are murky dark-on-vermilion at 16–19px.
5. Speaker label «پذیرش» is vermilion on the black strip: 4.57:1 at 20px bold — passes, but it is the weakest text on the slide; acceptable, noted for completeness.

**Copy:** no change needed to scene text except the Monday/V1 alignment in §5 (C-3). **Design:** §6 D-05, D-06.

### Slide 03 — Evidence A, chat reconstruction · severity 2

**What works:** The exhibit sheet with `CR-001 · EX-01` code, dashed rules, and the hot (pink) third bubble correctly stages "the change that never became a record". Rows below (channel / record / active production version) are specific and load-bearing.

**Defects:**
1. **Floating tape.** Two beige tape rectangles hover in empty newsprint above the sheet, taping nothing. Collage that doesn't touch its object reads as decoration pasted by template — the exact "fake zine" tell.
2. **Floating black notes.** «پیام صوتی روی پرونده نیست» (top-right) and «برگهٔ کنار میز فقط دست تکنسین است» (bottom-left) are disconnected from the sheet they annotate and sit in void. Their content is good; their placement is arbitrary.
3. **Latin timestamps** (16:05 / 16:38 / 16:40) contradict the Persian timestamps for the same events on slide 8 (see §3.3). These strings are hardcoded in the shared `chat` visual, so the fix is in the renderer, not the data.
4. **Bidi ambiguity** in bubble 1: «نسخهٔ ۱ ثبت شد — A1 / لبهٔ گرد». The slash between Latin `A1` and Persian «لبهٔ گرد» makes the grouping unclear at a glance.
5. Register slip in bubble 3: «باشه، روی برگه نوشتم» is spoken-casual inside an otherwise professional register. A clinic/lab reconstruction can carry some speech flavour, but «باشه» is the only slang word in the episode and it sits in the most important bubble.
6. Vertical voids above and below the centred sheet (~20% each).

**Copy fix:** §5 C-4, C-5. **Design fix:** §6 D-07, D-08.

### Slide 04 — Comparison V1 / V2 · severity 3 (highest in episode)

**What works:** The two-column confrontation (right = on the desk in RTL reading order, left = in production) is the right diagram, the pink "bad" rows on the production side land instantly, and the verdict bar «اختلاف وارد تولید شد» is concrete.

**Defects:**
1. **Two-thirds empty columns.** Each column is ~900px tall with three data rows at the top and a giant outlined `V1`/`V2` ghost at the bottom. The empty middle of both columns is the most template-like surface in the episode: mirrored rectangles, perfect alignment, giant stencil letters filling nothing.
2. **Ghost letters carry no information** (deletion test: remove them, lose nothing — the column heads already say V1/V2). Outlined Latin stencil at 190px is also a foreign typographic voice inside a Persian Lalezar system.
3. **Category error in row 3.** Label «آخرین ثبت» compares «برگهٔ دستی» (not a registration) against «نسخهٔ دوشنبه» (a registration). The comparison the slide wants is "last *recorded* state vs *unrecorded* state" — the label should admit that.
4. **The third-version sentence** in the note («نسخهٔ سوم نه در گفت‌وگو ماند، نه روی میز؛ اصلاً وارد پرونده نشد») is both grammatically tangled and, per §1, factually unmoored — there is no third version in this slide's own columns.
5. The `≠` badge is a generic UI glyph; it works, but it is the only purely Latin/symbolic element carrying meaning on the slide.

**Copy fix:** §5 C-6, C-7. **Design fix:** §6 D-09.

### Slide 05 — Cause map · severity 2

**What works:** This is the episode's intellectual centre and it reads well: four-stage chain کلینیک ← پذیرش ← تکنسین ← تولید (RTL flow correct, arrows point left), the red `×` break before تولید, «نقطهٔ شکست» band, and the vermilion verdict «هر تغییر تا ثبت نشود، رسمی نیست» as the slide's takeaway. The statement «تصمیم در حافظهٔ سه نفر پخش شد و هیچ‌کدام مالکش نبود» is specific and true to the story.

**Defects:**
1. **Dead band** between statement (ends ~25% height) and the node row (~68%). The void is where the diagram *should* be: the chain is compressed into the bottom strip, so the "map" reads as a caption with boxes.
2. **Identical cards.** Four same-size rectangles (min-height 206px) in a perfect row; rotation ±1° is not enough to break the grid feel. The playbook's "vary layout by content" is violated here even though the *content* varies.
3. **Orphan wrap** in node 02's sub: «تماس تلفنی، بدون» / «ثبت» — «ثبت» alone on line 2.
4. Node numbers (۰۱–۰۴) at 17px vermilion are small; the red filled تولید node is good hierarchy but its sub «هنوز روی نسخهٔ ۱» at 20px cream-on-vermilion (3.61:1) is below AA-normal — it survives only because it is short and bold-adjacent. Bump per §6.

**Copy fix:** §5 C-8 (shorten node 02 sub). **Design fix:** §6 D-10.

### Slide 06 — Cost poster «دوباره‌کاری» · severity 1

**What works:** The strongest single-slide poster in the episode. One 236px Lalezar word, honest refusal of invented numbers, three concrete impacts. Cream-on-black contrast is excellent (15.6:1).

**Defects:**
1. **Empty lower half.** Word + lead + impacts card occupy the top ~55%; below the card is ~450px of void before the «زمان + اعتماد» note at the bottom rail. On an otherwise tight poster this reads as unfinished layout rather than breathing room.
2. **Rule-of-three list.** Three impacts with identical dashed separators — content-driven here (the story really has three costs), so this is a watch item, not a violation. The card rotation (1.2°) and left placement against the right-aligned lead is the episode's best asymmetric moment alongside slide 9.
3. Lead text at 31px is fine; the impacts at 25px are fine. No size defects on this slide.

**Design fix:** §6 D-11 (fill the lower field with the time/trust consequence, set large — currently the note is the smallest text on the slide despite naming the two real currencies).

### Slide 07 — Rule page · severity 1

**What works:** «یک پرونده، یک نسخهٔ معتبر» at 106px is a clean, saveable rule. The three points are imperative and short. The red «قاعدهٔ ثابت» stamp at top-left (the reading *end* in RTL) is a nice diagonal counterweight.

**Defects:**
1. **Central void** (~40%): statement ends ~30%, points are bottom-pinned via `margin-top:auto` on `.rule-points`. Same systemic pinning as slides 5/8.
2. **Orphan «معتبر.»** on line 2 (see §3.1).
3. **Imperative triplet** «ثبت کن / نام ببر / نگه دار» — three same-shape imperatives is the playbook's rule-of-three default. Here the three steps are genuinely sequential (record → attribute → retain), so the structure is defensible; flagged so the integrator keeps it content-driven rather than rhythmic. The real defects are in the *glosses* (see §5 C-9): «کنارش می‌ماند» is ambiguous, and «روی همان ردیف» uses undefined jargon «ردیف».
4. The duplicate footer line («اتاق پرونده · CR-001 · این اسلاید را نگه دار» + `CASE ROOM` at left) repeats the masthead/footer branding already on the slide — third branding hit on one slide.
5. Point body text `#4F473D` at 23px on newsprint = 7.71:1. Fine.

**Copy fix:** §5 C-9. **Design fix:** §6 D-12.

### Slide 08 — Morvariz record (ledger) · severity 2

**What works:** The ledger is the product-truth slide (C4): four timed rows showing registration → change → confirmation → production reading the active version, all on one case. Times in Persian digits here are correct. Footer sentence «پرسش «کدام نسخه معتبر است؟» دیگر به تماس تلفنی نیاز ندارد» is concrete and closes the episode's question.

**Defects:**
1. **Generic English ghost.** `RECORD` in outlined Latin at 190px, rotated −4°, cropped by nothing but meaning nothing — the slide's only Persian-relevant ghost would be «ثبت». As rendered it is the clearest "template watermark" tell on this slide, and it competes with the ledger for the middle band.
2. **Dead band** between statement (~28%) and ledger (~72%), occupied only by the ghost.
3. **Tag category mismatch.** Row tags are ثبت / تغییر / تأیید / **تولید** — the first three are actions, the fourth is an actor. Row 4's event («فقط نسخهٔ فعال دیده می‌شود») is production *observing*, not producing; the tag mislabels the event type within its own table.
4. Statement verb «می‌نشیند» («تغییر روی همان پرونده می‌نشیند») is a metaphor a dental/lab reader must decode; «ثبت می‌شود» says the same thing in the episode's own vocabulary (ثبت is used 15+ times elsewhere).
5. Duplicate branding in the kicker: «ONE CASE RECORD · CR-001 / MORVARIZ» (English, grey `#645B4F` at 20px) sits directly under the masthead «CASE ROOM × MORVARIZ» — same information twice, smaller and greyer the second time.
6. Ledger row text 22px and times 19px: legible but at the floor; pill tags at 17px fail contrast (§3.4).

**Copy fix:** §5 C-10, C-11. **Design fix:** §6 D-13.

### Slide 09 — Bench card (save artifact) · severity 1

**What works:** The episode's utility peak. One rotated card on full vermilion, four checkable lines at a genuinely phone-readable 28px, tape physically on the card, «کارت میز · ببر و بچسبان» label naming the use. This is the slide the caption's save ask points at, and it earns it.

**Defects:**
1. **Orphaned «کن.»** — title breaks «…این چهار خط را چک» / «کن.» at 64px. Worst orphan in the episode (§3.1).
2. **Pre-ticked first box.** Item 1 renders with a vermilion tick, items 2–4 empty. On a takeaway card this implies "1 of 4 done" — a status the user never declared. A bench card should arrive blank (or all four ticked as "the standard").
3. **Fake barcode.** The decorative barcode strip at the card foot encodes nothing; it is a stock "document" glyph. On a card meant to be screenshot/print-used, a non-functional barcode is a pure AI tell and fails the deletion test.
4. **Punch dots.** Three vermilion dots at the card top mimic binder holes on a card that will never be bound; they read as decoration copied from a template.
5. **Checklist grammar.** Items are declarative fragments («…معلوم است / …ثبت شده / …تبدیل شده / …خبر دارد») presented as checks under an imperative title («چک کن»). Either the title or the items should choose a mood; and item 3's «به یک ردیف» again uses the undefined «ردیف» jargon.
6. Card foot text at 19px `#5C5448` (6.14:1 on paper — passes, small).

**Copy fix:** §5 C-12. **Design fix:** §6 D-14.

### Slide 10 — Closing · severity 1

**What works:** «حافظهٔ آدم‌ها جای نسخه‌ها نیست» is a quotable, specific closing line; the CTA names the exact recipient («تیمی که نسخه‌ها را در گفت‌وگو نگه می‌دارد»); the next-episode pointer («پروندهٔ بعدی: قالب برگشتی») in vermilion 39px is a clean series hand-off.

**Defects:**
1. **Cropped ghost word.** `CASE ROOM` at 236px with `left:-18px` runs off the right edge; the final `M` is sliced mid-letter. Unlike slide 1's stamp, this could pass as intentional bleed — but the slice through the M's bowl reads as clipping, not composition, especially paired with slide 1's identical accident. One deliberate bleed per episode is a style; two identical edge-clips are a bug pattern (and both are invisible to the renderer's overflow check, §1).
2. **Empty lower-middle** (~40% black between CTA and ghost) — on a closing slide this is closer to acceptable (quiet ending), severity kept at 1 for this reason.
3. **Triple branding:** masthead «CASE ROOM × MORVARIZ», then `CASE ROOM` brand block bottom-left, then foot line «CASE ROOM / اتاق پرونده · ۰۰۱» in the data (`closing.foot`) plus the standard rail. Two of the three can go.
4. The quote's line break («…جای نسخه‌ها» / «نیست.») is the one defensible orphan (§3.1) but balancing it costs nothing.

**Design fix:** §6 D-15.

---

## 5. Exact Persian replacement strings (old → new)

All strings are quoted exactly as they appear in `case-room-data.cjs` (episode CR-001, lines 6–114) or, where marked, in the shared renderer. Apply verbatim; do not paraphrase. Items are ordered by slide.

**C-1 — Cover title (fixes the missing third version).**
- Old: `نسخهٔ سوم را کی دید؟`
- New: `نسخهٔ دوم را کی دید؟`
- Rationale: the body contains exactly two versions (V1 in production, the unregistered A2 change registered in Morvariz as V2). Every other fix below aligns to this.

**C-2 — Cover hook (old hook counts to four versions).**
- Old: `دو نسخه در گفت‌وگو، یک نسخه روی میز؛ صف تولید هنوز روی نسخهٔ اول است.`
- New: `همان یک تغییر، سه جا پراکنده است؛ صف تولید هنوز نسخهٔ ۱ را می‌سازد.`
- Rationale: one change scattered across voice note / desk slip / production queue is the episode's actual root cause (slide 5). Uses Persian digit ۱ inside a Persian sentence.

**C-3 — Monday-version/day alignment (slides 2 and 4).** Slide 8 registers V1 on Tuesday 16:05, so «نسخهٔ دوشنبه» as the standing version contradicts the episode's own corrected timeline.
- Scene lead, old fragment: `آخرین چیزی که دیده نسخهٔ دوشنبه بوده`
- Scene lead, new fragment: `آخرین چیزی که دیده نسخهٔ ۱ بوده`
- Technician line, old: `ما نسخهٔ دوشنبه را داشتیم.`
- Technician line, new: `آخرین نسخه‌ای که دیدم، نسخهٔ ۱ بود.`
- Compare row (slide 4), old value `b`: `نسخهٔ دوشنبه`
- Compare row (slide 4), new value `b`: `نسخهٔ ۱، ثبت‌شده`

**C-4 — Evidence bubble 1 (slide 3; string lives in shared renderer `compose-case-room.cjs:604`, not in data).**
- Old: `نسخهٔ ۱ ثبت شد — A1 / لبهٔ گرد`
- New: `نسخهٔ ۱ ثبت شد؛ رنگ A1، لبهٔ گرد`
- Rationale: removes the bidi-ambiguous slash between Latin `A1` and Persian.

**C-5 — Evidence bubble 3 (slide 3; `compose-case-room.cjs:606`).**
- Old: `تکنسین: «باشه، روی برگه نوشتم» — جایی ثبت نشد`
- New: `تکنسین: «روی برگه نوشتم» — در پرونده ثبت نشد`
- Rationale: drops the episode's only slang («باشه»), parallel with the other bubbles' register.

**C-6 — Compare row 3 label/value (slide 4; a slip of paper is not a «ثبت»).**
- Old label: `آخرین ثبت` → New label: `آخرین وضعیت`
- Old `a`: `برگهٔ دستی` → New `a`: `فقط برگهٔ دستی`
- (`b` handled in C-3.)

**C-7 — Compare note (slide 4; removes the phantom third version).**
- Old: `نسخهٔ سوم نه در گفت‌وگو ماند، نه روی میز؛ اصلاً وارد پرونده نشد.`
- New: `نسخهٔ دوم نه روی پرونده ثبت شد، نه به صف تولید رسید؛ فقط در پیام و برگه ماند.`

**C-8 — Root-cause node 02 sub (slide 5; also fixes the orphan wrap «ثبت» alone).**
- Old: `تماس تلفنی، بدون ثبت`
- New: `تماس بدون ثبت`

**C-9 — Rule glosses (slide 7).**
- Point 2 text, old: `تأییدکنندهٔ تغییر باید روی همان ردیف معلوم باشد.`
- Point 2 text, new: `نام کسی که تغییر را تأیید کرده، روی همان پرونده معلوم باشد.`
- Point 3 text, old: `نسخهٔ قبلی پاک نمی‌شود؛ کنارش می‌ماند تا قابل برگشت باشد.`
- Point 3 text, new: `نسخهٔ قبلی پاک نمی‌شود؛ در پرونده می‌ماند تا بشود برگرداند.`
- Rationale: «ردیف» is undefined product jargon for a first-time viewer; «کنارش» (next to what?) is ambiguous. Point 1 unchanged.

**C-10 — Morvariz statement verb (slide 8).**
- Old: `تغییر روی همان پرونده می‌نشیند و نسخهٔ فعال را همه از یک جا می‌خوانند.`
- New: `تغییر روی همان پرونده ثبت می‌شود و همه نسخهٔ فعال را از یک جا می‌خوانند.`

**C-11 — Morvariz ledger row 4 (slide 8; tag must be an action like the other three).**
- Old tag: `تولید` → New tag: `مشاهده`
- Old text: `فقط نسخهٔ فعال دیده می‌شود` → New text: `نسخهٔ فعال را دید`

**C-12 — Bench card items (slide 9; parallel full predicates, jargon removed).**
- Item 2, old: `نام تأییدکنندهٔ تغییر ثبت شده`
- Item 2, new: `نام تأییدکنندهٔ تغییر در پرونده ثبت شده است`
- Item 3, old: `پیام صوتی به یک ردیف روی پرونده تبدیل شده`
- Item 3, new: `پیام صوتی به یک ثبت روی پرونده تبدیل شده است`
- Item 4, old: `تولید از آخرین تغییر خبر دارد`
- Item 4, new: `تولید از آخرین تغییر باخبر است`
- Items 1 unchanged (`نسخهٔ فعال روی پرونده معلوم است` — spoken-professional register is correct here).

**C-13 — Motif version label (slide 1; in shared renderer motif `version`, `compose-case-room.cjs:313-326`).**
- Old SVG text: `v3` → New SVG text: `v2`
- Rationale: aligns the cover motif with C-1/C-7. (If the integrator prefers to keep a visible "third" beat, the alternative is to add an explicit unregistered-change row everywhere — far more invasive; renumbering is the smaller honest fix.)

**Explicitly not changed (reviewed, keep):** scene lead's main clause; slide 5 statement and verdict; slide 6 lead and all three impacts; slide 7 point 1; slide 8 footer; slide 10 quote and CTA; cover genre «نسخه‌ها و تحویل کار». These are specific, natural, and free of playbook-banned vocabulary (no «راهکار یکپارچه», no fake percentages, no «تصور کنید…», no stacked exclamations).

---

## 6. Exact implementable design changes (values)

Selectors refer to `case-room-zine-style.cjs` unless a `compose-case-room.cjs` line is given. All values are at the 1080px canvas.

### Typography system

**T-1 — Manual line-break support for display titles (fixes all four orphans).**
Renderer: in the cover/rule/bench/closing title templates, render `\n` as `<br>` (escape HTML first). Data breaks:
- `coverTitle` (after C-1): put the break token between «را» and «کی» in logical order — line 1 = «نسخهٔ دوم را», line 2 = «کی دید؟».
- `rule.statement`: break before «معتبر»: line 1 = «یک پرونده، یک نسخهٔ», line 2 = «معتبر.» is still one word — instead reduce font (T-2) so it fits as «یک پرونده،» / «یک نسخهٔ معتبر.» via break after «پرونده،».
- `bench.title`: break before «چک کن»: line 1 = «قبل از شروع کار، این چهار خط را», line 2 = «چک کن.»
- `closing.quote`: break before «نسخه‌ها»: line 1 = «حافظهٔ آدم‌ها جای», line 2 = «نسخه‌ها نیست.»

**T-2 — Title sizes after breaking.**
- `.cover-title`: 132px → **118px**, `line-height:1.14` keep, `max-width:960px` keep. Two balanced lines instead of 3+1 words.
- `.rule-statement`: 106px → **96px**, `line-height:1.24` keep.
- `.bench-title`: 64px keep (break only).
- `.close-quote`: 92px keep (break only).

**T-3 — Small-text floor (SKILL.md body ≥22px; fixes §3.2 violations).**
- `.rail-bottom`: 16px → **19px**; `.rail-bottom .pg`: 18px → **20px**, add `direction:ltr` (fixes «۱۰ / ۱» flip, §3.3).
- `.case-tag`: 19px → **21px**.
- `.cover-art .art-cap`: 16px → **19px**, `bottom:0` → `bottom:30px` (lifts it clear of the rail; see D-02).
- `.cover-art .art-index`: 15px → **17px**, `letter-spacing:.06em` → `0`.
- `.fact-sheet .row`: 20px → **22px**, padding `7px 0` → `6px 0`. (Or delete the two middle rows per D-03 — preferred.)
- `.ev-sheet .esub`: 20px → **22px**.
- `.chatline .t`: 17px → **19px**, width 56px → **64px**.
- `.cmp-row`: 22px keep; `.cmp-row .k`: 19px → **21px**.
- `.rnode .n`: 17px → **19px**; `.rnode .s`: 20px → **21px**.
- `.mv-row .t`: 19px → **21px**; `.mv-row .pill`: 17px → **19px**, padding `2px 11px 1px` → `3px 12px 2px` (19px bold crosses the WCAG large-text threshold, fixing the 3.61:1 pill failure in §3.4 without a colour change).
- `.bench-foot span`: 19px keep (6.14:1, short text).
- `.edit` sweep: add a small-text vermilion token for labels on paper — `.qstrip .who` and `.cmp-row .v` bad-state already use `#9E2A0E`; extend `--acc-dark:#B9320F` for `.kicker` (22px) is unnecessary (3.36:1 passes large-bold), so **do not** recolour kickers; the floor raises above fix the actual failures.

**T-4 — Muted text on vermilion slides (slides 2, 9).**
- `.z-scene, .z-bench`: `--zmuted: rgba(26,23,19,.6)` → **`rgba(251,243,228,.85)`**. This single token fixes the murky case-tag and bottom rail on both vermilion slides (§3.4) and affects nothing else.

### Slide-specific layout / motif

**D-01 — Cover stamp clipping (slide 1).**
- `.cover-stamp`: `bottom:-14px` → **`bottom:8px`**; `left:18px` keep; shadow `4px 4px 0 var(--acc)` keep.
- Renderer (`compose-case-room.cjs:905`): remove the `decorativePage` exemption from the **width** check at minimum — i.e. still warn on `slideWide > 2` for cover/closing. (Height exemption for intentional bleed is defensible; width-slicing a letter is not.)

**D-02 — Cover motif caption/art (slide 1).**
- `.cover-art`: 392×392px → **352×352px**; `.cover-art{transform:rotate(-2deg)}` keep.
- `.cover-art .art-cap`: `bottom:30px` (per T-3), `left:4px` keep.
- Motif SVG (`version`, compose lines 320–326): change `v3` rect label to `v2` (C-13); add `transform="rotate(-4 356 411)"` to that rect group so the tag sits like a sticker, not a grid cell. No other motif geometry changes — the rough filter at scale 5 is acceptable once the label stops contradicting the story.

**D-03 — Cover fact sheet (slide 1).** Preferred: delete rows «وضعیت» and «سری» (the synthetic label is already in every footer; سری is duplicated by the stamp). Keep three rows: ژانر / سندها / نسخهٔ فعال تولید. If the integrator keeps four rows, T-3 sizes apply and `.fact-sheet{padding:22px 24px 16px}` keep.

**D-04 — Cover dead band (slide 1).**
- `.cover .eyebrow{margin-bottom:10px}` → `margin-bottom:26px`
- `.cover-hook{margin-top:18px}` → `margin-top:56px`
- `.cover-bottom{margin-top:auto}` — verify in base CSS; if absent add it in zine layer so the bottom block stays rail-pinned while the title block breathes. Net effect: void moves from a dead centre band into even top/bottom breathing.

**D-05 — Remove the wrong clock (slide 2).**
- Zine layer: `.z-scene .scene-clock{display:none}`. Reclaim the 170px by `.scene-lead{margin-top:28px}` (was 20px) and `.scene-place{margin-top:14px}` (was 8px). Deletion-test rationale: the 214px hero time carries the information; an icon that disagrees with it can only subtract trust. (Alternative if a clock is beloved: set hour-hand rotation to 141deg / minute-hand to 252deg for 16:42 — but deletion is the smaller, safer change.)

**D-06 — Scene dead band + strip attachment (slide 2).**
- `.z-scene .content{justify-content:flex-start}` (verify base doesn't space-between).
- `.scene-lines{padding-top:16px}` → **`margin-top:auto`** so strips pin to the bottom *as a block attached to the lead card's column*, and increase strip font `.qstrip` 27px keep, padding `13px 20px 11px` → `16px 20px 14px` to claim ~30px vertical. The remaining band then reads as poster field around a top+bottom composition rather than a hole between two fragments. Additionally cap the band by enlarging `.scene-lead` 30px → **32px**, `line-height:1.85` keep.

**D-07 — Evidence tape must touch the sheet (slide 3).**
- Remove the two free-floating tape divs from the evidence template; add one tape element inside `.ev-sheet`: `position:absolute; top:-16px; right:56px; width:124px; height:30px; background:#F2D486; opacity:.88; transform:rotate(-3deg); box-shadow:2px 2px 0 rgba(26,23,19,.18)`. (`.ev-sheet` needs `position:relative` — add it.)
- `.ev-note.n1{transform:rotate(2.4deg)}` keep; reposition notes to overlap the sheet edge by ≥12px: `.ev-note` container offsets — set note 1 `top`/`left` so its corner tucks under the sheet's top-right corner, note 2 tucked at bottom-left. If the notes are absolutely positioned in the base template, adjust their coordinates in the zine layer rather than restructuring HTML.

**D-08 — Evidence digit unification (slide 3).**
- `compose-case-room.cjs:604-606`: replace Latin `16:05 / 16:38 / 16:40` with Persian `۱۶:۰۵ / ۱۶:۳۸ / ۱۶:۴۰` (and apply C-4/C-5 bubble text). Ideally data-drive these three lines from `morvariz.rows` times so the hardcoded chat can never drift from the ledger again; minimum fix is the literal replacement.

**D-09 — Comparison columns (slide 4).**
- `.cmp-ghost{display:none}` (deletion test, §4 slide 04).
- `.cmp-row` 22px → **25px**, add `padding:14px 0` (base value to be confirmed by integrator; target ≈+9px per row).
- `.cmp-head h3` 43px keep.
- `.z-cmp .content{gap:26px}` and `.cmp-cols{flex:0 1 auto}` so columns size to content; `.cmp-verdict{margin-top:auto}` already bottom-pins the verdict. Net: ~180px of former column-void becomes row breathing room and inter-block gap.
- If the integrator wants the columns taller for poster proportion, add a bottom-anchored status stamp *inside* each column instead of the ghost: right column «روی میز: برگهٔ دستی», left column «در صف تولید: نسخهٔ ۱» at Shabnam 700 21px `#9E2A0E` (left/bad) / `#1A1713` (right). This fills the void with the slide's actual claim.

**D-10 — Cause map fills its field (slide 5).**
- `.root-statement` 64px → **70px**, `line-height:1.35` → `1.3`.
- Add a connector band between statement and nodes: a dashed SVG path (clinic → acceptance → technician → production) at **height:110px**, stroke `#1A1713` 3px dasharray `8 7`, with the break `×` in `var(--acc)` 5px at the technician→production segment. This occupies the current void with the diagram the slide title promises ("نقشهٔ علت").
- `.rnode{min-height:206px}` → **`min-height:176px`**; `.rnode .l` 38px keep; `.rnode .s` per T-3 (21px). Uneven node heights (176/196 alternating via nth-child) break the perfect-grid feel without new assets.
- `.rconn` 42px keep.

**D-11 — Cost poster lower field (slide 6).**
- `.cost-impacts{padding:18px 22px 14px}` → `padding:24px 26px 18px`; `.imp` 25px → **27px**, padding `10px 0` → `13px 0`.
- `.cost-lead` 31px keep, add `max-width:640px`.
- Render `cost.note` («زمان + اعتماد») split as two large outlined words above the bottom rail: Lalezar **64px**, `-webkit-text-stroke:2px #F4EDDF`, `color:transparent`, `opacity:.55`, positioned `margin-top:auto`. This converts the void into the slide's second claim (the two currencies lost) instead of leaving the smallest text on the poster at the rail. `.z-cost .cost-note` 26px solid keep *below* it as the caption.

**D-12 — Rule page distribution (slide 7).**
- `.rule-points{gap:14px 28px}` → `gap:22px 28px`; `margin-top:auto` → **`margin-top:44px`**; add `.rule-points{flex:1; align-content:space-evenly}` so the three points distribute through the middle instead of clustering at the rail. Net: void becomes spacing between arguments.
- `.rule-point .pd` 23px → **25px**, `line-height:1.65` keep.
- Delete the duplicated left footer brand on this slide only if the template allows per-page suppression (`.z-rule .rule-foot b{display:none}` hides «CASE ROOM» while keeping «اتاق پرونده · CR-001 · این اسلاید را نگه دار» — the save instruction is the useful half).

**D-13 — Morvariz slide (slide 8).**
- `.mv-ghost{display:none}` (English watermark deletion, §4). If a ghost is required by series consistency, replace content with «ثبت»: Lalezar 200px, `-webkit-text-stroke:2px var(--acc)`, `opacity:.16`, `transform:rotate(-3deg)`, anchored left-centre. Default recommendation: delete.
- `.mv-statement` 60px → **66px**, `line-height:1.42` → `1.38`.
- `.mv-row{padding:13px 18px}` → `padding:16px 18px`; `.mv-row .txt` 22px → **24px**.
- Kicker duplication: `.z-mv .mv-kicker b` (the grey English line) → `display:none`, or restyle to Persian «در Morvariz» at Shabnam 700 22px `var(--acc)`. Do not keep both the masthead and an English subtitle saying the same thing.

**D-14 — Bench card (slide 9).**
- Untick item 1: remove the `:first-child .box:after` tick rule in the zine layer (`.bench-item:first-child .box:after{content:none}`), or remove `first-child` from the base selector. All four boxes arrive empty.
- `.bench-foot .bar{display:none}` (fake barcode deletion); ensure the foot text «اتاق پرونده · پروندهٔ ۰۰۱» remains, Shabnam 500 19px keep.
- `.bench-punch{display:none}` (binder dots on an unbound card). If the punch row is load-bearing for the series template, recolour to cream `#FBF3E4` at opacity .5 — but deletion is cleaner for this episode.
- Tape: keep single tape on card (already correct placement), `transform:rotate(2.2deg)` keep.
- Card rotation −1.6° keep — this slide's rotations finally touch the object they rotate.

**D-15 — Closing (slide 10).**
- `.close-ghost`: 236px → **176px**, `left:-18px` → `left:0`, add `white-space:nowrap`. At 176px Lalezar, «CASE ROOM» (9 glyphs incl. space) measures ≈980px < 1000px content width — full word on-canvas, no sliced M.
- `.close-quote` break per T-1; size 92px keep.
- Branding: hide the bottom-left `CASE ROOM` brand block on this page (`.z-close .close-brand{display:none}`) — masthead + rail already brand the slide; the foot line «CASE ROOM / اتاق پرونده · ۰۰۱» (`closing.foot`) then reads as the colophon it is, not a third logo.

### Grain / texture note

`.slide:after` grain at opacity .16 (paper) is nearly invisible after JPEG q93; the cream fields read as flat vector. Raise paper-slide grain to **opacity:.22** and keep dark slides at .13 (screen blend). Do **not** add halftone dots back globally — `.halftone{display:none}` (zine line 55) was a deliberate de-templating; if texture is wanted on the cover only, scope it: `.z-cover .halftone{display:block; opacity:.16}`. The playbook explicitly warns against swapping one template for "grain + chaos" as the new default; texture here should serve the newsprint metaphor, not announce itself.

---

## 7. Caption audit (fa)

Current fa caption (draft `texts.fa.text`, = data `caption.fa`):

> سه‌شنبه ساعت ۱۶:۴۲، دکتر زنگ می‌زند: «رنگ را A2 کردم؛ رسید؟» تکنسین می‌گوید آخرین چیزی که دیده نسخهٔ دوشنبه بوده.
>
> هیچ‌کس دروغ نمی‌گوید. نسخهٔ جدید در یک پیام صوتی است، نسخهٔ قبلی روی برگهٔ کنار میز، و صف تولید هنوز روی نسخهٔ اول مانده. تصمیم بین سه حافظه پخش شده و هیچ‌کدام مالکش نیست.
>
> نتیجه‌اش دوباره‌کاری است: نوبت بیمار عقب می‌افتد، تکنسین دوباره روی همان کار وقت می‌گذارد و اعتماد بین کلینیک و لابراتوار ترک می‌خورد.
>
> راه‌حل پیچیده نیست: یک نسخهٔ معتبر، ثبت‌شدن نام تأییدکننده، و نگه‌داشتن نسخهٔ قبلی به‌جای پاک‌کردنش. در Morvariz هر تغییر روی همان پرونده ثبت می‌شود تا همه یک نسخه را ببینند.
>
> اسلایدها را ورق بزن و کارت میز آخر را ذخیره کن. این پرونده را برای کسی بفرست که هنوز نسخه‌ها را در گفت‌وگو نگه می‌دارد.

**What passes:** First line is a concrete hook with a real time and a quoted question (playbook caption rule 1). No invented numbers, testimonials, guarantees, or clinical claims. Paragraphs expand rather than repeat the slides. Persian digits used consistently inside Persian sentences; `A2` correctly isolated Latin. Ends with actions, not a «لینک بایو». Hashtags: 3, focused — within house style.

**Defects:**

1. **Factual slip: «کارت میز آخر».** The bench card is slide **9 of 10**; the last slide is the closing. A reader swiping to the end looking for the saveable card finds the quote slide instead. (Same slip in en: "the bench card on the last slides" — softer, still wrong.)
2. **Two asks in the final line** (save *and* send). Playbook: one natural action. The slides already carry the send CTA (slide 10); the caption should carry one primary ask. Recommendation: save-primary, since slide 9 is the save artifact and slide 10's CTA remains visible in-carousel.
3. **Dialogue mismatch with slide 2.** Caption: «رنگ را A2 کردم؛ رسید؟» Slide 2: «رنگ را A2 کردم، فرم لبه هم عوض شد.» The caption is an expanded article, so paraphrase is allowed — but a verbatim-looking quote that silently drops the edge change weakens the evidence chain the episode is built on. Align by folding the edge change in (done in the revision below).
4. **«نسخهٔ دوشنبه»** — inherits the C-3 timeline contradiction. Revision uses «نسخهٔ ۱».
5. **Minor staging tells** (playbook §5b, individually harmless, worth one pass): «هیچ‌کس دروغ نمی‌گوید.» is a dramatic one-liner; «راه‌حل پیچیده نیست:» is a stock transition. Both survive in the revision in softened form because they are grounded in the story rather than borrowed authority — flagged, not must-fix.
6. **Synthetic-data label:** the caption itself carries no «نمایشی/ساختگی» marker; every slide footer does («دادهٔ نمایشی · سناریوی ساختگی»), and the draft has a `disclaimers.fa` field. If the platform ever strips images or the post is reshared text-only, the label vanishes. One short closing line in the caption is cheap insurance; included in the revision as a plain final sentence (not hashtag-stacked, not emoji).

### Revised fa caption (apply verbatim to `caption.fa` / draft `texts.fa.text`)

```
سه‌شنبه ساعت ۱۶:۴۲، دکتر زنگ می‌زند: «رنگ را A2 کردم، فرم لبه هم عوض شد؛ رسید؟» تکنسین می‌گوید آخرین نسخه‌ای که دیده نسخهٔ ۱ است.

هیچ‌کس دروغ نمی‌گوید. تغییر تازه در یک پیام صوتی است، رونوشتش روی برگهٔ کنار میز و صف تولید هنوز روی نسخهٔ ۱ مانده. تصمیم بین سه حافظه پخش شده و هیچ‌کدام مالکش نیست.

نتیجه‌اش دوباره‌کاری است: نوبت بیمار عقب می‌افتد، تکنسین دوباره روی همان کار وقت می‌گذارد و اعتماد بین کلینیک و لابراتوار ترک می‌خورد.

یک پرونده، یک نسخهٔ معتبر: تغییر روی همان پرونده ثبت شود، نام تأییدکننده معلوم باشد و نسخهٔ قبلی پاک نشود. در Morvariz همه نسخهٔ فعال را از یک جا می‌خوانند.

کارت میزِ اسلاید ۹ را ذخیره کن؛ قبل از شروع هر کار، همان چهار خط چک‌لیست است. این پرونده ساخته‌شده و نمایشی است و اطلاعات بیمار واقعی ندارد.
```

Hashtags unchanged: `#Morvariz #اتاق_پرونده #لابراتوار_دندانسازی` (3 tags; the long third tag is a watch item for search behaviour, not a correctness defect — keep or replace with `#لابراتوار` at the integrator's discretion; this audit does not claim reach data for either).

Alt texts in the draft are adequate slide summaries and already Persian-first; slide 2's alt text contains the old «نسخهٔ دوشنبه» phrasing and should be updated to the C-3 wording when the scene lead changes. No alt-text redesign is otherwise recommended.

---

## 8. Top-5 must-fix list (in order)

1. **Renumber the episode (C-1, C-2, C-7, C-13).** Title «نسخهٔ دوم را کی دید؟», hook «همان یک تغییر، سه جا پراکنده است…», slide-4 note rewritten, motif `v3`→`v2`. This is the only defect that makes the episode *wrong* rather than merely imperfect — the cover currently reviews a version that never appears.
2. **Un-clip the cover and closing (D-01, D-15 + renderer check).** `.cover-stamp{bottom:8px}`, `.close-ghost` 176px/`left:0`, and stop exempting cover/closing from the width-overflow warning (`compose-case-room.cjs:905`). Clipped type is the fastest trust-killer a feed scroller sees.
3. **Kill the wrong clock (D-05).** `.z-scene .scene-clock{display:none}`. A stock icon contradicting the printed time next to it is the single most screenshot-able "AI-generated" cue in the set.
4. **Fix the four orphan headline breaks (T-1, T-2)** and redistribute the bottom-pinned blocks (D-04, D-09, D-10, D-12). Balanced two-line titles («کی دید؟» with its question word, «چک کن.» with its verb) plus content-filled middles (cause-map connector band, distributed rule points) remove the repeated dead-band rhythm that makes slides 1/5/7/8 feel stamped from one skeleton.
5. **Unify digits and lift the small-text floor (T-3, T-4, D-08).** Persian times in the slide-3 chat (renderer lines 604–606, with C-4/C-5 bubble text), LTR page counter («۱ / ۱۰»), rail-bottom 19px, pill tags 19px, and `--zmuted` cream on vermilion slides. This converts a dozen sub-legible labels into phone-readable text and removes the visible "two systems" seam between slides 3 and 8.

---

## 9. Evidence boundaries & what was not verified

- All judgments on shaping, joins, and breaks are from the ten rendered JPGs named above; all sizes/colours cited are from the two renderer files and episode data as they exist in the tree today.
- Contrast figures are arithmetic from hex values in code (listed in §3.4), not measurements from the JPEGs.
- No claim is made about Instagram reach, save rates, or audience behaviour; threads about hashtags and posting cadence were deliberately excluded.
- No files other than this audit were created or modified. Renderer, data, drafts, calendar, and images are untouched, per assignment constraints.
