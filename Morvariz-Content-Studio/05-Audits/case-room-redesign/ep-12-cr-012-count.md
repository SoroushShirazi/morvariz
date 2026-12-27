# CR-012 «انبارگردی آخر ماه» — obsessive anti-slop redesign audit (Agent 12/20)

- Episode: `cr-012-count` · Case `CR-012` · پروندهٔ ۰۱۲ · Vol 2 (دفتر دوم), accent `#0E6B63` deep teal, motif `tally`
- Files read in full: all 10 JPGs `01.jpg..10.jpg` in `Morvariz-Content-Studio/03-Processed-Assets/posts/fa/case-room/cr-012-count/`; entry `slug:'cr-012-count'` in `case-room-data-extra.cjs` (lines 383–505; same strings verified at runtime via `case-room-data.cjs`); draft `tools/social-studio/content/drafts/2026-12-29-case-room-012-count.json`; `.agents/skills/anti-slop-instagram/SKILL.md` + `references/anti-slop-playbook.md`; skim of `compose-case-room.cjs` (frame L573–583, `VOLUMES` L878–882, tally motif L472–485, barcode L660–662) and `case-room-zine-style.cjs` (Lalezar/Shabnam override L27–37, per-slide sizes throughout).
- Method note (honesty): contrast ratios below are computed from the exact hex values in code (`#0E6B63`, `#171512`, `#FBF5EA`, `#F3EBDD`, `#F7D3C4`, `#9E2A0E`…). Phone-size estimates use the real 1080×1350 canvas shown at ~375pt wide (scale ≈0.35). No device test, render, or validator run is claimed — this is a read-only audit; shared files were not edited.

## Overall verdict: REVISE BEFORE UPLOAD — strong idea, templated execution, two comprehension-breaking defects

The concept is genuinely specific (lot-to-case traceability at month-end count; no banned marketing lexicon — no «یکپارچه/هوشمند/بی‌نظیر» anywhere; demo data labelled «دادهٔ نمایشی · سناریوی ساختگی» in every footer). That is the anti-slop bar on *copy selection*. Execution fails the skill's visual bar (SKILL §3–4, playbook §3–4, §7 checklist) in ways a viewer feels immediately:

1. **Slide 4 semantic inversion + clipping** — the salmon "bad" highlight sits on the *good* column, and the «همیشه» ghost word is cropped mid-letter. A reader learns the wrong association.
2. **Slide 6 hero word illegible** — teal `#0E6B63` on ink `#171512` = **2.87:1** (fails even large-text 3:1). «اختلاف آخر ماه» is the slide's only job and it cannot be read at arm's length, let alone thumbnail.
3. **Thesis sentence repeated verbatim 3×** (slides 4 verdict ≈ 5 verdict ≈ 7 statement) — textbook template tell (playbook §5b rhythm/formatting; deletion test §2.1: deleting any one loses nothing).
4. **Middle-void rhythm in 8 of 10 slides** — content pinned top + `margin-top:auto` bottom blocks, 30–45% empty centre (slides 1, 3, 5, 6, 7, 8, 10). Rotations of ±1–2° and identical pill stamps/shadows do not break the skeleton; they decorate it.
5. **Small-text collapse on phone** — body/meta at 17–23px on the 1080 canvas renders at ~6–8px on a phone, below SKILL §3 "body ≥22–30px… must read on a phone", worst in footers, fact-sheet rows, compare labels, ledger text.

Cover thumbnail: title **pass**, hook bar **fail** (see §Cover). Save asset (slide 9 bench card): concept pass, execution weakened. Share trigger (slide 10): recipients specific (pass), next-episode line fails contrast (fail).

### AI-tell severity per slide (0 = none, 1 = mild, 2 = clear template tell, 3 = severe / breaks comprehension)

| Slide | Beat | Sev. | One-line reason |
|---|---|---|---|
| 01 | Cover | **2** | Strong Lalezar title over a clipped stamp, unreadable fact-sheet, generic 4× identical tally clip-art, 35% void |
| 02 | Cold open ۱۶:۳۰ | **2** | Clock hands show ~03:56 ≠ 16:30; teal-on-black label 2.87:1; widow line; dead centre |
| 03 | Evidence EX-01 | **2** | Floating tape scraps, uniform CSS barcode, orphan «است», لوت/لات mix, centred-sheet voids |
| 04 | Compare | **3** | Pink "bad" highlight on the *good* column; «همیشه» ghost clipped; columns 55% hollow; verdict repeats slides 5/7 |
| 05 | Root cause | **2** | Latin `?` (U+003F) bidi bug in node 04; verdict = slide-7 thesis verbatim; 45% void |
| 06 | Cost poster | **3** | Hero word teal-on-ink 2.87:1 illegible; two orphan wraps; 40% black void |
| 07 | Rule | **2** | Thesis 3rd verbatim repeat; 3 points in a 2×2 grid leaves a blank quadrant (reads unfinished) |
| 08 | Morvariz record | **2** | «RECORD» ghost decoration cropped at edge; neat 30-min fake-precision times; «شمارش» as an actor; 45% void |
| 09 | Bench card | **1** | Best slide: real save asset, readable 28px Shabnam — marred by 1-checked ambiguity + truncated item 4 |
| 10 | Closing | **2** | Quote strong (16.8:1) but «دفتر سوم» teal-on-black 2.87:1; ghost cropped; informal register clash; 45% void |

Mean ≈ 2.0/3. No slide is pure slop (specific workflow nouns throughout: لات، رزرو، برچسب، مسئول و زمان), but no slide is template-free either.

---

## Systemic findings (fix once in renderer/style, fixes 8 slides)

### S1. The thesis sentence is pasted three times
- Slide 4 verdict: «شمارش بدون ردیابی، فقط عدد است»
- Slide 5 verdict: «شمارش بدون ردیابی لات، فقط عدد است.»
- Slide 7 statement: «شمارش بدون ردیابی لات، فقط عدد است.»
Slide 3 note 1 variants it a fourth time («شمارش عددی بدون ردیابی لات، نصف کار است») and slide 6 note a fifth («عدد بدون ردیابی، گمراه‌کننده است»). One thesis, said once (slide 7, the rule page) is a position. Said verbatim on 4, 5, 7 it is a sticker. Playbook §2.2 inversion test: no one would argue the opposite on slides 4/5 either — the repeats carry zero information. Replacements in §Replacements R-08/R-09.

### S2. Identical skeleton, decorated rotations
Every slide: masthead top (`CASE ROOM × MORVARIZ` + «دفتر دوم ● پروندهٔ ۰۱۲»), kicker top-right with dash, footer bottom (`دادهٔ نمایشی · سناریوی ساختگی` + page), content split top/bottom by `margin-top:auto` (`.scene-lines`, `.cover-bottom`, `.root-map`, `.rule-points`, `.mv-ledger`, `.cost-note` — `case-room-zine-style.cjs` / base CSS). Playbook §4: "same container, same anatomy, same centered alignment" is the social equivalent of a template even with rough edges. The ±1–2° rotations, dashed borders, teal pill stamps (slides 3, 4, 7, 8, 9) and offset shadows are *uniform*: every card gets the same 8–14px hard shadow, every tape scrap the same beige (`#D9C79E`/`#F2D486`). Zine texture is present; zine *variation* is not.

### S3. Generic CSS/SVG icons read as icon-library stock
- **Tally clipboard (slide 1, `motif.tally` L472–485):** four pixel-identical 5-stroke tally rows, perfectly spaced; the `feTurbulence` rough filter (L566) wobbles edges but not rhythm. Identical rows = clip-art, not hand-counting. Fix values in §Design D-06.
- **Barcode (slides 3 + 9):** `repeating-linear-gradient` (base CSS L184) — mathematically uniform bars, same pattern reused. A real lot label has irregular widths. Fix D-07.
- **Clock (slide 2):** base CSS hands `rotate(118deg)` / `rotate(205deg)` ≈ 03:56, but the headline says ۱۶:۳۰ (hour 135°, minute 180°). Wrong-time clock is exactly the "perfect alignment, zero inspection" tell. Fix D-04.
- **≠ badge (slide 4), ✕ connectors (slide 5), punch dots (slide 9):** bare glyphs in circles — functional, but interchangeable with any template. Keep ≠ only if S2 variation lands; otherwise replace with a hand-drawn torn seam between columns.

### S4. Contrast failures cluster on dark grounds (verified ratios)
| Pair (fg on bg) | Ratio | Where | Verdict |
|---|---|---|---|
| `#0E6B63` on `#171512` | **2.87:1** | S6 hero word; S10 «دفتر سوم»; S2 «تکنسین» label on black strip | FAIL (need ≥3:1 large, ≥4.5:1 small) |
| dark muted on `#0E6B63` | ~2–3:1 effective | S2/S9 `.case-tag` + footer on teal | FAIL — top-left «پروندهٔ ۰۱۲ دفتر دوم» nearly invisible in renders |
| `#FBF3E4` on `#0E6B63` | 5.77:1 | S2 time, S5 broken node | Pass |
| `#1A1713` on `#F3EBDD` | 15.09:1 | paper slides body | Pass |
| `#FBF5EA` on `#171512` | 16.79:1 | S10 quote | Pass |
| `#9E2A0E` on `#F7D3C4` | 5.40:1 | S4 pink rows | Pass *contrast*, wrong *semantics* (S4 below) |
| `#645B4F` on `#FBF5EA` | 6.14:1 | subtitles/labels | Pass contrast, fail size (see S5) |
Fix: introduce `--acc-on-dark:#3EC6B8` for *text on ink/teal-dark* only (8.66:1 on `#171512`) while keeping `#0E6B63` for fills on cream (5.86:1). Values in D-01/D-02.

### S5. Phone legibility: sizes at 1080px → rendered size on a 375pt phone (×0.35)
SKILL §3 requires body 22–30px, headings 45–130px, and every slide readable on a phone. Current zine sizes that fail:
- Footer `.rail-bottom` 16px → ~6px; `.case-tag` 19px → ~7px (meta, but on teal slides also low-contrast, S4)
- `.fact-sheet .row` 20px → 7px; `.art-index` 15px → 5px; `.art-cap` 16px → 6px (S1 cover meta is unreadable *and* low-value)
- `.ev-sheet .esub` 20px, `.ev-note` 21px, `.cmp-row .k` 19px, `.rnode .s` 20px, `.bench-foot span` 19px → 7px class
- `.mv-row .txt` 22px / `.who` 22px / `.pill` 17px → 8px / 8px / 6px
Headlines are fine (58–214px). The failure is uniform small-text: a viewer must pinch-zoom slides 1, 3, 4, 8. Bump table in D-03. Footer/meta may stay smallest but must clear 20px at canvas (≈7px phone) *and* pass contrast — current teal-slide footer clears neither.

### S6. Orphan/widow line breaks (natural wrap, no widow control anywhere)
1. S2 lead: «به پرونده وصل نشده‌اند.» alone on line 3.
2. S3 note 1: «است» alone on line 3.
3. S6 lead: «نشده.» alone on line 3; impact 1: «شد» alone on line 2.
4. S7 point 03: «فقط سالانه.» alone on line 2.
Each is a ragged last line with 1 word — the classic unproofed-render tell (SKILL §5.3 "awkward line breaks"). Fix by copy trim (R-list) + narrower measure (D-08), not by `text-wrap` hacks alone.

---

## Font rendering deep-dive (Lalezar headlines / Shabnam body)

Renderer reality (`case-room-zine-style.cjs` L16, L27–37): *everything* defaults to Shabnam; display selectors are forced to Lalezar 400 with `!important`. No faux-bold synthesis — good. Persian shaping (joins, ZWNJ) is handled by the browser/Chromium; codepoint audit of the data file (via Node) confirms ZWNJ U+200C is present and correct in «نمی‌دانست، همه‌چیز، می‌خوانند، می‌شود، نشده‌اند، زنجیره‌اند» etc. Body ZWNJ gaps render cleanly in Shabnam. Problems are elsewhere:

### Lalezar (display) — legible large, treacherous small
- **Dots/diacritics:** Lalezar's heavy, compressed bowls make ی (two dots below), ت/ث dots, and ق tails merge into dark blobs at ≤60px. Worst in renders: S8 statement «رزرو» (ز dot + ر teeth fuse; reads «ررزو» at thumbnail), S4 heads at 43px («ردیابی» ی-dots vanish), S7 point titles at 45px. Rule: **no Lalezar below 58px for dotted text** — S4 `.cmp-head h3` (43px) and S7 `.rule-point .pt` (45px) violate it. Fix D-05 (move those two to Shabnam Bold, or raise to ≥58px and shorten).
- **Persian digits in Lalezar:** ۰ is a small ring, ۱ a bare stem, ۲/۳ highly stylised. S2 «۱۶:۳۰» at 214px reads almost Latin — charming at hero size, but S5 node numbers «۰۱…۰۴» at 17px and S7 «۰۱…۰۳» at 34px read as Latin "01…04 / 1 2 3", clashing with Shabnam Persian digits in footers. Inconsistent digit systems within one episode (playbook §6: Persian digits inside Persian sentences). Fix: node/point numbers → Shabnam Bold (D-05); keep Lalezar digits only for hero time (S2) and cost word.
- **ZWNJ in Lalezar collapses:** «زنجیره‌اند» (S8), «یکی‌اند» (S3 title), «سرنخ‌ها» render with the ZWNJ gap nearly closed — the ـه‌ا/ـها seam disappears and words look joined. Shabnam body does not have this problem. Mitigation is size (S8 statement is 60px — borderline) + avoiding ZWNJ-heavy compounds in Lalezar where a plain plural works (see R-05 note on S3 title, keep but raise size).

### Shabnam (body) — the workhorse, mostly sound
- Letterforms, ی-dots, and ZWNJ are clear at 23–28px; S9 checklist (28px) and S2 lead (30px) are the most readable body text in the episode — proof the fix is simply "raise everything toward these sizes".
- **Latin isolation:** «در Morvariz دریافت…» (caption) and masthead Latin are correctly isolated in renders; no bidi scramble observed in body text except the S5 `?` bug (R-02) and footer pagination (below). `CR-012 / EX-01 / LOT-DEMO-08` in Latin is correct technical isolation (playbook §6).
- **Pagination order:** footer `${fa(page)} / ${fa(10)}` renders visually as «۱۰ / ۱» left-to-right on S1 (rightmost glyph is the current page). An RTL reader reads current/total correctly; a mixed audience reads 10/1. Either is defensible, but pick one deliberately: recommend «۱ از ۱۰» wording (D-09) to remove ambiguity entirely.

### Cover thumbnail hook (slide 1 at feed size)
At ~140px wide thumbnail: Lalezar title «انبارگردی آخر ماه» (132px → ~17px) **reads instantly — pass**. Teal hook bar text (28px Shabnam → ~4px) collapses to a teal rectangle with white smudge — **fail**: the actual hook («هیچ‌کس نمی‌دانست کدام قلم برای کدام پرونده رفته») is invisible until tap. Fact-sheet + tally motif (bottom third) shrink to illegible texture. The cover promises with its title alone; the hook must survive at thumbnail or be cut (D-10: enlarge hook to 34px and shorten, or accept title-only and remove fact-sheet from cover entirely).

---

## Slide-by-slide findings

### S01 — Cover (sev 2)
Sees: cream ground, teal eyebrow «شمارش و تطبیق انبار · پروندهٔ ۰۱۲», huge black Lalezar title, rotated teal hook bar, tally clipboard right, fact-sheet left, giant outlined «۰۱۲» ghost behind.
- **Clipped stamp (blocker):** `.cover-stamp` black pill «پروندهٔ ۰۱۲ · دفتر دوم» hangs `bottom:-14px` and is sheared by the content/footer edge — half-cut, unreadable in the render. Fix D-11.
- **Fact-sheet is dead weight:** «۱۰ اسلاید · ۱۰ شاهد / سناریوی نمایشی / CASE ROOM» meta at 20px (7px phone) tells the viewer production facts, not story. Deletion test: cut it, lose nothing. Either delete (give the tally motif full width) or raise to 23px+ (D-03/D-10).
- **Tally sameness + teal 3rd row:** four identical rows; row 3 diagonal in teal is the only storytelling mark and it is unexplained. Vary strokes (D-06).
- **Ghost «۰۱۲»** peeks as cropped teal shapes behind the fact-sheet (`.cover-ghost` 340px, opacity .13) — reads as printing error, not design. Remove or reposition fully visible (D-11).
- Copy: coverTitle space-split «انبار گردی» (R-01). Hook sentence itself is excellent spoken Persian — keep words, enlarge (D-10).
- Void: ~35% empty cream between hook and bottom block. Enlarging hook + deleting fact-sheet + scaling motif to ~480px fills it honestly.

### S02 — Cold open «۱۶:۳۰» (sev 2)
Sees: teal ground, cream Lalezar time, CSS clock, cream lead card, three dialogue strips (انباردار/مدیر/تکنسین-black).
- **Clock ≠ time:** hands ≈03:56 vs headline ۱۶:۳۰. Fix D-04 (135°/180°).
- **Label contrast:** «تکنسین» teal 20px on black strip = 2.87:1 illegible-small (S4). Fix D-01.
- **Top-left folio invisible:** `.case-tag` dark-muted on teal (S4). Fix D-02.
- **Widow:** lead line 3 «به پرونده وصل نشده‌اند.» (S6#1). Trim measure D-08.
- Dialogue is the best writing in the episode — concrete, voiced, no marketing verbs. «فقط می‌دانم برداشتم؛ برای کدام کار یادم نیست» is exactly playbook §6 spoken-professional Persian. Protect it verbatim.
- Void ~30% teal centre. Move dialogue up (reduce `margin-top:auto` effect by enlarging lead padding) — D-12.

### S03 — Evidence EX-01 «عددها یکی‌اند، سرنخ‌ها گم» (sev 2)
Sees: centred cream sheet, barcode strip, 4-row table, black note top-right, black note bottom-left, two floating tape rectangles.
- **Tape scraps float detached** above the sheet (`.tape` at fixed offsets, sheet is centred lower) — two beige bars hovering in empty cream read as render debris. Anchor them to sheet corners or delete (D-13).
- **Uniform barcode** (S3/D-07) + «LOT / DEMO-08» pill: generic. Real label = irregular bars + handwritten lot/date.
- **Orphan «است»** in note 1 (S6#2); note text 21px → 7px phone. Raise + trim (D-03, R-10).
- **لوت vs لات:** this sheet's row key is «لوت»; slides 4/5/7/8 use «لات». Unify (R-03). At 23px Shabnam Bold the و/ا difference is subtle but a lab audience *will* notice inconsistent transliteration of their core term.
- Sheet centred with ~25% void above (stamp row) and ~30% below — centre it optically by enlarging sheet (padding 28→36px) or accepting void on this slide only if S01/S02 voids are fixed (rhythm needs at most one airy slide).

### S04 — Compare «شمارش عددی ≠ شمارش + ردیابی لات» (sev 3) ⚠ comprehension defect
Sees: two tall cream columns, ≠ badge centre, teal verdict bar.
- **Pink highlights the wrong column (blocker):** CSS `.cmp-col.right .cmp-row.bad` (salmon `#F7D3C4`, red text `#9E2A0E`) targets the DOM-right column = «شمارش + ردیابی لات / همیشه» (the *good* practice, shown left in RTL). Render confirms: «متصل به لات و پرونده / با مسئول و زمان / همان لحظه معلوم است» sit on salmon. The *bad* column («عدد روی برگه…») is plain. Every viewer's association inverts. Fix D-14 (move `.bad` to `.left` column + set row 4 `bad:true` — currently «هزینهٔ قلم» row 4 is unhighlighted in both columns despite being a listed harm).
- **Ghost clipping:** left column ghost «همیشه» (190px Lalezar outline) is cropped by `overflow:hidden` at left/bottom edges; right column «پایان ماه» fits. Asymmetry reads as overflow error. Fix D-14 (smaller ghost, inset).
- **Hollow columns:** 4 rows occupy top ~40%; remaining 60% is empty paper + ghost. Either add a 5th row («برچسب لات: دارد/ندارد» — true, specific) or shrink column height and enlarge type to 25px (D-03). Do not leave a 700px tall empty card.
- **Head size:** `.cmp-head h3` 43px Lalezar violates the ≥58px dotted-text rule (font section). Move to Shabnam Bold 40px or Lalezar 58px with shorter title «شمارش + لات» (D-05).
- Verdict repeats thesis (S1/R-08). Note line («موجودی وقتی معنا دارد که بدانی…») is good and specific — keep.

### S05 — Root-cause map (sev 2)
Sees: Lalezar statement, 4 node cards with ←/✕ connectors, dashed break band, teal verdict.
- **Bidi bug (blocker, copy):** node 04 sub «کدام لات? چرا؟» mixes Latin `?` U+003F with Persian `؟` U+061F (verified codepoints). Render shows the mirrored Latin mark. Fix R-02 (both → U+061F). This is the episode's only true shaping error — must not ship.
- **✕ connector overlap:** the broken-connector ✕ sits on node 02's border (between 01→02). Inset it into the 34px connector gutter (D-15).
- **Verdict = thesis repeat** (S1/R-09). Node subs «عدد درست» / «لات روی برچسب» are fine fragments (playbook allows fragments) — keep.
- **45% void** between statement and node row (`.root-map{margin-top:auto}`). Raise map, enlarge statement to 68px, node min-height 206→232px (D-12).
- Node numbers 17px Lalezar read Latin — Shabnam Bold fix (D-05).

### S06 — Cost poster «اختلاف آخر ماه» (sev 3) ⚠ legibility defect
Sees: black ground, teal Lalezar hero word, cream lead right, cream impacts card left, note at foot.
- **Hero contrast 2.87:1 (blocker):** cream halo shadow (`text-shadow` rgba cream .16) muddies but does not rescue. Fix D-01: hero → `#3EC6B8` (8.66:1) or cream `#F4EDDF` with teal rule thickened. Prefer tinted teal — keeps Vol-2 identity.
- **Two orphans** (S6#3): lead «نشده.» and impact-1 «شد». Fixes: lead column widen 1.05fr→1.15fr + impact card text 25→27px with measure trim (D-08); copy micro-trim R-11 optional.
- **40% black void** below cards before note. Enlarge impacts card (rotate 1.2° stays), lead 31px stays, move note up via `margin-top:36px` on grid instead of `auto` (D-12). A poster can be airy, but 500px of unbroken black reads as missing content.
- Copy is strong: «اختلاف انبار همیشه دزدی نیست» takes a point of view (playbook C5) with a specific mechanism. Keep verbatim except R-11 trim if needed for wrap.

### S07 — Rule page (sev 2)
Sees: Lalezar thesis 106px, three points (لات/مصرف/تطبیق) in 2-col grid, teal «قاعدهٔ ثابت» pill.
- **Blank quadrant:** 3 points in `repeat(2,1fr)` leaves bottom-left empty — slide looks unfinished in render. Restack to single column (D-16) — also fixes reading order (RTL: ۰۱ right-top → ۰۲ left-top → ۰۳ right-bottom currently zigzags; single column 01→02→03 top-down is unambiguous).
- **Thesis 3rd repeat** (S1): this is the *keep* instance (canonical rule). Slides 4/5 must change, not this one — except size: 106px Lalezar is glorious and must stay.
- Point 01 tautology «هویت و لات» (R-04). Point 03 tail «، نه فقط سالانه» is the banned نه‌فقط stock contrast + orphan (S6#4) — rewrite R-05.
- «این اسلاید را نگه دار» save nudge at 19px footer — raise to 22px and bold (D-03); it is a save trigger hiding as fine print.
- Middle void ~40%: restacking points single-column fills it (D-16).

### S08 — Morvariz record ledger (sev 2)
Sees: Latin kicker «ONE CASE RECORD · CR-012 / MORVARIZ», Lalezar statement, giant outline «RECORD», 4-row ledger (۰۸:۰۰ دریافت → ۱۶:۳۰ تطبیق).
- **Ghost «RECORD»** cropped at left edge, rotated, purely decorative (deletion test: remove, lose nothing). Delete or inset fully (D-17). Latin ghost also breaks the Persian-first spell of the slide.
- **Fake-precision times:** 08:00 / 11:30 / 14:15 / 16:30 — suspiciously round, evenly spaced. Synthetic-data neatness tell. Blur to non-round minutes (09:40 / 11:25 / 14:50 / 16:30 keeps the closing rhyme with S02) — R-06. Keep ۱۶:۳۰ last (echoes scene time deliberately).
- **«شمارش» as who (R-07):** last row actor is an event, not a person. → «انباردار».
- **ZWNJ/dots:** «رزرو» fuses in Lalezar at 60px (font section). Raise statement to 64px or set statement in Shabnam Bold 54px (D-05) — ledger body is Shabnam and reads fine; statement is the risk.
- Footer line («هر خروج از روز اول صاحب داشته باشد») is the episode's best single sentence after S02 dialogue — keep verbatim.
- Void ~45% above ghost/ledger. Ledger is `margin-top:auto`. Enlarging statement + ledger row padding (13→17px) fills honestly (D-12/D-03).

### S09 — Bench card «قبل از بستن انبارگردی ماه…» (sev 1) — the save asset; protect and polish
Sees: teal ground, centred rotated cream checklist card, yellow tape, 1 checked + 3 empty boxes.
- **1-checked ambiguity:** first box ticked teal, three empty. Is this a worked example or a to-do? Viewers read "task incomplete". Either tick all four (completed example) or none (template) — recommend **none ticked + header «این چهار خط را قبل از بستن ماه چک کن»** so the saved card is a blank tool, not a done report (D-18). Current title infinitive «را چک کن» already implies blank-template intent; the tick contradicts it.
- **Item 4 truncated:** «اختلاف‌ها علت‌دار ثبت شده‌اند، نه فقط عدد» — «علت‌دار» is a coined adjective, tail «نه فقط عدد» dangles (عددِ چه؟). Rewrite R-12 (positive, complete).
- Punch dots (3 teal dots top-centre of card) read as window controls; tape is flat yellow `#F2D486` with hard shadow — acceptable zine, keep tape, delete punch dots or move to binder edge (D-18).
- Card could be 884→920px wide with items at 28px (already the episode's best body size) — enlarge card, shrink teal voids (currently ~25% top / ~30% bottom). This slide *earns* tight cropping because it is the saved artefact.
- Barcode repeat (S3/D-07): replace with lot-slip footer (irregular bars) or delete — checklist footer «اتاق پرونده · پروندهٔ ۰۱۲» suffices.

### S10 — Closing (sev 2)
Sees: black ground, cream Lalezar quote, CTA with teal right-border, giant outline «CASE ROOM» ghost cropped right, next-episode teal line.
- **Next-episode contrast:** «دفتر سوم: آدم‌ها و حافظه» teal `#0E6B63` on black 2.87:1 at 39px — borderline-fail large. → `--acc-on-dark` tint (D-01).
- **Ghost crop:** «CASE ROOM» 236px outline loses final «M» off-canvas right. Inset to 200px / left offset (D-17) or delete (deletion test passes — quote + CTA carry the slide).
- **Register clash:** quote/CTA use informal singular «می‌کنی… بفرست» while S07/S08 use formal passives («ثبت شود، مقایسه شود»). Pick one: formalise closing (R-13) to match rule-page voice, *or* deliberately keep closing spoken (defensible as direct address) — but say so in code comment; silent mixing reads unedited. Recommendation: formalise quote verb, keep CTA imperative plural.
- Share trigger itself is specific (انباردار + مدیر مالی لابراتوار = two real roles who own this pain) — playbook §5b bans generic "Agree?/Repost if…" bait, not named-recipient asks. Keep recipients, add reason clause (R-13: «…بفرستید؛ اختلاف آخر ماه از همین‌جا شروع می‌شود»).
- Void ~45% black centre. Quote 92px + CTA 28px are strong; enlarge quote to 98px / line-height 1.3 and ghost inset fills without new content (D-12).

---

## Exact Persian replacement strings (old → new)

Apply in `case-room-data-extra.cjs` (and regenerate draft `texts.fa` + altTexts from it; do not hand-edit JPGs). Field paths refer to the CR-012 entry.

| # | Field | Old (exact, as in data/render) | New (exact) | Why |
|---|---|---|---|---|
| R-01 | `coverTitle` | `انبار گردی آخر ماه` | `انبارگردی آخر ماه` | Delete U+0020 between انبار/گردی; matches S09 «انبارگردی» and the accounting term. (Alternative with ZWNJ `انبار‌گردی` acceptable — pick joined solid for Lalezar, where ZWNJ collapses.) |
| R-02 | `root.nodes[3].sub` | `کدام لات? چرا؟` | `کدام لات؟ چرا؟` | U+003F → U+061F (both Persian). Fixes visible bidi defect S05. |
| R-03 | `evidence.rows[2].k` | `لوت` | `لات` | Unify transliteration with S04/S05/S07/S08 («لات»). One term for the core object. |
| R-04 | `rule.points[0].text` | `هویت و لات هر قلم از لحظهٔ دریافت ثبت شود.` | `لات هر قلم از لحظهٔ دریافت ثبت شود.` | Delete tautology «هویت و» (identity = lot here). |
| R-05 | `rule.points[2].text` | `عدد شمارش با رزرو و مصرف روزانه مقایسه شود، نه فقط سالانه.` | `عدد شمارش هر روز با رزرو و مصرف روزانه مقایسه شود؛ مقایسهٔ سالانه به‌تنهایی کافی نیست.` | Removes banned نه‌فقط fragment + orphan; states both halves positively. |
| R-06 | `morvariz.rows[].time` | `۰۸:۰۰` / `۱۱:۳۰` / `۱۴:۱۵` / `۱۶:۳۰` | `۰۹:۴۰` / `۱۱:۲۵` / `۱۴:۵۰` / `۱۶:۳۰` | Breaks round-number fake precision; keeps 16:30 rhyme with S02. |
| R-07 | `morvariz.rows[3].who` | `شمارش` | `انباردار` | Actor must be a person/role, not an event. |
| R-08 | `compare.verdict` | `شمارش بدون ردیابی، فقط عدد است` | `شمارش عددی به‌تنهایی اختلاف را توضیح نمی‌دهد` | Kills thesis repeat #1 (S1); says what the numeric count *fails* to do — new information for S04. |
| R-09 | `root.verdict` | `شمارش بدون ردیابی لات، فقط عدد است.` | `مسیر قلم تا پرونده گم شده بود.` | Kills thesis repeat #2; names this slide's break (path missing), distinct from S07 rule. |
| R-10 | `evidence.notes[0].text` | `شمارش عددی بدون ردیابی لات، نصف کار است` | `شمارش عددی بدون ردیابی لات یعنی نصف کار` | Spoken rhythm, removes orphan-prone final «است» line (S6#2). |
| R-11 | `cost.lead` (only if wrap fix D-08 insufficient) | `اختلاف انبار همیشه دزدی نیست؛ خیلی وقت‌ها مصرفی است که به پرونده وصل نشده.` | `اختلاف انبار همیشه دزدی نیست؛ اغلب مصرفی است که به پرونده وصل نشده است.` | Adds completing «است», parallels «نیست/است». Apply *only* with D-08 widening, else prefer layout fix alone. |
| R-12 | `bench.items[3]` | `اختلاف‌ها علت‌دار ثبت شده‌اند، نه فقط عدد` | `اختلاف‌ها با علت ثبت شده‌اند` | Deletes coined «علت‌دار» + dangling tail; complete positive checklist item. |
| R-13 | `closing.quote` / `closing.cta` | `اختلاف انبار را با شمارش پیدا می‌کنی؛ علتش را با ردیابی.` / `این را برای انباردار و مدیر مالی لابراتوار بفرست.` | `اختلاف انبار را با شمارش پیدا می‌کنید؛ علتش را با ردیابی.` / `این پرونده را برای انباردار و مدیر مالی لابراتوار بفرستید؛ اختلاف آخر ماه از همین‌جا شروع می‌شود.` | Formalises register to match S07/S08; names the object («این پرونده») + gives the send-reason. |
| R-14 | `evidence.subtitle` | `برگهٔ انبار نمایشی — کدها ساختگی` | `برگهٔ انبار نمایشی · کدها ساختگی` | Em-dash → middle dot (playbook §5 punctuation discipline; also avoids Lalezar/Shabnam dash ambiguity). |
| R-15 | `scene.lead` (optional polish) | `…جوابی نیست؛ چون…` (full lead in data) | `…پاسخ روشنی نیست؛ چون…` (full lead otherwise unchanged) | «جوابی نیست» is abrupt-colloquial against the otherwise measured lead. Optional — do not apply if S02 dialogue voice is preferred. |

Keep verbatim (do not "improve"): S02 dialogue lines, S03 title «عددها یکی‌اند، سرنخ‌ها گم», S04 note, S06 lead thesis half, S08 footer, S10 quote structure (except R-13 verb). These pass specificity + naturalness (playbook §5/§6).

## Exact implementable design changes (values for renderer/style integration)

Apply in `case-room-zine-style.cjs` (+ `motif.tally`/barcode/clock in `compose-case-room.cjs` where noted). All px at 1080 canvas. Colours verified above.

- **D-01 Accent-on-dark text:** add `--acc-on-dark:#3EC6B8` on `.z-cost,.z-close` (and S02 black strip). `.z-cost .cost-word{color:#3EC6B8}` (8.66:1 on `#171512`, was 2.87:1); `.close-next b{color:#3EC6B8}`; `.qstrip:nth-child(3) .who{color:#3EC6B8}`. Keep `#0E6B63` fills on cream untouched.
- **D-02 Folio on teal:** `.z-scene .case-tag,.z-bench .case-tag{color:#FBF3E4;opacity:.92}` and `.z-scene .rail-bottom,.z-bench .rail-bottom{color:#FBF3E4;opacity:.85}` (cream on teal 5.77:1, was dark-on-teal ~2–3:1).
- **D-03 Minimum sizes:** `.rail-bottom{font-size:20px}`; `.case-tag{font-size:21px}`; `.fact-sheet .row{font-size:23px}`; `.ev-sheet .esub{font-size:23px}`; `.ev-sheet .etitle{font-size:64px}` (was 58 — glue for ZWNJ legibility); `.ev-rows .r{font-size:26px}`; `.ev-note{font-size:24px}`; `.cmp-row{font-size:25px}`; `.cmp-row .k{font-size:22px}`; `.cmp-note{font-size:26px}`; `.rnode .s{font-size:23px}`; `.rnode .n{font-family:'Shabnam';font-weight:700}` (see D-05); `.break-band .bt{font-size:27px}`; `.imp{font-size:28px}`; `.rule-point .pd{font-size:27px}`; `.rule-foot{font-size:22px}`; `.mv-row .txt{font-size:25px}`; `.mv-row .who{font-size:24px}`; `.mv-row .t{font-size:21px}`; `.close-cta{font-size:31px}`.
- **D-04 Clock hands (S02):** in base `.scene-clock i{transform:translate(-50%,-100%) rotate(135deg)}` (hour, 4:30 position) and `i+i{…rotate(180deg)}` (minute). Matches headline ۱۶:۳۰ exactly.
- **D-05 Font-role fixes:** `.cmp-head h3{font-family:'Shabnam';font-weight:700;font-size:40px}` (was Lalezar 43px — dotted-text rule); `.mv-statement{font-size:64px}` keep Lalezar only ≥60px (done in D-03); `.rnode .n,.rule-point .num{font-family:'Shabnam';font-weight:700}` (Persian digits in Shabnam at 17→20px / 34px); keep Lalezar for cover title, S02 time, S03 title, S05 statement, S06 word, S07 statement, S09 title, S10 quote.
- **D-06 Tally motif (S01, `motif.tally`):** vary per row: stroke lengths ±6px (e.g. row tops y offsets +0/+4/−3/+6), rotations −2°/+1.5°/−1°/+2.5° per group, row 3 (teal) incomplete — 3 uprights + diagonal + small «؟» in teal. Add pencil slip rotated −12° bottom-left. Breaks pixel sameness.
- **D-07 Barcode (S03/S09):** replace `repeating-linear-gradient` with inline SVG irregular bars (widths e.g. 3,1,2,6,1,4,2,1,5,3,1,2… at 420px wide, 56px tall) inside `.mini-stock`; S09 footer bar same SVG at 180×34px. One component, reused — kills uniformity tell.
- **D-08 Widow control:** `.cost-grid{grid-template-columns:1.15fr .85fr}` (S06 lead measure); `.scene-lead{max-width:960px}` (was 930); `.ev-note.n1{max-width:280px}` (S03); `.rule-point .pd{max-width:420px}` single-column restack (D-16) resolves S07 orphan with R-05.
- **D-09 Pagination:** footer centre-left segment «۱ از ۱۰» (replace `${fa(page)} / ${fa(10)}` with `${fa(page)} از ${fa(10)}`) — removes LTR/RTL order ambiguity (font section).
- **D-10 Cover restructure:** `.cover-hook{font-size:34px;max-width:860px;padding:16px 24px 13px}`; delete `.fact-sheet` block *or* keep at D-03 sizes with rows cut to 2 («ژانر / وضعیت» only); `.cover-art{width:460px;height:460px}`. Title-only thumbnail still passes; enlarged hook survives tap-size reading.
- **D-11 Cover stamp/ghost:** `.cover-stamp{bottom:8px}` + `.cover-facts{padding-bottom:36px}` (stamp fully inside, clear of footer rule); `.cover-ghost{display:none}` on CR-012 *or* reposition `left:120px;bottom:180px;opacity:.08`. Recommend delete for this episode (tally is the motif; ghost duplicates it).
- **D-12 Void fill (global):** `.root-map{margin-top:32px}` (was auto) + `.rnode{min-height:232px}`; `.cost-grid{margin-top:8px}` + `.z-cost .cost-note{margin-top:28px}`; `.mv-ledger{margin-top:28px}` + `.mv-row{padding:17px 18px}`; `.scene-lines{margin-top:24px}`; `.rule-points` restack (D-16). Target: no slide centre void >22% of content height.
- **D-13 Tape (S03):** attach scraps to sheet corners: move `.ev .tape` inside `.ev-sheet` (top:-14px; right:60px / left:60px, rotations ∓3°) or delete both. Floating bars must go.
- **D-14 Compare semantics + ghost (S04, blocker):** move salmon to bad column: `.cmp-col.left .cmp-row.bad{background:#F7D3C4}` + `.cmp-col.left .cmp-row.bad .v{color:#9E2A0E}`; remove `.right` rules; data `compare.rows[3].bad:true`; `.cmp-ghost{font-size:150px;left:10px;bottom:-10px}` + `.cmp-col{overflow:visible}` with ghost `overflow:hidden` wrapper inset — no mid-letter crop. Optionally add row 5 («برچسب لات» : «ندارد»/«روی هر قلم») to fill columns (data change, R-16 optional).
- **D-15 Connector inset (S05):** `.rconn{font-size:36px}` + broken ✕ `transform:translateY(-6px)`; ensure ✕ sits in gutter, not on card border.
- **D-16 Rule restack (S07):** `.rule-points{grid-template-columns:1fr;max-width:880px;gap:20px}` — three full-width rows 01→02→03, kills blank quadrant, fills void.
- **D-17 Ghosts (S08/S10):** `.mv-ghost{font-size:150px;left:24px;bottom:340px;opacity:.20}` fully inset *or* delete (recommend delete «RECORD», keep «CASE ROOM» inset at 200px on S10: `.close-ghost{font-size:200px;left:16px}`).
- **D-18 Bench card (S09):** `.bench-card{width:920px;padding:40px 46px 26px}`; remove `:first-child .box:after` tick rule (all boxes empty = blank tool); delete `.bench-punch` dots; keep tape. Items stay 28px Shabnam.
- **D-19 Stamp/pill discipline (global):** teal pills currently on S03 stamp, S04 tags, S07 stamp, S08 row pills, S09 — keep, but vary: row pills (S08) stay filled teal/cream; S04 tags stay black/cream (already); do not add new pill instances. Uniformity break comes from D-06/D-07/D-12/D-16, not more decoration.

## Caption audit (`texts.fa`, draft + data identical) — REVISE

Current fa caption (3 paragraphs + closer, 3 hashtags `#Morvariz #اتاق_پرونده #انبار_و_مواد`):
> آخر ماه انبار را می‌شماریم و عددها با سیستم می‌خوانند. اما مدیر می‌پرسد چرا این لات زودتر تمام شد و کسی جواب ندارد؛ چون خروج روزانه مواد به پرونده‌ها وصل نشده و فقط در حافظهٔ تکنسین‌ها مانده. … اسلایدها را ببین و کارت میز آخر را ذخیره کن.

**What passes:** no banned lexicon, no emoji/markdown/hashtag wall, hashtag count = house 3, demo disclaimer correctly lives in the separate `disclaimers.fa` field, en/ar/de present for guardrails.

**What fails (SKILL §2/§4, playbook §5b/§7):**
1. **First line buries the hook.** Skill: first line is a concrete hook that earns the tap. Current opener is a summary («آخر ماه انبار را می‌شماریم…») — the concrete scene (16:30, manager's unanswerable question, S02 dialogue) is sentence 2–3. Lead with the moment.
2. **Caption repeats slides instead of expanding them.** Para 1 ≈ S02 lead, para 3 ≈ S08 statement («یک زنجیره‌اند… تأیید می‌کند»). Skill §4: caption is the expanded article; slides are the visual summary. Para 3 must add what slides cannot: *why* extra purchases happen and *what to do Monday morning* (the S09 checklist in prose).
3. **Wrong save direction:** «کارت میز آخر» — bench card is slide **9 of 10**, not last (S10 closing is last). «آخر» misdirects savers. Say «اسلاید ۹» explicitly.
4. **Register mix:** «می‌شماریم» (ما) → «می‌فهمی» (تو) → imperative singular close. Unify to the S07 formal voice (see R-13) or commit to spoken throughout.
5. **Staging tell (mild):** «اختلاف انبار لزوماً نشانهٔ گم‌شدن نیست؛ خیلی وقت‌ها مصرفی است…» is the not-X-but-Y shape (playbook §5b). It earns its place here because the mechanism follows immediately — keep the *idea*, soften the staging by leading with the mechanism (see revised ¶2).
6. **Share trigger absent from caption:** S10 asks to forward to انباردار/مدیر مالی, but caption never mentions forwarding. One natural action per skill — caption currently asks only to save. Revised caption asks save (slide 9), and leaves forwarding to S10 where it belongs. Do not stack both asks in caption.

### Revised fa caption (exact string to ship; regenerate en/ar/de from it, keep hashtags + disclaimer field unchanged)

```
۱۶:۳۰ آخر ماه است. انبار را شمرده‌ایم و عددها با سیستم می‌خوانند؛ اما مدیر می‌پرسد چرا این لات زودتر از بقیه تمام شد و هیچ‌کس پاسخ روشنی ندارد — چون خروج روزانهٔ مواد به پرونده‌ای وصل نشده و فقط در حافظهٔ تکنسین‌ها مانده است.

اختلاف انبار اغلب از مصرفی می‌آید که ثبت نشده، نه از گم‌شدن. وقتی لات به پرونده وصل نباشد، هزینهٔ واقعی هر کار معلوم نمی‌شود و خرید اضافه‌ای انجام می‌شود که شاید لازم نبوده است.

در Morvariz دریافت، رزرو، مصرف و لات در یک زنجیره ثبت می‌شوند و انبارگردی همان زنجیره را تأیید می‌کند — نه اینکه هر ماه از صفر شروع کنیم.

قبل از بستن ماه، اسلاید ۹ (کارت میز) را ذخیره کنید و همین چهار خط را روی برگهٔ شمارش خودتان چک کنید.
```

Hashtags unchanged: `#Morvariz #اتاق_پرونده #انبار_و_مواد`
Notes: hook front-loads time + unanswerable question (S02 scene, new to caption opener); ¶2 leads with mechanism before the contrast; ¶3 attributes the chain to Morvariz precisely (capability claim, no invented metric — pass); closer names slide 9 + the Monday-morning use (utility, playbook C4). Formal plural «کنید» matches R-13. If the team prefers spoken register, change only «شمرده‌ایم/ذخیره کنید/چک کنید» consistently — do not mix.

Alt-text (draft `altText` per asset + summary) is accurate and demo-labelled — keep, but regenerate S04/S05 altTexts to match R-08/R-09 verdict changes and S08 times to R-06, or altText will describe superseded slides.

## Top-5 must-fix (in order)

1. **S04 pink inversion + ghost crop (D-14 + R-08).** Comprehension blocker: good practice currently highlighted as bad. Move `.bad` salmon to the «شمارش عددی» column, set row 4 `bad:true`, inset ghosts.
2. **S06 hero + S10 next-line contrast (D-01).** Teal-on-ink 2.87:1 → `--acc-on-dark #3EC6B8` (8.66:1) for cost word, closing next-line, and S02 black-strip label. One token, three slides rescued.
3. **Kill the triple thesis repeat (R-08/R-09; keep S07 canonical).** Slides 4/5 get new, slide-specific verdicts; slide 7 alone states the rule. Also fixes the episode's loudest AI tell.
4. **Copy blockers: R-01 + R-02 + R-03.** Joined «انبارگردی», Persian ؟ in S05 node 04, unified «لات». Three one-line string fixes; R-02 is a visible shaping defect that must never ship.
5. **Phone legibility pass (D-03 + D-12 + D-16).** Raise all sub-23px body/meta to the table values, restack S07 points single-column, pull `margin-top:auto` blocks up so centre voids ≤22%. Without this, slides 1/3/4/8 require pinch-zoom and the bench card (the save asset) is out-read by the slides around it.

*Close behind (fix with the same render pass):* S01 stamp clip + hook size (D-10/D-11), S02 clock hands (D-04), S09 untick + item-4 rewrite (D-18/R-12), caption replacement above, D-06/D-07 motif/barcode irregularity.

---
*Audit scope honoured: only this file written. Renderer, data, drafts, calendar and JPGs untouched; no commit/push; no secrets read. Integration (apply R/D values, re-render 10 slides, re-validate with `validate.mjs` + `slop-audit.mjs`, rebuild draft altTexts/captions en/ar/de) belongs to the main agent.*
