# 09 — Accessibility & Alt-Text Review — Episode 019 (CR-019 / `cr-019-access`)

- **Reviewer:** Agent 09 — Accessibility & Alt-Text Reviewer
- **Date:** 2026-12-27
- **Overall score:** **4 / 10 — FAIL (0 of 10 slides pass the V4 accessibility gate)**
  - Alt-text layer: **3 / 10** (syntactically clean, but gist-only: 38 of 104 required on-slide strings present; disclaimers and structured data missing or paraphrased)
  - Summary alt (post level): **3 / 10** (fa lacks cover hook and explicit synthetic-data disclosure; en/ar/de are generic shelf-label templates)
  - Rendered readability / contrast: **6 / 10** (strong palette and colour-plus-word design, but T1 text is below the 28 px floor on 5 slides, and the disclosure line fails badly on the two orange slides)
- **Verdict rationale:** per `docs/creative-v4/14-accessibility-v4.md` §7, `PASS` requires alt gates 1–5 **and** visual gates 6–8. Every slide fails alt gate 1; slides 02, 03, 05, 06, 07, 08 also fail visual size/contrast floors. No slide is `PASS`.

---

## 1. Inputs and method

| Item | Path / detail |
|---|---|
| Draft JSON | `tools/social-studio/content/drafts/2026-12-30-case-room-019-access.json` (10 asset `altText`s + `texts.fa/en/ar/de.altText`) |
| Rendered slides | `Morvariz-Content-Studio/03-Processed-Assets/posts/fa/case-room/cr-019-access/01.jpg … 10.jpg` — all verified 1080×1350 JPEG by `System.Drawing` |
| Source data as rendered | `Morvariz-Content-Studio/00-Brand-System/templates/case-room-data.cjs` lines 1004–1128 (episode 019) |
| Renderer + style tokens | `compose-case-room.cjs` (markup + base CSS) and `case-room-zine-style.cjs` (override layer); volume 1 tokens: `--acc #E4491F`, `--acc-fg #FBF3E4`, `--acc-text #A62B0C`, `--acc-on-dark #E4491F` |
| Pixel inspection | All 10 slides viewed at native size plus enlarged crops of every text block (02 dialogue/lead, 03 sheet/notes, 04 columns, 05 nodes/break band, 06 impacts, 07 points, 08 ledger, 09 card, 10 footer, 01 fact sheet). All 10 also exported to 375×469 and inspected at 100% (V4 §5.4). |
| Contrast method | WCAG relative-luminance ratios computed from the final CSS token pairs and opacity-blended colours; background pixel samples confirm the tokens (e.g. orange bg sampled `#E34A20`/`#E1481E` vs `#E4491F`; dark bg `#1C1B17` vs `#171512`; paper `#F1EADA` vs `#F3EBDD`; pink row `#F5D1C3` vs `#F7D3C4`) — JPEG/noise drift does not change any verdict. |
| Alt checks | Scripted exact-substring presence test against the 104 required data strings (V4 §7 gate 1), length vs V4 §3 target/hard caps, and forbidden-pattern checks (`…`, `##`, double space, `undefined|NaN|null`, newline, final period). |

All rendered wording matches the source data verbatim (including slide 02 line 1 «گفتند با حساب پذیرش وارد شوم.» and slide 06 `cost.note` «دسترسی مشترک = پاسخ‌گویی نامعلوم»). No data/alt mismatch was found in the other direction.

---

## 2. Per-slide alt audit — current `altText` vs pixels

**What is clean across all 10 current alts:** single-line; no hashtags or keyword stuffing; no `…` truncation; no `undefined/NaN`; all end with `.`; lengths 128–190 chars (inside hard caps, but **9 of 10 sit below the V4 target minimum** precisely because content is omitted). Paraphrase is fluent Persian. The problem is completeness and drift, not hygiene.

| # | Type | Len | Gate-1 fields present | What the pixels show that the alt misses or distorts | Verdict |
|---|---|---|---|---|---|
| 01 | cover | 155 | 2 / 3 | Missing genre «دسترسی‌ها و نقش‌ها» (printed in eyebrow and fact-sheet row «ژانر»). No demo/synthetic disclosure (`اسلاید ۱ از ۱۰؛ سناریوی نمایشی…`). Visual clause «کنار طرح خطی قفل و کلید» is truthful but thin — pixels show a line-drawn **padlock** with an orange keyhole and a key at its right. | FAIL (gate 1) |
| 02 | scene | 147 | 4 / 10 | Alt **rewrites** the lead and drops its point: printed «…و حالا معلوم نیست تصمیم مال چه کسی بود.» Alt ends at «ثبت شده است». Missing kicker «شروع پرونده · صبح» and **all three dialogue lines** (تکنسین / مدیر / پذیرش) — the human core of the slide. Alt calls it «صحنهٔ آغازین» but never quotes the printed kicker. | FAIL (gate 1) |
| 03 | evidence | 190 | 7 / 14 | Missing tag «سند ۱ / حساب‌های مشترک», stamp «بی‌نام», and both black note cards («دسترسی مشترک، سابقهٔ کار را بی‌نام می‌کند»؛ «نقش هر نفر باید از حساب خودش بیاید») — the second note is the rule takeaway. **Drops the printed disclosure** «گزارش نمایشی — بدون داده واقعی» (alt says only «سند نمایشی»). Row values are paraphrased: «رمز پذیرش…» vs printed key «پذیرش» + value «رمز بین سه نفر دست‌به‌دست می‌شد»; «برای همه باز بود» vs «برای هر کسی که وارد می‌شد باز بود». | FAIL (gate 1) + disclaimer missing |
| 04 | compare | 176 | 10 / 19 | Missing tag «سند ۲ / دو نوع دسترسی», both column pills («مشترک» / «شخصی»), all four row labels, and 6 of 8 cells. **Misleading compression:** the last row is «پرتال کلینیک: دسترسی نامشخص (مشترک) در برابر فقط امکانات پرتال (نقش و دسترسی)»; alt turns this into «محدود شدن پرتال کلینیک» on the role side only and loses the shared column's «دسترسی نامشخص». Missing verdict «دسترسی مشترک یعنی امضای بی‌نام» (the takeaway) and note. No reading-order cue (right column first). | FAIL (gate 1) + accuracy |
| 05 | chain | 137 | 5 / 16 | Missing statement, all node numbers and sub-labels, the break, break band, and verdict. **Broken link not named:** pixels show node ۰۳ «ترخیص ثبت شد» filled orange, the ۰۲→۰۳ connector replaced by a red ✕, and «نقطۀ شکست: بین هر نقش و حساب شخصی‌اش…». Alt says only «ثبت ترخیص با نام نامعلوم». Nodes are paraphrased instead of quoted. | FAIL (gate 1) |
| 06 | cost | 148 | 1 / 7 | Missing kicker «هزینهٔ واقعی», the entire lead («وقتی همه با یک حساب وارد می‌شوند، ترخیص و قیمت هم برای هر کسی که وارد شود باز است.»), and the closing label «دسترسی مشترک = پاسخ‌گویی نامعلوم». Impact 2 loses its subject («تیم برای پی‌بردن به تغییرها وقت گذاشت» → «صرف وقت برای پی‌بردن به تغییرها»). | FAIL (gate 1) |
| 07 | rule | 140 | 2 / 9 | All four step bodies (the actual rule text) are absent; point titles are paraphrased («تفکیک مجوز ترخیص از مالی» vs printed «تفکیک ترخیص» + body «ثبت ترخیص و تصمیم‌های مالی هرکدام مجوز جدا دارند»). Statement loses its comma. Missing «این اسلاید را نگه دار» keep cue and numbering (۰۱–۰۴). «حساب کلینیک» paraphrase replaces printed «پرتال کلینیک». | FAIL (gate 1) |
| 08 | product | 187 | 7 / 18 | Missing all four timestamps (۰۹:۱۰ / ۰۹:۱۸ / ۰۹:۲۵ / ۰۹:۳۰), all four tags (نقش / دسترسی / ترخیص / پرتال), the row-by-row attribution (who did what), the footer «هر کار با نام صاحبش ثبت می‌شود، نه با رمزی که دست‌به‌دست می‌چرخد.» and the exact statement. Tenses drift (printed past «نقش ساخت» → alt present «نقش می‌سازد»); drops «و بخش‌های بیرون نقشش را ندید». | FAIL (gate 1) |
| 09 | bench | 154 | 0 / 5 | **The saveable card is unreadable to a screen reader.** Title «قبل از دادن دسترسی، این چهار خط را چک کن.» and all four verbatim checklist items are missing; alt substitutes abstract nouns («حساب شخصی، تطابق نقش با کار واقعی…») that cannot be copied or checked. Kicker «کارت میز · ببر و بچسبان» and the four empty checkboxes are not described. | FAIL (gate 1) — worst offender |
| 10 | closing | 128 | 0 / 3 | Quote is quoted correctly. CTA is paraphrased («دعوت به فرستادن این کارت…» vs printed «این را برای مدیر لابراتوار بفرست.») and the teaser «قسمت بعد: پرونده‌های تازه از اتاق پرونده» is missing. | FAIL (gate 1) |

**Totals:** 38 / 104 required strings present (36.5 %). Per-slide gate-1 result: 0 / 10 pass. Summary alt (post level): see §4.

**Visual description check.** Only slide 01 carries a visual clause («طرح خطی قفل و کلید») and it is accurate. The other nine slides contain meaningful visual structure a blind user would benefit from knowing: 04 is a two-column card with the shared-account column flagged (pink rows); 05 is a right-to-left four-box chain with an orange broken box and ✕; 09 is a taped paper checklist card with four empty tick boxes. Replacements below restore these as short clauses without describing decoration (tape, halftone, ghost words, rotated offsets).

**No colour-only meaning defects on 04 / 05 (detail in §5.5).**

---

## 3. Exact replacement alt texts (fa)

Built with the V4 §3 templates and verified word-for-word against the rendered JPEGs. All are single-line, contain no hashtag / `…` / double space, and land inside the V4 target range and hard cap. Where a quoted data string ends with «.» inside closing guillemets, the line ends with `.»` exactly as in the V4 worked examples.

### 01 — cover (243 chars; target 180–320, hard 340)

```text
جلد پروندهٔ ۰۱۹، بخش دسترسی‌ها و نقش‌ها: «کلید کار دست کیست؟» یک رمز بین سه نفر می‌چرخید. ترخیصی که روی آن حساب ثبت شد، اسم آدمش را نداشت. تصویر جلد: قفل خطی با سوراخ کلید نارنجی و کلید کنارش. اسلاید ۱ از ۱۰؛ سناریوی نمایشی با داده‌های ساختگی.
```

*Adds genre, explicit padlock/keyhole/key visual, slide count and synthetic-data disclosure; keeps the verbatim title and hook. Removes the vague «کنار» clause.*

### 02 — scene (326 chars; target 300–480, hard 560)

```text
صحنهٔ آغازین ساعت ۰۸:۴۰ (شروع پرونده · صبح)، اتاق تولید: تکنسین تازه‌کار برای باز کردن فایل طراحی، رمز حساب پذیرش را گرفت. همان حساب روز بعد برای ثبت ترخیص استفاده شد و حالا معلوم نیست تصمیم مال چه کسی بود. سه خط گفت‌وگو: تکنسین «گفتند با حساب پذیرش وارد شوم.»؛ مدیر «ترخیص را چه کسی ثبت کرد؟»؛ پذیرش «آن روز من سر کار نبودم.»
```

*Quotes the full lead (restores «و حالا معلوم نیست تصمیم مال چه کسی بود») and the three printed dialogue lines with speakers; quotes the printed kicker.*

### 03 — evidence (393 chars; target 300–520, hard 600)

```text
سند ۱ / حساب‌های مشترک، برچسب «بی‌نام»: «هر کار با یک حساب، به نام هیچ‌کس» (گزارش نمایشی — بدون داده واقعی). ردیف‌های سند: پذیرش یعنی رمز بین سه نفر دست‌به‌دست می‌شد؛ تکنسین جدید یعنی با حساب پذیرش وارد شد؛ ترخیص یعنی روی همان حساب ثبت شد؛ لیست قیمت یعنی برای هر کسی که وارد می‌شد باز بود. یادداشت‌های روی سند: «دسترسی مشترک، سابقهٔ کار را بی‌نام می‌کند»؛ «نقش هر نفر باید از حساب خودش بیاید.»
```

*Restores tag, stamp, the printed disclosure «گزارش نمایشی — بدون داده واقعی», verbatim keys+values, and both notes. (The decorative `CR-019 · EX-01` code is omitted as furniture.)*

### 04 — compare (511 chars; target 360–560, hard 620)

```text
سند ۲ / دو نوع دسترسی: مقایسهٔ «حساب مشترک» (مشترک) در برابر «نقش و دسترسی» (شخصی)؛ ترتیب خواندن از راست به چپ. ورود: «رمز همکار» در برابر «حساب خود هر نفر»؛ دیدن قیمت: «برای همه» در برابر «فقط نقش‌های مجاز»؛ ثبت ترخیص: «هر حسابی که باز باشد» در برابر «فقط نقش دارای مجوز کیفیت»؛ پرتال کلینیک: «دسترسی نامشخص» در برابر «فقط امکانات پرتال». سه ردیف نخست ستون حساب مشترک با زمینهٔ صورتی برجسته شده است. نتیجه: «دسترسی مشترک یعنی امضای بی‌نام». وقتی همه با یک حساب وارد می‌شوند، معلوم نیست چه کسی چه کاری کرده است.
```

*Names both columns and pills, gives the RTL reading order, quotes all 4 labels × 2 cells verbatim (fixes the «محدود شدن پرتال کلینیک» distortion), adds one ≤90-char visual clause naming the pink-flagged shared column, and restores verdict + note.*

### 05 — chain (438 chars; target 320–520, hard 580)

```text
زنجیرهٔ اتفاق: رمز بین سه نفر مشترک بود و هیچ‌کس نمی‌دانست کار با کدام حساب ثبت شده است. زنجیره: ۰۱ رمز مشترک (بین پذیرش و تولید)، سپس ۰۲ ورود تکنسین جدید (با حساب همکار)، سپس ۰۳ ترخیص ثبت شد (نام صاحب حساب، نه آدم کار)؛ گرهٔ ۰۳ (ترخیص ثبت شد) قطع‌شده است؛ سپس ۰۴ پیگیری (چه کسی چه مجوزی داشت؟). نقطهٔ شکست: بین هر نقش و حساب شخصی‌اش، مرزی نبود که نشان دهد چه کسی چه مجوزی دارد. جمع‌بندی: «دسترسی بی‌صاحب، سابقهٔ کار را بی‌اعتبار می‌کند.»
```

*Quotes the printed kicker, full statement, all four numbered nodes with sub-labels, names the broken node ۰۳ in words («قطع‌شده») at its position in the chain (V4 §3.5, R6), plus break band and verdict. The orange fill and red ✕ are not described separately because the broken fact is stated in words.*

### 06 — cost (314 chars; target 220–360, hard 400)

```text
پوستر هزینهٔ واقعی با واژهٔ بزرگ «حساب مشترک»: وقتی همه با یک حساب وارد می‌شوند، ترخیص و قیمت هم برای هر کسی که وارد شود باز است. سه اثرِ فهرست‌شده: تصمیم اشتباه به نام آدم اشتباه ثبت شد؛ تیم برای پی‌بردن به تغییرها وقت گذاشت؛ دسترسی مالی و ترخیص از کنترل خارج شد. برچسب پایانی: «دسترسی مشترک = پاسخ‌گویی نامعلوم».
```

*Restores kicker, full lead, verbatim impacts and the equality label.*

### 07 — rule (391 chars; target 220–420, hard 480)

```text
قاعدهٔ اتاق پرونده: «هر نقش، فقط کلید کار خودش را دارد.» چهار قدم زیر آن: ۰۱ حساب شخصی — هر نفر با حساب خودش وارد شود؛ رمز همکار دسترسی نیست؛ ۰۲ کمترین دسترسی — فقط بخش‌هایی که کارش لازم دارد دیده و تغییر داده شود؛ ۰۳ تفکیک ترخیص — ثبت ترخیص و تصمیم‌های مالی هرکدام مجوز جدا دارند؛ ۰۴ پرتال کلینیک — کاربر کلینیک فقط امکانات پرتال را ببیند، نه بخش‌های داخلی لابراتوار. این اسلاید را نگه دار.
```

*Quotes statement with its comma, all 4 numbered titles and bodies verbatim (trailing full stops replaced by «؛» at the join, as in the V4 worked example), and the keep-this-slide cue.*

### 08 — product (517 chars; target 320–540, hard 600)

```text
در Morvariz هر نقش مجموعه‌ای مشخص از دسترسی‌ها دارد؛ ترخیص، مالی و پرتال کلینیک از هم جدا هستند. خط زمانی: ۰۹:۱۰ مدیر «برای تکنسین جدید نقش ساخت؛ فقط دیدن پرونده و بخش تولید» (برچسب نقش)؛ ۰۹:۱۸ تکنسین «با حساب خودش وارد شد و بخش‌های بیرون نقشش را ندید» (برچسب دسترسی)؛ ۰۹:۲۵ مدیر «ثبت ترخیص فقط برای نقش دارای مجوز کیفیت باز است» (برچسب ترخیص)؛ ۰۹:۳۰ کلینیک «حساب پرتال فقط امکانات پرتال را دارد؛ بخش‌های داخلی لابراتوار برایش باز نیست» (برچسب پرتال). هر کار با نام صاحبش ثبت می‌شود، نه با رمزی که دست‌به‌دست می‌چرخد.
```

*Quotes the brand string exactly as printed («Morvariz»), full statement, all 4 time/who/text/tag rows top-to-bottom, and the footer. No screenshot clause because slide 08 is a pure ledger render (no product screenshot).*

### 09 — bench (283 chars; target 200–340, hard 380)

```text
کارت میز برای بردن و چسباندن: «قبل از دادن دسترسی، این چهار خط را چک کن.» چهار خط برای چک‌کردن (چهار مربع خالی): هر نفر با حساب شخصی خودش وارد می‌شود؛ نقش هر نفر با کارهایی که واقعاً انجام می‌دهد می‌خواند؛ دسترسی ترخیص و مالی از دسترسی تولید جداست؛ حساب کلینیک فقط وارد پرتال می‌شود.
```

*Gives the copyable card verbatim: kicker intent («ببر و بچسبان»), title, four items in top-to-bottom order, and notes the four empty checkboxes. Footer «اتاق پرونده · پروندهٔ ۰۱۹» is excluded as furniture per V4 R8.*

### 10 — closing (148 chars; target 110–220, hard 260)

```text
پایان پرونده: «رمز مشترک کار را جلو نمی‌برد؛ فقط صاحبش را پنهان می‌کند.» این را برای مدیر لابراتوار بفرست. قسمت بعد: پرونده‌های تازه از اتاق پرونده.
```

*Restores the verbatim CTA and the next-episode teaser without double-labelling it.*

**Replacement summary (scripted):** lengths 243 / 326 / 393 / 511 / 438 / 314 / 391 / 517 / 283 / 148 (all target range, all ≤ hard caps, overall max 517 ≤ 620); 0 forbidden patterns; required-string presence **104 / 104** (slide 07 and 08 counts treat trailing periods as join separators, per V4 §4 rule 3).

---

## 4. Post-level summary alt (`texts.*.altText`)

| Locale | Current | Len | Problem | Replacement | Len |
|---|---|---|---|---|---|
| fa | «کاروسل ده‌اسلایدی «اتاق پرونده»، پروندهٔ ۰۱۹: کلید کار دست کیست؟ پروندهٔ نمایشی دربارهٔ خطر حساب‌های مشترک و نقش‌هایی که هر بخش را جدا می‌کنند.» | 143 | **Cover hook missing** (V4 §6 requires title + hook + disclosure); title not quoted; «پروندهٔ نمایشی دربارهٔ…» is a topic gloss, not the explicit synthetic-data disclosure. | `کاروسل «اتاق پرونده»، پروندهٔ ۰۱۹: «کلید کار دست کیست؟» یک رمز بین سه نفر می‌چرخید. ترخیصی که روی آن حساب ثبت شد، اسم آدمش را نداشت. دادهٔ نمایشی ساختگی.` | 153 |
| en | “Ten-slide Case Room dossier (case CR-019) about shared logins and role-based access in a dental lab; a synthetic demo case with ten visual exhibits.” | 148 | Generic topic template — no episode title, no hook (V4 §6 D6). | `Case Room dossier, CR-019: “Who holds the key to the job?” A password passed among three people; the release on that account had no name. Synthetic demo case.` | 158 |
| ar | «عرض من عشر شرائح لـ«اتاق پرونده» (CR-019) عن الحسابات المشتركة وتحديد الأدوار في المختبر؛ حالة تجريبية بعشرة شواهد بصرية.» | 121 | Same generic template, and «اتاق پرونده» left Persian inside Arabic. | `عرض من عشر شرائح لـ«اتاق پرونده»، الملف ٠١٩: «مفتاح العمل بيد من؟» كلمة مرور واحدة تتنقل بين ثلاثة أشخاص، والإفراج سُجّل بلا اسم. ملف تجريبي ببيانات اصطناعية.` | 158 |
| de | „Zehnteiliges Case-Room-Dossier (CR-019) über geteilte Zugänge und Rollenrechte im Dentallabor; ein synthetischer Demofall mit zehn visuellen Belegen.“ | 149 | Same generic template. | `Case-Room-Fall 019: „Wer hat den Schlüssel zur Arbeit?“ Ein Passwort kreiste zwischen drei Personen; die Freigabe blieb namenlos. Synthetischer Demofall.` | 153 |

Note: only `fa` is in `localeByPlatform.instagram` for this episode, so en/ar/de summary alts are latent data currently; they should still be corrected so a later locale expansion does not ship shelf-label alts. The fa variant that keeps «ده‌اسلایدی» is 164 chars (4 over the 160 V4 §6 window), so the 153-char form above is preferred; if «ده‌اسلایدی» must stay, trim the disclosure to «دادهٔ نمایشی ساختگی.» (164) or accept a documented 4-char overflow. No hashtags in any summary alt.

---

## 5. Rendered readability, contrast and 375 px check

Renderer facts: canvas 1080×1350, device scale 1, so CSS px = rendered px. At 375 px wide, scale = 0.347 (375 / 1080). V4 tier floors: T1 load-bearing ≥28 px canvas (compensation 22–27 allowed only with ≥7:1, weight ≥700, line-height ≥1.6) and ≥7:1 target / 4.5:1 floor; T2 secondary ≥22 px and ≥4.5:1; T3 furniture ≥17 px and ≥3:1; **disclosure is T1 everywhere**. WCAG AA: 4.5:1 normal text; 3:1 for large text (≥24 px regular or ≥18.67 px bold).

### 5.1 Measured contrast pairs (final tokens, WCAG relative luminance)

| Pair | Ratio | Where it appears in 019 | WCAG AA | V4 tier verdict |
|---|---:|---|---|---|
| Ink `#1A1713` on paper `#FBF5EA` | **16.46:1** | 03 title/rows, 04 cells, 05 nodes, 07 point titles, 08 ledger, 09 card | Pass | Pass |
| Dark ink `#F4EDDF` on dark `#171512` | **15.64:1** | 06 lead/note/kicker, 10 quote/CTA | Pass | Pass (≥7 target met) |
| Muted `#BDB2A2` on dark `#171512` | **8.72:1** | 06/10 rail-bottom, 10 «قسمت بعد» label, closing brand sub-line | Pass | Pass |
| `#4F473D` on paper `#FBF5EA` | **8.41:1** | 03 subtitle, 07 step body, 08 footer | Pass | Contrast pass; **size fails on 03/07/08** (see §5.2) |
| `#4F473D` on cream `#F3EBDD` | **7.71:1** | 04 note, 07 step body (canvas bg) | Pass | Pass |
| `#5C5448` on paper `#FBF5EA` | **6.87:1** | 05 node sub-label, 09 card footer | Pass | Contrast pass; 05 sub-label is 22 px/400 → T1 size fail |
| `#A62B0C` on paper `#FBF5EA` | **6.51:1** | 05 node numbers, 05 «نقطۀ شکست» label, 08 times | Pass | Pass (T2 size check below) |
| `#645B4F` on paper `#FBF5EA` | **6.14:1** | 03 row keys, 04 row keys, 08 kicker sub-label | Pass | 03/04/08 keys are 19–21 px → T2 floor miss (≤1 px) |
| `#A62B0C` on cream `#F3EBDD` | **5.97:1** | 01 eyebrow, 05 verdict, 07 point numbers, 08 brand kicker | Pass | Pass |
| `#9E2A0E` on pink `#F7D3C4` | **5.40:1** | 04 flagged cells (3 bad rows) | Pass | Pass (4.5+) |
| `#6B6254` on cream `#F3EBDD` | **5.07:1** | rail-bottom muted text on cream (incl. 17 px disclosure) | Pass | T1 disclosure at 17 px fails size/target |
| `#E4491F` on dark `#171512` | **4.57:1** | 06 big word «حساب مشترک» (213 px), 10 teaser (36 px/800) | Large pass; normal 4.5 borderline pass | Large display OK; far below 7:1 — use `#FF7A4D` (**7.07:1**) as in v2 |
| `#E4491F` on black strip `#1A1713` | **4.48:1** | 02 speaker label «پذیرش» (21 px/700) on black row | Large-bold pass (3:1) | Just under 4.5 normal threshold; T2 4.5 miss by 0.02 |
| Cream `#FBF3E4` on black `#1A1713` | **16.19:1** | 02 third dialogue row text (28 px/500) | Pass | Pass |
| **Cream `#FBF3E4` on orange `#E4491F`** | **3.61:1** | 01 cover hook (30 px/500), 02/09 mast (26 px/800), 03 stamp «بی‌نام» (20 px/700), 04 verdict (40 px/900), 05 broken node label (36 px/800) + **sub-label (22 px/400)**, 07 stamp «قاعدهٔ ثابت» (19 px/700), 08 pills (19 px/700) | Large-text AA pass (≥3:1) only | **T2 pills/stamps (3.61 < 4.5) fail; 05 broken-node sub-label 22 px/400 fails WCAG AA normal (3.61 < 4.5) and T1 (7 target)**; hook/verdict large display pass AA but miss 7:1 |
| Orange `#E4491F` on cream `#F3EBDD` | **3.36:1** | Not used for small text (darkened `#A62B0C` token used instead — correct); only non-text ✕ connector / borders / rules (≥3:1 non-text pass) | n/a | **No orange-on-cream small-text defect found** — the darkened token is properly applied |
| **Dark `rgba(26,23,19,.6)` (blended ≈ `#6B2B18`) on orange `#E4491F`** | **2.66:1** | **rail-bottom disclosure «دادهٔ نمایشی · سناریوی ساختگی» on slides 02 and 09** (17 px/400) | **Fail** (normal text needs 4.5) | **Fail**, and T1 disclosure at 5.9 px effective — worst contrast defect |
| Cream `.85` opacity on orange | **2.98:1** | 02/09 top-left case tag «دفتر اول ● پروندهٔ ۰۱۹» (19 px/500) | Fail (needs 4.5; not bold/large) | T3 furniture needs ≥3:1 → misses by 0.02 |
| Cream `.90` opacity on orange | **3.19:1** | 02 kicker «شروع پرونده · صبح» (22 px/700) | Large-bold pass (3:1) | T2 ≥4.5 fail (marginal AA pass) |

### 5.2 Text size vs V4 tier floors (canvas px → effective at 375 px)

| Slide | Element | Canvas px / weight | @375 px | Tier / floor | Verdict |
|---|---|---|---:|---|---|
| 02 | scene lead | 30 / 500 | 10.4 | T1 ≥28 | PASS |
| 02 | dialogue lines | 28 / 500 | 9.7 | T1 ≥28 | PASS |
| 02 | speaker names | 21 / 700 | 7.3 | T2 ≥22 | Minor miss (1 px), high contrast except «پذیرش» 4.48 |
| 02 | kicker / case-tag | 22 / 700 · 19 / 500 | 7.6 · 6.6 | T2 ≥22 / T3 ≥17 | T3 size OK, contrast 2.98–3.19 weak |
| 02, 09 | **rail disclosure «دادهٔ نمایشی · سناریوی ساختگی»** | **17 / 400** | **5.9** | **T1 disclosure ≥28, ≥7 target** | **FAIL (size + contrast 2.66:1 on orange)** |
| 03 | **evidence row values** (the slide's data) | **22 / 400** (`.chatline .b`) | **7.6** | **T1 ≥28** (compensation needs ≥700) | **FAIL** — below floor at regular weight; contrast is high (~14:1) but size/weight fail |
| 03 | **sheet subtitle «گزارش نمایشی — بدون داده واقعی»** | **22 / 400** | **7.6** | **T1 disclosure ≥28** | **FAIL** — disclosure is T1 by rule; contrast 8.41 is good, size/weight fail |
| 03 | row keys «پذیرش/تکنسین جدید/…» | 19 / 700 | 6.6 | T2 ≥22 | FAIL (T2) |
| 03 | stamp pill «بی‌نام» | 20 / 700 | 6.9 | T2 ≥22, ≥4.5 | FAIL (size 20, contrast 3.61) |
| 03 | note cards | 21 / 500 | 7.3 | T2 ≥22 | Minor miss; contrast 16.19 |
| 04 | compare values | 22 / 700 | 7.6 | T1 ≥28 (compensated: 16.5:1 ≥7, 700, lh 1.55) | Borderline: line-height 1.55 < 1.6 compensation clause; effective 7.6 px — recommend 24–26 px |
| 04 | compare keys | 21 / 400–500 | 7.3 | T2 ≥22 | Minor miss |
| 04 | verdict / note | 40 / 900 · 23 / 400 | 13.9 · 8.0 | display / T1 | Verdict passes AA large (3.61); note 23 px/400 below T1 floor (contrast 7.71) |
| 05 | **broken node sub-label «نام صاحب حساب، نه آدم کار»** | **22 / 400 cream on orange** | **7.6** | **T1 ≥28, ≥4.5 floor** | **FAIL (size + contrast 3.61:1)** |
| 05 | node sub-labels (other nodes) | 22 / 400 | 7.6 | T1 ≥28 | FAIL (size); contrast 6.87 (<7 target) |
| 05 | break-band text | 24 / 400 | 8.3 | T1 ≥28 | FAIL (size); contrast 16.46 |
| 05 | node numbers / break label | 20 / 700 · 20 / 700 | 6.9 | T2 ≥22 | Minor miss (1–2 px); contrast 6.51 on paper, 3.61 on orange node |
| 06 | **impact bullets** (paper card) | **25 / 400** | **8.7** | **T1 ≥28** | **FAIL (size/weight)**; contrast 16.46 excellent |
| 06 | lead / note | 31 / 400 · 26 / 700 | 10.8 · 9.0 | T1 | Lead passes size; note 26/700 with 15.64:1 meets compensation |
| 06 | display word | 213 / 400 (Lalezar) | 73.9 | display | PASS size; contrast 4.57 → improve to `#FF7A4D` (7.07) |
| 07 | **rule step bodies** | **23 / 400** `#4F473D` on cream | **8.0** | **T1 ≥28** (compensation needs ≥700) | **FAIL (size/weight)**; contrast 7.71 good |
| 07 | stamp «قاعدهٔ ثابت» | 19 / 700 cream on orange | 6.6 | T2 ≥22, ≥4.5 | FAIL (size 19, contrast 3.61 → AA large-bold pass only) |
| 07 | step titles / statement / numbers | 42 / 800 · 92 / 900 · 34 / 800 | 14.6 · 31.9 · 11.8 | display | PASS |
| 08 | **ledger row text** | **24 / 400** | **8.3** | **T1 ≥28** | **FAIL (size)**; contrast 13.5+ |
| 08 | footer takeaway | 25 / 400 `#4F473D` | 8.7 | T1 ≥28 | FAIL (size); contrast 7.71 |
| 08 | row tags (pills) | 19 / 700 cream on orange | 6.6 | T2 ≥22, ≥4.5 | FAIL (size 19, contrast 3.61) |
| 08 | timestamps / who | 21 / 700 · 23 / 700 | 7.3 · 8.0 | T2 ≥22 | 21 px timestamp minor miss; contrast 6.51 / 16.46 |
| 09 | title / items | 58 / 900 · 28 / 500 | 20.1 · 9.7 | display / T1 ≥28 | **PASS** — best-reading slide at 375 px |
| 09 | card kicker/footer | 22 / 700 · 19 / 500 | 7.6 · 6.6 | T2 / furniture | OK contrast (16.46 / 6.87) |
| 10 | quote / CTA / teaser | 84 / 900 · 28 / 400 · 36 / 800 | 29.2 · 9.7 · 12.5 | display / T1 | PASS size; CTA weight 400 (V4 wants ≥500); teaser contrast 4.57 → `#FF7A4D` gives 7.07 |
| 01 | hook | 30 / 500 cream on orange | 10.4 | T1 large | Size passes; contrast 3.61 passes AA large (3:1) but misses 7:1 target |
| 01 | fact-sheet rows | 22 / 400–700 | 7.6 | T2 | Legible at 375 with 16.46:1; ≤ T1 if considered data; acceptable as secondary |
| all | rail-bottom (footer furniture + disclosure) | 17 / 400; page no. 19 / 700 | 5.9 · 6.6 | T3 ≥17; **disclosure T1** | Furniture OK except disclosure (see row above) |

**375 px human pass (all 10 slides exported to 375×469 and viewed at 100%):** titles, 02 lead/dialogue, 05 statement, 06 lead/word, 07 statement, 09 card and 10 quote read comfortably. **Failing at arm's length:** 03 evidence rows and sheet disclosure (tiny, 7.6 px), 05 node sub-labels and break band (small; orange-node sub-label muddy), 06 impact card, 07 step bodies, 08 ledger text and pills, and the footer disclosure on **every** slide (especially 02/09 where dark-on-orange is barely visible).

### 5.3 Contrast findings by severity

- **P0 — Slide 02 & 09 disclosure footer:** «دادهٔ نمایشی · سناریوی ساختگی» renders `rgba(26,23,19,.6)` on orange → **2.66:1** at 17 px / 5.9 px effective. This is the synthetic-data disclaimer, which V4 §5.2 makes T1 unconditionally. It is visually the weakest line on both slides and would be the first thing lost to low vision or a dim phone screen. Fix: set `.z-scene .rail-bottom, .z-bench .rail-bottom` colour to `#1A1713` (≈5.3:1 on orange) or better a cream/black chip and raise to ≥28 px, or move disclosure into the cream lead/card area.
- **P0 — Slide 05 broken-node sub-label:** «نام صاحب حساب، نه آدم کار» is 22 px / 400 in cream `#FBF3E4` on orange `#E4491F` = **3.61:1**, below the 4.5:1 normal-text floor (it is 16.5 pt, not large text). The broken node is the key fact of the chain. Fix: darken the broken-node fill (`#A62B0C`, 6.51:1 with cream) or use `#1A1713` text on orange (5.3:1), or set sub-label to ≥28 px / 700.
- **P1 — Cream-on-orange small bold labels (3.61:1):** 03 «بی‌نام» stamp (20/700), 04 verdict (40/900 — AA large pass), 05 broken-node label (36/800 — AA large pass), 07 «قاعدهٔ ثابت» stamp (19/700), 08 four row pills (19/700). WCAG AA large-text technically passes for ≥18.67 px bold, but V4 T2 requires **≥4.5:1** and these are 6.6–6.9 px effective. Fix: make pills/stamps dark text `#1A1713` on orange (≈5.3:1) or `#A62B0C` text on paper with orange border, and bump to ≥22 px.
- **P1 — T1 body copy below 28 px / weight 400:** 03 rows (22/400), 03 subtitle disclosure (22/400), 05 node sub-labels (22/400), 06 impacts (25/400), 07 step bodies (23/400), 08 ledger text (24/400) and footer (25/400). Contrast is strong almost everywhere (6.87–16.46:1), so this is purely size/weight. Fix: raise T1 classes to 28 px / 500–700 where layout allows; where not, use the V4 compensation (22–27 px only with ≥7:1 **and** ≥700 **and** line-height ≥1.6) — 03 rows need ~4 lines of room, so reduce padding/margins or split copy rather than shrinking.
- **P2 — Footer disclosure size on cream/dark slides:** 17 px / 5.9 px effective at 5.07:1 (cream) / 8.72:1 (dark) passes WCAG AA but fails the V4 "disclosure is T1" size rule. Make the footer disclosure ≥22–28 px or, on the evidence sheet, promote the existing subtitle «گزارش نمایشی — بدون داده واقعی» to T1 styling and keep the footer as furniture.
- **P2 — Dark-slide accent margin:** `#E4491F` on `#171512` = **4.57:1** (06 display word, 10 teaser «قسمت بعد: …»). Passes AA large (3:1) and barely AA normal (4.5) for the 36 px/800 teaser, but is much weaker than the teal/gold volumes' on-dark accents. Swap volume-1 `--acc-on-dark` to `#FF7A4D` (**7.07:1**) as `compose-case-room-v2.cjs` already does.
- **P2 — 02/09 case tag opacity:** cream at 0.85 on orange = **2.98:1**, marginally under the 3:1 T3 floor; drop the opacity or set solid cream (3.61:1).
- **Positive contrast findings (keep):** the designers correctly use darkened `#A62B0C` (5.97–6.51:1) for orange-family text on cream/paper instead of raw `#E4491F` (3.36:1) — no orange-on-cream small-text violation exists in the renders. Dark ink/paper pairs are 15.6–16.5:1. Slide 09's checklist and slide 02's lead/dialogue are comfortably readable at 375 px.

### 5.4 Colour-only meaning check

| Slide | Colour use | Non-colour carriers present? | Verdict |
|---|---|---|---|
| 04 compare | Right-hand (shared) column rows 1–3 on pink `#F7D3C4` with dark-red `#9E2A0E` text; row 4 not highlighted; red dashed divider + orange ≠ medallion | Yes: the two columns carry word labels «مشترک» / «شخصی» and totally different values; the verdict banner names the bad option («دسترسی مشترک یعنی امضای بی‌نام») and the note explains the consequence; ≠ glyph is a shape, not a colour. Pink+red text is redundant emphasis, not the sole carrier. | **OK — not colour-alone.** Residual: the highlight is fill+text-colour only (no icon/pattern on the row), and row 4 «دسترسی نامشخص» is unhighlighted despite being a problem — the alt should state which column is highlighted (replacement 04 does: «سه ردیف نخست ستون حساب مشترک با زمینهٔ صورتی برجسته شده است»). |
| 05 chain | Broken node ۰۳ filled orange with cream text; connector between ۰۲ and ۰۳ rendered as orange ✕ instead of ←; other nodes paper with dark text | Yes: ✕ is a distinct shape (not colour), node numbers ۰۱–۰۴ and labels are distinct words, the band «نقطۀ شکست» names the break, and nodes ۰۲→۰۳ vs ۰۳→۰۴ have different labels («با حساب همکار» vs «چه کسی چه مجوزی داشت؟»). But the ۰۲→۰۳ break-band text «بین هر نقش و حساب شخصی‌اش، مرزی نبود…» sits below the whole chain and does not visually point to the ۰۲→۰۳ gap — a quick glance could attribute it to ۰۳→۰۴. | **OK with caveat:** meaning survives without colour (✕ + «قطع‌شده» in alt); the subtle bind is spatial, not colour. Sub-label contrast is the real issue (§5.3 P0). |
| 03 stamps «بی‌نام» | Orange pill vs black note cards | Word labels themselves carry state; no colour-only dependency | OK |
| 06 impacts | Orange bullet dots on cream card | Ordered sentence list; dots are decorative markers | OK |

---

## 6. Per-slide scorecard

| # | Alt gate 1 (fields) | Alt length vs V4 | Alt hygiene / visual clause | Render: T1 size floors | Render: contrast floors | Colour-alone | Slide status |
|---|---|---|---|---|---|---|---|
| 01 | FAIL 2/3 | 155 (<180) | clean; visual thin; no disclosure | PASS (hook 30 px; rows T2) | PASS AA large (hook 3.61) / misses 7:1 target | n/a | **FAIL** |
| 02 | FAIL 4/10 | 147 (<300) | clean; no visual clause; lead distorted | PASS (lead 30, lines 28) | **FAIL: disclosure 2.66:1**; kicker 3.19 T2 | n/a | **FAIL** |
| 03 | FAIL 7/14 | 190 (<300) | clean; no visual clause; **disclaimer dropped** | **FAIL: rows 22/400, disclosure subtitle 22/400, keys 19** | Stamp 3.61 T2 fail; rest good | OK | **FAIL** |
| 04 | FAIL 10/19 | 176 (<360) | clean; **distorts row 4, drops verdict/note** | Borderline: values 22/700 lh 1.55, keys 21 | Verdict 3.61 AA-large pass; cells 5.40 pass | OK (words+verdict) | **FAIL** |
| 05 | FAIL 5/16 | 137 (<320) | clean; **no broken node/verdict** | **FAIL: node sub 22/400, break text 24/400** | **FAIL: broken-node sub 3.61:1 @22/400**; node no. 6.51 | OK (✕ + words) | **FAIL** |
| 06 | FAIL 1/7 | 148 (<220) | clean; no visual clause; drops lead/note | **FAIL: impacts 25/400** | Dark accent 4.57 (large pass; use `#FF7A4D`); disclosure 5.07 @17 px | OK | **FAIL** |
| 07 | FAIL 2/9 | 140 (<220) | clean; drops all step bodies | **FAIL: step body 23/400**; stamp 19 | Stamp 3.61 T2 fail; body 7.71 | OK | **FAIL** |
| 08 | FAIL 7/18 | 187 (<320) | clean; drops times/tags/footer | **FAIL: ledger text 24/400, footer 25/400, pills 19** | Pills 3.61 T2 fail; rest strong | OK | **FAIL** |
| 09 | FAIL 0/5 | 154 (<200) | clean; **paraphrases the copyable checklist**; no checkbox description | PASS (items 28/500) | **FAIL: disclosure 2.66:1**; card contrast excellent | OK | **FAIL** |
| 10 | FAIL 0/3 | 128 (in 110–220) | clean; CTA paraphrased, teaser missing | PASS (CTA 28/400 borderline weight) | Teaser 4.57 (AA pass; use `#FF7A4D`) | n/a | **FAIL** |

**Summary alt gate (post level):** fa FAIL (no hook, soft disclosure); en/ar/de FAIL (generic template, no title/hook).

---

## 7. Prioritised fix list

**P0 — ship blockers**
1. Regenerate all ten `assets[].altText` values from §3 (they are paste-ready; 104/104 required strings, all within V4 caps, zero forbidden patterns).
2. Replace the post-level summary alts per §4 (fa first; en/ar/de as translations).
3. Fix the disclosure footer on orange slides 02 and 09: colour from `rgba(26,23,19,.6)` (2.66:1) to `#1A1713` or a cream strip, and raise it out of the 17 px rail class (T1).
4. Fix slide 05 broken-node sub-label contrast (3.61:1 at 22 px/400): use dark text on orange `#1A1713` or fill `#A62B0C` with cream, and raise sub-labels to ≥28 px / 500+.

**P1 — before publish**
5. Raise T1 body classes to ≥28 px (or V4 compensation): 03 `.chatline .b` + `.esub` disclosure (22 px/400), 05 `.rnode .s` + `.break-band .bt`, 06 `.imp` (25 px/400), 07 `.rule-point .pd` (23 px/400), 08 `.mv-row .txt` (24 px/400) + `.mv-footer` (25 px/400). On 03 the 884 px sheet has unused vertical room below the four rows — grow rows rather than shrink copy.
6. Replace cream-on-orange (3.61:1) on small bold pills/stamps with dark `#1A1713` text on orange (≈5.3:1) or `#A62B0C` on paper; enlarge 07/03/08 stamps and pills to ≥22 px.
7. On 04 bump compare values to 24–26 px (or line-height ≥1.6) and keys to ≥22 px; keep the pink highlight but consider a small «✕» or «مشکل» marker on the highlighted rows so the flag is not fill-only.

**P2 — polish**
8. Set volume-1 `--acc-on-dark` to `#FF7A4D` (7.07:1) for 06 display word and 10 teaser; consider `#A62B0C`/`#7A1F08` or a text shadow for the 01 cover hook if a 7:1 T1 target is enforced.
9. Remove `.85` opacity on 02/09 case tag (2.98 → 3.61:1) or accept as furniture ≥3:1 borderline.
10. Keep the darkened `#A62B0C` token on cream (do **not** switch to raw `#E4491F`, which is 3.36:1) and keep the 09 checklist and 02 dialogue patterns — they are the readability benchmarks in this episode.

---

## 8. Evidence files (scratch, outside repo)

Working crops/scales and check scripts were written only to the approved temp directory `C:\Users\sydev01\AppData\Local\Temp\opencode\cr019\` (`crop.ps1`, `scale.ps1`, `scale2.ps1`, `contrast.cjs`, `alts.cjs`, `fields.cjs`, `sum.cjs`, `final.cjs`). No repository file other than this report was modified.
