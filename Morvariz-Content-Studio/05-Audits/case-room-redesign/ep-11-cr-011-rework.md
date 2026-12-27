# EP-11 — CR-011 «دوباره‌کاری که شمرده نشد» — anti-AI-slop redesign audit

- Episode: `cr-011-rework`, CASE ROOM پروندهٔ ۰۱۱, Vol 2 deep teal `#0E6B63`
- Slides inspected at full size: `Morvariz-Content-Studio/03-Processed-Assets/posts/fa/case-room/cr-011-rework/01.jpg … 10.jpg` (1080×1350)
- Copy source: `case-room-data-extra.cjs:258-381` · Draft: `tools/social-studio/content/drafts/2026-12-29-case-room-011-rework.json`
- Renderer skim: `compose-case-room.cjs` + `case-room-zine-style.cjs` (Lalezar display, Shabnam body)
- Skill rules applied: `.agents/skills/anti-slop-instagram/SKILL.md` + `references/anti-slop-playbook.md`
- Contrast ratios below were computed for the exact hex pairs cited (WCAG relative-luminance formula), not estimated.

## Overall verdict

**Do not publish as-is. Redesign pass required — concept is strong, execution reads template-generated.**

This is not screenshot-plus-headline slop: the idea is specific (rework that leaves the report but eats profit), the Persian is mostly natural, and slide 9 is a genuinely saveable bench card. But the render betrays a fixed 10-beat skeleton: identical masthead/footer on every slide, identical 2px ink borders, identical hard offset shadows, identical pill stamps rotated 3°, identical dashed rows, systematic ±1–2° rotations — and, worst, `margin-top:auto` in the shared renderer pushes content to the footer leaving 35–55% dead voids on slides 1, 3, 5, 6, 7, 8, 10. Add a floating piece of tape attached to nothing (slide 3), a clock whose hands disagree with its own «۱۴:۰۰» (slide 2), a clipped stamp (slide 1), clipped ghost words (slides 4, 10), and a salmon-pink accent smuggled into a teal volume (slide 4), and the carousel reads as a zine costume over a SaaS grid — precisely the "anti-slop aesthetic as new default" the playbook warns against (§3).

The copy also chants one triplet — علت + زمان + مواد/متریال — on slides 4, 5, 7, 8, 9 and the caption, repeats «هر دوباره‌کاری یک ردیف هزینه دارد» verbatim on slides 5 and 7, and repeats the slide-6 paradox nearly verbatim as the slide-10 quote. Deletion test failures: slides 5→7 and 6→10 lose almost nothing if deleted. Units of terminology drift (مواد/متریال, بازسازی/دوباره‌سازی/دوباره‌کاری) make it sound machine-assembled rather than written once by a lab person.

**Overall AI-tell severity: 2/3 (obvious template execution over a real idea).** Cover thumbnail hook: 6/10. Save trigger: 7/10 potential (slide 9), currently diluted. Share trigger: 6/10.

## AI-tell severity per slide (0 = none … 3 = severe slop)

| Slide | Beat | Severity | One-line reason |
|---|---|---:|---|
| 01 | Cover | 2 | Clipped stamp, stray ghost rectangles, orphan «نشد», tiny unreadable ledger |
| 02 | Scene ۱۴:۰۰ | 2 | Generic perfect-circle clock contradicting the time; arithmetic strip stagger |
| 03 | Evidence سند ۱ | 3 | Tape floating on empty background; `visual:'none'` — evidence with no evidence |
| 04 | Compare سند ۲ | 2 | 65% empty columns; pink highlight on the *good* column; clipped ghost words |
| 05 | Root-cause map | 2 | ~40% void; four identical boxes in a row; break shown only by a tiny × |
| 06 | Cost poster | 3 | >50% black void; teal-on-black «هزینهٔ پنهان» at 2.87:1 contrast |
| 07 | Rule | 2 | Void + zig-zag reading order ۰۱→۰۳→۰۲; two of three rule texts are tautologies |
| 08 | Morvariz record | 2 | Void; Latin RECORD ghost clipped; mixed person/department actors |
| 09 | Bench card | 1 | Best slide; only the pre-ticked box, barcode and punch-dot trio betray template |
| 10 | Closing | 2 | ~50% void; CASE ROOM ghost cropped at right edge; quote repeats slide 6 |

Severity scale: 0 none · 1 mild series skeleton · 2 obvious template rhythm · 3 unfinished/generic enough to read as generated.

## Cross-cutting findings (all slides)

### Template repetition / smooth-vector sameness
- Identical rails: top «CASE ROOM × MORVARIZ» + logo disc, «پروندهٔ ۰۱۱ • دفتر دوم», bottom «CR-011 · CASE ROOM / دادهٔ نمایشی · سناریویی ساختگی / ۱۰ / N» on all 10 slides (zine-style `.rail-top/.rail-bottom`). Series recognition is legitimate; zero variation across beats is not — the eye learns the skeleton by slide 3 and skims.
- Every paper object: 2px solid `#1A1713` border + hard shadow offset down-right (9–14px, always positive-x — an LTR drop-shadow habit inside an RTL layout) + dashed separator rows. Rotations alternate mechanically (`rnode:nth-child(even/odd)`, qstrip margins 0/36/72px arithmetic progression on slide 2).
- Ghost outline words as decoration: slide 4 «کارکرد/حاشیه» (clipped at column foot), slide 8 «RECORD», slide 10 «CASE ROOM» (right edge cropped mid-letter), slide 1 ghost «۰۱۱» reduced to two pale teal rectangles peeking from behind the fact sheet. Decoration that fails the load-bearing test and, when clipped, reads as a cropping error.
- Newsprint grain is set to opacity .16 multiply — effectively invisible in the JPEGs. The cream fields render as flat digital fills, which is what makes the voids feel unfinished rather than like paper.
- Generic icons: slide 1 loop motif (perfect circle arrows around a document with a squiggle) and slide 2 clock are uniform-stroke vector icons, not the "rough inked" motifs the SKILL promises. Manufactured irregularity (second offset stroke, torn corner) is specified per slide below.

### Typography — Lalezar headlines
- Legible and distinctive at full size; sizes: cover 132px/1.14, root statement 64px, cost word 236px, rule 106px, bench 64px, closing 92px (zine-style lines 64, 139, 159, 170, 201, 216). At phone width (~390px display) divide by ~2.77: cover ≈48px effective — fine.
- Weak points are glyph-level: Lalezar's heavy strokes swallow dots. Slide 7 «ردیف» — the two dots under final ی sit inside the thick tail and smear at thumbnail size. Slide 6 «هزینهٔ پنهان» — the ئ hamza/dots crowd above the stem and read as a blob on the black ground. Slide 1 «شمرده» — triple dots of ش merge into the headline mass at thumbnail.
- Lalezar Persian zero «۰» is a full round counter: slide 2 «۱۴:۰۰» renders looking like Latin "14:00" with oversized colon dots. Not illegible — arguably friendly — but inconsistent with Shabnam's Persian zeros on slide 8 («۱۰:۱۵»), and the colon pair dominates the time.
- Orphan line breaks are systematic: slide 1 title leaves «نشد» alone; slide 1 hook leaves «نیامد.» alone; slide 6 lead leaves «می‌شود.» alone; slide 8 statement leaves «شود.» alone; slide 3 note 1 leaves «نمی‌شود» alone. One orphan is drama; five is a wrapping algorithm (fixed `max-width` + oversized display type) that nobody eyeballed per slide.

### Typography — Shabnam body, sizes, contrast
House minimum is body ≥22px at 1080 (`SKILL.md` §3). The following render below it and fail on a phone (≈1080→390px, so 20px ≈ 7px effective):
- `.rail-bottom` 16px (every slide), `.case-tag` 19px, fact-sheet rows 20px, `.art-cap` 16px, evidence `.esub` 20px, compare row keys 19px, record times 19px, tag pills 17–18px, bench foot 19px, rule foot 19px. Fine at 100% zoom, micro-copy in the feed.
- ZWNJ joins are correctly encoded in the data (دوباره‌کاری، نمی‌داند، ثبت‌نشده، بی‌حساب) and Shabnam breaks the join properly — but at 20–23px the ZWNJ gap reads like a word space («نمی‌داند» on slide 2 looks like «نمی داند»), so several lines parse as typos on mobile. This is a size problem, not a data problem.
- Persian digits are used consistently inside Persian text (۰۱۱، ۱۴:۰۰، ۱۰/۱) and Latin digits are isolated in codes (CR-011, EX-01) — correct bidi hygiene throughout. Slide 5 node numbers ۰۱–۰۴ sit top-left inside RTL boxes while the flow reads right-to-left: order cue fights reading direction.
- Verified contrast: teal `#0E6B63` on cream `#F3EBDD` = **5.37:1** (fine for the 22px bold kickers); cream `#FBF5EA` on teal = **5.86:1** (slides 2/9 fine); muted `#6B6254` on cream = **5.07:1** but at 16px regular weight it still disappears on a phone screen in daylight; teal `#0E6B63` on ink `#171512` = **2.87:1** — fails even large-text AA (3:1) for the 236px cost word, and fails badly for slide 10's 39px teal «پروندهٔ بعدی». On teal-ground slides (2, 9) the header/footer muted ink at .6 opacity on `#0E6B63` is near-invisible in the renders.

### Persian copy — system-level
- Natural spoken-professional register overall; no banned marketing lexicon (no جامع/یکپارچه/هوشمند/بهینه). Specificity is real: حاشیهٔ برگه، تغییر شفاهی، فایل ناقص.
- Terminology drift for the same act/object across 10 slides: دوباره‌کاری / بازسازی / دوباره ساخته شد / دوباره‌سازی; مواد / متریال alternating slide by slide. A human writes one word and keeps it.
- The علت+زمان+مواد triplet is chanted on slides 4 (title, rows, note), 5 (node subs), 7 (all three points), 8 (statement + four tags), 9 (all four items), and the caption. Rule-of-three as a structural crutch (playbook §5) — by slide 8 the reader is pattern-matching, not reading.
- Duplicated morals: slide 5 verdict = slide 7 statement (verbatim except comma); slide 6 lead ≈ slide 10 quote. Two beats each carry nothing the other doesn't.
- Count muddle: cover hook «سه بار دوباره ساخته شد» (one job, three times) vs slide 2 «سه کار مشابه» (three jobs, once each) vs title «دوباره‌کاری که شمرده نشد» (singular). The episode never decides whether it is one case remade thrice or three cases remade once.

### Cover thumbnail hook (slide 1)
At feed-thumbnail size the only surviving elements are the black Lalezar title and the teal hook bar. The hook is 28px Shabnam → ~10px effective, wraps with «نیامد.» orphaned, and is unreadable in the grid. The loop motif at ~392px in the bottom row shrinks to a generic recycle icon; the fact sheet's 20px rows are texture, not information. The middle third of the cover is empty cream — the most valuable real estate (first ~0.5s of attention) is blank. Hook verdict: title carries it alone; everything else is below the fold of perception. A big «۳×» or three tally slips would state the hook at thumbnail size; the current design states it nowhere.

### Save / share triggers
- Save: slide 9 bench card is the right artifact (printable checklist) and the caption names it — but calls it «کارت میز آخر» when it is slide 9 of 10, and its first box arrives pre-ticked, telling the saver the example is already done. Save strength today: moderate.
- Share: slide 10 «این را برای مدیر تولید و مالی بفرست» names two specific roles — good, specific, not engagement bait — but sits under a repeated quote in a half-empty black slide, and the closing never reminds the reader that slide 9 is the save. One action per surface is correct; the two surfaces should cross-reference.

## Slide-by-slide findings

### Slide 01 — Cover · severity 2
- Title «دوباره‌کاری که شمرده نشد» strong; break leaves «نشد» orphaned bottom-right (see replacement + forced-break spec below).
- Cover stamp «پروندهٔ ۰۱۱ · دفتر دوم» is **clipped by the footer rail** — bottom half of the black stamp is sliced off in the render. Blocking defect.
- Two pale teal rectangles peek from behind the fact sheet (ghost «۰۱۱» mostly hidden) — reads as stray sticky notes / layering mistake.
- Fact sheet rows (ژانر/سندها/وضعیت/سری) are metadata filler at 20px: fails deletion test (cut them, nothing is lost) and is pure noise at thumbnail.
- Loop motif: perfect-circle arrows, uniform stroke — stock-icon register, contradicts the rough-ink system. The teal arc segment also has a stray hollow triangle at lower right that reads as a rendering artifact.
- Void: ~35% of the slide between hook bar and bottom row is empty.

### Slide 02 — Scene ۱۴:۰۰ · severity 2
- Clock icon hands show ≈7:20 while the headline time is ۱۴:۰۰. A viewer who notices loses trust in every number after it. (At 14:00 both hands point at 12.)
- Header/footer muted ink on teal ground nearly invisible (top-left «پروندهٔ ۰۱۱» and bottom rail wash out).
- Q-strips stagger by exact 36px steps with rotations −0.5°/+0.7°/−0.3° — formula, not collage. The third strip (مالی, black) is the only real accent.
- Technician answers only two of the manager's three implied causes; the third job's cause is never mentioned anywhere on the slide — narrative hole (fix in strings).
- Lead box is the best-set text in the episode (30px/1.85) but its first line breaks «این» to the end («…نمی‌داند این / دوباره‌کاری…») — acceptable rag, noted for completeness.

### Slide 03 — Evidence سند ۱ · severity 3
- `visual: 'none'` in data: the "evidence" slide contains a table and nothing else. No slip, no handwriting, no artifact — the beat is load-bearing in name only.
- A strip of tape floats alone at top-left in empty cream, attached to nothing. Top-right tape sits above the black note, also unattached. This is the single most "generated template" tell in the episode.
- Note 1 (top right) wraps to three lines with «نمی‌شود» orphaned; note 2 (bottom left) splits «را می‌خورد» onto line 2. Both notes at 21px.
- Row 3 value «علت ثبت‌نشده» is an absence presented as a value — clever in principle, but as rendered it looks like a missing cell (fix: em-dash convention, below).
- The sheet floats mid-slide with large voids above and below; nothing anchors the composition.

### Slide 04 — Compare سند ۲ · severity 2
- Columns stretch ~70% of slide height; content ends at ~35%. Bottom 65% of each column is empty paper with the ghost word clipped by the column's bottom border («کارکرد» descenders cut).
- Salmon highlight `#F7D3C4`/`#9E2A0E` (5.40:1, legible) is applied to the **good** column's first three rows — pink reads as danger/error, and the fourth good row («روی پرونده و گزارش») is unhighlighted for no stated reason. The data flag `bad:true` is landing on the wrong visual column. Also: salmon is a Vol-1 vermilion tint inside the Vol-2 teal episode — a third accent with no system reason.
- The ≠ glyph in the teal disc renders as a small crossed-equals that at phone size looks like a corrupted character; the verdict line's leading «×» lands at the far (left) end after RTL flex — an orphaned punctuation mark.
- Left column row مواد = «نامعلوم» (one word) breaks the phrase rhythm of the other rows.
- Verdict sentence itself is good copy; «بی‌ثبت» is a strained compound (elsewhere the episode correctly uses ثبت‌نشده).

### Slide 05 — Root-cause map · severity 2
- ~40% void between statement and node row (`margin-top:auto` again). The map — the slide's whole job — is squeezed into the bottom strip.
- Four identical boxes in a perfect row; the "broken" node is marked only by teal fill + a small × connector that is invisible at phone size. The actual break (ثبت در حاشیه) deserves a visual event, not a 20px glyph.
- Node 4 label «سود پنهان» / sub «گزارش ناقص» mismatch: sub describes reporting, label describes profit. Node subs drift terminology (بازسازی، مواد) as noted.
- Bottom verdict duplicates slide 7's headline verbatim (deletion failure).
- Node numbers top-left inside RTL boxes fight the right-to-left flow.

### Slide 06 — Cost poster · severity 3
- «هزینهٔ پنهان» in `#0E6B63` on `#171512` = **2.87:1** — the episode's biggest word is its lowest-contrast element. Muddy, not poster-like.
- Bottom ~55% of the slide is empty black. The note («دوباره‌کاری = زمان + مواد + فرصت») is pinned to the footer by `margin-top:auto`, leaving a void no motif, receipt, or tally occupies.
- Impacts list is a rule-of-three of parallel passive pasts («…ماند / …شد / …شد») — generic enough for any lab (stranger test fails).
- Lead's paradox («از صورت مالی حذف نمی‌شود؛ از سود حذف می‌شود») is the episode's best sentence and is then spent twice (slide 10). «صورت مالی» is accountant-speak for a bench audience.
- Eq. note uses «مواد» while slide 7/9 use «متریال» for the same slot.

### Slide 07 — Rule · severity 2
- Reading order zig-zags: ۰۱ علت (top right) → ۰۳ مواد (bottom right) → ۰۲ زمان (mid left). RTL eye path hits 03 before 02. The 2-column grid with 3 items is the cause.
- Two of three rule texts are defective Persian: زمان's «کار/مرحله» slash leaves two options unresolved; متریال's «از موجودی و هزینه کم شود» literally subtracts material *from cost* — wrong collocation (exact fixes below).
- Statement repeats slide 5's verdict word-for-word.
- ~35% void mid-slide; points pinned to bottom.
- Rule foot («این اسلاید را نگه دار») is the right save cue but set at 19px muted — the one instruction meant to be acted on is among the smallest text on the slide.

### Slide 08 — Morvariz record · severity 2
- Statement orphans «شود.» on line 3.
- Latin ghost «RECORD» at 190px outline, clipped at left edge and sitting in the void — decoration with no Persian-series reason.
- Ledger actors mix taxonomy: تکنسین (person), تولید (department), انبار (department), مالی (department) — who recorded what is muddled; row 2's passive «ثبت شد» under «تولید» doesn't parse.
- Tags علت/زمان/مواد/گزارش mix three inputs with one output; «گزارش» should be «هزینه» to match the footer's claim.
- Times ۱۰:۱۵→۱۰:۲۰→۱۰:۲۵ then jump to ۱۴:۰۰ with no marker that this is a flashback to the same afternoon's scene — minor, but the 3.5-hour gap invites a comment the episode doesn't earn.
- 22px ledger text is legible when zoomed; at feed size the ledger is a textured block (acceptable for a record beat, but the void above it is not).

### Slide 09 — Bench card · severity 1
The strongest slide: one artifact, one job, readable 28px items, honest tape + punched holes olds the collage fiction together.
- First checkbox is pre-ticked («علت… روشن است» ✓) while the other three are empty — the saver cannot tell whether this is an example state, a completed step, or decoration. For a card whose purpose is to be copied blank, all four boxes should start empty (or the tick removed).
- Barcode strip (repeating-linear-gradient) at bottom right is a generic SKU/e-commerce motif with no lab meaning — and it is the only element on the card that belongs to a different product.
- Three teal punch dots at top-center read as browser-window controls (template chrome), not punched card holes.
- Items are declarative states («روشن است / ثبت شده / کم شده / دیده می‌شود») in mixed aspect — a checklist should be imperatives or uniformly verifiable states.
- Card centered with large teal voids top/bottom is fine for a save artifact; the foot («اتاق پرونده · پروندهٔ ۰۱۱», 19px) is the only sub-22px text worth raising.

### Slide 10 — Closing · severity 2
- Quote repeats slide 6's lead in shortened form; as the final beat it should land, not echo.
- «CASE ROOM» ghost at 236px is cropped at the right edge (final M cut) — reads as a layout error, not a deliberate bleed (contrast slide 8's RECORD, cropped at left: the two crops are inconsistent accidents, not a system).
- ~50% void mid-slide. CTA is well-aimed (مدیر تولید و مالی) but isolated; no pointer back to slide 9's save.
- «پروندهٔ بعدی» line in teal `#0E6B63` on ink ground = 2.87:1 at 39px — fails large-text AA; the next-episode hook is the least legible Persian on the slide.
- Redundant label pair: «قسمت بعد» (small, above) + «پروندهٔ بعدی:» inside the title itself.

## Exact Persian replacement strings (old → new)

Apply in `case-room-data-extra.cjs` CR-011 entry; sync the same strings into draft `altText` fields where noted. All «old» strings are verbatim from the data file.

| # | Field | Old → New |
|---|---|---|
| 1 | `coverHook` | سه بار دوباره ساخته شد؛ زمان و مواد رفت، ولی در هیچ گزارشی نیامد. → **سه بار از نو ساخته شد؛ زمان و متریال رفت، در گزارش نیامد.** (with forced break after «رفت،» — see design spec D3) |
| 2 | `scene.lead` | سه کار مشابه پشت سر هم دوباره ساخته شده‌اند. هیچ‌کس نمی‌داند این دوباره‌کاری چقدر زمان و متریال برده، چون فقط در حاشیهٔ برگه‌ها و حافظهٔ تکنسین‌ها ثبت شده. → **سه کار مشابه پشت سر هم دوباره ساخته شده‌اند. هیچ‌کس نمی‌داند هر سه کار چقدر زمان و متریال برده‌اند؛ همه‌چیز فقط در حاشیهٔ برگه‌ها و حافظهٔ تکنسین‌ها مانده است.** |
| 3 | `scene.lines[1].text` (تکنسین) | یکی به‌خاطر تغییر، یکی فایل ناقص. → **یکی به‌خاطر تغییر شفاهی برگشت، یکی فایل ناقص بود؛ سومی را یادم نیست.** |
| 4 | `evidence.title` | دوباره‌کاری ثبت شد، هزینه نه → **دوباره‌کاری ثبت شد، هزینه‌اش نه** |
| 5 | `evidence.rows[2].v` | علت ثبت‌نشده → **— علتی یادداشت نشده** |
| 6 | `evidence.notes[0].text` | ثبت «دوباره شد» بدون زمان و مواد، تحلیل نمی‌شود → **«دوباره شد» بدون زمان و متریال یعنی بدون تحلیل.** |
| 7 | `compare.rightTitle` + row label | علت + زمان + مواد → **علت + زمان + متریال** · label مواد → **متریال** |
| 8 | `compare.rows[3].b` | از موجودی کم شده → **از موجودی کم و هزینه‌اش ثبت شده** |
| 9 | `compare.verdict` | دوباره‌کاری بی‌ثبت، سود واقعی را پنهان می‌کند → **دوباره‌کاری ثبت‌نشده سود واقعی را پنهان می‌کند** |
| 10 | `root.statement` | بازسازی انجام شد اما هیچ ردی از هزینه‌اش روی پرونده نماند. → **دوباره‌کاری انجام شد، اما هیچ ردی از هزینه‌اش روی پرونده نماند.** |
| 11 | `root.nodes[1]` | label بازسازی کار / sub زمان + مواد → **label دوباره‌کاری / sub زمان + متریال** |
| 12 | `root.nodes[3].sub` | گزارش ناقص → **گزارش سود ناقص است** |
| 13 | `root.verdict` | هر دوباره‌کاری یک ردیف هزینه دارد. → **هزینه در حاشیه ماند، در پرونده نیامد.** (slide 7 keeps the aphorism; slide 5 now states the break) |
| 14 | `cost.lead` | دوباره‌کاری اگر شمرده نشود، از صورت مالی حذف نمی‌شود؛ از سود حذف می‌شود. → **دوباره‌کاری شمرده‌نشده از گزارش حذف می‌شود، ولی از سود کم می‌شود.** (slide 10 keeps the aphorism; slide 6 now states the mechanism — no more duplicate beat) |
| 15 | `cost.impacts` | مواد مصرف‌شده بی‌حساب ماند / زمان تکنسین دوباره خرج شد / علت واقعی دوباره‌کاری تکرار شد → **متریال مصرف‌شده در انبار ثبت نشد / زمان اضافه روی پرونده ثبت نشد / علت‌ها ثبت نشد که اشتباه تکرار شد** (objects named: انبار، پرونده — no invented hours/counts) |
| 16 | `cost.note` | دوباره‌کاری = زمان + مواد + فرصت → **دوباره‌کاری = زمان + متریال + فرصت** |
| 17 | `rule.points[0].text` | علت دوباره‌کاری با دستهٔ مشخص ثبت شود. → **علت دوباره‌کاری با یک دستهٔ مشخص روی پرونده ثبت شود.** |
| 18 | `rule.points[1].text` | زمان اضافه روی همان کار/مرحله ثبت شود. → **زمان اضافه روی همان مرحلهٔ کار ثبت شود.** |
| 19 | `rule.points[2]` | title مواد → **متریال** · text متریال مصرف‌شده از موجودی و هزینه کم شود. → **متریال مصرف‌شده از موجودی کم شود و هزینه‌اش روی پرونده ثبت شود.** |
| 20 | `morvariz.statement` | دوباره‌کاری روی همان پرونده با علت، زمان و مواد ثبت می‌شود تا هزینهٔ واقعی کار دیده شود. → **دوباره‌کاری روی همان پرونده ثبت می‌شود؛ با علت، زمان و متریال، تا هزینهٔ واقعی کار دیده شود.** |
| 21 | `morvariz.rows[0].text` | کار برای بازسازی برگشت؛ علت: تغییر شفاهی → **کار برگشت برای دوباره‌سازی؛ علت: تغییر شفاهی** |
| 22 | `morvariz.rows[3].tag` | گزارش → **هزینه** |
| 23 | `bench.title` | وقتی کاری دوباره ساخته می‌شود، این چهار چیز را ثبت کن. → **وقتی کاری دوباره ساخته شد، علت، زمان، متریال و هزینه‌اش را ثبت کن.** |
| 24 | `bench.items[0]` | علت دوباره‌کاری روشن است → **علت دوباره‌کاری مشخص است و روی پرونده ثبت شده** |
| 25 | `bench.items[2]` | متریال مصرفی از موجودی کم شده → **متریال مصرف‌شده از موجودی کم شده** |
| 26 | `bench.items[3]` | هزینهٔ واقعی در گزارش کار دیده می‌شود → **هزینهٔ دوباره‌کاری در گزارش همان پرونده دیده می‌شود** |
| 27 | `closing.next` | پروندهٔ بعدی: انبار گردی آخر ماه → **انبارگردی آخر ماه** (the «قسمت بعد» kicker already says it; de-duplicate) |

Keep unchanged (they work): cover title, «هزینهٔ پنهان، سود واقعی را می‌خورد» (slide 3 note 2), slide 4 note's first clause, slide 10 quote + CTA.

## Caption audit

Current fa caption (data + draft identical): opens by restating slide 2's lead verbatim («سه کار مشابه پشت سر هم دوباره ساخته شده‌اند…»), retells slides 3–4, restates slide 8's claim, and closes «اسلایدها را ببین و کارت میز آخر را ذخیره کن.»

Faults, against `SKILL.md` §2/§4 and playbook §5/§7:
1. **No hook.** Line 1 is a scene summary, not a concrete tap-earner. The cover hook («سه بار…») is stronger and unused.
2. **Repeats the slides instead of expanding them.** ~80% of the caption is paraphrase of slides 2/4/8. The expanded-article job (why the third slip has no cause; what «حاشیه» costs at month-end) is not done.
3. **Evidence boundary missing in-caption.** A synthetic scenario is asserted in the indicative («در Morvariz هر دوباره‌کاری… ثبت می‌شود») with no نمایشی marker in the caption body; the demo disclaimer lives only in slide footers (16px) and the draft's separate `disclaimers` field. The Morvariz capability sentence is present-tense product claim — it must match a real capability or be framed as the workflow the case demonstrates.
4. **Wrong save pointer.** «کارت میز آخر» — the bench card is slide 9, not the last slide. A saver who follows the instruction literally lands on the closing slide.
5. Two actions stacked («اسلایدها را ببین و… ذخیره کن») plus slide 10's send — pick save in caption, send on slide 10 (already there).
6. Good: 3 hashtags, no emoji rows, no markdown, «از جیب لابراتوار» is vivid and human. «لابراتوار» spelling is the common Iranian loan form; keep.

### Revised caption (fa) — drop-in replacement

```
سه بار از نو ساخته شد؛ هزینه‌اش در هیچ گزارشی نیامد.

مدیر می‌پرسد چرا برگشتند، مالی می‌پرسد هزینه کجا ثبت شده. روی برگه‌ها فقط نوشته شده: «تغییر»، «فایل ناقص» — و برای سومی هیچ‌کس چیزی یادش نیست. وقتی علت، زمان اضافه و متریال مصرفی روی همان پرونده ثبت نشود، از گزارش حذف می‌شود، ولی از سود و از وقت تکنسین کم می‌شود؛ و چون معلوم نیست کدام اشتباه گران‌تر است، همان اشتباه دوباره تکرار می‌شود.

این پرونده نمایشی است، اما الگویش واقعی است: دوباره‌کاریِ ثبت‌نشده یعنی سودِ کمتر، بدون اینکه جایی دیده شود.

اسلاید ۹ — کارت میز — را ذخیره کن؛ چهار خانه دارد: علت، زمان، متریال، هزینه.

#Morvariz #اتاق_پرونده #هزینه_تولید
```

Hashtags unchanged (3, house style). If the Morvariz capability sentence is retained elsewhere, verify it against the shipped product before publishing; the revised caption deliberately avoids asserting it.

## Exact implementable design changes

Values are for `case-room-zine-style.cjs` (marked Z) or `case-room-data-extra.cjs` CR-011 entry (marked D). Shared-file edits are for the integrating session — this audit changes nothing.

### Global system
- **G1 (Z) Kill the voids at the source.** `.content` children pinned with `margin-top:auto` (`.cover-bottom`, `.scene-lines`, `.rule-points`, `.mv-ledger`, `.cost-note`, `.root-map`) produce the 35–55% holes. Per-episode override instead: give each of these `margin-top:40px` and let the slide's flex column end naturally; add a per-slide filler motif (below) where a beat is genuinely short. Do not ship another episode with untouched `margin-top:auto` on short copy.
- **G2 (Z) Raise sub-minimum text to house floor.** `.rail-bottom` 16→19px; `.case-tag` 19→22px; `.fact-sheet .row` 20→23px, line-height 1.5→1.55; `.ev-sheet .esub` 20→22px; `.cmp-row .k` 19→21px; `.mv-row .t` 19→21px; `.mv-row .pill` 17→19px; `.bench-foot span` 19→21px; `.rule-foot` 19→21px and its `b` 24→26px. `.art-cap` 16px: delete the caption element entirely (it carries no information at any size) rather than enlarge it.
- **G3 (Z) Header/footer legibility on accent grounds.** On `.z-scene` and `.z-bench` (teal ground), override `.case-tag` and `.rail-bottom` color from ink-at-.6 to `rgba(251,245,234,.92)`.
- **G4 (Z) Mirror the hard shadows for RTL.** Fact sheet, evidence sheet, bench card, compare columns: change `box-shadow: Xpx Xpx 0 …` to `-Xpx Xpx 0 …` (shadow falls down-left, the reading-start side in RTL). One-line change per class; instantly less LTR-template.
- **G5 (Z) Grain you can see.** `.slide:after` opacity .16→.22 on paper grounds; keep .13 screen on ink grounds. Flat cream is what makes voids look digital.

### Slide 01 (cover)
- **D1:** Remove the clipped stamp: delete `coverStamp` rendering on this episode (it duplicates the top-left case-tag verbatim). If a stamp must exist, `.cover-stamp{bottom:-14px}` → `bottom:12px;left:12px` inside the fact sheet.
- **D2:** Hide `.cover-ghost` for this episode (`display:none` via episode hook) — the two peeking rectangles are pure defect.
- **D3 (Z):** Title break control: `.cover-title{max-width:620px}` at 132px forces «دوباره‌کاری که / شمرده نشد» (balanced 2+2) instead of orphaning «نشد». Hook: `.cover-hook{max-width:880px;font-size:30px;line-height:1.65}` with the D-string from replacement #1 — second line becomes «زمان و متریال رفت، در گزارش نیامد.» (no orphan).
- **D4 (Z):** Thumbnail hook: add a «۳×» tally badge — Lalezar «۳» at 120px, cream on teal disc 150px, rotated −6°, placed in the void at approx. `right:48px;top:520px`. The count is the hook; state it in a glyph that survives 360px.
- **D5 (Z):** Loop motif de-genericize: duplicate the main circle path with `transform:translate(3px,2px)` at opacity .35 (double-stroke ink feel), replace the stray hollow triangle with a torn corner fold (small filled triangle `#F3EBDD` stroke ink at document's top-right corner).
- **D6 (D):** Fact sheet: cut rows ژانر/سندها/سری; keep two rows (وضعیت: سناریوی نمایشی · پروندهٔ ۰۱۱) at the G2 size. Metadata nobody can read at feed size is decoration wearing a lab coat.

### Slide 02 (scene)
- **D7 (Z):** Clock hands to match ۱۴:۰۰: both hands rotate(0deg) (pointing at 12), hour hand shorter/thicker (width 6px, height 52px), minute width 3px height 78px. Or remove the clock motif entirely and tape a torn production slip showing «۱۴:۰۰» — preferred; the slip is episode clothing, the clock is a clip-art.
- **D8 (Z):** De-formula the q-strips: margins-right 0/36/72px → 0/18px/64px; rotations −0.5°/+0.7°/−0.3° → −0.8°/−0.4°/+0.6°.

### Slide 03 (evidence)
- **D9 (Z):** Delete both floating tape divs when `visual:'none'`; attach exactly one tape across the sheet's top edge: `top:-16px;right:120px;width:118px;height:32px;transform:rotate(-3deg)`.
- **D10 (D):** Give the slide an artifact: `visual:'none'` → a minimal hand-slip visual (three ruled lines + handwritten «تغییر؟» in Shabnam 500 italic-fallback at −2°) inside the sheet, above the rows. An evidence slide must contain evidence.
- **D11 (Z):** `.ev-note{max-width:248px}` → 272px so note 1 (new string #6) sets in two balanced lines; move note 2 up 24px (`bottom:44px`→`bottom:68px`) to break the perfect diagonal symmetry with note 1.

### Slide 04 (compare)
- **D12 (Z):** End the tall-empty-columns: `.cmp-grid{flex:0 0 auto}` + `.cmp-col{min-height:640px}`; verdict bar directly under grid (`margin-top:20px`). Move `.cmp-ghost` to `bottom:10px;font-size:140px` so it sits fully inside the column or remove it — clipped is the only wrong option. Recommendation: remove; the columns are already labeled.
- **D13 (Z):** Fix the highlight semantics: delete `.cmp-col.right .cmp-row.bad{background:#F7D3C4}` salmon rule. Highlight the *good* column's rows with Vol-2 tint: `background:#D9ECE8;color:#0B4F49` (7.68:1 verified) on all four rows uniformly — uniform because the claim is "this column tracks", not "these three rows are special". If a danger tint is wanted, put salmon only on the حاشیه column's values.
- **D14 (D/Z):** Replace the ≠ disc content with «دو ثبت» in Shabnam bold 20px cream, or a hand-drawn × at −8°. Remove the verdict's leading «×» glyph (it orphans at the line's far end in RTL).

### Slide 05 (root map)
- **D15 (Z):** `.root-map{margin-top:40px}` (kill auto-pin); `.root-statement{font-size:64→72px}`; `.rnode{min-height:206→250px}`; add under the nodes a hand-drawn break annotation: dashed red-teal path from node 3's bottom edge curving down-left 180px with label «اینجا ثبت جا افتاد» Shabnam 20px — the break gets a visual event sized to its importance.
- **D16 (Z):** Rotations per node (replace even/odd alternation): node1 −1.5°, node2 +0.5°, node3 −2° (broken), node4 +1°. Node numbers: move `.rnode .n` to top-right (reading-start corner in RTL).

### Slide 06 (cost poster)
- **D17 (Z):** `.cost-word{color:#0E6B63}` → `color:#2FA89B` (6.24:1 on `#171512`, verified; same teal family, poster-legible). Keep text-shadow but reduce to `3px 3px 0 rgba(244,237,223,.18)`.
- **D18 (Z):** Fill the void with the receipt the copy describes: render impacts as a torn receipt block (cream, existing `.cost-impacts`) enlarged — `.imp{font-size:25→28px;padding:10px→16px 0}` — and pin `.cost-note` at `margin-top:36px` (not auto). In the remaining lower-left quadrant place a rotated loop stamp: circular dashed border, Lalezar «دوباره؟» 44px teal-light `#2FA89B`, rotate −14°, opacity .9. The empty black becomes the poster's resting area instead of a missing render.

### Slide 07 (rule)
- **D19 (Z):** Reading order: `.rule-points{grid-template-columns:1fr;margin-top:48px}` — single RTL stack ۰۱ علت / ۰۲ زمان / ۰۳ متریال, each point a full-width row (number right, title, text). Stack height also consumes ~40% of the void honestly.
- **D20 (Z):** Stamp rotation 3°→−4° and position to top-left of the statement (this episode's stamp turns counter-clockwise; every other stamp in the set turns clockwise — variation with a system).

### Slide 08 (Morvariz record)
- **D21 (Z):** `.mv-ghost`: `display:none` on this episode, or `left:40px;bottom:300px;font-size:150px;opacity:.18` fully inside the canvas. Clipped Latin ghost is the worst of both.
- **D22 (Z):** `.mv-ledger{margin-top:44px}`; `.mv-statement{max-width:880px}` + replacement string #20 sets in two balanced lines (no «شود.» orphan). Actor fix in data: `rows[1].who` تولید → تکنسین (the extra time is recorded by the technician; تولید remains as row context in text if needed).

### Slide 09 (bench card)
- **D23 (D/Z):** Remove the pre-tick: render all four `.box` empty (delete the `:first-child .box:after` check rule for this card, or add class `bench-blank`). A saveable blank checklist, not a completed example.
- **D24 (Z):** Delete `.bench-foot .bar` barcode; replace with a hand-ruled signature line: `border-bottom:2px solid #1A1713;width:180px` + label «ثبت‌کننده» Shabnam 19px — a lab bench card is signed, not scanned.
- **D25 (Z):** Punch dots: three teal discs → one hole, ink-ringed: `width:18px;height:18px;border:2px solid #1A1713;border-radius:50%;background:var(--acc)` centered. Or delete `.bench-punch` entirely (tape already sells the fiction).

### Slide 10 (closing)
- **D26 (Z):** `.close-ghost{left:-18px}` → `left:32px;font-size:236→196px` so «CASE ROOM» completes inside the canvas with a deliberate margin; or delete the ghost (the brand line below already fades it in). Pick one; clipped-at-both-ends across slides 8/10 is accident, not rhythm.
- **D27 (Z):** `.close-next b{color:#0E6B63}` → `#2FA89B` (6.24:1 on ink, verified). Remove the small «قسمت بعد» label since the title no longer repeats «پروندهٔ بعدی» (replacement #27).
- **D28 (Z):** Add the save cross-reference under the CTA, Shabnam 24px cream: «کارت میز اسلاید ۹ را نگه دار.» — one line, closes the loop between the episode's only two actions.

## Top-5 must-fix list

1. **Slide 1 clipped stamp + orphaned title/hook wraps** — the first thing seen is a slicing defect. Apply D1/D3 before anything else; a clipped element on the cover forfeits trust in all 10 slides.
2. **Slide 6 teal-on-black poster (2.87:1) and its 55% void** — the episode's thesis word is illegible and its slide is half empty. D17 + D18.
3. **Slide 3 floating tape with no artifact (`visual:'none'`)** — evidence slide containing no evidence, plus tape attached to air. D9 + D10. If no artifact can be drawn, cut the two notes and enlarge the sheet to own the slide.
4. **Kill the `margin-top:auto` voids (slides 1, 3, 5, 6, 7, 8, 10) and the duplicated morals (5→7, 6→10)** — G1/D15/D18/D19/D22 + replacement strings #13/#14. This is the difference between "zine" and "template with tape on it".
5. **Slide 2 clock contradicting ۱۴:۰۰, slide 4 salmon highlight on the wrong column** — two factual/semantic errors a lab audience will spot instantly. D7 (or delete clock) + D13.

Next tier (fix while in there): slide 7 reading order (D19), slide 9 pre-ticked box + barcode (D23/D24), sub-22px micro-copy (G2), slide 10 ghost crop + teal-on-black next-episode line (D26/D27), and the revised caption above (replacing the slide-2 paraphrase and the «کارت میز آخر» misreference).

## Blockers / honesty notes

- No blockers accessing files: all 10 JPGs, the data entry, the draft JSON, `SKILL.md`, the playbook, and both renderer files were read directly. The draft was located by content search (`2026-12-29-case-room-011-rework.json`); its filename does not match the assignment's `*cr-011-rework*` glob literally (it matches on slug inside the file).
- The Morvariz capability claim («در Morvariz هر دوباره‌کاری… ثبت می‌شود») could not be verified against the shipped product from marketing files alone; flagged in the caption audit rather than asserted either way.
- No shared files were modified; this audit is the only write. Contrast figures were computed from the exact hex values in `case-room-zine-style.cjs` and the Vol-2 palette in `SKILL.md` §3.
