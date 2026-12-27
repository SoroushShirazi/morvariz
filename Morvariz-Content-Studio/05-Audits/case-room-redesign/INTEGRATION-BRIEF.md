# INTEGRATION BRIEF (main agent, extracted)

## ep-01-cr-001-version.md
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

## ep-02-cr-002-impression.md
**Do not publish as-is. Do not “polish” either — re-render EP-02 after the Top-5 fixes (§9).** Estimated effort is layout/copy, not a new system: the zine system itself (newsprint, Lalezar/Shabnam, vermilion, tape, torn paper) is not the problem; the problem is that every episode is poured into the identical skeleton with identical shadows, identical ghost watermarks, identical bottom-pinning, and only the words swapped.

Severity scale used per slide: **0** = no tell, genuine artifact · **1** = faint residual tell, functional slide · **2** = noticeable template repetition / generic motif · **3** = blatant — generic icon, fake-UI table, inverted semantics, or void-dominated layout.

| Slide | Beat | AI-tell | Headline defect |
|---|---|---|---|
| 01 | Cover | **2** | stamp + caption clipped by footer; 45 % empty middle; arch story invisible at thumbnail |
| 02 | Cold open | **3** | clock hands ≠ ۰۹:۱۰; ⅓ of slide is flat vermilion void |
| 03 | Evidence scan | **2** | floating tapes attached to nothing; title duplicated inside its own diagram; 19px grey sub |
| 04 | Compare | **3** | “bad” pink on the good column; columns 65 % empty with cropped ghost words |
| 05 | Root-cause map | **2** | identical 4-box row pinned to the bottom over a void; verdict = slide-7 rule verbatim |
| 06 | Cost poster | **2** | giant word توقف contradicts the argument; bottom half pure black |
| 07 | Rule | **2** | generic equal 2×2 grid (SaaS 4-card pattern, de-carded); void middle |
| 08 | Morvariz record | **3** | fake-UI ledger table, 17px pills, RECORD ghost — the most screenshot-logic slide |
| 09 | Bench card | **1** | best slide; still: pre-ticked first box, fake barcode, card floats in vermilion margins |
| 10 | Closing | **2** | ~50 % black void, cropped CASE ROOM ghost, third conflicting duration (“یک روز”) |

---

## 1. Cross-cutting typography verdict (applies to every slide)

### 1.1 Lalezar (display) — mostly working, three real faults

## 9. Top-5 must-fix (in order; re-render + full visual re-read after each batch)

1. **Unclip slide 1 and make the thumb tell the story.** Stamp/caption off the rail (§8 S1); enlarge the arch so the red-circled missing corner is identifiable at 240px; ink hook bar. *Why first:* the cover is the only slide most people will ever see.
2. **Fix slide 4’s inverted highlight + fill the columns.** Semantic bad-row styling; consequence strips inside each column; ghost words out. *Why:* a correctness inversion on the slide whose entire job is comparison.
3. **Kill the three-duration contradiction.** Apply #26 («یک سؤال، دو روز اختلاف» → no-days), #41 («توقف یک روز» → «توقفِ صبح»), keep slide 8’s 25-minute resolution as the canonical timeline. *Why:* internal fake specificity (C6) — the episode’s credibility in one detail.
4. **De-void the episode.** Slides 1, 2, 5, 6, 7, 8, 10: remove `margin-top:auto` bottom-pinning where §3 specifies, redistribute to ≥75 % ink coverage, remove/uncrop all four ghosts, delete slide 2’s lying clock. *Why:* the empty belly is the dominant AI-tell and it starves every beat it touches; fixing it per-slide (§3 values) is most of the redesign.
5. **Raise the floor + rewrite the bench card + caption.** No Shabnam <24px load-bearing (§8); bench items imperative (#37–40), no pre-tick, bigger card; caption replaced (§5) with slide-9 save CTA; single-role share CTA (#42). *Why:* phone legibility is binary — below the floor the episode’s best content (mini-scan instruction, ledger pills, node subs) simply does not exist for the viewer.

**Acceptance check before staging a re-render of EP-02:** render all 10, view at 100 % *and* at 240px-wide thumbnails; confirm (i) no element intersects a rail, (ii) pink sits only on «شروع با حدس», (iii) the only durations in the episode are ۰۹:۱۰/۰۹:۱۲/۰۹:۳۵/۰۹:۳۶, (iv) every text block ≥24px Shabnam except folio, (v) no orphan last-lines on slides 1/2/6/7/10, (vi) bench card tickable (all boxes empty, imperative items), and re-run `validate.mjs` + `slop-audit.mjs` on the updated draft (copy changes in §4 touch both the data file and the draft JSON — they must move together).

---

*Blockers & honesty note:* the draft for this episode was found at `tools/social-studio/content/drafts/2026-12-27-case-room-002-impression.json` (the `*cr-002-impression*.json` glob as briefed did not match because the filename carries the date prefix — content verified by reading the file and cross-checking its caption/altTexts against the data file; they agree). No render was regenerated for this audit (read-only brief); all “after” values are prescriptions against the current 01–10.jpg renders. Contrast figures are computed from CSS hex values, not a WCAG tool pass on the JPEGs.


## ep-03-cr-003-urgent.md
1. **Wrong slide reference (factual):** «کارت میز اسلاید آخر» — bench card is slide **09**, last slide (10) is the closing quote. A saver following the instruction finds nothing to save. Same error exists in en/ar/de drafts («last slide» / «Letzten Slide») — integrator must fix all four locales, not just fa. (de additionally says «Werkbankkarte der letzten Slide» — wrong slide *and* gender.)
2. «عجله فقط تاریخ را جلو انداخت؛ وضوح بود که کار را جلو برد» — forced جلو انداخت/جلو برد wordplay, same calque family as slide 06 lead; also a staged contrast.
3. Paragraph 2 is a rule-of-three parallel list («تغییر رنگ می‌رسد، مسئول تحویل عوض می‌شود و دوباره‌کاری از راه می‌رسد») — triplet default flagged in the playbook.
4. Paragraph 3 repeats slide 09’s checklist almost verbatim (caption should expand, slides summarize).
5. **No visible demo label in the caption text itself.** The `disclaimers.fa` field exists in the draft, but the publishable caption text carries no «نمایشی» marker, and the slide rail demo label is 16px (see cross-cutting). Add one plain sentence.
6. Terminology: «تحویل‌گیرنده فقط یک نفر است» perpetuates the recipient/owner conflation fixed in §12.3.

**Revised fa caption (publish-ready; hashtags unchanged, appended by pipeline):**

> ساعت ۱۷:۵۰، کلینیک زنگ می‌زند: «تا امشب لازم داریم.» پذیرش سفارش را ثبت می‌کند، اما نسخهٔ نهایی تأیید نشده، رنگ و فرم فقط «همان قبلی» است، سؤال‌های فایل مانده و مسئول تحویل هنوز معلوم نیست.
>
> کار که با حدس شروع شود، وسط تولید دیر می‌فهمی چه چیزی را حدس زده‌ای: رنگ برمی‌گردد، تحویل‌گیرنده معلوم نیست کیست و کار از اول شروع می‌شود. (این پرونده نمایشی است؛ ساعت‌ها و اسم‌ها ساختگی‌اند.)
>
> قبل از قبول سفارش فوری، همین چهار جواب را روی پرونده بنویس: نسخهٔ نهایی را چه کسی تأیید کرده، رنگ و فرم با کدام کد و عکس مرجع آمده، سؤال فایل چه جوابی دارد، و تحویل با چه کسی است، با چه روشی و چه ساعتی می‌رسد.
>
> در Morvariz سفارش فوری وقتی جلو می‌افتد که ورودی‌اش کامل باشد. اسلاید ۹، کارت میز را ذخیره کن تا دفعهٔ بعد که تماس ۱۷:۵۰ آمد، همان‌جا پیداش کنی.

Alt-text repairs for the draft (exact):
- Slide 03 alt OLD: `سند ۱ — سفارش فوری، اطلاعات نصفه: فرم نمایشی — بدون اطلاعات بیمار` → NEW: `سند ۱ — سفارش فوری، اطلاعات ناقص: نسخهٔ تأییدشده ندارد، رنگ و فرم «همان قبلی»، سؤال‌های فایل بی‌جواب، مسئول تحویل معلوم نیست. فرم نمایشی — بدون اطلاعات بیمار.`
- Slide 09 alt OLD: `کارت میز: قبل از قبول سفارش فوری، این چهار جواب را بگیر.` → NEW: `کارت میز: قبل از قبول سفارش فوری، این چهار جواب را بگیر: نسخهٔ نهایی و تأییدکننده، کد و عکس مرجع رنگ و فرم، جواب سؤال فایل یا اسکن، مسئول و روش و ساعت تحویل.`

## Top-5 must-fix (in order)

## Top-5 must-fix (in order)

1. **Slide 03 de-duplication + four-blanks consistency** — `visual:'none'` (§12.3/§13-03), rows[0]→سؤال‌های فایل, rows[1].v→ندارد, rows[3].k→مسئول تحویل. Until this ships, the hero evidence slide contradicts itself in print.
2. **Slide 04 highlight inversion + verdict ✕** — pink must land on «ورودی فوریِ ناقص», positive verdict must not carry ✕, ghost Persian deleted, 4th compare row added (§12.4/§13-04). Currently the slide teaches the opposite of its lesson.
3. **Kill the voids** — remove `margin-top:auto` pinning on 01/02/05/07/08/10 (+06 note) and insert the specified episode-specific strips (blanks boxes 05/06, timeline 08, stamp 10, promoted clock 01). This is the difference between “editorial zine” and “template with Persian text”.
4. **Typography system pass** — manual Persian breaks at every widow listed (§12/§13 per slide: 01 نمی‌کند, 05 شود, 06 شد/نبود/شد, 07 ناقص/شوند, 10 می‌شود split); numerals <40px to Shabnam 700; hero times to Shabnam 700; vermilion text → `#B23A12`; cream-on-vermilion restricted to ≥43px; Morvariz pills → ink.
5. **Caption truth + demo label** — «اسلاید آخر»→«اسلاید ۹» in fa *and* en/ar/de, add the نمایشی sentence, adopt revised caption above (§Caption). One-line factual error in the only text every viewer reads.

## Honest blockers / limits of this audit

- No re-render was performed (freeze). All §13 values are specified against current CSS class names/sizes in `case-room-zine-style.cjs` and builder lines in `compose-case-room.cjs`; the integrator must re-render CR-003 and re-inspect all 10 slides full-size before upload, per SKILL.md §5.
- `validate.mjs` and `slop-audit.mjs` were not run in this audit; their pass/fail is unclaimed. Main agent must run both on the revised draft (fa changes above touch caption length/structure; hashtag count unchanged at 3).
- Contrast ratios are calculated from hex values in the stylesheets, not measured from the JPEGs (grain overlay `multiply` at .16 will shift them slightly; direction of every prescription survives that shift).
- Phone legibility is extrapolated from 1080px renders; no device screenshot was taken. The 16–22px microcopy flagged here should be confirmed on a real feed-width preview at integration.
- Slide 08’s 15-minute turnaround is retained as story clock with a visible demo label (§13-08) rather than softened times; if the integrator prefers, soften ۱۸:۰۵→`همان شب` in data — but do not ship the times unlabeled.


## ep-04-cr-004-shade.md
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

## ep-05-cr-005-release.md
**Do not publish as-is. Publish after the Top-5 fixes (§10) and a re-render visual check.**

### AI-tell severity per slide (0 = none, 1 = low, 2 = medium, 3 = high)

| Slide | Beat | Severity | One-line reason |
|---|---|---:|---|
| 01 | Cover | 2 | Fact-sheet + gauge + clipped stamp; huge dead middle; hook verb broken |
| 02 | Cold open ۲۰:۰۵ | 2 | Clock hands disagree with ۲۰:۰۵; 45% vermilion void; pinned strips |
| 03 | Evidence card ۷/۸ | 2 | «کامل» contradicts ۷/۸; rows contradict each other; floating tape |
| 04 | Comparison | 2 | Bad-pink inverted onto good column; ghost text clipped; orphan breaks |
| 05 | Cause map | 3 | 4 identical boxes pinned to bottom + 50% void + verdict duplicated on 07 |
| 06 | Cost poster | 2 | Best poster beat, but 55% black void; abstract passives in card |
| 07 | Rule | 3 | Rule-of-three imperatives; statement repeated from 05; «را» orphan break |
| 08 | Morvariz ledger | 2 | English RECORD ghost; calque «خوانده می‌شود»; 35% void above ledger |
| 09 | Bench card | 1 | Strongest save asset; voids top/bottom and double-negative item only |
| 10 | Closing | 2 | «X است، نه Y» staging ×3 in episode; CASE ROOM ghost clipped; void |

## Typography — what the renderer gets right and wrong

**Correct (verified on JPGs + `case-room-zine-style.cjs`):**

- Headlines are Lalezar (`.cover-title` 132px, `.scene-time` 214px, `.cost-word` 236px, `.rule-statement` 106px, `.bench-title` 64px, `.close-quote` 92px) with Shabnam 400/500/700 body — the exact pairing SKILL.md mandates. Lalezar joins render natively joined; no letter-spacing is applied to Persian (`.slide .d1…{letter-spacing:0}`, Shabnam forced `letter-spacing:0`) so no join breakage. Latin micro-labels are the only tracked text (`.mast` 27px `.01em`, `.cover-art .art-index` 15px `.06em`) and they contain only Latin — correctly isolated per playbook §6.

## Top-5 must-fix list (in order)

1. **Slide 04 colour inversion (§D6).** Flip bad-pink/red treatment to the پنهان column; visually verify in re-render (visual-right/Persian-first column = پنهان = pink). Inverted semantics teach the opposite lesson — worst defect in the set after the contradictions.
2. **Slide 03 contradictions (§T4 + §T5).** Title «کامل» → «هفت بررسی تأیید شده، یک هشدار باز»; row 4 «آماده با هشدار» → «ثبت نشده — در انتظار تصمیم». The evidence card must not claim completion and pending registration simultaneously.
3. **Cover hook grammar + clipping (§T1 + §D1).** «دیده‌اش» → «دیده شود»; `.cover-stamp` bottom −14px → 8px; hook strip enlarged (31px/700/880px) and fact-sheet trimmed to 2 rows at 23px so the cover has no clipped stamp and no dead third.
4. **Caption hook + save pointer (§Caption revised text).** Replace first line with ۲۰:۰۵/۷/۸ hook; «کارت میز آخر» → «اسلاید ۹» with bench lines written out; single save action; T14 wording. Regenerate en/ar/de + altTexts from corrected fa via pipeline.
5. **Kill the six-time pinning anatomy + sub-floor type (§D2, §D4, §D7–D10, §D12).** Distribute 02/05/07/08/10 middles (space-evenly or top-flow with `margin-top:auto` only on the final element), differentiate Slide 07 trio widths, move Slide 05 break to 03→04, delete/inset cropped ghosts (04 RECORD-style words, 08 RECORD, 10 CASE ROOM), manual-break Slide 07 «را» orphan, and raise every sub-22px token per D2 with `#4F473D`/`#B2340F` small-text colours. Then re-render all 10 and visually inspect full-size + contact sheet (overflow, joins, contrast) before staging — per SKILL §5 this audit does not substitute for that check.

*Remaining fixes (T2, T3, T6–T13, T15–T17, D3, D11, D13, D14) are required for the “obsessive” bar but do not block publish once the Top-5 land; they should land in the same re-render pass to avoid double work.*


## ep-06-cr-006-delivery.md
## Top-5 must-fix

1. **Slide 1 clipping** — un-clip fact-sheet/stamp (static stamp, 22px rows) + hook widow fix (#1). Visible defect on the cover = credibility loss.
2. **Dead-centre voids / edge-pinned rhythm (s2, s5–s8, s10)** — the episode's main AI tell. Fill centres with motif/diagram or enlarge existing blocks per slide values above; remove `margin-top:auto` pushing.
3. **Wrong prop clock (s2)** — delete `.scene-clock` or set hands to ۱۳:۳۰ (45°/180°). A lying clock in a forensic series destroys trust.
4. **Small-text contrast + sub-22px type** — floor raises: footer 16→20px, case-tag 19→22px, mv time 19→22px + `#B93A16`, mv pill ink-on-cream or 20px, broken-node sub on `#C73E17`, esub 20→22px `#4F473D`.
5. **Repetition chain + caption** — s5 verdict → «ثبت‌نشده یعنی تمام‌نشده.» (rule owns the sentence at s7), lifecycle enumeration kept at s4/s7/s8 only, caption replaced with revised text above, slide 10 CTA names the bench card.

Honourable mentions: s4 clipped ghosts + half-empty panels (delete ghosts, grow rows); s10 orphan «است.» (forced br, #10); s3 detached tape (`top:-14px` overlap); s9 delete barcode/dots filler.

## Blockers / honest limits

- Colors: confirm where `ep._vol` is injected (upstream of `frame()`) before any color edit — renders prove vermilion, but the injection point was not in the skimmed range. Editing data `accent` will do nothing.
- s4 «doubled guillemet» look is Lalezar glyph weight at display size (verified: template emits the data string once, `compareSlide` h3). Fix is font choice (Shabnam 700 for quoted titles), not string surgery.
- Contrast ratios above are computed from hex values (WCAG luminance), not sampled from JPEGs — treat as ≈.
- No renderer/data/draft files were edited for this audit; re-render + `validate.mjs` + `slop-audit.mjs` must pass after fixes, per SKILL.md §5.


## ep-07-cr-007-invoice.md
## Top-5 must-fix list

1. **Teal-on-black contrast (slides 6 + 10).** `#0E6B63` display words on `#171512` ≈ 2.8:1 — fail. Change `.z-cost .cost-word` and `.close-next b` to `#2FA89B` (≈6.2:1). One-line CSS values; do not touch teal fills behind cream text.
2. **Slide 4's inverted highlight + empty columns.** Pink "bad" wash currently sits on the trustworthy سند column (renderer applies `bad` to `r.b`). Swap the wash to the حافظه column, un-pink سند, and fill both columns' empty 60% with the two evidence stubs specified above. This slide currently argues against its own verdict.
3. **Factual/graphic errors: clock + balance direction + cropped stamp.** Slide 2 clock hands must read 10:05 (minute rotate 30°, hour rotate 302° — or Persian-numeral dial). مالی's line must be «مانده بیشتر است» to match the half-payment mechanism (copy fixes on slides 1–3 above). Slide 1 stamp must sit inside the content box (`bottom:6px`, facts `padding-bottom:26px`), and the «۰۰۷» ghost leak behind the fact sheet must be deleted.
4. **Sub-legible micro-copy system-wide.** Raise every element below 22px: rail-bottom 16→19px, case-tag 19→22px, evidence subtitle 20→23px, node subs 20→23px, node numbers 17→24px, compare labels 19→22px, ledger times 19→22px, pills 17→19px, bench footer 19→21px; reduce grain over text (`.slide:after` opacity .16→.10 on paper slides). Fund the space by deleting decoration (ghosts, barcode, fact-sheet meta row) — not by shrinking the big type.
5. **Repetition and orphan lines.** Delete slide 5's duplicated verdict (NEW given) so the slogan lives only on slide 7; replace slide 10's tautology with the two-imperative quote; fix all seven widow lines via the per-slide manual breaks and size changes specified above (slides 1, 2, 3, 6, 8, 9, and slide 7's voiced choice). A carousel whose last lines keep dangling single words reads as auto-laid-out, however good the underlying copy is.

*Next tier (fix if time): slide 3 skeleton bars → labelled synthetic amounts (specified); slide 8 `RECORD` ghost deletion; slide 9 pre-tick removal (specified — arguably belongs in must-fix #5's honesty family); slide 2 centre evidence strip; slide 7 third-point full-width span.*


*Next tier (fix if time): slide 3 skeleton bars → labelled synthetic amounts (specified); slide 8 `RECORD` ghost deletion; slide 9 pre-tick removal (specified — arguably belongs in must-fix #5's honesty family); slide 2 centre evidence strip; slide 7 third-point full-width span.*


## ep-08-cr-008-stock.md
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

## ep-09-cr-009-equipment.md
## Top-5 must-fix

1. **«کارگاه‌های وابسته» → «کارهای وابسته» (s8 statement, caption, s8 alt)** — a wrong noun that changes the meaning (workshops ≠ dependent jobs). Highest-severity copy defect; one-string fix (#17).
2. **Slide 4 inverted highlight** — `.cmp-col.right .cmp-row.bad` paints the *good* living-card column alarm-pink. Selector → `.cmp-col.left`, `rows[3].bad→true`, delete clipped ghosts. Semantic inversion on the episode's evidence slide.
3. **Visible breakage trio** — cover stamp clipped mid-glyph (`bottom:-14px` + `overflow:hidden`), ledger collision «تولیددستگاه» (126px who-cell), poster orphans «کن.» (s7) / «شوند.» (s5). Each is visible at thumbnail size on its slide.
4. **Edge-pinned voids (s2, s5, s7, s8 centres; s6/s10 dark halves)** — the episode's main AI tell, one systemic cause (`margin-top:auto` ×6). Apply the per-slide `justify-content:space-between` + scale packages above; re-enable cost halftone; move s10 ghost into the void.
5. **Dark-slide teal 2.87:1 + lying motifs** — s6 word and s10 next-episode line in `#0E6B63` on ink fail large-text AA (fix: cream word/teal shadow on s6, `#3BB8A6` on s10); scene clock hard-coded 118°/205° reads ≈7:20 beside «۰۸:۱۰» (compute 245°/60° from `scene.time` or delete); cover machine's house glyph replaced with milling specifics.

Honourable mentions: s3 floating tape (attach to sheet top), s3 filled-dot "expired = done" step semantics, s9 barcode + hard-coded first-box tick + invisible `.bench-side` (delete all three, add Persian «این کارت را ذخیره کن»), footer-on-teal 1.98:1 on s2/s9, sub-22px microtype floors (episode-wide list above), kasra ticks in Lalezar display strings (removed in #10/#15).

## Blockers / honest limits

- Colors: `ep._vol` injection verified in the skimmed range (compose:878-887) — Vol 2 teal in renders is correct; editing data `accent:'#E4491F'` will do nothing. Confirm no other `_vol` assignment overrides upstream before touching volume logic.
- Contrast ratios are computed from CSS hex values (WCAG luminance, incl. the 60%-ink footer blend), not sampled from JPEGs — treat as ≈. Void percentages are visual estimates from full-size renders, not pixel measurements.
- **Product-truth check required before publish:** the s8 statement + caption claim that Morvariz keeps equipment status, calibration date, dependent jobs, downtime owner and 08:10→08:20 ledger together on the case. This audit reads renders/draft/renderer only and cannot verify that capability exists as described; if it does not, s8 + caption paragraph 3 must be softened to the paper-card alternative, not just reworded (playbook C4). Timeline times are correctly labelled synthetic (footer «دادهٔ نمایشی · سناریوی ساختگی» on all 10 slides + draft disclaimer).
- `.bench-side` invisibility is judged from the render (no trace visible on s9) plus its code position (`right:-34px`, rotated, under `overflow:hidden`); if it renders faintly at full resolution in the source JPEG, the fix is unchanged — reposition or delete.
- No renderer/data/draft/calendar/image files were edited for this audit, nothing was committed. After fixes, re-render all 10 slides and pass `validate.mjs` + `slop-audit.mjs` per SKILL.md §5 before staging (scheduled 2026-12-28T18:00).


## ep-10-cr-010-price.md
### 5.1 Renderer logic bugs (must-fix)

| # | Location | Current | Change to |
|---|---|---|---|
| D1 | CMP `evidenceVisual()` `quote` branch (lines 595–601) | Hard-coded 4 cells (قرارداد/کاتالوگ… سؤال‌دار) ignoring `e.rows` | Render from data: `e.rows.map(r => …${r.k}…${r.v}…)`; mark cell `empty` only if `r.v` includes `شفاهی` or `نامعلوم`. And in `evidenceSlide()` (line 733) suppress the duplicate `.ev-rows` for `quote` as well: condition `['chatrows','quote'].includes(e.visual) ? '' : …` |
| D2 | ZINE lines 129–130 + CMP `compareSlide()` lines 752/758 | `bad` class on right column only; pink `#F7D3C4`/`#9E2A0E` on `.cmp-col.right .cmp-row.bad` | Move highlight to the bad side: left-column rows get `${r.bad ? 'bad' : ''}`; right-column rows get no `bad`. CSS: `.cmp-col.left .cmp-row.bad{background:#F7D3C4}` `.cmp-col.left .cmp-row.bad .v{color:#9E2A0E}`; add good-side tint `.cmp-col.right .cmp-row .v{color:#0B4F48}` (no background, or `#E7F2EF` at most) |
| D3 | CMP lines 119–120 (`.scene-clock i` rotations) | Fixed `rotate(118deg)` / `rotate(205deg)` → clock always shows ~6:20 | **Primary:** delete the clock (ZINE: `.scene-clock{display:none}`) — the 214px time already carries the beat and a perfect circle is generic furniture. **Alternative:** compute from `s.time` in `sceneSlide()`: minute hand `rotate(${m*6}deg)`, hour hand `rotate(${(h%12)*30 + m*0.5}deg)` → for 11:15: minute `90deg`, hour `337.5deg` |
| D4 | ZINE line 205 (`.bench-item:first-child .box:after`) | First bench item pre-ticked in every episode | Delete the rule (all boxes empty for the reader to tick) |
| D5 | CMP line 167 (`.order-cell.empty b{color:#B43A1A}`) | Vol-1 vermilion inside Vol-2 episode | `color:#1A1713;font-weight:700` (becomes moot if D1 lands, but fix the token anyway) |
| D6 | CMP `costSlide()` line 786 | ZWNJ stripped only for length count — **rendering is correct**; defect is data-side missing ZWNJ | No renderer change. Fix data string (§6, item C11) |

### 5.2 Orphan line breaks (systemic — one fix, five slides)

Add to ZINE global display rules:

```css
.cover-title,.root-verdict,.mv-statement,.close-quote,.rule-statement{text-wrap:balance}
```

plus per-slide size trims so balance has room to work, and manual phrase breaks where balance is not enough (breaks belong at clause boundaries, never before the final verb):

| Selector | Current | New |

## 10. Top-5 must-fix list (in order)

1. **Slide 3 self-contradiction (D1 + C5).** Replace the hard-coded `quote` mini-table with data-driven cells from `evidence.rows` and suppress the duplicate rows block. Until this lands, the episode's central evidence slide asserts both the dispute and its resolution simultaneously. Renderer change in `compose-case-room.cjs`; re-render all episodes using `visual:'quote'`.
2. **Slide 4 inverted highlight (D2).** Move the pink/red `bad` styling from the documented-prices column to the oral-prices column (and tint the good side teal-green). Currently the visual moral of the comparison slide is backwards.
3. **Teal-on-ink contrast (slides 2, 6, 10).** Introduce `--acc-on-ink:#35B3A5` (ZINE) for the slide-6 poster word, slide-10 next-episode line, and slide-2 black-strip speaker label. ~2.9:1 → ~6.4:1. No other colour changes needed.
4. **Orphan breaks + cover collision (§5.2, §5.3).** `text-wrap:balance` on the five display statements; size trims (cover 132→118px, verdict 62→54px, Morvariz statement 60→52px); manual clause breaks in hook/lead; `.cover-stamp` from absolute-overlap to static flow. Kills `گفتیم`/`ببند.`/`باشد.` orphans and the clipped stamp in one renderer pass.
5. **Dead voids (§5.5).** Flex-column scenes with `margin-top:auto` anchoring on slides 2, 5, 6, 7, 8; single-column rule points on slide 7. This is the difference between "zine spread" and "template with holes" — after this fix the episode's AI-tell severity drops from 2 to 1 without touching a single copy string.

Close behind (fix in the same pass, near-zero cost): slide 6 `صورتحساب`→`فاکتور سؤال‌دار` (C12, also kills the ZWNJ defect), slide 2 clock deletion/correction (D3), bench first-checkbox + barcode + side-strip (§5.6), and the §6 string swaps C8/C10/C13/C14/C18/C20/C21 plus the revised caption (§7).

---

## 11. Blockers & honest limits of this audit

- **Product-capability verification (blocker for publish, not for redesign):** slide 8 + caption assert contracts, catalogue base-pricing and approved changes co-reside on the case in Morvariz. The audited files (renderer, data, draft, images) contain no product evidence for or against this. A product owner must confirm before approval; if unshipped, reword to the shipped subset. This audit neither confirms nor denies the capability.
- **No re-render was performed** (shared files read-only per assignment). All §5 values are derived from CSS inspection + on-image measurement; the implementer must re-render CR-010 (and ideally the full 18-episode set, since D1/D2/D3/D4 are systemic) and eyeball contact sheets before staging.
- **No validation scripts were run** (`validate.mjs`, `slop-audit.mjs`): assignment was a visual/copy audit against the playbook, and running the pipeline was out of scope. The revised caption in §7 should still be passed through both scripts by the implementer.
- **en/ar/de captions** were read for structure only; Persian is the audited locale. The ar `ردي‌ف` artifact is flagged in §7 for a native-speaker pass.
- Contrast ratios in §2.3 are computed from the hex values in the zine CSS (sRGB relative luminance), quoted to one decimal as approximations; they are decision-grade, not lab measurements.
- Nothing in this audit required guessing at slide content: every finding above is traceable to a rendered pixel region, a named CSS rule, a data field, or a draft field cited in place.


## ep-11-cr-011-rework.md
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


## ep-12-cr-012-count.md
## Top-5 must-fix (in order)

1. **S04 pink inversion + ghost crop (D-14 + R-08).** Comprehension blocker: good practice currently highlighted as bad. Move `.bad` salmon to the «شمارش عددی» column, set row 4 `bad:true`, inset ghosts.
2. **S06 hero + S10 next-line contrast (D-01).** Teal-on-ink 2.87:1 → `--acc-on-dark #3EC6B8` (8.66:1) for cost word, closing next-line, and S02 black-strip label. One token, three slides rescued.
3. **Kill the triple thesis repeat (R-08/R-09; keep S07 canonical).** Slides 4/5 get new, slide-specific verdicts; slide 7 alone states the rule. Also fixes the episode's loudest AI tell.
4. **Copy blockers: R-01 + R-02 + R-03.** Joined «انبارگردی», Persian ؟ in S05 node 04, unified «لات». Three one-line string fixes; R-02 is a visible shaping defect that must never ship.
5. **Phone legibility pass (D-03 + D-12 + D-16).** Raise all sub-23px body/meta to the table values, restack S07 points single-column, pull `margin-top:auto` blocks up so centre voids ≤22%. Without this, slides 1/3/4/8 require pinch-zoom and the bench card (the save asset) is out-read by the slides around it.

*Close behind (fix with the same render pass):* S01 stamp clip + hook size (D-10/D-11), S02 clock hands (D-04), S09 untick + item-4 rewrite (D-18/R-12), caption replacement above, D-06/D-07 motif/barcode irregularity.

---
*Audit scope honoured: only this file written. Renderer, data, drafts, calendar and JPGs untouched; no commit/push; no secrets read. Integration (apply R/D values, re-render 10 slides, re-validate with `validate.mjs` + `slop-audit.mjs`, rebuild draft altTexts/captions en/ar/de) belongs to the main agent.*


## ep-13-cr-013-newtech.md
Cover hook (slides 1 top-half) and the bench card (slide 9) are genuinely saveable. Fix the five items in the Top-5 list and this episode goes from 2/3 to 1/3 without touching the concept, the 10-beat rhythm, or any true claim.

### Severity per slide

| Slide | Beat | Sev | One-line reason |
|---|---|---|---|
| 01 | Cover | **2** | Strong title/hook, bottom 45% void, stamp clipped off-slide, generic doc motif |
| 02 | Cold open | **2** | 40% ochre void mid-slide, clock glyph invisible + hands ≠ 09:00 |
| 03 | Evidence A | **3** | Chat rows occupy right 35% of sheet; tapes/notes float detached in empty space |
| 04 | Comparison | **2** | Columns 55% empty below row 4; hardcoded vermilion pink clashes with ochre volume |
| 05 | Root-cause map | **2** | Void centre, perfect 4-box grid, ochre verdict fails contrast + `شود.` orphan |
| 06 | Cost poster | **2** | Poster word works; bottom half is empty black void |
| 07 | Rule | **2** | Void centre, broken 2+1 point grid, `شخصی.` / `باشد.` orphans, ochre numerals fail |
| 08 | Morvariz record | **2** | Void centre + `RECORD` ghost filler; «پرونده» cast as a person |
| 09 | Bench card | **1** | Cleanest slide; generic checklist, first-box-only tick confuses print use |
| 10 | Closing | **2** | `است.` alone on line 3 (worst orphan in set), black void, cropped ghost |

---

## Cross-cutting findings (apply before per-slide tuning)

### Fonts — what is right, what breaks

- `.fact-sheet .row{font-size:20px}` → `23px`; `.fact-sheet .fhead{font-size:30px}` keep; `.cover-art{width:392px;height:392px}` → `340px` (smaller art, less dead corner) **or** replace motif (see Top-5 #5)
- `.cover-art .art-cap{font-size:16px;color:var(--zmuted)}` → `20px;color:#453E33` and `bottom:0` → `bottom:10px`
- `.cover-ghost{opacity:.13}` → `display:none` (deletion test)
- `.cover-hook{max-width:790px}` → `max-width:820px` with new shorter hook (2 balanced lines)

### Slide 02 — Cold open «۰۹:۰۰ · میز کار جدید» · severity 2
**Works:** Full-bleed ochre with ink 214px Persian-digit time is a strong beat change after the cream cover; cream lead card (30px Shabnam, ink on `#FBF5EA`) is the most readable body block in the episode; three-strip dialogue escalation (white → white offset → black) has a real rhythm.

**Findings:**
- Middle ~40% is empty ochre (`scene-lines{margin-top:auto}` in base CSS, zine keeps it). The eye falls off a cliff between lead card and dialogue.
- Clock glyph: 3px border circle + thin hands at 170px render near-invisible on ochre, and the hands (≈7:20) contradict the `۰۹:۰۰` headline. A wrong clock is worse than no clock.
- `.qstrip .who` labels («تکنسین جدید» 20px) in ochre `#C8891B` on cream ≈ 2.8:1, underlined — fails for the speaker labels, the first thing read per strip.
- Lead breaks: line 1 ends «تکنسین جدید», line 2 «تاریخچه، تصمیم‌ها…» — soft widow; with replacement text below it rebalances.
- Strips are full-width (±72px offsets) with short right-aligned text: 60% of each strip is empty cream. Looks like a form, not a conversation.

**Text fixes:**
- `scene.lead` tail: «…مجبور است از پذیرش و دکتر سؤال بپرسد و همان اشتباه قبلی را دوباره کشف کند.» → «…مجبور است از پذیرش و دکتر بپرسد کار تا کجا رسیده بود.»
- `scene.lines[1].text`: «من فقط می‌دانم دکترش عوض کرده.» → «من فقط می‌دانم دکتر این پرونده عوض شده است.» (correct voice; «دکترش» wrongly possessivises the subject)
- Keep «این کار تا کجا رفته بود؟» / «مگر نفر قبلی توضیح نداده بود؟» (natural, spoken, correct `؟`)

**Design fixes:**
- `.scene-lines{margin-top:auto}` → `margin-top:30px`; `.z-scene .content{gap:0}` + `.scene-lead{margin-top:20px}` keep — pull dialogue directly under lead, accept ochre breathing room *below* dialogue instead of a mid-slide desert (order becomes top-heavy = deliberate asymmetry)

## ep-14-cr-014-status.md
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

## ep-15-cr-015-shift.md
### Must-fix copy

1. **S8 statement — meaning reversal (data L844 + draft slide-8 altText + draft L128)**
   - Old: `صف کار و وضعیت هر مرحله مشترک است؛ شیفت عوض می‌شود ولی تصویر کار این‌جا نمی‌ماند.`
   - New: `صف کار و وضعیت هر مرحله مشترک است؛ شیفت عوض می‌شود ولی تصویر کار این‌جا می‌ماند.`
   - Draft alt old: `ثبت روی پرونده در Morvariz: صف کار و وضعیت هر مرحله مشترک است؛ شیفت عوض می‌شود ولی تصویر کار این‌جا نمی‌ماند.`
   - Draft alt new: `ثبت روی پرونده در Morvariz: صف کار و وضعیت هر مرحله مشترک است؛ شیفت عوض می‌شود و تصویر کار این‌جا می‌ماند.`

2. **S2 lead — night shift / morning logic + count + terminology (data L775)**
   - Old: `تکنسین شیفت روز می‌رود. سه کار روی میز نیمه‌کاره است و یک کار منتظر تأیید. در شلوغی تحویل، فقط یکی شفاهی گفته می‌شود؛ شیفت بعد صبح با سه علامت سؤال شروع می‌کند.`
   - New: `تکنسین شیفت روز می‌رود. سه کار روی میز نیمه‌تمام است و یکی از همان سه‌تا منتظر تأیید است. در شلوغی تحویل، فقط یکی شفاهی گفته می‌شود؛ تکنسین شب با سه علامت سؤال شروع می‌کند.`
   - Draft slide-2 altText carries the same old sentence («شیفت بعد صبح با سه علامت سؤال شروع می‌کند») — replace with the new clause.

3. **S4 note — banned «نه X» contrast (data L812)**
   - Old: `تحویل شیفت یعنی تحویل کارهای ناتمام، نه خداحافظی.`
   - New: `در تحویل شیفت، کارهای نیمه‌تمام با وضعیت و مسئول بعدی به شیفت بعد سپرده می‌شوند.`

4. **S5 verdict — stop duplicating S7 rule (data L824)**
   - Old: `هر شیفت، کارها را با وضعیت و مسئول بعدی تحویل می‌دهد.`
   - New: `بین دو شیفت، هیچ‌کس صاحب کار نیمه‌تمام نبود.`

5. **S6 lead — logic + vague «منتظر کسی» (data L829)**

## 7. Top-5 must-fix list

1. **S8 meaning reversal (§4.1).** «نمی‌ماند» → «می‌ماند» in data L844
   *and* draft slide-8 altText. One character (نمی‌) currently tells
   every viewer — and every screen reader — that Morvariz loses the
   picture of the work. Blocks publication on its own.
2. **S4 inverted highlight (§6F).** Move `.bad` pink/red from the
   مکتوب column to the شفاهی column in `compareSlide` + zine CSS.
   Currently the correct handoff is visually flagged as the error.
3. **Slogan/statement duplication (§4.4, §4.8).** S5 verdict ≠ S7 rule;
   S10 quote ≠ S4 verdict. Three distinct sentences (replacements
   supplied) instead of one sentence read four times.
4. **Clock honesty (§6B).** Delete CR-015's central clock (collides
   with CR-003) and either delete S2's scene-clock or drive its hands
   from `۱۴:۵۵` (87.5° / 330°). A clock that disagrees with the time
   printed beside it is the fastest template tell in the episode.
5. **Void + orphan pass (§6C–H, §4.2/4.5/4.6).** `compact` anatomy for
   S5/S7/S8, natural-height compare columns on S4, question-slips on
   S6, 3-column rule grid on S7, manual breaks at S7 «با», S9 «را»,
   S10 «کار», plus the «شیفت شب صبح» logic fixes in S2/S6/caption.
   Individually small; together they are the difference between
   "designed dossier" and "template filled in".

## ep-16-cr-016-signature.md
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


## ep-17-cr-017-files.md
## 8. Top-5 must-fix list

1. **Stop printing the rule four times.** Keep «هر فایل تا به پرونده پیوست نشود، بخشی از کار نیست.» only on slide 7; replace slide 5's verdict (§4.5 #11) and slide 3 note n1 (§4.3 #5). This one change removes the episode's loudest AI tell.
2. **Fix the two clipped slides and the QA hole that hid them.** Slide 1: cover-title 132→118px, cover-art 392→344px, stamp/art-cap inside the frame (§4.1). Slide 10: ghost 236→118px at left:24px so «CASE ROOM» fits (§4.10). Then remove or narrow the cover/close `contentOverflow` exemption in `compose-case-room.cjs:905` — decorative pages are exactly where overflow does damage.
3. **Fix slide 4's wrong-side pink wash** (`.cmp-col.right` → `.cmp-col.left` for `.bad`, `zine-style:129`) and collapse the 60%-empty columns (`flex:0 0 auto`, min-height 560px, rows 27px/20px padding, ghost deleted) (§4.4). As rendered, the slide teaches the opposite of its verdict.
4. **Give ochre-on-cream text a darker token and raise the micro-type floor.** `#7A4E00` for all ochre *text* on paper (kickers, speaker labels, node/point numbers, ledger times, verdict) — slide 5's verdict becomes an ochre fill band with ink text. Raise footer 16→20px, timestamps 17→21px, pills 17→20px, fact rows 20→23px (§3 table). Half the episode's body text is currently illegible at phone size.
5. **End the vacant-centre rhythm and synonym drift.** Replace `margin-top:auto` pinning on slides 2/5/7/8 with fixed 48–72px gaps and slightly larger type (§§4.2, 4.5, 4.7, 4.8); adopt the canonical owner map (عکس رنگ ← گوشی تکنسین، اسکن ← پیام پذیرش، فرم ← لپ‌تاپ پذیرش) in slides 3/4/8 and the caption (§6). Fix the slide-2 clock hands (155°/60°) while there — it is a one-line CSS change and the scene's credibility depends on it.

*Blockers honest note:* none encountered reading the sources — all 10 JPGs, the data entry, and the draft were legible and complete. The two items I could not verify from content files are flagged rather than asserted: (a) whether Morvariz attachments truly bind to a case *version* (§6 finding 6 — verify against the product before keeping the stronger caption claim), and (b) contrast ratios are computed from the hex values in the templates, not measured from the JPEGs. No files besides this audit were modified; no validation or render was run, per the read-only constraint.

## ep-18-cr-018-finale.md
## Top-5 must-fix (in priority order)

1. **Slide 3 count integrity + red leak.** Expand steps/rows to the promised six (exact strings above), remove the hardcoded vermilion `missing` treatment, and seat the tape on the sheet. A finale that miscounts its own evidence undermines the series' forensic premise.
2. **Ochre-as-text contrast + phone floors (global).** Introduce `--acc-text:#7A4D0B` for all ochre text on light grounds and bump the rail/subtitle/description sizes specified per slide. At ≈2.1:1 and 16px, kickers, verdicts, and the synthetic-data disclaimer are invisible in-feed.
3. **Orphan breaks + clipped elements.** Slide 1 `هست` orphan and clipped stamp/caption; slide 9 `را` orphan; slide 10 `در` orphan. Apply the forced-break/size values above and re-render.
4. **Slide 4 highlight semantics + ghost deletion.** Remove pink/red from the good column, delete both cropped ghosts, un-stretch the columns. As rendered, the "correct" future-state is color-coded as an error.
5. **Save/share trigger rewiring (slides 7, 9, 10 + caption).** Untick the bench card's first box (blank printable), point slide 10's CTA explicitly at slide 9 (`اسلاید ۹ را ذخیره کن…`), promote slide 7's `این اسلاید را نگه دار`, and ship the revised caption (fixes `ده پرونده` and the unpointed CTA). The save asset exists; nothing currently tells the viewer to save *it*.

## Blockers / honest limits

- **Disclaimer append behaviour unverified:** `disclaimers.fa` exists in the draft, but the publish pipeline's handling of it was not in the files assigned to read. The revised caption includes the disclosure inline; the implementer must check `validate.mjs`/staging output and drop the inline sentence if it would duplicate.
- **No live re-render performed** (read-only assignment): proposed sizes/breaks (esp. slide 5 statement at 72px → 3 lines, slide 9 title at 58px, slide 1 title at 118px with forced break) are calculated from the zine CSS and must be verified with the renderer's overflow check (`compose-case-room.cjs --only=cr-018-finale`) and a full-size visual pass after implementation. The audit does not claim they were tested.
- **Slide 2 digit glyphs:** rendered `19:00` glyphs *appear* Latin in the JPEG despite Persian codepoints in the data. Whether this is a Lalezar glyph-substitution issue could not be confirmed from the image alone; flagged as "verify font fallback", not asserted as a proven font bug.
- Contrast ratios are computed from code hex values (WCAG relative luminance), not measured from JPEG pixels (grain overlay `mix-blend-mode` will shift values slightly; direction of every finding is unaffected).
- en/ar/de captions were read in the draft/data but only audited for the shared `ten dossiers` factual error; full multilingual copy review was out of scope for this assignment.


