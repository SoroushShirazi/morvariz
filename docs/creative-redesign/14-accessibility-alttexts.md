# MORVARIZ CASE ROOM — Accessibility Audit: Alt Texts (Agent 17)

**Scope.** All 180 per-slide Persian alt texts in `tools/social-studio/content/drafts/*case-room*.json`
(`assets[].altText`, 18 episodes × 10 slides) and the 72 post-level summary alts (`texts.{fa,en,ar,de}.altText`).
Cross-checked against the rendered Persian slides in
`Morvariz-Content-Studio/03-Processed-Assets/posts/fa/case-room/` and the structured slide data in
`Morvariz-Content-Studio/00-Brand-System/templates/case-room-data.cjs` (the data the renderer draws from —
used only to test *which visible fields each alt omits*, never as a substitute for looking).

**Visual sampling (read tool, full-size).** All 18 covers (slide 01) in every volume; every position of
CR-001 (slides 01–10); evidence/compare/cost slides of CR-004, CR-005, CR-007, CR-010 (06, 09), CR-013 (06);
plus CR-005-09 and CR-010-09 desk cards. Findings below marked “sampled” were seen on the actual JPG;
systematic counts were scripted over all 180 (read-only extraction).

**How to use this file.** §6 is the implementable deliverable: a revised Persian alt for every slide.
`FAIL` = essential visible slide content is missing from the current alt (replace). `GAP` = headline/hook
accurate but a visible element (section label, demo disclosure, closing teaser) is missing (replace with
the improved version). No slide passes clean as-is under an “essential text conveyed” standard — that is a
template defect, not 180 individual authoring mistakes (§2).

---

## 1. Verdict summary

| Slide position | Template in the current alts | Headline/title present | Structured body present | Verdict (×18 eps) |
|---|---|---|---|---|
| 01 Cover | Title + hook, verbatim | 18/18 | n/a (genre line, demo disclosure, motif illustration omitted) | **GAP ×18** |
| 02 Opening scene | Lead paragraph, paraphrased/verbatim | Time 18/18, lead 18/18 | Dialogue lines **0/18** | **FAIL ×18** |
| 03 Evidence (سند ۱) | Title + subtitle only | 18/18 | Rows **0/18**, notes **0/18**, stamp 1/18* | **FAIL ×18** |
| 04 Compare (سند ۲) | Both column titles + verdict | Verdict 18/18 | Cell values **0/18** (both columns), gloss note **0/18** | **FAIL ×18** |
| 05 Cause map | Statement + break line | Statement 18/18, break 18/18 | Chain nodes **0/18**, rust verdict 1/18† | **FAIL ×18** |
| 06 Cost poster | Big word + lead sentence | Word 18/18, lead 18/18 | 3 impact bullets **0/18**, footer tag **0/18** | **FAIL ×18** |
| 07 Rule | Rule statement only | 18/18 | Numbered steps **0/18** | **FAIL ×18** |
| 08 Morvariz ledger | Statement only | 18/18 | Timeline rows **0/18**, footer line **0/18** | **FAIL ×18** |
| 09 Desk card | “کارت میز: … این چهار خط را چک کن” | Title 18/18 | Checklist items **0/18** | **FAIL ×18** |
| 10 Closing | Quote + share CTA | 18/18 | Next-episode teaser **0/18** | **GAP ×18** |

\* The one “stamp” hit is CR-003, where the stamp word «ناقص» coincidentally appears inside the title text.
† The one “verdict” hit is CR-008, whose cause-map verdict field is empty in the slide data itself (§3.3).

**Totals: 144 FAIL, 36 GAP, 0 clean PASS.** Every FAIL was verified two ways: the field-presence script
above (alt vs. rendered slide data) and direct reading of the sampled JPGs, which agree field-for-field
(e.g. CR-001 slides 02/05/07/08/09 and CR-004/005/007 slides 03/04/06 — see §2 worked examples).

---

## 2. The systematic defect: alts transcribe the headline, omit the evidence

The current alts are not inaccurate — spot-checks show they faithfully paraphrase titles, hooks, leads and
verdicts, with Persian digits and ZWNJ largely correct. The failure is **omission by position**: each alt
was evidently generated from the slide’s headline field only, so the structured content that *is* the slide
(evidence rows, comparison cells, cause chain, cost bullets, rule steps, ledger rows, checklist) never
reaches a screen-reader user. A blind user currently receives the poster captions of each slide and none
of its data. Worked examples from sampled JPGs:

- **CR-001-03 (evidence).** Current alt (59 chars): «سند ۱ — تغییر رنگ، بیرون از پرونده: بازسازی گفت‌وگوی نمایشی».
  Visible but unheard: stamp «ثبت‌نشده»; rows «کانال تغییر: پیام صوتی + تماس تلفنی» · «ثبت روی پرونده: هیچ‌کدام
  از تغییرها» · «نسخهٔ فعال تولید: نسخهٔ ۱ — رنگ A1، لبهٔ گرد»; notes «پیام صوتی روی پرونده نیست» and
  «برگهٔ کنار میز فقط دست تکنسین است».
- **CR-001-04 (compare).** Alt names both columns and the verdict banner «اختلاف وارد تولید شد», but none of
  the six cells: روی میز «رنگ A2 / فرم لبه تیزتر / آخرین ثبت: برگهٔ دستی» vs. در تولید «A1 / گرد / نسخهٔ ۱»,
  nor the gloss line under the banner. The comparison — the slide’s entire purpose — is inaudible.
- **CR-001-05 (cause map).** Alt gives statement + break line; the 4-node chain (کلینیک←پذیرش←تکنسین✗تولید,
  slides 3–5 of the diagram) and the rust verdict «هر تغییر تا ثبت نشود، رسمی نیست» are missing.
- **CR-001-06 (cost).** Alt paraphrases word+lead; the 3 impact bullets actually pictured
  («نوبت بیمار عقب افتاد» · «یک پروتز دوباره ساخته شد» · «اعتماد بین دو تیم ترک خورد») and footer «زمان + اعتماد» missing.
- **CR-001-07 (rule).** Alt is the rule alone (46 chars). The three numbered steps («ثبت کن / نام ببر / نگه دار»
  with their texts) — the actionable content — are absent.
- **CR-001-08 (Morvariz).** Alt is the statement alone; the 4-row timed ledger (۱۶:۰۵ کلینیک … ۱۶:۴۲ تولید) and
  footer «پرسش «کدام نسخه معتبر است؟» دیگر به تماس تلفنی نیاز ندارد» missing.
- **CR-001-09 (desk card).** Alt is title-only («قبل از شروع کار، این چهار خط را چک کن»); **all four checklist
  lines are missing** — for the one slide explicitly designed to be saved/copied, the alt withholds the copyable text.
- **CR-001-02 (scene).** Alt (206 chars) retells the central narrative box almost verbatim but omits the three
  dialogue strips at the foot (دکتر «رنگ را A2 کردم…» · تکنسین «ما نسخهٔ ۱ را داشتیم» · پذیرش «فکر کردم پیام تلفنی کافی است»).
- **CR-004-03 / CR-005-03 / CR-007-03 (sampled).** Identical pattern: title-only alts over fully-rowed evidence
  cards (CR-005’s «هفت از هشت / یک هشدار باز / در انتظار تصمیم», CR-007’s four finance rows), plus the pictured
  visuals (shade tabs with A2 framed; ۷/۸ gauge ring; invoice mini-cards) are never described.

**Root cause (for the implementer).** The alt generator consumed one headline field per slide instead of the
full slide object that already exists in `case-room-data.cjs` (`scene.lines`, `evidence.rows/notes/stamp`,
`compare.rows/note`, `root.nodes/verdict`, `cost.impacts/note`, `rule.points`, `morvariz.rows/footer`,
`bench.items`, `closing.next`). §5 gives the field mapping; §6 was generated from exactly those fields and
re-checked against the sampled JPGs.

### 2.1 What is *not* wrong (checked, clean)

- **No keyword stuffing.** 0/180 alts contain a hashtag; zero repeated keyword lists. «Morvariz» appears in
  exactly 18/180 alts — slide 08 in every episode — matching the on-slide «در Morvariz» label. That is
  labelling, not stuffing.
- **No caption copying.** 0/180 alts have their first 60 characters appearing verbatim in the Persian
  caption (`texts.fa.text`). Alts paraphrase slide text independently of caption prose. (The revised alts in
  §6 *do* quote slide text verbatim — that is correct technique for text-bearing graphics and is not caption copying.)
- **No fabricated content.** No alt invents numbers, names or claims absent from its slide; paraphrases
  (slides 02/05/06/08) track the visible wording. Two inherited source defects are flagged in §3.3 — the alts
  faithfully reproduce them, so they must be fixed in the slide data, not silently “corrected” in alt.
- **No duplicate alts.** 0 exact duplicates across the 180.
- **Digits & codes.** Persian digits inside Persian text (۰۰۱، ۱۶:۴۲، نسخهٔ ۱) with Latin codes (A2, V1/V2,
  CR-001) kept Latin — matches the slides and reads correctly. Minor: «Morvariz» in running Persian text will
  be pronounced by some Persian TTS voices with English phonology; acceptable for a brand name, keep as-is.

## 3. Accuracy, reading order, length, Persian quality

### 3.1 Accuracy to visible content
Titles/hooks/leads/verdicts are accurate wherever present (script-verified 18/18 per field in §1, and
sampled covers 001–018 read word-for-word against their alts). The accuracy failures are failures of
omission (§2), with three inherited exceptions in §3.3. One presentation inaccuracy to fix in revision:
slide-02 alts say «صحنهٔ آغازین» where the slide kicker (e.g. CR-001 «شروع پرونده · سه‌شنبه») is the actual
label — revised alts quote the kicker.

### 3.2 Reading order (RTL)
Slide reading order is right-to-left and the current alts mostly follow it (covers: category→title→hook is
*not* followed — the category eyebrow «نسخه‌ها و تحویل کار · پروندهٔ ۰۰۱» printed top-right is dropped, alt
starts at «جلد پروندهٔ…»). Compare slides are the risk case: the visually-right card is the data’s `leftTitle`
and must be read first; current alts do name it first («نسخهٔ روی میز در برابر…») — correct — but with no cell
values the order is untestable by ear. Revised slide-04 alts state both titles, then “ترتیب خواندن از راست به
چپ”, then each row as «برچسب: «مقدار راست» در برابر «مقدار چپ»». Cause chains (slide 05) run right→left
(۰۱ at right); revised alts enumerate ۰۱→۰۴ explicitly. Timeline rows (slide 08) are read top-to-bottom as
printed; desk-card items (slide 09) top-to-bottom. Decorative ghosts («CASE ROOM» outline, «V1/V2» watermarks,
tape rectangles, punch dots) are correctly absent from both current and revised alts.

### 3.3 Inherited source defects the alts faithfully reproduce (fix data, not alt)
1. **CR-012-07 rule sentence is a finding, not a rule.** Data + slide + alt all read «مسیر قلم تا پرونده گم شده بود»
   (past tense) as the “قاعدهٔ اتاق پرونده”, above three perfectly good imperative steps. §6 keeps the slide
   wording (alt must describe the image as-is) — flag for the copywriter: the statement should become an
   imperative (e.g. «مسیر هر قلم تا پرونده‌اش باید معلوم باشد») in data, slide and alt together.
2. **CR-002 tells the wait three ways.** Slide 06 footer «یک سؤال، دو روز اختلاف», slide 10 quote «توقف یک روز…»,
   and the slide-08 ledger resolves in 25 minutes (۰۹:۱۰→۰۹:۳۵). Alts reproduce each faithfully; the
   contradiction is in the slide copy (already flagged in audit `ep-02`). Do not let alt “fix” one without the slides.
3. **CR-008-05 has no verdict line** (`root.verdict` is empty in data) — the only cause map with no rust
   takeaway. Current alt and revised alt correctly omit it; noted so the emptiness isn’t mistaken for an alt omission.

### 3.4 Length
Current per-slide alts: mean **106 chars**, median 106, min 46 (CR-001-07/CR-003-07), max 238 (CR-007-02).
By position (mean): 01:114 · 02:205 · 03:67 · 04:114 · 05:130 · 06:101 · 07:61 · 08:109 · 09:56 · 10:108.
18 alts exceed 160 chars — all of them slide 02 (184–238), bloated by retelling the lead while dropping the
dialogue. 25 alts are under 60 chars — concentrated in slides 03/07/09, i.e. precisely where structured
content was dropped. Short is not the problem; *short because empty* is.

Revised alts (§6): mean **319**, median 326, min 119, max 514. By position (mean): 01:239 · 02:364 · 03:382 ·
04:455 · 05:403 · 06:274 · 07:277 · 08:411 · 09:244 · 10:143. These are longer because they now carry the
slide’s data; that is the correct trade for text-as-image slides. Screen-reader users navigate alt text
sentence-by-sentence, and every revised alt is built from short «؛»-separated clauses in reading order.
If a platform field must be trimmed, trim in this order: visual-motif clause → stamp/badges → footer tags →
**never** rows/cells/items. Do not trim slide 04 below “titles + every row + verdict”, or the slide again
becomes a title with no evidence.

### 3.5 Persian alt quality (fa is primary — the slide language)
Strengths to keep: complete sentences with proper ZWNJ («می‌نشیند»، «برگهٔ کنار میز»); Persian digits;
natural spoken register matching the slides; consistent orientation prefixes («جلد پروندهٔ…»، «سند ۱…»، «کارت میز…»)
that tell a blind user what kind of slide they are on before the content — keep this convention.
Defects: (a) most slide-04 alts end without final punctuation («…می‌شود» bare) — revised alts punctuate fully;
(b) slide-03 alts use «—» + subtitle fragment as if it were a sentence («سند ۱ — تغییر رنگ…: بازسازی…») — revised
alts use labelled clauses («ردیف‌های سند: … یعنی …»); (c) slide-02 alts paraphrase the lead instead of quoting
the slide, drifting («هر کس فقط تکه‌ای از پرونده را در جیب خودش دارد» is slide-accurate, but the quoted dialogue
is the evidence and was dropped for the paraphrase); (d) the brand string «Morvariz» is embedded bare — fine,
but revised alts keep it only where the slide prints it (slide 08). No gendered/plural agreement errors,
no Arabic-script contamination, and no bidi scrambles were found in the fa alts; the fa problems are
omission and punctuation, not language.

## 4. Post-level summary alts (`texts.*.altText`) and en/ar/de rules

The four locale summaries describe the whole 10-slide post. **Persian summaries pass**: pattern
«کاروسل ده‌اسلایدی «اتاق پرونده»، پروندهٔ ۰۰X: «عنوان». قلاب جلد…» (123–162 chars, mean 140) — accurate,
conveys title+hook+demo status. Keep them; optionally append the genre (بخش …) for parity with §6 slide-01.
**English/Arabic/German summaries fail by template**: e.g. EN «Ten-slide Case Room dossier (case CR-001)
about versions and handoffs; a synthetic demo case told through ten visual exhibits.» — topic only, no
episode title, no hook. A blind en/ar/de user gets the shelf label, not the post. (AR mean 97 chars is
also the thinnest.) Measured lengths: fa 140 · en 127 · ar 97 · de 122 (means).

**Rules for en/ar/de summaries (apply the fa structure, translated, not the generic template):**
1. Keep the frame: series + case code + “ten slides” + synthetic/demo disclosure (the disclosure is why
   the fa frame must be ported whole, not summarised away).
2. Always include the episode title and the cover hook, translated — these two are the post.
3. 110–160 chars; one or two sentences; no hashtags, no keywords beyond the topic noun already in the title.
4. Translate numbers to the locale’s convention as the captions do (ar: Arabic-Indic digits in titles are
   acceptable either way but must be consistent within the string).
Worked example (CR-001): EN “Ten-slide Case Room dossier, case 001: ‘Who saw version two?’ One change,
scattered in three places; production is still building version 1. Synthetic demo case.” — DE/AR analogously
from the fa sentence, not from the EN template.

## 5. Contrast & readability of the slides themselves

Alt text does not fix low contrast for low-vision sighted users — the demo/synthetic disclosure and all
load-bearing microcopy must also be *seen* to be read. Ratios below recomputed (WCAG relative luminance
from the renderer hex values in `compose-case-room.cjs` VOLUMES + zine CSS) and cross-checked against the
previous per-episode audits (`Morvariz-Content-Studio/05-Audits/case-room-redesign/ep-01/02/04/05/08/09/10`),
which measured the same tokens. “Pass” = WCAG AA: ≥4.5:1 normal text, ≥3:1 large text (≥24px, or ≥19px bold).

| Pair | Ratio | Verdict | Where it bites |
|---|---|---|---|
| Ink `#1A1713` on newsprint `#F3EBDD` | 15.09:1 | Pass | Headlines, body — fine |
| Cream on ink | 15.64:1 | Pass | Dark slides’ body — fine |
| Muted `#645B4F/#5C5448` on paper | 5.6–6.9:1 | Pass (ratio) | **Fails by size** (below) |
| Vermilion `#E4491F` on newsprint (Vol 1 accent) | **3.36:1** | Fail normal / pass large only | Slide-02 speaker labels (20px), slide-05 node numbers (17px), slide-08 times (19px), kickers — all small |
| Darkened vermilion text `#A62B0C` on newsprint | 5.97:1 | Pass | The token small accent text *should* use |
| Cream on vermilion (hook bar, strip pills) | **3.61:1** | Fail normal | 17px ledger pills; 22–28px hook text is large-bold, borderline |
| Vermilion on ink (Vol 1 poster word, slide 06) | 4.57:1 | Pass large | OK at poster size; never at small size on ink |
| Teal `#0E6B63` on newsprint (Vol 2 accent) | 5.37:1 | Pass | Vol-2 kickers/labels on paper — fine, unlike Vol 1 |
| Teal `#0B4F48` on newsprint | 7.97:1 | Pass | Darkened teal text token |
| Cream on teal | 5.77:1 | Pass | Vol-2 hook bar — fine |
| Teal `#0E6B63` on ink | **2.87:1** | **Fail even large** | Vol-2 slide-06 poster word & slide-10 next-line *if* rendered in base teal (ep-09/ep-10 audits measured this failure; sampled CR-010-06 JPG in fact uses the lighter on-dark teal — see next row — so verify per-render, do not assume) |
| On-dark teal `#2FA89B` on ink | 6.24:1 | Pass | Correct token for poster/next lines on ink (as sampled on CR-010-06) |
| Gold `#C8891B` on newsprint (Vol 3 accent) | **2.52:1** | **Fail even large** | Any small Vol-3 accent text on paper in base gold (numbers, labels) — worst small-text pair in the system |
| Darkened gold text `#7A4D0B` on newsprint | 6.13:1 | Pass | Correct token for Vol-3 small text (cover eyebrow appears to use it) |
| Gold on ink / ink on gold | 6.12:1 / 5.99:1 | Pass | Vol-3 poster word (sampled CR-013-06) and hook bar — fine |
| Bad-column red `#9E2A0E` on salmon `#F7D3C4` | 5.40:1 | Pass (ratio) | Legible; ep-08 flagged the salmon often lands on the *good* column — a meaning bug, not a contrast bug |
| Footer ink-at-60% over teal (Vol-2 dark slides) | **≈1.98:1** | **Fail** | 16px footer incl. «دادهٔ نمایشی · سناریوی ساختگی» — the honesty disclosure is effectively invisible on Vol-2 scene/cost footers (ep-08/ep-09) |

**Small text is the pervasive readability failure.** At 1080px canvas served at ~390px phone width
(scale ≈0.36): 16px rail/footer ≈ 5.8px, 17px pills/node-numbers ≈ 6.1px, 19–20px labels//shows/times
≈ 7px, 22px body ≈ 8px — against a house floor of ≥22px (preferably 24–28px) for body copy. Inventory
from the zine CSS (ep-05/ep-09 audits): rail-bottom 16px, ledger pills 17px, node numbers 17px, cover stamp
18px, case-tag/rule-foot/bench-foot 19px, fact-sheet & evidence subtitle & node subs 20px, compare row
keys 19px. Ratios for the muted greys pass; at 6–7px effective size they are decoration, not reading —
and several carry load-bearing meaning (row keys, times, pill tags, the synthetic-data footer).

**Fixes (renderer tokens, one pass):** (1) small accent text always in the darkened token
(`#A62B0C`/`#0B4F48`/`#7A4D0B`), never base `#E4491F`/`#C8891B` below poster size; (2) on-ink accent
text always in the on-dark token (Vol 2: `#2FA89B`; Vol 1 vermilion-on-ink 4.57:1 only ≥24px bold);
(3) raise the 16–20px inventory to ≥22px (footer disclosure ≥20px bold minimum, ink not 60%-blended);
(4) never rely on salmon fill alone to mark the bad column (ep-08 inversion) — the ≠ medallion + verdict
line already carry it in alt and should carry it visually too. Note the data-file `accent` fields
(`#FF5B2E`, `#7FE0D4`, …) are dead config — `frame()` overrides with VOLUMES; editing them changes nothing
(ep-01/ep-08/ep-09). Ratios here are computed from CSS hex, not sampled from JPEG pixels.

## 6. Revised Persian alt texts — full 180 list

**Construction (so the implementer can regenerate instead of hand-editing drafts).** Each revised alt is
assembled from the slide’s own data fields in reading order — cover: genre+title+hook+motif+demo line;
scene: time+kicker+place+lead+all dialogue lines; evidence: tag+title+subtitle+stamp+every row
(key یعنی value)+visual clause+every note; compare: both titles/tags+≠+every row
(«برچسب: «راست» در برابر «چپ»»)+verdict+gloss; cause: statement+numbered chain+break note+verdict;
cost: word+lead+all impacts+footer tag; rule: statement+every numbered step; Morvariz: statement+every
timed row (time, who, text, tag)+footer; desk card: title+all four items; closing: quote+CTA+next teaser.
Arrows are spoken («به»), not symbols; decorative ghosts/tape/dots are not described. Verdicts:
**FAIL** = replace current alt; **GAP** = current alt accurate but incomplete (cover genre/demo/motif;
closing teaser) — use the improved version. Source defects CR-012-07, CR-002 durations and CR-008-05’s
empty verdict are preserved as printed (§3.3) and flagged there, not silently rewritten here.

| Slide ID | Verdict | Revised fa alt text |
|---|---|---|
| CR-001-01 | GAP | جلد پروندهٔ ۰۰۱، بخش نسخه‌ها و تحویل کار: «نسخهٔ دوم را کی دید؟» همان یک تغییر، سه جا پراکنده است؛ صف تولید هنوز نسخهٔ ۱ را می‌سازد. تصویر جلد: برگه‌های روی‌هم با برچسب v2 و فلش‌های چرخشی. اسلاید ۱ از ۱۰؛ سناریوی نمایشی با داده‌های ساختگی. |
| CR-001-02 | FAIL | صحنهٔ آغازین ساعت ۱۶:۴۲ (شروع پرونده · سه‌شنبه)، مسیر کلینیک به لابراتوار: دکتر زنگ می‌زند تا مطمئن شود تغییر رنگ رسیده. تکنسین می‌گوید آخرین چیزی که دیده نسخهٔ ۱ بوده. هیچ‌کس اشتباه نمی‌کند؛ هر کس فقط تکه‌ای از پرونده را در جیب خودش دارد. سه خط گفت‌وگو: دکتر «رنگ را A2 کردم، فرم لبه هم عوض شد»؛ تکنسین «ما نسخهٔ ۱ را داشتیم»؛ پذیرش «فکر کردم پیام تلفنی کافی است». |
| CR-001-03 | FAIL | سند ۱ (پیام و گفت‌وگو): «تغییر رنگ، بیرون از پرونده» (بازسازی گفت‌وگوی نمایشی)، برچسب «ثبت‌نشده». ردیف‌های سند: کانال تغییر یعنی پیام صوتی + تماس تلفنی؛ ثبت روی پرونده یعنی هیچ‌کدام از تغییرها؛ نسخهٔ فعال تولید یعنی نسخهٔ ۱ — رنگ A1، لبهٔ گرد. یادداشت‌های روی سند: پیام صوتی روی پرونده نیست؛ برگهٔ کنار میز فقط دست تکنسین است. |
| CR-001-04 | FAIL | سند ۲ (دو روایت از یک کار): مقایسهٔ «نسخهٔ روی میز» (V2) در برابر «نسخهٔ در تولید» (V1) با علامت ≠؛ ترتیب خواندن از راست به چپ. رنگ: «A2» در برابر «A1»؛ فرم لبه: «تیزتر» در برابر «گرد»؛ آخرین ثبت: «برگهٔ دستی» در برابر «نسخهٔ ۱». نتیجه: «اختلاف وارد تولید شد». نسخهٔ دوم نه روی پرونده ثبت شد، نه به صف تولید رسید؛ فقط در پیام و برگه ماند. |
| CR-001-05 | FAIL | نقشهٔ علت: تصمیم در حافظهٔ سه نفر پخش شد و هیچ‌کدام مالکش نبود. زنجیره: ۰۱ کلینیک (پیام صوتی و شفاهی)، سپس ۰۲ پذیرش (تماس بدون ثبت)، سپس ۰۳ تکنسین (برگهٔ کنار میز)، سپس ۰۴ تولید (هنوز روی نسخهٔ ۱). مرحلهٔ قطع‌شده در زنجیره با ضربدر مشخص شده است. نقطهٔ شکست: شکاف بین برگهٔ میز و صف تولید؛ تصمیم وارد پرونده نشد جمع‌بندی پایین اسلاید: «هر تغییر تا ثبت نشود، رسمی نیست». |
| CR-001-06 | FAIL | پوستر هزینهٔ واقعی با واژهٔ بزرگ «دوباره‌کاری»: هیچ عددی در گزارش نیامد؛ همین سه چیز کافی است که پرونده را گران کند. سه اثرِ فهرست‌شده: نوبت بیمار عقب افتاد؛ یک پروتز دوباره ساخته شد؛ اعتماد بین دو تیم ترک خورد. برچسب پایانی: «زمان + اعتماد». |
| CR-001-07 | FAIL | قاعدهٔ اتاق پرونده: «یک پرونده، یک نسخهٔ معتبر» سه قدم زیر آن: ۰۱ ثبت کن — هر تغییر تا روی پرونده ثبت نشود، رسمی نیست؛ ۰۲ نام ببر — تأییدکنندهٔ تغییر باید روی همان ردیف معلوم باشد؛ ۰۳ نگه دار — نسخهٔ قبلی پاک نمی‌شود؛ کنارش می‌ماند تا قابل برگشت باشد. |
| CR-001-08 | FAIL | ثبت در Morvariz، روی همان پرونده: تغییر روی همان پرونده می‌نشیند و نسخهٔ فعال را همه از یک جا می‌خوانند. خط زمانی: ۱۶:۰۵ کلینیک «نسخهٔ ۱ ثبت شد» (برچسب ثبت)؛ ۱۶:۳۸ دکتر «تغییر: A2، لبهٔ تیزتر» (برچسب تغییر)؛ ۱۶:۴۱ تکنسین «نسخهٔ ۲ ثبت و فعال شد» (برچسب تأیید)؛ ۱۶:۴۲ تولید «فقط نسخهٔ فعال دیده می‌شود» (برچسب تولید). پرسش «کدام نسخه معتبر است؟» دیگر به تماس تلفنی نیاز ندارد. |
| CR-001-09 | FAIL | کارت میز برای بُردن و چسباندن: «قبل از شروع کار، این چهار خط را چک کن.» چهار خط برای چک‌کردن: نسخهٔ فعال روی پرونده معلوم است؛ نام تأییدکنندهٔ تغییر ثبت شده؛ پیام صوتی به یک ردیف روی پرونده تبدیل شده؛ تولید از آخرین تغییر خبر دارد. |
| CR-001-10 | GAP | پایان پرونده: «حافظهٔ آدم‌ها جای نسخه‌ها نیست.» این را برای تیمی بفرست که نسخه‌ها را در گفت‌وگو نگه می‌دارد. پروندهٔ بعدی: قالب برگشتی. |
| CR-002-01 | GAP | جلد پروندهٔ ۰۰۲، بخش ورودی و اسکن: «قالب برگشتی» اسکن در صف بود، اما یک گوشهٔ قوس پوشش نداشت. کسی سؤال را نپرسید. تصویر جلد: قوس اسکن‌شده با گوشهٔ ناقصِ مشخص‌شده با دایرهٔ قرمز. اسلاید ۱ از ۱۰؛ سناریوی نمایشی با داده‌های ساختگی. |
| CR-002-02 | FAIL | صحنهٔ آغازین ساعت ۰۹:۱۰ (شروع پرونده · صبح)، مسیر اتاق اسکن به پذیرش: فایل اسکن رسیده و در صف تولید است. مسئول اسکن می‌بیند یک سمت قوس ناقص است. اگر امروز کار شروع شود، فردا دیر است؛ اگر امروز بپرسد، شاید امروز حل شود. سه خط گفت‌وگو: مسئول اسکن «یک گوشه از قوس افتاده؛ شروع کنم؟»؛ پذیرش «دکتر عجله دارد»؛ مسئول اسکن «عجله‌اش با حدس من حل نمی‌شود». |
| CR-002-03 | FAIL | سند ۱ (فایل اسکن): «پوشش قوس کامل نیست» (نمونهٔ نمایشی — بدون اطلاعات بیمار)، برچسب «ناقص». ردیف‌های سند: فایل یعنی Lower_Arch_v2 (نمونه)؛ وضعیت پوشش یعنی یک ناحیهٔ باز در یک سمت قوس؛ سؤال روی پرونده یعنی هنوز ثبت نشده. تصویر: قوس اسکن‌شده با ناحیهٔ ناقصِ دایره‌کشیده و متن «پوشش قوس کامل نیست؛ ناحیهٔ مشخص‌شده باید قبل از تولید بررسی شود». یادداشت‌های روی سند: ناحیهٔ ناقص با دایره مشخص شده؛ ادامه ندادن، تصمیم است؛ ثبتش کن. |
| CR-002-04 | FAIL | سند ۲ (دو مسیر برای یک فایل): مقایسهٔ «شروع با حدس» (امروز) در برابر «توقف تا پاسخ» (همان روز) با علامت ≠؛ ترتیب خواندن از راست به چپ. وضعیت کار: «در جریان، حدسی» در برابر «در انتظار پاسخ»؛ شاهد روی پرونده: «یادداشت شخصی» در برابر «سؤال و پاسخ ثبت‌شده»؛ مسئول پیگیری: «نامعلوم» در برابر «مسئول اسکن و پذیرش». نتیجه: «توقف کوتاه، جلوی ساخت دوباره را می‌گیرد». هر روزی که ابهام بی‌جواب بماند، اصلاح فایل سخت‌تر و دیرتر می‌شود. |
| CR-002-05 | FAIL | نقشهٔ علت: ابهام بی‌جواب وارد خط تولید شد و آن‌جا تبدیل به حدس شد. زنجیره: ۰۱ دریافت فایل (اسکن در صف)، سپس ۰۲ مشاهدهٔ نقص (گوشهٔ قوس ناقص)، سپس ۰۳ تولید (بدون پاسخ کلینیک)، سپس ۰۴ کشف دوباره (بعد از شروع ساخت). مرحلهٔ قطع‌شده در زنجیره با ضربدر مشخص شده است. نقطهٔ شکست: بین مشاهدهٔ نقص و تولید، یک سؤال ثبت‌نشده فاصله انداخت جمع‌بندی پایین اسلاید: «ابهام را قبل از تولید بنویس، نه بعد از آن». |
| CR-002-06 | FAIL | پوستر هزینهٔ واقعی با واژهٔ بزرگ «توقف»: توقف کوتاه برای پرسیدن، از ساخت دوباره ارزان‌تر است؛ حتی وقتی دکتر عجله دارد. سه اثرِ فهرست‌شده: زمان ساخت صرف حدس شد؛ فایل اصلاح‌شده دیرتر رسید؛ فشار به تکنسین و پذیرش منتقل شد. برچسب پایانی: «یک سؤال، دو روز اختلاف». |
| CR-002-07 | FAIL | قاعدهٔ اتاق پرونده: «ابهام را قبل از تولید بنویس، نه بعد از آن» چهار قدم زیر آن: ۰۱ سؤال — سؤال را با جزئیات روی پرونده ثبت کن؛ «مشکل دارد» کافی نیست؛ ۰۲ مسئول — معلوم باشد چه کسی منتظر پاسخ است و چه کسی پیگیری می‌کند؛ ۰۳ انتظار — وضعیت کار تا رسیدن پاسخ «در انتظار» بماند، نه «در جریان»؛ ۰۴ پاسخ — جواب و فایل اصلاحی هم روی همان پرونده بماند. |
| CR-002-08 | FAIL | ثبت در Morvariz، روی همان پرونده: سؤال و پاسخ کنار همان پرونده می‌مانند و آزادسازی تولید به پاسخ گره می‌خورد. خط زمانی: ۰۹:۱۰ مسئول اسکن «سؤال ثبت شد: پوشش قوس ناقص» (برچسب سؤال)؛ ۰۹:۱۲ پذیرش «سؤال برای کلینیک ارسال شد» (برچسب پیگیری)؛ ۰۹:۳۵ کلینیک «اسکن اصلاح‌شده پیوست شد» (برچسب پاسخ)؛ ۰۹:۳۶ تولید «فقط پس از پاسخ آزاد شد» (برچسب تولید). «در انتظار پاسخ» یک حالت واقعی است، نه تأخیر پنهان. |
| CR-002-09 | FAIL | کارت میز برای بُردن و چسباندن: «قبل از شروع با اسکن یا قالب، این چهار خط را چک کن.» چهار خط برای چک‌کردن: کامل بودن پوشش قوس و لبه‌ها چک شد؛ سؤال با توضیح و تصویر روی پرونده ثبت شد؛ مسئول پیگیری پاسخ معلوم است؛ تولید تا رسیدن پاسخ آزاد نشد. |
| CR-002-10 | GAP | پایان پرونده: «توقف یک روز، ارزان‌تر از ساخت دوباره است.» این را برای مسئول پذیرش یا اسکن لابراتوار بفرست. پروندهٔ بعدی: سفارش ۱۷:۵۰. |
| CR-003-01 | GAP | جلد پروندهٔ ۰۰۳، بخش سفارش فوری: «سفارش ۱۷:۵۰» «تا شب لازم دارم» با خودش چهار جای خالی دارد؛ عجله آن‌ها را پر نمی‌کند. تصویر جلد: ساعت دیواری با برچسب «امروز» و علامت ضربدر. اسلاید ۱ از ۱۰؛ سناریوی نمایشی با داده‌های ساختگی. |
| CR-003-02 | FAIL | صحنهٔ آغازین ساعت ۱۷:۵۰ (شروع پرونده · عصر)، مسیر کلینیک به پذیرش: تماس می‌آید: «دکتر گفت تا امشب لازم داریم.» سفارش ثبت می‌شود، اما نه نسخهٔ نهایی معلوم است، نه کسی مسئول تحویل را می‌شناسد. عجله شروع می‌کند و خطا را جلو می‌اندازد. سه خط گفت‌وگو: کلینیک «امشب لازمش داریم»؛ پذیرش «نسخهٔ تأییدشده را داریم؟»؛ کلینیک «همان قبلی دیگر». |
| CR-003-03 | FAIL | سند ۱ (فرم سفارش): «سفارش فوری، اطلاعات ناقص» (فرم نمایشی — بدون اطلاعات بیمار)، برچسب «ناقص». ردیف‌های سند: سؤال‌های فایل یعنی بی‌جواب؛ نسخهٔ تأییدشده یعنی ندارد؛ رنگ و فرم یعنی «همان قبلی»؛ مسئول تحویل یعنی «یک نفر می‌آید». یادداشت‌های روی سند: فوریت جای نسخهٔ نهایی را نمی‌گیرد؛ تحویل بدون نام مسئول، زمان ندارد. |
| CR-003-04 | FAIL | سند ۲ (دو نوع ورودی): مقایسهٔ «ورودی فوریِ ناقص» (الان) در برابر «ورودی آمادهٔ شروع» (همان عصر) با علامت ≠؛ ترتیب خواندن از راست به چپ. نسخه: «معلوم نیست» در برابر «تأییدشده»؛ رنگ و فرم: «ارجاع شفاهی» در برابر «کد + عکس مرجع»؛ تحویل: ««یک نفر»» در برابر «مسئول + روش + ساعت»؛ سؤال‌های فایل: «بی‌جواب» در برابر «جواب روی پرونده». نتیجه: «سفارش فوری با اطلاعات کامل شروع می‌شود». اگر یکی از این جواب‌ها خالی است، سفارش هنوز فوری نیست؛ ناقص است. |
| CR-003-05 | FAIL | نقشهٔ علت: چهار جای خالی با حدس پر شد؛ همان حدس‌ها وسط کار برگشتند. زنجیره: ۰۱ درخواست فوری (بدون نسخهٔ نهایی)، سپس ۰۲ شروع با حدس (رنگ و فرم شفاهی)، سپس ۰۳ تغییر وسط کار (اطلاعات از راه می‌رسد)، سپس ۰۴ تحویل دیر (هر دو تیم تحت فشار). مرحلهٔ قطع‌شده در زنجیره با ضربدر مشخص شده است. نقطهٔ شکست: بین درخواست و شروع، اطلاعات کامل ثبت نشد جمع‌بندی پایین اسلاید: «هر حدس، وسط کار برمی‌گردد». |
| CR-003-06 | FAIL | پوستر هزینهٔ واقعی با واژهٔ بزرگ «عجله»: عجله فقط تاریخ را جلو می‌اندازد؛ چیزی که کار را سریع‌تر تحویل می‌دهد وضوح است. سه اثرِ فهرست‌شده: حدس وسط تولید به دوباره‌کاری تبدیل شد؛ مسئول تحویل تا آخرین لحظه معلوم نبود؛ استرس به تکنسین و پذیرش منتقل شد. برچسب پایانی: «سرعت بی‌وضوح = تأخیر». |
| CR-003-07 | FAIL | قاعدهٔ اتاق پرونده: «هر حدس، وسط کار برمی‌گردد» چهار قدم زیر آن: ۰۱ نسخه — نسخهٔ نهایی و نام تأییدکننده روی پرونده ثبت شود؛ ۰۲ مرجع — رنگ و فرم با کد و عکس مرجع مشخص شود، نه با «همان قبلی»؛ ۰۳ ابهام — سؤال‌های فایل و اسکن قبل از شروع پاسخ داده شوند؛ ۰۴ تحویل — مسئول، روش ارسال و زمان واقعی از همان ابتدا نوشته شود. |
| CR-003-08 | FAIL | ثبت در Morvariz، روی همان پرونده: سفارش فوری فقط وقتی وارد اولویت می‌شود که اطلاعات لازمش روی پرونده کامل باشد. خط زمانی: ۱۷:۵۰ پذیرش «سفارش فوری ثبت شد، اطلاعات ناقص علامت خورد» (برچسب ثبت)؛ ۱۷:۵۲ کلینیک «نسخهٔ تأییدشده و عکس رنگ پیوست شد» (برچسب تکمیل)؛ ۱۷:۵۵ تولید «اولویت فوری برای ورودی کامل آزاد شد» (برچسب تولید)؛ ۱۸:۰۵ تحویل «مسئول، روش و زمان ثبت شد» (برچسب تحویل). فوریت روی پرونده ثبت می‌شود؛ حدس نه. |
| CR-003-09 | FAIL | کارت میز برای بُردن و چسباندن: «قبل از قبول سفارش فوری، این چهار جواب را بگیر.» چهار خط برای چک‌کردن: نسخهٔ نهایی کدام است و چه کسی تأییدش کرده؟؛ رنگ و فرم با چه کد و عکس مرجعی مشخص شده؟؛ فایل یا اسکن جای سؤال دارد؟ جوابش کجاست؟؛ تحویل با چه کسی، با چه روشی و چه زمانی است؟. |
| CR-003-10 | GAP | پایان پرونده: «کار فوری با وضوح شروع می‌شود، نه با حدس.» این را برای پذیرش یا مدیری بفرست که سفارش‌های فوری می‌گیرد. پروندهٔ بعدی: رنگ A2 که A1 شد. |
| CR-004-01 | GAP | جلد پروندهٔ ۰۰۴، بخش رنگ و مرجع تصویری: «رنگ A2 که A1 شد» کد رنگ در یک پیام بود؛ عکس مرجع در گوشی دکتر ماند. هیچ‌کدام روی پرونده نبود. تصویر جلد: کارت‌های نمونه‌رنگ A1 تا B2 با A2 برجسته. اسلاید ۱ از ۱۰؛ سناریوی نمایشی با داده‌های ساختگی. |
| CR-004-02 | FAIL | صحنهٔ آغازین ساعت ۱۱:۲۰ (شروع پرونده · ظهر)، مسیر میز ساخت: کار ساخته شده و رنگش با آنچه دکتر در ذهن داشته یکی نیست. کد A2 روی برگه هست، اما کدام عکس مرجع؟ «همان عکس دیروز» در گوشی دکتر است و کسی که لبهٔ کار را ساخته، آن عکس را ندیده. سه خط گفت‌وگو: دکتر «رنگ همان A2 با عکس دیروز است»؛ تکنسین «من A2 روی برگه را دیدم»؛ undefined «عکس مرجع در پرونده نبود». |
| CR-004-03 | FAIL | سند ۱ (کارت رنگ): «A2 ثبت شده؛ عکس مرجع گم است» (کارت نمایشی — بدون اطلاعات بیمار)، برچسب «بدون مرجع». ردیف‌های سند: کد ثبت‌شده یعنی A2؛ عکس مرجع یعنی فقط در گالری گوشی؛ نور عکس یعنی زیر لامپ گرم؛ تأیید نهایی یعنی شفاهی. تصویر: نمونه‌رنگ‌های A1، A2، A3، B1 و B2 که A2 قاب گرفته شده است. یادداشت‌های روی سند: کد بدون تصویر مرجع، دو معنی دارد؛ «همان عکس قبلی» روی پرونده نیست. |
| CR-004-04 | FAIL | سند ۲ (دو نوع ثبت رنگ): مقایسهٔ «کد تنها» (A2) در برابر «کد + تصویر مرجع» (A2 + عکس) با علامت ≠؛ ترتیب خواندن از راست به چپ. کد رنگ: «A2 روی برگه» در برابر «A2 روی پرونده»؛ تصویر مرجع: «در گوشی شخصی» در برابر «پیوست همان پرونده»؛ نور و شرایط: «نامعلوم» در برابر «توضیح داده شده»؛ تأیید نهایی: «شفاهی» در برابر «ثبت‌شده روی نسخه». نتیجه: «وقتی مرجع نباشد، رنگ سلیقه‌ای می‌شود». دو نفر که یک کد را دیده‌اند، لزوماً یک تصویر در ذهن ندارند. |
| CR-004-05 | FAIL | نقشهٔ علت: مرجع رنگ از پرونده جدا بود و در گالری شخصی یک نفر ماند. زنجیره: ۰۱ انتخاب رنگ (کد A2)، سپس ۰۲ گفت‌وگوی شفاهی (ارجاع به عکس دیروز)، سپس ۰۳ ساخت روی برگه (بدون دیدن عکس)، سپس ۰۴ اختلاف در تحویل (رنگ A1 دیده شد). مرحلهٔ قطع‌شده در زنجیره با ضربدر مشخص شده است. نقطهٔ شکست: بین انتخاب رنگ و میز ساخت، تصویر مرجع پیوست نشد جمع‌بندی پایین اسلاید: «عکس مرجع نرسید؛ کار بی‌مرجع ساخته شد». |
| CR-004-06 | FAIL | پوستر هزینهٔ واقعی با واژهٔ بزرگ «اختلاف رنگ»: وقتی مرجع تصویری روی پرونده نباشد، هر دو طرف حق دارند و کار دوباره ساخته می‌شود. سه اثرِ فهرست‌شده: پروتز دوباره رنگ و پرداخت شد؛ نوبت بیمار جابه‌جا شد؛ بحث «من گفتم، تو گفتی» شروع شد. برچسب پایانی: «کد تنها کافی نیست». |
| CR-004-07 | FAIL | قاعدهٔ اتاق پرونده: «رنگ را با کد و تصویر مرجع ببند» چهار قدم زیر آن: ۰۱ کد — کد رنگ روی همان نسخهٔ معتبر پرونده ثبت شود؛ ۰۲ تصویر — عکس مرجع به خود پرونده پیوست شود، نه به گالری گوشی؛ ۰۳ شرایط — اگر نور یا شرایط عکس مهم است، همان‌جا توضیح داده شود؛ ۰۴ تأیید — تأیید نهایی رنگ روی پرونده ثبت شود، نه فقط در تماس. |
| CR-004-08 | FAIL | ثبت در Morvariz، روی همان پرونده: اگر روی پرونده بود، کد رنگ، عکس مرجع و تأیید نهایی کنار هم می‌ماندند. خط زمانی: ۱۰:۴۰ کلینیک «کد A2 ثبت شد» (برچسب رنگ)؛ ۱۰:۴۱ کلینیک «عکس مرجع پیوست شد» (برچسب فایل)؛ ۱۰:۴۵ تکنسین «عکس را دید و سؤال پرسید» (برچسب بررسی)؛ ۱۱:۰۰ کلینیک «تأیید نهایی ثبت شد» (برچسب تأیید). مرجع رنگ جای گالری شخصی، روی خود پرونده است. |
| CR-004-09 | FAIL | کارت میز برای بُردن و چسباندن: «قبل از ساخت، مرجع رنگ را این‌طور ببند.» چهار خط برای چک‌کردن: کد رنگ روی نسخهٔ فعال ثبت است؛ عکس مرجع به همان پرونده پیوست شده؛ نور و شرایط عکس توضیح داده شده؛ تأیید نهایی رنگ روی پرونده ثبت است. |
| CR-004-10 | GAP | پایان پرونده: ««همان قبلی» مرجع نیست؛ کد و تصویر مرجع‌اند.» این را برای تیمی بفرست که رنگ را فقط تلفنی تأیید می‌کند. پروندهٔ بعدی: ترخیص با یک هشدار. |
| CR-005-01 | GAP | جلد پروندهٔ ۰۰۵، بخش کنترل کیفیت و ترخیص: «ترخیص با یک هشدار» هفت بررسی از هشت آماده بود؛ یک هشدار تولید هنوز باز بود. کسی نمی‌خواست دیده شود. تصویر جلد: حلقهٔ امتیاز ۷/۸ بررسی‌شده کنار مثلث هشدار. اسلاید ۱ از ۱۰؛ سناریوی نمایشی با داده‌های ساختگی. |
| CR-005-02 | FAIL | صحنهٔ آغازین ساعت ۲۰:۰۵ (شروع پرونده · شب)، مسیر اتاق کنترل کیفیت: کار به مرحلهٔ ترخیص رسیده. مغایرت بزرگی نیست، اما یک هشدار تولید باز است. تصمیم درست پاک‌کردن هشدار نیست؛ هشدار باید روی خود تصمیم بماند و بعد تصمیم با نام تصمیم‌گیرنده ثبت شود. سه خط گفت‌وگو: مسئول کیفیت «بقیه‌اش آماده است؛ هشدار را برداریم؟»؛ مدیر فنی «نه. بنویس چرا باقی است و چه کسی تصمیم می‌گیرد»؛ مسئول کیفیت «پس ترخیص با هشدار ثبت می‌شود». |
| CR-005-03 | FAIL | سند ۱ (کارت آمادگی ترخیص): «هفت بررسی تأیید شده، یک هشدار باز» (کارت نمایشی — بدون اطلاعات بیمار)، برچسب «آماده با هشدار». ردیف‌های سند: بررسی‌شده یعنی هفت از هشت؛ هشدار باز یعنی یک مورد تولید؛ تأیید نهایی یعنی در انتظار تصمیم؛ تصمیم ثبت‌شده یعنی ثبت نشده — در انتظار تصمیم. تصویر: حلقهٔ ۷/۸ با متن «۷ بررسی تأیید؛ ۱ هشدار باز — پنهان نمی‌شود». یادداشت‌های روی سند: هشدار باقی‌مانده روی تصمیم می‌ماند؛ هشدار را برای تمیزیِ صفحه پنهان نکن. |
| CR-005-04 | FAIL | سند ۲ (دو نوع ترخیص): مقایسهٔ «ترخیص با هشدار پنهان» (تیک خاموش) در برابر «ترخیص با هشدار ثبت‌شده» (تصمیم روشن) با علامت ≠؛ ترتیب خواندن از راست به چپ. وضعیت هشدار: «حذف‌شده از دید» در برابر «باز و قابل مشاهده»؛ دلیل تصمیم: «ثبت نشده» در برابر «روی پرونده نوشته شده»؛ تصمیم‌گیرنده: «نامعلوم» در برابر «مشخص و ثبت‌شده». نتیجه: «هشدار پنهان، ریسک را به مرحلهٔ بعد منتقل می‌کند». همه‌چیز را تیک بزنی ترخیص نشده‌ای؛ وضعیت را معلوم کن، بعد تصمیم بگیر. |
| CR-005-05 | FAIL | نقشهٔ علت: فشار تحویل باعث شد هشدار به‌جای ثبت‌شدن، از صفحه حذف شود. زنجیره: ۰۱ بازرسی (هفت مورد تأیید)، سپس ۰۲ هشدار تولید (باز و بی‌تصمیم)، سپس ۰۳ ترخیص شتاب‌زده (هشدار پنهان شد)، سپس ۰۴ تحویل (ریسک منتقل شد). مرحلهٔ قطع‌شده در زنجیره با ضربدر مشخص شده است. نقطهٔ شکست: بین هشدار و تصمیم، ثبت دلیل و مسئولیت جا افتاد جمع‌بندی پایین اسلاید: «هشدارِ باز را با دلیل ثبت کن، بعد ترخیص کن». |
| CR-005-06 | FAIL | پوستر هزینهٔ واقعی با واژهٔ بزرگ «ریسک پنهان»: هشداری که از صفحه پاک شود، از واقعیت پاک نمی‌شود؛ فقط دیرتر پیدا می‌شود. سه اثرِ فهرست‌شده: دلیلِ ترخیص روشن نیست که چه کسی تصمیم گرفت؛ مسئولیت بین تیم‌ها گم شد؛ بازگشت کار بعد از تحویل گران‌تر شد. برچسب پایانی: «شفافیت = تصمیم قابل دفاع». |
| CR-005-07 | FAIL | قاعدهٔ اتاق پرونده: «هشدار را پاک نکن؛ تصمیم را ثبت کن» سه قدم زیر آن: ۰۱ ببین — همهٔ بررسی‌ها را از روی واقعیت‌های همان پرونده ارزیابی کن؛ ۰۲ نگه دار — هشدار باقی‌مانده روی تصمیم بماند، حتی اگر تحویل فوری باشد؛ ۰۳ بنویس — دلیل تصمیم و نام تصمیم‌گیرنده روی پرونده ثبت شود. |
| CR-005-08 | FAIL | ثبت در Morvariz، روی همان پرونده: ترخیص از بررسی‌های همان پرونده خوانده می‌شود و هشدار باز، جای خودش را روی تصمیم نگه می‌دارد. خط زمانی: ۱۹:۴۰ بازرسی «بررسی‌ها ثبت شد؛ هفت مورد تأیید» (برچسب بازرسی)؛ ۱۹:۵۲ مدیر فنی «هشدار تولید باز علامت خورد» (برچسب هشدار)؛ ۲۰:۰۵ مسئول کیفیت «تصمیم: آماده با هشدار؛ دلیل ثبت شد» (برچسب تصمیم)؛ ۲۰:۰۶ پرونده «تصمیم و هشدار قابل ردیابی ماند» (برچسب ثبت). هشدار روی تصمیم می‌ماند تا بعداً معلوم باشد چه چیزی دیده شد. |
| CR-005-09 | FAIL | کارت میز برای بُردن و چسباندن: «قبل از زدن مهر ترخیص، این چهار خط را چک کن.» چهار خط برای چک‌کردن: همهٔ بررسی‌های لازم ثبت شده‌اند؛ هشدارهای باز پنهان نشده‌اند؛ دلیل ترخیص روی پرونده نوشته شده؛ نام تصمیم‌گیرنده مشخص است. |
| CR-005-10 | GAP | پایان پرونده: «ترخیص یک تصمیم است، نه یک تیک.» این را برای مسئول کیفیت یا مدیر فنی لابراتوار بفرست. پروندهٔ بعدی: تحویل بی‌امضا. |
| CR-006-01 | GAP | جلد پروندهٔ ۰۰۶، بخش ارسال و تحویل: «تحویل بی‌امضا» تنها چیزی که در پرونده نوشته شده بود: «فرستادیم». نه روشی، نه کدی، نه نامی. تصویر جلد: جعبهٔ پستی با فلش نقطه‌چین و برچسب بارکد. اسلاید ۱ از ۱۰؛ سناریوی نمایشی با داده‌های ساختگی. |
| CR-006-02 | FAIL | صحنهٔ آغازین ساعت ۱۳:۳۰ (شروع پرونده · ظهر)، مسیر پذیرش به کلینیک: کلینیک می‌گوید بسته نرسیده. لابراتوار می‌گوید تحویل داده. هیچ‌کدام دروغ نمی‌گویند؛ فقط هیچ‌جا نوشته نشده کدام سفارش، با کدام روش، به دست چه کسی رسید و چه زمانی. سه خط گفت‌وگو: کلینیک «بسته‌ای به ما نرسیده»؛ پذیرش «ما فرستادیم؛ پیک برد»؛ کلینیک «کدام پیک؟ کد رهگیری کجاست؟». |
| CR-006-03 | FAIL | سند ۱ (برچسب ارسال): «محموله رفته، ولی نشانش نمانده» (برچسب نمایشی — بدون اطلاعات بیمار)، برچسب «ناقص». ردیف‌های سند: روش ارسال یعنی پیک — ثبت نشده؛ کد رهگیری یعنی خالی؛ تحویل‌گیرنده یعنی «یک نفر»؛ زمان تحویل یعنی تقریبی، تلفنی. تصویر: مراحل پیش‌نویس و آماده تیک‌خورده، مرحلهٔ «در مسیر؟» با علامت سؤال و مرحلهٔ تحویل. یادداشت‌های روی سند: «فرستادیم» یک شاهد قابل پیگیری نیست؛ کد رهگیری روی همان پرونده می‌ماند. |
| CR-006-04 | FAIL | سند ۲ (دو نوع تحویل): مقایسهٔ ««فرستادیم»» (شفاهی) در برابر «چرخهٔ ثبت‌شدهٔ ارسال» (روی پرونده) با علامت ≠؛ ترتیب خواندن از راست به چپ. روش ارسال: «معلوم نیست» در برابر «ثبت‌شده»؛ کد رهگیری: «ندارد» در برابر «پیوست همان ارسال»؛ تحویل‌گیرنده: ««یک نفر»» در برابر «نام و نقش مشخص»؛ وضعیت: «در حافظهٔ پذیرش» در برابر «روی چرخهٔ ارسال». نتیجه: «تحویل ثبت‌نشده، پرونده را باز نگه می‌دارد». پیش‌نویس، آماده، در مسیر، تحویل‌شده؛ به‌اضافهٔ برگشت یا ناموفق. |
| CR-006-05 | FAIL | نقشهٔ علت: خروج بسته از لابراتوار بدون ثبت روی پرونده، آن را از تاریخچه حذف کرد. زنجیره: ۰۱ آماده‌سازی (بسته بسته‌بندی شد)، سپس ۰۲ تحویل به پیک (بدون ثبت روش و کد)، سپس ۰۳ در مسیر (خارج از پرونده)، سپس ۰۴ اختلاف دریافت (کلینیک و لابراتوار). مرحلهٔ قطع‌شده در زنجیره با ضربدر مشخص شده است. نقطهٔ شکست: بین خروج از لابراتوار و تحویل، هیچ ردی روی پرونده ثبت نشد جمع‌بندی پایین اسلاید: «ثبت‌نشده یعنی تمام‌نشده». |
| CR-006-06 | FAIL | پوستر هزینهٔ واقعی با واژهٔ بزرگ «بی‌نشان»: وقتی بسته‌ای نشان ندارد، هر دو تیم در تاریکی دنبال مسئول می‌گردند. سه اثرِ فهرست‌شده: پیگیری به تماس‌های تلفنی افتاد؛ کار دوباره ساخته یا دیر تحویل شد؛ اعتماد به فرایند ارسال تضعیف شد. برچسب پایانی: «رد پای بسته = آرامش دو تیم». |
| CR-006-07 | FAIL | قاعدهٔ اتاق پرونده: «تحویل تا ثبت نشود، تمام نشده است» چهار قدم زیر آن: ۰۱ چرخه — وضعیت ارسال حرکت کند: پیش‌نویس، آماده، در مسیر، تحویل‌شده؛ ۰۲ نشان — روش ارسال و کد رهگیری روی همان پرونده ثبت شود؛ ۰۳ آدم — مسئول تحویل و دریافت‌کنندهٔ بسته معلوم باشد؛ ۰۴ استثنا — برگشت یا تحویل ناموفق هم روی همان چرخه ثبت شود. |
| CR-006-08 | FAIL | ثبت در Morvariz، روی همان پرونده: ارسال یک چرخهٔ صریح دارد و هر مرحله‌اش با مسئول و زمان روی همان پرونده می‌ماند. خط زمانی: ۱۲:۱۰ تولید «محموله پیش‌نویس شد» (برچسب پیش‌نویس)؛ ۱۲:۲۵ انبار «آمادهٔ ارسال شد» (برچسب آماده)؛ ۱۲:۴۰ پیک «روش ارسال و کد رهگیری ثبت شد» (برچسب در مسیر)؛ ۱۳:۱۵ کلینیک «دریافت تأیید شد» (برچسب تحویل). پرونده تا تحویل ثبت‌شده بسته نمی‌شود. |
| CR-006-09 | FAIL | کارت میز برای بُردن و چسباندن: «قبل از تحویل بسته به پیک، این چهار خط را کامل کن.» چهار خط برای چک‌کردن: روش ارسال روی پرونده ثبت است؛ کد رهگیری به همان محموله وصل است؛ نام و نقش تحویل‌گیرنده نوشته شده؛ وضعیت «تحویل‌شده» فقط با تأیید دریافت ثبت می‌شود. |
| CR-006-10 | GAP | پایان پرونده: «پرونده تا تحویل ثبت‌شده باز است.» این را برای پذیرش و انبار لابراتوار بفرست. پروندهٔ بعدی: فاکتور بی‌شاهد. |
| CR-007-01 | GAP | جلد پروندهٔ ۰۰۷، بخش مالی و صورت‌حساب: «فاکتور بی‌شاهد» مانده روی یک جدول دستی بود؛ صورت‌حساب در سامانه تاریخ دیگری داشت. تصویر جلد: رسید/فاکتور دندانه‌دار با تیک و برچسب «مانده؟». اسلاید ۱ از ۱۰؛ سناریوی نمایشی با داده‌های ساختگی. |
| CR-007-02 | FAIL | صحنهٔ آغازین ساعت ۱۰:۰۵ (شروع پرونده · صبح)، مسیر اتاق مالی: در نگاه اول همه‌چیز درست است. اما مبلغی که به‌عنوان مانده در جدول شخصی نوشته شده، با صورت‌حساب‌های صادرشده نمی‌خواند. پیش‌بینی نقد هم برآورد است؛ وقتی این مرز پنهان بماند، تصمیم روی عدد لرزان گرفته می‌شود. سه خط گفت‌وگو: مالی «در جدول من مانده بیشتر است»؛ مدیر «صورت‌حساب صادرشده چه می‌گوید؟»؛ مالی «صورت‌حساب یک پرداخت نیمه را نشان می‌دهد». |
| CR-007-03 | FAIL | سند ۱ (صورت‌حساب): «جدول دستی با صورت‌حساب نمی‌خواند» (صورت‌حساب نمایشی — مبالغ ساختگی)، برچسب «نیازمند تطبیق». ردیف‌های سند: صورت‌حساب یعنی صادرشده — نمونه؛ پرداخت یعنی نیمه‌پرداخت؛ مانده در جدول دستی یعنی با سامانه اختلاف دارد؛ پیش‌بینی نقد یعنی برآورد است، نه ماندهٔ قطعی. تصویر: سه کارت صورت‌حساب صادرشده، جدول دستی (برجسته) و پیش‌بینی نقد. یادداشت‌های روی سند: مرز برآورد و ماندهٔ قطعی باید معلوم باشد؛ هر عدد باید به یک صورت‌حساب وصل باشد. |
| CR-007-04 | FAIL | سند ۲ (دو منبع برای یک عدد): مقایسهٔ «جدول دستی» (حافظه) در برابر «صورت‌حساب‌های سامانه» (سند) با علامت ≠؛ ترتیب خواندن از راست به چپ. منبع مانده: «فایل شخصی» در برابر «صورت‌حساب صادرشده»؛ پرداخت نیمه: «ثبت نشده» در برابر «روی همان صورت‌حساب»؛ پیش‌بینی نقد: «با مانده قاطی شده» در برابر «جدا و با مرز مشخص». نتیجه: «عدد بی‌سند، تصمیم را لرزان می‌کند». پیش‌بینی نقد از وقایع می‌آید، اما برآورد است؛ نه ماندهٔ قطعی. |
| CR-007-05 | FAIL | نقشهٔ علت: وقایع مالی از پرونده و صورت‌حساب جدا شدند و در جدول شخصی زندگی کردند. زنجیره: ۰۱ سفارش (کار تحویل‌شده)، سپس ۰۲ صورت‌حساب (صادرشده در سامانه)، سپس ۰۳ جدول شخصی (پرداخت ناقص ثبت شد)، سپس ۰۴ تصمیم مالی (روی عدد ناهمخوان). مرحلهٔ قطع‌شده در زنجیره با ضربدر مشخص شده است. نقطهٔ شکست: بین صورت‌حساب و تصمیم مالی، یک منبع موازی و بی‌سند ساخته شد جمع‌بندی پایین اسلاید: «تصمیم مالی خانهٔ دیگری پیدا کرد: جدول شخصی». |
| CR-007-06 | FAIL | پوستر هزینهٔ واقعی با واژهٔ بزرگ «عدد معلق»: وقتی مانده و برآورد قاطی شوند، نه وصول قابل پیگیری است و نه برنامه‌ریزی قابل دفاع. سه اثرِ فهرست‌شده: پیگیری پرداخت روی عدد اشتباه رفت؛ پیش‌بینی با ماندهٔ قطعی قاطی شد؛ اعتماد به گزارش مالی کم شد. برچسب پایانی: «برآورد ≠ مانده». |
| CR-007-07 | FAIL | قاعدهٔ اتاق پرونده: «مالی را از صورت‌حساب بخوان، نه از حافظه» سه قدم زیر آن: ۰۱ سند — هر عدد به یک صورت‌حساب صادرشده وصل باشد؛ ۰۲ پرداخت — پرداخت‌های نیمه و مانده روی همان صورت‌حساب ثبت شوند؛ ۰۳ مرز — پیش‌بینی نقد از ماندهٔ قطعی جدا و برچسب «برآورد» داشته باشد. |
| CR-007-08 | FAIL | ثبت در Morvariz، روی همان پرونده: صورت‌حساب‌ها، پرداخت‌ها و مانده کنار همان پرونده می‌مانند و پیش‌بینی نقد مرز خودش را می‌گوید. خط زمانی: ۹:۲۰ سفارش «کار تحویل شد» (برچسب تحویل)؛ ۹:۳۵ مالی «صورت‌حساب صادر شد» (برچسب صورت‌حساب)؛ ۱۰:۰۰ مشتری «پرداخت نیمه ثبت شد» (برچسب پرداخت)؛ ۱۰:۰۵ مدیریت «مانده و برآورد جدا گزارش شد» (برچسب گزارش). مرز «برآورد» و «ماندهٔ قطعی» روی گزارش معلوم است. |
| CR-007-09 | FAIL | کارت میز برای بُردن و چسباندن: «قبل از گزارش مالی، این چهار خط را چک کن.» چهار خط برای چک‌کردن: هر مبلغ به یک صورت‌حساب صادرشده وصل است؛ پرداخت‌های نیمه روی همان صورت‌حساب ثبت شده‌اند؛ پیش‌بینی نقد جدا از ماندهٔ قطعی نوشته شده؛ مرز «برآورد» روی گزارش معلوم است. |
| CR-007-10 | GAP | پایان پرونده: «برآورد، برآورد است؛ مانده باید سند داشته باشد.» این را برای تیم مالی یا مدیر لابراتوار بفرست. پروندهٔ بعدی: قفسهٔ خالی. |
| CR-008-01 | GAP | جلد پروندهٔ ۰۰۸، بخش انبار و ردیابی مواد: «قفسهٔ خالی» بلوک زیرکونیا روی قفسه بود، اما معلوم نبود از کدام لات است و برای کدام پرونده رزرو شده. تصویر جلد: قفسهٔ سه‌طبقه با برچسب‌های LOT و خانهٔ خالی رزرو. اسلاید ۱ از ۱۰؛ سناریوی نمایشی با داده‌های ساختگی. |
| CR-008-02 | FAIL | صحنهٔ آغازین ساعت ۱۵:۴۰ (شروع پرونده · عصر)، مسیر انبار به میز ساخت: تکنسین برای کار فوری دنبال بلوک مناسب است. قفسه یکی دارد، ولی همان بلوک برای پروندهٔ دیگری کنار گذاشته شده و این رزرو جایی ثبت نشده. نتیجه: یا سفارش فوری می‌خوابد یا بلوک دیگری بی‌دلیل باز می‌شود. سه خط گفت‌وگو: تکنسین «روی قفسه یک بلوک هست»؛ انبار «آن را برای کار دیگری کنار گذاشته‌اند»؛ تکنسین «کجا نوشته شده؟ هیچ‌جا». |
| CR-008-03 | FAIL | سند ۱ (کارت موجودی): «قلم روی قفسه هست، خانه‌اش معلوم نیست» (کارت نمایشی — کدها ساختگی)، برچسب «رزرو نشده». ردیف‌های سند: قلم یعنی بلوک زیرکونیا (نمونه)؛ موجودی فیزیکی یعنی روی قفسه؛ رزرو برای پرونده یعنی ثبت نشده؛ شمارهٔ لات یعنی روی برچسب، جدا از پرونده. تصویر: بارکد و برچسب LOT / DEMO-08 روی سند. یادداشت‌های روی سند: موجودی روی قفسه ≠ موجودی قابل اتکا؛ بدون رزرو، دو سفارش سر یک قلم دعوا دارند. |
| CR-008-04 | FAIL | سند ۲ (دو نوع موجودی): مقایسهٔ «قفسهٔ بدون رزرو» (شمارش چشمی) در برابر «موجودی قابل ردیابی» (روی پرونده) با علامت ≠؛ ترتیب خواندن از راست به چپ. لات و شماره: «فقط روی برچسب» در برابر «به قلم و پرونده وصل»؛ رزرو: «در ذهن انباردار» در برابر «ثبت برای پرونده»؛ خروج قلم: «بدون ثبت» در برابر «با مسئول و زمان». نتیجه: «موجودیِ بدون رزرو، قابل واگذاری نیست». هر قلم باید معلوم کند برای کدام پرونده کنار گذاشته شده است. |
| CR-008-05 | FAIL | نقشهٔ علت: رزرو در ذهن انباردار ماند و قفسه فقط شکل فیزیکی موجودی را نشان داد. زنجیره: ۰۱ دریافت مواد (لات روی برچسب)، سپس ۰۲ چیدن روی قفسه (بدون رزرو)، سپس ۰۳ سفارش فوری (دو دست سر یک قلم)، سپس ۰۴ توقف یا دورریز (بلوک دوم بی‌دلیل باز شد). مرحلهٔ قطع‌شده در زنجیره با ضربدر مشخص شده است. نقطهٔ شکست: بین قفسه و سفارش، رزرو و مصرف به پرونده وصل نشد. |
| CR-008-06 | FAIL | پوستر هزینهٔ واقعی با واژهٔ بزرگ «توقف خط»: موجودیِ دیده‌نشده، یا کار فوری را می‌خواباند یا مواد را بی‌دلیل هدر می‌دهد. سه اثرِ فهرست‌شده: سفارش فوری پشت رزرو ثبت‌نشده ماند؛ بلوک دیگری بی‌دلیل باز شد؛ ردیابی لات و هزینه سخت شد. برچسب پایانی: «قفسه + پرونده = موجودی واقعی». |
| CR-008-07 | FAIL | قاعدهٔ اتاق پرونده: «هر قلم روی قفسه باید خانه‌ای روی پرونده داشته باشد» سه قدم زیر آن: ۰۱ لات — هویت قلم و شمارهٔ لات از لحظهٔ دریافت ثبت شود؛ ۰۲ رزرو — کنارگذاشتن قلم برای یک پرونده روی همان پرونده ثبت شود؛ ۰۳ خروج — مصرف با مسئول، زمان و پروندهٔ مربوط ثبت شود. |
| CR-008-08 | FAIL | ثبت در Morvariz، روی همان پرونده: موجودی، رزرو و مصرف به پرونده و لات وصل می‌مانند تا قفسه با سیستم یکی بماند. خط زمانی: ۰۸:۱۵ انبار «دریافت قلم و لات ثبت شد» (برچسب دریافت)؛ ۱۵:۳۰ تکنسین «رزرو برای پروندهٔ نمایشی ثبت شد» (برچسب رزرو)؛ ۱۵:۴۰ انبار «قفسه: رزرو فعال را نشان می‌دهد» (برچسب موجودی)؛ ۱۶:۱۰ تولید «خروج قلم با مسئول و زمان ثبت شد» (برچسب مصرف). لات، رزرو و مصرف روی یک زنجیرهٔ قابل ردیابی می‌مانند. |
| CR-008-09 | FAIL | کارت میز برای بُردن و چسباندن: «قبل از برداشتن قلم از قفسه، این چهار خط را چک کن.» چهار خط برای چک‌کردن: قلم و شمارهٔ لات روی برچسب و سیستم یکی است؛ معلوم است برای کدام پرونده رزرو شده؛ خروج قلم با نام مسئول ثبت می‌شود؛ موجودی فیزیکی با موجودی سیستم تطبیق دارد. |
| CR-008-10 | GAP | پایان پرونده: «موجودی روی قفسه، موجودی قابل اتکا نیست؛ موجودیِ ردیابی‌شده است.» این را برای انباردار و مدیر تولید لابراتوار بفرست. سریال ادامه دارد؛ پروندهٔ ۰۰۹ در راه است. |
| CR-009-01 | GAP | جلد پروندهٔ ۰۰۹، بخش تجهیزات و کالیبراسیون: «دستگاهی که خوابید» دستگاه خاموش شد؛ نه کسی خبر داشت، نه معلوم بود کدام کارها روی آن منتظرند. تصویر جلد: طرح خطی دستگاه میلینگ با نشان ساعت و فلش. اسلاید ۱ از ۱۰؛ سناریوی نمایشی با داده‌های ساختگی. |
| CR-009-02 | FAIL | صحنهٔ آغازین ساعت ۰۸:۱۰ (شروع پرونده · صبح)، مسیر اتاق تولید: میلینگ روشن می‌شود، خطای کالیبراسیون می‌دهد و خاموش می‌شود. مسئول تولید می‌پرسد آخرین سرویس کِی بوده و کدام سفارش‌ها منتظر همین دستگاه‌اند؛ جواب بین دو نفر پخش است. سه خط گفت‌وگو: تکنسین «دستگاه روشن نمی‌شود»؛ مسئول تولید «آخرین کالیبراسیون کِی بود؟»؛ پذیرش «چه کارهایی الان روی این دستگاه بودند؟». |
| CR-009-03 | FAIL | سند ۱ (کارت دستگاه): «دستگاه از خط خارج شد» (کارت تجهیزات نمایشی)، برچسب «خارج از سرویس». ردیف‌های سند: دستگاه یعنی میلینگ واحد ۱ (نمونه)؛ وضعیت یعنی خارج از سرویس؛ کالیبراسیون یعنی تاریخ گذشته؛ کارهای متأثر یعنی در صف ثبت نشده. تصویر: نوار مراحل فعال، کالیبراسیون گذشته، خارج از سرویس، بازگشت به خط که دو مرحلهٔ اول پررنگ‌اند. یادداشت‌های روی سند: تاریخ سرویس روی برچسب دستگاه کافی نیست؛ کارهای وابسته باید همان‌جا معلوم باشند. |
| CR-009-04 | FAIL | سند ۲ (دو جای نگه‌داشتن وضعیت): مقایسهٔ «دفترچهٔ کاغذی دستگاه» (پراکنده) در برابر «کارت زندهٔ تجهیزات» (روی پرونده) با علامت ≠؛ ترتیب خواندن از راست به چپ. وضعیت دستگاه: «روی برچسب» در برابر «فعال / خارج از سرویس»؛ آخرین سرویس: «در ذهن مسئول» در برابر «با تاریخ ثبت‌شده»؛ کارهای وابسته: «با تماس پیدا می‌شوند» در برابر «از صف قابل دیدن»؛ مسئول بازگشت: «نامعلوم» در برابر «مشخص». نتیجه: «دستگاه که می‌خوابد، کارهای پشتش هم می‌خوابند». توقف یک دستگاه وقتی گران می‌شود که ندانی کدام کارها منتظرش هستند. |
| CR-009-05 | FAIL | نقشهٔ علت: خاموشی دستگاه وقتی بحران شد که کارهای وابسته به آن جایی ثبت نشده بودند. زنجیره: ۰۱ کار روزمره (دستگاه فعال)، سپس ۰۲ سرویس عقب‌افتاده (فقط روی برچسب)، سپس ۰۳ خاموشی ناگهانی (خطای کالیبراسیون)، سپس ۰۴ صف متوقف (کارها روی زمین). مرحلهٔ قطع‌شده در زنجیره با ضربدر مشخص شده است. نقطهٔ شکست: بین سرویس عقب‌افتاده و خاموشی، هیچ هشداری روی پرونده نبود جمع‌بندی پایین اسلاید: «دستگاه و کارهای وابسته باید در یک نگاه دیده شوند». |
| CR-009-06 | FAIL | پوستر هزینهٔ واقعی با واژهٔ بزرگ «خط خوابید»: یک دستگاه خاموش فقط یک ماشین نیست؛ صف کارهای پشت آن هم روی زمین می‌ماند. سه اثرِ فهرست‌شده: تکنسین از کار بی‌کار شد؛ تحویل سفارش‌های وابسته عقب افتاد؛ پذیرش دنبال جواب تلفنی ماند. برچسب پایانی: «توقف دستگاه = توقف جریان کار». |
| CR-009-07 | FAIL | قاعدهٔ اتاق پرونده: «دستگاهِ خارج از سرویس را با کارهای وابسته‌اش ثبت کن» چهار قدم زیر آن: ۰۱ وضعیت — فعال یا خارج از سرویس روی کارت تجهیزات معلوم باشد؛ ۰۲ تاریخ — آخرین سرویس و کالیبراسیون با تاریخ ثبت شود؛ ۰۳ وابستگی — کارهایی که منتظر این دستگاه‌اند روی صف علامت بخورند؛ ۰۴ بازگشت — مسئول و زمان تقریبی بازگشت به خط مشخص باشد. |
| CR-009-08 | FAIL | ثبت در Morvariz، روی همان پرونده: وضعیت دستگاه، کالیبراسیون و کارهای وابسته کنار هم می‌مانند تا توقف قابل پیگیری باشد. خط زمانی: ۰۸:۱۰ تکنسین «خطای کالیبراسیون ثبت شد» (برچسب هشدار)؛ ۰۸:۱۲ مسئول تولید «دستگاه خارج از سرویس شد» (برچسب وضعیت)؛ ۰۸:۱۵ پذیرش «کارهای وابسته علامت خوردند» (برچسب صف)؛ ۰۸:۲۰ سرویس «درخواست و مسئول پیگیری ثبت شد» (برچسب پیگیری). توقف دستگاه هم روی پرونده دیده می‌شود، نه فقط روی درب اتاق. |
| CR-009-09 | FAIL | کارت میز برای بُردن و چسباندن: «قبل از اتکا به یک دستگاه، این چهار خط را چک کن.» چهار خط برای چک‌کردن: وضعیت فعال یا خارج از سرویس معلوم است؛ تاریخ سرویس و کالیبراسیون ثبت است؛ کارهای وابسته به دستگاه قابل دیدن‌اند؛ مسئول بازگشت به خط مشخص است. |
| CR-009-10 | GAP | پایان پرونده: «دستگاه خاموش، کارهای پشتش را هم خاموش می‌کند.» این را برای مسئول تولید و تکنسین ارشد بفرست. پروندهٔ بعدی: قیمت را بعد از کار گفتیم. |
| CR-010-01 | GAP | جلد پروندهٔ ۰۱۰، بخش قیمت‌گذاری و قرارداد: «قیمت را بعد از کار گفتیم» «قیمت همان قبلی است» تا وقتی فاکتور آمد؛ بعد معلوم شد دو ردیف خارج از توافق بوده. تصویر جلد: کارت قیمت آویزان با نوشتهٔ «قیمت؟». اسلاید ۱ از ۱۰؛ سناریوی نمایشی با داده‌های ساختگی. |
| CR-010-02 | FAIL | صحنهٔ آغازین ساعت ۱۱:۱۵ (شروع پرونده · ظهر)، مسیر مالی به کلینیک: کار تحویل شده. فاکتور دو ردیف اضافه دارد: تغییر متریال و تحویل فوری. دکتر می‌گوید این‌ها را قبول نکرده و لابراتوار می‌گوید شفاهی هماهنگ شده. قیمت پایه از اول روی پرونده نبوده. سه خط گفت‌وگو: دکتر «این دو ردیف را قبول نکردم»؛ مالی «شفاهی هماهنگ شده بود»؛ پذیرش «قیمت پایه کجا ثبت شده بود؟». |
| CR-010-03 | FAIL | سند ۱ (فاکتور): «فاکتور دو ردیف بیشتر دارد» (فاکتور نمایشی — مبالغ ساختگی)، برچسب «دو ردیف اختلافی». ردیف‌های سند: قیمت پایه یعنی فقط در پیام شخصی؛ تغییر متریال یعنی خارج از توافق نوشته‌شده؛ تحویل فوری یعنی شفاهی، بدون تأییدیه؛ تأییدکننده یعنی نامعلوم. یادداشت‌های روی سند: قیمت شفاهی، وقتی فاکتور می‌آید قیمت نیست؛ هر ردیف باید به توافق یا قرارداد وصل باشد. |
| CR-010-04 | FAIL | سند ۲ (دو نوع توافق قیمت): مقایسهٔ «قیمت شفاهی» (حافظه) در برابر «قیمت روی پرونده» (سند) با علامت ≠؛ ترتیب خواندن از راست به چپ. قیمت پایه: ««همان قبلی»» در برابر «از کاتالوگ/قرارداد»؛ تغییر متریال: «بعد از کار معلوم شد» در برابر «قبل از شروع تأیید شد»؛ تحویل فوری: «شفاهی» در برابر «ردیف مشخص با تأیید»؛ صورت‌حساب نهایی: «غافلگیری در فاکتور» در برابر «قابل تطبیق با توافق». نتیجه: «فاکتوری که سند ندارد، دعوا دارد». قیمت و دامنهٔ کار باید قبل از شروع، نه بعد از تحویل، روی پرونده بسته شود. |
| CR-010-05 | FAIL | نقشهٔ علت: توافق قیمت از پرونده جدا بود و فقط بعد از تحویل سر فاکتور پیدا شد. زنجیره: ۰۱ سفارش شفاهی («مثل قبلی»)، سپس ۰۲ تغییر حین کار (متریال و فوریت)، سپس ۰۳ فاکتور (ردیف‌های اضافه)، سپس ۰۴ اختلاف (کلینیک و لابراتوار). مرحلهٔ قطع‌شده در زنجیره با ضربدر مشخص شده است. نقطهٔ شکست: بین سفارش و فاکتور، توافق قیمت روی پرونده ثبت نشده بود جمع‌بندی پایین اسلاید: «قیمت و دامنهٔ کار را قبل از شروع روی پرونده ببند». |
| CR-010-06 | FAIL | پوستر هزینهٔ واقعی با واژهٔ بزرگ «فاکتور سؤال‌دار»: وقتی قیمت روی پرونده نیست، هر ردیف فاکتور به یک مذاکره تبدیل می‌شود. سه اثرِ فهرست‌شده: پرداخت فاکتور معلق ماند؛ اعتماد کلینیک به عددها کم شد؛ وقت مالی و پذیرش صرف دفاع شد. برچسب پایانی: «قیمت بدون سند = دعوای بعدی». |
| CR-010-07 | FAIL | قاعدهٔ اتاق پرونده: «قیمت و دامنهٔ کار را قبل از شروع روی پرونده ببند» سه قدم زیر آن: ۰۱ پایه — قیمت پایه از کاتالوگ یا قرارداد روی پرونده بیاید؛ ۰۲ تغییر — هر تغییر متریال یا فوریت قبل از شروع تأیید و ثبت شود؛ ۰۳ ردیف — فاکتور فقط ردیف‌هایی را نشان دهد که به توافق وصل‌اند. |
| CR-010-08 | FAIL | ثبت در Morvariz، روی همان پرونده: قرارداد، قیمت پایه و تغییرهای تأییدشده کنار همان پرونده می‌مانند تا فاکتور قابل تطبیق باشد. خط زمانی: ۰۹:۱۰ پذیرش «قیمت پایه از قرارداد روی پرونده نشست» (برچسب قرارداد)؛ ۱۰:۰۲ کلینیک «تغییر متریال پیش از شروع تأیید شد» (برچسب تغییر)؛ ۱۰:۰۵ تولید «کار با دامنهٔ نهایی شروع شد» (برچسب تولید)؛ ۱۱:۱۵ مالی «فاکتور با ردیف‌های قابل تطبیق صادر شد» (برچسب فاکتور). وقتی قیمت روی پرونده باشد، فاکتور فقط آن را نشان می‌دهد؛ چیز جدیدی اضافه نمی‌کند. |
| CR-010-09 | FAIL | کارت میز برای بُردن و چسباندن: «قبل از قبول سفارش، قیمت را با این چهار خط ببند.» چهار خط برای چک‌کردن: قیمت پایه از کاتالوگ یا قرارداد ثبت شده؛ دامنهٔ کار و متریال معلوم است؛ تغییرهای احتمالی و هزینه‌شان از قبل تأیید شده؛ فاکتور نهایی به همین ردیف‌ها وصل است. |
| CR-010-10 | GAP | پایان پرونده: «فاکتوری که سند ندارد، فقط شروع یک مذاکره است.» این را برای مدیر مالی و مسئول پذیرش لابراتوار بفرست. پروندهٔ بعدی: دوباره‌کاری که شمرده نشد. |
| CR-011-01 | GAP | جلد پروندهٔ ۰۱۱، بخش هزینهٔ واقعی کار: «دوباره‌کاری که شمرده نشد» سه بار دوباره ساخته شد؛ زمان و مواد رفت، ولی در هیچ گزارشی نیامد. تصویر جلد: برگه با فلش‌های چرخشی رفت‌وبرگشت. اسلاید ۱ از ۱۰؛ سناریوی نمایشی با داده‌های ساختگی. |
| CR-011-02 | FAIL | صحنهٔ آغازین ساعت ۱۴:۰۰ (شروع پرونده · عصر)، مسیر اتاق تولید: سه کار مشابه پشت سر هم دوباره ساخته شده‌اند. هیچ‌کس نمی‌داند این دوباره‌کاری چقدر زمان و متریال برده، چون فقط در حاشیهٔ برگه‌ها و حافظهٔ تکنسین‌ها ثبت شده. سه خط گفت‌وگو: مدیر «این سه کار چرا دوباره ساخته شدند؟»؛ تکنسین «یکی به‌خاطر تغییر، یکی فایل ناقص»؛ مالی «هزینه‌شان کجا ثبت شده؟». |
| CR-011-03 | FAIL | سند ۱ (برگهٔ دوباره‌کاری): «دوباره‌کاری ثبت شد، هزینه نه» (برگهٔ نمایشی — بدون داده واقعی)، برچسب «بدون هزینه». ردیف‌های سند: کار اول یعنی تغییر شفاهی؛ کار دوم یعنی فایل ناقص؛ کار سوم یعنی علت ثبت‌نشده؛ زمان و مواد یعنی در هیچ گزارشی نیامد. یادداشت‌های روی سند: ثبت «دوباره شد» بدون زمان و مواد، تحلیل نمی‌شود؛ هزینهٔ پنهان، سود واقعی را می‌خورد. |
| CR-011-04 | FAIL | سند ۲ (دو نوع ثبت دوباره‌کاری): مقایسهٔ «فقط تعداد» (حاشیه) در برابر «علت + زمان + مواد» (کارکرد) با علامت ≠؛ ترتیب خواندن از راست به چپ. علت: «یک کلمه در حاشیه» در برابر «دسته‌بندی مشخص»؛ زمان: «تخمینی در ذهن» در برابر «ثبت‌شده روی کار»؛ مواد: «نامعلوم» در برابر «از موجودی کم شده»؛ هزینهٔ نهایی: «دیده نمی‌شود» در برابر «روی پرونده و گزارش». نتیجه: «دوباره‌کاری ثبت‌نشده سود واقعی را پنهان می‌کند». تا وقتی علت، زمان و متریال ثبت نشوند، نمی‌دانی کدام اشتباه واقعاً گران است. |
| CR-011-05 | FAIL | نقشهٔ علت: بازسازی انجام شد اما هیچ ردی از هزینه‌اش روی پرونده نماند. زنجیره: ۰۱ تغییر یا ابهام (شفاهی / فایل)، سپس ۰۲ بازسازی کار (زمان + مواد)، سپس ۰۳ ثبت در حاشیه (بدون زمان و هزینه)، سپس ۰۴ سود پنهان (گزارش ناقص). مرحلهٔ قطع‌شده در زنجیره با ضربدر مشخص شده است. نقطهٔ شکست: بین بازسازی و گزارش، ثبت علت و هزینه جا افتاد جمع‌بندی پایین اسلاید: «هزینه در حاشیه ماند، در پرونده نیامد». |
| CR-011-06 | FAIL | پوستر هزینهٔ واقعی با واژهٔ بزرگ «هزینهٔ پنهان»: دوباره‌کاری اگر شمرده نشود، از صورت مالی حذف نمی‌شود؛ از سود حذف می‌شود. سه اثرِ فهرست‌شده: مواد مصرف‌شده بی‌حساب ماند؛ زمان تکنسین دوباره خرج شد؛ علت واقعی دوباره‌کاری تکرار شد. برچسب پایانی: «دوباره‌کاری = زمان + مواد + فرصت». |
| CR-011-07 | FAIL | قاعدهٔ اتاق پرونده: «هر دوباره‌کاری، یک ردیف هزینه دارد» سه قدم زیر آن: ۰۱ علت — علت دوباره‌کاری با دستهٔ مشخص ثبت شود؛ ۰۲ زمان — زمان اضافه روی همان کار/مرحله ثبت شود؛ ۰۳ مواد — متریال مصرف‌شده از موجودی و هزینه کم شود. |
| CR-011-08 | FAIL | ثبت در Morvariz، روی همان پرونده: دوباره‌کاری روی همان پرونده با علت، زمان و مواد ثبت می‌شود تا هزینهٔ واقعی کار دیده شود. خط زمانی: ۱۰:۱۵ تکنسین «کار برای بازسازی برگشت؛ علت: تغییر شفاهی» (برچسب علت)؛ ۱۰:۲۰ تولید «زمان اضافه روی مرحله ثبت شد» (برچسب زمان)؛ ۱۰:۲۵ انبار «متریال مصرفی ثبت شد» (برچسب مواد)؛ ۱۴:۰۰ مالی «هزینهٔ واقعی کار در گزارش آمد» (برچسب گزارش). دوباره‌کاری هم بخشی از تاریخچهٔ کار است، نه یک یادداشت حاشیه‌ای. |
| CR-011-09 | FAIL | کارت میز برای بُردن و چسباندن: «وقتی کاری دوباره ساخته می‌شود، این چهار چیز را ثبت کن.» چهار خط برای چک‌کردن: علت دوباره‌کاری روشن است؛ زمان اضافه روی همان مرحله ثبت شده؛ متریال مصرفی از موجودی کم شده؛ هزینهٔ واقعی در گزارش کار دیده می‌شود. |
| CR-011-10 | GAP | پایان پرونده: «دوباره‌کاری اگر شمرده نشود، از سود حذف می‌شود.» این را برای مدیر تولید و مالی بفرست. پروندهٔ بعدی: انبار گردی آخر ماه. |
| CR-012-01 | GAP | جلد پروندهٔ ۰۱۲، بخش شمارش و تطبیق انبار: «انبارگردی آخر ماه» قفسه با شمارش جور درآمد؛ ولی هیچ‌کس نمی‌دانست کدام قلم برای کدام پرونده رفته. تصویر جلد: گیره‌تخته با خط‌های شمارش چهارخطی. اسلاید ۱ از ۱۰؛ سناریوی نمایشی با داده‌های ساختگی. |
| CR-012-02 | FAIL | صحنهٔ آغازین ساعت ۱۶:۳۰ (شروع پرونده · پایان ماه)، مسیر انبار: آخر ماه همه‌چیز شمارش می‌شود. عددها با هم می‌خوانند، اما وقتی مدیر می‌پرسد چرا این لات تمام شد و آن یکی نه، جوابی نیست؛ چون خروج‌ها به پرونده وصل نشده‌اند. سه خط گفت‌وگو: انباردار «موجودی فیزیکی با سیستم یکی است»؛ مدیر «پس چرا این لات زودتر تمام شد؟»؛ تکنسین «فقط می‌دانم برداشتم؛ برای کدام کار یادم نیست». |
| CR-012-03 | FAIL | سند ۱ (برگهٔ شمارش): «عددها یکی‌اند، سرنخ‌ها گم» (برگهٔ انبار نمایشی — کدها ساختگی)، برچسب «عدد بدون سرنخ». ردیف‌های سند: موجودی فیزیکی یعنی با سیستم می‌خواند؛ خروج ثبت‌شده یعنی بدون اتصال به پرونده؛ لات یعنی ردیابی کامل نیست؛ اختلاف واقعی یعنی فقط بعد از ماه پیدا می‌شود. تصویر: بارکد و برچسب LOT / DEMO-08 روی سند. یادداشت‌های روی سند: شمارش عددی بدون ردیابی لات یعنی نصف کار؛ مصرف باید به پرونده وصل باشد. |
| CR-012-04 | FAIL | سند ۲ (دو نوع انبارگردی): مقایسهٔ «شمارش عددی» (پایان ماه) در برابر «شمارش + ردیابی لات» (همیشه) با علامت ≠؛ ترتیب خواندن از راست به چپ. موجودی: «عدد روی برگه» در برابر «متصل به لات و پرونده»؛ مصرف: «به پرونده وصل نیست» در برابر «با مسئول و زمان»؛ اختلاف: «آخر ماه کشف می‌شود» در برابر «همان لحظه معلوم است»؛ هزینهٔ قلم: «از گزارش بیرون است» در برابر «روی کار پخش می‌شود». نتیجه: «شمارش عددی به‌تنهایی اختلاف را توضیح نمی‌دهد». موجودی وقتی معنا دارد که بدانی کدام قلم، از کدام لات، برای کدام کار رفته است. |
| CR-012-05 | FAIL | نقشهٔ علت: شمارش پایان ماه فقط عددها را دید، اما مسیر قلم تا پرونده ثبت نشده بود. زنجیره: ۰۱ دریافت (لات روی برچسب)، سپس ۰۲ مصرف (بدون اتصال به پرونده)، سپس ۰۳ شمارش ماه (عدد درست)، سپس ۰۴ سؤال بی‌جواب (کدام لات؟ چرا؟). مرحلهٔ قطع‌شده در زنجیره با ضربدر مشخص شده است. نقطهٔ شکست: بین مصرف روزانه و پرونده، هیچ ربطی ثبت نشده بود جمع‌بندی پایین اسلاید: «مسیر قلم تا پرونده گم شده بود». |
| CR-012-06 | FAIL | پوستر هزینهٔ واقعی با واژهٔ بزرگ «اختلاف آخر ماه»: اختلاف انبار همیشه دزدی نیست؛ خیلی وقت‌ها مصرفی است که به پرونده وصل نشده. سه اثرِ فهرست‌شده: خرید اضافه برای قلمی که «گم» دیده شد؛ هزینهٔ واقعی کارها ناشناخته ماند؛ وقت ماهانه صرف جست‌وجوی کور شد. برچسب پایانی: «عدد بدون ردیابی، گمراه‌کننده است». |
| CR-012-07 | FAIL | قاعدهٔ اتاق پرونده: «مسیر قلم تا پرونده گم شده بود» سه قدم زیر آن: ۰۱ لات — هویت و لات هر قلم از لحظهٔ دریافت ثبت شود؛ ۰۲ مصرف — هر خروج با پرونده، مسئول و زمان ثبت شود؛ ۰۳ تطبیق — عدد شمارش با رزرو و مصرف روزانه مقایسه شود، نه فقط سالانه. |
| CR-012-08 | FAIL | ثبت در Morvariz، روی همان پرونده: موجودی، رزرو، مصرف و لات یک زنجیره‌اند؛ انبارگردی همان زنجیره را تأیید می‌کند. خط زمانی: ۰۸:۰۰ انبار «دریافت قلم و لات ثبت شد» (برچسب دریافت)؛ ۱۱:۳۰ تکنسین «رزرو برای پروندهٔ مشخص» (برچسب رزرو)؛ ۱۴:۱۵ انبار «مصرف با مسئول و زمان ثبت شد» (برچسب مصرف)؛ ۱۶:۳۰ انباردار «موجودی با سیستم تطبیق داده شد» (برچسب تطبیق). اختلاف انبار وقتی کوچک می‌شود که هر خروج از روز اول صاحب داشته باشد. |
| CR-012-09 | FAIL | کارت میز برای بُردن و چسباندن: «قبل از بستن انبارگردی ماه، این چهار خط را چک کن.» چهار خط برای چک‌کردن: موجودی فیزیکی با سیستم تطبیق داده شد؛ مصرف‌های بدون پرونده پیدا و اصلاح شدند؛ لات‌های ناقص یا بدون برچسب مشخص شدند؛ اختلاف‌ها با علت ثبت شده‌اند. |
| CR-012-10 | GAP | پایان پرونده: «اختلاف انبار را با شمارش پیدا می‌کنی؛ علتش را با ردیابی.» این را برای انباردار و مدیر مالی لابراتوار بفرست. دفتر سوم: آدم‌ها و حافظه. |
| CR-013-01 | GAP | جلد پروندهٔ ۰۱۳، بخش دانش و تاریخچهٔ پرونده: «تکنسین جدید، پروندهٔ قدیمی» تکنسین جدید پشت میز نشست؛ پروندهٔ نیمه‌کاره فقط در ذهن نفر قبلی زنده بود. تصویر جلد: برگه با دو کارتک کوچک روی آن. اسلاید ۱ از ۱۰؛ سناریوی نمایشی با داده‌های ساختگی. |
| CR-013-02 | FAIL | صحنهٔ آغازین ساعت ۰۹:۰۰ (شروع پرونده · صبح)، مسیر میز کار جدید: نفر قبلی رفته و پرونده‌ای نیمه‌کاره روی میز مانده. تکنسین جدید تاریخچه، تصمیم‌ها و تماس‌های قبلی را ندارد؛ مجبور است از پذیرش و دکتر بپرسد کار تا کجا رسیده بود. سه خط گفت‌وگو: تکنسین جدید «این کار تا کجا رفته بود؟»؛ پذیرش «من فقط می‌دانم دکتر این پرونده عوض شده است»؛ دکتر «مگر نفر قبلی توضیح نداده بود؟». |
| CR-013-03 | FAIL | سند ۱ (پروندهٔ نیمه‌کاره): «هر تکه از پرونده در یک گوشی» (پروندهٔ نمایشی — بدون اطلاعات بیمار)، برچسب «تاریخچه ناقص». ردیف‌های سند: آخرین تصمیم یعنی در پیام‌های شخصی؛ فایل‌ها یعنی در پوشه‌های پراکنده؛ تاریخچه یعنی فقط تعریف شفاهی؛ مسئول قبلی یعنی دیگر در دسترس نیست. یادداشت‌های روی سند: پرونده‌ای که فقط با صاحب قبلی‌اش خوانده می‌شود، پرونده نیست؛ تاریخچه باید جای تصمیم‌ها را نشان دهد. |
| CR-013-04 | FAIL | سند ۲ (دو نوع تحویل پرونده): مقایسهٔ «حافظهٔ نفر قبلی» (نیمه‌کاره) در برابر «تاریخچهٔ همان پرونده» (کامل) با علامت ≠؛ ترتیب خواندن از راست به چپ. تصمیم‌ها: «در پیام شخصی» در برابر «روی تایم‌لاین پرونده»؛ فایل‌ها: «پوشه‌های شخصی» در برابر «پیوست همان پرونده»؛ قدم بعدی: «شفاهی» در برابر «وضعیت و مسئول مشخص»؛ تکنسین بعدی: «باید دوباره بپرسد» در برابر «از خود پرونده می‌خواند». نتیجه: «پرونده باید بدون صاحب قبلی‌اش هم خوانده شود». دانش لابراتوار نباید با رفتن یک نفر از دست برود. |
| CR-013-05 | FAIL | نقشهٔ علت: تاریخچهٔ تصمیم‌ها روی پرونده نبود و با رفتن نفر قبلی از دست رفت. زنجیره: ۰۱ تصمیم‌های روزمره (پیام و شفاهی)، سپس ۰۲ جابه‌جایی تکنسین (نفر قبلی رفت)، سپس ۰۳ شروع از صفر (سؤال دوباره از دکتر)، سپس ۰۴ تکرار اشتباه (هزینه و تأخیر). مرحلهٔ قطع‌شده در زنجیره با ضربدر مشخص شده است. نقطهٔ شکست: بین تصمیم‌ها و نفر بعدی، هیچ تاریخچه‌ای روی پرونده نماند جمع‌بندی پایین اسلاید: «پرونده باید بدون صاحب قبلی‌اش هم خوانده شود». |
| CR-013-06 | FAIL | پوستر هزینهٔ واقعی با واژهٔ بزرگ «شروع از صفر»: وقتی تاریخچه روی پرونده نباشد، هر تکنسین جدید همان مسیر را دوباره کشف می‌کند. سه اثرِ فهرست‌شده: سؤال‌های تکراری از کلینیک؛ زمان دوباره صرف فهمیدن کار شد؛ ریسک تکرار تصمیم اشتباه قبلی. برچسب پایانی: «دانش در ذهن، شکننده است». |
| CR-013-07 | FAIL | قاعدهٔ اتاق پرونده: «پرونده باید بدون صاحب قبلی‌اش هم خوانده شود» سه قدم زیر آن: ۰۱ تصمیم — هر تصمیم مهم با نویسنده و زمان روی پرونده بماند؛ ۰۲ فایل — فایل‌ها به همان پرونده پیوست شوند، نه به پوشهٔ شخصی؛ ۰۳ قدم بعدی — وضعیت و مسئول مرحلهٔ بعدی از خود پرونده معلوم باشد. |
| CR-013-08 | FAIL | ثبت در Morvariz، روی همان پرونده: تاریخچه، فایل‌ها و تصمیم‌ها روی همان پرونده می‌مانند تا نفر بعدی از صفر شروع نکند. خط زمانی: ۰۹:۰۰ تکنسین جدید «پرونده و تاریخچه را باز کرد» (برچسب مطالعه)؛ ۰۹:۱۰ پرونده «آخرین تصمیم و تأییدکننده‌اش را دید» (برچسب تاریخچه)؛ ۰۹:۱۵ تکنسین جدید «فایل‌های پیوست را بررسی کرد» (برچسب فایل)؛ ۰۹:۲۰ تولید «ادامهٔ کار با وضعیت روشن ثبت شد» (برچسب ادامه). هر کس بیاید، پرونده همان چیزی را می‌گوید که برای نفر قبلی روشن بود. |
| CR-013-09 | FAIL | کارت میز برای بُردن و چسباندن: «قبل از تحویل یک پرونده به نفر بعدی، این چهار خط را چک کن.» چهار خط برای چک‌کردن: آخرین تصمیم و تأییدکننده روی پرونده است؛ فایل‌ها به خود پرونده پیوست‌اند؛ قدم بعدی و مسئولش مشخص است؛ تاریخچه بدون پرسیدن از دیگران خوانده می‌شود. |
| CR-013-10 | GAP | پایان پرونده: «پرونده‌ای که فقط در ذهن صاحبش زنده است، فردا مرده است.» این را برای مدیر لابراتوار و تکنسین ارشد بفرست. پروندهٔ بعدی: کلینیک زنگ می‌زند. |
| CR-014-01 | GAP | جلد پروندهٔ ۰۱۴، بخش وضعیت و همکاری با کلینیک: «کلینیک زنگ می‌زند: کارم کجاست؟» هر کلینیک یک تماس می‌کند؛ هر بار یک نفر در لابراتوار دنبال جواب می‌گردد. تصویر جلد: شکل انتزاعی پرونده کنار دایرهٔ علامت سؤال. اسلاید ۱ از ۱۰؛ سناریوی نمایشی با داده‌های ساختگی. |
| CR-014-02 | FAIL | صحنهٔ آغازین ساعت ۱۰:۴۰ (شروع پرونده · صبح)، مسیر پذیرش: کلینیک تلفن می‌کند و می‌پرسد کار کجاست. پاسخ‌دهنده باید از تکنسین، مسئول تولید و انبار بپرسد؛ در حالی که کلینیک فقط می‌خواهد بداند کار در چه مرحله‌ای است و قدم بعدی چیست. سه خط گفت‌وگو: کلینیک «کار ما الان کجاست؟»؛ پذیرش «بگذارید از تولید بپرسم»؛ کلینیک «دیروز هم همین را گفتید». |
| CR-014-03 | FAIL | سند ۱ (وضعیت کار): «وضعیت فقط در چند تماس پیدا می‌شود» (پروندهٔ نمایشی — وضعیت ساختگی)، برچسب «جواب تلفنی». ردیف‌های سند: مرحلهٔ فعلی یعنی در تماس تلفنی معلوم شد؛ قدم بعدی یعنی نامعلوم؛ زمان تخمینی یعنی شفاهی؛ کانال اطلاع‌رسانی یعنی تماس‌های پراکنده. تصویر: نوار مراحل ثبت سفارش، تأیید طرح، در تولید، آمادهٔ تحویل که دو مرحلهٔ اول پررنگ‌اند. یادداشت‌های روی سند: جوابی که در سه تماس پیدا می‌شود، وضعیت نیست؛ کلینیک باید مرحله و قدم بعدی را ببیند. |
| CR-014-04 | FAIL | سند ۲ (دو مسیر برای یک پرسش): مقایسهٔ «تماس برای هر پرسش» (پرس‌وجو) در برابر «وضعیت قابل خواندن» (شفاف) با علامت ≠؛ ترتیب خواندن از راست به چپ. مرحلهٔ کار: «باید از چند نفر پرسیده شود» در برابر «روی پرونده معلوم است»؛ قدم بعدی: «شفاهی» در برابر «نوشته‌شده کنار همان مرحله»؛ زمان تخمینی: «وعدهٔ تلفنی» در برابر «برآورد ثبت‌شده»؛ وقت پذیرش: «هر بار درگیر تماس» در برابر «فقط موارد استثنایی». نتیجه: «وضعیت را جایی بنویس که کلینیک بخواند». وقتی وضعیت قابل خواندن باشد، تماس‌ها از «پرس‌وجو» به «هماهنگی» تبدیل می‌شوند. |
| CR-014-05 | FAIL | نقشهٔ علت: وضعیت کار در حافظهٔ چند نفر بود؛ پس هر پرسش به یک تماس تلفنی تبدیل شد. زنجیره: ۰۱ سفارش ثبت شد (روی پرونده)، سپس ۰۲ پیشرفت در تولید (فقط در حافظهٔ تکنسین)، سپس ۰۳ تماس کلینیک (وضعیت نامعلوم)، سپس ۰۴ جست‌وجوی تلفنی (پذیرش درگیر). مرحلهٔ قطع‌شده در زنجیره با ضربدر مشخص شده است. نقطهٔ شکست: بین پیشرفت کار و کلینیک، هیچ وضعیت قابل خواندنی وجود نداشت جمع‌بندی پایین اسلاید: «وضعیت در حافظهٔ سه نفر بود، نه روی پرونده». |
| CR-014-06 | FAIL | پوستر هزینهٔ واقعی با واژهٔ بزرگ «تماس‌های تکراری»: وقتی وضعیت معلوم نباشد، پذیرش تبدیل به مرکز تلفن می‌شود و تیم تولید مدام قطع می‌شود. سه اثرِ فهرست‌شده: پذیرش از کار اصلی افتاد؛ کلینیک حس بی‌خبری گرفت؛ وعده‌های ناهمخوان بین تیم‌ها پخش شد. برچسب پایانی: «وضعیت شفاف = تماس کمتر». |
| CR-014-07 | FAIL | قاعدهٔ اتاق پرونده: «وضعیت را جایی بنویس که کلینیک بخواند، نه فقط لابراتوار» سه قدم زیر آن: ۰۱ مرحله — هر تغییر مرحله روی همان پرونده ثبت شود؛ ۰۲ قدم بعدی — قدم بعدی و مسئولش برای تیم و کلینیک معلوم باشد؛ ۰۳ برآورد — زمان تقریبی به‌عنوان برآورد و با تاریخ به‌روزرسانی ثبت شود. |
| CR-014-08 | FAIL | ثبت در Morvariz، روی همان پرونده: وضعیت و تغییرهای پرونده کنار هم می‌مانند و همکاری با کلینیک روی همان پرونده قابل پیگیری است. خط زمانی: ۰۹:۲۰ تولید «مرحله به «در تولید» تغییر کرد» (برچسب مرحله)؛ ۰۹:۳۰ پذیرش «برآورد تحویل ثبت شد» (برچسب برآورد)؛ ۱۰:۴۰ کلینیک «درخواست وضعیت داشت؛ مرحله دیده شد» (برچسب همکاری)؛ ۱۰:۴۲ پذیرش «جواب بدون تماس با تولید ثبت شد» (برچسب پاسخ). وقتی پرونده وضعیت دارد، پاسخ دادن به کلینیک کار سختی نیست؛ فقط از همان پرونده خوانده می‌شود. |
| CR-014-09 | FAIL | کارت میز برای بُردن و چسباندن: «قبل از جواب دادن به کلینیک، این چهار خط را چک کن.» چهار خط برای چک‌کردن: مرحلهٔ فعلی روی پرونده به‌روز است؛ قدم بعدی و مسئولش نوشته شده؛ زمان تخمینی به‌عنوان برآورد و با تاریخ ثبت است؛ تغییرهای قبلی قابل دیدن‌اند. |
| CR-014-10 | GAP | پایان پرونده: «کلینیک وقتی می‌پرسد کارم کجاست، دنبال راز نیست؛ دنبال وضعیت است.» این را برای پذیرش و مدیر ارتباط با کلینیک بفرست. پروندهٔ بعدی: تحویل شیفت. |
| CR-015-01 | GAP | جلد پروندهٔ ۰۱۵، بخش تحویل کار بین شیفت‌ها: «تحویل شیفت» شیفت که عوض شد، سه کار نیمه‌تمام از یاد رفت؛ نه کسی تحویل گرفت، نه کسی یادداشت گذاشت. تصویر جلد: ساعت با فلش‌های چرخشی و دو کارتک. اسلاید ۱ از ۱۰؛ سناریوی نمایشی با داده‌های ساختگی. |
| CR-015-02 | FAIL | صحنهٔ آغازین ساعت ۱۴:۵۵ (شروع پرونده · پایان شیفت)، مسیر خط تولید: تکنسین شیفت روز می‌رود. سه کار روی میز نیمه‌تمام است و یکی از همان سه‌تا منتظر تأیید است. در شلوغی تحویل، فقط یکی شفاهی گفته می‌شود؛ تکنسین شب با سه علامت سؤال شروع می‌کند. سه خط گفت‌وگو: تکنسین روز «این یکی مانده برای فردا، فکر کنم»؛ تکنسین شب «کدام‌ها منتظر تأیید بودند؟»؛ تکنسین روز «همه‌شان تقریباً یک وضعیت دارند». |
| CR-015-03 | FAIL | سند ۱ (برگهٔ تحویل): «سه کار، یک جملهٔ مبهم» (برگهٔ نمایشی — بدون داده واقعی)، برچسب «شفاهی». ردیف‌های سند: کار نیمه‌تمام یعنی بدون وضعیت مشخص؛ قدم بعدی یعنی شفاهی؛ مسئول شیفت بعد یعنی نامشخص؛ مهلت یعنی در حافظهٔ نفر قبل. یادداشت‌های روی سند: «تقریباً یک وضعیت دارند» وضعیت نیست؛ هر کار باید مسئول و قدم بعدی داشته باشد. |
| CR-015-04 | FAIL | سند ۲ (دو نوع تحویل شیفت): مقایسهٔ «تحویل شفاهی» (شلوغی) در برابر «صف کار با وضعیت» (مکتوب) با علامت ≠؛ ترتیب خواندن از راست به چپ. کارهای نیمه‌تمام: «در ذهن نفر قبل» در برابر «روی صف با وضعیت»؛ قدم بعدی: «کلی و مبهم» در برابر «برای هر کار مشخص»؛ مسئول بعدی: «نامعلوم» در برابر «روی هر کار ثبت»؛ مهلت: «شفاهی» در برابر «تاریخ روی کار». نتیجه: «شیفت عوض می‌شود، کار نباید گم شود». در تحویل شیفت، کارهای نیمه‌تمام با وضعیت و مسئول بعدی به شیفت بعد سپرده می‌شوند. |
| CR-015-05 | FAIL | نقشهٔ علت: کارهای نیمه‌تمام در صف ثبت نشده بودند و با عوض شدن آدم‌ها ناپدید شدند. زنجیره: ۰۱ کار نیمه‌تمام (روی میز)، سپس ۰۲ پایان شیفت (تحویل شفاهی)، سپس ۰۳ شیفت جدید (بدون وضعیت روشن)، سپس ۰۴ تأخیر و دوباره‌کاری (کشف دیرهنگام). مرحلهٔ قطع‌شده در زنجیره با ضربدر مشخص شده است. نقطهٔ شکست: بین کار نیمه‌تمام و شیفت بعدی، هیچ وضعیتی ثبت نشد جمع‌بندی پایین اسلاید: «بین دو شیفت، هیچ‌کس صاحب کار نیمه‌تمام نبود». |
| CR-015-06 | FAIL | پوستر هزینهٔ واقعی با واژهٔ بزرگ «صبح گم‌شده»: شیفت شب با کارهایی شروع می‌کند که معلوم نیست کدام فوری است و کدام منتظر تأیید مانده است. سه اثرِ فهرست‌شده: اولویت‌ها جابه‌جا شد؛ کار منتظر تأیید سرد شد؛ تکنسین شب همه‌چیز را از اول چک کرد. برچسب پایانی: «تحویل ناقص = صبح تلف‌شده». |
| CR-015-07 | FAIL | قاعدهٔ اتاق پرونده: «هر شیفت، کارها را با وضعیت و مسئول بعدی تحویل می‌دهد» سه قدم زیر آن: ۰۱ صف — کارهای نیمه‌تمام روی صف واحد دیده شوند؛ ۰۲ وضعیت — وضعیت هر کار معلوم باشد: منتظر تأیید، در جریان، متوقف؛ ۰۳ مسئول — برای هر کار، مسئول شیفت بعد و قدم بعدی نوشته شود. |
| CR-015-08 | FAIL | ثبت در Morvariz، روی همان پرونده: صف کار و وضعیت هر مرحله مشترک است؛ شیفت عوض می‌شود ولی تصویر کار این‌جا می‌ماند. خط زمانی: ۱۴:۳۰ تکنسین روز «کار متوقف ثبت شد؛ علت: منتظر فایل» (برچسب متوقف)؛ ۱۴:۴۵ تکنسین روز «کار دوم به «منتظر تأیید» رفت» (برچسب وضعیت)؛ ۱۴:۵۵ شیفت شب «صف کار و مسئول‌ها را دید» (برچسب تحویل)؛ ۱۵:۰۵ شیفت شب «قدم بعدی هر کار را شروع کرد» (برچسب ادامه). صف مشترک است؛ حافظهٔ نفر قبلی لازم نیست. |
| CR-015-09 | FAIL | کارت میز برای بُردن و چسباندن: «قبل از ترک شیفت، این چهار خط را کامل کن.» چهار خط برای چک‌کردن: هر کار نیمه‌تمام در صف دیده می‌شود؛ وضعیت هر کار دقیق است، نه «تقریباً»؛ مسئول شیفت بعد برای هر کار معلوم است؛ کارهای منتظر تأیید فراموش نشده‌اند. |
| CR-015-10 | GAP | پایان پرونده: «شیفت عوض می‌شود، کار نباید گم شود.» این را برای تکنسین‌ها و سرشیفت بفرست. پروندهٔ بعدی: امضای پایین فرم. |
| CR-016-01 | GAP | جلد پروندهٔ ۰۱۶، بخش تأیید و ردپای تصمیم: «امضای پایین فرم» فرم امضا شده بود، اما هیچ‌کس یادش نبود چه کسی و چه زمانی تأییدش کرده. تصویر جلد: فرم با مداد و تیک پایینی. اسلاید ۱ از ۱۰؛ سناریوی نمایشی با داده‌های ساختگی. |
| CR-016-02 | FAIL | صحنهٔ آغازین ساعت ۱۲:۲۰ (شروع پرونده · ظهر)، مسیر اتاق مدیریت: روی برگهٔ پرونده یک امضای قدیمی هست، بدون نام و تاریخ. بعداً معلوم می‌شود تغییری بی‌اجازه روی کار آمده و همه می‌گویند «فکر کردم تأیید شده». تصمیم بی‌نام و بی‌تاریخ قابل دفاع نیست. سه خط گفت‌وگو: مدیر «این تغییر را چه کسی تأیید کرد؟»؛ پذیرش «امضای پایین فرم هست»؛ تکنسین «ولی معلوم نیست مال کدام نسخه است». |
| CR-016-03 | FAIL | سند ۱ (برگهٔ تأیید): «امضا هست، تصمیم معلوم نیست» (فرم نمایشی — بدون داده واقعی)، برچسب «بدون نام و تاریخ». ردیف‌های سند: تأییدکننده یعنی نامشخص؛ زمان تأیید یعنی ثبت نشده؛ نسخهٔ تأییدشده یعنی معلوم نیست؛ تغییر بعدی یعنی بدون تأیید وارد شد. یادداشت‌های روی سند: امضای بی‌نام و بی‌تاریخ، تأیید نیست؛ تأیید باید به نسخهٔ مشخص وصل باشد. |
| CR-016-04 | FAIL | سند ۲ (دو نوع تأیید): مقایسهٔ «امضای کاغذی پراکنده» (مبهم) در برابر «تأیید ثبت‌شده روی نسخه» (قابل دفاع) با علامت ≠؛ ترتیب خواندن از راست به چپ. نام تأییدکننده: «فقط یک امضا» در برابر «نام و نقش مشخص»؛ زمان: «بدون تاریخ» در برابر «تاریخ و ساعت ثبت»؛ نسخه: «معلوم نیست کدام» در برابر «به همان نسخهٔ فعال وصل»؛ تغییر بعدی: «بدون اجازه وارد شد» در برابر «نیاز به تأیید تازه دارد». نتیجه: «تأیید یعنی نام، زمان و نسخه». برگهٔ امضاشده‌ای که به نسخه وصل نیست، فقط یک حدس است. |
| CR-016-05 | FAIL | نقشهٔ علت: امضا از نسخه و زمان جدا بود، پس بعداً هیچ‌کس نمی‌دانست چه چیزی تأیید شده. زنجیره: ۰۱ فرم کاغذی (امضای قدیمی)، سپس ۰۲ نسخهٔ فعال (در پیام و روی کاغذِ جدا)، سپس ۰۳ تغییر بی‌اجازه (بدون تأیید تازه)، سپس ۰۴ اختلاف («فکر کردم تأیید شد»). مرحلهٔ قطع‌شده در زنجیره با ضربدر مشخص شده است. نقطهٔ شکست: بین امضای کاغذی و نسخهٔ در حال ساخت، هیچ پیوندی ثبت نشده بود جمع‌بندی پایین اسلاید: «نام، زمان و نسخه؛ هر سه با هم». |
| CR-016-06 | FAIL | پوستر هزینهٔ واقعی با واژهٔ بزرگ «تصمیم بی‌نام»: وقتی تأیید ردپا نداشته باشد، مسئولیت تصمیم بین همه پخش می‌شود و هیچ‌کس پاسخ‌گو نیست. سه اثرِ فهرست‌شده: تغییر بی‌اجازه وارد تولید شد؛ مسئولیت بین تیم‌ها گم شد؛ کلینیک پاسخ مشخصی نگرفت. برچسب پایانی: «ردپای تصمیم = مسئولیت روشن». |
| CR-016-07 | FAIL | قاعدهٔ اتاق پرونده: «تأیید یعنی نام، زمان و نسخه‌ای که تأیید شده» سه قدم زیر آن: ۰۱ نام — تأییدکننده با نام و نقش ثبت شود، نه فقط امضا؛ ۰۲ زمان — تاریخ و ساعت تأیید همراه تصمیم بماند؛ ۰۳ نسخه — تأیید به نسخهٔ مشخص پرونده وصل شود. |
| CR-016-08 | FAIL | ثبت در Morvariz، روی همان پرونده: هر تأیید به همان نسخه و زمان وصل است و تغییر بعدی باید تأیید تازه بگیرد. خط زمانی: ۱۱:۵۰ کلینیک «نسخهٔ ۲ ثبت شد» (برچسب نسخه)؛ ۱۲:۱۰ دکتر «نسخهٔ ۲ را تأیید کرد» (برچسب تأیید)؛ ۱۲:۲۰ پرونده «نام، زمان و نسخه در تاریخچه ثبت شد» (برچسب ردپا)؛ ۱۳:۰۰ تولید «تغییر جدید تا تأیید تازه متوقف ماند» (برچسب کنترل). وقتی کسی می‌پرسد «چه کسی تأیید کرد؟»، پرونده جواب دارد. |
| CR-016-09 | FAIL | کارت میز برای بُردن و چسباندن: «قبل از تکیه بر یک تأیید، این چهار خط را چک کن.» چهار خط برای چک‌کردن: نام و نقش تأییدکننده ثبت شده؛ تاریخ و ساعت تأیید معلوم است؛ تأیید به نسخهٔ مشخص وصل است؛ هر تغییر بعدی تأیید تازه می‌خواهد. |
| CR-016-10 | GAP | پایان پرونده: «تأیید بدون نام و تاریخ، فقط یک امضای تنهاست.» این را برای مدیر و مسئول کیفیت لابراتوار بفرست. پروندهٔ بعدی: فایلی که فقط در گوشی توست. |
| CR-017-01 | GAP | جلد پروندهٔ ۰۱۷، بخش فایل‌ها و پیوست‌های پرونده: «فایلی که فقط در گوشی توست» عکس رنگ در گالری بود، اسکن در پیام، فرم در لپ‌تاپ شخصی. پرونده چند تکه بود، نه یک پرونده. تصویر جلد: گوشی با تصویر و برگهٔ جداگانه با فلش نقطه‌چین. اسلاید ۱ از ۱۰؛ سناریوی نمایشی با داده‌های ساختگی. |
| CR-017-02 | FAIL | صحنهٔ آغازین ساعت ۱۷:۱۰ (شروع پرونده · عصر)، مسیر بین میز کار و گوشی‌ها: برای ساختن یک کار، سه نفر سه فایل مختلف را از سه کانال فرستاده‌اند. هیچ‌کدام روی پرونده نبوده. وقتی نسخهٔ جدید می‌رسد، معلوم نیست کدام تکه مال کدام نسخه است. سه خط گفت‌وگو: تکنسین «عکس رنگ را دیروز در پیام فرستاده بود»؛ پذیرش «اسکن در گوشی من است»؛ مدیر «کدام‌شان مال نسخهٔ آخر است؟». |
| CR-017-03 | FAIL | سند ۱ (فایل‌های پراکنده): «فایل‌ها رسیدند، به پرونده نرسیدند» (پیوست‌های نمایشی — بدون داده واقعی)، برچسب «چند تکه». ردیف‌های سند: ۱۷:۰۲ یعنی اسکن: پیام شخصی؛ ۱۷:۰۴ یعنی عکس رنگ: گالری گوشی؛ ۱۷:۰۶ یعنی فرم: لپ‌تاپ پذیرش؛ نسخهٔ درست یعنی معلوم نیست. یادداشت‌های روی سند: پیام شخصی، جای پرونده نیست؛ با عوض‌شدن گوشی، اسکن هم از بین می‌رود. |
| CR-017-04 | FAIL | سند ۲ (دو جای نگه‌داشتن فایل): مقایسهٔ «گوشی‌ها و پیام‌ها» (پراکنده) در برابر «پیوست‌های همان پرونده» (متمرکز) با علامت ≠؛ ترتیب خواندن از راست به چپ. عکس رنگ: «گالری شخصی» در برابر «پیوست نسخهٔ فعال»؛ اسکن: «پیام شخصی» در برابر «روی همان پرونده»؛ فرم: «لپ‌تاپ یک نفر» در برابر «قابل دیدن برای تیم»؛ نسخهٔ درست: «مبهم» در برابر «مشخص و قابل برگشت». نتیجه: «فایل روی گوشی، پیوست پرونده نیست». هر فایل تا وقتی به نسخهٔ درست پرونده وصل نشود، فقط یک تکه است. |
| CR-017-05 | FAIL | نقشهٔ علت: فایل‌ها از کانال‌های شخصی آمدند و هیچ‌کدام به نسخهٔ پرونده گره نخوردند. زنجیره: ۰۱ عکس رنگ (گالری گوشی)، سپس ۰۲ اسکن و فرم (پیام و لپ‌تاپ شخصی)، سپس ۰۳ نسخهٔ جدید (کدام تکه مال کدام؟)، سپس ۰۴ توقف و دوباره‌کاری (جست‌وجوی فایل درست). مرحلهٔ قطع‌شده در زنجیره با ضربدر مشخص شده است. نقطهٔ شکست: بین فایل‌های رسیده و نسخهٔ پرونده، پیوندی ثبت نشده بود جمع‌بندی پایین اسلاید: «هیچ‌کدام از فایل‌ها به یک نسخهٔ مشخص وصل نبودند». |
| CR-017-06 | FAIL | پوستر هزینهٔ واقعی با واژهٔ بزرگ «دنبال فایل»: وقتی فایل‌ها در گوشی‌ها پخش باشند، هر بار باید از چند نفر خواست دوباره بفرستند. سه اثرِ فهرست‌شده: نسخهٔ اشتباه به تولید رفت؛ زمان تکنسین صرف جست‌وجو شد؛ کلینیک مجبور شد فایل را دوباره بفرستد. برچسب پایانی: «فایل گم‌شده = زمان دوباره». |
| CR-017-07 | FAIL | قاعدهٔ اتاق پرونده: «هر فایل تا به پرونده پیوست نشود، بخشی از کار نیست» سه قدم زیر آن: ۰۱ پیوست — عکس، اسکن و فرم روی همان پرونده ذخیره شوند؛ ۰۲ نسخه — هر فایل به نسخهٔ مشخصی از پرونده وصل شود؛ ۰۳ دسترسی — کسی که کار را می‌سازد همان پیوست درست را ببیند. |
| CR-017-08 | FAIL | ثبت در Morvariz، روی همان پرونده: فایل‌ها، نسخه‌ها و تصمیم‌ها روی همان پرونده می‌مانند و از کانال‌های شخصی جدا می‌شوند. خط زمانی: ۱۷:۰۲ کلینیک «اسکن به پرونده پیوست شد» (برچسب فایل)؛ ۱۷:۰۴ کلینیک «عکس مرجع رنگ پیوست شد» (برچسب فایل)؛ ۱۷:۰۶ پذیرش «فرم به همان نسخه وصل شد» (برچسب نسخه)؛ ۱۷:۰۸ تکنسین «فقط نسخهٔ فعال و پیوست‌هایش را دید» (برچسب تولید). فایل‌های کار روی خود کار می‌مانند، نه در گالری و پیام شخصی. |
| CR-017-09 | FAIL | کارت میز برای بُردن و چسباندن: «قبل از شروع ساخت، این چهار خط را چک کن.» چهار خط برای چک‌کردن: عکس رنگ به پرونده پیوست شده؛ اسکن و فایل طراحی روی همان پرونده است؛ فرم و تأیید به نسخهٔ درست وصل است؛ تیم از پیام شخصی فایل برنمی‌دارد. |
| CR-017-10 | GAP | پایان پرونده: «فایلی که در گوشی توست، فردا مال هیچ‌کس نیست.» این را برای پذیرش و تکنسین‌ها بفرست. پروندهٔ پایانی: پرونده‌ای که فردا هم هست. |
| CR-018-01 | GAP | جلد پروندهٔ ۰۱۸، بخش یک پرونده برای تمام مسیر: «پرونده‌ای که فردا هم هست» همه‌چیز در ذهن آدم‌ها بود؛ تا روزی که یکی از آدم‌ها نبود. تصویر جلد: برگه با نمودار نقطه‌ای مسیر. اسلاید ۱ از ۱۰؛ سناریوی نمایشی با داده‌های ساختگی. |
| CR-018-02 | FAIL | صحنهٔ آغازین ساعت ۱۹:۰۰ (شروع پرونده · شب)، مسیر اتاق پرونده: از پذیرش تا طراحی، تولید، کیفیت، تحویل و مالی، هر تصمیم جایی متفاوت ثبت می‌شد. تا وقتی همه بودند کار جلو می‌رفت. روزی که یکی نبود، پرونده ایستاد؛ چون پرونده مال هیچ‌کس نبود. سه خط گفت‌وگو: مدیر «پروندهٔ این کار کجاست؟»؛ پذیرش «تکه‌ای پیش من است»؛ تولید «بقیه‌اش پیش تکنسین و مالی بود». |
| CR-018-03 | FAIL | سند ۱ (نقشهٔ پرونده): «یک کار، شش جای مختلف» (نقشهٔ نمایشی — بدون داده واقعی)، برچسب «جای معلوم ندارد». ردیف‌های سند: پذیرش یعنی دفتر کاغذی؛ طراحی یعنی فایل جدا از پرونده؛ تولید یعنی پیام و فایل شخصی؛ کیفیت یعنی فرم جدا؛ تحویل یعنی رسید شفاهی در پیام؛ مالی یعنی جدول دستی. یادداشت‌های روی سند: وقتی تصمیم‌ها تکه‌تکه‌اند، پرونده هم تکه‌تکه است؛ یک تصمیم می‌تواند مسیر کل کار را عوض کند. |
| CR-018-04 | FAIL | سند ۲ (دو نوع پرونده): مقایسهٔ «پروندهٔ تکه‌تکه» (حافظه‌ها) در برابر «یک پرونده در تمام مسیر» (اتاق پرونده) با علامت ≠؛ ترتیب خواندن از راست به چپ. تصمیم‌ها: «در چند کانال» در برابر «روی یک تایم‌لاین»؛ وضعیت: «باید پرسیده شود» در برابر «از پرونده خوانده می‌شود»؛ تغییر آدم‌ها: «کار می‌ایستد» در برابر «کار ادامه پیدا می‌کند»؛ پاسخ به «چه شد؟»: «روایت‌های متفاوت» در برابر «تاریخچهٔ واحد». نتیجه: «یک پرونده، از پذیرش تا تحویل». پرونده‌ای که فردا هم هست، جایی است که تصمیم‌ها همان‌جا می‌مانند. |
| CR-018-05 | FAIL | نقشهٔ علت: تصمیم‌ها در شش جای مختلف پخش بودند و هیچ‌کدام صاحب واحد نداشتند. زنجیره: ۰۱ پذیرش و طراحی (دفتر و پیام)، سپس ۰۲ تولید و کیفیت (فایل و فرم جدا)، سپس ۰۳ رفتن یک نفر (حلقهٔ اتصال قطع شد)، سپس ۰۴ پرونده می‌ایستد (کار از صفر). مرحلهٔ قطع‌شده در زنجیره با ضربدر مشخص شده است. نقطهٔ شکست: بین حلقه‌ها، یک پروندهٔ واحد وجود نداشت که همه از آن بخوانند جمع‌بندی پایین اسلاید: «تا پرونده یکی نشود، کار به یک نفر بند است». |
| CR-018-06 | FAIL | پوستر هزینهٔ واقعی با واژهٔ بزرگ «ایستادن»: پرونده‌ای که مال هیچ‌کس نیست، با یک جابه‌جایی ساده از حرکت می‌ایستد. سه اثرِ فهرست‌شده: تحویل سفارش عقب افتاد؛ تیم دوباره دنبال تاریخچه گشت؛ اعتماد کلینیک به لابراتوار لرزید. برچسب پایانی: «پروندهٔ واحد = حافظهٔ مشترک». |
| CR-018-07 | FAIL | قاعدهٔ اتاق پرونده: «یک پرونده، از پذیرش تا تحویل؛ فقط همین» چهار قدم زیر آن: ۰۱ یکی — همهٔ تصمیم‌ها، فایل‌ها و تغییرها روی یک پرونده بمانند؛ ۰۲ مالک — هر مرحله مسئول مشخص داشته باشد؛ ۰۳ ماندگار — با جابه‌جایی آدم‌ها، تاریخچه از بین نرود؛ ۰۴ روشن — هر کس از پرونده بخواند، یک روایت واحد را ببیند. |
| CR-018-08 | FAIL | ثبت در Morvariz، روی همان پرونده: یک پرونده از پذیرش تا تحویل، همهٔ تصمیم‌هایش را روی خودش نگه می‌دارد. خط زمانی: روز ۱ پذیرش «سفارش و نسخه ثبت شد» (برچسب پذیرش)؛ روز ۲ تولید «کار، مسئول و وضعیتش ثبت شد» (برچسب تولید)؛ روز ۳ کیفیت «بازرسی و تصمیم ترخیص ثبت شد» (برچسب کیفیت)؛ روز ۴ تحویل و مالی «ارسال، دریافت و صورت‌حساب روی همان پرونده ماند» (برچسب تحویل). پرونده‌ای که همه از آن می‌خوانند، با رفتن یک نفر نمی‌ایستد. |
| CR-018-09 | FAIL | کارت میز برای بُردن و چسباندن: «هر پروندهٔ جدید باید این چهار خط را داشته باشد.» چهار خط برای چک‌کردن: یک شناسهٔ واحد برای همهٔ مراحل؛ تصمیم‌ها و فایل‌ها روی همان پرونده؛ مسئول روشن برای هر مرحله؛ تاریخچهٔ قابل خواندن برای نفر بعدی. |
| CR-018-10 | GAP | پایان پرونده: «پرونده‌ای که فردا هم هست، در حافظهٔ آدم‌ها نیست؛ روی خود کار است.» این سریال را ذخیره کن و برای تیمت بفرست. پایان دفتر سوم · فصل بعد: پرونده‌های تازه. |

---

## 7. Implementation notes for the main agent

1. **Regenerate, don’t hand-patch.** Build per-slide alts from the data fields listed in §6 inside the
   existing draft-generation path, then re-embed into `assets[].altText` (fa) — the same path that
   produced the current headline-only alts, widened to the full slide object. Keep the orientation
   prefixes; they are good practice.
2. **Regenerate en/ar/de summaries** from the fa summary structure per §4 rules (title+hook+disclosure),
   replacing the generic topic template. Per-slide en/ar/de alts, if ever produced, must follow §6
   field-for-field from the same data — never summarise the fa alt.
3. **Fix the two data defects with the copywriter** (§3.3 items 1–2) in data+slides+captions together;
   alts will follow automatically once regenerated. CR-008’s empty root verdict needs a copy decision.
4. **Contrast/token pass** per §5 in the same renderer change — alt completeness and visual legibility
   are the same regeneration: once rows are ≥22px in darkened accent tokens, the alts in §6 describe
   text a low-vision user can also partially read.
5. **QA check before publish:** for all 180, assert alt contains every `rows[].v`, `compare.rows[].a/b`,
   `root.nodes[].label/sub`, `cost.impacts[]`, `rule.points[].text`, `morvariz.rows[].text`,
   `bench.items[]`, `scene.lines[].text` — the exact field-presence test used in §1 (currently 0/18 on
   every one of those fields).
