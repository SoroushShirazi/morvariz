# EP-13 — CR-013 «تکنسین جدید، پروندهٔ قدیمی» — obsessive anti-AI-slop redesign audit

- **Episode:** CR-013 (`cr-013-newtech`), Vol 3 ochre `#C8891B`, motif `notes`, genre «دانش و تاریخچهٔ پرونده»
- **Slides audited:** all 10 JPGs in `Morvariz-Content-Studio/03-Processed-Assets/posts/fa/case-room/cr-013-newtech/01.jpg` … `10.jpg` (1080×1350), read individually at full size
- **Data:** `case-room-data-extra.cjs` CR-013 entry (lines 508–631); **draft:** `tools/social-studio/content/drafts/2026-12-29-case-room-013-newtech.json`
- **Renderer skim:** `compose-case-room.cjs` + `case-room-zine-style.cjs` (zine override layer: Lalezar display 400, Shabnam 400/500/700, `--acc` per volume)
- **Skill bar:** `.agents/skills/anti-slop-instagram/SKILL.md` + `references/anti-slop-playbook.md` (C1–C7, five structural tests, visual V-rules, Persian notes §6)
- **Scope compliance:** shared renderer/data/draft/calendar/images were read only. This file is the sole write. No git commit/push, no secrets touched.

Severity scale: **0** clean · **1** low (visible polish issue) · **2** medium (slop-detectable template behaviour) · **3** high (broken layout / obvious generated template).

---

## Overall verdict — DO NOT PUBLISH AS-IS · redesign round required (overall slop 2/3)

The *idea* passes the anti-slop tests: one sentence («پرونده باید بدون صاحب قبلی‌اش هم خوانده شود»), a concrete audience moment (09:00, new technician, half-finished case on the bench), real workflow nouns (تاریخچه، تصمیم، فایل، قدم بعدی), zero fabricated metrics/clinical claims, demo data labelled on every footer. That is exactly the C4/C7 material the playbook wants.

The *execution* fails the contact-sheet test in under two seconds. Nine of ten slides are the same cream sheet, same hard shadow, same ±1–2° rotation, same tape rectangle, same rail top/bottom — and on slides 1, 2, 3, 5, 6, 7, 8 the content is pinned to opposite corners leaving a 35–50% empty desert in the middle. That void is the single most AI-template tell in this episode: it looks like a CSS `margin-top:auto` skeleton (`scene-lines`, `root-map`, `rule-points`, `mv-ledger`, `cost-note`) was never art-directed per slide. Add ochre-on-cream text below contrast (≈2.8:1), 16–20px micro-copy that is 6–7px on a phone, three orphan line-breaks (`شود.` / `است.` / `باشد.`), a vermilion leftover pink on slide 4, and the rule sentence repeated verbatim three times (slides 4, 5, 7), and a dental-lab audience scrolling will read "generated template" before they read the (good) rule.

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
- **Pairing is correct** per SKILL §3: Lalezar for display (cover 132px, cost word auto-fit, rule 106px), Shabnam for body. No Estedad/Vazirmatn leakage in the zine layer (`case-room-zine-style.cjs:16,28–37`). Keep it.
- **Lalezar hamze/dots at display sizes are legible** (`شروع` slide 6 three diamonds, `پروندهٔ` cover). Below ~45px Lalezar the `ٔ` on `پروندهٔ/قبلی‌اش` and `ؤ` clusters start to merge — do not set any Lalezar line under 38px (root node labels at 38px are the floor, and slide 5 node 02 already wraps because of it).
- **ZWNJ in source strings is correct throughout** (`نیمه‌کاره، قبلی‌اش، نمی‌داند، می‌ماند، می‌شود` all carry U+200C in the data file) and Shabnam renders it as a visible half-space — verified slides 2, 8, 9. No text fix needed for joins; the failures are *line-break* orphans, not join failures.
- **Digits are consistent Persian** (`۰۱۳` mast, `۰۹:۰۰`, footer `۱۰/۲` via `fa()` in `compose-case-room.cjs:25,581`) except slide 1 art-index `CR-013 / 10 EXHIBITS` (Latin `10` + English) sitting 200px from the Persian `۱۰ اسلاید · ۱۰ شاهد` in the fact sheet on the same cover. Unify or delete (see slide 1).
- **Phone sizes fail the ≥22px floor** (SKILL §3: body ≥22–30px at 1080 ≈ 8px+ on a 390px phone). Below-floor text in this episode: rail-bottom 16px, art-cap 16px, mv pill 17px, root `.n` 17px, cmp `.k` 19px, mv `.t` 19px, fact rows 20px, ev subtitle 20px, root `.s` 20px, bench/kicker micro-labels 19–20px. These are all "fine print nobody reads in feed" — either raise to ≥22px or delete the element (deletion test).

### Contrast on ochre (the Vol-3 trap)
Vol 3 sets `--acc-fg:#1B1712` (ink) correctly for fills, but the zine CSS reuses bare `--acc #C8891B` as *text* on cream `#F3EBDD/#FBF5EA` in: eyebrow (S1), qstrip `.who` (S2), root `.n`/`.bl`/verdict (S5), rule `.num` (S7), mv `.t`/kicker (S8), slide-3 stamp is fine (ink on ochre fill). `#C8891B` on cream ≈ **2.8:1** — fails AA for normal text (4.5:1) and fails even large-text AA (3:1) at the margin. Ink on ochre ≈ 7:1 and ochre on black `#171512` ≈ 5.9:1 both pass — so the fix is a text-only dark ochre, never a palette change:

> **Implementable:** add `--acc-text:#9A6508` for Vol 3 (on cream ≈ 5.2:1) and use it wherever ochre is text <60px on paper; keep `#C8891B` only for fills/rules/dots/large display on black. One variable, six selectors (listed per slide below).

### AI tells — template repetition (V/S rules)
1. **Identical skeleton every slide:** rail-top (MORVARIZ × CASE ROOM + پروندهٔ ۰۱۳), rail-bottom (۱۰/۵ · دادهٔ نمایشی · CR-013), cream sheet + `box-shadow:…0 var(--acc)` + `rotate(-1.2°…2°)` + beige tape rect. The rotation range is so narrow it reads as one jittered template, not collage. Playbook §3 warns against replacing one template with "the anti-slop aesthetic (grain + …) as a new default" — this episode is at that edge.
2. **Perfect grids:** slide 4 two equal columns, slide 5 four equal nodes, slide 7 2×2 rule grid (with a lopsided 3rd point), slide 8 ledger table. Zero asymmetric hero moment after the cover; slides 3–5–7–8 share the same "sheet top, content bottom, void middle" anatomy consecutively (S-rule violation).
3. **Generic shapes/icons:** cover `notes` motif = perfect rounded-corner document + two sticky notes (smooth SVG, `feTurbulence scale=5` roughness does not save it — it reads as a stock infographic icon); slide 2 perfect-circle clock; slide 4 `≠` badge + `✕` verdict prefix; slide 6 ochre bullet dots; slide 9 barcode gradient. None of these could only belong to a dental lab (C3 stranger test fails on visuals while copy passes).
4. **Ghost filler fails the deletion test:** `۰۱۳` outline (S1), `کامل/نیمه‌کاره` outlines (S4), `RECORD` (S8), `CASE ROOM` clipped (S10). Deleting any ghost loses zero information — cut or down-weight all four.
5. **Rule-of-three rhythm:** 3 impacts (S6), 3 rule points (S7), 3 dialogue strips (S2), 3 bench punch-holes (S9) — individually fine, collectively the episode marches in threes like every sibling episode will.
6. **Verbatim repetition:** «پرونده باید بدون صاحب قبلی‌اش هم خوانده شود» appears as S4 verdict, S5 verdict (with period), and S7 statement — say it once at full size (S7), make S4/S5 verdicts *different* beats (see per-slide text).

### Copy — naturalness summary
Source Persian is mostly clean, spoken-professional, no banned marketing lexicon (no یکپارچه/هوشمند/بهینه), no fake specificity. Four real defects: (a) «دکترش عوض کرده» (S2) wrong clitic/voice; (b) «همان اشتباه قبلی را دوباره کشف کند» (S2 lead) unnatural collocation; (c) «پرونده» as actor who "saw" a decision (S8 row 2); (d) poetic inflation «فردا مرده است» (S10) + orphan. All have exact replacements below. «تاریخچهٔ پرونده» etc. keep.

---

## Slide-by-slide findings

### Slide 01 — Cover · severity 2
**Works:** Lalezar title 132px ink on `#F3EBDD` reads at thumbnail; hook bar (ink on ochre, 28px Shabnam) is the thumbnail hook — concrete scene + mystery («فقط در ذهن نفر قبلی»). Eyebrow/genre line is correctly placed top-right RTL.

**Findings:**
- Bottom ~45% of the canvas is empty newsprint. `cover-bottom` is pushed by flex; the fact sheet + art sit at the very bottom, ghost `۰۱۳` (340px, `--acc` at 13% opacity) is clipped behind the fact sheet and barely visible — decoration that fails deletion.
- **Cover stamp is clipped off-slide:** `.cover-stamp{bottom:-14px}` + rotated fact sheet pushes «پروندهٔ ۰۱۳ · دفتر سوم» half under the rail-bottom rule. At full size it is genuinely cut. This alone blocks publish.
- `art-cap` «سند مصور · دادهٔ نمایشی» at 16px grey `#6B6254` on beige ≈ 5px on phone, and it collides with the rail-bottom line. `art-index` floats detached above the art (the motif has no visual link to the index pill).
- Hook breaks with a short second line «نفر قبلی زنده بود.» right-aligned alone — acceptable 2-line bar, but the bar's `-1.2°` rotation + hard shadow makes the orphan look accidental.
- Motif `notes` (doc + 2 stickies) is the generic stock icon problem above; at 392px it is also too small to read as "case history" at thumbnail — the cover sells title+hook only, which is fine, but then the motif zone is wasted.
- Fact-sheet rows at 20px (`.fact-sheet .row`) are below floor; «سناریوی نمایشی» (status row) is the legally/ethically load-bearing line and it is one of the smallest texts on the slide.

**Text fixes (old → new):**
- `genre.fa`: «دانش و تاریخچهٔ پرونده» → «تاریخچهٔ پرونده» (eyebrow + fact sheet both use it; «دانش» is abstract corporate padding — deletion test passes)
- `coverHook`: «تکنسین جدید پشت میز نشست؛ پروندهٔ نیمه‌کاره فقط در ذهن نفر قبلی زنده بود.» → «نفر قبلی رفته؛ پروندهٔ نیمه‌کاره فقط در ذهن اوست.» (shorter, balances to 2 even lines, drops flat «پشت میز نشست»)
- Art-index (renderer, `coverSlide`): «CR-013 / 10 EXHIBITS» → delete element (fact sheet already states «۱۰ اسلاید · ۱۰ شاهد» in Persian)

**Design fixes (exact):**
- `.cover .eyebrow{color:var(--acc)}` → `color:#9A6508` (2.8:1 → 5.2:1 on `#F3EBDD`)
- `.cover-bottom{margin-top:auto}` → `margin-top:26px`; `.z-cover .cover{justify-content:flex-start}` — kill the void by pulling art+facts up under the hook bar; do **not** enlarge type to fill it
- `.cover-stamp{bottom:-14px}` → `bottom:12px;left:auto;right:18px` (fully inside fact sheet, no rail collision)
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
- `.scene-clock{border:3px solid var(--acc-fg);width:170px;height:170px}` → `border:5px solid #1A1713;width:150px;height:150px`; hands: set to 09:00 (both hands up/overlap) or remove clock entirely — preferred: **remove** (time already huge beside it; deletion test)
- `.qstrip .who{color:var(--acc);font-size:20px}` → `color:#9A6508;font-size:22px`
- `.qstrip{font-size:27px;padding:13px 20px 11px}` → `font-size:28px;padding:16px 22px 14px`; `nth-child(2){margin-right:36px}` → `52px`, `nth-child(3){margin-right:72px}` → `104px` (stronger stair-step, less "form row")
- `.scene-time{font-size:214px}` keep; `.scene-place` keep (ink on cream chip passes)

### Slide 03 — Evidence A «هر تکه از پرونده در یک گوشی» · severity 3 (worst slide)
**Works:** Title (Lalezar 58px) + subtitle demo label + `CR-013 · EX-01` code pill are correct; stamp «تاریخچه ناقص» (ink on ochre) passes contrast.

**Findings:**
- `chatrows` visual renders each row as label + bordered box, but the boxes size to content and right-align, leaving the **left ~60% of the sheet completely empty**. It looks like four form fields waiting for input. This is the episode's most obviously generated layout.
- Row labels wrap badly: «آخرین / تصمیم» and «مسئول / قبلی» break mid-phrase (min-width 170px too narrow for Shabnam 23px in the rotated sheet).
- Both tape pieces float in empty space ~150px away from the sheet (`.ev-wrap` centres the sheet; tapes are absolutely positioned to the wrap, not the sheet). They read as stray beige rectangles / rendering bugs.
- Both `ev-note` black boxes float detached (top-right over empty newsprint, bottom-left corner) with no leader line to the sheet — classic AI-collage tell: stickers placed by template coordinates, not by content.
- Note 2 «تاریخچه باید جای تصمیم‌ها را نشان دهد» is the vaguest sentence in the episode (جای تصمیم‌ها = ?). Specificity failure (C1).

**Text fixes:**
- `evidence.notes[1].text`: «تاریخچه باید جای تصمیم‌ها را نشان دهد» → «تاریخچه باید تصمیم و تأییدکننده را نشان دهد.»
- Keep title/rows; row values are specific and true («در پیام‌های شخصی» etc.)

**Design fixes:**
- `.chatline{gap:14px}` → `gap:18px`; `.chatline .t{width:56px;font-size:17px}` → `width:158px;font-size:20px;text-align:right;color:#453E33` (labels stop wrapping; 17px→20px still under floor but labels are secondary — 20px is the compromise that fits 884px sheet)
- `.chatline .b{font-size:22px;padding:9px 16px 8px}` → `flex:1;font-size:23px;padding:12px 18px 10px` (**flex:1 is the fix** — boxes fill the sheet width like real chat rows)
- `.ev-sheet{transform:rotate(-1.2deg)}` keep; tapes: delete both `.tape` divs in `evidenceSlide` for `chatrows` visual (or reposition to `top:-14px` on the sheet corners — deletion preferred)
- `.ev-note{max-width:248px;font-size:21px}` → `max-width:300px;font-size:22px`; `.ev-wrap{align-items:center}` → `align-items:flex-start;padding-top:8px` and notes become a static row under the sheet (renderer change: move notes out of absolute positioning for this episode) — at minimum, if absolute positioning stays, set `n1{right:0;top:24px}` / `n2{left:0;bottom:16px}` so notes hug the sheet edges instead of floating in newsprint
- `.ev-sheet .esub{font-size:20px;color:#645B4F}` → `21px;color:#5C5448` (demo label must be readable, not apologetic)

### Slide 04 — Comparison «حافظهٔ نفر قبلی ≠ تاریخچهٔ همان پرونده» · severity 2
**Works:** Comparison logic is instantly clear; row labels/values are balanced; verdict bar (ink on ochre) is strong.

**Findings:**
- Columns are ~950px tall; content ends at ~40%. Bottom 55% is blank cream with giant outlined ghost words «کامل» / «نیمه‌کاره» (190px stroke) bleeding off the bottom edge — unfinished filler.
- **Palette clash:** good-side rows use hardcoded highlight `#F7D3C4` bg + `#9E2A0E` text (`case-room-zine-style.cjs:129–130`) — a vermilion-episode error tint. On Vol 3 ochre it reads as "error/highlight accident" and semantically marks the *good* side as "bad" (`.bad` class). Every ochre episode inherits this.
- `≠` badge: ochre circle, ink glyph, 72px — fine, but the dashed centre thread + badge is the most "template infographic" element in the episode.
- Row label `.k` 19px `#645B4F` and note 23px grey are the weakest text on the slide; verdict `✕` prefix (Latin multiplication X, Manrope) is a generic icon tell.

**Text fixes:** none required for rows (copy is specific and parallel). Verdict/note keep — but see repetition fix: this verdict repeats S5/S7 verbatim. Preferred: keep S4 verdict as the first statement of the rule and shorten S5 verdict (below), so the sentence earns its repetition as a refrain with variation, not a copy-paste.

**Design fixes:**
- `.cmp-col.right .cmp-row.bad{background:#F7D3C4}` → `background:#EFE0B4`; `.cmp-row.bad .v{color:#9E2A0E}` → `color:#7A4D00` (ochre-family highlight, passes on cream, no vermilion borrowing). Better: rename intent "good rows highlighted warm" — one CSS block change fixes all Vol-3 episodes.
- `.cmp-grid{flex:1}` (base) → add `.z-cmp .cmp-grid{flex:none}` + `.cmp-row{padding:13px 0}` → `padding:19px 0` and `.cmp-col{padding:24px 26px 22px}` → `padding:26px 28px 26px` (rows breathe, columns shrink to content, verdict sits directly under — void deleted by layout, not by bigger type)
- `.cmp-ghost{font-size:190px}` → `display:none` (both ghosts)
- `.cmp-mid .neq{width:72px;height:72px;font-size:46px}` → `60px/60px/38px`
- `.cmp-row .k{font-size:19px}` → `20px;color:#5C5448`; `.cmp-note{font-size:23px;color:#4F473D}` → `24px;color:#3E372E`
- `.cmp-verdict:before{content:'✕'}` → `content:none` (verdict text carries itself; ✕ is stock-icon slop)

### Slide 05 — Root-cause map · severity 2
**Works:** Statement (Lalezar 64px, 2 lines) is the thesis; broken node in ochre fill with ink text passes contrast; break-band dashed style is genuinely zine.

**Findings:**
- Void centre again (`root-map{margin-top:auto}`): statement at top, nodes at bottom, ~450px empty between.
- Verdict in ochre Lalezar 62px on cream: ≈2.8:1 **fails large-text AA**, and breaks «…خوانده / شود.» with «شود.» orphaned alone on line 2 right-aligned — the ugliest break in the set after S10.
- Node numbers `۰۱–۰۴` at 17px ochre on cream fail both contrast and size; node subs 20px `#5C5448` borderline.
- Node 02 label «جابه‌جایی تکنسین» wraps «تکنسین» alone to line 2; sub «نفر قبلی رفت» then repeats the label's meaning (redundant pair).
- Four equal boxes + thin `←`/`✕` connectors = org-chart template; nothing in the map's shape embodies "broken handoff" except colour.

**Text fixes:**
- `root.nodes[1]` (۰۲): label «جابه‌جایی تکنسین» → «رفتن نفر قبلی»; sub «نفر قبلی رفت» → «تاریخچه با او رفت» (no repetition, names the loss)
- `root.verdict`: keep words, force break in renderer string: «پرونده باید بدون صاحب قبلی‌اش» + `<br>` + «هم خوانده شود.» — or accept S7 as the one full-size statement and shorten S5 verdict to: «تصمیم باید روی پرونده بماند، نه در ذهن نفر قبلی.» (preferred — kills triple verbatim repetition; S4 verdict + S7 statement still bookend)

**Design fixes:**
- `.root-map{margin-top:auto}` → `margin-top:28px`
- `.root-verdict{color:var(--acc);font-size:62px}` → `color:#9A6508;font-size:56px;line-height:1.3;max-width:900px`
- `.rnode{min-height:206px;padding:16px 15px 14px}` → `min-height:172px;padding:18px 16px 16px`; `.rnode .l{font-size:38px}` → `36px;line-height:1.25`; `.rnode .s{font-size:20px;color:#5C5448}` → `21px;color:#453E33`
- `.rnode .n{font-size:17px;color:var(--acc)}` → `20px;color:#9A6508` (broken node `.n` already ink via `.broken` rule — keep)
- `.break-band .bl{color:var(--acc);font-size:20px}` → `color:#9A6508;font-size:22px`; `.break-band .bt{font-size:24px}` → `25px`
- `.root-statement{font-size:64px;max-width:950px}` keep

### Slide 06 — Cost poster «شروع از صفر» · severity 2
**Works:** Best typographic moment in the episode. Auto-fit word (`wordSize` formula in `costSlide`) fills the width in ochre Lalezar on black (≈5.9:1, passes); thumbnail-proof. Lead (cream 31px on black) passes.

**Findings:**
- Bottom ~50% is empty black (`cost-note{margin-top:auto}` pins the note to the footer). A poster slide with half the canvas void reads as a rendering error, not minimalism — the impacts card floats top-left, lead top-right, then nothing.
- Lead widow: line 1 ends «…نباشد، هر» («هر» alone at line end).
- Impacts card: ochre bullet dots + dashed rules = generic list-card (same component as every episode's cost slide); note «دانش در ذهن، شکننده است» is good copy stranded at the bottom edge.

**Text fixes:**
- `cost.impacts[2]`: «ریسک تکرار تصمیم اشتباه قبلی» → «ممکن است همان تصمیم اشتباه تکرار شود» (complete verb phrase, matches other impacts' verb-first rhythm)
- Lead keep words; fix widow via width (below), not wording.

**Design fixes:**
- `.z-cost .cost-note{margin-top:auto}` → `margin-top:26px` and pull the whole cost block up: `.cost-grid{margin-top:6px}` keep, `.cost-impacts{padding:18px 22px 14px}` → `padding:22px 26px 18px`, `.imp{font-size:25px;padding:10px 0}` → `font-size:27px;padding:13px 0`
- `.cost-lead{font-size:31px;line-height:1.85;max-width:...}` → `font-size:32px;line-height:1.8;max-width:500px` (narrower measure re-breaks lead so «هر» no longer strands; verify in re-render — target break after «نباشد،»)
- `.cost-word` auto-fit keep; `text-shadow:5px 5px 0 rgba(244,237,223,.16)` keep (subtle, not glow-slop)
- Add one deliberate anchor in the void instead of stretching type: oversized outlined «۰» glyph? **No** — preferred fix is shrinkage (pull note up, accept black breathing room at bottom as poster negative space). Negative space at the *bottom* of a poster is legitimate; a void *between* elements is not.

### Slide 07 — Rule «قاعدهٔ ثابت» · severity 2
**Works:** Statement at 106px Lalezar is the episode's thesis slide and the natural save screenshot; stamp «قاعدهٔ ثابت» ink-on-ochre passes.

**Findings:**
- Void centre (`rule-points{margin-top:auto}`) ~400px between statement and points.
- 2-column grid with 3 points forces point 03 («قدم بعدی») under point 01 on the right, leaving bottom-left quadrant empty — grid imbalance reads as missing point 04.
- Orphans: point 02 ends «…نه به پوشهٔ / شخصی.» and point 03 ends «…معلوم / باشد.» — two stranded words on the thesis/save slide.
- Numerals «۰۱ ۰۲ ۰۳» 34px ochre on cream ≈2.8:1 fail; point bodies 23px `#4F473D` line-height 1.65 are the *save-me* text and sit at the floor size.

**Text fixes:**
- `rule.points[0].text`: «هر تصمیم مهم با نویسنده و زمان روی پرونده بماند.» → «هر تصمیم مهم، نویسنده و زمانش روی پرونده ثبت شود.» («بماند» is vague; «ثبت شود» is the action)
- `rule.points[1].text`: «فایل‌ها به همان پرونده پیوست شوند، نه به پوشهٔ شخصی.» → «فایل‌ها به پروندهٔ خودشان پیوست شوند، نه پوشهٔ شخصی.» (shorter; re-break targets one orphan max, verified on re-render)
- `rule.points[2].text`: «وضعیت و مسئول مرحلهٔ بعدی از خود پرونده معلوم باشد.» → «وضعیت و مسئول قدم بعدی روی پرونده معلوم باشد.» (matches its own title «قدم بعدی»; drops «مرحلهٔ» whose orphan was the problem)

**Design fixes:**
- `.rule-points{margin-top:auto;grid-template-columns:repeat(2,1fr)}` → `margin-top:30px;grid-template-columns:1fr;gap:20px` with each `.rule-point` as a horizontal band: `.rule-point{display:grid;grid-template-columns:72px 1fr;column-gap:20px}` — numbered term left, title+body right (RTL: number at right). Three stacked bands fill the slide honestly; no missing-04 illusion. (Renderer markup change in `ruleSlide` loop is small; CSS-only fallback: keep 2-col but set third point `grid-column:1/-1`.)
- `.rule-point .num{color:var(--acc);font-size:34px}` → `color:#9A6508;font-size:36px`
- `.rule-point .pd{font-size:23px;color:#4F473D}` → `font-size:25px;color:#3E372E;line-height:1.7`
- `.rule-statement{font-size:106px}` → `100px` (slightly smaller, points move up into the void)
- `.rule-foot{font-size:19px}` «این اسلاید را نگه دار» → `21px;color:#453E33` (this is the save trigger — it cannot be the smallest text on the slide)

### Slide 08 — Morvariz record (ledger) · severity 2
**Works:** Ledger metaphor (time · actor · action · tag pill) is the right product-truth artifact; statement 60px Lalezar is clean; footer with ochre side-rule is a good close.

**Findings:**
- Void centre (`mv-ledger{margin-top:auto}`) ~450px, and the `RECORD` ghost (190px outlined, `--acc` stroke at 28% opacity) sprawls behind the ledger — pure Latin filler, clipped at left edge. Fails deletion + stranger tests simultaneously.
- Kicker: `MORVARIZ` in ochre 32px Lalezar on cream fails contrast; suffix `/ ONE CASE RECORD · CR-013` in 20px grey Shabnam is sub-floor English micro-type on a Persian slide.
- Row times `۰۹:۰۰…۰۹:۲۰` in ochre bold 19px on cream fail (colour + size); pills 17px («مطالعه/تاریخچه/فایل/ادامه») are sub-floor.
- **Actor error:** row 2 `who: پرونده` — a file cannot «دید» a decision. Copy bug, not style.
- Row 3 «فایل‌های پیوست را بررسی کرد» — «پیوست» redundant (statement already says فایل‌ها روی پرونده می‌مانند).
- Ledger grid `92px 26px 126px 1fr 88px`: «تکنسین جدید» wraps to 2 lines in rows 1 and 3, making rows uneven — the ledger looks misaligned despite being a table.

**Text fixes:**
- `morvariz.rows[1].who`: «پرونده» → «تاریخچهٔ پرونده»; `rows[1].text`: «آخرین تصمیم و تأییدکننده‌اش را دید» → «تصمیم آخر و نام تأییدکننده‌اش معلوم بود»
- `morvariz.rows[2].text`: «فایل‌های پیوست را بررسی کرد» → «فایل‌های پرونده را باز کرد»
- `morvariz.footer`: «هر کس بیاید، پرونده همان چیزی را می‌گوید که برای نفر قبلی روشن بود.» → «هر کس پرونده را باز کند، همان تصمیم‌ها و فایل‌ها را می‌بیند.» («روشن بود» vague + anthropomorphic «می‌گوید»)
- Keep rows 1/4 (specific, past-tense actions correct)

**Design fixes:**
- `.mv-ledger{margin-top:auto}` → `margin-top:26px`
- `.mv-ghost{font-size:190px;opacity:.28}` → `display:none`
- `.z-mv .mv-kicker span{color:var(--acc);font-size:32px}` → `color:#9A6508`
- `.mv-row{grid-template-columns:92px 26px 126px 1fr 88px}` → `84px 22px 152px 1fr 94px` (actor column wide enough for «تکنسین جدید» on one line)
- `.mv-row .t{color:var(--acc);font-size:19px}` → `color:#9A6508;font-size:20px`
- `.mv-row .who{font-size:22px}` → `23px`; `.mv-row .txt{font-size:22px}` → `23px`; `.mv-row .pill{font-size:17px;padding:2px 11px 1px}` → `19px;padding:4px 13px 3px` (pill bg ochre + ink text already passes — size is the only fix)
- `.mv-footer{font-size:25px}` keep

### Slide 09 — Bench card «ببر و بچسبان» · severity 1 (save trigger — protect it)
**Works:** The save/share asset of the episode. Ochre full-bleed, cream card, 28px Shabnam items, Lalezar title 64px — all readable on phone, all pass contrast (ink on cream / ink on ochre). One checkable action per line. This is the slide the caption CTA points at, correctly.

**Findings:**
- Card occupies middle ~45% of the canvas with ~300px ochre void top and bottom. On a *print-and-stick* card some breathing room is fine, but at feed size the card text shrinks relative to canvas — the save asset should fill more frame.
- Only the first checkbox is ticked (`.bench-item:first-child .box:after` ochre check, `case-room-zine-style.cjs:205`). Every episode does this. For a *blank bench checklist to print*, a pre-ticked first box is wrong affordance (is item 1 done?); for a *screenshot*, it implies progress that doesn't exist.
- Title breaks «…به نفر / بعدی،…» — «بعدی» starts line 2 (soft orphan, acceptable but fixable by shortening, below).
- Vertical Latin side text `CUT HERE · SAVE THIS CARD` (`.bench-side`, positioned `right:-34px`) is **not visible** in the render — clipped off-canvas. Dead element or off-slide bug; either way it must not ship as-is.
- Tape piece floats above card's top-right corner, not overlapping the card edge — misalignment visible at full size. Punch holes (3 ochre dots) generic.

**Text fixes:**
- `bench.title`: «قبل از تحویل یک پرونده به نفر بعدی، این چهار خط را چک کن.» → «قبل از تحویل پرونده به نفر بعدی، این چهار خط را چک کن.» (drops «یک», rebalances break)
- `bench.items[3]`: «تاریخچه بدون پرسیدن از دیگران خوانده می‌شود» → «تاریخچهٔ پرونده کامل است و نیازی به پرس‌وجو نیست» (shorter, one-line target at 28px in 884px card; «خوانده می‌شود» passive-weird)

**Design fixes:**
- `.bench-card{width:884px;padding:36px 42px 24px}` → `width:940px;padding:40px 46px 28px`; `.bench-item .bt{font-size:28px}` → `29px` (card fills frame; items stay one line)
- `.bench-item:first-child .box:after{display:...}` → `display:none` (all boxes empty = printable checklist; ticking is the user's job — this is also the anti-template move, since the pre-ticked box is a series-wide tell)
- `.bench-side{right:-34px}` → delete element in `benchSlide` (Latin vertical micro-type adds nothing on a Persian bench card; if a side label is wanted: «CR-013» vertical Persian «کارت میز» at 20px ink 60% — optional, deletion preferred)
- `.bench-tape{right:60px;top:-18px}` → `right:72px;top:-14px;transform:rotate(2.2deg)` keep but ensure `overlap ≥10px` onto card (verify visually on re-render)
- `.bench-foot span{font-size:19px}` → `21px`

### Slide 10 — Closing · severity 2
**Works:** Cream Lalezar quote on black is high-contrast and memorable; CTA is specific (named recipients: مدیر لابراتوار و تکنسین ارشد — a real forward trigger, not «به اشتراک بگذارید»); next-episode teaser «کلینیک زنگ می‌زند» ochre-on-black passes.

**Findings:**
- **Worst orphan in the set:** quote breaks 3 lines with «است.» alone on line 3 at 92px. At thumbnail this looks like a typo. Root cause: quote too long for 92px/950px measure.
- Middle ~45% black void (close flex column, bottom block pinned with `margin-top:auto`).
- `CASE ROOM` ghost at 236px outlined ochre is clipped mid-letter at the right edge (`left:-18px`) — crop reads as accident, not bleed design (bleed would crop a *whole* letterform edge intentionally; here the M is half-cut by canvas).
- Duplicate branding bottom-left: `CASE ROOM` (37px) + `CASE ROOM / اتاق پرونده · ۰۱۳` (18px grey) + rail-bottom `CR-013 · CASE ROOM` — brand said three times in 120px.
- «قسمت بعد» label 18px `#BDB2A2` on black ≈ 4.0:1 at 18px — under floor size, borderline contrast.

**Text fixes:**
- `closing.quote`: «پرونده‌ای که فقط در ذهن صاحبش زنده است، فردا مرده است.» → «پرونده‌ای که فقط در ذهن یک نفر است، با رفتن او می‌ایستد.» (2 balanced lines at 84px; drops poetic «فردا مرده است» inflation for a plain true claim — playbook vocabulary rule; also removes the orphan by construction)
- `closing.cta` keep verbatim (specific, correct `را` marking, natural)

**Design fixes:**
- `.close-quote{font-size:92px;max-width:950px}` → `font-size:84px;max-width:920px;line-height:1.3` (with new shorter quote: line 1 «پرونده‌ای که فقط در ذهن یک نفر است،» line 2 «با رفتن او می‌ایستد.»)
- `.close-ghost{font-size:236px;left:-18px;opacity:.42}` → `font-size:176px;left:20px;opacity:.25` (fully inside canvas or nothing)
- `.close-cta{font-size:28px;max-width:860px}` → `font-size:30px;max-width:780px`
- `.close-next span{font-size:18px;color:#BDB2A2}` → `font-size:20px;color:#D8CDB8`; `.close-next b{color:var(--acc)}` keep (ochre on black passes)
- `.close-brand i{font-size:18px}` → delete `<i>` sub-line in `closingSlide` (rail-bottom already carries CR-013)

---

## Consolidated text replacements (apply to `case-room-data-extra.cjs` CR-013 + draft rebuild)

| # | Field | Old | New |
|---|---|---|---|
| 1 | `genre.fa` | دانش و تاریخچهٔ پرونده | تاریخچهٔ پرونده |
| 2 | `coverHook` | تکنسین جدید پشت میز نشست؛ پروندهٔ نیمه‌کاره فقط در ذهن نفر قبلی زنده بود. | نفر قبلی رفته؛ پروندهٔ نیمه‌کاره فقط در ذهن اوست. |
| 3 | `scene.lead` (tail) | مجبور است از پذیرش و دکتر سؤال بپرسد و همان اشتباه قبلی را دوباره کشف کند. | مجبور است از پذیرش و دکتر بپرسد کار تا کجا رسیده بود. |
| 4 | `scene.lines[1].text` | من فقط می‌دانم دکترش عوض کرده. | من فقط می‌دانم دکتر این پرونده عوض شده است. |
| 5 | `evidence.notes[1].text` | تاریخچه باید جای تصمیم‌ها را نشان دهد | تاریخچه باید تصمیم و تأییدکننده را نشان دهد. |
| 6 | `root.nodes[1].label` | جابه‌جایی تکنسین | رفتن نفر قبلی |
| 7 | `root.nodes[1].sub` | نفر قبلی رفت | تاریخچه با او رفت |
| 8 | `root.verdict` | پرونده باید بدون صاحب قبلی‌اش هم خوانده شود. | تصمیم باید روی پرونده بماند، نه در ذهن نفر قبلی. |
| 9 | `cost.impacts[2]` | ریسک تکرار تصمیم اشتباه قبلی | ممکن است همان تصمیم اشتباه تکرار شود |
| 10 | `rule.points[0].text` | هر تصمیم مهم با نویسنده و زمان روی پرونده بماند. | هر تصمیم مهم، نویسنده و زمانش روی پرونده ثبت شود. |
| 11 | `rule.points[1].text` | فایل‌ها به همان پرونده پیوست شوند، نه به پوشهٔ شخصی. | فایل‌ها به پروندهٔ خودشان پیوست شوند، نه پوشهٔ شخصی. |
| 12 | `rule.points[2].text` | وضعیت و مسئول مرحلهٔ بعدی از خود پرونده معلوم باشد. | وضعیت و مسئول قدم بعدی روی پرونده معلوم باشد. |
| 13 | `morvariz.rows[1].who` | پرونده | تاریخچهٔ پرونده |
| 14 | `morvariz.rows[1].text` | آخرین تصمیم و تأییدکننده‌اش را دید | تصمیم آخر و نام تأییدکننده‌اش معلوم بود |
| 15 | `morvariz.rows[2].text` | فایل‌های پیوست را بررسی کرد | فایل‌های پرونده را باز کرد |
| 16 | `morvariz.footer` | هر کس بیاید، پرونده همان چیزی را می‌گوید که برای نفر قبلی روشن بود. | هر کس پرونده را باز کند، همان تصمیم‌ها و فایل‌ها را می‌بیند. |
| 17 | `bench.title` | قبل از تحویل یک پرونده به نفر بعدی، این چهار خط را چک کن. | قبل از تحویل پرونده به نفر بعدی، این چهار خط را چک کن. |
| 18 | `bench.items[3]` | تاریخچه بدون پرسیدن از دیگران خوانده می‌شود | تاریخچهٔ پرونده کامل است و نیازی به پرس‌وجو نیست |
| 19 | `closing.quote` | پرونده‌ای که فقط در ذهن صاحبش زنده است، فردا مرده است. | پرونده‌ای که فقط در ذهن یک نفر است، با رفتن او می‌ایستد. |

No other strings need changes. In particular keep: cover title, scene time/place, all compare rows, cost word/lead/note, bench items 1–3, closing CTA + next teaser, all slide footers/demo labels. Persian punctuation (،؛؟), ZWNJ joins, and Persian digits in retained strings verified correct in renders.

---

## Caption audit (fa) — revised caption required

**Current fa caption** (data + draft identical): opens by restating cover/scene («تکنسین قبلی رفته و یک پروندهٔ نیمه‌کاره روی میز مانده…»), paragraph 2 («دانش لابراتوار به حافظهٔ آدم‌ها گره می‌خورد…») is the most abstract sentence in the episode, closes with the series-template CTA «اسلایدها را ورق بزن و کارت میز آخر را ذخیره کن.» Hashtags: `#Morvariz #اتاق_پرونده #مدیریت_دانش`.

**Audit vs playbook §5/§5b + SKILL §2:**
- ✅ No banned lexicon, no emoji bullets, no hashtag wall (3 tags), no fake metrics, one save action. Passes deterministic gates presumably (not re-run here — integration must re-run `validate.mjs` + `slop-audit.mjs`).
- ⚠️ **Repeats slides instead of expanding them** (SKILL §4: caption = expanded article). First sentence ≈ coverHook ≈ scene lead. A reader who saw the slides learns nothing new from paragraph 1.
- ⚠️ «دانش لابراتوار به حافظهٔ آدم‌ها گره می‌خورد» — metaphor-abstract; the slides' strength is concrete nouns (پیام شخصی، پوشهٔ پراکنده). Caption should spend its words on the *specific* ambiguity (who decided what, where files are) that slides compress.
- ⚠️ CTA «اسلایدها را ورق بزن» is filler verb (every caption in the series ends with a swipe instruction). The save instruction is the valuable half — keep only that, and make it specific (name the 4 checks).
- ⚠️ `#مدیریت_دانش` is corporate-generic; lab technicians search by workflow («تاریخچهٔ پرونده»، «تحویل پرونده»), not by knowledge-management abstraction.
- ⚠️ Demo-data disclaimer lives only in the draft `disclaimers.fa` field (~16px footer on slides). Integration must confirm the upload pack actually renders/attaches it; caption body itself never says نمایشی. (Slides do label «دادهٔ نمایشی · سناریوی ساختگی» in rail-bottom — acceptable if pack keeps it; do not add disclaimer prose to caption body.)

**Revised fa caption (exact replacement):**

> تکنسین قبلی رفته و پرونده‌ای نیمه‌کاره روی میز مانده؛ نفر جدید نمی‌داند تصمیم آخر را دکتر گرفته یا تکنسین قبلی، و فایل‌های کار کجاست.
>
> برای جواب باید از پذیرش و دکتر بپرسد؛ همان سؤال‌هایی که نفر قبلی یک بار پاسخ داده. وقتی تصمیم و فایل روی پرونده نباشند، با جابه‌جا شدن یک نفر، کار از صفر شروع می‌شود.
>
> در Morvariz تاریخچه، تصمیم‌ها و فایل‌ها روی همان پرونده می‌مانند؛ تکنسین بعدی پرونده را باز می‌کند و از همان‌جا ادامه می‌دهد.
>
> کارت میز اسلاید آخر را ذخیره کن؛ قبل از تحویل پرونده به نفر بعدی همان چهار خط را چک کن.

Hashtags: `#Morvariz #اتاق_پرونده #تاریخچه_پرونده` (replace `#مدیریت_دانش` only).

**en/ar/de captions:** mirror the revised fa meaning at integration (current en/ar/de faithfully translate the old fa, including the generic swipe CTA — they need the same tightening, especially de «Wisch durch…» filler). Do not machine-patch one locale only.

---

## Top-5 must-fix (in order)

1. **Kill the mid-slide voids (S1, S2, S5, S6, S7, S8).** Replace every `margin-top:auto` pin (`scene-lines`, `root-map`, `rule-points`, `mv-ledger`, `cost-note`, cover-bottom push) with fixed `margin-top:26–30px` and let breathing room fall *below* content. This one CSS pattern is responsible for ~70% of the episode's AI feel. Verify no slide exceeds 1350px overflow on re-render (renderer already warns >2px).
2. **Fix contrast of ochre text on cream + raise sub-floor sizes.** Introduce `--acc-text:#9A6508` for Vol-3 text-on-paper (S1 eyebrow, S2 `.who`, S5 verdict/nodes, S7 numerals, S8 times/kicker) and enforce ≥20px (labels) / ≥22px (body) / ≥23px (save-critical text: S7 rule bodies, S9 items already OK). Ochre fills on ink text stay `#C8891B`.
3. **Fix the three orphans + verbatim rule repetition.** S10 «است.» alone, S5 «شود.» alone, S7 «شخصی./باشد.» strays — fixed by replacement strings #8/#19 + S7 stacked-band layout + S9 title shortening. S4 verdict / S5 verdict / S7 statement must no longer be the identical sentence three times (apply #8).
4. **Repair slide 3 (severity 3) and slide 4 palette.** S3: `flex:1` chat boxes, 158px labels, delete/reposition floating tapes+notes. S4: replace hardcoded `#F7D3C4/#9E2A0E` highlight with ochre-family `#EFE0B4/#7A4D00`, delete ghosts, shrink columns to content (`flex:none` + row padding 19px).
5. **De-template the visual anchors.** Cover: delete clipped stamp collision (inset `bottom:12px`), delete ghost + art-index, shrink or replace generic `notes` doc motif with a case-specific artifact (e.g. timeline slip with دو ردیف تصمیم دست‌نویس‌وار + «نفر قبلی؟» margin scribble — any motif that could only be *this* case; C3). S2: remove or correct the clock (hands ≠ 09:00). S8/S10: delete `RECORD`/`CASE ROOM` ghosts. S9: un-tick the first checkbox (all empty = printable) and delete clipped `.bench-side`.

---

## Blockers / honesty notes

- **No reading blockers:** all 10 JPGs, the CR-013 data entry, the draft JSON (`2026-12-29-case-room-013-newtech.json`), `compose-case-room.cjs`, and `case-room-zine-style.cjs` were read directly. Draft `altText` per slide + fa/en/ar/de texts present and consistent with data captions.
- **Not verified here (integration must run):** `validate.mjs`, `slop-audit.mjs`, overflow check on re-render after text length changes (#3, #8, #11, #19 change line counts — S6 lead widow and S7 point re-breaks in particular must be eyeballed on the new renders, not assumed), and upload-pack disclaimer rendering.
- **Contrast ratios quoted (≈2.8:1 / 5.2:1 / 5.9:1 / 7:1)** are computed from the hex values in the CSS (`#C8891B`, `#F3EBDD`, `#FBF5EA`, `#171512`, `#1B1712`) against WCAG luminance — treat as engineering approximations for the `--acc-text` decision, not lab measurements.
- Nothing in this audit requires new claims, metrics, or capabilities. All replacement strings stay inside the synthetic-demo boundary already labelled on every slide.
