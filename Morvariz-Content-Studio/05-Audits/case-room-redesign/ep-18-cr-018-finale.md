# CR-018 Finale — Obsessive Anti-AI-Slop Redesign Audit

- **Episode:** CR-018 «پرونده‌ای که فردا هم هست» — `cr-018-finale`, Vol. 3 ochre (`#C8891B`, fg `#1B1712`)
- **Slides audited:** `Morvariz-Content-Studio/03-Processed-Assets/posts/fa/case-room/cr-018-finale/01.jpg` … `10.jpg` (all 10 read individually with the read tool)
- **Source copy:** entry `2026-12-29-case-room-018-finale` in `Morvariz-Content-Studio/00-Brand-System/templates/case-room-data-extra.cjs` (lines 1134–1259)
- **Draft:** `tools/social-studio/content/drafts/2026-12-29-case-room-018-finale.json` (caption `texts.fa` verified identical to the data-extra caption; all 10 assets carry per-slide `altText`)
- **Rules:** `.agents/skills/anti-slop-instagram/SKILL.md` + `references/anti-slop-playbook.md`
- **Renderer skimmed:** `compose-case-room.cjs` (10 scenes, motif `record` at lines 553–563, `steps` visual at 588–591, volumes at 878–882) and `case-room-zine-style.cjs` (Lalezar/Shabnam overrides, all sizes below cited from it)
- **Scope note:** read-only audit. No renderer/data/draft/image was edited. Contrast ratios below are calculated from the hex values in the code (`#C8891B` on `#F3EBDD`/`#FBF5EA` ≈ **2.1:1**; `#1B1712` on `#C8891B` ≈ **6.0:1**; `#C8891B` on `#171512` ≈ **6.0:1**), not eyeballed. No phone render or overflow checker was run — see Blockers.

## Overall verdict: REWORK BEFORE PUBLISH — strong idea, template execution

The core idea passes the playbook's hardest tests: it is specific to a dental lab's real pain (decisions scattered across notebook / chat / separate form / memory, case stopping when one person is absent), it names real roles (پذیرش، طراحی، تولید، کیفیت، تحویل، مالی), and slide 9 is a genuinely useful bench card. A stranger could not paste this onto any SaaS.

Execution, however, repeatedly falls back to the series skeleton: bottom-pinned blocks (`margin-top:auto`) leaving 40–55% dead voids on slides 1, 2, 5, 7, 8; cropped outline-ghost filler on slides 4 and 10; the verdict mantra repeated verbatim three times (slides 4, 5, 7); a 4-box equal-width flowchart (slide 5); a 2×2 feature grid (slide 7); duplicated who/pill columns (slide 8). Add a factual count mismatch on slide 3 (claims six places, shows four), a legacy vermilion/red leak into the ochre volume, systematic ochre-on-newsprint text at ≈2.1:1, and three orphan line-breaks, and the episode reads as *generated from the template* rather than composed per slide.

These are fixable with targeted copy, CSS-value, and layout changes — no concept rebuild needed. Do not publish as-is.

## Cross-cutting font findings (Lalezar + Shabnam)

### What renders well
- **Joins/ZWNJ:** Shabnam body joins are correct throughout (می‌رفت، می‌شد، پروندهٔ، همهٔ، تصمیم‌ها، تکه‌تکه). No letter-spacing is applied to Persian (zine layer forces `letter-spacing:0`), so no broken joins. Hamze on هٔ (پروندهٔ، همهٔ، شناسهٔ) is legible at ≥22px.
- **Lalezar display** at 58–236px is punchy and unmistakably series-identity; headlines are thumbnail-legible.
- **Latin codes** (`CR-018`, `EX-01`, `CASE ROOM`) stay isolated LTR and do not scramble adjacent Persian — except where noted on slide 8.

### Defects
1. **Ochre text on light ground fails everywhere it is used as text.** `#C8891B` on newsprint `#F3EBDD` or cream `#FBF5EA` ≈ 2.1:1 — below the 3:1 large-text floor and far below 4.5:1 for small text. Affected: slide 1 eyebrow (24px), slide 5 verdict (62px), slide 5 node numbers (17px), slide 5 break label (20px), slide 7 point numbers, slide 8 `MORVARIZ` kicker (32px) and day labels (19px), slide 2 speaker labels (20px on cream cards). Ochre works only as *fill behind ink* (cover hook bar, compare verdict, ≠ badge) or as *text on black* (slides 6, 10).
   **Global fix (implement in `case-room-zine-style.cjs`):** add `--acc-text:#7A4D0B` (≈5:1 on `#F3EBDD`) and use it for every ochre-as-text on light grounds: `.kicker` (light slides), `.cover .eyebrow`, `.root-verdict`, `.rnode .n`, `.break-band .bl`, `.rule-point .num`, `.mv-row .t`, `.z-mv .mv-kicker span`, `.qstrip .who`. Keep `--acc:#C8891B` strictly for fills and for text on `#171512`.
2. **Phone sizes.** At 1080px wide shown ≈360–390px, scale ≈0.34. So: 16px footer → ≈5.4px, 19–20px → ≈6.5px, 22–23px → ≈7.6px — micro-copy is unreadable in-feed. Worst offenders: the `دادهٔ نمایشی · سناریوی ساختگی` rail (16px muted — the *compliance* label is the least legible text on every slide), slide 3 subtitle (20px), slide 7 descriptions (23px), slide 8 pill tags (17px). Per-slide bumps are specified below; global floor: `.rail-bottom{font-size:21px}` with color `#4F473D` on light slides (from `#6B6254`).
3. **Digit inconsistency.** Persian digits in Shabnam (۰۱۸ top tag, ۱۰/۱ page numbers, روز ۱) render correctly. But slide 2's `scene-time` (data `۱۹:۰۰`, Lalezar 214px) renders glyphs that read as Latin `19:00` despite Persian codepoints — visually inconsistent with every other number in the episode. Verify the Lalezar Persian-digit glyphs / fallback; if Lalezar lacks them, set `.scene-time` to Shabnam Bold or supply Persian-style digits. Latin `CR-018`/`EX-01` are intentional codes and fine.
4. **Orphan line-breaks** (each is a visible rendering defect, fixes per slide below):
   - Slide 1: headline orphan `هست` alone on line 2, full-width right.
   - Slide 7: point 01 text widow `بمانند.` alone on line 2.
   - Slide 9: bench title ends line 1 with dangling `را`.
   - Slide 10: quote line 1 ends with dangling preposition `در`; last line `کار است.` is a short widow.
5. **Latin ellipsis** on slide 2 (`تکه‌ای پیش من است...` — three ASCII dots). Replace with Persian `…` (copy fix below).
6. **Lalezar at small sizes:** rule-point numerals (34px Lalezar) and node numerals lose dot distinction (۴/۰١ shapes merge). Numbers ≤34px should be Shabnam Bold, not Lalezar (see slide 7 fix).

## AI-tell severity per slide (0 = none, 3 = strong template slop)

| Slide | Beat | Severity | Dominant tells |
|---|---|---|---|
| 01 | Cover | **2** | Generic document+chart motif; orphan `هست`; stamp clipped by footer rail; art caption clipped; huge centre void |
| 02 | Cold open | **2** | Perfect thin-line clock icon (hands contradict 19:00); 45% void; bottom-pinned dialogue strips (series skeleton) |
| 03 | Evidence 1 | **3** | Count mismatch (six claimed, four shown); floating tape not touching sheet; legacy red `#B43A1A` leak; 55% empty newsprint |
| 04 | Compare | **3** | Pink/red highlight semantics inverted on the "good" column; cropped ghost words; both columns 60% empty; pill wraps to 2 lines |
| 05 | Root cause | **2** | Equal 4-box flowchart; verdict repeated (2nd of 3); 50% void above bottom-pinned map |
| 06 | Cost poster | **1** | Strongest slide. Residual: rule-of-three impacts, cliché `اعتماد… لرزید`, equation slogan, large black void |
| 07 | Rule | **2** | SaaS 2×2 equal grid; abstract adjective titles (یکی/مالک/ماندگار/روشن); verdict repeated (3rd); 45% void; save instruction buried at 19px |
| 08 | Morvariz record | **2** | `RECORD` ghost cropped at left edge; who column duplicated by pill column verbatim; 40% void |
| 09 | Bench card | **2** | Fake uniform barcode; arbitrary single ticked box on a supposedly blank card; punch-holes render as decorative buttons; `را` orphan |
| 10 | Closing | **2** | `CASE ROOM` ghost cropped mid-letter (M off-canvas); 45% black void; save/share CTA is small plain text with no pointer to slide 9 |
| **Episode** | | **2** | Same Z_CLASS rhythm (paper/scene/paper/paper/paper/cost/paper/paper/bench/close) and bottom-pinned anatomy on 5 of 10 slides |

## Slide-by-slide findings and exact fixes

### Slide 1 — Cover (severity 2)
**Hook check (thumbnail):** «پرونده‌ای که فردا هم هست» is memorable and finale-appropriate, but at thumbnail size the orphan `هست` reads as a separate stamp, the ochre hook bar is illegible, and the fact-sheet + motif compete with the headline. A cold viewer gets no concrete pain object — one only arrives on slide 2. The bar must carry the concrete promise; currently it carries a paraphrase.
**Defects:** (a) headline orphan; (b) hook bar rotated −1.2° with 6px hard shadow — the same tilt/shadow recipe as every other element; (c) `cover-stamp` (`پروندهٔ ۰۱۸ · دفتر سوم`) is clipped by the bottom rail — half-hidden behind the fact-sheet's lower edge; (d) art caption `سند مصور · دادهٔ نمایشی` clipped at the motif's bottom edge; (e) motif `record` is a smooth perfect rectangle with a dashed analytics polyline — generic "document with chart" icon, only partly saved by the 5px displacement filter; (f) fact-sheet rows duplicate the eyebrow (genre/series repeated) — deletion test: removing rows loses nothing.
**Copy fix:**
- `همه‌چیز در ذهن آدم‌ها بود؛ تا روزی که یکی از آدم‌ها نبود.` -> `همه‌چیز توی ذهن آدم‌ها بود؛ تا یک روز که یکی‌شان نبود.` (removes آدم‌ها…آدم‌ها repetition and the بود/نبود mirrored antithesis)
**Design fixes (exact):**
- `.cover-title{font-size:118px;line-height:1.22;max-width:900px}` and render with a forced break after `که` → lines `پرونده‌ای که` / `فردا هم هست` (2+2 words, no orphan). Three balanced lines at 118px also fill the centre void.
- `.cover-hook{margin-top:26px;transform:rotate(-0.6deg);font-size:30px}` (from 28px).
- `.cover-stamp{bottom:6px;left:24px}` (from `bottom:-14px`) so the stamp sits fully inside the slide.
- `.cover-art{width:340px;height:340px}` (from 392px) and `.cover-art .art-cap{bottom:10px;background:#F3EBDD;padding:2px 8px}` so the caption is never clipped.
- Motif `record`: delete the dashed chart polyline (generic analytics tell); replace with six scattered dots converging to one dot at bottom-centre (the episode's actual idea: six places → one case). Keep the rough filter.

### Slide 2 — Cold open, 19:00 (severity 2)
**Defects:** (a) clock hands show ≈7:20, contradicting the giant 19:00 (minute hand must point up); (b) ≈45% void between lead card and bottom-pinned dialogue; (c) speaker labels `مدیر/پذیرش/تولید` in ochre 20px on cream ≈2.1:1; (d) Latin `...`; (e) dialogue introduces `تکنسین` from nowhere and `پیش مالی بود` is an unnatural collocation (a department does not "hold the rest" like a person); (f) lead differs from the caption's better wording (`سر جایشان بودند` exists in caption, missing on slide).
**Copy fixes:**
- Lead: `از پذیرش تا طراحی، تولید، کیفیت، تحویل و مالی، هر تصمیم جایی متفاوت ثبت می‌شد. تا وقتی همه بودند کار جلو می‌رفت. روزی که یکی نبود، پرونده ایستاد؛ چون پرونده مال هیچ‌کس نبود.` -> `از پذیرش تا طراحی، تولید، کیفیت، تحویل و مالی، هر تصمیم در یک جای متفاوت ثبت می‌شد. تا وقتی همه سر جایشان بودند کار جلو می‌رفت. روزی که یکی نبود، پرونده ایستاد؛ چون پرونده مال هیچ‌کس نبود.`
- پذیرش: `تکه‌ای پیش من است...` -> `تکه‌ای از پرونده پیش من است…`
- تولید: `بقیه‌اش پیش تکنسین و مالی بود.` -> `بقیه‌اش را تکنسین و مالی نگه داشته‌اند.`
- مدیر line unchanged.
**Design fixes:**
- Clock: `.scene-clock i{transform:translate(-50%,-100%) rotate(0deg)}` (minute, pointing up = :00) and `.scene-clock i+i{transform:translate(-50%,-100%) rotate(210deg)}` (hour at 7). Minute hand color `#1A1713`, hour `#FBF5EA`.
- `.qstrip .who{color:#7A4D0B;font-size:22px}`; `.scene-lead{font-size:31px;padding:26px 28px}`; `.scene-lines{margin-top:38px}` and `.qstrip{padding:16px 22px 14px}` — dialogue rises to meet the lead instead of hugging the footer.

### Slide 3 — Evidence 1, نقشهٔ پرونده (severity 3)
**Defects:** (a) **factual mismatch:** title/statement promise six places; visual shows 4 steps (پذیرش طراحی تولید کیفیت) and rows show a *different* four (پذیرش تولید کیفیت مالی) — طراحی and تحویل vanish, مالی appears from nowhere. A viewer who counts loses trust. (b) تولید step uses legacy vermilion `#B43A1A`/`#F7D8CD` (`.missing` in base CSS, hardcoded at index 2 in `evidenceVisual`) — off-palette leak into the ochre volume. (c) Both tape pieces float in empty newsprint, touching nothing. (d) Notes float disconnected; sheet occupies the middle third only. (e) Stamp copy is ungrammatical: `جای معلوم ندارد` (جای…ندارد = "it doesn't have a place" is not "its place is unknown").
**Copy fixes:**
- Stamp: `جای معلوم ندارد` -> `جاش معلوم نیست`
- Steps: `['پذیرش','طراحی','تولید','کیفیت']` -> `['پذیرش','طراحی','تولید','کیفیت','تحویل','مالی']`
- Rows -> `[{k:'پذیرش',v:'دفتر کاغذی'},{k:'طراحی',v:'فایل روی لپ‌تاپ طراح'},{k:'تولید',v:'پیام و فایل شخصی'},{k:'کیفیت',v:'فرم جدا'},{k:'تحویل',v:'رسید کاغذی'},{k:'مالی',v:'جدول دستی'}]`
- Note n1: `وقتی تصمیم‌ها تکه‌تکه‌اند، پرونده هم تکه‌تکه است` -> `نسخهٔ تازه رسید؛ معلوم نبود کدام فایل مال همین کار است.` (tautology aphorism → concrete scene)
- Note n2: `یک تصمیم می‌تواند مسیر کل کار را عوض کند` -> `تصمیم مهم در پیام شخصی ماند؛ روی پرونده نبود.` (any-brand generic → specific artifact; C3)
**Design fixes:**
- Remove the hardcoded missing/red logic for `steps` (all six steps ink dots on cream; current stage, if any, ochre-dark `#7A4D0B` ring). Add zine override `.mini-ship .ship-step.missing{color:#1A1713}` and `:before{background:#1A1713;border-color:#1A1713}` — or delete the `missing` class generation.
- Tape onto the sheet: right tape `right:86px;top:118px;transform:rotate(-4deg)`, left tape `left:76px;top:132px;transform:rotate(5deg)` (each overlapping the sheet edge by ≥50%).
- `.ev-sheet{width:920px;padding:34px 38px 28px}`; `.ev-sheet .esub{font-size:24px;color:#4F473D}`; `.ev-rows .r{font-size:25px}`; notes `.ev-note{max-width:272px;font-size:22px}` with `n1{top:72px;right:-30px}` `n2{bottom:18px}`.

### Slide 4 — Compare دو نوع پرونده (severity 3)
**Defects:** (a) The pink wash + rust text (`.cmp-row.bad`) sits on the *good* column (یک پرونده در تمام مسیر) — error colors highlighting correct values; semantics inverted. Only 3 of 4 rows are flagged, so the highlight pattern is also inconsistent. (b) Ghost words `حافظه‌ها` / `اتاق پرونده` are cropped mid-glyph at the column bottoms — pure decorative filler failing the deletion test. (c) Both columns stretch full height but carry content in the top 40%. (d) The `اتاق پرونده` pill wraps to two lines, making the two heads different heights. (e) `✕` before the verdict duplicates the central `≠` badge and reads as "delete". (f) Language: `تایم‌لاین` is a calque loan; `از پرونده خوانده می‌شود` is awkward passive; `باید پرسیده شود` has no subject; `در چند کانال` is corporate jargon.
**Copy fixes:**
- `در چند کانال` -> `در چند جا`
- `باید پرسیده شود` -> `باید از آدم‌ها پرسیده شود`
- `روی یک تایم‌لاین` -> `در یک خط زمانی`
- `از پرونده خوانده می‌شود` -> `از خود پرونده خوانده می‌شود`
- Verdict: `یک پرونده، از پذیرش تا تحویل` (keep here; delete `؛ فقط همین.` — canonical once, on slide 7)
- Note: `پرونده‌ای که فردا هم هست، جایی است که تصمیم‌ها همان‌جا می‌مانند.` -> `تصمیم‌ها همان‌جایی می‌مانند که پرونده هست؛ فردا هم همان‌جا پیدا می‌شوند.`
**Design fixes:**
- `.cmp-ghost{display:none}` (delete filler entirely).
- `.cmp-col.right .cmp-row.bad{background:transparent}` and `.cmp-col.right .cmp-row.bad .v{color:#7A4D0B}` — good-column values in dark ochre, no pink anywhere on this slide.
- `.cmp-head .tag{font-size:20px;padding:5px 14px 4px;white-space:nowrap}`; `.cmp-head h3{font-size:40px}`.
- `.cmp-grid{flex:0 0 auto}` so columns hug their rows; void moves *below* the note instead of inside two empty boxes.
- `.cmp-verdict:before{content:'';display:none}`; `.cmp-row{font-size:24px}` `.cmp-row .k{font-size:21px;color:#4F473D}`; `.cmp-note{font-size:25px}`.

### Slide 5 — Root cause نقشهٔ علت (severity 2)
**Defects:** (a) 50% void between statement and bottom-pinned map. (b) Verdict repeats slide 4 (and previews slide 7) verbatim. (c) `صاحب واحد نداشتند` is the wrong collocation — decisions don't have an owner, stages/cases do. (d) Node numbers 17px ochre on cream ≈2.1:1; break label same. (e) Four identical boxes with ±1° alternating rotation = stock flowchart; arrows `←`/`✕` are tiny. (f) `حلقهٔ اتصال` metaphor is never drawn (no chain visual) and `وجود نداشت` is bureaucratic.
**Copy fixes:**
- Statement: `تصمیم‌ها در شش جای مختلف پخش بودند و هیچ‌کدام صاحب واحد نداشتند.` -> `تصمیم‌ها در شش جای مختلف پخش بودند و هیچ مرحله‌ای صاحب مشخص نداشت.`
- Node 04 sub: `کار از صفر` -> `کار دوباره از صفر`
- Break note: `بین حلقه‌ها، یک پروندهٔ واحد وجود نداشت که همه از آن بخوانند.` -> `میان این مرحله‌ها یک پروندهٔ واحد نبود که همه از رویش بخوانند.`
- Verdict: `یک پرونده، از پذیرش تا تحویل؛ فقط همین.` -> `تا پرونده یکی نشود، کار به یک نفر بند است.`
**Design fixes:**
- `.root-statement{font-size:72px;line-height:1.35}` (fills toward 3 lines; verify no overflow on re-render).
- `.root-verdict{color:#7A4D0B;font-size:58px}`.
- `.rnode .n{color:#7A4D0B;font-size:19px}`; `.break-band .bl{color:#7A4D0B;font-size:22px}`; `.break-band .bt{font-size:26px}`.
- Break the perfect row: `.rnode.broken{transform:rotate(-2.5deg) translateY(-10px)}`, other nodes `transform:none` (remove the even/odd ±1° recipe); `.rnode{min-height:188px}`; `.rconn{font-size:48px}`.

### Slide 6 — Cost poster ایستادن (severity 1)
**Defects:** Strong typographic poster; ochre-on-black word passes (≈6:1). Residual tells: exactly-three impacts (rule-of-three), `اعتماد… لرزید` is a stock metaphor, `تحویل سفارش` is vague (delivered to whom?), and `پروندهٔ واحد = حافظهٔ مشترک` is an equation slogan. The black void below is acceptable poster pause but currently ~55% — the note pinned to the footer feels abandoned rather than composed.
**Copy fixes:**
- `تحویل سفارش عقب افتاد` -> `تحویل کار به کلینیک عقب افتاد`
- `تیم دوباره دنبال تاریخچه گشت` -> `تیم دوباره دنبال فایل و تاریخچه گشت`
- `اعتماد کلینیک به لابراتوار لرزید` -> `کلینیک مدام زنگ زد که کار کجاست`
- Note unchanged (`پروندهٔ واحد = حافظهٔ مشترک` works as a poster sign-off; keep).
**Design fixes:** `.cost-lead{font-size:33px}`; `.cost-impacts{transform:rotate(0.6deg);padding:22px 26px 18px}` (from 1.2°); `.imp{font-size:27px}`. Keep the void — do not fill a poster.

### Slide 7 — Rule قاعدهٔ اتاق پرونده (severity 2)
**Defects:** (a) Canonical statement for the third time. (b) 2×2 equal grid = SaaS feature-grid skeleton (playbook §4 canonical composition). (c) Titles are abstract adjectives, not instructions. (d) Point 01 widow `بمانند.`. (e) Numbers in 34px Lalezar ochre — small + low contrast + merged dots. (f) 45% void; the actual save instruction `این اسلاید را نگه دار` is 19px grey in the footer — the slide's one distribution job is buried. (g) `تغییرها` colloquial plural amid written register; `هر کس از پرونده بخواند` unnatural collocation.
**Copy fixes:**
- Titles: `یکی` -> `روی یک پرونده`; `مالک` -> `یک مالک مشخص`; `ماندگار` keep; `روشن` -> `یک روایت واحد`
- Point 01 text: `همهٔ تصمیم‌ها، فایل‌ها و تغییرها روی یک پرونده بمانند.` -> `همهٔ تصمیم‌ها و فایل‌ها روی همان پرونده بماند.`
- Point 04 text: `هر کس از پرونده بخواند، یک روایت واحد را ببیند.` -> `هرکس پرونده را باز کند، همان یک روایت را ببیند.`
- Points 02, 03 texts unchanged.
**Design fixes:**
- `.rule-statement{font-size:96px;line-height:1.28}`.
- `.rule-point .num{font-family:'Shabnam';font-weight:700;font-size:24px;color:#7A4D0B}` (Persian digits in Shabnam, not Lalezar).
- `.rule-point .pt{font-size:48px}`; `.rule-point .pd{font-size:25px;color:#4F473D;line-height:1.65}`; `.rule-points{gap:20px 32px;margin-top:64px}` and `.rule-foot{margin-top:auto}` (footer pinned, grid rises — void becomes one deliberate breathing gap).
- Emphasize the save cue: `.rule-foot span{font-size:22px;color:#1A1713;font-weight:700}` for `این اسلاید را نگه دار` (requires splitting that phrase into its own element in `ruleSlide` — one-line renderer change, flag for implementer).

### Slide 8 — Morvariz record (severity 2)
**Defects:** (a) `RECORD` ghost (190px, stroke ochre, opacity .28) is cropped at the left edge — same filler tell as slides 4/10. (b) The pill column duplicates the `who` column verbatim on rows 1–3 (`پذیرش`/`پذیرش`…) — pure redundancy; row 4's pill truncates `تحویل و مالی` to `تحویل`, inconsistent. (c) Day labels 19px ochre ≈2.1:1. (d) Kicker mixes LTR/RTL awkwardly on screen: `ONE CASE RECORD · CR-018 / MORVARIZ` with ochre Latin `MORVARIZ` — the slash reads backwards to a Persian eye. (e) 40% void above the bottom-pinned ledger. (f) Row 2 `کار، مسئول و وضعیتش ثبت شد` parses as "the work was registered"; `تصمیم ترخیص` uses courier-jargon ترخیص for QC release.
**Copy fixes:**
- Row 2 text: `کار، مسئول و وضعیتش ثبت شد` -> `مسئول کار و وضعیتش ثبت شد`
- Row 3 text: `بازرسی و تصمیم ترخیص ثبت شد` -> `بازرسی انجام شد و تأیید نهایی ثبت شد`
- Rows 1, 4 texts and all `who`/`time` values unchanged. (Tag values become irrelevant once the pill is removed — see below.)
**Design fixes:**
- Remove pill column: `.mv-row{grid-template-columns:92px 26px 150px 1fr;padding:17px 20px}` and `.mv-row .pill{display:none}`.
- `.mv-row .t{color:#7A4D0B;font-size:21px}`; `.mv-row .who{font-size:24px}`; `.mv-row .txt{font-size:24px}`.
- `.z-mv .mv-kicker span{color:#7A4D0B;font-size:30px}`.
- Ghost: `.mv-ghost{font-size:168px;left:24px;bottom:300px;opacity:.16;transform:rotate(-2deg)}` (fully inside canvas) — or delete; resizing is the smaller change.
- Fill void: `.mv-statement{font-size:64px;line-height:1.48}`; `.mv-ledger{margin-top:44px}` (from `margin-top:auto`); `.mv-footer{font-size:27px}`.

### Slide 9 — Bench card کارت میز (severity 2)
**Defects:** The saveable asset of the episode — concept is right. Execution: (a) first box pre-ticked in ochre while the other three are empty — on a card meant to be printed/copied blank, one arbitrary tick reads as "1 of 4 done" and undermines the checklist's function; (b) fake barcode (perfect repeating gradient bars) is stock-office decoration; (c) punch holes render as three ochre buttons (ink border + ochre fill on cream) instead of holes; (d) title orphan `را` at line end; (e) items are grammatically parallel only in appearance — item 2 has no verb, item 4 is an adjective phrase (`قابل خواندن` is a calque; natural Persian is `خوانا`/`قابل خواندن` → `خوانا`).
**Copy fixes:**
- Item 1: `یک شناسهٔ واحد برای همهٔ مراحل` -> `برای همهٔ مراحل، یک شناسهٔ واحد ثبت شود`
- Item 2: `تصمیم‌ها و فایل‌ها روی همان پرونده` -> `تصمیم‌ها و فایل‌ها روی همان پرونده ثبت شوند`
- Item 3: `مسئول روشن برای هر مرحله` -> `برای هر مرحله، یک مسئول مشخص معلوم باشد`
- Item 4: `تاریخچهٔ قابل خواندن برای نفر بعدی` -> `تاریخچه‌ای خوانا برای نفر بعدی بماند`
- Title string unchanged; fix by size (below).
**Design fixes:**
- Blank card: `.bench-item:first-child .box:after{display:none}` in the zine layer (a copied card must start empty; the tick is a template habit, not content).
- `.bench-foot .bar{display:none}` and `.bench-foot{justify-content:flex-end}`.
- `.bench-punch i{background:#C8891B;border:0}` (hole = scene ochre showing through, no button ring).
- `.bench-title{font-size:58px;max-width:820px;line-height:1.3}` → expected lines `هر پروندهٔ جدید باید این چهار` / `خط را داشته باشد.` (verify on re-render; if `را` still strands, drop to 54px).
- `.bench-item .bt{font-size:30px;line-height:1.6}`; `.bench-item .box{width:38px;height:38px}`; `.bench-tape{background:#E8C97A}`.

### Slide 10 — Closing (severity 2)
**Defects:** (a) Quote orphans: line 1 ends `در`, line 3 widow `کار است.`. (b) `CASE ROOM` ghost (236px) is cropped — final `M` off-canvas, stroke colliding with the dashed footer rule. (c) 45% black void. (d) **Finale share/save trigger is weak:** the CTA `این سریال را ذخیره کن و برای تیمت بفرست.` is 28px plain text, says "this series" (the viewer is at a *finale*, and the saveable asset was slide 9, never referenced), and mixes colloquial imperatives (`کن/بفرست`) against the formal register of the preceding nine slides without being anchored to anything concrete. (e) `قسمت بعد` label at 18px muted is near-illegible (acceptable as minor text, but raise with the global floor).
**Copy fix:**
- CTA: `این سریال را ذخیره کن و برای تیمت بفرست.` -> `اسلاید ۹ را ذخیره کن و این پرونده را برای تیمت بفرست.` (points at the actual saveable card; this is the single highest-leverage line change in the episode)
- Quote string unchanged (it is the series' canonical sign-off; fix breaks typographically, not verbally).
**Design fixes:**
- Render quote with forced breaks: `پرونده‌ای که فردا هم هست،` / `در حافظهٔ آدم‌ها نیست؛` / `روی خود کار است.` at `.close-quote{font-size:86px;line-height:1.3}`.
- `.close-ghost{font-size:196px;left:12px;bottom:118px;opacity:.30}` (whole word inside canvas, clear of the footer rule).
- `.close-cta{font-size:32px;background:rgba(200,137,27,.16);padding:14px 20px;margin-top:28px}` (from 28px bare text).
- `.close-next span{font-size:20px}` via global floor.

## Caption audit

**Current fa caption** (identical in data-extra and draft `texts.fa`):
> از پذیرش تا طراحی، تولید، کیفیت، تحویل و مالی، هر تصمیم جایی متفاوت ثبت می‌شد: بخشی در دفتر، بخشی در پیام، بخشی در فرم جدا و بخشی در حافظهٔ آدم‌ها. تا وقتی همه سر جایشان بودند کار جلو می‌رفت؛ روزی که یکی نبود، پرونده ایستاد.
>
> پرونده‌ای که مال هیچ‌کس نیست، با یک جابه‌جایی ساده از حرکت می‌ایستد. یک پروندهٔ واحد از پذیرش تا تحویل یعنی همهٔ تصمیم‌ها، فایل‌ها، وضعیت‌ها و تأییدها روی همان کار می‌مانند و هر نفر از خود پرونده می‌خواند.
>
> در Morvariz این ده پرونده یک مجموعهٔ کامل از همان ایده بود: یک پرونده، همهٔ مسیر، تا فردا هم رویش بتوان حساب کرد.
>
> این مجموعه را ذخیره کن و برای تیمت بفرست؛ دفتر بعدی از پرونده‌های تازه می‌آید.

**Passes:** no emoji/bullet rows, no markdown, no banned marketing lexicon (جامع/یکپارچه/هوشمند/بهینه absent), 3 hashtags (house style), one natural closing action, Latin `Morvariz` properly isolated.

**Fails:**
1. **First line earns no tap.** ~30 words of abstract habit-description before the first line-break; no concrete moment (the 19:00 / «پرونده کجاست؟» scene exists on slide 2 but the caption never uses it). Playbook: first line is a concrete hook.
2. **Rule-of-four rhythm:** `بخشی در دفتر، بخشی در پیام، بخشی در فرم جدا و بخشی در حافظهٔ آدم‌ها` — four parallel `بخشی` clauses (AI triplet habit, extended to four).
3. **Factual muddle:** `این ده پرونده` — there are not ten dossiers; there are ten *slides* in episode 18, and six episodes in Vol. 3. The sentence conflates slides with cases (English text repeats the error: "these ten dossiers"). Also `تا فردا هم رویش بتوان حساب کرد` is broken colloquial (`رویش بتوان`).
4. **Paragraph 1 is a paraphrase of slides 2–3** rather than the expanded article the caption should be; the bench-card utility (the post's actual save reason) is never mentioned. The closing CTA (`این مجموعه را ذخیره کن`) points at nothing concrete — compare the previous episode's caption, which explicitly drove saves to the closing card.
5. **Demo labelling:** the caption text itself never says the scenario is synthetic; the only label is the 16px footer rail on the slides. The draft carries a separate `disclaimers.fa`, but whether the pipeline appends it is not determinable from the files read (see Blockers).

**Revised fa caption (drop-in replacement; hashtags unchanged `#Morvariz #اتاق_پرونده #یک_پرونده`):**

> روزی که یکی از آدم‌های شیفت نبود، پرونده هم ایستاد؛ چون معلوم نبود تصمیم آخر کجا ثبت شده است.
>
> از پذیرش تا طراحی، تولید، کیفیت، تحویل و مالی، هر مرحله نسخهٔ خودش را داشت: یک جا دفتر کاغذی بود، یک جا پیام شخصی، یک جا فرم جدا و یک جا جدول دستی. وقتی همه سر جایشان بودند کار جلو می‌رفت؛ با رفتن یک نفر، تکه‌های پرونده هم پراکنده می‌شد.
>
> در Morvariz پرونده همان جایی است که تصمیم‌ها و فایل‌ها روی آن می‌مانند و نفر بعدی از روی همان پرونده می‌خواند. این پرونده پایان دفتر سوم «اتاق پرونده» است: یک پرونده برای تمام مسیر؛ پرونده‌ای که فردا هم هست. این روایت نمایشی است و اطلاعات بیمار واقعی ندارد.
>
> اسلاید ۹ کارت میزِ چهارخطی است؛ ذخیره‌اش کن و برای تیمت بفرست.

Notes on the revision: concrete absence-scene hook in line 1; the four places are kept (they are the episode's evidence) but de-paralleled (`یک جا… یک جا…` with varied clause shapes); `ده پرونده` error removed and the finale correctly framed as end of Vol. 3; explicit pointer to the slide-9 bench card as the save object; demo disclosure inside the caption. **If the pipeline auto-appends `disclaimers.fa`, delete the sentence `این روایت نمایشی است و اطلاعات بیمار واقعی ندارد.` to avoid duplication (verify before staging — see Blockers).** The en/ar/de texts need the same `ten dossiers` → `this case closes volume 3` correction mirrored; fa above is the source of truth for this audit.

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
