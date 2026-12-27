# 14 — Accessibility V4: Alt-Text Templates, Readability & Contrast (Agent 17)

**Scope.** Alt text + slide readability for all 180 V4 slides (18 episodes × 10 positions:
cover / scene / evidence / compare / chain / cost / rule / product / bench / closing).
This file supersedes `docs/creative-redesign/14-accessibility-alttexts.md` (the V3-era audit);
its §6 revised texts are reused here only as worked examples.

**Audited corpus (this pass).** The 36 shipped `alt-texts.txt` files (180 CASE-ROOM + 180
CREATIVE-V3, same 18×10 slide set regenerated twice), their two generators
(`Morvariz-Content-Studio/00-Brand-System/templates/build-case-room-package.cjs:15-29` and
`docs/morvariz-creative-v3/engine/build-package-v3.cjs:12-68`), the source data
(`…/templates/case-room-data.cjs`, 18 episodes), and the V3 renderer tokens/CSS
(`docs/morvariz-creative-v3/engine/tokens.cjs`, `base-css.cjs`). Field-presence counts are
scripted (alt string vs. data field, exact-substring) over the CASE-ROOM tree; lengths are
scripted over all 360 shipped alts. Contrast ratios are WCAG relative-luminance computations
from token hex values, not JPEG pixel samples.

**Verdict.** Current alts: **144 FAIL + 36 GAP, 0 clean PASS** (per 180-set; corroborated by
the field-presence script in §1.2). The failure is a generator-template defect, not 180
authoring mistakes — and since V3 it has acquired a second, mechanical defect: per-field
truncation that literally pastes `…` into the Instagram alt field (§1.3, D2). V4 must replace
both `altLines()` implementations with the template builder in §3–§4, not hand-patch texts.

---

## 1. Audit of current alts

### 1.1 Corpus statistics

Shipped alts (both trees, n=360): mean **108.6 chars**, min 39, max 230. CASE-ROOM mean 107.5,
V3 mean 109.7. No alt contains a hashtag (0/360); no duplicates within either 180-set
(the 36 cross-tree duplicates are the same slides regenerated).

| Position | Type | Mean chars (n=36) | Range | Shape problem |
|---|---|---|---|---|
| 01 | cover | 140.5 | 101–230 | genre/case/visual dropped (CASE-ROOM); V3 adds a 3D clause on 7/18 only |
| 02 | scene | 177.8 | 166–192 | lead truncated mid-word in 35/36 files (D2); dialogue lines 0/18 |
| 03 | evidence | 79.9 | 54–103 | title+subtitle only; rows/notes/stamp missing |
| 04 | compare | 91.3 | 64–119 | titles+verdict only; every cell missing |
| 05 | chain | 145.6 | 125–162 | statement only; all 4 nodes missing |
| 06 | cost | 116.1 | 103–130 | word+lead only; impacts/note missing |
| 07 | rule | 57.8 | 39–76 | statement only; all steps missing — the emptiest position |
| 08 | product | 102.6 | 81–154 | statement only; timeline/screenshot missing; CR-010 truncated (D2) |
| 09 | bench | 70.5 | 63–82 | title only; all 4 checklist items missing |
| 10 | closing | 104.1 | 74–140 | quote+next present; CTA missing |

Short is not the problem; *short because empty* is. The two positions whose alt should be
longest (compare, evidence) sit at 80–91 chars.

### 1.2 Field-presence (CASE-ROOM tree, exact-substring, 18/18 = present in every episode)

Headline fields are present; structured fields are absent — in every episode, at every position:

| Present in alt (18/18) | Absent from alt (0/18 all-present) |
|---|---|
| `coverTitle`, `coverHook`, `scene.time/place`, `evidence.tag/title/subtitle`, `compare.leftTitle/rightTitle/verdict`, `root.statement`, `root.breakNote`, `cost.word/lead`, `rule.statement`, `bench.title`, `closing.quote/next` | `genre.fa`, `scene.kicker`, `scene.lead` (full), `scene.lines[].text` (+`who` 6/18), `evidence.stamp` (1/18*), `evidence.rows[].k/v`, `evidence.notes[]`, `compare.rows[].label/a/b`, `compare.note`, `root.nodes[].label/sub`, `root.verdict` (0/17), `cost.impacts[]`, `cost.note`, `rule.points[].title/text`, `morvariz.rows[].time/who/text`, `morvariz.footer`, `bench.items[]/label/footer`, `closing.cta` |

\* The single "stamp" hit is CR-003, where the stamp word occurs inside the title text.
A blind user today receives each slide's poster caption and none of its data: the evidence
rows, comparison cells, cause chain, cost bullets, rule steps, product timeline and the
bench checklist — i.e. the slide's entire purpose — are inaudible.

### 1.3 Defect catalogue

- **D1 — Headline-only generation (root cause).** Both builders consume 1–2 headline fields
  per slide: CASE-ROOM `altLines()` uses e.g. `evidence.title+subtitle`, `compare.leftTitle+
  rightTitle+verdict`, `bench.title` alone (`build-case-room-package.cjs:18-28`); V3 is the
  same shape (`build-package-v3.cjs:57-66`) with different prefixes. The full slide object
  already exists in `case-room-data.cjs`; the generator never reads it.
- **D2 — Mechanical mid-word truncation.** Both builders wrap every field in
  `t(s,n) = clean(s).length>n ? slice(0,n-1)+'…'` (CASE-ROOM n=140 default; V3 n=150).
  Result in shipped files: **19 truncated alts in CASE-ROOM** (all 18 scene leads — every
  `scene.lead` is 148–208 chars — plus CR-010 product, whose statement is 142 chars) and
  **17 in V3** (CR-002's 148-char lead survives the 150 cap). Truncated alts end mid-word,
  e.g. CR-001-02 `…هر کس فقط تکه‌ای از پر…`. The `…` is pasted verbatim into Instagram's
  alt field. Any per-field character cap on data strings is forbidden in V4 (§4).
- **D3 — Structured omission by position** (§1.2). Worst: bench (the one slide designed to be
  saved/copied — its alt withholds the copyable items, 0/18), rule steps (0/18), compare
  cells (0/18), chain nodes (0/18).
- **D4 — V3 identity scrub leaks into alt generation.** V3 runs `scrubDeep()` over the whole
  episode object before alt-building (`build-package-v3.cjs:37`), deleting «اتاق پرونده»,
  case numbers and series codes. Casualty: CR-018 `scene.place` is exactly «اتاق پرونده» →
  scrubbed to `""` → shipped alt reads «صحنه در  ساعت ۱۹:۰۰» (double space, no place).
  Alt text must be built from the data **as rendered**; a caption-branding scrub may never
  run on alt inputs (§4).
- **D5 — V3 cover visual clause is hardcoded and partial.** `TOPIC_MODEL_FA` covers 7 of 18
  topics; the other 11 covers get no visual description at all. In the 7 covered files the
  clause is appended after the hook's full stop, producing `.؛` double punctuation
  («…نه یک پرونده.؛ تصویر پس‌زمینه: …»). The clause also describes V3's 3D background
  model, not whatever the slide actually shows — V4's clause must be keyed to the rendered
  visual via a data field (§3.1), never a topic hardcode.
- **D6 — Data defects the alt must not silently absorb** (fix in data; alt then follows):
  (a) CR-004 `scene.lines[2].who` is **missing** — a naive join emits the literal string
  `undefined «عکس مرجع در پرونده نبود.»` (the V3-era revised list in the old audit contains
  exactly this). (b) CR-008 `root.verdict` is empty — the only chain with no takeaway.
  (c) CR-012 `rule.statement` is a past-tense finding («مسیر قلم تا پرونده گم شده بود»),
  not a rule. (d) CR-002 tells the wait three ways («دو روز اختلاف» / «توقف یک روز» /
  25-minute ledger). Alts reproduce slide wording verbatim; these are copy/data tickets.
- **D7 — Punctuation/spacing.** Evidence alts concatenate title+subtitle with a bare space
  («…گم است کارت نمایشی — …», CR-004-03); closing alts double-label the teaser
  («قسمت بعد: پروندهٔ بعدی: اسکن ناقص» — the label is already inside `closing.next`);
  V3 covers have the `.؛` of D5; most alts lack final punctuation on the last clause.
- **D8 — Brand-string inconsistency.** CASE-ROOM product alt uses Latin «Morvariz» (matching
  the on-slide label `morvariz.label`); V3 transliterates «موروریز» on every slide and adds
  «از مجموعهٔ موروریز» to covers (a series name printed nowhere on the slide). Rule R7 (§2):
  the brand string appears only where the slide prints it, in the slide's own script.
- **D9 — What is clean (keep).** No hashtag/keyword stuffing (0/360), no fabricated content,
  Persian digits inside fa text with Latin codes (A2, V1/V2, CR-001) kept Latin, ZWNJ largely
  correct, and the orientation-prefix convention («جلد پروندهٔ…»، «سند مصور…») is good
  practice — retained in §3.

---

## 2. Global alt rules

- **R1 — Complete text equivalent, not a summary.** Alt = every informational text element
  visible on the slide, in reading order, quoted verbatim in fa, plus exactly one visual
  clause (§2, R5) for information carried only by the illustration/screenshot. Not a caption
  pull-quote, not SEO, no hashtags, no keywords beyond words already on the slide.
- **R2 — Orientation prefix first.** Every alt opens with its fixed type prefix (§3) so a
  screen-reader user knows what kind of slide they are on before the content. Prefix strings
  are derived from data where a data field carries them (`evidence.tag`, `rule.label`,
  `morvariz.label`), never re-typed.
- **R3 — Reading order is visual order (RTL).** Cover: eyebrow→title→hook→visual.
  Scene: time/kicker→place→lead→dialogue top-to-bottom. Compare: visually-right column
  first (= data `leftTitle`, values `rows[].a`), then visually-left (`rightTitle`, `rows[].b`),
  row by row. Chain: `۰۱→۰۴` (right-to-left visually, data order). Product timeline:
  top-to-bottom as printed. Bench items: top-to-bottom.
- **R4 — Length: data is never truncated.** Per-type target/hard caps in §3 (hard cap ≤620
  chars overall). If a generated alt exceeds its hard cap the **build fails**; the fix is
  shortening fixed boilerplate (trim order in §4), never slicing a data string, never `…`.
  Alt must be single-line (the `NN.jpg - {alt}` txt format); collapse field whitespace,
  assert no `\n`, no double space, no `undefined|NaN|null`, no `.؛`, ends with `.`.
- **R5 — One visual clause, only when the visual carries information.** Format
  `تصویر: …` / `تصویر جلد: …`, ≤90 chars, naming the marked/meaningful element
  («با دایره مشخص شده»). Decorative art (ghost words, tape, punch dots, barcode bars,
  rotations/shadows, `≠` medallion shape) is never described — the `≠` *fact* is stated
  once in words on compare slides (§3.4). If the visual is pure decoration, omit the clause.
- **R6 — Digits, codes, scripts.** Quote data strings verbatim: Persian digits in fa text
  as printed (including non-zero-padded times such as CR-007's `۹:۲۰` — normalise in data,
  not in alt); Latin codes (A2, V2, LOT, CR-001) stay Latin. Spoken symbols as words:
  `≠`→«با علامت ≠»? No — write «در برابر» (the comparison itself) and omit the glyph;
  arrows in `scene.place` («کلینیک ← لابراتوار») are quoted as printed (a place string,
  not a symbol to expand); broken node = «قطع‌شده» in words (§3.5).
- **R7 — Brand & series strings only as printed.** Use `morvariz.label` verbatim on product
  slides; do not add series/brand names to slides that don't print them; do not transliterate
  a Latin-printing slide (or vice versa).
- **R8 — Furniture fields are excluded by name.** Never emit: `coverStamp`, `bench.footer`,
  `closing.foot`, `cost.kicker`/`root.kicker` as standalone fields (their text is already
  carried by the R2 prefix), page numbers, Latin footer codes. These repeat slide-01
  identification; they carry no slide-unique information. (If V4 furniture ever carries
  unique text, it must be promoted to a content field first.)
- **R9 — Empty-field policy.** A missing required field fails the build (assert in §7),
  with exactly two templated exceptions: a dialogue line without `who` renders as
  «بدون گوینده: «…»» (§3.2 — CR-004 until its data ticket closes), and an empty
  `root.verdict` omits the verdict clause (§3.5 — CR-008). `evidence.visual==='none'`
  omits the visual clause. Nothing else is silently dropped.
- **R10 — Locales.** fa alts are primary (the slide language). en/ar/de per-slide alts, if
  ever produced, must be generated field-for-field from the same §3 templates translated —
  never summarised from the fa alt. Post-level summary alts follow §6.

---

## 3. Per-slide-type templates (fa) — the regeneration spec

Field paths are into `case-room-data.cjs` episode objects (verified shapes: `scene.lines`
×3, `evidence.rows` ×3–6, `evidence.notes` ×2, `compare.rows` ×3–4, `root.nodes` ×4 with
exactly one `broken:true`, `cost.impacts` ×3, `rule.points` ×3–4, `morvariz.rows` ×4,
`bench.items` ×4 — templates join whatever the array holds and state the real count).
`{…}` = verbatim data string. Worked examples are CR-001, built from CR-001 data.

### 3.1 Cover (01) — target 180–320, hard 340

Fields: `caseNo`, `genre.fa`, `coverTitle`, `coverHook`, visual (§3.11 `coverVisualFa`).

```
جلد پروندهٔ {caseNo}، بخش {genre.fa}: «{coverTitle}» {coverHook} تصویر جلد: {coverVisualFa} اسلاید ۱ از ۱۰؛ سناریوی نمایشی با داده‌های ساختگی.
```

Example (CR-001): «جلد پروندهٔ ۰۰۱، بخش نسخه‌ها و تحویل کار: «نسخهٔ دوم را کی دید؟» همان یک تغییر، سه جا پراکنده است؛ صف تولید هنوز نسخهٔ ۱ را می‌سازد. تصویر جلد: برگه‌های روی‌هم با برچسب V2 و فلش‌های چرخشی. اسلاید ۱ از ۱۰؛ سناریوی نمایشی با داده‌های ساختگی.»

### 3.2 Scene (02) — target 300–480, hard 560

Fields: `scene.time`, `scene.kicker` (quoted — do not paraphrase it as «صحنهٔ آغازین» in
place of the printed kicker), `scene.place`, `scene.lead` (full, untruncated),
`scene.lines[].who/text` in data order. Count word = `scene.lines.length` in Persian digits.

```
صحنهٔ آغازین ساعت {scene.time} ({scene.kicker})، مسیر {scene.place}: {scene.lead} {lines.length} خط گفت‌وگو: {who} «{text}»؛ …
```

Missing `who` (R9): `بدون گوینده: «{text}»`.

Example (CR-001): «صحنهٔ آغازین ساعت ۱۶:۴۲ (شروع پرونده · سه‌شنبه)، مسیر کلینیک ← لابراتوار: دکتر زنگ می‌زند تا مطمئن شود تغییر رنگ رسیده. تکنسین می‌گوید آخرین چیزی که دیده نسخهٔ ۱ بوده. هیچ‌کس اشتباه نمی‌کند؛ هر کس فقط تکه‌ای از پرونده را در جیب خودش دارد. سه خط گفت‌وگو: دکتر «رنگ را A2 کردم، فرم لبه هم عوض شد»؛ تکنسین «ما نسخهٔ ۱ را داشتیم»؛ پذیرش «فکر کردم پیام تلفنی کافی است».»

### 3.3 Evidence (03) — target 300–520, hard 600

Fields: `evidence.tag` (already contains «سند ۱ / …» — use as the prefix, do not re-prefix),
`evidence.title`, `evidence.subtitle` (the demo/no-patient-data disclosure lives here —
load-bearing, §5.2), `evidence.stamp`, `evidence.rows[].k/v`, `evidence.notes[].text`,
visual (§3.11 `evidence.visualAltFa`; omit clause when `visual==='none'` and no override).

```
{evidence.tag}: «{evidence.title}» ({evidence.subtitle})، برچسب «{evidence.stamp}». ردیف‌های سند: {k} یعنی {v}؛ … یادداشت‌های روی سند: {notes.text}؛ …
```

Row order = data order. Visual clause, when present, goes between rows and notes:
`… تصویر: {evidence.visualAltFa} یادداشت‌های روی سند: …`

Example (CR-001): «سند ۱ / پیام و گفت‌وگو: «تغییر رنگ، بیرون از پرونده» (بازسازی گفت‌وگوی نمایشی)، برچسب «ثبت‌نشده». ردیف‌های سند: کانال تغییر یعنی پیام صوتی + تماس تلفنی؛ ثبت روی پرونده یعنی هیچ‌کدام از تغییرها؛ نسخهٔ فعال تولید یعنی نسخهٔ ۱ — رنگ A1، لبهٔ گرد. یادداشت‌های روی سند: پیام صوتی روی پرونده نیست؛ برگهٔ کنار میز فقط دست تکنسین است.»

### 3.4 Compare (04) — target 360–560, hard 620

Fields: `compare.tag`, `compare.leftTitle/leftTag` (visually-right column), `compare.rightTitle/rightTag`
(visually-left), `compare.rows[].label/a/b` (`a` belongs to `leftTitle`, `b` to `rightTitle`),
`compare.verdict`, `compare.note`. The «ترتیب خواندن از راست به چپ» clause is boilerplate
stated once, immediately after the two titles.

```
{compare.tag}: مقایسهٔ «{leftTitle}» ({leftTag}) در برابر «{rightTitle}» ({rightTag})؛ ترتیب خواندن از راست به چپ. {label}: «{a}» در برابر «{b}»؛ … نتیجه: «{verdict}». {note}
```

Example (CR-001): «سند ۲ / دو روایت از یک کار: مقایسهٔ «نسخهٔ روی میز» (V2) در برابر «نسخهٔ در تولید» (V1)؛ ترتیب خواندن از راست به چپ. رنگ: «A2» در برابر «A1»؛ فرم لبه: «تیزتر» در برابر «گرد»؛ آخرین ثبت: «برگهٔ دستی» در برابر «نسخهٔ ۱». نتیجه: «اختلاف وارد تولید شد». نسخهٔ دوم نه روی پرونده ثبت شد، نه به صف تولید رسید؛ فقط در پیام و برگه ماند.»

### 3.5 Chain (05) — target 320–520, hard 580

Fields: `root.statement`, `root.nodes[].n/label/sub` in data order (۰۱→۰۴), the single
`broken:true` node (name it — do not use a generic «مرحلهٔ قطع‌شده…» clause),
`root.breakNote`, `root.verdict` (omit clause if empty, R9).

```
نقشهٔ علت: {root.statement} زنجیره: {n} {label} ({sub})، سپس … گرهٔ {broken.n} ({broken.label}) قطع‌شده است. نقطهٔ شکست: {breakNote} جمع‌بندی: «{verdict}».
```

(The broken-node clause is inserted directly after that node's own entry in the chain
enumeration, not appended at the end.)

Example (CR-001): «نقشهٔ علت: تصمیم در حافظهٔ سه نفر پخش شد و هیچ‌کدام مالکش نبود. زنجیره: ۰۱ کلینیک (پیام صوتی و شفاهی)، سپس ۰۲ پذیرش (تماس بدون ثبت)، سپس ۰۳ تکنسین (برگهٔ کنار میز)، سپس ۰۴ تولید (هنوز روی نسخهٔ ۱)؛ گرهٔ ۰۴ (تولید) قطع‌شده است. نقطهٔ شکست: شکاف بین برگهٔ میز و صف تولید؛ تصمیم وارد پرونده نشد. جمع‌بندی: «هر تغییر تا ثبت نشود، رسمی نیست».»

### 3.6 Cost (06) — target 220–360, hard 400

Fields: `cost.word`, `cost.lead`, `cost.impacts[]`, `cost.note`. Count word = impacts.length.

```
پوستر هزینهٔ واقعی با واژهٔ بزرگ «{cost.word}»: {cost.lead} {impacts.length} اثرِ فهرست‌شده: {impacts joined «؛ »}. برچسب پایانی: «{cost.note}».
```

Example (CR-001): «پوستر هزینهٔ واقعی با واژهٔ بزرگ «دوباره‌کاری»: هیچ عددی در گزارش نیامد؛ همین سه چیز کافی است که پرونده را گران کند. سه اثرِ فهرست‌شده: نوبت بیمار عقب افتاد؛ یک پروتز دوباره ساخته شد؛ اعتماد بین دو تیم ترک خورد. برچسب پایانی: «زمان + اعتماد».»

### 3.7 Rule (07) — target 220–420, hard 480

Fields: `rule.label` (prefix = text before «·», e.g. «قاعدهٔ اتاق پرونده»), `rule.statement`,
`rule.points[].title/text` numbered in data order (۰۱, ۰۲, … — generate the numeral, do not
hardcode «سه قدم»). Count word = points.length.

```
{rule.label-prefix}: «{rule.statement}» {points.length} قدم زیر آن: ۰۱ {points[0].title} — {points[0].text}؛ …
```

Example (CR-001): «قاعدهٔ اتاق پرونده: «یک پرونده، یک نسخهٔ معتبر» سه قدم زیر آن: ۰۱ ثبت کن — هر تغییر تا روی پرونده ثبت نشود، رسمی نیست؛ ۰۲ نام ببر — تأییدکنندهٔ تغییر باید روی همان ردیف معلوم باشد؛ ۰۳ نگه دار — نسخهٔ قبلی پاک نمی‌شود؛ کنارش می‌ماند تا قابل برگشت باشد.»

### 3.8 Product (08) — target 320–540, hard 600

Fields: `morvariz.label` (verbatim brand prefix, R7), `morvariz.statement`,
`morvariz.rows[].time/who/text/tag`, `morvariz.footer`, plus `productShotAltFa` (§3.11)
**iff** the V4 product slide actually shows a screenshot — clause sits between statement
and timeline; omit entirely for a pure ledger render.

```
{morvariz.label}، روی همان پرونده: {morvariz.statement} [تصویر: {productShotAltFa}] خط زمانی: {time} {who} «{text}» (برچسب {tag})؛ … {morvariz.footer}
```

Example (CR-001): «در Morvariz، روی همان پرونده: تغییر روی همان پرونده می‌نشیند و نسخهٔ فعال را همه از یک جا می‌خوانند. خط زمانی: ۱۶:۰۵ کلینیک «نسخهٔ ۱ ثبت شد» (برچسب ثبت)؛ ۱۶:۳۸ دکتر «تغییر: A2، لبهٔ تیزتر» (برچسب تغییر)؛ ۱۶:۴۱ تکنسین «تغییر روی پرونده ثبت شد؛ نسخهٔ قبلی هم کنارش ماند» (برچسب تأیید)؛ ۱۶:۴۲ تولید «تولید از همان پرونده می‌خواند؛ سابقهٔ تغییر هم معلوم است» (برچسب تولید). پرسش «کدام نسخه معتبر است؟» دیگر به تماس تلفنی نیاز ندارد.»

### 3.9 Bench (09) — target 200–340, hard 380

Fields: `bench.title`, `bench.items[]`. Count word = items.length (4 in current data).
Never emit title-only: the items *are* the slide.

```
کارت میز برای بُردن و چسباندن: «{bench.title}» {items.length} خط برای چک‌کردن: {items joined «؛ »}.
```

Example (CR-001): «کارت میز برای بُردن و چسباندن: «قبل از شروع کار، این چهار خط را چک کن.» چهار خط برای چک‌کردن: نسخهٔ فعال روی پرونده معلوم است؛ نام تأییدکنندهٔ تغییر ثبت شده؛ پیام صوتی به یک ردیف روی پرونده تبدیل شده؛ تولید از آخرین تغییر خبر دارد.»

### 3.10 Closing (10) — target 110–220, hard 260

Fields: `closing.quote`, `closing.cta`, `closing.next` (already label-prefixed in data —
do not add another «قسمت بعد:»).

```
پایان پرونده: «{closing.quote}» {closing.cta} {closing.next}.
```

Example (CR-001): «پایان پرونده: «حافظهٔ آدم‌ها جای نسخه‌ها نیست.» این را برای تیمی بفرست که نسخه‌ها را در گفت‌وگو نگه می‌دارد. پروندهٔ بعدی: اسکن ناقص.»

### 3.11 Visual-clause sources (new required data)

The motif/`visual` enum codes are renderer keys, not prose — an alt cannot be derived from
the code alone. V4 data must carry, per episode:

- `coverVisualFa` (required, ≤90 chars): one clause describing the actual cover art.
  Default mapping from the current `motif` values (verify each against the final V4 render;
  if V4 covers use 3D models, replace with the model description + «نمایشی، در مقیاس واقعی نیست»):

  | `motif` | Default `coverVisualFa` |
  |---|---|
  | version | برگه‌های روی‌هم با برچسب V2 و فلش‌های چرخشی |
  | arch | قوس اسکن‌شده با گوشهٔ ناقصِ مشخص‌شده با دایره |
  | clock | ساعت دیواری با برچسب «امروز» و علامت ضربدر |
  | shades | کارت‌های نمونه‌رنگ A1 تا B2 با قاب برجسته دور A2 |
  | release | حلقهٔ امتیاز ۷/۸ بررسی‌شده کنار مثلث هشدار با برچسب «هشدار باز» |
  | parcel | جعبهٔ پستی با فلش نقطه‌چین و برچسب بارکد |
  | ledger | رسید/فاکتور دندانه‌دار با تیک و برچسب «مانده؟» |
  | shelf | قفسهٔ سه‌طبقه با برچسب‌های LOT و خانهٔ خالی رزرو |
  | machine | طرح خطی دستگاه میلینگ با نشان ساعت و فلش |
  | tag | کارت قیمت آویزان با نوشتهٔ «قیمت؟» |
  | loop | برگه با فلش‌های چرخشی رفت‌وبرگشت |
  | tally | گیره‌تخته با خط‌های شمارش چهارخطی |
  | notes | برگه با دو کارتک کوچک روی آن |
  | phone | شکل انتزاعی پرونده کنار دایرهٔ علامت سؤال |
  | shift | ساعت با فلش‌های چرخشی و دو کارتک |
  | sign | فرم با مداد و تیک پایینی |
  | filephone | گوشی با تصویر و برگهٔ جداگانه با فلش نقطه‌چین |
  | record | برگه با نمودار نقطه‌ای مسیر |

- `evidence.visualAltFa` (required iff `evidence.visual !== 'none'`): describes the
  evidence mini-visual (`scan|shades|gauge|shipping|invoice|stock|steps|quote|chatrows`).
  Enum defaults may seed the text, but each episode's clause must be verified against its
  render (e.g. `gauge` ⇒ «حلقهٔ ۷/۸ با متن …» only where the episode is about 7/8).
  Text already present in `rows`/`notes` is not repeated in the clause.
- `productShotAltFa` (required iff slide 08 renders a screenshot; V3's
  `tokens.screenshot` map covers only 6 topics): one clause naming the product surface
  shown + «دادهٔ نمایشی». Never invent UI elements the screenshot doesn't show.

---

## 4. Regeneration spec (for the V4 builder)

1. **One builder.** Replace both `altLines()` functions with a single
   `buildAlt(episode, position)` implementing §3, called by the V4 package builder.
   Delete the `t(s,n)` truncation helper and every per-field cap (D1, D2).
2. **No scrub on alt inputs.** Build alts from the episode object exactly as rendered (D4).
   If V4 branding renames the series, rename it in the data fields (`rule.label`,
   `genre`, …) — templates read those fields (R2), so alts follow automatically.
3. **Joins & counts.** Arrays join with `؛ ` and a final `.`; counts («سه قدم»، «چهار خط»)
   are generated from `array.length` in Persian digits — never hardcoded.
4. **Whitespace/punctuation hygiene.** Collapse internal whitespace in each data string;
   assert output has no `\n`, no double space, no `.؛`, no `…`, ends with `.` (D7).
5. **Trim order** (only if a hard cap is exceeded — build fails first, §7): visual clause →
   orientation boilerplate («؛ ترتیب خواندن از راست به چپ» may shorten to «از راست به چپ»)
   → count phrases → **never** rows/cells/nodes/items/steps. If still over, the slide copy
   is too long — ticket to copy, do not truncate.
6. **Blocking data tickets before regeneration:** CR-004 `scene.lines[2].who` (D6a);
   CR-008 `root.verdict` copy or accept R9 omission (D6b); CR-012 rule statement (D6c);
   CR-002 duration contradiction (D6d). Add `coverVisualFa` (×18), `evidence.visualAltFa`
   (×episodes with `visual!=='none'`), `productShotAltFa` (×screenshot episodes) (§3.11).
7. **Output format:** unchanged — `alt-texts.txt`, one line per slide,
   `NN.jpg - {alt}`. The uploader pastes line *N* into slide *N*'s alt field; generation
   must be deterministic from data (no hand-edited txt files).

---

## 5. Visual readability: contrast & minimum type size at 375px

Alt completeness does not fix low contrast for low-vision sighted users. The demo/synthetic
disclosure and every load-bearing row must also be *seen* to be read. Canvas is 1080×1350;
a 375px-wide phone renders it at scale **375/1080 ≈ 0.347** (375×469). Effective size is
what matters — there is no pinch-zoom affordance while swiping a carousel.

### 5.1 Canvas → effective size at 375px

| Canvas px | 16 | 19 | 20 | 22 | 24 | 26 | 28 | 30 | 32 | 36 | 40 |
|---|---|---|---|---|---|---|---|---|---|---|---|
| @375px | 5.6 | 6.6 | 6.9 | 7.6 | 8.3 | 9.0 | 9.7 | 10.4 | 11.1 | 12.5 | 13.9 |

For reference: V3 shipped 18–21px classes (product tag 18px, image captions 19px, kickers/
footers 20–21px, `tokens.cjs` label/mono 20px, small 22px) = **6.3–7.6px effective** —
below comfortable reading size, and several carry load-bearing meaning (times, tags, row
keys, the synthetic-data disclosure).

### 5.2 Tier rules (apply to every text class; map each `03-typography-v4.md` §4 class to a tier)

| Tier | Contents | Min canvas size | Min contrast (WCAG AA) | Weight |
|---|---|---|---|---|
| **T1 load-bearing** | Body values: evidence row values, compare cell values, bench items, rule step text, product row text, scene lead/lines, **the demo/synthetic disclosure wherever it sits** | **≥28px** (≥9.7 @375); 22–27px allowed only as compensation (below) | **≥7:1 target**, 4.5:1 absolute floor | ≥500; ≥700 if <32px |
| **T2 secondary** | Row keys (`ev-k`, `cmp-k`), times, speaker names, tags/pills/stamps, kickers, node sub-labels, evidence/compare notes | **≥22px** (≥7.6 @375) | ≥4.5:1 | ≥700 for labels/times/tags |
| **T3 furniture** | Page numbers, series wordmark, Latin footer code — **zero unique information** | ≥17px (16px Latin code token is the sole exception) | ≥3:1 | any |

- **Compensation rule:** a T1 class at 22–27px canvas is acceptable only with contrast
  ≥7:1 **and** weight ≥700 **and** line-height ≥1.6. Otherwise raise the size or split/redesign
  the slide — never shrink below the floor to fit.
- **Disclosure is T1, always.** «نمایشی — بدون اطلاعات بیمار» / «داده‌های ساختگی» may not sit
  in a 19–22px footer/subtitle class. If the evidence subtitle carries it at support size,
  that subtitle is T1 by content and must meet the T1 row.
- **Nothing informational below 22px canvas; nothing at all below 16px.** Any class below
  its tier floor must appear in an explicit exemption list in the QA script (§7) with its
  alt duplication noted — silent small text fails the gate.
- **Never colour-alone.** Bad compare column, broken chain node, stamps/chips: always
  icon/shape **plus** text (≠ medallion + verdict line; ✕ + dashed connector + «قطع‌شده»
  in alt). Fill colour alone never carries the meaning.

### 5.3 Contrast: measured pairs & token rules

Computed from V3 Lab-Noir tokens (`tokens.cjs`/`base-css.cjs`) — V4 accents must pass the
same computation on **every surface they appear on** (bg, porcelain, screenshot scrim):

| Pair | Ratio | Verdict |
|---|---|---|
| Ink `#F2EFE6` / bg `#0B100E` | 16.68:1 | Pass |
| Muted `#A9B8B1` / bg | 9.30:1 | Pass |
| Accents on bg: teal `#3EC6B4` / gold `#E3B04B` / salmon `#E88A5A` | 9.08 / 9.66 / 7.50 :1 | Pass (V3 accents are safe) |
| Ink on accent (product/ledger pills) | 9.08 / 9.66 / 7.50 :1 | Pass |
| Porcelain ink `#16130E` / porcelain `#F4F1E9` | 16.41:1 | Pass |
| Porcelain muted `#5C665F` / porcelain | 5.28:1 | Pass ratio; at 19–25px it is T2-by-size — needs ≥700 weight |
| Rule text `#4A544E` / porcelain | 6.97:1 | Pass |
| Chip `#9E2A0E` / porcelain | 6.67:1 | Pass |
| Faint `#6E7F78` / bg (image captions, 19px) | 4.54:1 | Borderline pass at ≥24px bold only; **fail at 19px** — captions carrying content are T2 minimum |
| Faint at 60% opacity over bg (effective `#46534E`) | 2.38:1 | **Fail** — opacity-blended text computes on the *blended* colour |

Legacy warning: if any V4 surface revives the old newsprint volumes, base vermilion
`#E4491F` on `#F3EBDD` (3.36:1) and base gold `#C8891B` (2.52:1) fail even large-text AA
at small sizes — small accent text must use the darkened tokens (`#A62B0C` 5.97:1,
`#7A4D0B` 6.13:1), as measured in the predecessor audit.

**Token rules:** (1) compute every text/background pair from the final blended colour
(opacity, scrim over screenshots) against the actual surface — token-on-token arithmetic
alone is not evidence; (2) no text over a product screenshot without a scrim that keeps
the pair ≥4.5:1 (≥7:1 for T1); (3) each volume accent must pass on bg **and** porcelain
**and** as pill-fill behind ink — an accent that fails any surface it appears on is
restricted to display sizes (≥T1-large, ≥3:1) on that surface or replaced.

### 5.4 The 375px check (per slide, before publish)

Export each slide scaled to **375×469** and inspect at 100% (no zoom):

1. T1 text readable without pinch-zoom: disclosure line, every row key+value (03/04),
   bench items (09), product times+who+text+tag (08), rule steps (07).
2. T2 text legible at arm's length; failing that, the class is promoted to T1 size/contrast.
3. No T3 furniture item is the sole carrier of any fact (else it isn't T3).
4. Colour-alone check: cover the colour layer mentally — bad column / broken node /
   stamp state still identifiable from icons+text (§5.2).

Automate the floor half: the renderer/QA must parse the final CSS and fail the build on
any text class below its tier minimum (§5.2) that isn't on the exemption list. The human
375px pass covers contrast-over-image and scrim cases automation can't see.

---

## 6. Post-level summary alt (per episode, not per slide)

Keep the fa frame (it passes): «کاروسل ده‌اسلایدی «اتاق پرونده»، پروندهٔ ۰۰X: «عنوان». قلاب جلد…»
(123–162 chars). Rules: always include episode title + cover hook + synthetic-demo
disclosure; 110–160 chars; no hashtags. en/ar/de summaries must be **translations of the fa
frame** (title+hook+disclosure), not the current generic topic template («Ten-slide Case
Room dossier… about versions and handoffs») which conveys the shelf label, not the post —
a blind en/ar/de user currently gets no title and no hook. Worked fa→en (CR-001):
“Ten-slide Case Room dossier, case 001: ‘Who saw version two?’ One change, scattered in
three places; production is still building version 1. Synthetic demo case.”

---

## 7. QA gates (all must pass before any V4 package ships)

**Alt gates (scripted, over all 180):**

1. Field-presence assert per position — alt contains every required string:
   01 `coverTitle, coverHook, genre.fa`; 02 `scene.time, scene.kicker, scene.place,
   scene.lead, scene.lines[].who**, scene.lines[].text` (**or the R9 narration form);
   03 `evidence.tag/title/subtitle/stamp, rows[].k, rows[].v, notes[].text`;
   04 `compare.leftTitle/rightTitle/leftTag/rightTag, rows[].label/a/b, verdict, note`;
   05 `root.statement, nodes[].n/label/sub, breakNote` (+ `verdict` where non-empty);
   06 `cost.word/lead, impacts[], note`; 07 `rule.statement, points[].title/text`;
   08 `morvariz.statement, rows[].time/who/text/tag, footer`;
   09 `bench.title, items[]`; 10 `closing.quote/cta/next`.
   (This is exactly the §1.2 test that currently scores 0/18 on structured fields.)
2. Length assert: target ranges §3; hard cap ≤620 (per-type hards in §3).
3. Forbidden-pattern assert: no `…` truncation char from generation, no
   `undefined|NaN|null`, no double space, no `.؛`, no `\n`, no `#` hashtag, ends with `.`.
4. No-duplicate assert across the 180; prefix assert (each alt opens with its §3 prefix).
5. Data asserts: `scene.lines[].who` present (or R9 exception logged), exactly one
   `root.nodes[].broken`, `coverVisualFa` present ×18, `evidence.visualAltFa` present
   wherever `visual!=='none'`, `productShotAltFa` present wherever slide 08 shows a screenshot.

**Visual gates (scripted + human):**

6. CSS floor lint: every text class meets its §5.2 tier minimum or is on the exemption list.
7. Contrast computation: every text/surface pair (blended colours, incl. screenshot scrims)
   passes its tier ratio (§5.3); results tabled in the QA report.
8. 375px human pass (§5.4) on all 180, recorded per slide type (disclosure on 03, items on
   09, times/tags on 08 spot-checked at minimum — full pass preferred).

**Honest status vocabulary:** a slide is `PASS` only when its alt passes gates 1–5 *and*
its render passes 6–8. `FAIL` = any gate red. There is no "alt-complete but illegible"
pass state — the two halves of this file are one gate.
