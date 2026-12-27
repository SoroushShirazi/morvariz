# 02 — Senior Persian Editor · CASE ROOM 019 (`cr-019-access`)

**Verdict:** Solid, readable, largely natural Persian. Ships after the P0 fixes below.
**Persian copy score: 7.5 / 10** (caption 7.5, slides 7.5 — clarity is high, but one real spelling error, three stiff calques, a repetitive cost lead, and a CTA formula reused from 17 of the previous 18 episodes keep it out of the 8.5+ band.)

## Scope reviewed
- Caption `texts.fa.text`: `tools/social-studio/content/drafts/2026-12-30-case-room-019-access.json` (line 162) — identical to `caption.fa` in `Morvariz-Content-Studio/00-Brand-System/templates/case-room-data.cjs` (line 1117). **Any caption change must be made in both places.**
- Slide strings: `cr-019-access` in `case-room-data.cjs` lines 1004–1128 (cover, scene, evidence, compare, root, cost, rule, morvariz, bench, closing).
- Rendered slides 01–10: `Morvariz-Content-Studio/03-Processed-Assets/posts/fa/case-room/cr-019-access/01.jpg … 10.jpg` (all ten viewed; 03, 05, 06, 07, 08 zoomed for ZWNJ / wrapping checks).
- CTA variation checked against all prior `closing.cta` and caption endings in `case-room-data.cjs` and `case-room-data-extra.cjs`.
- No other files were edited. Alt-text sync notes are listed at the end for the orchestrator.

## 1. What already works (do not touch)
- `coverTitle`: «کلید کار دست کیست؟» — short, concrete, reads perfectly on the cover.
- `coverHook`: «یک رمز بین سه نفر می‌چرخید. ترخیصی که روی آن حساب ثبت شد، اسم آدمش را نداشت.» — vivid, no cliché, breaks cleanly over two lines.
- Scene dialogue (`گفتند با حساب پذیرش وارد شوم.` / `ترخیص را چه کسی ثبت کرد؟` / `آن روز من سر کار نبودم.`) — the most natural writing in the episode; sounds like a real lab.
- `rule.statement`: «هر نقش، فقط کلید کار خودش را دارد.» — strong, plain, on-theme.
- `closing.quote`: «رمز مشترک کار را جلو نمی‌برد؛ فقط صاحبش را پنهان می‌کند.» — best line of the set; keep exactly.
- `compare.verdict` «دسترسی مشترک یعنی امضای بی‌نام» and `evidence.notes[0]` «دسترسی مشترک، سابقهٔ کار را بی‌نام می‌کند» — good motif consistency (بی‌نام / امضا / کلید).
- Punctuation is consistently Persian (؛ ، .), digits are Persian, disclaimer line «این پرونده نمایشی است و داده‌هایش ساختگی‌اند.» is present and unambiguous.

## 2. ZWNJ audit
Source data is **correct**. Codepoint check on `case-room-data.cjs`:
- L1030 «هیچ‌کس» = `هیچ + U+200C + کس` ✔
- L1034 / L1097 «دست‌به‌دست» = `دست + U+200C + به + U+200C + دست` ✔
- L1061 «هیچ‌کس نمی‌دانست» = both ZWNJ present ✔
- L1111 «نمی‌برد / می‌کند», L1068 «شخصی‌اش», L1075 «پی‌بردن», L1076 «پاسخ‌گویی», caption «تازه‌کار، می‌چرخد، تصمیم‌های، بخش‌هایی» ✔
- **Only ZWNJ-family defect:** L1084 «هرکدام» — must be two words, «هر کدام» (see R-12). No other missing or misplaced ZWNJ found in caption or slides.

**Rendering caveat (not a data bug):** the render pipeline flattens ZWNJ inside heavy Estedad Black / tight body tracking, which makes some correct strings *look* joined on the JPGs:
- Slide 03 title: «به نام هیچ‌کس» renders visually as «هیچکس» (no gap), while the same word with the same ZWNJ renders with a clear gap on slide 05. Flagged for re-render; copy workaround in R-05.
- Slide 03 row 1 and slide 08 footer: «دست‌به‌دست» reads as near-joined «دستبه‌دست» at 19–25px. Copy workaround for the row in R-06; footer can stay if re-render widens ZWNJ, otherwise R-23b.

## 3. Caption review

**Structure:** hook → problem → rule → disclaimer → CTA. Correct order, good length, no AI-slop phrasing ("در دنیای امروز", "فراموش نکنید", "نکتهٔ کلیدی" etc. are absent). Rhythm is mostly varied; paragraph 2 has one run-on noun stack and the CTA is the series-default template.

| # | Priority | Issue | Exact replacement |
|---|---|---|---|
| C-1 | P1 | Opening is clear but flat — starts with a purpose clause («برای باز کردن فایل طراحی») so the tension arrives one sentence late. Also «فردا» here vs «روز بعد» on slide 02. | **Opening (first two sentences):** `رمز حساب پذیرش بین سه نفر می‌چرخید. تکنسین تازه‌کار برای باز کردن فایل طراحی، همان رمز را گرفت؛ روز بعد، ترخیص یک کار روی همان حساب ثبت شد و اسم صاحب تصمیم معلوم نبود.` *(intentionally echoes the cover hook; the first ~125 chars — the Instagram preview — now carry the whole conflict.)* |
| C-2 | P1 | Paragraph 2, sentence 2: three-item noun stack with «باز است» stranded at the end — stiff and slightly bureaucratic. Persian prefers the active verb form. | `وقتی نقش‌ها روشن نباشند، هر کسی که با آن حساب وارد شود می‌تواند لیست قیمت را ببیند، ترخیص ثبت کند یا عددهای مالی را عوض کند.` |
| C-3 | P1 | Paragraph 2, sentence 3: «دنبال این بگردد که» is acceptable spoken Persian but «این» is vague after a long sentence. | `بعد هم تیم باید دنبال این بگردد که این تغییر از کجا آمده.` |
| C-4 | P2 | Paragraph 3: «فقط به پرتال می‌رسد» is vague; «دسترسی دارد» is how a lab owner would actually say it. «مجوز جدا» → «مجوز جداگانه» reads better. | `هر نفر باید حساب خودش را داشته باشد و نقشش فقط همان بخش‌هایی را ببیند که برای کارش لازم است. ترخیص و تصمیم‌های مالی مجوز جداگانه دارند و حساب کلینیک هم فقط به پرتال دسترسی دارد، نه به بخش‌های داخلی لابراتوار.` |
| C-5 | **P0** | CTA repeats the «این را برای … بفرست» formula used in 17 of the previous 18 episodes (only 018 varied it). Needs a different verb and construction while staying in the same informal imperative register as the slides («چک کن», «بفرست»). | `قبل از فصل شلوغی، این کارت را به مدیر لابراتوار نشان بده تا نقش‌ها را یک بار با هم مرور کنید.` |

**Full recommended caption (copy-paste, both files):**

```
رمز حساب پذیرش بین سه نفر می‌چرخید. تکنسین تازه‌کار برای باز کردن فایل طراحی، همان رمز را گرفت؛ روز بعد، ترخیص یک کار روی همان حساب ثبت شد و اسم صاحب تصمیم معلوم نبود.

مشکل فقط یک رمز مشترک نبود. وقتی نقش‌ها روشن نباشند، هر کسی که با آن حساب وارد شود می‌تواند لیست قیمت را ببیند، ترخیص ثبت کند یا عددهای مالی را عوض کند. بعد هم تیم باید دنبال این بگردد که این تغییر از کجا آمده.

هر نفر باید حساب خودش را داشته باشد و نقشش فقط همان بخش‌هایی را ببیند که برای کارش لازم است. ترخیص و تصمیم‌های مالی مجوز جداگانه دارند و حساب کلینیک هم فقط به پرتال دسترسی دارد، نه به بخش‌های داخلی لابراتوار.

این پرونده نمایشی است و داده‌هایش ساختگی‌اند.

قبل از فصل شلوغی، این کارت را به مدیر لابراتوار نشان بده تا نقش‌ها را یک بار با هم مرور کنید.
```

Hashtags and caption `altText` need no change.

## 4. Slide-by-slide findings and exact replacements

All line numbers are in `Morvariz-Content-Studio/00-Brand-System/templates/case-room-data.cjs`.

### P0 — must fix

| ID | Line / field | Current | Problem | Exact replacement |
|---|---|---|---|---|
| R-01 | L1084 `rule.points[2].text` | `ثبت ترخیص و تصمیم‌های مالی هرکدام مجوز جدا دارند.` | **Spelling:** «هرکدام» is wrong; standard Persian is «هر کدام» (two words). Also «مجوز جدا» → «مجوز جداگانه». | `ثبت ترخیص و تصمیم‌های مالی، هر کدام مجوز جداگانه دارند.` |
| R-02 | L1112 `closing.cta` | `این را برای مدیر لابراتوار بفرست.` | Series-default formula (17/18 prior episodes, nearly verbatim to 007/013). | `این کارت را به مدیر لابراتوار نشان بده.` *(fits the strip one line; matches C-5 verb)* |
| R-03 | L1113 `closing.next` | `قسمت بعد: پرونده‌های تازه از اتاق پرونده` | **Renders wrong on slide 10:** the template already prints a small «قسمت بعد» label directly above the value, so the slide visibly reads «قسمت بعد» twice in a row. | `پرونده‌های تازه از اتاق پرونده` |

### P1 — clarity / naturalness / repetition

| ID | Line / field | Current | Problem | Exact replacement | Render impact |
|---|---|---|---|---|---|
| R-04 | L1020 `scene.lead` | `تکنسین تازه‌کار برای باز کردن فایل طراحی، رمز حساب پذیرش را گرفت. همان حساب روز بعد برای ثبت ترخیص استفاده شد و حالا معلوم نیست تصمیم مال چه کسی بود.` | Passive «برای ثبت ترخیص استفاده شد» is translationese. | `تکنسین تازه‌کار برای باز کردن فایل طراحی، رمز حساب پذیرش را گرفت. همان حساب روز بعد ترخیص را ثبت کرد و حالا معلوم نیست تصمیم مال چه کسی بود.` | Slide 02 fits same 3 lines. |
| R-05 | L1030 `evidence.title` | `هر کار با یک حساب، به نام هیچ‌کس` | ZWNJ is correct in data, but the 46px Estedad Black title renders «هیچ‌کس» joined on slide 03 (looks like یک کلمه). Removing the ZWNJ-dependent word makes the flagship evidence title render cleanly. | `هر کار با یک حساب، بدون امضا` | Re-render slide 03. Still 2 lines, same weight; ties to «امضای بی‌نام». |
| R-06 | L1034 `evidence.rows[0].v` | `رمز بین سه نفر دست‌به‌دست می‌شد` | (a) «دست‌به‌دست» renders near-joined at 25px on slide 03; (b) «رد و بدل می‌شد» is what a technician actually says about a shared password, and avoids the ZWNJ cluster. | `رمز بین سه نفر رد و بدل می‌شد` | Re-render slide 03; row gets shorter, no wrap risk. |
| R-07 | L1041 `evidence.notes[1].text` | `نقش هر نفر باید از حساب خودش بیاید` | Abstract calque («role must come from the account»). | `هر نقش باید حساب خودش را داشته باشد` | Re-render slide 03; fits the 2-line black note box (shorter: 36 vs 38 chars). |
| R-08 | L1051 `compare.rows[0].b` | `حساب خود هر نفر` | Grammatically awkward word order. | `حساب شخصی هر نفر` | Re-render slide 04; same length (fits 1 line). |
| R-09 | L1053 `compare.rows[2].a` | `هر حسابی که باز باشد` | Colloquial ambiguity: «باز باشد» = open/logged-in, unclear to a lab owner reading the left column. | `هر کس که وارد شود` | Re-render slide 04; shorter, fits 1 line. |
| R-10 | L1063 `root.nodes[0].sub` | `بین پذیرش و تولید` | Statement directly above says «بین سه نفر», node says two departments; scene has three people (technician, manager, reception). | `بین سه نفر` | Re-render slide 05; shorter, fits 1 line. |
| R-11 | L1065 `root.nodes[2].label` | `ترخیص ثبت شد` | **Wraps badly on slide 05:** the orange box breaks as «ترخیص ثبت / شد» — orphan «شد» on line 2, which in turn pushes the sub-line to 3 lines. | `ثبت ترخیص` | Re-render slide 05; one line, and matches the compare row label «ثبت ترخیص». Sub `نام صاحب حساب، نه آدم کار` stays. |
| R-12 | L1068 `root.breakNote` | `بین هر نقش و حساب شخصی‌اش، مرزی نبود که نشان دهد چه کسی چه مجوزی دارد.` | Logic is slightly tangled: «مرزی نبود که نشان دهد» — a boundary doesn't "show" permission; what was missing was a clear link between role and account. | `مرز نقش‌ها و حساب‌ها روشن نبود؛ برای همین معلوم نبود چه کسی چه مجوزی دارد.` | Re-render slide 05; shorter (79 vs 84 chars), stays on one line in the dashed box. |
| R-13 | L1069 `root.verdict` | `دسترسی بی‌صاحب، سابقهٔ کار را بی‌اعتبار می‌کند.` | «بی‌صاحب» is a coined adjective and breaks the episode's own motif (بی‌نام / امضا). | `دسترسی بی‌نام، سابقهٔ کار را بی‌اعتبار می‌کند.` | Re-render slide 05; shorter, same 2-line wrap. |
| R-14 | L1074 `cost.lead` | `وقتی همه با یک حساب وارد می‌شوند، ترخیص و قیمت هم برای هر کسی که وارد شود باز است.` | «وارد می‌شوند … وارد شود» repeats in one sentence, and the sentence is nearly a copy of `compare.note` (L1057). | `با یک حساب مشترک، ترخیص و قیمت برای هر کس که با آن حساب وارد شود باز است.` | Re-render slide 06; 3 lines, same block. |
| R-15 | L1075 `cost.impacts[1]` | `تیم برای پی‌بردن به تغییرها وقت گذاشت` | «پی‌بردن به تغییرها» is stiff and plural «تغییرها» is unnatural; also wraps with orphan «گذاشت» on slide 06. | `تیم وقت گذاشت تا بفهمد چه چیزی عوض شده` | Re-render slide 06; 10 chars shorter, orphan «گذاشت» disappears. |
| R-16 | L1076 `cost.note` | `دسترسی مشترک = پاسخ‌گویی نامعلوم` | «=» slogan formula + nominal «پاسخ‌گویی نامعلوم» is stiff and slightly AI-formulaic. | `حساب مشترک، پاسخ‌گویی را بی‌نام می‌کند` | Re-render slide 06; fits the footer line (39 vs 34 chars) and keeps the بی‌نام motif. |
| R-17 | L1083 `rule.points[1].text` | `فقط بخش‌هایی که کارش لازم دارد دیده و تغییر داده شود.` | Double passive («دیده و تغییر داده شود») is bureaucratic and hard to parse aloud; orphan «شود.» on line 2 on slide 07. Also title «کمترین دسترسی» (L1082) is security jargon. | Text: `هر کس فقط بخش‌های لازم برای کارش را ببیند و تغییر دهد.` — Title (optional, plainer): `دسترسی به‌اندازهٔ کار` | Re-render slide 07; text wraps as ~«هر کس فقط بخش‌های لازم برای کارش را» / «ببیند و تغییر دهد.» — no orphan. |
| R-18 | L1085 `rule.points[3].text` | `کاربر کلینیک فقط امکانات پرتال را ببیند، نه بخش‌های داخلی لابراتوار.` | «کاربر کلینیک» vs «حساب کلینیک» elsewhere; use the same term across slides. | `حساب کلینیک فقط امکانات پرتال را ببیند، نه بخش‌های داخلی لابراتوار.` | Re-render slide 07; same length, same wrap. |
| R-19 | L1090 `morvariz.statement` | `در Morvariz هر نقش مجموعه‌ای مشخص از دسترسی‌ها دارد؛ ترخیص، مالی و پرتال کلینیک از هم جدا هستند.` | «مجموعه‌ای مشخص از دسترسی‌ها دارد» is a literal calque of "has a defined set of permissions". | `در Morvariz هر نقش دسترسی‌های مشخص خودش را دارد؛ ترخیص، مالی و پرتال کلینیک از هم جدا هستند.` | Re-render slide 08; 3 lines, tighter. |
| R-20 | L1093 `morvariz.rows[1].text` | `با حساب خودش وارد شد و بخش‌های بیرون نقشش را ندید` | «بخش‌های بیرون نقشش» is colloquial-compressed and reads awkwardly. | `با حساب خودش وارد شد و بخش‌های خارج از نقشش را ندید` — *if it wraps and orphans «ندید», use shorter:* `با حساب خودش وارد شد و بخش‌های دیگر را ندید` | Re-render slide 08; verify single line. |
| R-21 | L1094 `morvariz.rows[2].text` | `ثبت ترخیص فقط برای نقش دارای مجوز کیفیت باز است` | «باز است» calque again; active verb is clearer and matches the timeline's action voice. | `ترخیص را فقط نقش دارای مجوز کیفیت می‌تواند ثبت کند` | Re-render slide 08; same length, 1 line. |
| R-22 | L1095 `morvariz.rows[3].text` | `حساب پرتال فقط امکانات پرتال را دارد؛ بخش‌های داخلی لابراتوار برایش باز نیست` | «پرتال … پرتال» twice in six words; row is labeled «کلینیک», so «حساب کلینیک» is clearer. | `حساب کلینیک فقط به امکانات پرتال دسترسی دارد؛ بخش‌های داخلی لابراتوار برایش باز نیست` | Re-render slide 08; 2 lines, likely breaks around «…بخش‌های داخلی / لابراتوار برایش باز نیست» — check. |
| R-23 | L1104 `bench.items[1]` | `نقش هر نفر با کارهایی که واقعاً انجام می‌دهد می‌خواند` | «با … می‌خواند» can be misread as "reads" at a glance; «هم‌خوان است» removes the double meaning. | `نقش هر نفر با کارهایی که واقعاً انجام می‌دهد هم‌خوان است` | Re-render slide 09; 3 chars longer, still 1 line. |
| R-24 | L1106 `bench.items[3]` | `حساب کلینیک فقط وارد پرتال می‌شود` | Slightly odd phrasing; «دسترسی دارد» is consistent with caption and clearer. | `حساب کلینیک فقط به پرتال دسترسی دارد` | Re-render slide 09; shorter, 1 line. |

### P2 — optional polish (worth it only if a re-render is already happening)

| ID | Line / field | Current | Note / optional replacement |
|---|---|---|---|
| R-25 | L1092 `morvariz.rows[0].text` | `برای تکنسین جدید نقش ساخت؛ فقط دیدن پرونده و بخش تولید` | Telegraphic; slide 08 wraps with orphan «تولید» on line 2. `برای تکنسین جدید نقش ساخت تا فقط پرونده و بخش تولید را ببیند.` — full clause and balanced tail («…تولید را ببیند.»). |
| R-26 | L1101 `bench.title` | `قبل از دادن دسترسی، این چهار خط را چک کن.` | «چهار خط» is fine and reads well on slide 08/09; could be «این چهار مورد را چک کن» for precision. Keep as-is unless re-rendering. |
| R-27 | L1105 `bench.items[2]` | `دسترسی ترخیص و مالی از دسترسی تولید جداست` | Correct as-is. Adding one comma — `دسترسی ترخیص و مالی، از دسترسی تولید جداست` — helps the eye parse the two-item subject. |
| R-28 | L1033–1037 `evidence.rows` | rows | Row labels «تکنسین جدید» and «لیست قیمت» wrap to two lines on slide 03 («تکنسین / جدید», «لیست / قیمت»). Not broken, but the crop shows it is the label column (`min-width:186px`), not the copy. No copy change needed; optional label shorten «تکنسین تازه» or widen `b` in CSS if a layout agent touches it. |

## 5. Rendering / wrapping flags (copy-side summary for the design owner)

1. **Slide 10 — duplicated «قسمت بعد»:** template `.close-next` label + `closing.next` value both say «قسمت بعد». Copy fix R-03.
2. **Slide 03 — title «هیچ‌کس» visually collapses ZWNJ** in Estedad Black 46px, rendering as «هیچکس» (and «دست‌به‌دست» as «دستبه‌دست» in row 1). Source data has U+200C in the right places. Copy workarounds R-05 and R-06 remove the dependency; also worth a renderer/font check before re-render because the same word renders correctly on slide 05.
3. **Slide 05 — node 03 orphan wrap:** «ترخیص ثبت / شد». Copy fix R-11 (`ثبت ترخیص`).
4. **Slide 06 — every impact bullet orphans its final verb** («…ثبت / شد», «…وقت / گذاشت», «…خارج / شد»). R-15 fixes bullet 2; for bullets 1 and 4 this is column-width, not copy. If no CSS change is allowed, safe shorter variants: bullet 1 `تصمیم اشتباه، به نام آدم اشتباه ثبت شد` (same length, no gain) — better to widen the paper card or reduce `.impact` font by 1px. Bullet 4 could be `کنترل مالی و ترخیص از دست رفت` if a shorter line is required (drops «دسترسی», so only as last resort).
5. **Slide 07 — point 02 orphan «شود.»** fixed by R-17. Point 04 is fine. Point 03 will render «هر کدام» with a real space after R-01 (currently «هرکدام» is visibly jammed).
6. **Slide 08 — footer «دست‌به‌دست» renders tight** («دستبه‌دست») at 19px, and row 1 orphans «تولید». Row 1 fixed by R-25; footer keeps correct ZWNJ in data — if the font still collapses it after re-render, alternate footer: `هر کار با نام صاحبش ثبت می‌شود، نه با رمزی که بین همه می‌چرخد.` (loses the دست‌به‌دست phrase but reads with zero ZWNJ ambiguity). Otherwise keep the original footer.
7. **Slide 04, 09:** no copy-caused wrapping problems. Slide 01, 02, 05 statement, 10 quote: all land cleanly.

## 6. Accuracy / claims check (copy side only)
- No fabricated product capabilities: the Morvariz slide claims match the episode brief (per-role permission set; release, finance and clinic portal separated; clinic portal account limited to portal; release gated by quality permission). The caption's third paragraph mirrors it without over-promising.
- Demo disclaimer is preserved verbatim in the caption and in the slide footer chrome («دادهٔ نمایشی · سناریوی ساختگی»).
- «فصل شلوغی» in the CTA is a soft, non-factual prompt (no date or statistic invented) — safe.
- Numbers: no numeric claims in the Persian copy beyond «سه نفر», «چهار خط» and «۰۱۹», all consistent with the slides.

## 7. Alt-text sync notes (only if the matching slide copy changes)
- `asset-…-03` altText (JSON line 58): «رمز پذیرش بین سه نفر دست‌به‌دست می‌شد» → «رمز پذیرش بین سه نفر رد و بدل می‌شد» (if R-06 applied); title mention «هر کار با یک حساب، به نام هیچ‌کس» → «بدون امضا» (if R-05 applied).
- `asset-…-06` altText (line 100): «صرف وقت برای پی‌بردن به تغییرها» → «وقت گذاشتن تیم برای فهمیدن این‌که چه چیزی عوض شده» (if R-15 applied).
- `asset-…-07` altText (line 114): «کمترین دسترسی» → «دسترسی به‌اندازهٔ کار» (if R-17 title applied).
- `asset-…-10` altText (line 156): «دعوت به فرستادن این کارت برای مدیر لابراتوار» → «دعوت به نشان‌دادن این کارت به مدیر لابراتوار» (because CTA changes).
- Draft `altText` for caption (line 168) and hashtags need no edit. Slide copy changes require re-render + new asset hashes; caption-only changes (C-1…C-5) do not.

## 8. Score breakdown
| Dimension | Score | Note |
|---|---|---|
| Natural spoken-professional Persian | 7/10 | Dialogue is excellent; ~6 calque/passive spots (R-04, R-07, R-14, R-17, R-19, R-21). |
| Grammar, spelling, ZWNJ, punctuation | 8/10 | One real spelling error («هرکدام»), otherwise clean; ZWNJ in data 100% correct. |
| Clarity for lab owner/technician | 8/10 | «کمترین دسترسی»، «تفکیک ترخیص»، «می‌خواند» and «پی‌بردن به تغییرها» are the only comprehension speed bumps. |
| Hook, rhythm, variety | 7.5/10 | Cover hook and closing quote are strong; cost section repeats compare wording; CTA formula exhausted across series. |
| Accuracy / no fabricated claims | 9/10 | Consistent with brief, disclaimer intact. |
| Render fit | 6.5/10 | Five visible wrapping/duplication defects, one of them purely copy (slide 10), three copy-fixable, one layout-width. |
| **Overall Persian copy** | **7.5/10** | With P0 + P1 applied: **9/10**. |
