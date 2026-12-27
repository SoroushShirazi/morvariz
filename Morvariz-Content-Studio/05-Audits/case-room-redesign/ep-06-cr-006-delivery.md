# Audit — CASE ROOM CR-006 «تحویل بی‌امضا» (Vol 1 vermilion)

- **Episode data:** `case-room-data.cjs` → `cr-006-delivery` (دفتر اول · پروندهٔ ۰۰۶, motif `parcel`)
- **Draft:** `tools/social-studio/content/drafts/2026-12-28-case-room-006-delivery.json` (`2026-12-28-case-room-006-delivery`, fa caption + en/ar/de mirrors)
- **Renders inspected:** `01.jpg … 10.jpg` (1080×1350), full size
- **Renderer skimmed:** `compose-case-room.cjs` (`frame`, `coverSlide`, `sceneSlide`, `evidenceSlide`, `compareSlide`, `rootSlide`, `costSlide`) + `case-room-zine-style.cjs`
- **Rules applied:** `.agents/skills/anti-slop-instagram/SKILL.md` + `references/anti-slop-playbook.md`
- **Rendered accent:** vermilion `#E4491F` (Vol 1) — correct in renders. ⚠️ Data field `accent: '#F2B35C'` is **dead**: `frame()` paints `--acc` from `ep._vol` (fallback only if `_vol` missing). Do not "fix" color by editing `accent`.

## Overall verdict

**HOLD — one redesign pass, then publish. Concept A−, execution C+.** The failure is specific and true («فرستادیم» with no method/code/receiver — a detail only this workflow knows), the bench card (slide 9) is a genuine save artifact, and synthetic labelling is honest. What reads as AI slop is the *system rhythm*: content pinned to top/bottom edges with dead centres on 7 of 10 slides, canonical card grids, a wrong prop clock, sub-22px micro-type, small vermilion text at ≈3.4:1, repeated verdict/lifecycle lines, and a caption that re-narrates the slides instead of expanding them. No fabricated metrics, no clinical claims, no fake specificity — those gates pass.

**AI-tell severity** (0 = none, 1 = low, 2 = medium, 3 = template-obvious):

| Slide | Beat | Sev. | Headline tell |
|---|---|---|---|
| 01 | Cover | 2 | Dead centre, clipped fact-sheet/stamp, generic cube |
| 02 | Cold open | 2 | Clock hands ≠ ۱۳:۳۰, ~50% void, stacked bars |
| 03 | Evidence A | 2 | Floating tape, orphan title line, mirrored note boxes |
| 04 | Comparison | 3 | Canonical VS grid, half-empty panels, clipped ghosts |
| 05 | Cause map | 2 | 4 identical node cards, void, small red-on-cream sub |
| 06 | Cost poster | 1 | Rule-of-three bullets, bottom-half void |
| 07 | Rule | 2 | 2×2 grid, verdict repeated verbatim from s5 |
| 08 | Morvariz record | 2 | Ledger template, `RECORD` ghost, void |
| 09 | Bench card | 1 | Decorative barcode/dots only — best save slide |
| 10 | Closing | 2 | Orphan «است.», clipped `CASE ROOM` ghost, vague CTA |

Systemic tells across the episode: identical masthead/footer rails (acceptable folio, but 16px footer is unreadable on phone), smooth-vector sameness (cube, clock, barcode), perfect alignment everywhere (only cover/bench rotate), vermilion small text, lifecycle list ×4 and verdict sentence ×3.

**Type/a11y baseline (measured from zine CSS):** Lalezar display + Shabnam body render cleanly — ZWNJ joins correct everywhere observed (بی‌امضا، بی‌نشان، ثبت‌شده، تحویل‌شده، هیچ‌کدام، می‌گوید), Persian digits correct, dots legible in Lalezar at display sizes. Failures are *size* and *contrast*, not shaping: rail-bottom 16px, case-tag 19px, art-index 15px, art-cap 16px, mv time 19px, mv pill 17px, rnode number 17px, key labels 19–20px — all below the house body floor (≥22px at 1080 ≈ 7.9px on a 390px phone; 16px ≈ 5.8px). Cream `#FBF3E4` on vermilion `#E4491F` ≈ **3.6:1**, vermilion on newsprint `#F3EBDD` ≈ **3.4:1** — pass for large display only, fail for <24px text. Vermilion on ink `#171512` ≈ 4.5:1 (large OK). Muted `#645B4F/#4F473D` on paper ≈ 6–7.5:1 (pass, but small).

---

## Slide-by-slide findings

### 01 — Cover · sev 2
Works: Lalezar «تحویل بی‌امضا» (132px) thumbnail-legible; hook quote is the specific claim.
Fails: (a) **Fact-sheet is clipped** — `.cover-stamp` (`bottom:-26px`) collides with the footer rail; bottom row «CASE ROOM / اتاق پرونده» and art-caption «سند مصور…» are cut by the rail. (b) Hook widows: «کدی، نه نامی.» alone on line 2. (c) ~45% dead centre. (d) Isometric cube + dotted arc = smooth generic vector; invisible at thumbnail anyway. (e) No swipe cue except 15px `CR-006 / 10 EXHIBITS`.
Fixes: `.cover-stamp` → static block under sheet (`position:static; margin-top:10px`), fact rows 20→22px; `.cover-hook{max-width:900px; font-size:26px; line-height:1.6}` **and** shortened hook (below); `.cover-art` 392→430px; art-cap 16→20px + append « · ورق بزن»; ghost `۰۰۶` opacity .13→.08.

### 02 — Cold open · sev 2
Works: full vermilion poster, giant ۱۳:۳۰, lead 30px ink-on-paper excellent; dialogue strips specific.
Fails: (a) **Prop clock lies** — hands are hard-coded rotations (118°/205° in CSS) for every episode; rendered ≈ 4:20, not ۱۳:۳۰. (b) Bottom ~50% void between lead box and quote strips. (c) Lead widows «دست چه کسی رسید و چه زمانی.» (d) `who` labels 20px vermilion underlined — underlined labels + perfect stacking read template-y.
Fixes: delete `.scene-clock` (deletion test: time already in text) **or** rotate hands to 1:30 (hour 45°, minute 180°); `.scene-lead{font-size:32px; line-height:1.9}`; add mid-slide route motif (dotted path lab→clinic) to fill void; `.qstrip .who{font-size:22px}`.

### 03 — Evidence A · sev 2
Works: real shipping-label artifact, honest «بدون اطلاعات بیمار», rows legible 23px.
Fails: (a) **Tape floats detached** — `.tape` at `top:52px/66px` sits above the sheet edge, reads as stray rectangles. (b) Title orphan: «محموله رفته، ولی نشانش» / «نمانده» (single word line 2 at 58px). (c) Subtitle 20px `#645B4F` small on phone. (d) Two identical black note boxes mirrored — template pair. (e) Ship-step dots generic progress circles.
Fixes: tape → `top:-14px` overlapping top border of `.ev-sheet`; new title + forced break (below); `.esub{font-size:22px; color:#4F473D}`; rotate `.ev-note.n2` −2° vs n1 +1.5° to break mirror symmetry.

### 04 — Comparison · sev 3 (worst slide)
Works: verdict band strong; content true.
Fails: (a) Canonical equal VS columns + `≠` badge. (b) Both panels ~60% empty below the 4 rows; pink wash covers only top third. (c) **Ghost words clipped** at panel bottoms («روی پرونده» / «شفاهی» at 190px cut mid-glyph). (d) Rows duplicate slide 3 verbatim — deletion test: slide 4 adds only the verdict. (e) Quoted Lalezar title ««فرستادیم»» renders heavy/doubled-looking (template outputs data string once — verified `compareSlide`; glyph weight, not a code bug). (f) Note grammar «به‌اضافهٔ برگشت یا ناموفق».
Fixes: `.cmp-ghost{font-size:120px; bottom:18px}` inside `overflow:hidden` columns **or delete ghosts** (recommended: delete — they carry no content); `.cmp-row{font-size:24px}` + row padding ↑ to fill panels, or shrink panels to content height and enlarge verdict; `h3` for quoted title → Shabnam 700.

### 05 — Cause map · sev 2
Works: broken node is a real diagram beat; arrows RTL-correct.
Fails: (a) 4 identical square cards in a row = SaaS feature-grid skeleton. (b) ~40% void above map. (c) Broken-node sub «بدون ثبت روش و کد» cream on vermilion at 20px ≈ 3.6:1 — fail. (d) Numbers 17px. (e) «تاریخچه» wrong register for a case file. (f) Verdict duplicates slide 7 statement verbatim.
Fixes: alternate node rotation (±1.5°) + broken node `transform:scale(1.05)` and bg `#C73E17` (cream ≈4.6:1); `.rnode .s{font-size:22px}`; `.rnode .n{font-size:20px}`; new statement (below); **new verdict** «ثبت‌نشده یعنی تمام‌نشده.» so s7 owns the rule sentence.

### 06 — Cost poster · sev 1
Works: strongest poster — «بی‌نشان» vermilion on ink, thumbnail-proof; lead 31px cream ≈13:1.
Fails: (a) Bottom half void. (b) Rule-of-three impact bullets with perfect red dots (playbook triplet default). (c) Note uses Latin `=` inside Persian + spaced «رد پای» breaks ZWNJ discipline.
Fixes: push impact card down (`margin-top:auto` on `.cost` block) + `.imp{font-size:28px; padding:14px 0}`; drop dot bullets, keep dashed ledger rules only; new note string (below).

### 07 — Rule · sev 2
Works: 4 points are the operating rule, each concrete.
Fails: (a) Headline repeats s5 verdict word-for-word. (b) 2×2 identical grid. (c) Widows: pt.1 «در مسیر، تحویل‌شده.» alone; pt.2 «شود.» widow. (d) Template footer «این اسلاید را نگه دار» — unnatural imperative (template string in `ruleSlide`). (e) Top-middle void.
Fixes: keep statement here only (s5 verdict changed above); rotate point cards ±1°; widen pt text or forced br after «آماده،» / after «پرونده»; footer string (below); `.rule-point .pd{font-size:24px}`.

### 08 — Morvariz record · sev 2
Works: ledger rows with owner+time are the product truth; footer line good.
Fails: (a) `RECORD` ghost clipped at left edge, carries nothing — delete. (b) Times 19px vermilion on paper ≈3.4:1 fail; pills 17px cream-on-vermilion fail. (c) ~35% void. (d) Latin eyebrow `ONE CASE RECORD · CR-006 / MORVARIZ` dominates Persian statement.
Fixes: delete `.mv-ghost`; `.mv-row .t{font-size:22px; color:#B93A16}` (≈4.8:1 on paper); `.mv-row .pill{background:#171512; color:#F4EDDF}` (ink pill, ≈13:1 at 17px) or pill font 20px; row padding 12→18px.

### 09 — Bench card · sev 1 (keep, minor trim)
Works: the save artifact. 28px items ink-on-paper, first box ticked — clear affordance, natural imperative «کامل کن».
Fails: barcode strip + three red dots are filler (deletion test: lose nothing); title break strands «این» at line-1 end.
Fixes: **delete barcode div and dot trio**; forced break: «قبل از تحویل بسته به پیک، / این چهار خط را کامل کن.» Card rotation/shadow keep.

### 10 — Closing · sev 2
Works: dark poster, CTA audience is named (پذیرش و انبار).
Fails: (a) **Orphan «است.»** alone at display size on line 2 — worst line break in the set. (b) «این را» points at nothing; share/save split with caption (caption asks save, slide asks send). (c) `CASE ROOM` ghost outline clipped at right edge. (d) ~45% void.
Fixes: forced break «پرونده تا تحویل ثبت‌شده / باز است.»; new CTA naming slide 9 (below); ghost → fit width (`font-size` auto-scale to ≤1000px, `white-space:nowrap`) or delete; keep single action on slide (forward), save stays in caption only.

---

## Exact Persian text replacements (old → new)

| # | Where | Old → New |
|---|---|---|
| 1 | s1 `coverHook` | «تنها چیزی که در پرونده نوشته شده بود: «فرستادیم». نه روشی، نه کدی، نه نامی.» → «تنها چیزی که روی پرونده مانده بود: «فرستادیم». نه روش، نه کد، نه اسم.» |
| 2 | s3 `evidence.title` | «محموله رفته، ولی نشانش نمانده» → «محموله رفته؛ ردّش روی پرونده نیست» (forced br after «رفته؛») |
| 3 | s3 row `زمان تحویل` | «تقریبی، تلفنی» → «ثبت نشده؛ فقط حدس تلفنی» |
| 4 | s4 `compare.note` | «پیش‌نویس، آماده، در مسیر، تحویل‌شده؛ به‌اضافهٔ برگشت یا ناموفق.» → «پیش‌نویس، آماده، در مسیر، تحویل‌شده؛ همراه با ثبت برگشت یا تحویل ناموفق.» |
| 5 | s5 `root.statement` | «خروج بسته از لابراتوار بدون ثبت روی پرونده، آن را از تاریخچه حذف کرد.» → «بیرون رفتن بسته از لابراتوار، بدون ثبت روی پرونده، آن را از سابقهٔ پرونده پاک کرد.» |
| 6 | s5 `root.verdict` | «تحویل تا ثبت نشود، تمام نشده است.» → «ثبت‌نشده یعنی تمام‌نشده.» (s7 keeps the rule sentence) |
| 7 | s6 `cost.note` | «رد پای بسته = آرامش دو تیم» → «ردپای بسته یعنی آرامش هر دو تیم» |
| 8 | s7 rule footer (template) | «این اسلاید را نگه دار» → «این اسلاید را ذخیره کن» |
| 9 | s10 `closing.cta` | «این را برای پذیرش و انبار لابراتوار بفرست.» → «کارت میز اسلاید ۹ را برای پذیرش و انبار لابراتوار بفرست.» |
| 10 | s10 `closing.quote` | same words, forced br: «پرونده تا تحویل ثبت‌شده / باز است.» |
| 11 | s9 `bench.title` | same words, forced br: «قبل از تحویل بسته به پیک، / این چهار خط را کامل کن.» |

Notes: #1 keeps the نه‌triplet only because it is quoted evidence, not narrator copy. «تاریخچه»→«سابقهٔ پرونده» (#5): a case file has a سابقه, not a تاریخچه. No banned marketing lexicon found in slide copy (no جامع/یکپارچه/هوشمند/بی‌نظیر) — clean.

## Caption audit + revised fa caption

Current fa caption fails the expansion test: paragraph 1 re-narrates slide 2 near-verbatim, paragraph 2 repeats slides 4/7, only the Morvariz sentence is new. «مشکل این است که» is staging phrasing; «به‌اضافهٔ ثبت برگشت» repeats flaw #4; closing swipe instruction («اسلایدها را ورق بزن») wastes the single action slot. Hashtags (3, topical) and no-emoji pass; disclaimer is correctly separate in the draft.

**Revised caption (use verbatim, append existing hashtags `#Morvariz #اتاق_پرونده #ارسال_و_تحویل`):**

> کلینیک زنگ زده: «بسته نرسیده.» لابراتوار می‌گوید تحویل داده. روی پرونده فقط یک جمله است: «فرستادیم.» نه روش ارسال هست، نه کد رهگیری، نه نام تحویل‌گیرنده، نه ساعت دریافت؛ برای همین هیچ‌کدام نمی‌توانند حرفشان را ثابت کنند، هرچند هیچ‌کدام هم دروغ نمی‌گویند.
>
> اگر سامانه‌ای در کار نیست، دست‌کم همان چهار فیلد را روی برچسب بنویسید: روش ارسال، کد رهگیری، نام و نقش تحویل‌گیرنده، و ساعت تحویل. تحویل یک چرخه است — پیش‌نویس، آماده، در مسیر، تحویل‌شده — همراه با ثبت برگشت یا تحویل ناموفق، و هر مرحله مسئول و زمان خودش را می‌خواهد. آن‌وقت اختلاف از روی پرونده معلوم می‌شود، نه از حافظهٔ پذیرش.
>
> در Morvariz ارسال و تحویل روی همان پرونده‌ای می‌مانند که کار در آن ساخته شده است.
>
> کارت میز اسلاید ۹ را ذخیره کن؛ دفعهٔ بعد که بسته دست پیک رفت، لازم می‌شود.

en/ar/de captions mirror the old structure — re-translate from this revised fa (do not patch strings individually). Draft alt for slide 3 is also incomplete (omits all rows): expand to «سند ۱ — محموله رفته؛ ردّش روی پرونده نیست. روش ارسال: پیک، ثبت نشده؛ کد رهگیری: خالی؛ تحویل‌گیرنده: «یک نفر»؛ زمان تحویل: ثبت نشده، فقط حدس تلفنی.»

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
