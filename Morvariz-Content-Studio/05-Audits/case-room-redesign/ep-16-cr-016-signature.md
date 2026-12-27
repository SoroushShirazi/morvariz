# CR-016 «امضای پایین فرم» — Anti-Slop Redesign Audit (Agent 16/20)

- Episode: `cr-016-signature` · Case CR-016 · Vol 3 دفتر سوم · accent ochre `#C8891B`
- Slides inspected: `03-Processed-Assets/posts/fa/case-room/cr-016-signature/01.jpg … 10.jpg` (1080×1350)
- Sources read: `case-room-data-extra.cjs` (CR-016 entry, lines 885–1007), draft `tools/social-studio/content/drafts/2026-12-29-case-room-016-signature.json`, `.agents/skills/anti-slop-instagram/SKILL.md`, `references/anti-slop-playbook.md`, skim of `compose-case-room.cjs` (motif `sign`, frame/helpers) + `case-room-zine-style.cjs` (full zine layer).
- Shared files untouched. No render, validation, staging, or git action was run — findings are from direct visual inspection of all 10 JPGs against source strings. Honest limit: no font-metric or contrast-ratio measurement was executed; contrast calls below are from the hex values in the zine layer (`--acc:#C8891B`, ink `#1A1713`, cream `#FBF5EA`, newsprint `#F3EBDD`) read on-screen, not a WCAG tool pass.

## 1. Overall verdict

**Verdict: Concept passes, execution is template-locked system slop — redesign pass required before it can honestly clear the SKILL.md §5 “visually inspect every slide” bar. Severity overall 2/3.**

The idea is genuinely specific and true (playbook C1/C5/C7): an old signature with no name, no date, and no version link is not an approval, and a later unauthorised change rides in under it. That is a real lab moment, not generic SaaS copy — no banned puffers (جامع/یکپارچه/هوشمند/بهینه) appear anywhere, no invented numbers, demo data is labelled on-slide (`فرم نمایشی — بدون داده واقعی`, footer `دادهٔ نمایشی · سناریوی ساختگی`). The save trigger is real (slide 09 bench card) and the share trigger is specific (slide 10: مدیر و مسئول کیفیت لابراتوار), not “tag a friend” bait.

Why it still reads AI-generated: not purple gradients or icon-library icons — this episode avoids those. It reads generated because the **same 10-beat skeleton with the same flexbox voids, ghost outlines, pill/stamp kit, and perfect alignments** repeats slide after slide, and repeats its thesis sentence **verbatim three times** (slides 04 verdict, 05 verdict, 07 statement). The middle of slides 02/05/06/07/08 is empty ochre/cream/black because `.scene-lines`, `.root-map`, `.cost-note`, `.rule-points`, `.mv-ledger` use `margin-top:auto` — layout follows the template, not the idea (playbook §4: uniform anatomy, no deliberate asymmetry). Programmatic tells compound it: floating tape that touches nothing (03), a clock whose hands disagree with the printed time ۱۲:۲۰ (02), clipped ghost words and a clipped cover stamp (01/04/08/10), alarm-pink highlighting on the *good* approval column (04), and orphan line-breaks (`نیست` alone on slide 03, `و` alone at end of line 1 on slide 07, `تأییدش کرده.` widow on slide 01).

**Font rendering summary (Lalezar + Shabnam):** fundamentally sound. Lalezar dots/diacritics are legible at display sizes — پ/چ/ژ diamonds, ی dots, and hamzeh on برگهٔ/نسخهٔ/پروندهٔ all survive on cream and on black. ZWNJ joins in source strings are correct and render joined (`بی‌نام`, `بی‌اجازه`, `می‌شود`, `می‌گویند`, `هیچ‌کس`, `پاسخ‌گو`, `نمی‌دانست`) — no broken joins observed. Persian digits are used consistently inside Persian text (۰۱۶, ۱۲:۲۰, ۱۱:۵۰, ۰۱–۰۴) per playbook §6; Latin (`CR-016`, `10 EXHIBITS`) is isolated LTR and does not scramble bidi. Failures are scale/contrast, not shaping: Shabnam microcopy at 16–20px in the zine layer (fact rows, ledger pills, footers) falls below the skill’s 22–30px body floor once Instagram shrinks 1080px to phone width, and the cream kicker on ochre (02/09) is the lowest-contrast text in the set. Lalezar at 17px (root node numbers) crowds its dots — acceptable only because numbers are decorative; body never drops that low in Lalezar.

**Cover thumbnail hook:** title «امضای پایین فرم» is instantly readable at thumbnail size — good. But the hook is a noun phrase with no tension verb, and the `sign` motif at bottom-right is too small/smooth to read at feed size, so the curiosity gap (“whose signature? which version?”) lives only in the ochre bar, whose 28px Shabnam text is thumb-illegible. A scroller gets topic, not problem. Fix in §4.

**Save/share:** save = slide 09 four-line checklist, printable, correctly the strongest slide. Share = slide 10 CTA naming exact roles. Both survive the redesign; do not add a second CTA.

## 2. AI-tell severity per slide (0 = human/artefactual, 1 = minor tell, 2 = clear template, 3 = severe slop/bug)

| Slide | Beat | Severity | One-line reason |
|---|---|---:|---|
| 01 | Cover | 2 | Identical cover skeleton (eyebrow → giant title → ochre bar → fact sheet + motif), ~35% dead void, stamp clipped at bottom edge, hook widow line |
| 02 | Cold open | 2 | Ochre scene skeleton with `margin-top:auto` void ~40%, clock hands contradict ۱۲:۲۰, low-contrast kicker, ellipsis dialogue |
| 03 | Evidence A | 2 | Centred sheet in a void, tape strips floating disconnected, «نیست» orphan, ghost-free but sterile rows-only sheet (`visual:'none'`) |
| 04 | Comparison | 2 | Twin-column skeleton, salmon “bad” highlight applied to the good column, ghost words clipped off both column bottoms, thin content over tall columns |
| 05 | Root cause | 3 | Perfect 4-box flowchart + largest void in set (~45%); generic smooth-vector chain could belong to any episode; verdict repeats thesis verbatim |
| 06 | Cost poster | 2 | Giant-word poster skeleton, bottom ~50% pure black void (`halftone` disabled in zine CSS), thesis-adjacent repetition |
| 07 | Rule | 2 | Statement is the 3rd verbatim repeat of thesis; «و» orphan; 2-col grid with 3 points leaves a hole; meta save-bait footer |
| 08 | Morvariz record | 2 | Ledger skeleton in void, `RECORD` ghost clipped, «پرونده» as actor is illogical, double-guillemet punctuation stack in footer |
| 09 | Bench card | 1 | Best slide — real utility; tells limited to generic barcode, punch dots mid-card, stiff «تکیه بر» phrasing |
| 10 | Closing | 2 | Quote skeleton in ~40% black void, `CASE ROOM` ghost clipped at right edge (M cut), thesis repeated a 4th time in new words |

## 3. Slide-by-slide findings

### Slide 01 — Cover · severity 2
- **Layout tell:** textbook series cover — eyebrow «تأیید و ردپای تصمیم · پروندهٔ ۰۱۶», 132px Lalezar title, rotated ochre hook bar (`rotate(-1.2deg)`, hard shadow), fact sheet + `sign` motif pinned bottom. Same anatomy as CR-001…CR-018; nothing in the composition is specific to *signature* except the motif, which is small.
- **Void/clipping (must-fix):** centre band below hook bar to fact sheet is blank cream. The black cover stamp «پروندهٔ ۰۱۶ · دفتر سوم» is clipped by the slide bottom edge/footnote rail, and «سند مصور · دادهٔ نمایشی» microtext collides with the fact-sheet corner. This reads as an unfinished render, the single most “generated” cue on the cover.
- **Type:** Lalezar headline excellent — «امضای پایین فرم» dots crisp, پ triple-dot diamond legible, right-aligned RTL with no Latin scramble. Ochre bar Shabnam 28px/500 on `#C8891B` with ink text is legible at full size. Hook wraps with widow «تأییدش کرده.» alone on line 2 — balance the break (see §4).
- **Motif:** `sign` SVG (form + scribble + pen + check circle, `feTurbulence` rough filter) is smooth-vector sameness at small scale; the check circle even *approves* a signature the story says is invalid — semantic mismatch. Needs a strike-through/X on the scribble (see §4).
- **Copy:** hook is natural spoken-professional Persian. «یادش نبود» is fine register but slightly soft; the hook also omits *version*, the episode’s whole point. Replacement in §4.

### Slide 02 — Cold open · severity 2
- **Void:** lead card sits top-third, three dialogue strips pinned bottom (`margin-top:auto`); middle ~40% is flat ochre. Identical void to every other episode’s scene slide.
- **Clock lie:** printed time ۱۲:۲۰ (214px Lalezar, ochre drop shadow — renders beautifully, Persian colon dots clean) but the thin SVG clock shows ~۴:۲۰. Nobody who hand-drew this would mismatch it; a template default would. Either fix hands or cut the clock.
- **Contrast:** kicker «شروع پرونده · ظهر» and top case-tag are cream/muted on ochre at 19–22px — weakest contrast in the set, borderline on phone in sunlight. Ink-on-ochre is the house solution already used for `scene-place` pill; apply it here.
- **Copy/type:** lead is well-written, ZWNJ correct (`می‌شود`, `می‌گویند`, `بی‌اجازه`), dialogue voices distinct. Two flaws: (a) ellipsis in پذیرش line («امضای پایین فرم هست...») — playbook §5 bans ellipsis transitions; (b) line-break after «تأیید» strands «شده» + closing guillemet on next line. «پذیرش» captioning a signature as proof is a good human beat — keep after text fix.

### Slide 03 — Evidence A · severity 2
- **Floating tape:** two beige tape rectangles hover mid-air above the sheet, touching nothing. Tape must overlap a corner/edge to read as tape; as rendered it reads as stray UI chrome — clearest “programmatic asset dropped without anchoring” tell in the set.
- **Orphan:** title «امضا هست، تصميم معلوم نیست» breaks with «نیست» alone on line 2, full Lalezar 58px. Classic generated-text-wrap failure; manual break required.
- **Void:** sheet vertically centred with ~25% empty cream above and below; `visual:'none'` means the sheet is rows-only — defensible, but then vertical centring wastes the slide. The two black `ev-note` stickers (top-right, bottom-left) are well placed and carry the slide.
- **Copy:** rows are precise and damning («نامشخص / ثبت نشده / معلوم نیست»). «تغییر بعدی: بدون تأیید وارد شد» is slightly ambiguous (entered without approval *at all* vs. without *fresh* approval) — tighten (§4). Stamp pill «بدون نام و تاریخ» duplicates note n1 almost verbatim — redundancy, acceptable as stamp rhetoric, but de-dupe if space needed.

### Slide 04 — Comparison · severity 2
- **Semantic inversion (must-fix):** the three salmon `#F7D3C4` highlight rows sit on the *good* column («تأیید ثبت‌شده روی نسخه»: نام و نقش مشخص / تاریخ و ساعت ثبت / به همان نسخهٔ فعال وصل). Salmon = alarm everywhere else in the system (`chatline.hot`, `mini-invoice.hot`). A viewer’s first read is “these three are wrong.” Highlight must move to the bad column or be replaced with ochre ticks on the good side.
- **Ghost clipping:** outline ghosts «قابل دفاع» (left) and «مبهم» (right) run off the bottom inside-edge of their columns, strokes cut mid-letter. Same ghost device as slides 01/08/10 — repetition + clipping = template fingerprint.
- **Void:** columns are full-height but content ends at ~40% height; lower 60% is ghost + blank paper. Either shorten columns or add a fourth row / signature scribble artefact.
- **Type/copy:** headers Lalezar 43px strong; row labels Shabnam 19px muted — smallest body text in the set, pairs with 22px values. Tighten copy parallel: good-side «به همان نسخهٔ فعال وصل» lacks the copula its bad-side counterpart implies (§4). Verdict bar «تأیید یعنی نام، زمان و نسخه» + note «برگهٔ امضاشده‌ای که به نسخه وصل نیست، فقط یک حدس است.» is the best sentence in the episode — keep verbatim.

### Slide 05 — Root cause · severity 3
- **Void + generic flowchart:** statement top, then ~45% blank cream, then a perfect 4-box RTL chain (فرم کاغذی ← نسخهٔ فعال ✕ تغییر بی‌اجازه ← اختلاف) with tiny arrows and a floating ochre ✕ between boxes 2–3. This exact chain anatomy is reused across episodes with nouns swapped — the deletion test (playbook §2.1) nearly passes: delete the boxes and the statement alone carries the slide.
- **Repetition:** verdict «تأیید یعنی نام، زمان و نسخه‌ای که تأیید شده.» is character-identical to slide 07 statement. Third occurrence by slide 07 = slogan-stamping, a known AI rhythm tell.
- **Copy:** node 2 sub «در پیام و برگه» is the vaguest phrase in the episode (which message? which sheet?) — specificity failure C3. Node labels otherwise concrete. Break-band text is good and specific («بین امضای کاغذی و نسخهٔ در حال ساخت…»).
- **Type:** statement Lalezar 64px wraps cleanly; node titles 38px good; subs 20px muted and numbers 17px are sub-floor — bump (§4).

### Slide 06 — Cost poster · severity 2
- **Void:** giant ochre «تصمیم بی‌نام» (236px Lalezar, ZWNJ بی‌نام joins correctly, dots bold and clean) + lead right + impacts card left occupy top ~45%; bottom half is uncropped black. `.halftone{display:none}` in zine CSS removes the one texture that could fill it. Minimalism is intended here, but 50% void reads as missing content, not poster confidence.
- **Contrast:** ochre on `#171512` and cream lead on black both strong. Impacts card (cream paper, ink text, dashed rules, ochre dots) is the most “handmade” element — rotated 1.2°, hard ochre shadow. Good.
- **Copy:** lead + three impacts are natural, no puffers, no fake numbers. «کلینیک پاسخ مشخصی نگرفت» slightly passive but true to story. Note «ردپای تصمیم = مسئولیت روشن» uses `=` Latin symbol inside Persian — renders fine, reads as slogan; acceptable once.

### Slide 07 — Rule · severity 2
- **Third verbatim thesis:** statement repeats slide 05 verdict word-for-word. By now the viewer has read it on 04 (short form), 05, and 07. De-duplicate (§4): rule slide should *operationalise*, not restate.
- **Orphan conjunction:** line 1 ends «…زمان و» with و stranded at line end — Persian typography fault at 106px Lalezar. Manual break after «زمان،».
- **Grid hole:** 3 points in a 2-col grid leaves bottom-left quadrant empty; combined with centre void the slide’s lower-left is a dead quadrant. Either make point 3 span full width with an artefact (signature line graphic) or restructure to 3 stacked rows.
- **Meta bait:** footer «این اسلاید را نگه دار» (“keep this slide”) is platform-instruction voice, close to engagement-bait signal (playbook §5b). The bench card already earns the save honestly; this footer cheapens it. Replace (§4).

### Slide 08 — Morvariz record · severity 2
- **Actor illogic:** ledger row 3 `who:'پرونده'` — a file does not register itself. Rows 1/2/4 are people/places (کلینیک/دکتر/تولید); row 3 breaks the pattern and exposes data-table thinking over story thinking.
- **Punctuation stack:** footer «…می‌پرسد «چه کسی تأیید کرد؟»، پرونده جواب دارد.» renders ؟ immediately before » then ، — visually a doubled closure. Fix string (§4) and check guillemet spacing at render.
- **Ghost/void:** `RECORD` outline ghost clipped at left edge mid-void; statement-to-ledger gap ~35% blank. Latin kicker «ONE CASE RECORD · CR-016 / MORVARIZ» at top is the only full-English header in the set — brand inconsistency, reads template-default.
- **Type:** ledger is well-formed (times Shabnam bold ochre — Persian digits correct, colon clean; pills ochre-on-ink legible). Times at 19px and row text 22px are at/below floor on phone — bump txt to 24px (§4). Footer 25px with ochre rule is the right emphasis.

### Slide 09 — Bench card · severity 1
- **Strength:** this is the save asset and it works — taped, rotated (-1.6°) paper card on ochre, four concrete checks, first pre-ticked in ochre (shows *how* to complete it, not just *what*). Title Lalezar 64px wraps cleanly after «تأیید،». Shabnam items 28px are the most phone-legible body text in the set. Keep anatomy; fix details only.
- **Tells (minor):** punch-hole dots float at card top-centre *inside* the paper (like a browser window chrome) instead of on the edge; barcode is a perfectly regular repeating gradient — generic asset, carries no data. Both are 1-point tells.
- **Copy:** «قبل از تکیه بر یک تأیید» is translated stiffness (تکیه بر + abstract noun); spoken lab Persian would say «قبل از اینکه به یک امضا تکیه کنی». «این چهار خط» — items are lines, fair enough. First item lacks final copula («ثبت شده») vs. others («معلوم است / وصل است / می‌خواهد») — parallel broken; fix (§4).

### Slide 10 — Closing · severity 2
- **Void/clipping:** quote top-third, CTA under it, then ~40% black void, then `CASE ROOM` ghost (236px outline) clipped at right edge — final M half-off-slide. Ghost device now used on 01/04/08/10: four times is a system tell, not a motif.
- **Quote:** «تأیید بدون نام و تاریخ، فقط یک امضای تنهاست.» Lalezar 92px cream on black — contrast excellent, break after «یک» clean, no orphan. New wording of thesis (4th time) but fresh enough to land as closing aphorism. Keep.
- **CTA/share:** «این را برای مدیر و مسئول کیفیت لابراتوار بفرست.» — named recipients, single action, perfect share trigger per skill §2. Do not soften. Next-teaser «پروندهٔ بعدی: فایلی که فقط در گوشی توست» ochre Lalezar is strong series glue.

## 4. Exact Persian replacement strings (old → new)

Apply in `case-room-data-extra.cjs` CR-016 entry (source of truth); draft JSON regenerates from data. Latin/digits unchanged unless shown.

1. **Cover hook (S01) — add missing “version”, kill widow:**
   - Old: `فرم امضا شده بود، اما هیچ‌کس یادش نبود چه کسی و چه زمانی تأییدش کرده.`
   - New: `فرم امضا شده بود؛ اما یاد هیچ‌کس نبود چه کسی، کِی و کدام نسخه را تأیید کرده است.`
   - Design pair: force break after «کِی» (see §5) so line 2 is «و کدام نسخه را تأیید کرده است.» — no widow.

2. **Scene lead (S02) — naturalise «روی کار آمده», tighten break:**
   - Old: `روی برگهٔ پرونده یک امضای قدیمی هست، بدون نام و تاریخ. بعداً معلوم می‌شود تغییری بی‌اجازه روی کار آمده و همه می‌گویند «فکر کردم تأیید شده». تصمیم بی‌نام و بی‌تاریخ قابل دفاع نیست.`
   - New: `روی برگهٔ پرونده یک امضای قدیمی هست؛ نه نام دارد، نه تاریخ. بعدتر معلوم می‌شود تغییری بی‌اجازه وارد کار شده و همه می‌گویند: «فکر کردم تأیید شده». تصمیم بی‌نام و بی‌تاریخ قابل دفاع نیست.`
   - Note: colon before quote removes the guillemet-strand break; «وارد کار شده» matches caption wording.

3. **Dialogue (S02) — remove ellipsis:**
   - Old: `امضای پایین فرم هست...`
   - New: `امضا پایین فرم هست.`

4. **Evidence row (S03) — disambiguate fresh approval:**
   - Old: `بدون تأیید وارد شد`
   - New: `بدون تأیید تازه وارد شد`

5. **Compare good-side value (S04) — complete the copula, parallel form:**
   - Old: `به همان نسخهٔ فعال وصل`
   - New: `به همان نسخهٔ فعال وصل است`

6. **Root node 02 sub (S05) — specificity:**
   - Old: `در پیام و برگه`
   - New: `در پیام و روی کاغذِ جدا`

7. **Root verdict (S05) — de-duplicate thesis (keep S07 as the sole full statement):**
   - Old: `تأیید یعنی نام، زمان و نسخه‌ای که تأیید شده.`
   - New: `نام، زمان و نسخه؛ هر سه با هم.`
   - S04 verdict short form (`تأیید یعنی نام، زمان و نسخه`) stays — progression short → fragments → full rule on S07.

8. **Rule point 01 (S07) — keep text, fix footer meta-bait via data `rule.foot` equivalent:**
   - Old (rendered footer): `اتاق پرونده · CR-016 · این اسلاید را نگه دار`
   - New: `اتاق پرونده · CR-016 · قاعدهٔ میز کار`
   - Title/body of points unchanged (good copy).

9. **Morvariz ledger actor (S08) — logical actor:**
   - Old: `پرونده` (row 3 `who`)
   - New: `مسئول پرونده`
   - Row text `نام، زمان و نسخه در تاریخچه ثبت شد` unchanged.

10. **Morvariz footer (S08) — naturalise, avoid ؟» stack crowding:**
    - Old: `وقتی کسی می‌پرسد «چه کسی تأیید کرد؟»، پرونده جواب دارد.`
    - New: `وقتی می‌پرسند «چه کسی تأیید کرد؟»، پرونده جوابش را دارد.`

11. **Bench title + item 1 parallel (S09):**
    - Old title: `قبل از تکیه بر یک تأیید، این چهار خط را چک کن.`
    - New title: `قبل از اینکه به یک امضا تکیه کنی، این چهار خط را چک کن.`
    - Old item 1: `نام و نقش تأییدکننده ثبت شده`
    - New item 1: `نام و نقش تأییدکننده ثبت شده است`

No other Persian strings require replacement. Kept verbatim on purpose: S04 note «برگهٔ امضاشده‌ای که به نسخه وصل نیست، فقط یک حدس است.», S06 lead/impacts, S10 quote + CTA.

## 5. Exact implementable design changes (values)

All values target `case-room-zine-style.cjs` unless noted as data/motif. Do not change palette (`--acc:#C8891B`, ink `#1A1713`, cream `#FBF5EA`, newsprint `#F3EBDD`) or Lalezar/Shabnam pairing.

**Global — kill the `margin-top:auto` voids (fixes S02/S05/S06/S07/S08):**
- `.scene-lines{margin-top:auto}` → `margin-top:40px`; `.scene-lead{font-size:30px}` → `34px`, `line-height:1.85` → `1.8`; `.scene-clock` 170px → 150px (frees top row).
- `.root-map{margin-top:auto}` → `margin-top:56px`; `.rnode{min-height:206px}` → `252px`; `.root-nodes{gap}` add per-node stagger: odd `transform:rotate(-2deg)`, even `rotate(2deg) translateY(10px)` (currently ±1deg) to break flowchart perfection.
- `.z-cost .cost-note{margin-top:auto}` → `margin-top:44px`; re-enable texture in void: `.halftone{display:block;opacity:.22}` only inside `.z-cost`, positioned `bottom:120px`.
- `.rule-points{margin-top:auto}` → `margin-top:36px`; add artefact under point 03 spanning both columns: dashed signature line `border-bottom:2px dashed #1A1713` + handwritten-style scribble text «امضا؟» Shabnam 22px muted (data-driven, no new asset).
- `.mv-ledger{margin-top:auto}` → `margin-top:40px`.
- Contrast: `.z-scene .kicker{color:#F4EDDF}` → `color:#1A1713`; `.z-scene .case-tag{color:rgba(26,23,19,.85)}` (from cream/muted). Same ink treatment for `.z-bench .kicker` already ink — verify cream `.bench-side` stays (large decorative, acceptable).

**S01 Cover:**
- `.cover-stamp{bottom:-14px}` → `bottom:10px;left:24px` (un-clip). `.fact-sheet{padding:22px 24px 16px}` → `padding:22px 24px 24px`.
- `.cover-hook{font-size:28px;max-width:790px}` → `font-size:30px;max-width:880px`; `.cover-art{width:392px;height:392px}` → `440px` (motif must read at thumbnail).
- Motif `sign` (compose-case-room.cjs): scribble stroke `var(--acc)` width 8 → keep, add strike path `M176 352 L424 386` stroke `#9E2A0E` width 5 + small «؟» text near check circle removed → replace check `M422 462 L440 480 L470 444` with X `M424 444 L464 482 M464 444 L424 482`. Story: signature present but invalid.
- `.cover-ghost{opacity:.13}` → `.08` (reduce hologram-template feel).

**S02 Scene:**
- Clock: `.scene-clock i` rotations → hour `rotate(10deg)` (just past 12), minute `rotate(120deg)` (at ۴ = :20). If CSS-only fix is fiddly, hide `.scene-clock` (`display:none`) — void is preferable to a lying clock.
- `.qstrip{font-size:27px}` → `28px` (keep), `.qstrip .who{font-size:20px}` → `21px`.

**S03 Evidence:**
- Tape anchoring: tape elements `width:118px;height:32px` → `140×36px`, position overlapping sheet top edge: `top:-16px` relative to `.ev-sheet`, `inset-inline-start:6%` (right tape) / `inset-inline-end:10%` (left tape), `rotate(-2deg)`, `background:#E8D9B0;opacity:.95`. Implementation: move tape divs inside `.ev-wrap` as children of `.ev-sheet` (currently siblings in flow) — composer template change, not CSS-only.
- `.ev-sheet .etitle{font-size:58px}` → `54px` + `text-wrap:balance`; manual break in data title after «هست،»: `امضا هست،<br>تصمیم معلوم نیست` (preferred — deterministic).
- `.ev-rows .r{font-size:23px}` → `25px`; `.ev-sheet .code{font-size:18px}` → `19px` (floor).

**S04 Compare:**
- Invert highlight (composer/CSS): remove `.cmp-col.right .cmp-row.bad{background:#F7D3C4}`; add `.cmp-col.left .cmp-row.bad{background:#F7D3C4}` and `.cmp-col.left .cmp-row.bad .v{color:#9E2A0E}`; good column values get ochre end-mark: `.cmp-col.right .cmp-row .v:after{content:'✓';color:var(--acc);margin-inline-start:8px}` — wait, ✓ is a glyph not emoji; acceptable, or use «—» rule. Prefer CSS check via border: `.cmp-col.right .cmp-row{border-inline-start:4px solid var(--acc)}` on value side. Pick one; do not ship both pink-on-good and ticks.
- `.cmp-ghost{font-size:190px;bottom:-36px}` → `font-size:150px;bottom:16px;-webkit-text-stroke:2px rgba(26,23,19,.10)` (from .16) — un-clip + de-emphasise.
- `.cmp-row{font-size:22px}` → `24px`; `.cmp-row .k{font-size:19px}` → `21px`.
- Shorten columns: `.cmp-grid{flex:1}` → `flex:none` with `.cmp-note` pulled up (void moves to bottom margin where verdict bar already sits) — or add 5th row in data. CSS-only: set `.cmp-col{padding-bottom:64px}` and accept shorter columns.

**S05 Root:**
- `.rnode .s{font-size:20px}` → `22px`; `.rnode .n{font-size:17px}` → `19px`; `.rconn{font-size:42px}` → `36px` (arrows currently oversized vs boxes).
- Break ✕ between nodes 2–3: centre vertically on connector, size 42px circle `background:#9E2A0E;color:#FBF5EA` (currently bare ochre ✕ glyph floating). Implement as `.rconn.broken:after{content:'✕';…}` — composer change.

**S06 Cost:**
- `.cost-word{font-size:236px}` keep; `.cost-lead{font-size:31px}` → `33px`; `.imp{font-size:25px}` → `26px`.
- Fill void with oversized faint signature scribble SVG behind impacts card: reuse `sign` scribble path scaled 900px wide, `opacity:.07`, `z-index:0`, `bottom:140px`. CSS-only via background-image data-URI is messy; composer motif injection preferred. Minimum viable: halftone re-enable above.

**S07 Rule:**
- `.rule-statement{font-size:106px}` → `96px`; manual break in data after «زمان،»: `تأیید یعنی نام، زمان،<br>و نسخه‌ای که تأیید شده.` — wait, that strands و at line start; better break after «نام،»: `تأیید یعنی نام،<br>زمان و نسخه‌ای که تأیید شده.` (balance 2 lines, no orphan conjunction either end).
- `.rule-point .pd{font-size:23px}` → `24px`; `.rule-point .num{font-size:34px}` keep (Lalezar numerals fine).

**S08 Morvariz:**
- `.mv-ghost{font-size:190px;left:-16px;opacity:.28}` → `font-size:160px;left:24px;opacity:.18`.
- `.mv-row .txt{font-size:22px}` → `24px`; `.mv-row .t{font-size:19px}` → `21px`; `.mv-row .pill{font-size:17px}` → `18px`.
- Kicker: replace Latin-only span text in data/composer with `ثبت روی پرونده · CR-016` Shabnam 20px (keep `MORVARIZ` wordmark in mast only). If composer-hardcoded, override `.z-mv .mv-kicker span{font-size:24px}` and accept Latin — flag, don’t silently ship inconsistency.

**S09 Bench:**
- `.bench-punch i` → hide (`display:none`) or move to top edge: `.bench-punch{top:-9px}` with `i{background:#FBF5EA;border:2px solid #1A1713}` (holes on the edge, not chrome).
- `.bench-foot .bar` (regular barcode) → `display:none`; composer/data: replace with text span «CR-016 · پروندهٔ ۰۱۶» Shabnam 19px (already footer-left; instead put «قبل از تولید چک کن» there — actionable, not decorative).
- `.bench-item .bt{font-size:28px}` → `29px` (keep near-current; it’s the legibility exemplar).

**S10 Closing:**
- `.close-ghost{font-size:236px;left:-18px;opacity:.42}` → `font-size:180px;left:24px;opacity:.22` (un-clip M).
- `.close-quote{font-size:92px}` keep; `.close-cta{font-size:28px}` → `30px` (share line must survive small screens).
- Void: add small centred signature-line artefact between CTA and ghost: dashed line 320px + «امضا؟» Shabnam 22px `#C8891B` — composer injection, 20 lines. Optional if halftone/ghost fixes suffice; do not leave 40% void + clipped ghost together.

**Type floor (all slides):** rail-bottom 16px → 18px (`.rail-bottom{font-size}` in zine layer); fact-sheet rows 20px → 22px; never below 18px for anything readable (decorative Latin micro-labels exempt). Lalezar/Shabnam pairing unchanged; no letter-spacing on Persian (already `letter-spacing:0` — keep).

## 6. Caption audit + revised caption

Current fa caption (data `caption.fa` = draft `texts.fa.text`, 4 paragraphs, hashtags `#Morvariz #اتاق_پرونده #ردپای_تصمیم`):

- **Repeats slides instead of expanding them (SKILL §4 violation):** ¶1 is slide-02 lead paraphrased verbatim; ¶2 restates slides 05–06. A caption that duplicates the carousel gives feed-readers no reason to swipe and swipers no new value.
- **Weak first line:** hook must earn the tap in one concrete line (skill §2). Current opener is scene-setting (“روی برگهٔ پرونده یک امضای قدیمی هست”) — true but bloodless. The episode’s sharpest true claim is on slide 03 title.
- **Staging tell:** «هیچ‌کس دروغ نمی‌گوید؛» = arguing-with-no-one signal (playbook §5b). It works emotionally here, but soften to observable fact.
- **Double action close:** «اسلایدها را ببین و کارت میز آخر را ذخیره کن» asks see + save. One natural action: save the bench card (swipe implied by carousel format).
- **Demo label:** caption body never says نمایشی; slides carry it (footer + S03 subtitle) and draft `disclaimers.fa` exists separately — confirm publish appends disclaimer, and carry one clause in caption regardless so non-swipers see it.
- **Hashtags:** 3, topical, no wall — pass. Keep. No emoji, no markdown headers, no «لینک بایو» — pass. No banned puffers — pass.

**Revised fa caption (replace `caption.fa` / draft `texts.fa.text`):**

```
امضا هست، اما معلوم نیست مال کدام نسخه است.

برگه را که برمی‌داری، پایینش یک امضاست؛ نه نام کنارش خواناست، نه تاریخ دارد، نه معلوم است به کدام نسخه چسبیده. هفتهٔ بعد یک تغییر روی همان کار می‌نشیند و هرکس می‌گوید «فکر کردم تأیید شده بود». کسی دروغ نمی‌گوید — امضا واقعاً هست. فقط به هیچ نسخه و زمانی وصل نیست، و امضای وصله‌نخورده تأیید نیست.

تأیید یعنی سه چیز با هم بماند: نام و نقش تأییدکننده، تاریخ و ساعت، و همان نسخه‌ای که تأیید شده. هر تغییر بعدی هم تأیید تازه می‌خواهد؛ وگرنه مسئولیت تصمیم بین پذیرش و تولید و کلینیک پخش می‌شود و هیچ‌کس پاسخ‌گو نمی‌ماند.

در Morvariz هر تأیید کنار همان نسخه و زمانش ثبت می‌شود، پس وقتی می‌پرسند «چه کسی تأیید کرد؟»، پرونده جواب دارد. سناریوی این پرونده نمایشی است و از دادهٔ ساختگی ساخته شده.

کارت میز اسلاید آخر را ذخیره کن؛ چهار خطش را قبل از تولید چک کن.
#Morvariz #اتاق_پرونده #ردپای_تصمیم
```

Notes: first line is slide-03 title turned hook (concrete, curiosity gap intact). ¶2 expands with the anyone-could-verify detail (what’s physically on the sheet) instead of re-narrating. «وصله‌نخورده» is spoken lab Persian for “not attached” — intentional register lift from formal وصل نیست, used once. Demo clause in ¶4 before CTA. Single action (save bench card). Hashtags unchanged.

Alt-text gap (not caption, flag: draft asset-03 altText omits all four evidence rows; asset-08 omits ledger rows). Extend both alts with row text before staging — accessibility, skill §4.

## 7. Top-5 must-fix list (in order)

1. **Kill the flex voids** — S02/S05/S06/S07/S08 `margin-top:auto` → fixed 36–56px gaps + size bumps in §5. This alone removes the strongest “generated template” cue. Verify visually at phone width after.
2. **Fix orphan breaks + thesis ×3** — S03 manual break after «هست،», S07 break after «نام،», S01 hook rebalance (§4.1/§5); replace S05 verdict with «نام، زمان و نسخه؛ هر سه با هم.» so the full sentence lands once, as the rule.
3. **Repair clipping/inversion bugs** — S01 stamp un-clip (`bottom:10px`), S03 tape anchored on sheet edge, S04 salmon highlight moved to bad column + ghosts un-clipped (`150px/bottom:16px`), S10 ghost un-clipped (`180px/left:24px`), S02 clock hands to ۱۲:۲۰ or clock hidden.
4. **Contrast + legibility floor** — ink `#1A1713` kicker/case-tag on ochre (S02), body microcopy raised to ≥22px (fact rows, cmp rows, ledger rows, rail-bottom 18px). Re-check S02/S09 kickers on a phone in daylight.
5. **Copy precision pass** — apply §4 strings 1–11 verbatim (esp. «کدام نسخه» into cover hook, «مسئول پرونده» actor, bench «به یک امضا تکیه کنی», ellipsis removal, footer meta-bait removal) and swap in the revised caption (§6). Then re-run `validate.mjs` + `slop-audit.mjs` on the regenerated draft and full-size visual inspect — per skill §5, warnings resolved or explained, never waived silently.

---
*Audit scope note: blockers above are design/copy fixes within existing composer + zine layer; none requires new assets except optional S06/S10 signature-line artefacts (composer injections noted). No files were edited, no validation/render/staging commands were executed for this audit.*
