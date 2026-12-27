# CR-008 «قفسهٔ خالی» — Anti-Slop Redesign Audit (Agent 08/20)

- Episode: `cr-008-stock` · Case CR-008 · Vol 2 «دفتر دوم» · rendered accent deep teal `#0E6B63` (fg `#FBF3E4`)
- Slides inspected: `Morvariz-Content-Studio/03-Processed-Assets/posts/fa/case-room/cr-008-stock/01.jpg … 10.jpg` (1080×1350, all 10 read individually)
- Sources read: `case-room-data.cjs` CR-008 entry (lines 878–1000), draft `tools/social-studio/content/drafts/2026-12-28-case-room-008-stock.json`, `.agents/skills/anti-slop-instagram/SKILL.md`, `references/anti-slop-playbook.md`, skim of `compose-case-room.cjs` (`shelf` motif lines 416–431, `frame`/evidence helpers 573–664, scenes 668–867, VOLUMES 878–882) + `case-room-zine-style.cjs` (full file).
- Shared files untouched. No re-render, validation, staging, or git action was run; findings are visual inspection of the 10 JPGs against source strings and the CSS that produced them. Contrast ratios below are computed (WCAG relative-luminance formula, PowerShell) from the exact hex values in the zine layer — not sampled from pixels and not a full WCAG audit.
- **Renderer fact the implementer must know:** `case-room-data.cjs` sets `accent: '#7FE0D4'` for CR-008, but `frame()` (compose line 574) ignores `ep.accent` and uses `ep._vol`, assigned by episode index (lines 886, 880): Vol 2 = `#0E6B63`. The mint `#7FE0D4` is never rendered as a surface. Every colour instruction below therefore targets `#0E6B63`, and editing the data `accent` field alone changes nothing.

## 1. Overall verdict

**Verdict: the concept is specific and saveable; the renders are template-locked and must not ship unrevised. Overall AI-tell severity 2/3, with two severity-3 defects (a core keyword that does not render in Lalezar, and a semantic colour inversion on slide 04).**

What is genuinely human/specific here (playbook C1/C5/C7, stranger test passed): a zirconia block physically on the shelf but reserved in the storekeeper's head, no lot-to-case link, an urgent job either stalling or opening a second block for no reason. No banned puffers (جامع/یکپارچه/هوشمند/بهینه) in slide copy, no invented numbers, demo labelling on every slide (`دادهٔ نمایشی · سناریوی ساختگی` footer + «کارت نمایشی — کدها ساختگی» on slide 03). Slide 09 is a real bench utility, not awareness filler. Slide 10's share CTA names exact roles (انباردار، مدیر تولید).

Why it still reads generated, in descending order of damage:

1. **The episode's central word fails in its display face.** «رزرو» set in Lalezar (slides 04 title + verdict, 05 statement, 07 point 02, 08 statement) renders as a hatched cluster — two descending ر strokes, the ز dot and the و loop collide into something that reads at phone size as «///» or «رزرو»-with-slashes. The same word in Shabnam (slides 02, 03, 09, caption) reads instantly. This is a font-specimen failure, not a copy failure, and it hits all four Lalezar instances. See §2.
2. **Slide 04 highlights the good column as if it were the bad one** (salmon `#F7D3C4`, previously documented in ep-16 audit as a series bug): `.cmp-col.right .cmp-row.bad` (zine-style line 129) is applied to the «موجودی قابل ردیابی» column's rows because the renderer loops `bad: true` over the *good* values (`compose-case-room.cjs` line 758). First read = «these three are wrong».
3. **The thesis sentence is repeated verbatim three times** — slide 05 verdict = slide 07 statement word-for-word («هر قلم روی قفسه باید خانه‌ای روی پرونده داشته باشد.») and a fourth time paraphrased in slide 10/caption. Deletion test: slide 05 loses nothing if its verdict is cut; slide 04 and slide 03 notes say «موجودی بدون رزرو…» twice (notes slide 03, verdict slide 04) plus again slide 10.
4. **Template skeleton + voids.** Identical masthead/kicker/footer on all 10; content pinned top, rail pinned bottom, and the middle is simply empty cream/teal/ink on slides 01 (~35%), 02 (~35%), 05 (~40%), 06 (~45%), 07 (~35%), 08 (~40%), 10 (~40%). This is the recurring card+gap anatomy — layout follows `margin-top:auto` stacking, not the idea. Rule-of-three is the default rhythm everywhere: 3 dialogue strips, 3 compare rows, 3 rule points, 3 cost bullets, 3-clause caption paragraph (playbook §5 warns exactly against the default triplet).
5. **Programmatic artefacts a human compositor would not leave:** cover stamp half-clipped at the fact-sheet edge (01), clock hands showing ≈07:20 under a printed «۱۵:۴۰» (02), both tape pieces floating unattached above the evidence sheet (03), ghost words sliced by column edges (04), orphan single-word line-breaks on slides 02/05/06/07, a pre-ticked first checklist box on a supposedly blank save card (09, hard-coded `first-child .box:after`, zine-style line 205), and cropped `CASE ROOM` ghost on 10.

**Font rendering summary (Lalezar headlines / Shabnam body):** shaping is correct everywhere — no broken letter joins, ZWNJ in source (`می‌خوابد`, `بی‌دلیل`, `دیده‌نشده`, `خانه‌ای`, `خانه‌اش`, `می‌مانند`) renders joined, hamzeh on «قفسهٔ/پروندهٔ/شمارهٔ» is visible at display sizes, Persian digits are used consistently inside Persian text (۰۰۸, ۱۵:۴۰, ۰۱–۰۴, page numbers) and Latin (`CR-008`, `LOT / DEMO-08`, `ZR`, `10 EXHIBITS`) is bidi-isolated. Failures are three specific classes: (a) the «رزرو»-in-Lalezar cluster above; (b) Shabnam microcopy below the SKILL.md 22–30px body floor — footer 16px, case-tag 19px, fact rows 20px, art caption 16px, ledger pills 17px, evidence subtitle 20px — at Instagram's ~360px display those render at roughly 5–7px physical, i.e. decoration, not reading; (c) low-contrast text on teal/ink: teal `#0E6B63` on ink `#171512` = **2.87:1** (slide 06 word at 236px and slide 10 «پروندهٔ ۰۰۹» line — large-text borderline at best, muddy on phone), and the slide-02/09 footer (ink at 60 % over teal ≈ `#153933`) = **1.98:1 at 16px**, effectively invisible — which also neuters the demo-data disclaimer that lives in that footer. For reference, passing pairs in this palette: cream `#FBF3E4` on teal **5.77:1**, teal on newsprint `#F3EBDD` **5.37:1**, muted `#6B6254` on newsprint **5.07:1**. One cosmetic inconsistency: a lone kasra under «موجودیِ» (slides 06, 10) is the only vowel mark in the episode and reads as a stray dash/smudge under ی; drop it (§4).

**Cover thumbnail hook:** the title «قفسهٔ خالی» at 132px Lalezar is instantly legible in a grid — topic survives. Tension does not: the hook bar's 28px Shabnam is thumb-illegible, the shelf motif is small smooth rectangles at bottom-right, and the middle third of the cover is blank. Worse, title and picture contradict each other — the title says *empty*, the motif shows a shelf full of `LOT`/`ZR` boxes with one dashed «رزرو؟» slot. A scroller cannot tell whether the shelf is empty of stock or empty of information (it is the second; the hook says so, but only after tap). Fix the motif, enlarge it, keep the title (Slide 01 findings, §5.3).

**Save/share:** save trigger exists and is well-chosen (slide 09 bench card — but it is pre-ticked, shrunk in a teal void, and the caption calls it «کارت میز آخر» although slide 10 follows it). Share trigger exists and is specific (slide 10, انباردار + مدیر تولید) but is set small under a repeated thesis. Both survive redesign with the fixes in §4; do not add a second CTA anywhere.

## 2. AI-tell severity per slide (0 = artefactual/human, 1 = minor tell, 2 = clear template, 3 = severe slop or bug)

| Slide | Beat | Severity | One-line reason |
|---|---|---:|---|
| 01 | Cover | 2 | Series cover skeleton, ~35 % blank centre, «خالی» title vs full-shelf motif, cover stamp clipped, hook breaks after «و» |
| 02 | Cold open | 2 | Teal scene skeleton with ~35 % void, clock hands ≈07:20 vs printed ۱۵:۴۰, generic thin-line clock icon, footer at 1.98:1, «می‌شود.» orphan |
| 03 | Evidence A | 1 | Most artefactual slide (barcode/lot card); tells limited to floating tape, key/value gap, ◈-note repetition of slide 04's verdict |
| 04 | Comparison | 3 | Salmon «bad» highlight on the *good* column (renderer bug), ghost words clipped by both columns, tall empty columns, false absolute verdict |
| 05 | Root cause | 2 | Perfectly aligned identical 4-box flowchart in a ~40 % void; verdict repeats slide 07 verbatim; «شد» orphan in node 04 |
| 06 | Cost poster | 2 | Strong poster word, but bottom ~45 % pure black void; teal-on-ink 2.87:1; impacts repeat slides 02/05; «ماند» orphan |
| 07 | Rule | 2 | Thesis repeated a 2nd time verbatim, «باشد.» orphan line, point-02 title «رزرو» unreadable in Lalezar, stepped points over a void |
| 08 | Morvariz record | 2 | Ledger pinned bottom under a ~40 % void + generic Latin `RECORD` ghost; «رزرو» unreadable in statement and illegible at 17px in its pill; leaked «قفسه:» label in a row |
| 09 | Bench card | 1 | Best slide — real utility; tells: first box hard-coded pre-ticked, card shrunk inside teal void, decorative barcode + punch dots |
| 10 | Closing | 2 | Thesis paraphrased a 3rd time in a ~40 % void; `CASE ROOM` ghost cropped at right edge; next-episode line in 2.87:1 teal |

## 3. Slide-by-slide findings

### Slide 01 — Cover · severity 2
- **Composition:** eyebrow → 132px title → rotated teal hook bar (`rotate(-1.2deg)`, zine line 65) → fact sheet + shelf motif pinned bottom. Identical anatomy to every CASE ROOM cover; nothing is composed *for a shelf*, the motif is just parked bottom-right at 392×392 (line 68).
- **Clipping (must-fix):** the black cover stamp «پروندهٔ ۰۰۸ · اتاق پرونده» sits at `bottom:-14px` (line 77) on the fact sheet's lower edge and renders half-cropped/merging with the footer rule. The `سند مصور · دادهٔ نمایشی` caption (16px muted, line 71) collides with the motif's dotted arrow and nearly vanishes. A half-cut stamp is the clearest "unfinished render" cue on the cover.
- **Void:** the ghost «۰۰۸» (340px, opacity .13, `rotate(-7deg)`, line 66) is mostly hidden behind the fact sheet/art and shows as a pale mint smudge peeking above the card — reads as an accident, not a device. Centre band between hook bar and bottom row is blank cream.
- **Motif (semantic mismatch):** `shelf` (compose lines 416–431) draws three shelves of neat rectangles labelled `LOT`/`ZR`/`LOT` in Manrope fallback (the SVG `font-family="Manrope/Estedad"` faces are never loaded — only Lalezar/Shabnam `@font-face` exist, zine lines 10–13 — so these micro-labels fall back to a default sans at ~16px effective). The dashed «رزرو؟» slot is the one good idea and it is illegible at thumbnail size. Title/motif contradiction per §1.
- **Copy/type:** title dots and hamzeh survive beautifully at 132px. Hook breaks with the conjunction stranded: line 1 ends «…از کدام لات است و», line 2 carries the entire second clause — rebalance with the rewrite in §4. Tense wobble: «بود … معلوم نبود … است … شده» (past → present → present perfect in one sentence). Fact-sheet rows at 20px (line 75) are below the body floor; the sheet duplicates the eyebrow (genre + case no) — acceptable folio furniture, not content.

### Slide 02 — Cold open · severity 2
- **Clock lie:** printed «۱۵:۴۰» is a gorgeous 214px Lalezar (line 82; Persian ۵/۴/۰ shapes read clearly at this size), but the thin-line clock at left shows roughly 7:20 (short hand ≈7, long hand ≈20 minutes). Nobody hand-drawing a 15:40 scene draws 7:20. Either set the hands to 15:40 or delete the clock (deletion is safer — the big time already carries the beat).
- **Void + footer:** lead card top-third, dialogue strips pinned bottom; ~35 % flat teal between them. Footer/demo disclaimer on this slide is ink-60 %-over-teal ≈ 1.98:1 at 16px — invisible. Kicker «شروع پرونده · عصر» is cream on teal (passes, ~5.8:1) but set at 22px with the `.z-scene` override dropping it to opacity .9.
- **Orphan:** lead wraps to 4 lines with «می‌شود.» alone on line 4 (right-aligned widow). Rewrite in §4 removes it; also verify at render.
- **Copy:** the scene itself is the episode's best writing — concrete place/time, distinct voices. Two nits: انبار speaks about itself in the third-person plural («کنار گذاشته‌اند» — set aside *by whom?*); and «سفارش فوری می‌خوابد» (the urgent job "goes to sleep") uses bench slang inside otherwise formal Shabnam register — fine spoken colour, but the caption then repeats `می‌خوابد` and slide 06 upgrades it to «می‌خواباند», so the metaphor drifts three ways. Pick one verb (recommend «متوقف می‌شود» in body copy, keep خوابیدن only in dialogue if at all). Speaker labels: «تکنسین» in teal on the black third strip is ~2.9:1 at 20px — weakest dialogue element.

### Slide 03 — Evidence A · severity 1
- **Best artefact in the set:** the `stock` visual (barcode + `LOT / DEMO-08` tagbox, compose line 661) is episode-specific, correctly labelled «کارت نمایشی — کدها ساختگی», and Latin is properly isolated. Keep the concept intact.
- **Floating tape:** both tape rects hover above the sheet touching nothing (renderer positions `top:52px/66px` inside `.ev-wrap`, compose lines 725–726, but the sheet starts lower). Unattached tape = stray chrome, the classic programmatic-collage tell. Anchoring fix in §4.
- **Rows:** key/value pairs are separated by a wide empty gutter (`.ev-rows .r b{min-width:170px}`, line 110) and values sit mid-air; at 23px Shabnam (line 109) this is readable full-size but faint at phone size, and the dashed rules at `.25` alpha nearly disappear. Title break («…خانه‌اش / معلوم نیست») is balanced — good. Stamp pill «رزرو نشده» (Shabnam bold, reads perfectly — contrast with Lalezar «رزرو» elsewhere) duplicates the «رزرو برای پرونده: ثبت نشده» row; acceptable stamp rhetoric.
- **Notes:** n1 «موجودی روی قفسه ≠ موجودی قابل اتکا» is slide 04's verdict in other words (repetition, §1.3). Notes at 21px (line 98) are at the floor.
- **Copy:** «بدون رزرو، دو سفارش سر یک قلم دعوا دارند» — present-tense «دارند» vs caption's «دعوا می‌کنند»; and slide 05 then metaphors it as «دو دست سر یک قلم». Three versions of one image (دارند / می‌کنند / دو دست) across three slides is drift, not voice variation. Unify (§4).

### Slide 04 — Comparison · severity 3
- **Colour inversion (must-fix, renderer bug):** CSS `.cmp-col.right .cmp-row.bad{background:#F7D3C4}` + text `#9E2A0E` (lines 129–130, contrast 5.40:1 — legible, wrong meaning) is applied to the DOM-second column, which in RTL is the visual-left column «موجودی قابل ردیابی» with the *good* values («به قلم و پرونده وصل / ثبت برای پرونده / با مسئول و زمان»). The bad column («قفسهٔ بدون رزرو»: «فقط روی برچسب / در ذهن انباردار / بدون ثبت») renders plain cream. Every other use of salmon in the system (`chatline.hot`, `mini-invoice.hot`) marks the problem. First-read semantics are inverted.
- **Ghost clipping:** 190px outlined ghosts (line 133) — «شمارش چشمی» (right/visual) and «روی پرونده» (left/visual) — are sliced by the column bottoms mid-letter. Same ghost device as slides 01/08/10: repetition + clipping = template fingerprint. Delete or fully contain (§4).
- **Void:** content occupies the top ~40 % of two tall columns; the rest is empty cream that the ghosts fail to fill. Identical twin-column anatomy with ±1.3° rotations (lines 121–122) is the SaaS two-column comparison skeleton in zine clothing — playbook §4 (uniform anatomy) applies despite the ink styling.
- **Type:** column titles at 43px Lalezar (line 125) — «قفسهٔ بدون رزرو» puts «رزرو» in the failing face (the word collapses into slashes at this size, worst instance in the set because it is also the column's defining noun). Verdict bar («موجودی بدون رزرو، موجودی نیست», 43px, line 134) repeats the failure in cream-on-teal.
- **Copy (false absolute):** «موجودی بدون رزرو، موجودی نیست» is simply wrong — unreserved physical stock *is* stock; it is not *allocatable/reliable* stock. The episode's own slide 03 note states the correct, weaker claim («قابل اتکا»). A storekeeper reader will spot the overclaim immediately. Fix in §4. Tag pills «شمارش چشمی»/«روی پرونده» repeat the ghost words verbatim — the ghost carries nothing (deletion test).

### Slide 05 — Root cause · severity 2
- **Flowchart sameness:** four identical boxes (min-height 206px, line 140), perfect baseline alignment, ±1° rotations are too timid to register as hand-placed. This skeleton could front any of the 18 episodes unchanged except labels. The one content-driven element — the ✕ break between nodes 02 and 03 — is tiny and teal-on-cream at the seam.
- **Void:** statement (64px, line 139) top, map+verdict pinned bottom, ~40 % blank between. The map is the idea; it should own the middle, not the footer area.
- **Copy:** statement is strong but nominal-heavy («شکل فیزیکی موجودی را نشان داد» — shelf personified as showing a shape). Node subs drift (Slide 03 findings): 03 «دو دست سر یک قلم» is a fourth variant of the two-orders image; 04 escalates consequences without warrant — label «توقف یا دورریز» (stop or *discard*) vs sub «بلوک دوم بی‌دلیل باز شد» (a second block was opened): opening ≠ discarding, and slide 02's consequence was only «باز می‌شود». «دورریز» quietly upgrades the cost story. Orphan: node-04 sub wraps «…باز / شد» with «شد» alone.
- **Repetition:** verdict (62px teal, line 153) is slide 07's statement verbatim and even wraps identically («باشد.» orphaned on line 2 here too, since the sentence breaks «…داشته / باشد.»). Delete it here; the break-band already says the break, slide 07 owns the rule.

### Slide 06 — Cost poster · severity 2
- **Poster works, then emptiness:** «توقف خط» at up-to-236px Lalezar (line 159, inline calc in compose line 787) in teal on ink is the right poster gesture — but measured contrast is **2.87:1**, below even the 3:1 large-text floor, and on a phone in daylight it goes muddy olive. The bottom ~45 % of the slide is pure ink void (`.cost-ghost{display:none}`, `.halftone{display:none}` — the zine layer disables its own filler and nothing replaces it).
- **Orphan + repetition:** first impact wraps «…ثبت‌نشده / ماند» («ماند» alone on line 2). All three impacts restate slides 02/05 consequences (stall / second block opened / lot tracking hard) — a cost poster should *price* the consequence, but with no invented numbers allowed (playbook C6) the honest move is one concrete knock-on the earlier slides have not yet named (e.g. the urgent case's delivery promise breaking, or re-counting the shelf) rather than a third restatement. Minimal fix in §4 keeps the three but de-duplicates wording; flagged honestly as partial.
- **Copy:** lead «موجودیِ دیده‌نشده» is the wrong adjective — the stock *was* seen (on the shelf); it was not *recorded*. Precision fix in §4 also drops the stray kasra. «بی‌دلیل» is now the episode's most repeated adverb (slides 02, 05, 06 + caption ×2): filler tell. Note line «قفسه + پرونده = موجودی واقعی» is a slogan-equation; make it precise (§4).

### Slide 07 — Rule · severity 2
- **Third verbatim thesis:** statement at 106px (line 170) repeats slide 05's verdict word-for-word and breaks with «باشد.» alone on line 3 above a ~35 % void. If slide 05's verdict is deleted (§4), this becomes the single canonical statement — then it must break across two balanced lines, not three with a widow.
- **Point 02 title «رزرو»** at 45px Lalezar (line 174) is the slashes-cluster failure again — the rule page, the slide users screenshot, has an unreadable middle heading. Points 01 «لات» and 03 «خروج» render fine, which proves the issue is this letter sequence in this face. Shabnam-bold span fix in §4 (global, §5.1).
- **Layout:** the stepped 2-column points (01 right, 02 left-lower, 03 right-lower via `margin-top:auto`, line 171) are the episode's one deliberate asymmetry after slide 03 — keep it, but pull the block up into the void and raise body text (`.pd` 23px, line 175) — point 02's text orphans «ثبت شود.» on line 2.
- **Copy:** point texts are correct but bureaucratic-passive («ثبت شود» ×3) with two vague fillers: «پروندهٔ مربوط» (03) and the heavy مصدر «کنارگذاشتن قلم…» (02). Bigger gap: the caption and slide 02 raise «تا چه زمانی» (reserved *until when*) and no rule point or bench item ever answers it — a dangling question is a load-bearing omission (the reservation's expiry is exactly what prevents next week's repeat). Fold expiry into point 02/bench item 2 (§4).

### Slide 08 — Morvariz record · severity 2
- **Void + ghost:** statement at top (60px, line 184), ledger pinned bottom over a ~40 % void; the outlined Latin `RECORD` ghost (190px, opacity .28, line 183) floats mid-slide carrying zero Persian content — deletion test fails it. It also repeats the ghost device of slides 04/10 at a third rotation.
- **«رزرو» ×2 failures:** statement (Lalezar 60px) slashes-cluster again; ledger pill «رزرو» is Shabnam but at 17px/700 (line 192) inside an 88px pill — at phone size it is a teal smudge with a word in it. Pill text is the status vocabulary of the whole ledger; 17px is below every floor.
- **Ledger micro-type:** times 19px bold teal (line 188) — Persian ۰۸/۱۵/۱۶ at that size: «۰» speck vs «۵» heart-shape confusion is real on phone; who 22px, txt 22px (lines 190–191) sit exactly at the floor and cannot shrink further. Footer (25px, line 193) is fine.
- **Copy/causality:** row 2 attributes the reservation to تکنسین at 15:30, but the story's whole problem is that انبار holds reservations in his head — the demo should show انبار registering it and تکنسین *finding* it at 15:40. Row 3 leaks UI-label syntax into prose («قفسه: رزرو فعال را نشان می‌دهد» — «قفسه» is not an actor in a ledger). Statement verb «وصل می‌مانند» is system-brochure Persian; «گره می‌خورند» or plain «ثبت می‌شوند» is more spoken-lab (§4). Demo honesty: the ledger's timestamps are fictional but only labelled by the 16px footer — at this slide's type sizes the disclaimer is the least readable text on the slide; acceptable only if footer floor in §5.2 is applied.

### Slide 09 — Bench card · severity 1
- **Best slide, real save utility** — and the only slide whose content would survive being printed and pinned. Keep the concept exactly; fix execution.
- **Pre-ticked first box (must-fix):** `.bench-item:first-child .box:after` (line 205) hard-codes a teal ✓ on item 1 regardless of data. A blank bench checklist with one item already ticked tells the saver the first check is done/for-someone-else. Remove the rule (all four boxes empty) or tick none by design.
- **Void economics:** card is 884px wide (line 198) floating in teal with ~25 % void top and bottom — as a *saved screenshot* the saver crops void, not card. Enlarge card to fill the slide (§4) so the saved artefact is the card itself. Three punch dots top-centre (line 200) are meaning-free decoration; the barcode footer repeats slide 03's device as pure texture.
- **Register:** title «…این چهار خط را چک کن» breaks with «این» stranded at end of line 1, and the informal imperative «چک کن» sits oddly against items in formal present («ثبت می‌شود», «تطبیق دارد») and slide 07's «ثبت شود». Bench vernacular is defensible *if consistent* — either commit (items in imperative/short form) or formalise the title. §4 formalises lightly and shortens the title to fix the break.
- **Content duplicate:** item 1 (label matches system) and item 4 (physical matches system) are near-duplicates as worded; they are actually two different checks (identity vs count) — make the wording carry that distinction (§4). Item 2 lacks the expiry («تا چه زمانی») the caption promises.

### Slide 10 — Closing · severity 2
- **Void + cropped ghost:** quote (92px, line 216) top, CTA, then ~40 % ink void down to the `CASE ROOM` ghost (236px, line 215) whose final «M» is cropped at the right edge (`left:-18px`). Third repetition of the cropped-ghost device in one episode (01 hidden, 04 sliced, 10 cropped) — it has stopped meaning anything.
- **Contrast:** next-episode line in teal `#0E6B63` on ink = **2.87:1** at 39px Lalezar (line 221) — reads dull green-grey on phone; the «قسمت بعد» label (18px, `#BDB2A2`, **8.72:1**) ironically passes easily. Swap weights (§4).
- **Copy:** quote is the thesis a third time (paraphrased) with the vague noun «ردیابی‌شده» — traced stock alone does not fix slide 03's case (the lot *was* traced, on a label, separate from the case). The precise claim the episode earned is «ثبت‌شده» (lot + reservation + issue all recorded). Kasra under «موجودیِ» again (§1). The stray tick under ی in «ردیابی‌شده» line is the widow's dot-row collision at 92px — legible but noisy. CTA itself is the strongest line on the slide: named roles, one action, no bait. Keep verbatim.

## 4. Exact Persian replacements (old → new)

Apply in `case-room-data.cjs` CR-008 entry (and mirror in the draft JSON where the string lives there). «Delete» = set empty/remove the element; do not leave a blank line in layout.

**Slide 01 — cover**
- `بلوک زیرکونیا روی قفسه بود، اما معلوم نبود از کدام لات است و برای کدام پرونده رزرو شده.` → `بلوک زیرکونیا روی قفسه بود؛ نه لاتش معلوم بود، نه این‌که برای کدام پرونده کنار گذاشته شده بود.`
- Keep title `قفسهٔ خالی` (fix the motif instead, §5.3). Keep `پروندهٔ ۰۰۸ · اتاق پرونده`.

**Slide 02 — scene**
- lead `تکنسین برای کار فوری دنبال بلوک مناسب است. قفسه یکی دارد، ولی همان بلوک برای پروندهٔ دیگری کنار گذاشته شده و این رزرو جایی ثبت نشده. نتیجه: یا سفارش فوری می‌خوابد یا بلوک دیگری بی‌دلیل باز می‌شود.` → `تکنسین برای کار فوری دنبال بلوک مناسب می‌گردد. روی قفسه یکی هست، اما همان بلوک برای پروندهٔ دیگری کنار گذاشته شده و رزروِ آن جایی ثبت نشده است؛ یا کار فوری متوقف می‌شود یا بلوک دیگری بی‌جا باز می‌شود.`
- انبار line `آن را برای کار دیگری کنار گذاشته‌اند.` → `برای کار دیگری کنارش گذاشته‌ایم.`
- Keep تکنسین lines verbatim (including «کجا نوشته شده؟ هیچ‌جا.»).

**Slide 03 — evidence**
- note n1 `موجودی روی قفسه ≠ موجودی قابل اتکا` → `موجودی روی قفسه، موجودیِ قابل واگذاری نیست` (also removes the symbol that renders at ~14px)
- note n2 `بدون رزرو، دو سفارش سر یک قلم دعوا دارند` → `بدون ثبت رزرو، دو پرونده سر یک بلوک می‌ایستند`
- row `رزرو برای پرونده | ثبت نشده` → `رزرو | ثبت نشده` (short key closes the gutter; §5.4 widens properly)
- Keep title `قلم روی قفسه هست، خانه‌اش معلوم نیست`, stamp `رزرو نشده`, subtitle verbatim.

**Slide 04 — compare**
- verdict `موجودی بدون رزرو، موجودی نیست` → `موجودیِ بدون رزرو، قابل واگذاری نیست`
- note `هر قلم باید معلوم کند برای کدام پرونده کنار گذاشته شده است.` → `کنار هر قلم باید معلوم باشد برای کدام پرونده کنار گذاشته شده است.`
- Rows keep; colour semantics fixed in CSS, not copy (§5.5).

**Slide 05 — root cause**
- statement `رزرو در ذهن انباردار ماند و قفسه فقط شکل فیزیکی موجودی را نشان داد.` → `کنارگذاشتن بلوک فقط در ذهن انباردار ماند؛ جز نگاه به قفسه، هیچ نشانهٔ ثبت‌شده‌ای نبود.`
- node 03 sub `دو دست سر یک قلم` → `دو پرونده سر یک بلوک`
- node 04 label `توقف یا دورریز` → `توقف کار`; sub `بلوک دوم بی‌دلیل باز شد` → `بلوک دوم هم باز شد`
- verdict `هر قلم روی قفسه باید خانه‌ای روی پرونده داشته باشد.` → **Delete this slide's verdict** (slide 07 keeps the sentence as the single canonical statement).

**Slide 06 — cost**
- lead `موجودیِ دیده‌نشده، یا کار فوری را می‌خواباند یا مواد را بی‌دلیل هدر می‌دهد.` → `موجودیِ ثبت‌نشده یا کار فوری را متوقف می‌کند، یا بلوک دیگری را بی‌جا باز می‌کند.`
- impact 1 `سفارش فوری پشت رزرو ثبت‌نشده ماند` → `کار فوری پشت یک رزروِ ثبت‌نشده ماند`
- impact 2 `بلوک دیگری بی‌دلیل باز شد` → `بلوک دیگری بی‌جا باز شد`
- impact 3 `ردیابی لات و هزینه سخت شد` → `ردیابی لات و هزینهٔ هر پرونده سخت شد`
- note `قفسه + پرونده = موجودی واقعی` → `قفسه + ثبتِ رزرو = موجودیِ قابل واگذاری`

**Slide 07 — rule**
- statement keep verbatim `هر قلم روی قفسه باید خانه‌ای روی پرونده داشته باشد.` (now the only full statement; break fixed in §5.6)
- point 01 text `هویت قلم و شمارهٔ لات از لحظهٔ دریافت ثبت شود.` → `شمارهٔ لات از لحظهٔ دریافت، کنار خودِ قلم ثبت شود.`
- point 02 text `کنارگذاشتن قلم برای یک پرونده روی همان پرونده ثبت شود.` → `روی همان پرونده ثبت شود این قلم برای کدام پرونده و تا چه زمانی کنار گذاشته شده است.`
- point 03 text `مصرف با مسئول، زمان و پروندهٔ مربوط ثبت شود.` → `خروج قلم با نام مسئول، ساعت و شمارهٔ پرونده ثبت شود.`
- Titles `لات / رزرو / خروج` keep; `رزرو` gets the Shabnam-span treatment (§5.1), not a rewrite.

**Slide 08 — Morvariz record**
- statement `موجودی، رزرو و مصرف به پرونده و لات وصل می‌مانند تا قفسه با سیستم یکی بماند.` → `موجودی، رزرو و مصرف به پرونده و لات گره می‌خورند تا قفسه با سیستم یکی بماند.` (keep + §5.1 span for «رزرو»)
- row 2 who `تکنسین` → `انبار` (text `رزرو برای پروندهٔ نمایشی ثبت شد` keep)
- row 3 text `قفسه: رزرو فعال را نشان می‌دهد` → `رزروِ فعال برای پروندهٔ نمایشی دیده می‌شود`
- Rows 1/4 and footer keep.

**Slide 09 — bench card**
- title `قبل از برداشتن قلم از قفسه، این چهار خط را چک کن.` → `قبل از برداشتن قلم، این چهار خط را بررسی کن.`
- item 1 `قلم و شمارهٔ لات روی برچسب و سیستم یکی است` → `شمارهٔ لات روی برچسب با لات ثبت‌شده یکی است`
- item 2 `معلوم است برای کدام پرونده رزرو شده` → `معلوم است برای کدام پرونده و تا چه زمانی رزرو شده`
- item 3 `خروج قلم با نام مسئول ثبت می‌شود` → `خروج با نام مسئول و ساعت ثبت می‌شود`
- item 4 `موجودی فیزیکی با موجودی سیستم تطبیق دارد` → `تعداد روی قفسه با تعداد ثبت‌شده یکی است`
- label/footer keep; boxes rendered empty (§5.7).

**Slide 10 — closing**
- quote `موجودی روی قفسه، موجودی قابل اتکا نیست؛ موجودیِ ردیابی‌شده است.` → `موجودی روی قفسه به‌تنهایی قابل اتکا نیست؛ موجودیِ ثبت‌شده قابل اتکاست.`
- CTA keep verbatim: `این را برای انباردار و مدیر تولید لابراتوار بفرست.`
- next `سریال ادامه دارد؛ پروندهٔ ۰۰۹ در راه است.` → `پروندهٔ ۰۰۹ در راه است.` (renderer already prints «قسمت بعد» above it)

## 5. Exact implementable design changes (values)

All values target `case-room-zine-style.cjs` unless named. Screenshot-verify every slide after change (SKILL §5.3); several fixes are line-break-sensitive.

### 5.1 Global — «رزرو» in Lalezar (must-fix #1)
In every Lalezar context (`.cmp-head h3`, `.cmp-verdict`, `.root-statement`, `.rule-point .pt`, `.mv-statement`), wrap the token as `<span class="sw">رزرو</span>` in the data/template string and add:
`.slide .sw{font-family:'Shabnam',sans-serif !important;font-weight:700 !important;font-size:.86em;letter-spacing:0 !important}` (baseline nudge `vertical-align:.03em` if the span sits low against Lalezar). Shabnam «رزرو» is already proven legible in this very episode at 20–28px (slides 02/03/09). Do not attempt a ZWNJ/hair-space hack inside the word.

### 5.2 Global — type floors and footer contrast (must-fix)
- `.rail-bottom` 16px → **20px**, and on `.z-scene`/`.z-bench` replace `--zmuted:rgba(26,23,19,.6)` (lines 22/25) with `#FBF3E4` at opacity .92 (cream-on-teal measures 5.77:1 vs current 1.98:1). The demo disclaimer is load-bearing honesty text; it may not be the faintest text in the set.
- `.case-tag` 19px → **22px** (line 45); `.cover-art .art-cap` 16px → **20px** and move it clear of the dotted arrow (line 71: `bottom:-6px`, add paper-bg padding `2px 6px`); `.fact-sheet .row` 20px → **23px** (line 75); `.cover-stamp` 18px → **21px** with `bottom:-14px` → **`bottom:10px;right:16px`** so the stamp sits *inside* the sheet (line 77) — kills the clipping at source.
- `.ev-sheet .esub` 20px → **22px** (line 105); `.ev-rows .r` 23px → **25px** (line 109); `.rnode .s` 20px → **22px** (line 145); `.mv-row .t` 19px → **22px**, `.pill` 17px → **20px** + padding `4px 14px` (lines 188/192); `.bench-foot span` 19px → **21px** (line 209); `.close-next span` 18px → **21px** (line 220); `.rule-foot` 19px → **21px** (line 176). No Shabnam text below 20px anywhere after this pass.

### 5.3 Slide 01 — cover
- `.cover-art` 392×392 → **480×480** (line 68); `.cover-title` 132px keep; `.cover-hook` max-width 790px → **860px** (less widow risk with new copy).
- Motif `shelf` (compose 416–431): delete the top-row `LOT`/`ZR`/`LOT` boxes and the bottom-row filler boxes; draw **one** centred block (top-left cell) and make the middle-row dashed slot the hero: rect stroke `6 → 10`, fill `var(--acc)` at `.12` opacity, hatch `✕` strokes, text «رزرو؟» font-size `24 → 36` (600-viewBox units ≈ 29px rendered at 480px) in Shabnam Bold via the loaded `@font-face` (replace `font-family="Estedad"`). The shelf must read *one occupied cell, one empty dashed cell* at thumbnail size.
- `.cover-ghost` opacity `.13 → .08` and `bottom:38px → 120px` (line 66) so it stops peeking as a smudge behind the fact sheet; or delete the ghost on this episode. Preferred: delete (void is filled by the enlarged motif).

### 5.4 Slide 02 — scene
- Delete `.scene-clock` (line 84 element) rather than re-posing its hands; enlarge `.scene-time` keep 214px, add `margin-top:6px` breathing room. If a clock must stay for series continuity, set hands to 15:40 (hour ≈110° clockwise from 12, minute 240°) — deletion preferred, the printed time already carries the beat.
- Pull content up: `.scene-lead{margin-top:20px → 40px}` (line 88), and add an explicit override `.z-scene .scene-lines{margin-top:28px !important;padding-top:0 !important}` so the dialogue block follows the lead instead of pinning to the bottom — teal void shrinks from ~450px to <150px. (If a base-CSS `margin-top:auto` is what pins it, this override replaces it; verify at render.) Optionally insert a 120px-tall strip of three lot tags (`LOT ؟` / `رزرو ؟` / `پرونده ؟`) between lead and dialogue at 22px Shabnam — only if the pull-up still leaves >200px void at render.
- `.qstrip .who` 20px teal on the black strip → cream `#FBF5EA` with teal underline on the black strip only (`.qstrip:nth-child(3) .who{color:#FBF5EA}`), keep teal `.who` on cream strips (passes on `#FBF5EA`).

### 5.5 Slide 03 — evidence
- Tape anchoring: in `evidenceSlide` (compose 725–726) set both `.tape` styles to overlap the sheet's top edge: `top:-14px` relative to `.ev-wrap` with the sheet starting at wrap top, widths `120px`, rotations `-3deg`/`4deg` keep. Verify at render that each tape crosses a sheet corner/edge; if the wrap geometry still floats them, remove both tapes (a clean sheet beats floating tape).
- `.ev-rows .r` → `display:grid;grid-template-columns:1fr 1.6fr;gap:24px` and `.r b{min-width:170px → 0}` (line 110) so values start at a fixed column instead of drifting mid-row. `.ev-note` font 21px → **23px**, `max-width:248px → 272px` (line 98).

### 5.6 Slide 04 — compare (must-fix #2) + slides 05/07 breaks
- Semantic colour: move the bad-row styling to the *bad* column. Replace lines 129–130 with:
  `.cmp-col.left .cmp-row.bad{background:#F7D3C4}.cmp-col.left .cmp-row.bad .v{color:#9E2A0E}` — **and** fix the renderer loop (compose line 758) so `bad` is applied to values `a` (bad column), not `b`. Then give the good column a quiet positive tint: `.cmp-col.right .cmp-row{background:#EAF2EE}.cmp-col.right .cmp-row .v{color:#0E6B63}` (teal-on-`#EAF2EE` ≈ 5.2:1). Verify DOM-vs-visual column mapping after the change (RTL grid: first DOM column renders right).
- Ghosts: `.cmp-ghost` 190px → **140px**, stroke alpha `.16 → .12`, and constrain `max-width:92%` + `bottom:18px` inside each column (line 133) so no glyph touches a column edge; if «شمارش چشمی» still needs >92 % width at 140px, delete the right-column ghost only. Preferred alternative: delete both ghosts and add a 120px bottom strip inside each column (empty shelf cells vs linked lot tags) — decide at render, not by taste.
- Columns: cap `.cmp-grid` height so columns end ~180px above the verdict bar instead of stretching full-height (set `.cmp-col{min-height:0}` override for this episode and let rows+ghosts define height).
- Slide 05: `.root-statement` 64px → **58px** (line 139) for the longer new statement; `.rnode{min-height:206px → 176px}`, `.rnode .l` 38px → **34px** (lines 140/144); pull `.root-map` up (`margin-top:auto → 36px` override) and delete `.root-verdict` for this episode (empty string from data + `display:none` guard). Result: map owns the middle.
- Slide 07: `.rule-statement` 106px → **92px**, `line-height:1.24 → 1.32` (line 170) targeting the 2-line break «هر قلم روی قفسه باید / خانه‌ای روی پرونده داشته باشد.» — verify no widow at render; `.rule-points{margin-top:auto → 40px}` (line 171); `.rule-point .pd` 23px → **26px**, `line-height:1.65` keep, add `max-width:520px` (line 175) so point 02's new text breaks ≥2 lines without a «ثبت شود.» widow. Keep the stepped asymmetry.

### 5.7 Slides 06/08/09/10
- **06:** `.cost-word{color:var(--acc)}` → **`color:#35B5A5`** (line 159; measures **7.21:1** on ink vs current 2.87:1) — this is a deliberate, episode-local tint lift for text on ink, not a palette change; keep `#0E6B63` everywhere on cream. `.cost-grid{margin-top:18px → 56px}` (add override; base rule in compose CSS). Add one rotated lot-tag motif bottom-left of the void: 300×170px paper card, `rotate(-6deg)`, Shabnam 700 30px «LOT ؟» + dashed border — fills void with episode object, not decoration. `.imp` 25px keep (new texts are one-liners at 25px in a ~480px card — verify).
- **08:** delete `.mv-ghost` for this episode (line 183 → `display:none` override or empty node); `.mv-ledger{margin-top:auto → 40px}` (add override) so ledger+footer sit directly under the statement; `.mv-statement` 60px → **56px**, `line-height:1.42 → 1.45` (line 184); `.mv-row{padding:13px 18px → 17px 18px}` (line 187). Ledger width keep; with 22px times (§5.2) re-check column fit (`92px` time column → `104px`, grid line 187).
- **09:** delete line 205 (`.bench-item:first-child .box:after`) so all boxes render empty; `.bench-card{width:884px → 952px;padding:36px 42px 24px → 44px 48px 28px}` (line 198); `.bench-title` 64px → **60px** (line 201) for the shorter title; `.bench-item .bt` 28px → **31px**, `line-height:1.55 → 1.5`, `.bench-item{padding:13px → 17px}` (lines 203/206); `.bench-punch` dots → `display:none` (line 200, meaning-free); tape keep (it correctly crosses the card edge in the current render — the one anchored tape in the set). Target: card fills ≥80 % of slide height so the saved screenshot *is* the card.
- **10:** `.close-quote` 92px → **84px** (line 216) for the longer new quote — verify 3 balanced lines, no widow; `.close-ghost` 236px → **190px**, `left:-18px → 24px`, opacity `.42 → .28` (line 215) so the full word fits inside the slide; `.close-next b{color:var(--acc) → #35B5A5}` (line 221; 7.21:1 on ink); `.close-cta` 28px keep.

## 6. Caption audit + revised caption

Current fa caption (draft `texts.fa.text`, identical in `case-room-data.cjs`):

> سفارش فوری روی میز است و تکنسین دنبال بلوک زیرکونیا می‌گردد. قفسه یکی دارد، اما انبار می‌گوید آن را برای کار دیگری کنار گذاشته‌اند. هیچ‌جا نوشته نشده برای کدام پرونده، از کدام لات و تا چه زمانی.
>
> وقتی موجودی فقط روی قفسه دیده شود، دو سفارش سر یک قلم دعوا می‌کنند؛ یا کار فوری می‌خوابد یا بلوک دیگری بی‌دلیل باز می‌شود و ردیابی لات و هزینه سخت می‌شود.
>
> هر قلم باید خانه‌ای روی پرونده داشته باشد: شمارهٔ لات از لحظهٔ دریافت ثبت شود، رزرو برای پرونده روی همان پرونده بنشیند و خروج مواد با مسئول و زمان ثبت شود. در Morvariz موجودی، رزرو و مصرف به پرونده و لات وصل می‌مانند.
>
> اسلایدها را ببین و کارت میز آخر را ذخیره کن؛ این هشت پرونده یک روز کامل اتاق پرونده بود.

Findings:
- **Structure is right, content is a slide transcript.** ¶1 ≈ slide 02 lead, ¶2 ≈ slides 03–06, ¶3 ≈ slide 07+08. Playbook/SKILL: caption expands the idea, slides summarise — currently the caption adds nothing a reader doesn't get from swiping, except…
- **…one dangling promise:** ¶1 asks «تا چه زمانی» and no slide answers it (Slide 07 findings). The revised caption and slide 07/09 fixes close this together.
- **Final line defects (×3):** (a) «کارت میز آخر» — the bench card is slide **09**, not last; (b) «این هشت پرونده یک روز کامل اتاق پرونده بود» is campaign-scheduling trivia (8 posts/day) meaningless to a feed viewer and dilutes the save action it shares the sentence with; (c) «اسلایدها را ببین» is filler verb (the reader is already looking).
- **No share trigger in caption** although slide 10 names the exact recipients; the save is buried after a semicolon. One natural action per SKILL — save+forward to a *named role* in one sentence is the natural action for this utility.
- ¶3 triplet («…ثبت شود، … بنشیند و … ثبت شود») + «روی همان پرونده بنشیند» (رزرو «نشستن» is bureaucratic coinage; «ثبت شود» is the lab word used everywhere else). «قفسه یکی دارد» has a missing antecedent on first read.
- Hashtags: **3, topical, no wall — keep** `#Morvariz #اتاق_پرونده #انبار_و_مواد`. No banned words, no fake numbers, no emoji, no markdown. «در Morvariz» bidi-isolates correctly in plain caption text.
- Alt texts (draft): slides 01/02/03/05/09/10 are good summaries. Slide 07 alt contains only the statement (omits all three rule points — the slide's payload); slide 08 alt omits the ledger rows/times; slide 04 alt repeats the (wrong) verdict. Expand 07/08 alts to name the points/rows (e.g. 07: «… سه ثبت: لات از لحظهٔ دریافت؛ رزرو برای پرونده تا چه زمانی؛ خروج با مسئول، ساعت و پرونده.») and update 04's alt wording when the verdict changes. Other locales' captions mirror the fa defects (same final-line trivia, same dangling expiry) — regenerate them from the revised fa, do not patch ad hoc.

**Revised fa caption (replaces `texts.fa.text` entirely; keep hashtags):**

> بلوک زیرکونیا روی قفسه هست، ولی برای کار فوری دستمان به آن نمی‌رسد: انبار می‌گوید برای پروندهٔ دیگری کنار گذاشته شده و هیچ‌جا ننوشته برای کدام پرونده، تا چه زمانی و از کدام لات.
>
> وقتی رزرو فقط در ذهن انباردار بماند، دو پرونده سر یک بلوک می‌ایستند. یا کار فوری همان‌جا متوقف می‌شود یا برای این‌که کار راه بیفتد بلوک دیگری بی‌جا باز می‌شود؛ بعد هم معلوم نیست کدام لات در کدام پرونده مصرف شده و هزینه‌اش پای کدام کار افتاده است.
>
> سه ثبت ساده جلوی این دعوا را می‌گیرد: شمارهٔ لات از لحظهٔ دریافت کنار خودِ قلم بنشیند، رزرو و مدت آن روی همان پرونده ثبت شود، و خروجش با نام مسئول و ساعت نوشته شود. در Morvariz همین سه خط به پرونده و لات وصل می‌مانند.
>
> کارت میزِ اسلاید ۹ را ذخیره کن و برای انباردار یا مدیر تولید بفرست؛ این همان‌جایی است که قفسه و پرونده از هم جدا می‌شوند.

Why this shape: ¶1 is a concrete bench moment (not a transcript of slide 02's narration), ¶2 names the consequence chain the slides only imply (lot→case→cost), ¶3 is the rule compressed to its three recordings *including the expiry the original dropped*, ¶4 gives one action (save slide 9) + the named-role forward slide 10 already motivates. No series trivia, no «اسلایدها را ببین», no «آخر» error.

## 7. Top-5 must-fix list

1. **«رزرو» in Lalezar is unreadable in all four display instances** (04 title+verdict, 05 statement, 07 point 02, 08 statement). Ship-blocker: the episode's keyword visually disintegrates at phone size. Fix per §5.1 (Shabnam Bold span at .86em) — copy unchanged, legibility restored, proven by slides 02/03/09 in this same set.
2. **Slide 04 salmon inversion.** The good column is highlighted as the bad one (zine lines 129–130 + compose line 758 applying `bad` to good values). Move `bad` styling/loop to the bad column, tint the good column pale teal (§5.6). Also replace the false-absolute verdict with «قابل واگذاری نیست» (§4).
3. **Thesis said three times + voids.** Delete slide 05's verdict (slide 07 becomes canonical), de-duplicate slide 03 note vs slide 04 verdict, and pull pinned blocks up into the ~35–45 % voids (slides 02/05/06/07/08) per §5.6–5.7. Without this the episode reads as one sentence stretched over ten templates.
4. **Slide 01 title/motif contradiction + clipped stamp.** «قفسهٔ خالی» over a full shelf of boxes, stamp half-cut at the sheet edge, hero «رزرو؟» slot illegible. Rebuild the motif to one-block + one-empty-dashed-cell (§5.3), move the stamp inside the sheet (§5.2), enlarge art to 480px.
5. **Save-card integrity (slide 09) + caption's closing line.** Remove the hard-coded pre-ticked first box (zine line 205), enlarge the card to fill the slide, add «تا چه زمانی» to item 2; replace the caption's final line («کارت میز آخر … هشت پرونده…») with the §6 revised caption (correct slide number, save + named-role forward, expiry answered). A save asset that arrives pre-ticked and mislabelled teaches the reader not to trust it.

*Honest limits:* contrast ratios are computed from zine-layer hex pairs (formula above), not sampled from the JPEGs; line-break predictions for rewritten strings must be confirmed on re-render — every «orphan» cited was observed in the shipped JPGs, every proposed break is a prediction to verify. No claim is made about reach/saves performance; per SKILL.md, distribution is not controllable from the artefact. Nothing outside this audit file was modified. Blocker encountered during audit: none — all 10 JPGs, data entry, and draft were present and legible; the draft for this slug is `tools/social-studio/content/drafts/2026-12-28-case-room-008-stock.json` (note: the `…008…` filename, matched via drafts listing, not a `*cr-008-stock*` glob hit at repo root).
