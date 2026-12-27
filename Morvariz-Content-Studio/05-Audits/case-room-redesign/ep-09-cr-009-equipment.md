# Audit — CASE ROOM CR-009 «دستگاهی که خوابید» (Vol 2 deep teal)

- **Episode data:** `case-room-data-extra.cjs` → `cr-009-equipment` (lines 6–131; دفتر دوم · پروندهٔ ۰۰۹, motif `machine`)
- **Draft:** `tools/social-studio/content/drafts/2026-12-28-case-room-009-equipment.json` (`2026-12-28-case-room-009-equipment`, fa caption + en/ar/de mirrors, scheduled 2026-12-28T18:00+03:30)
- **Renders inspected:** `01.jpg … 10.jpg` (1080×1350), full size
- **Renderer skimmed:** `compose-case-room.cjs` (`frame`, `coverSlide`, `sceneSlide`, `evidenceSlide`, `compareSlide`, `rootSlide`, `costSlide`, `ruleSlide`, `morvarizSlide`, `benchSlide`, `closingSlide`, `machine` motif, VOLUMES injection) + `case-room-zine-style.cjs`
- **Rules applied:** `.agents/skills/anti-slop-instagram/SKILL.md` + `references/anti-slop-playbook.md`
- **Rendered accent:** Vol 2 deep teal `#0E6B63` (fg `#FBF3E4`) — correct in renders via `VOLUMES[Math.floor(epIndex/6)]` (compose-case-room.cjs:878-887). ⚠️ Data field `accent: '#E4491F'` (data-extra:13) is **dead** when `_vol` is injected; do not "fix" color by editing `accent`.

## Overall verdict

**HOLD — one redesign pass, then publish. Concept B+, execution C.** The failure is specific and true (08:10 calibration error, nobody can say last service date or which jobs queue on that machine — a detail only this workflow knows), the bench card (slide 9) is a genuine save artifact, synthetic labelling is honest on every footer, and there are no fabricated metrics or clinical claims. What reads as AI slop is the *system*: content pinned to top/bottom edges with dead centres on 7 of 10 slides (`margin-top:auto` everywhere), a wrong noun on the product slide («کارگاه‌های وابسته» = dependent *workshops*, not dependent jobs), the comparison's error-pink painted on the *good* column, a clipped cover stamp, a colliding ledger row («تولیددستگاه»), single-word orphan lines at poster size («کن.», «شوند.», «باشد.»), teal-on-ink at 2.87:1 on the two dark slides, and two generic motifs that lie (a house glyph inside the "milling machine", a wall clock reading ≈7:20 next to a giant ۰۸:۱۰). All fixes below are renderer/data-string level; no concept change needed.

**AI-tell severity** (0 = none, 1 = low, 2 = medium, 3 = template-obvious):

| Slide | Beat | Sev. | Headline tell |
|---|---|---|---|
| 01 | Cover | 2 | Clipped cover stamp, dead centre, generic microwave-like machine with house glyph |
| 02 | Cold open | 2 | Prop clock ≈7:20 ≠ ۰۸:۱۰, Lalezar ۸ reads as ∧, bottom-pinned dialogue strips |
| 03 | Evidence A | 2 | Tape floats detached above sheet, step dots mislabel expired calibration as "done" |
| 04 | Comparison | 3 | Error-pink on the good column, clipped ghost words, canonical VS grid, half-empty panels |
| 05 | Cause map | 2 | 4 identical node squares in a perfect row, ~40% void, orphan «شوند.» |
| 06 | Cost poster | 1→2 | «فقط یک ماشین نیست» staging copy, teal word 2.87:1 on ink, bottom-half void |
| 07 | Rule | 2 | 2×2 identical grid, orphan «کن.» at 106px, «باشد.»/«بخورند.» widows |
| 08 | Morvariz record | 2 | «کارگاه‌های وابسته» wrong noun, «تولیددستگاه» collision, `RECORD` ghost, void |
| 09 | Bench card | 1 | Decorative barcode + punch dots + hard-coded first-box tick — best save slide |
| 10 | Closing | 2 | `CASE ROOM` ghost clipped at right edge, next-episode teal 2.87:1 on ink, void |

Systemic tells across the episode: identical masthead/footer rails on all 10 slides (acceptable folio, but footer 16px is unreadable on phone and ink-60% muted ink on teal scenes computes to **1.98:1** — s2/s9 footers visibly sink into the teal); smooth-vector sameness (machine outline, clock, barcode, perfect halftone 3×3 dot grid on the cover); perfect alignment everywhere (rotations of ±1–2° are invisible at phone size); the same shutdown metaphor hammered four times (خوابید → می‌خواباند → خط خوابید → خاموش می‌کند); terminology drift for one concept — وابسته / متأثر / پشتش / کارگاه‌های وابسته (see replacements).

**Type/a11y baseline (measured from zine CSS):** Lalezar display + Shabnam body render cleanly — ZWNJ joins correct everywhere observed (می‌شود، نمی‌شود، وابسته‌اش، ثبت‌شده، عقب‌افتاده، دیدن‌اند، بی‌کار), Persian digits correct including RTL page numbers («۱۰ / ۱» reads 1/10 right-to-left — correct, do not "fix"), Latin codes isolated without bidi scramble (CR-009, EX-01). Failures are *size*, *contrast on dark*, and *line breaks*, not shaping: rail-bottom 16px, case-tag 19px, art-index 15px, art-cap 16px, cover-stamp 18px, mv time 19px, mv pill 17px, rnode number 17px, key labels 19–20px — all below the house body floor (≥22px at 1080 ≈ 7.9px on a 390px phone; 16px ≈ 5.8px). Computed from hex (WCAG luminance): ink `#171512` on newsprint ≈15.4:1, cream `#FBF3E4` on teal ≈5.8:1, teal on paper `#FBF5EA` ≈5.9:1, muted greys `#645B4F/#5C5448/#4F473D` on paper ≈6.1–7.7:1 (all pass — smallness is the failure); **teal `#0E6B63` on ink ≈2.87:1 (fail even large)**; footer muted (ink at 60% over teal) ≈1.98:1 (fail). Lalezar-specific: ی-dots at 232px (s6) detach into floating diamonds; ۸ at 214px (s2) reads as ∧/A; the kasra in «دستگاهِ»/«کارِ» renders as a stray tick under the descender — remove ezafe diacritics in Lalezar strings (replacements #15, #10).

---

## Slide-by-slide findings

### 01 — Cover · sev 2
Works: Lalezar «دستگاهی که خوابید» (132px, one line) thumbnail-legible; teal hook bar (cream on teal 5.8:1) is the specific claim.
Fails: (a) **Cover stamp clipped** — `.cover-stamp{bottom:-14px}` (zine-style:77) inside `.cover-facts` collides with `.z-cover .content{overflow:hidden}` (zine-style:60); the black pill «پروندهٔ ۰۰۹ · دفتر دوم» is cut mid-glyph by the footer rail. (b) Hook widow: «روی آن منتظرند.» alone on line 2. (c) ~30% dead centre between hook and bottom cluster (`.cover-bottom{margin-top:auto}`, compose:94). (d) Machine motif reads as a microwave/oven at thumbnail: rounded rectangle + screen + clock badge + **house glyph** (compose:440 `M248 438 L300 412 L352 438…`) + diagonal slash/tag — no spindle, no blank, nothing milling-specific on a calibration episode. (e) Pale teal semicircle behind the fact sheet is the top of the 340px ghost «۰۰۹» at opacity .13 (zine-style:66) — an unexplained mint blob. (f) Fact rows 20px, art-cap 16px, art-index 15px — all sub-floor; art-cap is disclosure microcopy.
Fixes: `.cover-stamp{bottom:-14px→12px}` + `.cover-facts{padding-bottom:4px→30px}`; `.fact-sheet .row{font-size:20→23px; padding:7→10px}`, `.fhead{30→34px}`; `.art-cap{16→20px}` and template string → «سند مصور · دادهٔ نمایشی · ورق بزن»; `.art-index{15→18px}`; `.cover-hook{max-width:790→900px}` (zine-style:65) with replacement #1; `.cover-art{392→440px}`; delete `.cover-ghost` (or opacity .13→.07, bottom 38→190px); machine motif: delete house glyph + clock circle + slash/tag (compose:437-442), draw milling specifics instead — vertical spindle head, round tool holder, blank puck on the bed, three calibration tick-marks; halftone 3×3 dots opacity .5→.35.

### 02 — Cold open · sev 2
Works: full teal poster, lead 30px ink-on-paper excellent; dialogue strips specific (though #3 below).
Fails: (a) **Prop clock lies** — hands are hard-coded `rotate(118deg)` / `rotate(205deg)` for every episode (compose:119-120); rendered ≈7:20 next to a giant «۰۸:۱۰». (b) Lalezar time glyphs: ۰→o, ۸→∧, ۱→slab — at thumbnail «۰۸:۱۰» reads as «oΛ:1o» / easily misread as 10:80. Digit *order* is correct in the render (bidi keeps digits LTR); the glyph shapes are the problem. (c) Bottom ~35% void: `.scene-lines{margin-top:auto}` (compose:123) pins strips to the footer, lead floats top. (d) Lead break strands «منتظر»/«همین دستگاه‌اند» across lines 2–3. (e) Footer on teal at 1.98:1 (see baseline).
Fixes: compute clock angles from `ep.scene.time` in `sceneSlide` (hour angle `(h%12+m/60)*30` = **245°**, minute `m*6` = **60°** for 08:10) instead of hard-coded CSS rotations — or delete `.scene-clock` (deletion test: the giant time already states it); `.scene-time` → Shabnam 700 at 140px (unambiguous Persian digits) or keep Lalezar only if the ∧-۸ is accepted series-wide; `.z-scene .scene{justify-content:space-between}` + `.scene-lines{margin-top:auto→0}`; `.scene-lead{font-size:30→32px}` (zine-style:88); `.qstrip .who{font-size:20→22px}` (zine-style:93).

### 03 — Evidence A · sev 2
Works: equipment card is a real artifact; honest «کارت تجهیزات نمایشی»; note boxes asymmetric and concrete.
Fails: (a) **Tape floats detached** — `.tape` elements are positioned in `.ev-wrap` at `top:52px/66px` (compose:725-726) while the sheet is vertically centred by `.ev-wrap{flex:1;align-items:center}` (compose:134); both beige rectangles hover ~170px above the sheet edge, attached to nothing. (b) Step semantics lie: `evidenceVisual` paints steps 0–1 as `.done` (filled black) — «فعال» and «کالیبراسیون گذشته» get identical filled dots, so an expired calibration reads as a completed good step; only «خارج از سرویس» is red-outline. (c) Subtitle 20px `#645B4F` and step labels 19px — sub-floor (contrast passes ≈6.1:1, size fails). (d) Row label «کارهای متأثر» drifts from وابسته used everywhere else.
Fixes: move tapes inside `.ev-sheet` (it is `position:relative` via `.sheet`): `top:-16px; right:70px` / `left:70px`, keep rotations; steps become data-driven states for this episode — فعال=done (filled ink), کالیبراسیون=expired (red outline `#B43A1A`, bg `#F7D8CD`, label `#9E2A0E`), خارج از سرویس=current (existing `.missing`), بازگشت=todo (hollow); `.esub{font-size:20→22px; color:#645B4F→#4F473D}` (zine-style:105); `.ev-rows .r{font-size:23→25px; padding:8→11px}` (zine-style:109); `.ship-step{font-size:19→20px}` (zine-style:116) and allow 2-line labels (replacement #4).

### 04 — Comparison · sev 3 (worst slide)
Works: content is true; verdict band strong; cream-on-teal verdict 5.8:1.
Fails: (a) **Error-pink on the good column** — rows with `bad:true` are styled `.cmp-col.right .cmp-row.bad{background:#F7D3C4}` (zine-style:129-130), but in RTL the `.right` DOM column (کارت زندهٔ تجهیزات, `rightTitle`) renders on the *left*, so the living-card values («فعال / خارج از سرویس», «با تاریخ ثبت‌شده», «از صف قابل دیدن») get the alarm wash + red text while the bad paper values stay neutral. Contrast itself passes (#9E2A0E on #F7D3C4 ≈5.4:1); the *meaning* is inverted. (b) Row 4 (`مسئول بازگشت`: نامعلوم vs مشخص) has `bad:false` (data-extra:57) for no stated reason — highlight logic is inconsistent either way. (c) Both panels ~45% empty below the 4 rows (grid stretches to full height, rows don't). (d) Ghost words clipped mid-glyph at panel bottoms («روی پرونده» / «پراکنده» at 190px cannot fit a ~412px column, compose:190 `overflow:hidden`). (e) Verdict grammar: «دستگاه خواب، کارهای پشتش را هم می‌خواباند» — «دستگاه خواب» is a noun phrase fragment; agreement also off. (f) Canonical equal VS columns + `≠` badge (series template, severity contribution).
Fixes: selector → `.cmp-col.left .cmp-row.bad` (paper notebook column, rendered right) keeping `#F7D3C4`/`#9E2A0E`; data `rows[3].bad:false→true` so all four paper-bad rows wash; **delete `.cmp-ghost`** (zine-style:133 — carries no content, deletion test); `.cmp-row{flex:1; align-items:center; padding:18px 0}` so rows distribute through the stretched columns instead of bunching at top; `.cmp-head h3{font-size:43→46px}` (zine-style:125); `.cmp-row .k{font-size:19→21px}` (zine-style:127); `.cmp-mid .neq{transform:rotate(-8deg)}` to break the perfect badge.

### 05 — Cause map · sev 2
Works: broken-node beat is a real diagram; RTL arrow flow (۰۱ right → ۰۴ left) correct; broken node in teal with cream text ≈5.8:1 passes.
Fails: (a) **~40% void** between statement and map — `.root-map{margin-top:auto}` (compose:216) dumps the whole map+verdict at the bottom. (b) 4 identical squares in a perfect row = SaaS feature-row skeleton; ±1° node rotations (zine-style:141-142) are invisible on phone. (c) Orphan verdict: «شوند.» alone on line 2 at 62px. (d) Numbers 17px, subs 20px — sub-floor (contrast #5C5448-on-paper ≈6.9:1 passes). (e) The ✕ connector sits exactly on the node02/node03 border seam and reads as a printing error at thumbnail.
Fixes: `.root-map{margin-top:auto→0}` + `.z-root .root{justify-content:space-between}` (compose:214 `.root{height:100%;display:flex;column}`) so statement/map/verdict share the height in two breaths instead of one hole; `.root-statement{font-size:64→72px; line-height:1.35→1.3}` (zine-style:139); `.rnode{min-height:206→252px}` (zine-style:140); `.rnode .l{38→42px}`, `.rnode .s{font-size:20→22px}`, `.rnode .n{font-size:17→20px}` (zine-style:143-145); rotations ±1°→±2° alternating + broken node `transform:scale(1.04)`; `.break-band{padding:10px 18px→16px 22px}`, `.bt{font-size:24→26px}` (zine-style:150-152); `.root-verdict{font-size:62→58px}` with forced break (replacement #11).

### 06 — Cost poster · sev 2
Works: dark poster structure is right; lead/impacts legible at 31/25px cream-on-ink (≈15.6:1).
Fails: (a) **Copy is textbook staging**: «یک دستگاه خاموش فقط یک ماشین نیست؛» is the playbook's banned "not just X" shape, and swaps دستگاه→ماشین for no reason. (b) «خط خوابید» at 232px (inline cap overrides zine 236px) in teal on ink = **2.87:1 — fails even large-text AA**; the detached ی-dots float like decoration. (c) Bottom ~38% void (`.cost-note{margin-top:auto}`, compose:242); the base halftone texture that would fill it is switched off globally (zine-style:55 `.halftone{display:none}`). (d) Impact 1 «تکنسین از کار بی‌کار شد» — accidental کار…بی‌کار wordplay; impact 3 «دنبال جواب تلفنی ماند» is unidiomatic. (e) Note is a generic `=` formula slogan duplicating the lead.
Fixes: replacements #12–#15; word → cream with teal offset: `.cost-word{color:#F4EDDF; text-shadow:5px 5px 0 #0E6B63}` (15.6:1, brand retained as shadow); `.z-cost .halftone{display:block; opacity:.28; width:620px; height:300px; bottom:120px}` (markup exists, compose:800); `.cost-note{margin-top:auto→44px}` (.z-cost .cost-note, zine-style:165) + `.cost-grid{margin-top:8→56px}`; `.imp{font-size:25→28px; padding:10→16px}` and `.imp .dot{display:none}` (zine-style:163-164 — dashed ledger rules alone); `.cost-lead{font-size:31→34px}` (zine-style:161).

### 07 — Rule · sev 2
Works: four points are the operating rule, each concrete; the slide earns its save footer.
Fails: (a) **Orphan «کن.»** alone at 106px on line 3 of the statement — worst line break in the set (`.rule-statement` 106px/lh1.24, zine-style:170). (b) Point widows: «باشد.» alone (pt1), «بخورند.» alone (pt3). (c) 2×2 identical grid with perfect rules/numbers — template anatomy, rotations absent. (d) ~28% void mid-slide (`.rule-points{margin-top:auto}`, zine-style:171). (e) Template footer «این اسلاید را نگه دار» (compose:817) — unnatural imperative; Instagram verb is «ذخیره کن». (f) Kasra tick in «دستگاهِ» at display size.
Fixes: replacement #15 (shortened statement, no kasra) + `.rule-statement{font-size:106→96px}`; `.rule-points{margin-top:auto→0; gap:14px 28px→30px 36px}` + `.z-rule .rule{justify-content:space-between}`; `.rule-point .pt{font-size:45→48px}`, `.pd{font-size:23→25px}` (zine-style:174-175); `.rule-point:nth-child(odd){transform:rotate(-.6deg)}` / `:nth-child(even){rotate(.6deg)}`; template footer → «این اسلاید را ذخیره کن» (all episodes, compose:817).

### 08 — Morvariz record · sev 2
Works: timestamped ledger (08:10→08:20) is the product beat; rows specific.
Fails: (a) **Wrong noun, meaning-changing**: «وضعیت دستگاه، کالیبراسیون و **کارگاه‌های** وابسته» (data-extra:93, repeated in caption + draft alt) — کارگاه = workshop; the dependent things are **کارهای** وابسته (jobs/cases). EN/DE mirrors say "workcells/Arbeitszellen" correctly; the fa mistranslated its own source term. (b) **Row collision**: `.mv-row{grid-template-columns:92px 26px 126px 1fr 88px; gap:0}` (zine-style:187) — «مسئول تولید» at 22px bold overflows its 126px cell into the text cell, rendering «تولیددستگاه» as one merged word. (c) Row 4 text «درخواست و مسئول پیگیری ثبت شد» is garbled (request *and* track-owner "was registered"). (d) Statement orphan risk: current string breaks «باشد.» onto its own line at 60px. (e) `RECORD` ghost (190px, bottom:320px, zine-style:183) crowds the left edge and carries nothing. (f) Times 19px / pills 17px sub-floor (contrast passes: teal-on-paper 5.9:1, cream-on-teal 5.8:1). (g) Footer staging: «نه فقط روی درب اتاق» argues with nobody and invents the door-sign contrast.
Fixes: replacements #19–#21; `.mv-row{grid-template-columns:92px 26px 126px 1fr 88px→84px 24px 172px 1fr 84px; gap:0→14px}` + `.mv-row .who{font-size:22→21px}` (zine-style:190) — 172px fits «مسئول تولید» at 21px bold; delete `.mv-ghost` (zine-style:183); `.mv-ledger{margin-top:auto→0}` (compose:268) + `.z-mv .mv{justify-content:space-between}` (compose:260) to kill the ~42% centre void, `.mv-row{padding:13px 18px→18px}`; `.mv-row .t{font-size:19→22px}` (zine-style:188); `.mv-row .pill{font-size:17→19px}` (zine-style:192); `.mv-statement{font-size:60→58px; line-height:1.42→1.35}` (zine-style:184) with replacement #19 — verify last line lands ≥3 words, adjust to 56px if it strands «باشد.».

### 09 — Bench card · sev 1 (keep, minor trim)
Works: the save artifact — 64px title / 28px items ink-on-paper, rotated taped card, best legibility in the episode. Tape actually overlaps the card top edge in the render (compose:295) — the one attached tape in the set.
Fails: (a) **Decorative barcode** — repeating-linear-gradient slab (zine-style:208) carries no code, no number, pure filler; deletion test loses nothing. (b) **First box pre-ticked by CSS** — `.bench-item:first-child .box:after` (zine-style:205) hard-codes a ✓ on item 1 for every episode; here it falsely implies item 1 is already verified while the card's job is "check these before relying on the machine". (c) Three teal punch dots (zine-style:200) = binder-hole generic. (d) The intended save label «CUT HERE · SAVE THIS CARD · CR-009» (`.bench-side`, 16px, opacity .75, positioned `right:-34px` rotated −90°, compose:281) **does not appear in the render** — it sits off the wrap edge under `.slide{overflow:hidden}`; the card itself never says «ذخیره کن» in Persian.
Fixes: delete `.bench-punch` dots and the `:first-child .box:after` tick rule (all four boxes empty = checklist to use); replace the barcode div with the save instruction — template (`benchSlide`, compose:848): `<div class="bar">` → `<span class="bar-text">این کارت را ذخیره کن</span>` styled Shabnam 700, 24px, teal on paper (5.9:1); delete `.bench-side` entirely (the Persian save line replaces it) or, if series continuity requires the English side label, reposition to `right:14px; top:18px; transform:none; font-size:18px; opacity:.9` inside the wrap.

### 10 — Closing · sev 2
Works: quote cream-on-ink (≈15.6:1) poster-strong; CTA names specific roles («مسئول تولید و تکنسین ارشد») — the clearest share trigger in the episode.
Fails: (a) **Next-episode line fails contrast**: «پروندهٔ بعدی: قیمت را بعد از کار گفتیم» in teal on ink = 2.87:1 at 39px (zine-style:221) — verified next-episode title is correct (CR-010, data-extra:134ff), but it is barely readable on phone. (b) `CASE ROOM` ghost at 236px is wider than the slide (~9 glyphs × 0.62em ≈ 1300px > 1080) — final «M» clipped at the right edge, first «C» grazing the left. (c) ~45% void between CTA and pinned bottom block (`.close-bottom{margin-top:auto}`, compose:302). (d) Quote metaphor repeats s6/s4 shutdown-poster line a fourth time; acceptable as a closer only because the CTA adds a new beat.
Fixes: `.close-next b{color:#0E6B63→#3BB8A6}` (7.5:1 on ink, keeps teal hierarchy under the cream quote) (zine-style:221); `.close-ghost{font-size:236→164px; bottom:78→430px; left:-18→10px; opacity:.42→.30}` (zine-style:215) — fits ≤1000px and fills the mid-void behind the CTA zone instead of clipping at the brand block; `.close-quote{font-size:92→100px}` (zine-style:216); `.close-cta{font-size:28→31px}` (zine-style:218); keep `.close-bottom` pinned (poster anchor).

Episode-wide microtype floors (series-level, apply once in zine CSS): `.rail-bottom{font-size:16→19px}` (zine-style:48), `.case-tag{19→21px}` (:45), `.rail-bottom .pg{18→20px}`, `.rule-foot{19→21px}` (:176), `.bench-foot span{19→21px}` (:209), `.close-next span{18→20px}` (:220). Footer muted on teal scenes (`--zmuted:rgba(26,23,19,.6)` over `--acc`): raise to cream-based `rgba(251,243,228,.85)` for `.z-scene`/`.z-bench` rails (zine-style:22,25) — current ink-60% blend computes 1.98:1.

---

## Exact Persian text replacements (old → new)

| # | Where | Old → New |
|---|---|---|
| 1 | s1 `coverHook` | «دستگاه خاموش شد؛ نه کسی خبر داشت، نه معلوم بود کدام کارها روی آن منتظرند.» → «دستگاه خاموش شد؛ نه کسی خبردار شد و نه معلوم بود کدام کارها منتظرش‌اند.» (with `.cover-hook{max-width:900px}`) |
| 2 | s2 `scene.lead` | «میلینگ روشن می‌شود، خطای کالیبراسیون می‌دهد و خاموش می‌شود. مسئول تولید می‌پرسد آخرین سرویس کِی بوده و کدام سفارش‌ها منتظر همین دستگاه‌اند؛ جواب بین دو نفر پخش است.» → «میلینگ صبح روشن نمی‌شود؛ خطای کالیبراسیون می‌دهد و خاموش می‌شود. مسئول تولید می‌پرسد آخرین سرویس کِی بوده و کدام سفارش‌ها منتظر همین دستگاه‌اند؛ جواب بین دو نفر تقسیم است و کاملش را هیچ‌کس ندارد.» |
| 3 | s2 line 3 | «چه کارهایی الان روی این دستگاه بودند؟» → «کدام کارها روی این دستگاه در صف بودند؟» (fixes الان+بودند tense clash) |
| 4 | s3 step 2 | «کالیبراسیون گذشته» → «مهلت کالیبراسیون گذشته» (allow 2-line step label) |
| 5 | s3 row 4 | k «کارهای متأثر» → «کارهای وابسته» · v «در صف ثبت نشده» → «مشخص نیست کدام کارها وابسته‌اند» |
| 6 | s3 note 2 | «کارهای وابسته باید همان‌جا معلوم باشند» → «کارهای وابسته باید کنار وضعیتش معلوم باشند» |
| 7 | s4 rows | b1 «فعال / خارج از سرویس» → «فعال یا خارج از سرویس» · a2 «در ذهن مسئول» → «در ذهن مسئول تولید» · a3 «با تماس پیدا می‌شوند» → «پذیرش با تماس پیداشان می‌کند» · b3 «از صف قابل دیدن» → «روی صف دیده می‌شوند» |
| 8 | s4 `compare.verdict` | «دستگاه خواب، کارهای پشتش را هم می‌خواباند» → «دستگاه که می‌خوابد، کارهای پشتش هم می‌خوابند» |
| 9 | s4 `compare.note` | «توقف یک دستگاه وقتی گران می‌شود که ندانی کدام کارها منتظرش هستند.» → «وقتی دستگاهی می‌خوابد، تازه معلوم می‌شود کدام کارها منتظرش بوده‌اند.» |
| 10 | s5 `root.verdict` | «دستگاه و کارِ وابسته باید در یک تصویر دیده شوند.» → «دستگاه و کارهای وابسته باید / در یک نگاه دیده شوند.» (forced break; drops kasra + «یک تصویر» English calque) |
| 11 | s5 `root.statement` | keep words; add comma: «خاموشی دستگاه وقتی بحران شد که کارهای وابسته به آن، جایی ثبت نشده بودند.» |
| 12 | s6 `cost.lead` | «یک دستگاه خاموش فقط یک ماشین نیست؛ صف کارهای پشت آن هم روی زمین می‌ماند.» → «دستگاه که خاموش می‌شود، صف کارهای پشتش هم روی زمین می‌ماند.» |
| 13 | s6 impact 1 | «تکنسین از کار بی‌کار شد» → «تکنسین بی‌کار ماند» |
| 14 | s6 impact 3 | «پذیرش دنبال جواب تلفنی ماند» → «پذیرش برای هر جواب تماس گرفت» |
| 15 | s6 `cost.note` · s7 `rule.statement` | note «توقف دستگاه = توقف جریان کار» → «یک دستگاه خوابید؛ کل صف خوابید» · statement «دستگاهِ خارج از سرویس را با کارهای وابسته‌اش ثبت کن.» → «دستگاه خارج از سرویس را با کارهایش ثبت کن.» (drops kasra; 43 chars breaks as ثبت کن. on line 3 with its verb) |
| 16 | s7 points 2–4 | pt2 «آخرین سرویس و کالیبراسیون با تاریخ ثبت شود.» → «تاریخ آخرین سرویس و کالیبراسیون ثبت شود.» · pt3 «کارهایی که منتظر این دستگاه‌اند روی صف علامت بخورند.» → «کارهایی که منتظر این دستگاه‌اند، روی صف مشخص شوند.» · pt4 «مسئول و زمان تقریبی بازگشت به خط مشخص باشد.» → «مسئول برگشتن دستگاه به کار و زمان تقریبی‌اش مشخص باشد.» |
| 17 | s8 `morvariz.statement` | «وضعیت دستگاه، کالیبراسیون و کارگاه‌های وابسته کنار هم می‌مانند تا توقف قابل پیگیری باشد.» → «وضعیت دستگاه، تاریخ کالیبراسیون و کارهای وابسته کنار هم ثبت می‌شود تا توقفش قابل پیگیری باشد.» |
| 18 | s8 row 4 text | «درخواست و مسئول پیگیری ثبت شد» → «درخواست سرویس ثبت و مسئول پیگیری مشخص شد» |
| 19 | s8 `morvariz.footer` | «توقف دستگاه هم روی پرونده دیده می‌شود، نه فقط روی درب اتاق.» → «توقف دستگاه و کارهای معطلش روی پرونده معلوم‌اند.» |
| 20 | s9 `bench.title` | «قبل از اتکا به یک دستگاه، این چهار خط را چک کن.» → «قبل از تکیه به یک دستگاه، این چهار خط را چک کن.» (register: bench language, not formal loanword) |
| 21 | template `ruleSlide` footer (all episodes) | «این اسلاید را نگه دار» → «این اسلاید را ذخیره کن» |

Notes: #2 cuts the triple «می‌شود» staccato and the unidiomatic «پخش است». #12 removes the banned not-just staging and the دستگاه/ماشین synonym swap. #17 is the load-bearing fix — کارگاه‌های would tell every lab reader "dependent workshops"; EN/DE "workcells" is correct English/German, the fa noun is simply wrong. No banned marketing lexicon found in slide copy (no جامع/یکپارچه/هوشمند/بی‌نظیر/راهکار) — clean. ZWNJ discipline in the data strings is otherwise correct throughout (می‌شود، وابسته‌اش، ثبت‌شده، عقب‌افتاده، دیدن‌اند).

## Caption audit + revised fa caption

Current fa caption fails the expansion test: paragraph 1 re-narrates slide 2 near-verbatim («پخش» already fixed on-slide), paragraph 2 repeats the s6 not-just staging («فقط یک ماشین از کار نمی‌افتد») and the s5 «روی یک تصویر» calque, paragraph 3 repeats the **کارگاه‌های وابسته** error and the «بازگشت به خط» calque, and the closing line mislocates the save artifact («کارت میز آخر» — the bench card is slide 9 of 10, not the last slide). The nine-slide checklist (the caption's actual added value per SKILL.md §4) never appears. Passes: 3 topical hashtags, no emoji, no markdown headers, synthetic-data disclaimer correctly separate in the draft (and on every slide footer). Draft alt for slide 8 repeats the کارگاه error; slide 3 alt is one terse phrase against full-sentence alts elsewhere — expand s3 alt to «سند ۱ — دستگاه از خط خارج شد؛ کارت تجهیزات نمایشی: میلینگ واحد ۱ (نمونه)، وضعیت خارج از سرویس، مهلت کالیبراسیون گذشته، کارهای وابسته مشخص نیست.» and repoint s8 alt to replacement #17's wording.

**Revised caption (use verbatim, append existing hashtags `#Morvariz #اتاق_پرونده #تجهیزات_لابراتوار`):**

> میلینگ صبح روشن نمی‌شود؛ خطای کالیبراسیون می‌دهد و خاموش می‌شود. مسئول تولید می‌پرسد آخرین سرویس کِی بوده و کدام سفارش‌ها منتظر همین دستگاه‌اند. تاریخ سرویس روی برچسب دستگاه است و کارهای وابسته در ذهن پذیرش مانده‌اند.
>
> دستگاه که از کار می‌افتد، صف کارهای پشتش هم می‌ایستد. اگر وضعیت دستگاه، تاریخ کالیبراسیون و کارهای وابسته جایی کنار هم ثبت نشده باشند، توقف به تماس‌های پی‌درپی تبدیل می‌شود و هیچ‌کس نمی‌داند اول باید سراغ کدام کار رفت.
>
> در Morvariz وضعیت دستگاه، تاریخ کالیبراسیون و کارهای وابسته کنار هم دیده می‌شوند؛ معلوم است چه چیزی متوقف شده و چه کسی مسئول برگرداندنش به کار است.
>
> قبل از شروع کار روی هر دستگاه این چهار خط را چک کن: وضعیت دستگاه، تاریخ آخرین سرویس و کالیبراسیون، کارهای وابسته، و مسئول برگشتن آن به کار. کارت میز اسلاید ۹ را ذخیره کن.

en/ar/de captions mirror the old flawed structure — re-translate from this revised fa rather than patching strings individually.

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
