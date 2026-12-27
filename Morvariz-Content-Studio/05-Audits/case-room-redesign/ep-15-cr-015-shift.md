# CR-015 — «تحویل شیفت» (cr-015-shift, Vol 3 ochre) — anti-slop redesign audit

Agent 15/20. Sources read in full: all 10 JPGs in
`Morvariz-Content-Studio/03-Processed-Assets/posts/fa/case-room/cr-015-shift/01.jpg..10.jpg`;
data entry `case-room-data-extra.cjs` lines 759–882 (id
`2026-12-29-case-room-015-shift`, motif `shift`, accent `#C8891B`);
draft `tools/social-studio/content/drafts/2026-12-29-case-room-015-shift.json`;
`.agents/skills/anti-slop-instagram/SKILL.md` and
`references/anti-slop-playbook.md`; renderer
`compose-case-room.cjs` (motifs `shift` L506–519, `clock` L340–355,
`.scene-clock` L118–121, slide builders L668–867) and
`case-room-zine-style.cjs` (Lalezar/Shabnam override layer).
Contrast ratios below were computed from the hex values in those files
(WCAG relative-luminance formula), not eyeballed.

**Severity scale:** 0 = no detectable template/AI feel · 1 = mild ·
2 = clear template repetition or wasted frame · 3 = severe (wrong
meaning, inverted semantics, unfinished-looking slide).

---

## 1. Overall verdict

**DO NOT PUBLISH AS-IS — redesign pass required. Concept is sound and
saveable; execution has one meaning-reversing typo, one semantic
inversion, and a carousel-wide habit of leaving 30–60% of every frame
empty.**

What genuinely works and should be kept:

- A specific, true moment instead of a greeting-card slogan: ۱۴:۵۵,
  three half-finished jobs on the bench, one waiting approval, and the
  tired day technician's «این یکی مانده برای فردا، فکر کنم» (S2).
  That quote is the most human line in the episode.
- Honest labelling everywhere: footer «دادهٔ نمایشی · سناریوی ساختگی»
  on all 10 slides, «برگهٔ نمایشی — بدون داده واقعی» on S3. No fake
  numbers, percentages, testimonials or clinical claims anywhere.
- Persian digits are consistent inside Persian text (۱۴:۵۵, page
  numbers ۱۰/۱…, case ۰۱۵); Latin appears only in isolated codes
  (`CR-015`, `EX-01`, `CASE ROOM`) with no observed bidi scrambling.
- ZWNJ joins are mostly correct and visible as real gaps:
  می‌شود، نمی‌ماند، نیمه‌تمام، علامت سؤال، این‌جا.
- Slide 9 bench card is a real save trigger (four checkable lines),
  and slide 10 names concrete recipients (تکنسین‌ها و سرشیفت).

Why it still reads as template/AI output at feed speed:

1. **S8 headline says the opposite of the caption.** Data L844:
   «…ولی تصویر کار این‌جا **نمی‌ماند**» — the picture of the work does
   NOT stay. The caption (L871) correctly says «سر جایش می‌ماند».
   The slide contradicts its own caption and inverts the product claim.
   The draft alt text for slide 8 repeats the error, so fixing data
   alone is not enough.
2. **S4 pink/red "bad" highlight sits on the good column.** Rows carry
   `bad: true` because the *oral* value (`a`) is bad, but the renderer
   applies `.bad` highlighting to the *right* («مکتوب») column, so the
   correct handoff is painted as the problem (pink `#F7D3C4`, red
   `#9E2A0E`). A reader's eye goes to the pink column as "wrong".
3. **Clock sameness ×3.** CR-003 already used motif `clock` (case-room-data.cjs
   L259, «سفارش ۱۷:۵۰»); CR-015's `shift` motif is the same centred
   clock circle (r 176 vs 196, hands to 12 and ~4) with arrows and two
   slips bolted on. Slide 2 then adds the renderer's universal
   `.scene-clock` — whose hands are hardcoded `rotate(118deg)` /
   `rotate(205deg)` for *every* episode and *every* scene time. At
   ۱۴:۵۵ the drawn clock reads roughly ۷:۲۰. Three clocks, one of them
   lying about the time printed 200px away.
4. **The void habit.** S3, S4, S5, S6, S7, S8 all push content to top
   and bottom (`margin-top:auto`) and leave the middle empty beige/
   black. S4's two columns are ~60% empty paper; S6's bottom ~45% is
   bare black. Identical top-and-bottom anatomy on consecutive slides
   is the single strongest "generated from one skeleton" signal.
5. **Slogan loop.** «شیفت عوض می‌شود، کار نباید گم شود» appears as S4
   verdict and S10 quote verbatim; S5 verdict and S7 rule statement are
   the *same sentence* two slides apart. By S10 the viewer has read the
   ending three times.
6. **Receiver terminology drift.** The person who receives the work is
   called, in story order: شیفت بعد (S2 lead), تکنسین شب (S2 dialogue),
   مسئول شیفت بعد (S3), شیفت جدید (S5 node 3), شیفت بعدی صبح (S6 lead),
   تکنسین جدید (S6 impact), شیفت شب (S8 rows), سرشیفت (S10, first
   appearance). Six labels for one role reads machine-assembled.
7. **Logic slip:** a ۱۴:۵۵ handoff to the night shift cannot "start in
   the morning" («شیفت بعد صبح…», «شیفت شب صبح…», «شیفت بعدی صبح…» in
   S2/S6/caption). Either the receiver is the next *morning* shift
   (then ۱۴:۵۵ and «تکنسین شب» are wrong) or the night shift (then
   «صبح» is wrong in three places).

---

## 2. AI-tell severity per slide

| Slide | Beat | Severity | One-line reason |
|---|---|---:|---|
| 01 | Cover | **2** | Short title leaves ~40% void; cover stamp clipped by footer; clock motif repeats CR-003; fact sheet duplicates eyebrow/footer. |
| 02 | Cold open | **2** | Universal scene-clock with wrong hands for ۱۴:۵۵; mid-frame ochre void; «شیفت بعد صبح» logic slip. |
| 03 | Evidence 1 | **3** | `visual:'none'` — evidence sheet is a bare text table; tape pieces float in empty space, attached to nothing; notes detached from sheet. |
| 04 | Comparison | **3** | Columns ~60% empty; `.bad` pink highlight inverted onto the good column; outline ghost words clipped at bottom edge. |
| 05 | Root-cause map | **2** | Statement-top / map-bottom / verdict-bottom anatomy identical to S7/S8; verdict duplicates S7 rule verbatim. |
| 06 | Cost poster | **2** | Headline word touches both frame edges (auto-fit overridden); orphan word «کرد»; bottom ~45% bare black; formula note «X = Y» is series boilerplate. |
| 07 | Rule | **3** | Rule statement repeats S5 verdict word-for-word; 3 points in a 2×2 grid leave a conspicuous empty quadrant; line ends on orphan «با». |
| 08 | Morvariz record | **3** | Headline typo reverses meaning («نمی‌ماند»); RECORD ghost clipped; ledger shoved to bottom under a void; ochre times at 19px fail contrast. |
| 09 | Bench card | **1** | Strongest slide. Mild tells only: first box pre-ticked (same in every episode), fake barcode, vertical «CUT HERE» text clipped off-canvas, title break after «را». |
| 10 | Closing | **2** | Quote is the 4th repetition of the slogan family; ~45% black void; CASE ROOM ghost clipped at both edges; brand name printed three times in the footer zone. |

Series mean: **2.2 / 3** — this episode is more template-visible than
its concept deserves.

---

## 3. Slide-by-slide findings

### S1 — Cover (01.jpg) · severity 2

- **Type.** «تحویل شیفت» in Lalezar at 132px (zine override) is fully
  legible, dots of ی/ش/ت unambiguous, and survives thumbnail size —
  the cover's one job works. Shabnam hook bar (28px, weight 500) sits
  on ochre `#C8891B` with ink text: contrast 5.99:1, passes.
- **Defect — clipped stamp.** The black cover-stamp pill
  («پروندهٔ ۰۱۵ · دفتر سوم») is cut in half by the bottom rail:
  `.cover-stamp{bottom:-14px}` inside `.z-cover .content{overflow:hidden}`.
  It renders as a black smudge bleeding into the footer line.
- **Defect — orphan break.** Hook wraps as «…از یاد رفت؛ نه کسی تحویل /
  گرفت، نه کسی یادداشت گذاشت.» — the compound verb تحویل گرفت is
  split across lines. Break must fall after «رفت؛».
- **Void.** A two-word title + hook occupy the top third; the cover
  bottom (art + fact sheet) hugs the footer; the middle ~35% is empty
  newsprint with only the ۰۱۵ ghost (opacity .13, rotated −7°) barely
  visible behind the fact sheet — decoration that carries nothing
  (deletion test: remove it, lose nothing).
- **Motif.** `shift` clock at 392px bottom-right. At feed-thumbnail
  size (~60px on screen) it reads as "a clock" — identical read to
  CR-003's cover. The two side slips and rotation arrows are lost at
  that size, so the differentiation the motif was presumably designed
  for does not survive the only size that matters for a cover.
- **Fact sheet** (ژانر / سندها / وضعیت / سری) repeats information
  already in the eyebrow, stamp and footer. Four rows of metadata
  compete with the hook for the little attention a cover gets.
  «سند مصور · دادهٔ نمایشی» microtext (16px) overlaps the motif's
  lower slip and is half-obscured.
- **Contrast.** Eyebrow «تحویل کار بین شیفت‌ها · پروندهٔ ۰۱۵» in ochre
  on newsprint `#F3EBDD` = **2.52:1** — fails WCAG AA for large text
  (3.0) and normal text (4.5) at 24px. On a phone in daylight this is
  the first thing to wash out. (Kicker class, same value, used on
  S3/S5/S7 kickers too.)
- **Thumbnail verdict:** title ✓, ochre hook bar shape ✓, hook words ✗
  (28px at 1080 ≈ 5px at grid-thumbnail width), clock ✓-but-generic.
  Hook score 5/10: the specific promise («سه کار… از یاد رفت») is in
  the part nobody can read at thumbnail size.

### S2 — Cold open, ۱۴:۵۵ (02.jpg) · severity 2

- **Type.** «۱۴:۵۵» in Lalezar 214px: Persian digits render correctly
  (۴ angular, ۵ looped — both distinguishable), colon dots large and
  clear. Legible. Shabnam lead card 30px/1.85 is the most readable
  body text in the episode.
- **Defect — lying clock.** `.scene-clock` hands are CSS-fixed for all
  episodes (118° / 205°). For 14:55 the hour hand should sit at
  87.5° (just before 3) and the minute hand at 330° (on 11). The
  drawn clock shows neither. Anyone who glances at both the numerals
  and the clock catches the template instantly.
- **Defect — logic.** Lead ends «شیفت بعد صبح با سه علامت سؤال شروع
  می‌کند» while the dialogue below is with «تکنسین شب» and the scene
  time is ۱۴:۵۵. Night shift does not start in the morning.
- **Defect — count ambiguity.** «سه کار روی میز نیمه‌کاره است و یک کار
  منتظر تأیید» reads as 3 + 1 = 4 jobs; S3/S4 then talk about
  half-finished jobs in the singular/plural without ever settling
  whether the approval job is one of the three. The bench card (S9)
  says «کارهای منتظر تأیید» (plural). The demo case's own inventory
  is never consistent.
- **Void.** Lead card ends ~42% down the frame; dialogue strips are
  pinned to the bottom. ~30% bare ochre between them.
- **Dialogue strips** are staggered (margin-right 0/36/72px) — the
  same stagger in every episode. Speaker labels: ochre `#C8891B` on
  cream `#FBF5EA` = **2.74:1** at 20px — fails AA normal text. The
  third strip's black ground makes its ochre label pass (~6.1:1);
  the first two do not.
- **Good:** ZWNJ in می‌رود / نیمه‌کاره / گفته می‌شود correct;
  «فکر کنم» is natural spoken Persian, specific to a tired person at
  shift end — keep verbatim everywhere it appears.

### S3 — Evidence 1, «سه کار، یک جملهٔ مبهم» (03.jpg) · severity 3

- **Defect — no evidence visual.** Data sets `visual:'none'`, so the
  "evidence sheet" is four text rows and nothing else. Every other
  episode family member gets a diagram (steps, scan, shades, stock
  barcode…); here the sheet is a table floating in a void, with the
  two tape pieces (`.tape` at right:110px/top:52px and left:90px/
  top:66px of the *wrap*) stuck to empty newsprint far above the
  sheet. Detached tape is pure decoration — the clearest "collage
  template applied regardless of content" tell in the episode.
- **Void.** Sheet occupies the middle band; top ~28% and bottom ~30%
  are empty. The two black note cards sit at top-right and
  bottom-left corners, visually unconnected to the rows they comment
  on (n1 «تقریباً یک وضعیت دارند» وضعیت نیست refers to a quote from
  S2, not to anything on this sheet).
- **Repetition inside the sheet.** Stamp pill says «شفاهی» and row 2
  value is also «شفاهی». Rows 1/3/4 are three paraphrases of "not
  written down" (بدون وضعیت مشخص / نامشخص / در حافظهٔ نفر قبل) — only
  row 4 (مهلت) names a concrete place. Per playbook C3/stranger test:
  this table could be pasted into CR-013 or CR-014 unchanged.
- **Type.** Lalezar title 58px excellent. Rows Shabnam 23px → ~7.7px
  at a 360px-wide phone: readable only on zoom. Subtitle 20px grey
  `#645B4F` on cream = 6.14:1 passes contrast, fails size comfort.
- **Punctuation:** «تقریباً یک وضعیت دارند» guillemets render in
  correct RTL order. «حافظهٔ» hamza visible. No join defects.

### S4 — Comparison (04.jpg) · severity 3

- **Defect — inverted highlight (semantic).** As noted in §1: pink
  `#F7D3C4` fill + `#9E2A0E` text (contrast 5.40:1, so it is *very*
  visible) is applied to the مکتوب/«صف کار با وضعیت» column because
  renderer keys `bad` off the left column's values. The eye reads
  pink = problem = on the good side. This is worse than a typo: it
  teaches the opposite lesson for the two seconds a viewer spends here.
- **Defect — empty columns.** `.cmp-grid{flex:1}` stretches both
  columns to full height; content (head + 4 rows) fills the top
  third. The bottom 60% of each column is blank paper with the
  outlined ghost words («شلوغی» / «مکتوب», Lalezar 190px stroke-only)
  clipped by the column bottoms. Looks unfinished, not minimal.
- **Banned structure.** Note under the verdict: «تحویل شیفت یعنی
  تحویل کارهای ناتمام، نه خداحافظی.» — the «نه X»/not-X-but-Y stock
  contrast the playbook (§5, §5b) explicitly bans, and it recurs in
  the caption and in S8's footer («…انجام می‌شود، نه از روی حافظه»).
  Three instances of one banned rhetorical move in 10 slides.
- **Type.** Column heads Lalezar 43px good; row labels 19px grey
  `#645B4F` (≈6.4px on phone) are the smallest meaningful text in the
  episode; values 22px bold Shabnam acceptable.
- **≠ medallion** (ochre circle, dashed thread) is series furniture;
  fine, but in this episode it is the only element in the middle 60%
  of the frame.

### S5 — Root-cause map (05.jpg) · severity 2

- Statement in Lalezar 64px, two clean lines, hamza/dots clear. Then
  ~35% void before the node row pinned to the bottom
  (`.root-map{margin-top:auto}`).
- Nodes read correctly right→left (۰۱ کار نیمه‌تمام → ۰۴ تأخیر و
  دوباره‌کاری), arrows point left, broken node 02 ochre ground with
  ink text (6.0:1) — the one moment of real visual hierarchy.
- Node numbers ۰۱–۰۴: Shabnam 17px ochre on cream = 2.74:1, ~5.7px on
  phone. Decorative at that size; either enlarge/darken or delete.
- Verdict duplicates S7's rule statement verbatim (see §1.5). A viewer
  swiping S5→S6→S7 meets the same sentence twice in three slides;
  deletion test on S7's headline fails.
- Break-band text is good, specific Persian: «بین کار نیمه‌تمام و
  شیفت بعدی، هیچ وضعیتی ثبت نشد.» — note it also uses «شیفت بعدی»,
  adding to the terminology drift.

### S6 — Cost poster, «صبح گم‌شده» (06.jpg) · severity 2

- **Headline overflow risk.** Zine CSS forces `.cost-word` to 236px
  with `!important`; the JS auto-fit in `costSlide`
  (`940/(visible·0.44)`, capped 232) is effectively defeated for
  two-word shouts. «صبح گم‌شده» touches both frame edges; the leftmost
  stroke of گم‌شده sits at x≈0. On a re-render with any font metric
  drift this clips. Ochre on ink-black = 6.12:1 — contrast is fine;
  geometry is not.
- **Orphan word.** Third impact wraps as «تکنسین جدید دوباره همه‌چیز را چک /
  کرد» — «کرد» alone on line 2, right-aligned, dangling. Classic
  generated-layout tell; must be fixed by copy length or width.
- **Void.** Bottom ~45% of the black frame is empty; the
  equation-note «تحویل ناقص = صبح تلف‌شده» is pinned to the footer.
  `.halftone` that might have textured this area is `display:none`
  in the zine layer. Same «W = X» formula note as every episode
  (توقف دستگاه = …, قیمت بدون سند = …) — series boilerplate.
- **Terminology:** impact 3 says «تکنسین جدید» — a new hire is a
  different problem (CR-013's whole premise) from the night-shift
  technician. Lead says «شیفت بعدی صبح» (logic slip, §1.7) and
  «منتظر کسی» where «منتظر تأیید» is the specific, already-established
  fact. The vaguer wording is also the less natural one.
- Body type (lead 31px cream on black, 15.6:1; impacts 25px ink on
  cream) is phone-safe.

### S7 — Rule (07.jpg) · severity 3

- **Verbatim repeat of S5 verdict** as the rule statement — see §1.5.
- **Orphan preposition.** Line 1 ends «…کارها را با» and line 2 begins
  «وضعیت…» — the phrase «با وضعیت» is split. At 106px Lalezar this is
  impossible to miss.
- **Grid hole.** Three points in `.rule-points` 2-column grid: ۰۱ صف
  (top-right), ۰۲ وضعیت (top-left), ۰۳ مسئول (bottom-right), and an
  empty bottom-left quadrant the size of a point block. The eye keeps
  returning to the hole. Void above the grid (~30%) compounds it.
- Point 02 body wraps with orphan «متوقف.» alone on line 2.
- Numerals ۰۱–۰۳ ochre Lalezar 34px on newsprint: 2.52:1 — large-size
  text needs 3.0; fails even that bar.
- Footer «این اسلاید را نگه دار» is generic save-bait; S9 already does
  the saving job concretely.

### S8 — Morvariz record (08.jpg) · severity 3

- **Critical copy error.** Headline (data L844, rendered ✓):
  «صف کار و وضعیت هر مرحله مشترک است؛ شیفت عوض می‌شود ولی تصویر کار
  این‌جا **نمی‌ماند**.» The negation reverses the claim. Caption L871
  says the opposite («سر جایش می‌ماند»). Draft alt text for slide 8
  repeats the wrong sentence, so screen-reader users get the inverted
  claim too. This alone blocks publication.
- Ledger rows are specific-ish (منتظر فایل، منتظر تأیید) but row 2's
  «کار دوم» has no antecedent — the viewer was never told there is a
  numbered set of jobs. Tag pills (متوقف / وضعیت / تحویل / ادامه) are
  not parallel: «وضعیت» as a tag for a status change is a tautology,
  «ادامه» is a verb among nouns.
- **Type/contrast.** Row times Shabnam bold 19px ochre on cream =
  2.74:1, ≈6.3px on phone — the timestamps, which are the ledger's
  credibility anchor, are the least legible text on the slide. Who
  column 22px, text 22px: borderline.
- RECORD ghost (Lalezar 190px, stroke-only, opacity .28) is clipped
  at the left edge and sits behind the ledger's top rows — every
  episode has this ghost; here it also collides with the ledger box.
- Anatomy (statement top, ledger pinned bottom, footer under it)
  repeats S5 exactly, two slides after S7 repeated S5's words. Three
  consecutive "headline top / content bottom / void middle" slides.
- Footer uses the banned contrast again: «تحویل شیفت از روی صف انجام
  می‌شود، نه از روی حافظه.»

### S9 — Bench card (09.jpg) · severity 1

- Best slide in the episode: cream card on ochre, Shabnam 28px items,
  real checkboxes, tape + punch holes. This is the save trigger and
  it earns it. Items at 28px ≈ 9.3px on a 360px phone — the episode's
  only comfortably readable body block besides S2's lead.
- Mild tells: first box pre-ticked with an ochre ✓ (identical in all
  18 episodes — a pre-checked box on a to-do card the reader hasn't
  acted on yet); fake barcode bottom-right (decorative, carries no
  data — deletion test fails); vertical «CUT HERE · SAVE THIS CARD ·
  CR-015» side text positioned `right:-34px` rotated −90° is clipped
  off-canvas and invisible in the render.
- Title break: «قبل از ترک شیفت، این چهار خط را / کامل کن.» — line 1
  ends on «را». Same orphan-object pattern as S7's «با».
- Item 2 uses the «نه» fragment again: «وضعیت هر کار دقیق است، نه
  «تقریباً»». Item phrasing mixes declarative states (دیده می‌شود /
  معلوم است / نشده‌اند) under an imperative title — acceptable for a
  checklist, but «فراموش نشده‌اند» requires the reader to verify a
  negative, which is the one thing a bench card shouldn't ask.
- Card content duplicates S7's three points + S4's right column.
  For a saveable artifact that duplication is defensible (the card is
  meant to stand alone, printed) — but then S7 must not *also* be a
  near-verbatim restatement (see S5 fix).

### S10 — Closing (10.jpg) · severity 2

- Quote Lalezar 92px cream on black (15.6:1) — legible, dots clear.
  Break splits subject from verb: «شیفت عوض می‌شود، کار / نباید گم
  شود.» and the quote is the S4 verdict verbatim (4th slogan-family
  repetition counting S5/S7).
- CTA Shabnam 28px: «این را برای تکنسین‌ها و سرشیفت بفرست.» — concrete
  named recipients, a real share trigger. Keep. (سرشیفت appears only
  here, though; introducing the role in the CTA is fine, but the
  caption should reuse it — see §5.)
- ~45% mid-frame void. CASE ROOM ghost at 236px is clipped on both
  sides (M cut at right edge) — reads as overflow error rather than
  intentional bleed because the footer brand line then repeats
  «CASE ROOM» twice more («CASE ROOM / اتاق پرونده · ۰۱۵» + ghost).
  Three brandings in 150px is noise.
- Next-episode teaser «پروندهٔ بعدی: امضای پایین فرم» in ochre
  Lalezar 39px on black (6.12:1) — legible, good series mechanics.

### Cross-cutting type findings

| Element | Current | Phone reality (360px wide) | Verdict |
|---|---|---|---|
| Lalezar headlines 58–236px | Sizes in zine CSS | Dots/diacritics (ی، ش، ت، ؤ in پروندهٔ/جملهٔ) remain distinct down to ~43px nominal | **Pass** at display sizes; keep Lalezar for headlines only |
| Shabnam lead/dead text 30–31px (S2, S6) | 30px | ≈10px effective | Pass |
| Shabnam rows 22–25px (S3/S4/S6/S8) | 22–25px | 7.3–8.3px | Borderline — zoom-to-read |
| Shabnam labels/meta 16–20px (footer 16, pills 17, times 19, sheet rows 20) | 16–20px | 5.3–6.7px | **Fail** for anything meant to be read (doc footer disclaimer acceptable as meta, but say so consciously) |
| Ochre text on cream/newsprint | `#C8891B` on `#FBF5EA`/`#F3EBDD` | 2.74 / 2.52 : 1 | **Fail AA** at every size used (kickers, times, numerals, speaker labels) |
| Ochre fills with ink text | `#1B1712` on `#C8891B` | 5.99 : 1 | Pass |
| Ochre headlines on black | `#C8891B` on `#171512` | 6.12 : 1 | Pass |
| Ink on newsprint / cream on black | — | 15.09 / 15.64 : 1 | Pass |

ZWNJ audit: no broken joins found inside words on any slide. The
failures are all manual-break problems (compound verbs and
prepositions split across lines), listed per slide above. Persian
digits: correct everywhere in Persian strings. Latin codes isolated
and correctly ordered (`CR-015 · EX-01` pill renders LTR correctly).

---

## 4. Exact Persian replacement strings (old → new)

Apply in `case-room-data-extra.cjs` CR-015 entry **and**, where noted,
in the draft JSON (alt texts are stored there separately and will not
regenerate from data alone).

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
   - Old: `شیفت بعدی صبح با کارهایی شروع می‌کند که نمی‌داند کدام‌شان فوری است و کدام‌شان منتظر کسی.`
   - New: `شیفت شب با کارهایی شروع می‌کند که معلوم نیست کدام فوری است و کدام منتظر تأیید مانده است.`
   - Draft slide-6 altText («شیفت بعدی صبح با کارهایی شروع می‌کند که…») carries the old sentence — replace likewise.

6. **S6 impact 3 — receiver name + orphan word (data L830)**
   - Old: `تکنسین جدید دوباره همه‌چیز را چک کرد`
   - New: `تکنسین شب همه‌چیز را از اول چک کرد`

7. **S8 footer — banned contrast (data L851)**
   - Old: `تحویل شیفت از روی صف انجام می‌شود، نه از روی حافظه.`
   - New: `صف مشترک است؛ حافظهٔ نفر قبلی لازم نیست.`

8. **S10 quote — stop repeating S4 verdict (data L865)**
   - Old: `شیفت عوض می‌شود، کار نباید گم شود.`
   - New: `شیفت عوض می‌شود؛ صاحبِ کارِ نیمه‌تمام عوض نمی‌شود.`
   - (S4 verdict keeps the original slogan as its single canonical use.)

9. **S1 coverHook — shorter, no split compound verb (data L769)**
   - Old: `شیفت که عوض شد، سه کار نیمه‌تمام از یاد رفت؛ نه کسی تحویل گرفت، نه کسی یادداشت گذاشت.`
   - New: `شیفت که عوض شد، سه کار نیمه‌تمام از یاد رفت؛ هیچ‌کس تحویل نگرفت و هیچ یادداشتی نماند.`

10. **S3 evidence row 2 — value duplicates the «شفاهی» stamp (data L790)**
    - Old: `{ k: 'قدم بعدی', v: 'شفاهی' }`
    - New: `{ k: 'قدم بعدی', v: 'فقط در حرف‌های دمِ رفتن گفته شده' }`

11. **S8 ledger row 2 — dangling «کار دوم» (data L847)**
    - Old: `کار دوم به «منتظر تأیید» رفت`
    - New: `یکی از سه کار به «منتظر تأیید» رفت`
    - Tag pills (data L846–849) — non-parallel labels:
      - Old tags: `متوقف` / `وضعیت` / `تحویل` / `ادامه`
      - New tags: `متوقف` / `منتظر تأیید` / `تحویل` / `قدم بعدی`

12. **Genre eyebrow — currently echoes the title word-for-word (data L767)**
    - Old: `تحویل کار بین شیفت‌ها`
    - New: `کارهای نیمه‌تمام بین دو شیفت`
    - (Feeds eyebrow + cover fact-sheet genre row; keeps title «تحویل شیفت» as the phrase's first appearance.)

13. **S9 bench item 2 — fragment + negative to verify (data L858)**
    - Old: `وضعیت هر کار دقیق است، نه «تقریباً»`
    - New: `وضعیت هر کار دقیق نوشته شده، بدون «تقریباً»`
    - Item 4 for story-count consistency (demo case has exactly one approval job):
      - Old: `کارهای منتظر تأیید فراموش نشده‌اند`
      - New: `کار منتظر تأیید فراموش نشده است`

### Terminology unification (receiver = «شیفت شب» in story beats)

- S5 node 3 label (data L820): Old `شیفت جدید` → New `شیفت شب`
- Keep «شیفت بعد» only in reusable rule/bench copy (S7 point 3, S9 item 3), where it reads as a generic template — that split is intentional and should be stated in data comments when edited.
- «نیمه‌کاره» and «ناتمام» appear once each (S2 lead, caption); unified to «نیمه‌تمام» by replacements 2/3 above.

---

## 5. Caption audit (fa)

Current fa caption (data L871 = draft `texts.fa.text`, verified identical):

> ساعت ۱۴:۵۵، شیفت روز می‌رود. سه کار نیمه‌کاره روی میز است و یکی هم منتظر تأیید. تکنسین روز خسته است و فقط می‌گوید «این یکی مانده برای فردا، فکر کنم». شیفت شب صبح با سه علامت سؤال شروع می‌کند و نمی‌داند کدام کار فوری است.
>
> تحویل شیفت یعنی تحویل کارهای ناتمام، نه خداحافظی. اگر هر کار روی صف واحد وضعیت، مسئول بعدی و قدم بعدی نداشته باشد، کارها با عوض شدن آدم‌ها گم می‌شوند و کار منتظر تأیید سرد می‌شود.
>
> در Morvariz صف و وضعیت کارها مشترک است؛ شیفت عوض می‌شود اما تصویر کار سر جایش می‌ماند.
>
> اسلایدها را ببین و کارت میز آخر را ذخیره کن.

Findings:

- **Hook (line 1):** Specific time + quote = good concrete opener, passes C1. But it contains the «شیفت شب صبح» contradiction and the 3+1 count ambiguity, and «نیمه‌کاره». Three fixes in the first sentence.
- **Paragraph 2 repeats the slides instead of expanding them** (playbook §4/§7): sentence 1 is S4's note verbatim (banned structure included); sentence 2 restates S7's rule. The caption adds no fact the slides don't already carry — deletion test: cut para 2, lose nothing except the banned line itself.
- **Paragraph 3 is the best paragraph** — and it contradicts S8's printed headline (§1.1). Once S8 is fixed, caption and slide agree.
- **CTA mislabels the save target:** «کارت میز آخر» — the bench card is slide 9 of 10, not the last slide. A saver hunting the final slide will miss it. Also wastes the concrete recipient already on S10 (سرشیفت).
- **Hashtags:** 3 tags, within house style ✓. `#مدیریت_تولید` is generic enough to belong to any lab-software page (C3 failure); `#تحویل_شیفت` names this episode's actual subject.
- No emoji, no markdown, no hashtag wall, Persian digits correct — structural slop-audit surface is clean. The problems are editorial, not formatting.
- en/ar/de captions mirror the fa flaws (night shift starting in the morning, the not-X sentence, "bench card at the end"). Main agent must mirror every fix below into all four locales; do not ship fa-only corrections.

### Revised fa caption (drop-in)

> ساعت ۱۴:۵۵ است و تکنسین روز دارد می‌رود. روی میز سه کار نیمه‌تمام مانده و یکی از همان سه‌تا منتظر تأیید است. او خسته است و فقط می‌گوید: «این یکی مانده برای فردا، فکر کنم». تکنسین شب می‌آید و نمی‌داند کدام کار فوری است.
>
> در تحویل شیفت، کارهای نیمه‌تمام باید با وضعیت و مسئول بعدی به نفر بعدی سپرده شوند. اگر وضعیت و قدم بعدی فقط در حرف‌های دمِ رفتن گفته شود، کار با حدس شروع می‌شود و کارِ منتظر تأیید همان‌جا می‌ماند.
>
> در Morvariz صف کار و وضعیت هر مرحله روی همان پرونده می‌ماند تا شیفت بعدی از روی صف بخواند؛ حافظهٔ نفر قبلی لازم نیست.
>
> کارت میزِ اسلاید ۹ را ذخیره کن و برای سرشیفت بفرست.

Hashtags (fa): `#Morvariz` `#اتاق_پرونده` `#تحویل_شیفت`
(Deliberately two actions in the last line: save the named slide for
yourself, forward to the named role — both targets are concrete,
which is what the playbook's "one natural action" rule is trying to
protect. If strict one-action is preferred, cut «و برای سرشیفت بفرست».)

---

## 6. Exact implementable design changes

Ordered by component. Values are drop-in for
`case-room-zine-style.cjs` / `compose-case-room.cjs` unless marked
per-episode (data file). Nothing here requires new fonts.

### A. Colour — ochre text on paper (affects S1, S3, S5, S7, S8, S9)

- Vol 3 text ochre is currently `#C8891B` = 2.52:1 on `#F3EBDD`,
  2.74:1 on `#FBF5EA`. Introduce a text-grade ochre for Vol 3 only:
  **`#8A5A0E`** (5.00:1 on newsprint, 5.45:1 on cream — passes AA).
- Apply `#8A5A0E` to: `.kicker` on `.z-paper`, `.case-tag b`,
  `.rnode .n`, `.rule-point .num`, `.mv-row .t`, `.qstrip .who`
  (S2 dialogue labels), `.bench-item:first-child .box:after` tick.
- Keep `#C8891B` unchanged for fills, borders, shadows, and all
  ochre-on-black display type (S6 word, S10 teaser) — those pass.

### B. Motif — kill the third clock (S1 cover, S2)

- CR-003 already owns the centred-clock read. Replace motif `shift`
  geometry: delete the central clock circle (keep the two rotated
  slips at L517–518 verbatim as the hero), enlarge slips to
  ~300×170 viewBox units, add three empty checkbox squares on the
  left (روز) slip and the same three ticked on the شب slip, one
  horizontal arrow between them at y≈300. New motif name `baton`.
  At thumbnail size "two slips, boxes ticked" differentiates from
  CR-003's "clock face" immediately.
- S2 `.scene-clock`: either remove it on this episode (preferred —
  motif already carries time) or compute hands from `scene.time`:
  parse Persian digits, `hourDeg = ((h%12)+m/60)*30`,
  `minDeg = m*6`, set as inline `style="--h:...deg;--m:...deg"` and
  rewrite the two `i` rules to use the variables. Hardcoded
  118°/205° must not survive for any episode (all 18 scene clocks
  currently lie about their printed times).

### C. Cover (S1)

- `.cover-stamp`: `bottom:-14px` → `bottom:6px; left:18px`
  (inside the fact sheet's padding box); add
  `.cover-facts{padding-bottom:26px}` so the pill clears the rail.
- Hook manual break: renderer splits `coverHook` on `؛` → `<br>`
  for this episode's string (replacement 9 above puts the break
  after «از یاد رفت؛»).
- Short-title compensation: when `coverTitle` ≤ 12 chars, add class
  `cover--short`: `.cover--short .cover-art{width:470px;height:470px}`
  and `.cover--short .cover-title{font-size:150px}`. Fills the void
  with the two elements a thumbnail actually reads (title + motif),
  instead of new decoration.
- Delete the ۰۱۵ ghost on `cover--short` (opacity .13 buys nothing).

### D. Scene (S2)

- `.scene-lines`: `margin-top:auto` → `margin-top:28px` for
  `cover--short`-class episodes; enlarge
  `.scene-lead{font-size:34px}` and `.qstrip{font-size:29px;
  padding:16px 22px 14px}` (Vol-independent bump; both pass phone
  readability with headroom). Void drops from ~30% to <10%.

### E. Evidence (S3)

- Data: `visual:'none'` → new renderer branch `handoffslips`:
  three slip rows reusing `.mini-order`
  styling — `کار ۱ — وضعیت: —`, `کار ۲ — قدم بعدی: —`,
  `کار ۳ — مسئول: —` with empty dashed boxes. Gives the sheet the
  visual every sibling episode has and concretises "three jobs".
- Tape: position relative to `.ev-sheet`, not `.ev-wrap`
  (`top:-16px` on the sheet, one piece only). Remove the second tape
  when the sheet is the evidence.
- Notes: anchor `.ev-note.n1{top:12%}` / `.n2{bottom:10%}` of the
  sheet container instead of fixed wrap offsets, so they track the
  sheet at any height.

### F. Compare (S4)

- **Semantic fix (renderer):** in `compareSlide`, apply `bad` class
  to the *left* (oral) column rows when `r.bad` — i.e. move the
  conditional from the right-column map to the left-column map —
  and change zine CSS `.cmp-col.right .cmp-row.bad` →
  `.cmp-col.left .cmp-row.bad`. Pink/red then marks the problem side
  in all 18 episodes (verify no episode depends on current inversion).
- **Void:** `.cmp-grid{flex:1}` → `flex:0 1 auto`;
  `.cmp-row{padding:20px 0}`; `.cmp-bot{margin-top:34px}`.
  Columns become ~560px tall instead of ~900px.
- Ghost words: `font-size:190px` → `130px`, `bottom:-36px` →
  `bottom:6px`, stroke opacity .16 → .10. No clipping, no competing
  with rows.

### G. Root / Rule / Morvariz anatomy (S5, S7, S8 stagger)

- Add per-episode class `compact` (set when statement ≤ 2 rendered
  lines): `.root .root-map{margin-top:52px}`,
  `.rule .rule-points{margin-top:44px}`,
  `.mv .mv-ledger{margin-top:48px}`. Replaces `margin-top:auto`
  pinning; content starts under the headline instead of hugging the
  footer across a void.
- S7 grid: when `points.length === 3`, renderer uses
  `.rule-points--3{grid-template-columns:repeat(3,1fr)}` (each
  ~300px; body 23px wraps to ≤3 lines). Kills the empty quadrant.
- Manual line breaks via data `\n` → `<br>` in renderer for
  `rule.statement`, `root.verdict`, `close.quote`, `bench.title`:
  - S7: `هر شیفت، کارها را با وضعیت\nو مسئول بعدی تحویل می‌دهد.` at
    reduced `.rule-statement{font-size:96px}` (from 106px) under
    `.compact`.
  - S10 (new quote): `شیفت عوض می‌شود؛\nصاحبِ کارِ نیمه‌تمام عوض نمی‌شود.`
  - S9: `قبل از ترک شیفت، این چهار خط را\nکامل کن.` at
    `.bench-title{font-size:58px}` (from 64px).
- S5 broken-node ✕: enlarge to 34px Lalezar ink-on-ochre chip
  (currently a 26px ochre glyph on cream, ~2.5:1, sitting on the node
  border). Sits on ochre node edge — use `#1A1713` text on `#C8891B`
  chip (6.0:1).

### H. Cost (S6)

- Restore auto-fit: delete `font-size:236px !important` from zine
  `.cost-word`; renderer cap 232 → **176px max**, factor 0.44 →
  0.50. «صبح گم‌شده» (8 visible chars) computes to
  940/(8·0.50)=235 → capped 176px, leaving ≥60px margins both sides.
- `.cost-note{margin-top:auto}` → `margin-top:36px` under `.compact`;
  add the three question-slips strip (same geometry as §E slips,
  rotated −2°/+1°/−3°, text: `اولویت؟` / `منتظر تأیید؟` / `مسئول؟`)
  between impacts card and note. Fills the black void with the
  episode's three unknowns — content, not texture.
- Impact 3 copy shortened by replacement 6 (≤34 chars) plus
  `.cost-impacts` width 0.95fr → 1.0fr removes the orphan «کرد».

### I. Morvariz ledger (S8)

- `.mv-row .t{font-size:21px; color:#8A5A0E}` (was 19px `#C8891B`):
  timestamps become AA-passing and ~7px on phone. `.mv-row .txt`
  22 → 24px; `.mv-row .who` 22 → 24px.
- `.mv-ghost`: 190px → 150px, `opacity:.28` → `.14`,
  `bottom:320px` → `bottom:430px` (fully behind headline zone, clear
  of the ledger box, no left-edge clip: add `left:24px`).

### J. Bench card (S9)

- Pre-ticked first box: remove the `:first-child .box:after` tick
  **for this episode** (or all 18 — a reader's checklist should start
  empty; the tick is a series tell). Keep ochre box borders.
- `.bench-side`: `right:-34px` → `right:14px` with
  `writing-mode:vertical-rl` so «CUT HERE · SAVE THIS CARD · CR-015»
  actually renders on the ochre ground (ink `#1B1712` at .75 opacity
  = readable against ochre).
- Delete fake barcode `.bench-foot .bar` on this episode; replace
  with the concrete text `قبل از ترک شیفت` in Shabnam 19px (the
  card's use-moment, currently only in the title).

### K. Closing (S10)

- `.close-ghost`: 236px → **150px**, `left:-18px` → `left:36px`,
  `opacity:.42` → `.30` — «CASE ROOM» fully on-canvas at 150px
  Lalezar Latin (~1050px wide ✓).
- Remove one footer branding: `.close-brand` keeps `اتاق پرونده · ۰۱۵`
  line; delete the duplicated Latin «CASE ROOM» above it when the
  ghost is present.
- `.close-quote` manual break per §G; `.close-cta` unchanged.

### L. Global floors (zine layer, all episodes)

- `.rail-bottom` 16px → 18px (disclaimer is meta text; 18px is the
  honest floor, still microprint — accepted consciously, not by drift).
- `.ev-rows .r` 23 → 26px; `.cmp-row` 22 → 25px, `.cmp-row .k`
  19 → 21px; `.fact-sheet .row` 20 → 22px; `.art-index` 15 → 17px.
  Every value above is a one-line CSS change in
  `case-room-zine-style.cjs`; none alters episode geometry.

---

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

Honourable mention (fix with #5, cheap): ochre-on-paper text →
`#8A5A0E` (§6A, computed 5.00:1 vs current 2.52:1); cover-stamp
clip (§6C); S2 speaker-label contrast (§6A covers it).

---

## 8. What not to change

- Lalezar for display / Shabnam for body pairing, newsprint palette,
  10-slide rhythm, and Vol 3 ochre identity — all working; the audit's
  complaint is repetition *within* that system, not the system.
- The «فکر کنم» quote, the ۱۴:۵۵ scene, the three-jobs inventory
  (once the count sentence is fixed), and S9's four checklist items
  (wording fixes in §4.13 aside) — these are the episode's specific,
  non-interchangeable content.
- Disclaimer footer on every slide and «برگهٔ نمایشی» labelling —
  honest and required; only its size floor changes (§6L).

## 9. Blockers / honesty notes

- No blocker encountered: all 10 JPGs, the data entry, and the draft
  were present and readable; draft fa caption matches data caption
  verbatim (verified).
- Contrast ratios in §3/§6 were computed programmatically from the
  hex values in the zine stylesheet (node one-liner, WCAG luminance
  formula) — quoted to two decimals from that computation.
- Clock-angle claim (§1.3) is from reading the `.scene-clock` CSS
  (fixed 118°/205°) against the printed ۱۴:۵۵; the *rendered* hand
  positions in 02.jpg are consistent with those constants.
- Suggested CSS class names (`compact`, `cover--short`, `baton`,
  `handoffslips`) are proposals for the integrating agent; the
  numeric values are the spec, the names are free.
- Out of scope per assignment: en/ar/de copy rewrites (flagged in §5
  for mirroring), any edit to renderer/data/draft/images. This file
  is the only write.
