# CR-003 «سفارش ۱۷:۵۰» — obsessive anti-AI-slop redesign audit (Agent 03/20)

- Episode: `cr-003-urgent`, CR-003, Vol 1 (دفتر اول), motif `clock`
- Slides read (full size, read tool): `Morvariz-Content-Studio/03-Processed-Assets/posts/fa/case-room/cr-003-urgent/01.jpg` … `10.jpg`
- Copy source: `case-room-data.cjs` entry `2026-12-28-case-room-003-urgent` (lines 253–376); draft `tools/social-studio/content/drafts/2026-12-28-case-room-003-urgent.json`
- Renderer skimmed: `compose-case-room.cjs` (514+ lines read incl. slide builders) + `case-room-zine-style.cjs` (all 225 lines)
- Rules: `.agents/skills/anti-slop-instagram/SKILL.md` + `references/anti-slop-playbook.md`
- Freeze respected: shared files read-only; this file is the only write. No re-render, no `validate.mjs`/`slop-audit.mjs` run, no commit. Contrast figures below are calculated from the CSS hex values, not measured with a tool; phone legibility is extrapolated from the 1080px renders (≈¼ width in feed), not from a device screenshot.

## Overall verdict — REDESIGN REQUIRED, do not upload as-is

The *idea* is strong and specific: a 17:50 phone call, four blanks, “همان قبلی”. That is exactly the anti-slop brief (concrete scene, real workflow nouns, one memorable rule). The execution betrays it in ways a viewer feels before they can name them:

1. **Two factual render bugs** (slides 03, 04) contradict the copy — the evidence sheet states the same facts twice with *different* values, and the “bad” pink highlight lands on the *good* column.
2. **Systematic empty voids**: slides 01, 02, 05, 06, 07, 08, 10 park content at the top and bottom (`margin-top:auto`) and leave 35–45% of the canvas blank in the middle. This is the single most recognizable AI-template tell in the set, and it dilutes the cover at thumbnail size.
3. **Systematic widow/orphan line breaks** in Shabnam body copy (06: شد / نبود / شد; 07: شوند; 05: شود; 01: نمی‌کند.) — the renderer never balances Persian lines.
4. **The slogan repeats four times** («فوری یعنی واضح، نه ناقص» / «نه با حدس» / «حدس نه») in the banned “not X, but Y” shape, so the one idea gets *less* sharp each time it returns.
5. **Caption points to the wrong slide** («کارت میز اسلاید آخر» — the bench card is slide 09; slide 10 is the closing).

Nothing here needs a new concept. It needs: de-duplication, de-voiding, manual Persian line breaks, a digit/contrast pass, and the exact copy edits in §12. Bench card (09) is the model to keep.

**Palette note for the integrator:** `case-room-data.cjs` says `accent: '#F2B35C'`, but the render ignores it — `compose-case-room.cjs` line 879 forces Vol 1 `#E4491F` (fg `#FBF3E4`) via `ep._vol`. The JPGs are vermilion Vol 1 as briefed. If `_vol` is ever removed, this episode silently flips to light amber with cream text (≈1.8:1, unreadable). Delete or correct the dead `accent` values in the same pass; do not leave two sources of truth.

## AI-tell severity per slide (0 = none … 3 = severe/broken)

| Slide | Beat | Severity | One-line reason |
|---|---|---:|---|
| 01 | Cover | **2** | Strong hook, but 40% void, clipped stamp, orphan «نمی‌کند.», generic clock+checkbox motif |
| 02 | Cold open | **2** | Huge time display works; 35% void, thin generic clock icon, underlined «who» labels read as hyperlinks |
| 03 | Evidence A | **3** | Same facts twice with different values (hardcoded mini-order vs rows); floating tape/notes; missing 4th blank |
| 04 | Comparison | **3** | Pink “bad” highlight on the *good* column; ✕ on a positive verdict; broken stroke-only ghost Persian; 55% empty columns |
| 05 | Root cause | **2** | Widow «شود», 45% void, verdict repeats slide 07 verbatim, perfect 4-box grid |
| 06 | Cost poster | **2** | Three identical widows (شد/نبود/شد), 40% black void, “=” equation slogan |
| 07 | Rule | **2** | «ناقص.» orphaned alone on line 2, 40% void, four passive «ثبت شود» sentences |
| 08 | Morvariz record | **2** | 40% void, cropped Latin RECORD ghost, 17px cream-on-vermilion pills (≈2.9:1) |
| 09 | Bench card | **1** | Works and is saveable; only generic barcode/punch-dots and a mid-phrase title break |
| 10 | Closing | **2** | «می‌شود» split across lines, 45% void, clipped CASE ROOM ghost, 4th repetition of “not X” |

## Cross-cutting font findings (apply everywhere; slide notes only repeat deltas)

**Lalezar (display, weight 400 only).** At ≥58px headlines it is legible and distinctive — dots of ش/پ, ة/ئ hamza in «نسخهٔ», «سؤال» all render. Two systematic problems: (a) **Persian digits in Lalezar below ~40px are ambiguous** — ۱ is a plain bar and ۷ is a “V”, so «۱۷:۵۰» reads at thumbnail size as Latin “IV:۵۰”, and the tiny rule numbers «۰۱…۰۴» (34px, slide 07) and node numbers (17px, slide 05) look like Latin fragments/scribbles. (b) Ezafe hamza (ٔ) in Lalezar at small sizes renders as a stray speck that looks like JPEG dirt at phone size. Rule: **Lalezar only for words ≥38px; every numeral <40px switches to Shabnam Bold** (Shabnam ۷ is ∧-shaped, ۵ is a clear teardrop, ۰ a clean circle — still stylized, but unambiguous next to «سفارش»). The two hero times (cover, slide 02) are the exception that proves it: they *must* read as Persian time at thumbnail, so they switch to Shabnam 700 too (specs in §13).

**Shabnam (body).** Joins and ZWNJ are correct throughout — «می‌شود»، «نمی‌کند»، «دوباره‌کاری»، «تحویل‌گیرنده»، «بی‌جواب» all show a clean نیم‌فاصله gap, hamza on ؤ/ئ (سؤال، تأییدشده) is present, and I found no broken letter joins in body text. The failures are *line breaking* and *size*: several body settings sit at 19–23px on a 1080px canvas (≈5–8px in a phone feed) — footer rail 16px, evidence subtitle 20px, root subs 20px, Morvariz row text 22px, compare labels 19px. Half are decorative rails (acceptable-ish), but the «دادهٔ نمایشی · سناریوی ساختگی» demo label at 16px grey is *content* (evidence boundary) and is effectively invisible. Raise content to the §13 floor; rails to 18px minimum.

**Digits policy is currently three-way inconsistent:** hero Persian digits in Lalezar (ambiguous), ledger times in Shabnam (clear), Latin `CR-003` codes in rails/codes. Pick: Persian sentences → Persian digits in Shabnam; hero times → Shabnam 700 Persian digits; Latin codes only inside `CR-003 · EX-01`-style chips, never bare in a Persian sentence. The closing next-episode line keeps Latin `A2/A1` (shade codes — correct to isolate, bidi order renders correctly: «رنگ A2 که A1 شد»).

**Contrast (calculated from CSS hex):** cream `#FBF3E4` on vermilion `#E4491F` ≈ **2.9:1** — fails AA for anything except very large display. Ink `#171512` on vermilion ≈ **4.6:1** — passes. Vermilion text on newsprint `#F3EBDD` ≈ **3.2:1** — fails for the 19–24px kickers/numbers that use it. Prescription used in §13: introduce a text-vermilion `#B23A12` (≈5.5:1 on `#F3EBDD`/`#FBF5EA`) for all vermilion *text* ≤43px on paper; keep `#E4491F` for fills/motifs/≥43px display; cream-on-vermilion only at ≥43px Lalezar. Muted greys (`#645B4F`, `#6B6254`, `#5C5448` on paper, ≈5–6:1) pass contrast but fail at their current sizes — fix is size, not color.

**Template repetition (the meta-tell).** Identical top rail, bottom rail, page furniture, rotated-paper-with-hard-shadow (shadow color = accent every time), stroke-only Latin ghosts (۰۰۳ / RECORD / CASE ROOM — all three clipped at a canvas edge), 3×3 halftone dot grids in motif corners, and the fixed 10-beat skeleton with `margin-top:auto` voids. The zine system is *supposed* to vary per episode (SKILL.md §3); CR-003 currently varies almost nothing except the clock motif — and even that motif’s hands show ~4:00, not 17:50 (§13, slide 01).

## Slide-by-slide findings

### 01 — Cover · severity 2
Renders: eyebrow «سفارش فوری · پروندهٔ ۰۰۳», Lalezar title «سفارش ۱۷:۵۰» (132px), vermilion hook bar, fact sheet (ژانر/سندها/وضعیت/سری), clock motif bottom-right, page «۱۰ / ۱».
- **Thumbnail:** title word «سفارش» is big and readable; «۱۷:۵۰» next to it reads as “IV:۵۰” — the one concrete number in the hook is the least legible thing on the cover. Hook bar text (28px Shabnam cream on vermilion) is unreadable at feed size but works as a color block; that is acceptable *if* the title+time carry the stop, which the void undoes.
- **Void:** ~40% of the canvas between hook bar and bottom cluster (`.cover-bottom` is `margin-top:auto`). A cover must not have a dead middle; the eye exits before reaching the clock.
- **Orphan:** hook wraps to «…عجله آن‌ها را پر» / «نمی‌کند.» — a lone verb on line 2, right-aligned, looks like a typo. Fix is copy-shortening + manual break (§12.1, §13-01).
- **Clipped stamp:** the black «پروندهٔ ۰۰۳ · اتاق پرونده» pill at the fact-sheet bottom is cut off by the rail (`.cover-stamp{bottom:-14px}` + `.z-cover .content{overflow:hidden}`). A clipped brand stamp on slide 1 is a first-impression defect.
- **Ghost:** the 340px «۰۰۳» outline at opacity .13 renders as a pale pink blob with tooth-like counters behind the fact sheet — not recognizable as numerals, pure texture noise.
- **Motif:** clock hands point to ~12 and ~4 (≈4:00), contradicting the 17:50 title; the row of four squares+lines under the clock is a generic form-field icon; red ✕ top-left of the clock explains nothing; «سند مصور · دادهٔ نمایشی» caption at 16px is clipped under the squares. Fact-sheet rows themselves are clean and the «۱۰ اسلاید · ۱۰ شاهد» line is a nice honest promise (the episode *is* ten exhibits).

### 02 — Cold open · severity 2
Renders: «شروع پرونده · عصر», giant «۱۷:۵۰», pill «کلینیک ← پذیرش», lead box, three dialogue strips, thin clock outline top-left.
- **Best moment in the set:** the 214px cream time on full vermilion is a genuine scroll-stopper and the digit ambiguity matters less at this size (۵۰ still reads). Keep the *idea*, change the face (§13-02).
- **Void:** ~35% empty vermilion between lead box and dialogue strips (`.scene-lines{margin-top:auto}`). The scene reads as two unrelated blocks.
- **Generic icon:** the top-left clock is a hairline circle with unmatched hands (~7:20) — textbook icon-library pictogram, and it competes with the hero time ten centimetres away. Delete it.
- **Hyperlink tell:** every «who» label (کلینیک/پذیرش) carries a vermilion underline (`.qstrip .who{border-bottom:2px solid}`) — at phone size these read as links/buttons, i.e. UI chrome, i.e. slop. Remove the underline; use weight/color only.
- **Copy:** dialogue is the most natural spoken Persian in the episode — «امشب لازمش داریم.» / «نسخهٔ تأییدشده را داریم؟» / «همان قبلی دیگر...» — keep all three verbatim. The lead box’s last sentence («عجله شروع می‌کند و خطا را جلو می‌اندازد») is the unnatural one: عجله as agent + «خطا را جلو انداختن» is a calque. Replaced in §12.2. ZWNJ in می‌آید/می‌شود/می‌شناسد/می‌اندازد all correct.

### 03 — Evidence ۱ / فرم سفارش · severity 3 (broken)
Renders: stamp «ناقص», title «سفارش فوری، اطلاعات نصفه», code chip «CR-003 · EX-01», a beige mini-order box, then the four evidence rows, two black note cards, two tape pieces floating in empty space.
- **Duplicate, contradictory evidence (critical).** The mini-order visual is *hardcoded* in the renderer (`compose-case-room.cjs` lines 637–644) and renders above the data rows (lines 733–735). It states: نسخهٔ تأییدشده «ندارد» / رنگ و فرم «همان قبلی» / سؤال‌های فایل «بی‌جواب» / تحویل‌گیرنده «یک نفر». The rows below state: بازهٔ درخواستی «امروز / فوری» / نسخهٔ تأییدشده «هنوز نه» / رنگ و فرم «همان قبلی» / تحویل‌گیرنده «یک نفر می‌آید». **ندارد ≠ هنوز نه; «یک نفر» ≠ «یک نفر می‌آید»; one of the four story-blanks (سؤال‌های فایل) appears only in the mini box, while بازهٔ درخواستی — which is *not* blank — appears only in the rows.** The cover promises «چهار جای خالی»; this slide cannot decide which four.
- **Floating collage:** both tape pieces (renderer lines 725–726) sit in empty newsprint, attached to nothing; both note cards sit ~120px away from the sheet they annotate. Collage that touches nothing is decoration, and the playbook’s deletion test kills it.
- **Register:** title «اطلاعات نصفه» is dismissive-colloquial against the formal stamp «ناقص» on the same slide. Unified in §12.3.
- Subtitle 20px `#645B4F` («فرم نمایشی — بدون اطلاعات بیمار») is the *only* visible demo label besides the rail — and it is the smallest text on the slide. Bumped in §13-03.

### 04 — Comparison · severity 3 (misleading)
Renders: right column «ورودی فوریِ ناقص / الان» (plain), left column «ورودی آمادهٔ شروع / همان عصر» (**entire column pink**), ≠ badge, verdict bar «فوریت با اطلاعات کامل شروع می‌شود ✕», note below.
- **Inverted highlight (critical).** `compareSlide` applies `.bad` to the *second* DOM column (renderer lines 755–759), which in RTL grid lands on the *left of the screen* — the good column. CSS (zine line 129) paints every `.bad` row `#F7D3C4` with `#9E2A0E` red text. Net effect: the correct path looks like an error state and the broken path looks clean. All three CR-003 rows have `bad:true`, so the inversion is total.
- **Verdict negation:** `.cmp-verdict:before{content:'✕'}` prefixes a ✕ to a *positive* rule («فوریت با اطلاعات کامل شروع می‌شود»), making the poster’s thesis read as forbidden. Remove/replace (§13-04).
- **Broken ghost Persian:** stroke-only «الان» / «همان عصر» at 190px renders with disconnected counters — the letters look shattered, especially «همان». Stroke-only Persian display text does not survive at any size here; delete, don’t restyle.
- **Void:** columns stretch full-height (`flex:1`) with content ending at ~35% — over half the slide is empty paper inside the column borders.
- **Missing row:** compare has 3 rows (نسخه/رنگ و فرم/تحویل); the story’s 4th blank (سؤال‌های فایل) is absent — third slide in a row that can’t keep the “four” straight. Row added in §12.4.
- ≠ badge (72px vermilion circle) is generic-math iconography; acceptable as a hinge but reads as “not-equal” clip-art. Keep only if the columns are rebalanced so it sits at the actual seam of the added 4th row.

### 05 — Root cause · severity 2
Renders: statement, four node cards (۰۱ درخواست فوری → ۰۲ شروع با حدس ✕ → ۰۳ تغییر وسط کار → ۰۴ تحویل دیر), break band, verdict «فوری یعنی واضح، نه ناقص.»
- **Widow:** statement wraps «عجله باعث شد چهار جای خالی با حدس پر» / «شود و همان حدس‌ها وسط کار برگردند.» — «پر» ends line 1, «شود» starts line 2. Mid-compound break. Shortened copy in §12.5 fixes it at the source.
- **Void:** ~45% between statement and the bottom-pinned node row (`.root-map{margin-top:auto}`). The episode’s causal diagram is small, low, and far from its claim.
- **Repetition:** verdict is verbatim slide 07’s rule statement. A rule stated on 05, 07 (canonical) and again as closing punchline (10, negated form) teaches the viewer to stop reading. Root verdict replaced (§12.5); slogan lives once, on 07.
- Node subs at 20px `#5C5448` are the smallest content text in the set; broken node (vermilion fill, cream 38px label + 20px sub) puts small cream text on vermilion at ≈2.9:1. Numbers «۰۱» at 17px vermilion are speck-sized.
- The ✕ connector between ۰۱ and ۰۲ is the one honest glyph here; the ← connectors between the rest are near-invisible at 26px muted.

### 06 — Cost poster · severity 2
Renders: giant «عجله» (232px vermilion on near-black), lead right, impacts card left (three bullets), note «سرعت بی‌وضوح = تأخیر» pinned at the bottom.
- **Triple widow (the set’s worst typography):** every impact wraps a lone final word — «…تبدیل / شد», «…معلوم / نبود», «…منتقل / شد». Three identical orphans in a row is a renderer signature, not a human layout. Fixed by card widening + manual breaks + one shortening (§12.6, §13-06).
- **Void:** bottom ~40% is empty black between the impacts card and the pinned note. On a poster slide this reads as a rendering failure, not minimalism.
- **Copy:** lead’s «چیزی که کار را سریع‌تر تحویل می‌دهد وضوح است» is a translated-English cleft; «تاریخ را جلو می‌اندازد» is ambiguous (bring the date *earlier*?). Replaced (§12.6). Note «سرعت بی‌وضوح = تأخیر» uses a Latin “=” equation — the generic-poster move; ezafe form prescribed.
- The detached diamond under «عجله» is the dot of ج at 232px — correct, but the grey offset shadow makes it look like a separate chip. Reducing shadow offset is in §13-06. Bullets are plain vermilion dots on a rotated cream card: fine, but identical to every other episode’s impacts card.

### 07 — Rule · severity 2
Renders: stamp «قاعدهٔ ثابت», statement «فوری یعنی واضح، نه ناقص.», four points (نسخه/مرجع/ابهام/تحویل), footer «این اسلاید را نگه دار».
- **Orphan:** at 106px the statement breaks «فوری یعنی واضح، نه» / «ناقص.» — the punch word hangs alone. This is the episode’s canonical rule; it must break balanced (§13-07: 92px + manual break).
- **Void:** ~40% between statement and bottom-pinned points (`.rule-points{margin-top:auto}`).
- **Passive pile-up:** all four point texts end «ثبت شود / مشخص شود / پاسخ داده شوند / نوشته شود» — bureaucratic passive ×4, and two of them widow («شوند.» alone; «نوشته شود.» alone). Rewritten as active imperatives (§12.7) — also varies sentence shape per playbook.
- Numbers «۰۱–۰۴» in Lalezar 34px vermilion render as orange scribbles (see cross-cutting). Point titles (Lalezar 45px) and descriptions (Shabnam 23px) are otherwise clean; descriptions bump to 25px.
- Stamp «قاعدهٔ ثابت» floats opposite the kicker, touching nothing — same floating-chip tell as slide 03. Attach or delete (§13-07).

### 08 — Morvariz record · severity 2
Renders: English kicker «ONE CASE RECORD · CR-003 / MORVARIZ», statement, cropped «RECORD» ghost, four-row ledger (۱۷:۵۰ ثبت / ۱۷:۵۲ تکمیل / ۱۷:۵۵ تولید / ۱۸:۰۵ تحویل), footer «فوریت روی پرونده ثبت می‌شود؛ حدس نه.»
- **Ignored data:** the kicker is hardcoded English in the renderer (line 825); `morvariz.label` («در Morvariz») is never rendered. A Persian episode whose product slide opens in English template chrome is a tell in itself.
- **Void + ghost:** ~40% empty middle; «RECORD» outline (190px, vermilion stroke) is cropped at the left edge (R cut) and sits directly behind the ledger’s top rows, competing with real content.
- **Pills:** row tags are cream 17px text on vermilion pills (≈2.9:1) — the smallest, lowest-contrast content text in the set. Ink pills prescribed (§13-08).
- **Fake-speed risk:** 17:50 → 18:05 complete turnaround (15 minutes, urgent order done) is demo data, but nothing on the slide says so except the 16px rail. The timeline graphic prescribed in §13-08 must carry the demo label at readable size, or the times must be softened. Flagged here; copy times themselves are kept (they are the story’s clock), label is the fix.
- Times in Shabnam («۱۷:۵۰» etc.) actually render *clearer* than the Lalezar hero times — evidence for the §13 digit switch. «وارد اولویت می‌شود» in the statement is a calque; fixed (§12.8). Footer fragment «حدس نه» is deliberate ellipsis — keep.

### 09 — Bench card · severity 1 (the keeper)
Renders: vermilion field, rotated cream card «قبل از قبول سفارش فوری، این چهار جواب را بگیر.» with four checkbox questions, tape, barcode, «اتاق پرونده · پروندهٔ ۰۰۳».
- This is the saveable artifact the whole carousel exists for: one crop = the checklist. Ink-on-cream Shabnam 28px is the most legible body text in the set; contrast is excellent; the single vermilion tick gives a human “already checked one” gesture.
- Residual tells: three vermilion punch-dots at the card’s top-centre read as decorative confetti (binder holes belong on an edge); the barcode is unexplained clip-art (no code is ever referenced); title breaks after «این چهار» («…این چهار» / «جواب را بگیر.») — mid-phrase, fix with manual break.
- Item 3 («فایل یا اسکن جای سؤال دارد؟ جوابش کجاست؟») is two questions where the other items have one, and «جای سؤال دارد» is awkward. Replaced (§12.9).
- The card floats in a large vermilion field (top/bottom voids). For a save-and-print card this is *mostly* intentional — keep the field, add the quiet halftone/time ghost specified in §13-09 so the field stops reading as unfinished.

### 10 — Closing · severity 2
Renders: «کار فوری با وضوح شروع می‌شود، نه با حدس.» (92px cream on black), CTA, clipped «CASE ROOM» ghost, next-episode line «پروندهٔ بعدی: رنگ A2 که A1 شد», duplicated CASE ROOM brand block.
- **Split compound:** quote breaks «کار فوری با وضوح شروع» / «می‌شود، نه با حدس.» — «شروع می‌شود» is torn across lines, the final indignity for the episode’s closing sentence. New quote + balanced break in §12.10/§13-10.
- **Fourth “not X”:** rule (05 verdict, 07 statement) + footer (08) + closing (10) — the stock contrast now appears on four of ten slides. Closing copy drops the negation; the rule keeps it once, where it is earned.
- **Void + ghost:** ~45% black middle; «CASE ROOM» outline at 236px is cropped at the right edge (final M cut), and the words CASE ROOM then appear *twice more* in the brand block below — three brand repetitions in the bottom 15%.
- **CTA:** «برای پذیرش یا مدیری بفرست» — «مدیری» is ambiguous (a manager? managerial?) and the addressee is generic. The share trigger must name the person who feels the 17:50 call (§12.10). Next-episode line is good continuity (matches CR-004’s cover title verbatim) — keep.
- CTA text (28px Shabnam cream on black) is legible; the right vermilion border is fine.

## Cover thumbnail & hook — judgement

Concept: 9/10. A clock time + a quoted demand («تا شب لازم دارم») is a concrete, stealable hook; your lab-reception viewer has *been* on that call. Execution: 5/10. At feed size what survives is «سفارش» (Lalezar, huge) + a red bar + a small clock in the corner, with dead space between. The time — the hook’s sharpest detail — renders as “IV:۵۰”. After §13-01 (Shabnam-700 time as its own line, clock promoted to centre, void removed) the thumbnail reads in one glance: **سفارش / ۱۷:۵۰ / red quote bar**. No copy change to the title itself is needed.

## Save / share triggers

- **Save:** slide 09 is a genuine save artifact (checklist, self-contained card, 28px text). It is currently *undersold*: the caption sends savers to “the last slide” (slide 10, which has nothing to save). After the caption fix, save intent has a correct target. Cover makes no save promise — correct; don’t add one.
- **Share:** slide 10’s CTA is the only share trigger and it is generic («مدیری»). Reception leads forward the 17:50 calls; the prescribed CTA (§12.10) names «مسئول پذیرش» and a verifiable behaviour («سفارش‌های فوری را قبول می‌کند»), which is the difference between a forward and a shrug.
- No engagement bait, no «لایک کن», no emoji — compliant. The single-action rule is respected in the caption (save), with share living on slide 10. Keep that separation.

## §12 — Exact Persian replacement strings (old → new)

Apply in `case-room-data.cjs` CR-003 entry unless noted. Strings marked *(keep)* need no change — listed so the integrator doesn’t “fix” them.

**12.1 Cover hook** (`coverHook`) — shorter, quote unified with slide 02’s dialogue, balanced break:
- OLD: `«تا شب لازم دارم» با خودش چهار جای خالی دارد؛ عجله آن‌ها را پر نمی‌کند.`
- NEW: `«تا امشب لازم داریم» یعنی چهار جای خالی؛ عجله پرشان نمی‌کند.`

**12.2 Scene lead** (`scene.lead`) — kills the عجله-as-agent calque, unifies «مسئول تحویل» terminology:
- OLD: `تماس می‌آید: «دکتر گفت تا امشب لازم داریم.» سفارش ثبت می‌شود، اما نه نسخهٔ نهایی معلوم است، نه کسی مسئول تحویل را می‌شناسد. عجله شروع می‌کند و خطا را جلو می‌اندازد.`
- NEW: `تماس می‌آید: «دکتر گفت تا امشب لازم داریم.» سفارش ثبت می‌شود، اما نه نسخهٔ نهایی معلوم است، نه نام مسئول تحویل. کار با حدس شروع شد و خطا همان‌جا وارد کار شد.`
- Dialogue lines (`امشب لازمش داریم.` / `نسخهٔ تأییدشده را داریم؟` / `همان قبلی دیگر...`) *(keep verbatim — most natural spoken Persian in the episode)*

**12.3 Evidence** (`evidence.title`, `evidence.rows`, `evidence.visual`):
- title OLD: `سفارش فوری، اطلاعات نصفه` → NEW: `سفارش فوری، اطلاعات ناقص`
- rows[0] OLD: `{ k: 'بازهٔ درخواستی', v: 'امروز / فوری' }` → NEW: `{ k: 'سؤال‌های فایل', v: 'بی‌جواب' }` — بازه was never blank; سؤال‌های فایل is the missing 4th blank the cover/caption already promise. («امروز / فوری» survives in scene + caption.)
- rows[1].v OLD: `هنوز نه` → NEW: `ندارد` (matches the form register; removes the slide-03 self-contradiction at the source)
- rows[3].k OLD: `تحویل‌گیرنده` → NEW: `مسئول تحویل` (the episode conflates recipient vs accountable owner; every other slide says مسئول تحویل — unify on the owner, which is what the rule/bench actually demand)
- `visual: 'order'` → `visual: 'none'` (renderer must then skip the hardcoded mini-order; see §13-03)

**12.4 Compare** (`compare.rows`, `compare.verdict`):
- verdict OLD: `فوریت با اطلاعات کامل شروع می‌شود` → NEW: `سفارش فوری با اطلاعات کامل شروع می‌شود` (فوریت cannot “start”; the order does)
- rows[2].b OLD: `مسئول + روش + زمان` → NEW: `مسئول + روش + ساعت`
- ADD rows[3]: `{ label: 'سؤال‌های فایل', a: 'بی‌جواب', b: 'جواب روی پرونده', bad: true }` — fourth blank, matching cover/root/caption

**12.5 Root** (`root.statement`, `root.verdict`):
- statement OLD: `عجله باعث شد چهار جای خالی با حدس پر شود و همان حدس‌ها وسط کار برگردند.` → NEW: `چهار جای خالی با حدس پر شد؛ همان حدس‌ها وسط کار برگشتند.` (active, shorter, no پر/شود break, no عجله-agent)
- verdict OLD: `فوری یعنی واضح، نه ناقص.` → NEW: `هر حدس، وسط کار برمی‌گردد.` (slogan now lives only on slide 07)
- nodes *(keep)*

**12.6 Cost** (`cost.lead`, `cost.impacts[0]`, `cost.note`):
- lead OLD: `عجله فقط تاریخ را جلو می‌اندازد؛ چیزی که کار را سریع‌تر تحویل می‌دهد وضوح است.` → NEW: `فوریت، جای اطلاعات خالی را پر نمی‌کند. کار وقتی جلو می‌رود که جواب‌ها روشن باشد.`
- impacts[0] OLD: `حدس وسط تولید به دوباره‌کاری تبدیل شد` → NEW: `حدسِ وسط تولید، دوباره‌کاری شد`
- impacts[1] *(keep text, manual break in §13-06)*: `مسئول تحویل تا آخرین لحظه معلوم نبود`
- impacts[2] *(keep text, manual break in §13-06)*: `استرس به تکنسین و پذیرش منتقل شد`
- note OLD: `سرعت بی‌وضوح = تأخیر` → NEW: `سرعتِ بی‌وضوح، تأخیر است.`

**12.7 Rule** (`rule.points[].text` — passive ×4 → active imperatives; statement *(keep)* — canonical slogan, break fixed by layout):
- [0] OLD: `نسخهٔ نهایی و نام تأییدکننده روی پرونده ثبت شود.` → NEW: `نسخهٔ نهایی و نام تأییدکننده را روی پرونده بنویس.`
- [1] OLD: `رنگ و فرم با کد و عکس مرجع مشخص شود، نه با «همان قبلی».` → NEW: `رنگ و فرم را با کد و عکس مرجع بنویس، نه با «همان قبلی».`
- [2] OLD: `سؤال‌های فایل و اسکن قبل از شروع پاسخ داده شوند.` → NEW: `سؤال فایل و اسکن را قبل از شروع جواب بده.`
- [3] OLD: `مسئول، روش ارسال و زمان واقعی از همان ابتدا نوشته شود.` → NEW: `مسئول تحویل، روش ارسال و ساعت تحویل را از همان اول بنویس.`

**12.8 Morvariz** (`morvariz.statement`, `morvariz.rows[2].text`):
- OLD: `سفارش فوری فقط وقتی وارد اولویت می‌شود که اطلاعات لازمش روی پرونده کامل باشد.` → NEW: `سفارش فوری وقتی اولویت می‌گیرد که اطلاعاتش روی پرونده کامل باشد.`
- rows[2] OLD: `اولویت فوری برای ورودی کامل آزاد شد` → NEW: `ورودی کامل شد؛ اولویت فوری آزاد شد` (causal order matching ۱۷:۵۲ → ۱۷:۵۵)
- footer `فوریت روی پرونده ثبت می‌شود؛ حدس نه.` *(keep — deliberate fragment)*

**12.9 Bench** (`bench.title` manual break in §13-09; items):
- items[2] OLD: `فایل یا اسکن جای سؤال دارد؟ جوابش کجاست؟` → NEW: `سؤال فایل یا اسکن جواب داده شده است؟` (one question, checklist form, matches rule [2])
- items[3] OLD: `تحویل با چه کسی، با چه روشی و چه زمانی است؟` → NEW: `تحویل با چه کسی است، با چه روشی و چه ساعتی؟`
- items[0], items[1] *(keep)*

**12.10 Closing** (`closing.quote`, `closing.cta`):
- quote OLD: `کار فوری با وضوح شروع می‌شود، نه با حدس.` → NEW: `کار فوری از وضوح شروع می‌شود.` (drops the 4th “not X” repetition; fits balanced 2-line break)
- cta OLD: `این را برای پذیرش یا مدیری بفرست که سفارش‌های فوری می‌گیرد.` → NEW: `این را برای مسئول پذیرشی بفرست که سفارش‌های فوری را قبول می‌کند.`
- next `پروندهٔ بعدی: رنگ A2 که A1 شد` *(keep — exact CR-004 cover title)*

**12.11 Caption** (fa) — see §Caption for audit; changed strings:
- OLD: `عجله فقط تاریخ را جلو انداخت؛ وضوح بود که کار را جلو برد.` → NEW (inside revised caption): `عجله تاریخ را جلو نینداخت؛ وضوح بود که کار را جلو برد.` — minimal-diff alternative if integrator prefers surgical edits over the full revised caption below.

## §13 — Exact implementable design changes (values, per slide)

Global (in `case-room-zine-style.cjs` unless noted):
- Add text-vermilion token: text on paper `#B23A12`; keep fill vermilion `#E4491F`. Apply to `.kicker` (22px→ keep size, color `#B23A12`), `.rnode .n` (17→20px Shabnam 700 `#B23A12`), `.rule-point .num` (**font Shabnam 700, 34px Lalezar → 20px**, color `#B23A12`), `.case-tag b`, `.break-band .bl`.
- Numerals rule: any digit string <40px → Shabnam 700. Affects `.rule-point .num`, `.rnode .n`, `.mv-row .t` (19→21px), `.rail-bottom .pg` (16→18px Shabnam 700), `.ev-sheet .code` (18px Shabnam 700 *(keep size, already Shabnam)*).
- Cream-on-vermilion restriction: only ≥43px Lalezar display. Concretely: `.mv-row .pill` background `#E4491F`→**`#171512`**, color stays `#FBF3E4`, size 17→**18px**; `.rnode.broken .s` 20px cream → **22px** and label `.l` 38→**44px** (or invert broken node to ink fill — either passes; size bump is the smaller change).
- Void-killer: replace `margin-top:auto` with `margin-top:40px` on `.root-map`, `.rule-points`, `.mv-ledger`, `.scene-lines`, `.cost-note`; redistribute with the per-slide additions below. Do not merely stretch type to fill.
- Rails floor: `.rail-bottom` 16→**18px**, color on paper `#4F473D`, on dark `#BDB2A2` *(unchanged)*; demo-label span → Shabnam 700.

**01 Cover:** `.cover-title` 132→**118px**, lh 1.14→1.18; split title data `سفارش ۱۷:۵۰` at render into two lines — «سفارش» Lalezar 118px ink, «۱۷:۵۰» **Shabnam 700, 148px, `#B23A12`**, own line (kills IV ambiguity). `.cover-hook`: Shabnam 500 28→**30px**, lh 1.75→1.65, max-width 790→**880px**, manual break after «خالی؛». `.cover-bottom{margin-top:28px}` (was auto). `.cover-art` 392→**460px**, `align-self:center`, rotate −2→**−3deg**, moved (in DOM/CSS grid) to centre-right; `.cover-facts` overlaps it by `margin-right:-24px` (collage contact, not floating). `.cover-ghost`: opacity .13→**.07**, size 340→**260px**, `left:24px` (no edge bleed). `.cover-stamp{bottom:-6px}`, `.z-cover .content{overflow:visible; padding-bottom:18px}` (stamp no longer clipped). `.art-cap` 16→**19px**.
Motif `clock` (compose lines 340–355): minute hand `M300 300 L300 160` → **`M300 300 L179 230`** (50 min, pointing at 10); hour hand `M300 300 L428 376` → **`M300 300 L309 398`** (17:50, hour hand just before 6). Delete the bottom squares+lines group (lines 351–353); replace with four dashed empty boxes 118×44 at y=470, x=56/174/292/410, stroke ink 3px dasharray 8 7, each with Shabnam 700 20px ink label centred: `نسخه` / `رنگ و فرم` / `سؤال فایل` / `تحویل` — the four blanks *are* the motif. Red ✕ group (line 354): delete. «امروز» pill *(keep)*.

**02 Scene:** `.scene-time`: Lalezar 214px → **Shabnam 700, 176px, lh 1.0, color `#FBF3E4`** (keep cream-on-vermilion; size+face make it unambiguous). `.scene-clock{display:none}` for this episode (renderer per-episode flag or `.z-scene.cr-003 .scene-clock`). `.scene-lead` *(keep 30px Shabnam, cream box)*. `.scene-lines{margin-top:36px}`; `.qstrip` 27→**29px**, gap 12→**16px**; `.qstrip .who{border-bottom:none}` (remove underline), who 20px→**21px Shabnam 700 `#B23A12`**. `.scene-place` *(keep — attached pill works)*.

**03 Evidence:** renderer condition — render `.ev-visual` only when `!e.rows?.length` (compose line 732 guard), plus data `visual:'none'` (§12.3) as belt-and-braces. `.ev-sheet .esub` 20→**22px**, color `#645B4F`→`#4F473D`. `.ev-rows .r` 23→**25px**, `b{min-width:170px}`→**190px**. Tapes: remove the two absolutely-positioned `.tape` divs (lines 725–726); add one tape as child of `.ev-sheet`: `right:64px; top:-16px; rotate:-4deg; width:118px; height:32px; background:#D9C79E; opacity:.9; z-index:5`. Notes: `.ev-note.n1{right:18px; top:58px}`, `.n2{left:18px; bottom:52px}`, `max-width:248px`→**232px**, font 21→**22px** (notes now *touch* the sheet edge). Add red-pencilled underline to the «همان قبلی» row value: `.ev-rows .r span.hl{text-decoration:underline wavy `#B23A12` 3px; text-underline-offset:6px}` — episode-specific artifact replacing generic tape #2.

**04 Compare:** CSS selector fix in zine style: `.cmp-col.right .cmp-row.bad` → **`.cmp-col.left .cmp-row.bad`** (DOM-left = screen-right in RTL = the bad column when `bad` marks `a`-values; verify against `compareSlide` lines 749–759 at integration — the invariant is: *pink must land on «ورودی فوریِ ناقص»*). `.cmp-verdict:before{content:'✕'}` → **`content:'✓'`** in Shabnam 700, or remove entirely (preferred: remove — verdict bar is already vermilion). `.cmp-ghost{display:none}` for this episode. `.cmp-grid{flex:1}` → **`flex:none; height:auto`**; `.cmp-row` 22→**25px**, padding 13→**18px 0**, `.k` 19→**21px**; column padding-bottom 22→**26px**. `.cmp-note` 23→**24px**, color `#4F473D` *(keep)*.

**05 Root:** `.root-statement` 64px Lalezar *(keep size; new shorter copy §12.5)*. `.root-map{margin-top:44px}`. Insert above `.root-nodes` a blanks strip (new markup, per-episode): flex row, 4 boxes `flex:1; height:64px; border:2px dashed #171512; background:#FBF5EA`, each centred Shabnam 700 22px ink label + vermilion «؟»: `نسخه؟` / `رنگ و فرم؟` / `سؤال فایل؟` / `تحویل؟` — fills the void with the episode’s actual diagram. `.rnode .s` 20→**22px**; `.rnode .n` per global numeral rule. `.root-verdict` 62px *(keep; new text §12.5)*, margin-top 14→**20px**.

**06 Cost:** `.cost-grid{grid-template-columns:.85fr 1.15fr}`; `.cost-impacts` padding 18px 22px→**26px 28px**; `.imp` 25→**24px**, lh 1.6, padding 10→**16px 0**; manual breaks: impacts[1] → `مسئول تحویل تا آخرین لحظه<br>معلوم نبود`, impacts[2] → `استرس به تکنسین و پذیرش<br>منتقل شد`. `.cost-lead` 31→**33px**, lh 1.9. `.cost-word` text-shadow `5px 5px 0 rgba(244,237,223,.16)` → **`3px 3px 0`** (dot-of-ج stops reading as a separate chip). `.cost-note{margin-top:44px}` (was auto) + font 26px *(keep, where new text §12.6)*. Add bottom form-strip (same dashed-box markup as slide 05 strip, height 88px, ink-on-transparent: border `2px dashed rgba(244,237,223,.55)`, labels cream Shabnam 700 24px: `نسخه`/`رنگ و فرم`/`سؤال فایل`/`تحویل`) — fills black void with story, not decoration.

**07 Rule:** `.rule-statement` 106px→**92px**, lh 1.24→1.3, manual break: `فوری یعنی<br>واضح، نه ناقص.` (renderer: accept `\n`→`<br>` in statement, or split data field at integration). `.rule-points{margin-top:40px}` (was auto); add sweep underline div under statement: `width:520px; height:8px; background:#E4491F; transform:rotate(-1deg); margin-top:10px`. `.rule-point .pd` 23→**25px**, lh 1.65→1.7. `.stamp-ink`: attach — `position:absolute; left:40px; top:44px` relative to `.slide` (kicker row), rotate 3→**−3deg**; or delete. Preferred: attach (stamp = episode motif, currently floating opposite the kicker).

**08 Morvariz:** render `m.label` («در Morvariz») as kicker text Shabnam 700 24px ink + «· پروندهٔ ۰۰۳»; remove hardcoded English kicker for this episode (compose line 825 — integrator: gate on `ep.morvariz.label`). `.mv-ghost` content `RECORD` → **`۱۷:۵۰`**, font Shabnam 700, size 190→**150px**, `left:24px; bottom:430px`, opacity .28→**.18**, stroke vermilion 2px. `.mv-ledger{margin-top:36px}` (was auto); insert timeline strip above ledger: horizontal ink line 3px, 4 dots vermilion 14px, labels Shabnam 700 20px ink on paper chips: `۱۷:۵۰ ثبت` / `۱۷:۵۲ تکمیل` / `۱۷:۵۵ تولید` / `۱۸:۰۵ تحویل` + trailing demo chip `دادهٔ نمایشی` 18px `#B23A12` — carries the evidence boundary at readable size. `.mv-row .txt` 22→**24px**; `.mv-row .who` 22→**24px**.

**09 Bench:** `.bench-title` manual break: `قبل از قبول سفارش فوری، این چهار<br>جواب را بگیر.` (64px *(keep)*). `.bench-punch{display:none}` (confetti dots). `.bench-foot .bar` height 34→**22px**, opacity .55. Re-enable halftone for bench page only: `.z-bench .halftone{display:block; position:absolute; left:0; bottom:90px; width:320px; height:180px; background-image:radial-gradient(rgba(23,21,18,.35) 2px, transparent 2.4px); background-size:14px 14px}` + time ghost behind card: Shabnam 700 120px, cream stroke 2px, opacity .18, `left:36px; bottom:120px; transform:rotate(-6deg)`, content `۱۷:۵۰`. Card, tape, checkboxes, items 28px *(keep all)*.

**10 Closing:** `.close-quote` 92→**84px**, lh 1.24→1.3, manual break `کار فوری از<br>وضوح شروع می‌شود.` (new text §12.10). `.close-cta{margin-top:28px}`, 28→**30px** *(keep cream, right border)*. Add stamp below CTA: class `stamp` text `پروندهٔ ۰۰۳ بسته شد`, Shabnam 700 24px, background `#E4491F`, color `#171512`, rotate −3deg, shadow `4px 4px 0 #FBF3E4`, margin-top 48px — ink-on-vermilion passes (≈4.6:1). `.close-ghost` 236→**150px**, `left:24px; bottom:170px`, opacity .42→**.25** (M no longer clipped; brand block then reads once). `.close-bottom{margin-top:44px}` (was auto). `.close-next b` 39px Lalezar *(keep — Latin A1/A2 inside Lalezar at 39px is legible; do not shrink)*.

## Caption audit (fa)

Current fa caption (draft lines 160–169; identical text in `case-room-data.cjs` line 365):

> ساعت ۱۷:۵۰، کلینیک تماس می‌گیرد: «تا امشب لازم داریم.» سفارش ثبت می‌شود، ولی چهار چیز خالی است: نسخهٔ نهایی تأیید نشده، رنگ و فرم با «همان قبلی» توضیح داده شده، سؤال‌های فایل بی‌جواب‌اند و تحویل‌گیرنده فقط «یک نفر» است. ¶ وقتی کار با حدس شروع شود، همان حدس‌ها وسط تولید برمی‌گردند: تغییر رنگ می‌رسد، مسئول تحویل عوض می‌شود و دوباره‌کاری از راه می‌رسد. عجله فقط تاریخ را جلو انداخت؛ وضوح بود که کار را جلو برد. ¶ قبل از قبول سفارش فوری چهار جواب را بگیر: نسخهٔ نهایی و تأییدکننده، کد رنگ و عکس مرجع، جواب ابهام‌های فایل، و مسئول و روش و زمان تحویل. این‌ها را روی همان پرونده بنویس. ¶ در Morvariz اولویت فوری فقط وقتی آزاد می‌شود که ورودی کامل باشد. کارت میز اسلاید آخر را ذخیره کن تا وقت سفارش فوری دنبالش نگردی.

**Strengths:** first line is a concrete hook (time + quoted demand) that earns the tap; no markdown, no emoji rows, no hashtag wall; causality is expanded, not just repeated; ends with one action (save); three hashtags (`#Morvariz #اتاق_پرونده #مدیریت_لابراتوار`) — house style, keep unchanged.
**Defects:**
1. **Wrong slide reference (factual):** «کارت میز اسلاید آخر» — bench card is slide **09**, last slide (10) is the closing quote. A saver following the instruction finds nothing to save. Same error exists in en/ar/de drafts («last slide» / «Letzten Slide») — integrator must fix all four locales, not just fa. (de additionally says «Werkbankkarte der letzten Slide» — wrong slide *and* gender.)
2. «عجله فقط تاریخ را جلو انداخت؛ وضوح بود که کار را جلو برد» — forced جلو انداخت/جلو برد wordplay, same calque family as slide 06 lead; also a staged contrast.
3. Paragraph 2 is a rule-of-three parallel list («تغییر رنگ می‌رسد، مسئول تحویل عوض می‌شود و دوباره‌کاری از راه می‌رسد») — triplet default flagged in the playbook.
4. Paragraph 3 repeats slide 09’s checklist almost verbatim (caption should expand, slides summarize).
5. **No visible demo label in the caption text itself.** The `disclaimers.fa` field exists in the draft, but the publishable caption text carries no «نمایشی» marker, and the slide rail demo label is 16px (see cross-cutting). Add one plain sentence.
6. Terminology: «تحویل‌گیرنده فقط یک نفر است» perpetuates the recipient/owner conflation fixed in §12.3.

**Revised fa caption (publish-ready; hashtags unchanged, appended by pipeline):**

> ساعت ۱۷:۵۰، کلینیک زنگ می‌زند: «تا امشب لازم داریم.» پذیرش سفارش را ثبت می‌کند، اما نسخهٔ نهایی تأیید نشده، رنگ و فرم فقط «همان قبلی» است، سؤال‌های فایل مانده و مسئول تحویل هنوز معلوم نیست.
>
> کار که با حدس شروع شود، وسط تولید دیر می‌فهمی چه چیزی را حدس زده‌ای: رنگ برمی‌گردد، تحویل‌گیرنده معلوم نیست کیست و کار از اول شروع می‌شود. (این پرونده نمایشی است؛ ساعت‌ها و اسم‌ها ساختگی‌اند.)
>
> قبل از قبول سفارش فوری، همین چهار جواب را روی پرونده بنویس: نسخهٔ نهایی را چه کسی تأیید کرده، رنگ و فرم با کدام کد و عکس مرجع آمده، سؤال فایل چه جوابی دارد، و تحویل با چه کسی است، با چه روشی و چه ساعتی می‌رسد.
>
> در Morvariz سفارش فوری وقتی جلو می‌افتد که ورودی‌اش کامل باشد. اسلاید ۹، کارت میز را ذخیره کن تا دفعهٔ بعد که تماس ۱۷:۵۰ آمد، همان‌جا پیداش کنی.

Alt-text repairs for the draft (exact):
- Slide 03 alt OLD: `سند ۱ — سفارش فوری، اطلاعات نصفه: فرم نمایشی — بدون اطلاعات بیمار` → NEW: `سند ۱ — سفارش فوری، اطلاعات ناقص: نسخهٔ تأییدشده ندارد، رنگ و فرم «همان قبلی»، سؤال‌های فایل بی‌جواب، مسئول تحویل معلوم نیست. فرم نمایشی — بدون اطلاعات بیمار.`
- Slide 09 alt OLD: `کارت میز: قبل از قبول سفارش فوری، این چهار جواب را بگیر.` → NEW: `کارت میز: قبل از قبول سفارش فوری، این چهار جواب را بگیر: نسخهٔ نهایی و تأییدکننده، کد و عکس مرجع رنگ و فرم، جواب سؤال فایل یا اسکن، مسئول و روش و ساعت تحویل.`

## Top-5 must-fix (in order)

1. **Slide 03 de-duplication + four-blanks consistency** — `visual:'none'` (§12.3/§13-03), rows[0]→سؤال‌های فایل, rows[1].v→ندارد, rows[3].k→مسئول تحویل. Until this ships, the hero evidence slide contradicts itself in print.
2. **Slide 04 highlight inversion + verdict ✕** — pink must land on «ورودی فوریِ ناقص», positive verdict must not carry ✕, ghost Persian deleted, 4th compare row added (§12.4/§13-04). Currently the slide teaches the opposite of its lesson.
3. **Kill the voids** — remove `margin-top:auto` pinning on 01/02/05/07/08/10 (+06 note) and insert the specified episode-specific strips (blanks boxes 05/06, timeline 08, stamp 10, promoted clock 01). This is the difference between “editorial zine” and “template with Persian text”.
4. **Typography system pass** — manual Persian breaks at every widow listed (§12/§13 per slide: 01 نمی‌کند, 05 شود, 06 شد/نبود/شد, 07 ناقص/شوند, 10 می‌شود split); numerals <40px to Shabnam 700; hero times to Shabnam 700; vermilion text → `#B23A12`; cream-on-vermilion restricted to ≥43px; Morvariz pills → ink.
5. **Caption truth + demo label** — «اسلاید آخر»→«اسلاید ۹» in fa *and* en/ar/de, add the نمایشی sentence, adopt revised caption above (§Caption). One-line factual error in the only text every viewer reads.

## Honest blockers / limits of this audit

- No re-render was performed (freeze). All §13 values are specified against current CSS class names/sizes in `case-room-zine-style.cjs` and builder lines in `compose-case-room.cjs`; the integrator must re-render CR-003 and re-inspect all 10 slides full-size before upload, per SKILL.md §5.
- `validate.mjs` and `slop-audit.mjs` were not run in this audit; their pass/fail is unclaimed. Main agent must run both on the revised draft (fa changes above touch caption length/structure; hashtag count unchanged at 3).
- Contrast ratios are calculated from hex values in the stylesheets, not measured from the JPEGs (grain overlay `multiply` at .16 will shift them slightly; direction of every prescription survives that shift).
- Phone legibility is extrapolated from 1080px renders; no device screenshot was taken. The 16–22px microcopy flagged here should be confirmed on a real feed-width preview at integration.
- Slide 08’s 15-minute turnaround is retained as story clock with a visible demo label (§13-08) rather than softened times; if the integrator prefers, soften ۱۸:۰۵→`همان شب` in data — but do not ship the times unlabeled.
