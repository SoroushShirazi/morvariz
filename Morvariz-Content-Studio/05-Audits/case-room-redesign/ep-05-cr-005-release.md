# CR-005 «ترخیص با یک هشدار» — Obsessive Anti-AI-Slop Redesign Audit (Agent 05/20)

- Episode: `cr-005-release` · id `2026-12-28-case-room-005-release` · Vol 1 vermilion · 10 slides, 1080×1350
- Evidence read: all 10 JPGs in `Morvariz-Content-Studio/03-Processed-Assets/posts/fa/case-room/cr-005-release/` (01.jpg–10.jpg, read individually at full size); entry lines 504–626 of `Morvariz-Content-Studio/00-Brand-System/templates/case-room-data.cjs`; draft `tools/social-studio/content/drafts/2026-12-28-case-room-005-release.json`; `.agents/skills/anti-slop-instagram/SKILL.md`; `.agents/skills/anti-slop-instagram/references/anti-slop-playbook.md`; skimmed `compose-case-room.cjs` (frame/vol logic, lines 33–37, 566–583) and `case-room-zine-style.cjs` lines 1–225 (Lalezar/Shabnam faces, palette, all per-slide sizes).
- Shared files were read-only. Nothing here was edited, rendered, staged, validated, or committed by this agent. Font sizes quoted below are the rendered CSS values in `case-room-zine-style.cjs` unless marked “rendered”.

## Overall verdict: REVISE BEFORE PUBLISH — strong idea, templated execution, three factual blockers

The one idea («ترخیص یک تصمیم است» — an open warning must stay on the decision, named and reasoned) is specific, lab-true, and correctly labelled نمایشی/ساختگی on every footer. That is the anti-slop core and it survives. The zine system itself (newsprint `#F3EBDD`, ink `#171512`, paper `#FBF5EA`, vermilion `#E4491F`, Lalezar display + Shabnam body, torn/tape collage, hard offset shadows) is genuinely distinct from the generic screenshot+card template the skill forbids.

What breaks publish-readiness is not the system but this episode’s execution of it:

1. **Factual contradictions rendered on-slide** — Slide 3 title «بررسی‌ها کامل» contradicts the cover/gauge «۷/۸»; Slide 3 rows claim both «تأیید نهایی: در انتظار تصمیم» and «تصمیم ثبت‌شده: آماده با هشدار» at once; the caption points the saver to «کارت میز آخر» when the bench card is slide 9 of 10.
2. **Semantic colour inversion on Slide 4** — the pink “bad” fill `#F7D3C4` lands on the *good* column (ترخیص با هشدار ثبت‌شده, red text), while the bad column (پنهان) renders clean cream. A viewer learns the opposite of the verdict.
3. **Cover bottom is clipped** — the black stamp «پروندهٔ ۰۰۵ · اتاق پرونده» is cut by the bottom rail (`.cover-stamp{bottom:-14px}`), and «سند مصور · دادهٔ نمایشی» micro-copy collides with the fact-sheet edge.

Below those blockers, the dominant AI tell is **intra-episode repetition**: identical masthead/footer rails on all 10 slides, top-pinned statement + bottom-pinned content with a 35–55% empty middle on slides 02, 05, 06, 07, 08, 10, identical hard shadows (5–14px) and ±1–2° rotations on every card, and the same generic warning-triangle/gauge/clock SVGs reused smooth-vector-perfect. The skill requires series stability *between* episodes and variation *within* an episode (“do not repeat the same slide anatomy consecutively” — playbook §4). This episode repeats one anatomy six times. Persian joins/ZWNJ and digit policy are, by contrast, clean (see §Typography); the failures are copy logic, anatomy, and micro-type size — all fixable without touching the renderer’s look.

**Do not publish as-is. Publish after the Top-5 fixes (§10) and a re-render visual check.**

### AI-tell severity per slide (0 = none, 1 = low, 2 = medium, 3 = high)

| Slide | Beat | Severity | One-line reason |
|---|---|---:|---|
| 01 | Cover | 2 | Fact-sheet + gauge + clipped stamp; huge dead middle; hook verb broken |
| 02 | Cold open ۲۰:۰۵ | 2 | Clock hands disagree with ۲۰:۰۵; 45% vermilion void; pinned strips |
| 03 | Evidence card ۷/۸ | 2 | «کامل» contradicts ۷/۸; rows contradict each other; floating tape |
| 04 | Comparison | 2 | Bad-pink inverted onto good column; ghost text clipped; orphan breaks |
| 05 | Cause map | 3 | 4 identical boxes pinned to bottom + 50% void + verdict duplicated on 07 |
| 06 | Cost poster | 2 | Best poster beat, but 55% black void; abstract passives in card |
| 07 | Rule | 3 | Rule-of-three imperatives; statement repeated from 05; «را» orphan break |
| 08 | Morvariz ledger | 2 | English RECORD ghost; calque «خوانده می‌شود»; 35% void above ledger |
| 09 | Bench card | 1 | Strongest save asset; voids top/bottom and double-negative item only |
| 10 | Closing | 2 | «X است، نه Y» staging ×3 in episode; CASE ROOM ghost clipped; void |

## Typography — what the renderer gets right and wrong

**Correct (verified on JPGs + `case-room-zine-style.cjs`):**

- Headlines are Lalezar (`.cover-title` 132px, `.scene-time` 214px, `.cost-word` 236px, `.rule-statement` 106px, `.bench-title` 64px, `.close-quote` 92px) with Shabnam 400/500/700 body — the exact pairing SKILL.md mandates. Lalezar joins render natively joined; no letter-spacing is applied to Persian (`.slide .d1…{letter-spacing:0}`, Shabnam forced `letter-spacing:0`) so no join breakage. Latin micro-labels are the only tracked text (`.mast` 27px `.01em`, `.cover-art .art-index` 15px `.06em`) and they contain only Latin — correctly isolated per playbook §6.
- ZWNJ joins render correctly throughout: نمی‌خواست, می‌شود, ثبت‌شده, تصمیم‌گیرنده, به‌جای, پاک‌کردن, باقی‌مانده all show the expected half-space gap in Shabnam; no letter is separated, no join is wrongly fused. The one ZWNJ-adjacent failure is grammatical, not typographic (Slide 01 «دیده‌اش», §Slide 01).
- Digits: Persian digits inside Persian sentences everywhere (۰۰۵, ۷/۸, ۱۰ اسلاید, ۲۰:۰۵, ۱۹:۴۰/۱۹:۵۲/۲۰:۰۶, ۰۱–۰۴, folio ۱۰/۱…۱۰/۱۰). Latin digits appear only inside isolated codes (`CR-005`, `CR-005 / 10 EXHIBITS`) — correct bidi hygiene. Exception: Slide 01 art-index mixes Latin `10` beside Persian rows; harmless there because it is a sealed Latin label, but it is the only inconsistency.
- Hamza forms (تأیید, پروندهٔ) render in Shabnam; at full size the ؤ/ٔ dots are legible. At thumbnail they vanish — acceptable for body copy, not acceptable where the hamza carries a label at 19–20px (see below).

**Wrong:**

- **Sub-minimum body sizes.** SKILL.md floor is body ≥22–30px at 1080px. Rendered below floor: fact-sheet rows 20px, `.ev-sheet .esub` 20px `#645B4F`, `.cmp-row .k` 19px, `.rnode .s` 20px `#5C5448`, `.rule-foot span` 19px, `.mv-row .t` 19px, `.mv-row .pill` 17px, `.bench-foot span` 19px, `.rail-bottom` 16px, `.case-tag` 19px `#6B6254`, `.close-next span` 18px `#BDB2A2`. At phone width (~390px display of a 1080px slide, scale ≈0.36) 17–20px renders at ≈6–7px effective — unreadable. Every one of these is load-bearing copy (times, labels, footers), not decoration.
- **Contrast under floor for small vermilion/muted text.** Vermilion `#E4491F` kickers at 22px on newsprint, muted `#6B6254/#645B4F` labels at 19–20px on `#F3EBDD/#FBF5EA`, and `#9E2A0E` on `#F7D3C4` (Slide 04 pink rows) are borderline-to-failing for normal-size text. Large display text in the same colours is fine. Fix by darkening the *small-text* tokens only (exact values in §Design fixes), keeping the display vermilion untouched.
- **Orphan line breaks** (each is a renderer auto-wrap, each needs a manual break or copy trim): Slide 04 both column titles break «ترخیص با هشدار / پنهان|ثبت‌شده» leaving the qualifier alone on line 2; Slide 06 lead strands «می‌شود.» alone on line 3; Slide 07 statement strands «را» at the start of line 2 («…نکن؛ تصمیم / را ثبت کن.»); Slide 08 statement breaks mid-phrase across 3 lines. Slide 10’s break («…است، نه / یک تیک.») reads as a deliberate poster break and is the only acceptable one.

**Data/renderer discrepancy (blocker for maintenance, not for the current JPGs):** `case-room-data.cjs` line 511 sets `accent: '#7FE0D4'` (mint teal) for this episode, but `compose-case-room.cjs` line 574/879 overrides with the Vol 1 vermilion whenever `ep._vol` exists, so the rendered JPGs are correctly vermilion and the data field is dead. Anyone editing `accent` expecting a colour change will see nothing; anyone removing the vol override in future will silently flip this episode mint. The audit treats vermilion as truth (as rendered) and flags the dead field as a must-note for whoever applies fixes.

## Slide-by-slide findings

### Slide 01 — Cover · Severity 2

Rendered: eyebrow «— کنترل کیفیت و ترخیص · پروندهٔ ۰۰۵», Lalezar title «ترخیص با یک هشدار» 132px ink on newsprint, vermilion hook strip (28px Shabnam 500, cream, rotate −1.2°, hard shadow), fact-sheet bottom-left (rotate 2°), gauge art bottom-right (۷/۸ in orange ring + warning triangle), `CR-005 / 10 EXHIBITS` tag.

- **Thumbnail hook: half-works.** Title + vermilion strip read instantly at feed size — good. But they occupy only the top third; the middle ~40% of the cover is empty newsprint and the bottom third is small print (fact rows 20px, art caption 16px). At thumbnail the eye lands on title, then falls off a cliff. A cover must promise the payoff (۷/۸ + ⚠) at the same visual weight as the title; here the gauge is 392px wide but its «۷/۸» is small inside a thin ring and the triangle is thin-stroke. Enlarge the numeral, shrink the dead middle (§Design fixes).
- **Clipping defect:** `.cover-stamp` at `bottom:-14px` is sliced by `.rail-bottom`; rendered stamp text is half-cut and collides with «سند مصور · دادهٔ نمایشی». This is the first thing a careful viewer sees wrong. Severity-raising because it signals unrendered/unchecked output.
- **Copy error:** hook «کسی نمی‌خواست دیده‌اش.» — «دیده‌اش» (seen-it, past participle + clitic) cannot complete «نمی‌خواست». Motivated Persian: «کسی نمی‌خواست ببیندش» or «کسی نمی‌خواست دیده شود». The rendered ZWNJ in «دیده‌اش» is typographically fine; the grammar is not. This is the cover line — it must be perfect.
- **Fact-sheet redundancy:** rows ژانر/سندها/وضعیت/سری repeat the eyebrow, the footer disclaimer («دادهٔ نمایشی · سناریوی ساختگی»), and the masthead. Deletion test (playbook §2): deleting ژانر and سری rows loses nothing. The sheet exists on every episode identically — template tell.
- Generic smooth-vector gauge + triangle identical in shape language to Slide 03’s mini-gauge (texture-less perfect circle, perfect triangle). The zine rough-filter (`feTurbulence` displacement, compose line 566) is applied to SVG wrap but the gauge reads vector-clean at this size — sameness, not roughness, is what shows.

### Slide 02 — Cold open «۲۰:۰۵» · Severity 2

Rendered: full vermilion field, Lalezar time 214px cream, thin-stroke clock left, lead card cream (30px Shabnam), place pill «اتاق کنترل کیفیت», three dialogue strips pinned bottom (third strip ink-filled).

- **Clock disagrees with the time.** The rendered clock hands show roughly 7:20; the headline says ۲۰:۰۵ (8:05 PM → hour hand ≈242.5°, minute hand pointing at 1). Viewers who notice read it as AI carelessness; viewers who don’t notice still absorb “generic clock icon” (playbook §3: unstyled icon-library look). Either draw 20:05 correctly or remove the clock (deletion test passes trivially — nothing is lost).
- **Pinned anatomy:** time top, dialogue bottom, 45% empty vermilion middle. This exact top/bottom pin recurs on 05, 07, 08, 10. Within-episode repetition is the episode’s main AI tell.
- Lead copy is the episode’s best Persian: «کار به مرحلهٔ ترخیص رسیده. مغایرت بزرگی نیست، اما یک هشدار تولید باز است.» — concrete, spoken-professional, no banned lexicon. One clunk: «هشدار باید روی خود تصمیم بماند» (“the warning must stay on the decision itself”) — «روی خود تصمیم» is calque-ish; «کنار تصمیم ثبت شود» says the same thing in lab Persian (replacement in §Text fixes).
- Dialogue strips: who-labels (مسئول کیفیت / مدیر فنی, vermilion underlined 20px) + lines in 27px Shabnam read well on phone. The staggered right-indents (0/36/72px) and rotations (−.5°/.7°/−.3°) are the *same* stagger values every episode will use — deterministic “randomness.”
- Contrast: cream `#FBF3E4` on vermilion for the 214px time is fine (display size); the kicker «شروع پرونده · شب» at 22px in `acc-fg` at .9 opacity on vermilion is borderline — small vermilion-on-cream inverse, acceptable only because it is a kicker, not body.

### Slide 03 — Evidence «۷/۸» · Severity 2

Rendered: stamp «آماده با هشدار», sheet «بررسی‌ها کامل، یک هشدار باز» (58px Lalezar), subtitle «کارت نمایشی — بدون اطلاعات بیمار» 20px muted, gauge band «۷ بررسی تأیید / ۱ هشدار باز — پنهان نمی‌شود», four key-value rows, two black note chips, two beige tape rectangles floating in the newsprint field.

- **Blocker contradiction #1:** title «بررسی‌ها کامل» vs cover «هفت بررسی از هشت» vs gauge «۷/۸». کامل means complete; 7/8 is explicitly incomplete. The episode’s entire point is “not complete — do not tidy it away,” so the title argues against the thesis. Must become «هفت بررسی تأیید شده، یک هشدار باز».
- **Blocker contradiction #2:** row 3 «تأیید نهایی | در انتظار تصمیم» and row 4 «تصمیم ثبت‌شده | آماده با هشدار» cannot both be true in the same instant. If registration is pending, readiness cannot already be recorded as «آماده با هشدار». The story beats (02 dialogue, 08 ledger) resolve this at ۲۰:۰۵ — the evidence card is presumably *before* that decision, so row 4 must read as pending. Fix in §Text fixes.
- **Floating tape:** both tape rects sit detached in empty field, touching nothing. Tape that tapes nothing is pure decoration and reads as generated collage (playbook §4 load-bearing test: delete → nothing lost). Tape must overlap the sheet edge.
- Note chip 2 «پنهان‌کردن هشدار برای زیبایی صفحه ممنوع» — «ممنوع» (forbidden) overclaims the rule (the rule is “record it,” not a ban) and «زیبایی صفحه» (“page beauty”) is the vaguest phrase in the episode. Keep chip 1 (it carries the rule), rewrite chip 2 or delete it.
- Vertical rhythm: sheet occupies the middle band; top third and bottom third are empty newsprint except stamp/chips. Same dead-field problem as the cover, mirrored.

### Slide 04 — Comparison «دو نوع ترخیص» · Severity 2

Rendered: two columns (right in RTL: «ترخیص با هشدار پنهان / تیک خاموش»; left: «ترخیص با هشدار ثبت‌شده / تصمیم روشن»), three label/value rows each, ≠ badge centre, vermilion verdict strip, note line below, giant outlined ghost words (تیک خاموش / تصمیم روشن) clipped at each column’s bottom.

- **Blocker: bad-pink inverted.** CSS paints `.cmp-col.right .cmp-row.bad` pink `#F7D3C4` with red `#9E2A0E` values. In the RTL render, the column landing on the visual left (ثبت‌شده, the *good* behaviour) carries the pink/red treatment, and the پنهان column renders neutral. Whether the cause is DOM-order vs visual-order, the JPGs show good=painted-bad. This must be flipped so پنهان carries pink/red and ثبت‌شده carries neutral + vermilion emphasis. No copy change can compensate for inverted colour semantics.
- Ghost words at 190px outline are cropped by the column bottoms (letters sliced mid-stroke) — reads as a render overflow, not as intentional bleed (compare Slide 10 ghost, also cropped). Either inset them fully or remove them; cropped-outline is the classic template tell.
- Column titles orphan-break (qualifier alone on line 2) because `h3` is 43px in a ~430px column. Shorten titles in copy or drop to 40px with `word-break` control — see §Design fixes.
- Verdict copy is strong and specific: «هشدار پنهان، ریسک را به مرحلهٔ بعد منتقل می‌کند». Note copy is the episode’s weakest sentence: «ترخیص یعنی پذیرش آگاهانهٔ وضعیت، نه تیک خاموش کردن همه‌چیز.» — «تیک خاموش کردن همه‌چیز» word order scrambles the object/verb (natural: «همه‌چیز را تیک‌زدن»), and the «یعنی X، نه Y» frame is the third use of the not-X-but-Y staging pattern in one episode (Slides 04 note, 07 verdict-echo, 10 quote). Playbook §5b flags exactly this shape; three uses in 10 slides is a pattern, not a sentence.
- Row labels at 19px `#645B4F` fail the size floor; values at 22px bold pass. Half of each column below row 3 is empty cream before the ghost words — the columns are twice as tall as their content.

### Slide 05 — Cause map · Severity 3

Rendered: statement 64px Lalezar («فشار تحویل باعث شد هشدار به‌جای ثبت‌شدن، از صفحه حذف شود.»), four node boxes pinned to bottom (۰۱ بازرسی → ۰۲ هشدار تولید → ۰۳ ترخیص شتاب‌زده [vermilion, broken] → ۰۴ تحویل), break-band below, vermilion verdict 62px.

- **Highest template tell in the episode.** Four identical bordered boxes in a perfect row, identical padding/min-height, numbers in identical corners, arrows as text glyphs (←, ×). Nothing about the *shape* encodes causality except the one vermilion fill. A perfect 4-box row with a 50% empty field above it is the “textbook diagram” the playbook’s inversion test kills: any workflow could be pasted into these boxes.
- Causality muddle: the red × sits between node 02 and 03, but node 03’s sub already says «هشدار پنهان شد» — the break visually precedes the node that contains the break. The arrow 03→04 then implies پنهان‌شدن *causes* تحویل directly, skipping the missing ثبت دلیل that the break-band correctly names. Move the break marker into node 03 (cracked border / torn corner) and let arrows run unbroken 01→02→03→04 with the break-band naming the gap.
- Statement Persian is good («به‌جای ثبت‌شدن» ZWNJ correct, concrete verb «حذف شود»). Break-band copy «بین هشدار و تصمیم، ثبت دلیل و مسئولیت جا افتاد» is natural lab speech — the best line on the slide.
- **Duplication:** verdict «هشدار را پاک نکن؛ تصمیم را ثبت کن.» is word-identical to Slide 07’s statement. Two consecutive-beat slides (05, 07) carrying the same 7-word slogan means one of them carries no new beat (playbook Load-bearing test). Differentiate (replacements in §Text fixes): 05 keeps the causal verdict, 07 keeps the imperative rule.
- Node subs at 20px fail the floor; labels at 38px Lalezar pass easily — the slide is simultaneously too big and too small.

### Slide 06 — Cost poster «ریسک پنهان» · Severity 2

Rendered: ink field, Lalezar «ریسک پنهان» 236px vermilion, short vermilion rule, cream lead right, rotated cream impacts card left (three bullets), note «شفافیت = تصمیم قابل دفاع» pinned bottom.

- **Best thumbnail beat after the cover.** Two-word vermilion display on ink is exactly the poster moment a cost slide needs; Lalezar پ/ی dots render large and unmistakable. Keep the word, keep the size.
- Lead widow: «می‌شود.» stranded alone on line 3 (right-aligned). One-word widow on the poster line is a visible flaw at full size. Fix by max-width/break control, not by rewriting good copy.
- Impacts bullets are the most abstract Persian in the episode: «تصمیم از پشتوانهٔ روشن محروم شد» (bureaucratic passive, «پشتوانهٔ روشن» is a noun-stack no technician says), «مسئولیت بین تیم‌ها گم شد» (acceptable), «بازگشت کار بعد از تحویل گران‌تر شد» (good, concrete). Rewrite bullet 1 to a observable behaviour (see §Text fixes). All three bullets are passives with شد — three same-shape sentences (playbook §5 rhythm check).
- 55% of the slide below the card is pure ink void; the note sits at the very bottom (same pinning anatomy). The poster earns a full-bleed moment; the void wastes it. Pull impacts + note up/distribute (§Design fixes) or add a halftone field — do not leave a black hole.
- Note «شفافیت = تصمیم قابل دفاع»: Latin `=` inside Persian, plus «قابل دفاع» corporate-procurement register. The equation is a nice poster device but the Persian should be spoken: «تصمیم روشن، دفاع‌پذیر است» or keep the device with Persian punctuation (see fixes).

### Slide 07 — Rule · Severity 3

Rendered: stamp «قاعدهٔ ثابت», statement 106px («هشدار را پاک نکن؛ تصمیم را ثبت کن.»), three rule points bottom (۰۱ ببین / ۰۲ نگه دار / ۰۳ بنویس), footer strip «CASE ROOM | اتاق پرونده · CR-005 · این اسلاید را نگه دار».

- **Rule-of-three + duplicate slogan = double slop flag.** ببین/نگه دار/بنویس is the canonical triple-imperative stack playbook §5 warns against as a *default rhythm*; combined with the statement already used verbatim on Slide 05, the slide reads as generated summary rather than a new beat. The points themselves are good (each maps to a real action); the *presentation* as a symmetric trio under a repeated slogan is the tell. Differentiate the statement (keep the slogan here, change Slide 05) and break the trio’s symmetry (stagger widths/alignments, §Design fixes).
- **Orphan «را»:** statement wraps «هشدار را پاک نکن؛ تصمیم / را ثبت کن.» — the object marker «را» opening line 2 is the single most visible typographic error in the episode. Manual break after «؛» fixes it instantly.
- Point 01 copy «همهٔ بررسی‌ها را از روی واقعیت‌های همان پرونده ارزیابی کن» is translated-English stiffness («از روی واقعیت‌های» calques “from the live facts”). Lab Persian: «همهٔ بررسی‌ها را از خودِ پرونده چک کن.» Point 02 «هشدار باقی‌مانده روی تصمیم بماند» repeats Slide 02’s calque «روی خود تصمیم» — fix once, apply twice.
- Save cue exists («این اسلاید را نگه دار») but at 19px in the footer strip — the episode’s second save trigger buried at sub-floor size. If Slide 09 is the save card, this footer should say so or be removed (two save cues dilute; see caption audit).

### Slide 08 — Morvariz ledger · Severity 2

Rendered: kicker «ONE CASE RECORD · CR-005 / MORVARIZ», statement 60px (3 lines), giant outlined Latin «RECORD» ghost left-clipped, ledger table (time / who / text / pill ×4), footer line.

- **Calque blocker (copy):** «ترخیص از بررسی‌های همان پرونده خوانده می‌شود» — “release is *read* from the checks” is English syntax in Persian words. No Persian speaker says a release is «خوانده می‌شود» from checks; they say it is سنجیده/ارزیابی می‌شود بر اساس. This is the Morvariz-capability sentence (the product claim) — it must be idiomatic. Replacement in §Text fixes. The same calque recurs in the caption (§Caption) — fix both or neither claim survives.
- English ghost «RECORD» on a Persian slide: the ghost-word device (also Slides 04, 10) is template furniture; in Latin it additionally breaks Persian immersion and is clipped at the left edge. Remove on fa slides or replace with Persian «سابقه» fully inset.
- Ledger is well-formed: Persian times (۱۹:۴۰, ۱۹:۵۲, ۲۰:۰۵, ۲۰:۰۶) in vermilion Shabnam 700, who/text/pill columns legible except pill 17px and time 19px (both sub-floor). Copy nit: «هشدار تولید باز علامت خورد» («the warning got marked») is clunky; «علامت‌گذاری شد» is the lab verb. «تصمیم و هشدار قابل ردیابی ماند» passive — acceptable as a ledger register note, but varies poorly after three passives. The 20:05→20:06 one-minute close (decision → traceable) is a nice specific detail — keep it; it is the anti-slop detail this slide needed more of.
- 35% void between statement and ledger (ghost zone). Ledger pinned low + statement pinned high = same anatomy as 02/05/07.

### Slide 09 — Bench card · Severity 1 (best slide)

Rendered: vermilion field, cream card rotated −1.6° (884px, 14px ink shadow), tape top-right, title 64px («قبل از زدن مهر ترخیص، این چهار خط را چک کن.»), four checklist rows (first row pre-ticked vermilion ✓, others empty boxes), barcode strip, footer «اتاق پرونده · پروندهٔ ۰۰۵».

- **This is the save asset and it works:** checklist form factor, tickable rows, tape/poster register, title in spoken lab Persian («مهر ترخیص», «چک کن» — finally the register the audience talks in). Keep the concept intact; fixes below are sizing/grammar only.
- Item 2 double negative «هشدارهای باز پنهان نشده‌اند» is hard to tick-check under time pressure (verify-four-negations fatigue). Checklist items must be positively verifiable: «هیچ هشدار بازی پنهان نشده» still negative but single-clause; better «هشدارهای باز روی پرونده دیده می‌شوند» (positive, observable). Item 3 lacks its copula («نوشته شده» vs items 1/4 «شده‌اند/است») — parallel grammar matters when a card is read at a bench (§Text fixes).
- Pre-ticked first row (✓) with three empty rows implies “step 1 done, rest not” — in a generic bench template that reads as unfinished form. Either tick none (pure template) or tick all as “correct state” — the mixed state confuses the save purpose. Recommend: no pre-tick; the vermilion ✓ is currently the loudest element on the card and says the wrong thing.
- Three orange dots top-centre: pure decoration, deletion-safe. Replace with «CR-005» code or remove.
- Top/bottom vermilion voids (~30% each) are forgivable on a bench card (card-as-object needs air) but items at 28px could go to 30px and card padding up — the card is the one slide where bigger type directly serves the save/share job. Barcode (repeating gradient) is identical furniture on every episode’s bench card — keep (series motif) but it must never be mistaken for a real code; at current rendering it is clearly decorative.

### Slide 10 — Closing · Severity 2

Rendered: ink field, kicker «پایان پرونده · ۰۰۵», quote 92px cream («ترخیص یک تصمیم است، نه یک تیک.»), vermilion rule, CTA right-bordered («این را برای مسئول کیفیت یا مدیر فنی لابراتوار بفرست.»), giant outlined «CASE ROOM» ghost clipped right/bottom, next-case line («پروندهٔ بعدی: تحویل بی‌امضا» vermilion 39px).

- Quote is memorable and true — and it is the «X است، نه Y» staging shape for the third time (04 note, 07 slogan frame, 10 quote). Once is a poster line; thrice is a tic. Keep it here (closing is where the shape earns its keep) and rewrite the Slide 04 note out of the shape (see fixes) so the episode uses it once.
- Share trigger is explicit and correctly addressed (مسئول کیفیت یا مدیر فنی لابراتوار — the two roles who can act). Good. But there is no save cue on the closing slide itself; a viewer landing on 10 from shares must swipe back to 09 to save. Add a quiet save cue next to the CTA (§Design fixes) — or accept that 09 must carry save alone and make the caption/camera point there accurately (caption currently mispoints, §Caption).
- Ghost «CASE ROOM» at 236px, `left:-18px`, clipped at right (final M sliced) and bottom — same cropped-ghost defect as Slides 04/08. Inset fully or drop; cropped outline reads as overflow error.
- 45% ink void mid-slide: quote top, ghost bottom, nothing between. Same pinning anatomy, sixth occurrence.
- Next-case hook («تحویل بی‌امضا») is concrete and forward-driving — good series craft. «لابراتوار» spelling is the standard variant; «لابراتور» is common Tehran speech but لابراتوار is defensible in print — no change required.

## Exact Persian text fixes (old → new)

Apply in `case-room-data.cjs` (and mirror in draft `texts.fa`/altTexts only via the normal regeneration path — this audit does not edit them). ZWNJ shown as ‌ (U+200C) between joined parts.

| # | Slide / field | Old (rendered) | New (exact replacement) | Why |
|---|---|---|---|---|
| T1 | 01 `coverHook` | «کسی نمی‌خواست دیده‌اش.» | «کسی نمی‌خواست دیده شود.» | Grammar: دیده‌اش cannot complete نمی‌خواست |
| T2 | 01 fact-sheet `وضعیت` value | «سناریوی نمایشی» | «دادهٔ ساختگی» | Footer already says «دادهٔ نمایشی · سناریوی ساختگی»; row must not duplicate word-for-word |
| T3 | 02 `scene.lead` tail | «هشدار باید روی خود تصمیم بماند و بعد تصمیم با نام تصمیم‌گیرنده ثبت شود.» | «هشدار باید کنارِ تصمیم ثبت شود و نامِ تصمیم‌گیرنده هم رویش بیاید.» | Removes calque «روی خود تصمیم»; spoken bench Persian |
| T4 | 03 `evidence.title` | «بررسی‌ها کامل، یک هشدار باز» | «هفت بررسی تأیید شده، یک هشدار باز» | Kills کامل vs ۷/۸ contradiction (Blocker #1) |
| T5 | 03 `evidence.rows[3]` (تصمیم ثبت‌شده) | «آماده با هشدار» | «ثبت نشده — در انتظار تصمیم» | Kills row3/row4 simultaneity (Blocker #2); card pre-dates ۲۰:۰۵ decision |
| T6 | 03 `evidence.notes` chip 2 | «پنهان‌کردن هشدار برای زیبایی صفحه ممنوع» | «هشدار را برای تمیزیِ صفحه پنهان نکن» | Bans vague «زیبایی صفحه ممنوع» overclaim; imperative matches bench register |
| T7 | 04 `compare.note` | «ترخیص یعنی پذیرش آگاهانهٔ وضعیت، نه تیک خاموش کردن همه‌چیز.» | «همه‌چیز را تیک بزنی ترخیص نشده‌ای؛ وضعیت را معلوم کن، بعد تصمیم بگیر.» | Fixes scrambled word order + removes 2nd «نه Y» staging use (keep the shape for Slide 10 only) |
| T8 | 05 `root.verdict` | «هشدار را پاک نکن؛ تصمیم را ثبت کن.» | «هشدارِ باز را با دلیل ثبت کن، بعد ترخیص کن.» | De-duplicates Slide 07 statement; 05 keeps causal job, 07 keeps imperative rule |
| T9 | 06 `cost.impacts[0]` | «تصمیم از پشتوانهٔ روشن محروم شد» | «دلیلِ ترخیص روشن نیست که چه کسی تصمیم گرفت» | Kills bureaucratic passive + noun-stack «پشتوانهٔ روشن»; observable behaviour |
| T10 | 06 `cost.note` | «شفافیت = تصمیم قابل دفاع» | «تصمیمِ روشن، دفاع‌پذیر است» | Spoken Persian; drops Latin `=` + procurement register (device intentionally sacrificed for naturalness) |
| T11 | 07 `rule.points[0].text` | «همهٔ بررسی‌ها را از روی واقعیت‌های همان پرونده ارزیابی کن.» | «همهٔ بررسی‌ها را از خودِ پرونده چک کن.» | Kills «از روی واقعیت‌های» calque; matches Slide 09 «چک کن» register |
| T12 | 07 `rule.points[1].text` | «هشدار باقی‌مانده روی تصمیم بماند، حتی اگر تحویل فوری باشد.» | «هشدارِ باقی‌مانده کنارِ تصمیم بماند، حتی اگر تحویل فوری باشد.» | Same calque fix as T3, applied consistently |
| T13 | 07 `rule.points[1].title` | «نگه دار» | «باقی نگه دار» | Imperative needs its object; trio ببین/باقی نگه دار/بنویس scans without symmetry tic |
| T14 | 08 `morvariz.statement` | «ترخیص از بررسی‌های همان پرونده خوانده می‌شود و هشدار باز، جای خودش را روی تصمیم نگه می‌دارد.» | «ترخیص بر اساسِ بررسی‌های همان پرونده سنجیده می‌شود و هشدارِ باز کنارِ تصمیم می‌ماند.» | Kills «خوانده می‌شود» calque (product claim must be idiomatic) + T3 calque |
| T15 | 08 `morvariz.rows[1].text` | «هشدار تولید باز علامت خورد» | «هشدارِ تولیدِ باز علامت‌گذاری شد» | Lab verb; parallel with ledger register |
| T16 | 09 `bench.items[1]` | «هشدارهای باز پنهان نشده‌اند» | «هشدارهای باز روی پرونده دیده می‌شوند» | Positive, tick-verifiable; removes double-negative bench-reading burden |
| T17 | 09 `bench.items[2]` | «دلیل ترخیص روی پرونده نوشته شده» | «دلیلِ ترخیص روی پرونده نوشته شده است» | Parallel copula with items 1/4; checklist grammar |
| T18 | 10 `closing.quote` (keep text, fix break only) | «ترخیص یک تصمیم است، نه یک تیک.» | «ترخیص یک تصمیم است، نه یک تیک.» (no copy change; renderer break after «،» — see D10) | Quote earns its shape once per episode after T7 |

No other slide copy needs rewriting. In particular keep verbatim: Slide 02 dialogue lines, Slide 05 statement + break-band, Slide 06 lead + impacts 2–3, Slide 04 verdict, Slide 08 ledger times/roles, Slide 09 title, Slide 10 CTA + next-case line. The banned-lexicon scan is clean: no «جامع/یکپارچه/هوشمند/بهینه/بی‌نظیر/راهکار» anywhere in fa copy; no invented percentages/customers/outcomes; demo labelling present in subtitle (03), fact-sheet (01), and every footer.

## Exact implementable design changes

All values are for `case-room-zine-style.cjs` / `compose-case-room.cjs` unless noted as data. Colours: newsprint `#F3EBDD`, ink `#171512`, paper `#FBF5EA`, vermilion `#E4491F`, cream-on-vermilion `#FBF3E4`.

- **D1 — Cover clipping + dead middle (01):** `.cover-stamp{bottom:-14px}` → `bottom:8px`; `.cover-bottom` add `margin-top:auto` already via flex — instead reduce `.cover-art` 392px → 360px and raise `.cover-hook` font 28px → 31px / weight 500 → 700 / `max-width:790px` → `880px` so hook+title fill top half; delete fact-sheet rows ژانر and سری in data (keep سندها, وضعیت only — 2 rows); `.fact-sheet .row` 20px → 23px; `.cover-art .art-cap` 16px → 19px; `.cover-art .art-index` 15px → 18px. Gauge numeral «۷/۸» inside art: scale 1.25× via SVG `transform` on the text group.
- **D2 — Global sub-floor type (all slides):** `.rail-bottom` 16px → 18px, colour `var(--zmuted)` → `#4F473D`; `.case-tag` 19px → 21px, colour → `#4F473D` (keep `b` vermilion); `.ev-sheet .esub` 20px → 22px colour `#645B4F` → `#4F473D`; `.cmp-row .k` 19px → 21px colour → `#4F473D`; `.rnode .s` 20px → 22px colour `#5C5448` → `#4F473D`; `.rule-foot` span 19px → 21px; `.bench-foot span` 19px → 21px colour → `#4F473D`; `.close-next span` 18px → 20px (on ink, `#BDB2A2` → `#D8CDB8`); `.mv-row .t` 19px → 21px; `.mv-row .pill` 17px → 19px; `.mv-row .txt` 22px → 23px. Display sizes unchanged.
- **D3 — Small vermilion/muted contrast (all slides):** introduce token `--acc-ink:#B2340F` (darkened vermilion for text ≤23px only); apply to `.kicker` on paper, `.rnode .n`, `.mv-row .t`, `.break-band .bl`, `.rule-point .num` stays vermilion (34px display, exempt). `.cmp-col .bad .v` colour `#9E2A0E` keep (on pink it passes at bold 22px) — the fix is placement (D5), not hue.
- **D4 — Slide 02 clock:** replace generic hands with 20:05 geometry — hour hand rotate(242.5deg), minute hand rotate(30deg) — or delete `.scene-clock` entirely (preferred: deletion loses nothing, kills icon-tell). If kept: stroke-width 3px → 4px `var(--acc-fg)`, add tick marks at 12/3/6/9 (hand-drawn, rough-filtered). Also `.scene-lines` add `margin-top:24px` and `.z-scene .content{justify-content:space-evenly}` to distribute the void; `.scene-lead` padding 20/24 → 24/28.
- **D5 — Slide 03 tape + layout:** tape elements position absolute overlapping sheet top edge (e.g. `top:-14px; right:12%` / `left:10%`), size 120×30px, colour `#EAD9A8`, opacity .88, rotate −4°/+3°, z-index above sheet. One tape only (two floating = decoration). `.ev-note` font 21px → 22px, `max-width:248px` → `268px`. Sheet `margin-top` centre the block: `.z-ev .content{justify-content:center}`.
- **D6 — Slide 04 colour inversion + ghosts + orphans (BLOCKER):** swap bad-treatment to the پنهان column in rendered RTL order — i.e. pink `#F7D3C4` + `#9E2A0E` values on پنهان rows, neutral cream + ink values with 6px vermilion left-border on ثبت‌شده rows. Fix by correcting DOM/visual column mapping in `compose-case-room.cjs` compare builder (verify in re-render that visual-right = پنهان = pink). `.cmp-ghost` 190px → 0 (delete) — cropped giants serve nothing; if kept: 150px, `bottom:28px`, stroke `rgba(26,23,19,.10)`, fully inset. `.cmp-head h3` 43px → 40px + `min-height:100px` so both titles break identically; shorten data titles per T-table note if still orphaning (fallback copy: «ترخیصِ پنهان» / «ترخیصِ ثبت‌شده» with tags carrying هشدار). `.cmp-col` min-height: reduce by allowing verdict strip `margin-top:auto` fulfilment — columns currently ~2× content height: set `.cmp-row` padding 10px→14px to consume space with type, not void.
- **D7 — Slide 05 anatomy:** `.rnode` min-height 206px → 228px; `.rnode .s` per D2; connector glyphs ←/× replaced by rough SVG arrows (stroke `var(--acc)` 5px, dasharray `7 9` for broken link *inside* node 03→04 segment, × removed); node 03 broken state: keep vermilion fill but add torn corner via `clip-path:polygon(0 0,100% 0,100% 88%,92% 100%,0 100%)`. `.z-root .content{justify-content:flex-start}` + `.break-band{margin-top:28px}` + verdict `margin-top:auto` — statement/void/band/nodes/verdict distributed, not top/bottom pinned. Break marker moves from between-02-03 to between-03-04 (matching T8 causality).
- **D8 — Slide 06 poster fill:** `.cost-lead{max-width:640px}` (kills می‌شود. widow at 31px/1.85). `.imp` 25px → 27px. `.cost-impacts{margin-top:36px}`; `.z-cost .content{justify-content:flex-start}` with `.cost-note{margin-top:auto}` retained — void moves *below* card as breathing room before note instead of gaping between card and bottom edge unreadably; or add halftone dot field `background-image:radial-gradient(rgba(244,237,223,.14) 1.5px, transparent 1.6px); background-size:14px 14px` on a 40%-height band behind impacts. Pick one; do not ship the black hole.
- **D9 — Slide 07 rule:** manual break in data/renderer: statement HTML «هشدار را پاک نکن؛<br>تصمیم را ثبت کن.» (after T8, Slide 05 no longer duplicates it). `.rule-statement` 106px → 100px, `line-height:1.24` keep. Break trio symmetry: `.rule-points` → asymmetric grid (point 1 span 7 cols, point 2 span 5 cols offset, point 3 span 12 cols full-width) via inline classes per point index; `.rule-point .pd` 23px → 25px. Footer save line: keep text but bump per D2; do not add a second save cue (Slide 09 + caption own saving).
- **D10 — Slide 08 ledger + ghost:** `.mv-ghost` → `display:none` on fa (or replace text with «سابقه», 150px, `left:24px; bottom:340px`, fully inset). `.mv-statement` 60px → 56px, `line-height:1.42` → `1.36` (new T14 copy fits 2 lines). `.mv-ledger{margin-top:auto}` → `margin-top:32px` with `.z-mv .content{justify-content:flex-start}` — close the 35% ghost void. Kicker «ONE CASE RECORD · CR-005 / MORVARIZ»: keep (Latin label correctly isolated, Shabnam 20px `b` part → 21px per D2 pattern).
- **D11 — Slide 09 bench card (save asset, enlarge):** `.bench-card` width 884px → 920px, padding 36/42 → 40/46; `.bench-item .bt` 28px → 30px, `line-height:1.55` keep; `.bench-item .box` 34px → 38px, border 3px → 3.5px; `.bench-title` 64px keep. Remove pre-tick (`.bench-item:first-child .box:after` → none) and remove `.bench-punch i` dots (replace with «CR-005» Shabnam 700 18px vermilion-ink `#B2340F` centred). Tape: rotate(2.2deg) → rotate(-2deg) to oppose card's −1.6° (taped-on look); ensure tape overlaps card top edge by ≥40% height.
- **D12 — Slide 10 closing:** quote break after «،»: HTML «ترخیص یک تصمیم است،<br>نه یک تیک.» (92px keep). `.close-ghost` 236px → 208px, `left:-18px` → `left:12px`, `bottom:78px` → `bottom:96px` so CASE ROOM fits within 1080px without cropping (verify: 9 glyphs incl. space at 208px Lalezar ≈ 980px). Add save cue line under CTA, Shabnam 500 20px `#D8CDB8`: «اسلاید ۹ را ذخیره کن؛ کارت میزِ ترخیص است.» — quiet, accurate, ends the swipe-back hunt. `.close-cta` 28px keep.
- **D13 — Warning-triangle sameness (01 vs 03):** Slide 03 triangle rotate −8°, scale .92, stroke-width +1px vs Slide 01 (both rough-filtered already; differentiation is rotation/scale only). Gauge ring on 03: dash-offset so gap sits at bottom-right toward triangle (currently gap top-left fights triangle overlap).
- **D14 — Data hygiene:** set `case-room-data.cjs` CR-005 `accent` → `'#E4491F'` (or delete field with comment «vol vermilion wins») so future editors are not misled by dead `#7FE0D4`. Flagged here; not applied by this audit.

## Caption audit

Current fa caption (draft = data, verified identical):

> کار به مرحلهٔ ترخیص رسیده است. بررسی‌ها تقریباً کامل‌اند، اما یک هشدار تولید هنوز باز است. کسی پیشنهاد می‌دهد هشدار را برداریم تا صفحه تمیز شود؛ مدیر فنی مخالفت می‌کند: اول بنویس چرا باقی است و چه کسی تصمیم می‌گیرد. … اسلایدها را ورق بزن و کارت میز آخر را ذخیره کن؛ مخصوص شب‌هایی که همه عجلهٔ تحویل دارند.
> Hashtags: `#Morvariz` `#اتاق_پرونده` `#کنترل_کیفیت`

**Passes:** no banned lexicon (جامع/یکپارچه/هوشمند/بهینه absent), no emoji rows, no markdown, no fake metrics/testimonials, 3 hashtags (house style, ≤8 hard limit), demo labelling inherited from slide footers + draft disclaimer field. Story order (scene → hidden-warning cost → Morvariz behaviour → save) is logical.

**Fails:**

1. **First line does not hook.** «کار به مرحلهٔ ترخیص رسیده است.» repeats Slide 02’s lead almost verbatim and says nothing a scroller can’t guess. Playbook §7 / SKILL §2: first line must be a concrete hook that earns the tap. The episode owns a perfect hook it never uses in the caption: the clock, ۲۰:۰۵, seven-of-eight. Use it.
2. **Factual misdirection (Blocker #3):** «کارت میز آخر» — the bench card is slide **9**, closing is slide 10. A saver told to look at “the last card” lands on the quote slide and the save intent dies. Must be «اسلاید ۹».
3. **Caption repeats slides instead of expanding them** (SKILL §4: caption = expanded article). Paragraphs 1–3 paraphrase Slides 02, 06, 08 in order. The one expansion the caption could own — *what to do at 20:05 when delivery pressure rises*, i.e. the 4-line bench procedure as text for search/screenshot-less saving — is absent; it only gestures at the card image.
4. **Two competing actions** («اسلایدها را ورق بزن و کارت… را ذخیره کن»): swipe-instruction + save in one breath dilutes both. House style: one natural action. Saving the bench card *is* the action; swiping is the precondition, not a CTA.
5. **Calque carried into caption:** «در Morvariz آمادگی ترخیص از واقعیت‌های همان پرونده ارزیابی می‌شود» — same «از واقعیت‌های» stiffness as old Slide 07/08 copy. If T11/T14 land on slides, landing them only on slides while the caption keeps the calque leaves the most-read text (caption) in the wrong register.

### Revised fa caption (exact, drop-in for `texts.fa.text`; hashtags unchanged as separate field)

> ساعت ۲۰:۰۵ است و پرونده روی میزِ ترخیص است؛ هفت بررسی تأیید شده، اما یک هشدار تولید هنوز باز مانده.
>
> کسی می‌گوید هشدار را برداریم تا صفحه تمیز دیده شود. جوابِ مسئول کیفیت روشن است: اول دلیل را بنویس، نامِ تصمیم‌گیرنده را ثبت کن، بعد ترخیص با هشدار را امضا کن.
>
> هشدارِ پنهان پاک نمی‌شود؛ فقط دیرتر و گران‌تر برمی‌گردد — اول در تحویل، بعد در برگشتِ کار. در Morvariz همین هشدارِ باز کنارِ تصمیم می‌ماند تا بعداً معلوم باشد چه چیزی دیده شد و چه کسی تصمیم گرفت.
>
> اسلاید ۹ را ذخیره کن؛ همان کارت میزِ چهارخطی است: بررسی‌ها ثبت شده‌اند، هیچ هشدار بازی پنهان نشده، دلیل روی پرونده نوشته شده و نامِ تصمیم‌گیرنده معلوم است. برای شب‌هایی که همه عجلهٔ تحویل دارند دمِ دستت باشد.

Hashtags (keep exactly): `#Morvariz` `#اتاق_پرونده` `#کنترل_کیفیت`

Why this shape: line 1 = time + ۷/۸ specificity (hook + episode promise in one breath); ¶2 = the 20:05 negotiation as spoken Persian (bench register, no calque); ¶3 = cost consequence expanded beyond Slide 06 (دیرتر و گران‌تر برمی‌گردد) + Morvariz behaviour in corrected T14 wording; ¶4 = single save action, correct slide number, and the four bench lines written out as text (searchable, screenshot-free utility — the caption now *contains* the checklist instead of only pointing at its picture). No emoji, no «لینک بایو», no urgency bait, no guarantee, no clinical claim. en/ar/de captions must be re-derived from this fa text by the normal pipeline (not translated from the old fa) so the calque does not survive in other locales — flagged, not applied here.

Alt-text note (draft): per-slide altTexts are accurate except Slide 03 altText («بررسی‌ها کامل…») inherits Blocker #1 wording — regenerate from corrected data (T4) rather than hand-editing the draft. Summary altText matches coverHook — regenerate after T1.

## Top-5 must-fix list (in order)

1. **Slide 04 colour inversion (§D6).** Flip bad-pink/red treatment to the پنهان column; visually verify in re-render (visual-right/Persian-first column = پنهان = pink). Inverted semantics teach the opposite lesson — worst defect in the set after the contradictions.
2. **Slide 03 contradictions (§T4 + §T5).** Title «کامل» → «هفت بررسی تأیید شده، یک هشدار باز»; row 4 «آماده با هشدار» → «ثبت نشده — در انتظار تصمیم». The evidence card must not claim completion and pending registration simultaneously.
3. **Cover hook grammar + clipping (§T1 + §D1).** «دیده‌اش» → «دیده شود»; `.cover-stamp` bottom −14px → 8px; hook strip enlarged (31px/700/880px) and fact-sheet trimmed to 2 rows at 23px so the cover has no clipped stamp and no dead third.
4. **Caption hook + save pointer (§Caption revised text).** Replace first line with ۲۰:۰۵/۷/۸ hook; «کارت میز آخر» → «اسلاید ۹» with bench lines written out; single save action; T14 wording. Regenerate en/ar/de + altTexts from corrected fa via pipeline.
5. **Kill the six-time pinning anatomy + sub-floor type (§D2, §D4, §D7–D10, §D12).** Distribute 02/05/07/08/10 middles (space-evenly or top-flow with `margin-top:auto` only on the final element), differentiate Slide 07 trio widths, move Slide 05 break to 03→04, delete/inset cropped ghosts (04 RECORD-style words, 08 RECORD, 10 CASE ROOM), manual-break Slide 07 «را» orphan, and raise every sub-22px token per D2 with `#4F473D`/`#B2340F` small-text colours. Then re-render all 10 and visually inspect full-size + contact sheet (overflow, joins, contrast) before staging — per SKILL §5 this audit does not substitute for that check.

*Remaining fixes (T2, T3, T6–T13, T15–T17, D3, D11, D13, D14) are required for the “obsessive” bar but do not block publish once the Top-5 land; they should land in the same re-render pass to avoid double work.*
