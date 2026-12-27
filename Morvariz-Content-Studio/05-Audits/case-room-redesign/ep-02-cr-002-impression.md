# EP-02 — CR-002 «قالب برگشتی» — obsessive anti-AI-slop redesign audit

- **Episode:** CR-002, slug `cr-002-impression`, Vol 1 (دفتر اول), vermilion `#E4491F` as rendered.
- **Slides read (rendered pixels, full size):** `Morvariz-Content-Studio/03-Processed-Assets/posts/fa/case-room/cr-002-impression/01.jpg` … `10.jpg` (10/10).
- **Source data read:** `case-room-data.cjs` EP-02 entry (lines 129–251); `tools/social-studio/content/drafts/2026-12-27-case-room-002-impression.json`; `compose-case-room.cjs`; `case-room-zine-style.cjs`; `.agents/skills/anti-slop-instagram/SKILL.md`; `references/anti-slop-playbook.md`.
- **Method:** visual read of every rendered slide against the data/renderer values below. Contrast ratios are computed from the hex values in the CSS (sRGB, approximate, marked ≈). No phone screenshot was rendered for this audit; “phone legibility” is judged by the 1080px design size scaled to a ~390px-wide feed (≈ ×0.36), which is exactly how Instagram serves it.
- **Scope discipline:** this file is the only write. Renderer, data, draft, calendar and images were read-only. Several fixes below require a shared-renderer change (`compose-case-room.cjs` / `case-room-zine-style.cjs`) — flagged **[shared]** because they will move all 18 episodes, not just CR-002. Per-episode copy fixes are in `case-room-data.cjs` EP-02 unless a hardcoded string is named.

---

## 0. Overall verdict

**FAIL — redesign required before publish. The idea is saveable; the current render is a series template wearing zine clothes.**

The episode’s one useful idea is real and specific enough to survive the Stranger test in places: *a scan with a missing arch corner must not enter production on a guess; log the question, name an owner, hold status at «در انتظار پاسخ».* Slide 9 (bench card) is a genuine save object. That is where the good news ends.

Three **correctness** blockers (not taste):

1. **Slide 1 is clipped.** The black cover stamp «پروندهٔ ۰۰۲ · اتاق پرونده» is cut by the bottom rail, and the art caption «سند مصور · دادهٔ نمایشی» sits on the footer rule. A clipped stamp on the cover is the first thing a thumbnail viewer sees.
2. **Slide 4 teaches the wrong colour.** The pink “bad” highlight lands on the *good* path («توقف تا پاسخ»), because the renderer’s `.right`/`.bad` styling follows DOM order, which RTL mirrors. Content and ink contradict each other.
3. **The timeline contradicts itself three times.** Slide 8 resolves the question in 25 minutes (۰۹:۱۰ → ۰۹:۳۵), slide 6 claims «یک سؤال، دو روز اختلاف», slide 10 claims «توقف یک روز». A demo case may invent a scenario, but it may not invent *three different durations for the same wait* (playbook C6, internal fake specificity).

On top of that: ~45–60 % ink coverage on six of ten slides (top-pinned headline + bottom-pinned block + empty belly — the single most repeated AI-tell rhythm in the set), a clock that does not show ۰۹:۱۰, a “cost” poster whose giant word (توقف) is actually the *solution*, the rule sentence duplicated verbatim on slides 5 and 7, microtype at 16–20px that resolves to 6–7px on a phone, and a caption that is a prose transcript of the slides rather than an expanded article.

**Do not publish as-is. Do not “polish” either — re-render EP-02 after the Top-5 fixes (§9).** Estimated effort is layout/copy, not a new system: the zine system itself (newsprint, Lalezar/Shabnam, vermilion, tape, torn paper) is not the problem; the problem is that every episode is poured into the identical skeleton with identical shadows, identical ghost watermarks, identical bottom-pinning, and only the words swapped.

Severity scale used per slide: **0** = no tell, genuine artifact · **1** = faint residual tell, functional slide · **2** = noticeable template repetition / generic motif · **3** = blatant — generic icon, fake-UI table, inverted semantics, or void-dominated layout.

| Slide | Beat | AI-tell | Headline defect |
|---|---|---|---|
| 01 | Cover | **2** | stamp + caption clipped by footer; 45 % empty middle; arch story invisible at thumbnail |
| 02 | Cold open | **3** | clock hands ≠ ۰۹:۱۰; ⅓ of slide is flat vermilion void |
| 03 | Evidence scan | **2** | floating tapes attached to nothing; title duplicated inside its own diagram; 19px grey sub |
| 04 | Compare | **3** | “bad” pink on the good column; columns 65 % empty with cropped ghost words |
| 05 | Root-cause map | **2** | identical 4-box row pinned to the bottom over a void; verdict = slide-7 rule verbatim |
| 06 | Cost poster | **2** | giant word توقف contradicts the argument; bottom half pure black |
| 07 | Rule | **2** | generic equal 2×2 grid (SaaS 4-card pattern, de-carded); void middle |
| 08 | Morvariz record | **3** | fake-UI ledger table, 17px pills, RECORD ghost — the most screenshot-logic slide |
| 09 | Bench card | **1** | best slide; still: pre-ticked first box, fake barcode, card floats in vermilion margins |
| 10 | Closing | **2** | ~50 % black void, cropped CASE ROOM ghost, third conflicting duration (“یک روز”) |

---

## 1. Cross-cutting typography verdict (applies to every slide)

### 1.1 Lalezar (display) — mostly working, three real faults

What is right: Lalezar at 58–236px is legible, its tall ascenders and compressed counters read as a poster face, letter-spacing is correctly `0` on Persian (`case-room-zine-style.cjs:36`), and diacritic clipping is *not* occurring — «برگشتی»’s گ tail and the two dots of ق in «توقف» (slide 6, 232px) both clear their line boxes at line-height 1.14–1.24.

Faults:

- **(a) Lalezar has only weight 400**, and the zine layer forces `font-weight:400 !important` on all display classes. At small display sizes (rule numerals 34px, next-episode 39px, cover fact head 30px) Lalezar thins out and its Persian zero (۰) becomes a small ring that, combined with JPEG grain, reads as dust. The top-left folio «پروندهٔ ۰۰۲» at 19px Shabnam is worse: in the render it literally looks like “oo۲” with specks. → Fix in §8 (drop the `۰۰` padding in the rail: show «پروندهٔ ۲», or set the rail to CR-002 Latin at 22px). **[shared]**
- **(b) Latin in Lalezar.** `mv-kicker span`, `.mast`, `.close-brand` are all forced to Lalezar. Latin capitals in Lalezar («MORVARIZ», «CASE ROOM») stretch tall and look like a Persian font wearing a Latin costume — visible on slide 8’s kicker and slide 10’s brand block. → Keep Lalezar for Persian only; restore Manrope 800 for Latin mast/brand strings. **[shared]**
- **(c) Hamza/ezafe at small sizes.** The text is full of «ـهٔ» forms (گوشهٔ، پروندهٔ، ناحیهٔ، مشاهدهٔ). At ≥38px Lalezar / ≥24px Shabnam the hamza renders cleanly. At 19–23px Shabnam in muted grey (`#645B4F`/`#5C5448`) on paper, rendered at phone scale (~7px), the hamza collapses into a dirt speck and words like «مشاهدهٔ نقص» (slide 5 sub, 20px) develop visual noise exactly where the eye should land. This is a *size* fault, not an orthography fault — do not “fix” the spelling; fix the size (floor: no Shabnam text below 24px anywhere; see §8).

### 1.2 Shabnam (body) — the ZWNJ is fine, the sizes are not

Checked joins in the renders: می‌بیند، نمی‌شود، ثبت‌شده، بی‌جواب، اصلاح‌شده، می‌ماند، می‌گیرد — **all ZWNJ joins are intact**; no letter is broken off its ligature. Letter-spacing on Persian is 0. Bidi is mostly correct, with one exception: slide 3’s file row.

Actual sizes in the render vs. the SKILL floor (“body ≥ 22–30px” at 1080px — already only ~8–11px on a phone):

| Element (slide) | Rendered | On a 390px phone | Verdict |
|---|---|---|---|
| Footer rail (all) | 16px / page-no 18px | ≈6px | **fails** — decorative only; acceptable as folio *only if* nothing load-bearing lives there (slide 1 violates this) |
| Fact-sheet rows (1) | 20px | ≈7px | fails as information; the sheet is a prop, but it pretends to be metadata |
| Mini-scan sub-line (3) | 19px inline | ≈7px | fails; it carries the slide’s only instruction |
| Compare labels (4) | 19px grey | ≈7px | fails |
| Node subs / break label (5) | 20px | ≈7px | fails |
| Rule descriptions (7) | 23px | ≈8px | borderline-fail |
| Ledger times / pills (8) | 19px / 17px | ≈6–7px | fails; pills are status *information* at 17px |
| Bench footer (9) | 19px | ≈7px | fails (non-load-bearing, tolerable) |
| Scene lead / cost lead | 30px / 31px | ≈11px | passes |

House rule proposed: **no Shabnam below 24px; no load-bearing text below 26px; footer/masthead folio may stay 18–19px only because it repeats identically and is never the message.** Every 17–20px string in §8 gets raised or deleted.

### 1.3 Digits — Persian inside Persian is correct; padding is the enemy

- Scene time ۰۹:۱۰ (slide 2, Lalezar 214px) renders correctly RTL and is the loudest element on the slide. Good.
- Page foils «۱۰ / ۱» bottom-right are correct for a Persian reader (rightmost token reads first = ۱/۱۰) and wrong-feeling for a Latin reader. Leave, but enlarge (§1.2).
- «۰۰۲» zero-padding in rails/folios (slides 1, 7, 10) is the single worst digit decision: two ring-zeros at 19px = specks. Show «۲» in the rail, keep «۰۰۲» only at ≥30px Lalezar where the ring is drawn fully.
- Mixed scripts are otherwise handled correctly: `Lower_Arch_v2`, `CR-002`, `EX-01` stay Latin and isolated — except slide 3 (§3.3).

### 1.4 The grain is eating the dots

`.slide:after` applies the SVG turbulence noise at `opacity:.16; mix-blend-mode:multiply; z-index:40` — i.e. **on top of every glyph**, including 19px grey type whose diacritic dots are 1–2px. On slides 3, 5 and 8 the multiply grain visibly freckles the small text. The intent (newsprint) is right; the layering is wrong. → `opacity:.07`, `z-index:1` (below `.content` z-5, above background). **[shared]**

### 1.5 Contrast (computed from CSS hex, sRGB, approximate)

- Cream `#FBF3E4` on vermilion `#E4491F` ≈ **3.5:1** — passes *large* text only. It is currently used for 28px hook text (slide 1), 25px place pill is ink-on-paper (fine), 20px broken-node sub «بدون پاسخ کلینیک» (slide 5), and 17px ledger pills are vermilion-fill/cream-text at tiny size. All four uses fail for their size.
- Vermilion `#E4491F` on newsprint `#F3EBDD` ≈ **3.4:1** — used for kickers (22px), ledger times (19px), node numerals (17px). Fail.
- Darker vermilion `#B43A1A` (already in the base CSS for exactly this role) on paper `#FBF5EA` ≈ **5.2:1** — passes. **Rule: `#E4491F` for fills and ≥43px display only; `#B43A1A` for any text ≤30px; ink `#1A1713` on vermilion (≈4.6:1) is a better small-text-on-vermilion choice than cream.**
- Muted greys `#645B4F` on `#EFE6D7` ≈ 5.4:1 and `#5C5448` on `#FBF5EA` ≈ 5.9:1 pass on paper *ratios* — their failure is size + grain (§1.2/1.4), not hue. Note the codebase uses three near-identical greys (`#645B4F`, `#5C5448`, `#4F473D`) for the same job; unify to `#5C5448`. **[shared]**
- Vermilion «who» labels on the black strip (slide 2, strip 3): ≈3.9:1 at 20px — fail. Cream labels on black strips, vermilion only as a 2px underline.

### 1.6 Orphan line-breaks are systemic, not accidental

Five slides break a phrase so that 1–3 words strand alone on the last line, right-aligned, maximally visible: slide 1 («را نپرسید.»), slide 2 («بپرسد، شاید امروز حل شود.»), slide 6 («عجله دارد.»), slide 7 («کافی نیست.» / «جریان».), slide 10 (quote’s second line). Cause: fixed `max-width` + no `text-wrap:balance`, no manual breaks, strings sized for a wider column than the one they landed in. Fix per slide in §§2–3 (shorten the string *and* set `text-wrap:balance` on leads/headlines **[shared, safe]**); do not rely on hoping the next string fits.

---

## 2. The identical skeleton (the core AI-tell)

Every slide below the masthead does some permutation of: *kicker top-right → giant element top → content pinned to the bottom with `margin-top:auto` → footer.* Slides 1, 2, 5, 7, 8, 10 all leave a **300–500px empty belly** in the middle because the bottom block is `margin-top:auto`-pinned and the top block is short. Add the identical furniture — masthead top-right, «دفتر اول ● پروندهٔ …» top-left, folio bottom, `CASE ROOM × MORVARIZ` + muddy grayscale circular logo mark repeated 10 times — and the carousel reads as one HTML template with ten text swaps. The anti-slop playbook (§4) is explicit: vary anatomy by content; do not repeat the same slide anatomy consecutively; at least one deliberate asymmetric moment per carousel. This episode has asymmetry *inside* cards (rotations ±0.5–2.4°) but perfect symmetry *between* slides.

Three mechanical tells repeat everywhere and should be broken for EP-02 specifically (per-episode overrides, not a series redesign in this ticket):

1. **Identical shadow vector.** Every paper object casts the same hard offset (`8–14px`, vermilion or ink, bottom-right in LTR terms). Real collage shadows vary with the object’s lift. Vary per slide (values in §3).
2. **Identical rotation tokens.** ±1°, ±1.2°, −1.3°, 2.4°… applied uniformly = “hand-made” by formula. The eye learns it by slide 3.
3. **Ghost watermark on 4 slides** (cover «۰۰۲», compare «امروز/همان روز», ledger «RECORD», closing «CASE ROOM») — outline type at huge size, cropped by the slide edge on three of them. A ghost that is *cropped* reads as a rendering bug, not a design choice. Remove or uncropped-and-faint (§8).

---

## 3. Slide-by-slide findings

### Slide 1 — Cover · AI-tell 2

**What the viewer gets:** «قالب برگشتی» in black Lalezar 132px; vermilion hook bar; a fact-sheet bottom-left; the arch motif (horseshoe + tooth circles + red-circled gap) small at bottom-right; ~45 % blank newsprint between hook and bottom block.

**Font/rendering defects**
- Hook bar: Shabnam 500, 28px, cream on vermilion (≈3.5:1), `max-width:790px`, rotated −1.2°. Breaks after «سؤال», stranding «را نپرسید.» alone on line 2 — the worst orphan in the set because it is the cover’s second-most-read line. At thumbnail size the bar is a red smear with a white blob; the hook is *not* readable as a thumbnail, only as a full-size slide.
- **Clipping (blocker):** `.cover-stamp{bottom:-14px}` in the zine layer drops the stamp onto/through the `rail-bottom`. In the render the stamp’s text row is half-eaten by the footer rule. The art caption «سند مصور · دادهٔ نمایشی» (16px, `#6B6254`) sits exactly on the same rule and is partially struck through by it.
- Fact-sheet rows 20px (≈7px on phone): «ورودی و اسکن / ۱۰ اسلاید · ۱۰ شاهد / سناریوی نمایشی» is illegible at arm’s length and at thumbnail. As a prop it is charming; as information it is noise pretending to be metadata. Either raise to 24px and cut a row, or accept it as pure texture (then it should not carry the genre/status facts).
- Faint peach «۰۰۲» ghost (340px, opacity .13, rotated −7°) behind the fact-sheet is cropped by the sheet and the slide edge — reads as a stain, not a device.

**AI-tells / composition**
- The middle fifth-to-half of the cover is empty newsprint. The story’s visual promise — *one corner of the arch has no coverage* — is a 120px motif in the bottom-right corner; the red gap circle at that size is a 15px squiggle. A viewer who taps the thumbnail gets a big title, a red bar, and no picture of the problem. The hook is textual only.
- The arch motif itself is smooth periodic vector: 8 tooth circles placed by formula (`205 + i*18.5°`), identical `r=13`, plus the standard 3×2 halftone dot cluster at top-right that appears in nearly every motif in `compose-case-room.cjs`. It reads as an icon set, not a scanned arch. The `feTurbulence` displacement (scale 5, seed 7, *same for all motifs*) gives every line the same wobble — sameness disguised as roughness.
- Title/content mismatch: the title promises a *returned physical impression* («قالب برگشتی»); the hook and all ten slides are about a *scan file* with incomplete arch coverage. Slide 9 then hedges with «اسکن یا قالب». A dental-lab viewer scanning thumbnails will mis-file this episode. (Copy fix §4; note CR-001’s closing «پروندهٔ بعدی: قالب برگشتی» cross-references this title — changing it requires touching CR-001’s `closing.next`, flagged in §4.)

**Exact changes**
- `.cover-stamp`: `bottom:-14px` → `bottom:10px`; add `z-index:6` so it sits on the sheet, clear of the rail. **[shared-safe: stamp overlap is currently broken on every cover]**
- `.cover-art .art-cap`: move inside the art box (`bottom:34px`) or delete; never on the rail. **[shared]**
- Fill the belly with the *story*, large: move the arch motif up and enlarge — cover-art `392×392` → **`520×520`**, positioned so its top is ~120px below the hook bar, rotated −3° (not −2°), teeth `r13` → `r19` with per-tooth jitter (±3px radius, ±2° angle — break the formula), gap circle `r46` → `r64`, stroke-width 4→7, gap-arc stroke-width 6→10. The red gap must be identifiable in a 200px-wide thumbnail: target the circled gap ≥36px across in the 1080 render.
- Delete the cover ghost for this episode (`.z-cover .cover-ghost{display:none}` per-episode override) or uncrop it fully inside the slide at opacity .08. Do not leave a cropped ghost.
- Fact-sheet: rows 20px → **23px**, cut the «سندها» row («۱۰ اسلاید · ۱۰ شاهد» duplicates the footer folio), keep ژانر/وضعیت/سری. Shadow `9px 9px 0 var(--acc)` → **`5px 6px 0 #1A1713`** for this slide (vary the series vector).
- Thumbnail test to pass after re-render: shrink 01.jpg to 240px wide; title, hook’s first line, and the red gap circle must each be identifiable without zooming.

### Slide 2 — Cold open · AI-tell 3

**What the viewer gets:** full vermilion field; «۰۹:۱۰» cream Lalezar 214px top-right; a thin line-clock top-left; place pill; paper lead box; three dialogue strips pinned to the bottom edge. The centre third of the slide is uninterrupted vermilion.

**Font/rendering defects**
- Kicker «شروع پرونده · صبح» is cream at ~90 % opacity on vermilion (`.z-scene .kicker{opacity:.9}`) at 22px — ≈3.2:1 effective. It is the smallest, weakest text on the slide and it is the slide’s label. → ink `#1A1713` on vermilion, or cream at 24px bold with no opacity cut.
- «اتاق اسکن ← پذیرش» pill: the arrow direction is ambiguous in RTL (reads as “scan room → reception” or the reverse depending on the reader). The data (`place:'اتاق اسکن ← پذیرش'`) means scan→reception handoff; render it as «اتاق اسکن ⇢ پذیرش» is no clearer. Prefer «میز اسکن، تحویل به پذیرش» or drop the arrow: «اتاق اسکن · پذیرش». (Copy §4.)
- Lead box (Shabnam 30px ink on paper, rotated +0.5°): passes size, fails break — line 3 «بپرسد، شاید امروز حل شود.» strands, and the subject of «بپرسد» (مسئول اسکن) has to be reconstructed from line 1.
- Dialogue strips: who-labels 20px vermilion underlined — on strip 3 (ink background) vermilion-on-black ≈3.9:1 at 20px fails; on paper strips it is ≈3.4:1. Labels are information (who said it), not decoration. → 22px **bold ink** labels with vermilion underline kept; strip-3 label cream.

**AI-tells / composition**
- **The clock is a generic line icon and it lies.** `.scene-clock` hands are CSS-rotated (`118deg` / `205deg`): in the render they point at roughly ۴ and ۷ — not ۰۹:۱۰ (hour hand ≈275°, minute ≈60°). A perfect hairline circle, two straight hands, no numerals: this is the “unstyled icon-library icon” the playbook bans, and it contradicts the giant time next to it. Either set the hands to 275°/60° or delete the clock (deletion test: the slide loses nothing; the ۰۹:۱۰ already says it). Recommendation: **delete** — the void it leaves is better filled by pulling the lead box up (below).
- The three `qstrip`s are pixel-identical anatomy (same padding, same 6px shadow, same paper, margins stepped 36/72px, rotations −0.5°/+0.7°/−0.3° — a staircase so regular it reads as a list component). Strip 3 going ink-black is the only variation.
- **Void:** lead box ends at ~42 % of slide height; dialogue starts at ~78 %. 430px of flat vermilion between them. The eye falls into the hole and the dialogue — the scene’s payoff («عجله‌اش با حدس من حل نمی‌شود.») — arrives as an afterthought at the footer.
- Full-bleed vermilion with cream type is also the slide most likely to be cropped/over-compressed by Instagram’s JPEG pipeline at small size; the cream-on-red edge fringing is visible in the render around «۰۹:۱۰».

**Exact changes**
- Delete `.scene-clock` for `.z-scene` (episode override) **or** set hands: hour `rotate(275deg)`, minute `rotate(60deg)`, hand widths 5px/4px, and add ۱۲ numeral ticks. Deletion preferred.
- `.scene{justify-content:flex-start}` + `.scene-lead{margin-top:36px}` + `.scene-lines{margin-top:44px}` (kill the `margin-top:auto` pin for this slide) — dialogue must sit directly under the lead it dramatises, at ~55–60 % height, not at the footer. Fill remaining bottom space with the red-circled arch-corner detail reused from slide 3 at 300px wide, rotated 4°, bottom-left — foreshadow the evidence instead of empty red.
- Scene-time 214px → **186px** (the digits currently crowd the kicker and the pill); `line-height:.86` → `1`.
- Strip shadows: `6px 6px 0 rgba…` → vary: strip1 `4px 5px`, strip2 `7px 6px`, strip3 `5px 8px 0 var(--acc)`. Rotations: −0.5°/+0.7°/−0.3° → **−1.4°/+0.4°/−2°**.

### Slide 3 — Evidence: scan · AI-tell 2

**What the viewer gets:** a rotated evidence sheet («پوشش قوس کامل نیست») with a mini arch diagram, three data rows, a «ناقص» pill stamp top-left, two black sticky notes in the corners, and two beige tape rectangles floating in empty newsprint above the sheet. Top and bottom thirds of the slide are blank.

**Font/rendering defects**
- The mini-scan’s instructional sub-line — «ناحیهٔ مشخص‌شده باید قبل از تولید بررسی شود» — is hardcoded inline at **19px** (`compose-case-room.cjs:617`) in grey on `#EFE6D7`, under multiply grain. ≈7px on a phone. This sentence is the slide’s only actionable instruction. → 24px, `#1A1713`, weight 500 minimum.
- File row bidi fault: value is `Lower_Arch_v2 (نمونه)`. Rendered RTL it appears as «(نمونه) Lower_Arch_v2» reading right-to-left as filename-then-«نمونه» is recoverable, but the parentheses land on the wrong side of the Latin run and the row’s space-between layout centres the value confusingly. → wrap the Latin filename in a `dir="ltr"` isolate span (`.mono` class already exists for this) and put «نمونه» *before* it in the DOM: «نمونهٔ نمایشی: Lower_Arch_v2». Exact string in §4.
- Evidence rows: keys bold ink 23px (passes), values regular `#2C3338` 23px (borderline). The sheet title duplicates the mini-scan label verbatim («پوشش قوس کامل نیست» ×2 on one slide) — the diagram’s caption should describe the *diagram*, not repeat the headline.

**AI-tells / composition**
- **Tape that tapes nothing.** The two `.tape` divs are absolutely positioned in `.ev-wrap` (`right:110px;top:52px` / `left:90px;top:66px`) — in the render they float in air above the sheet, touching nothing, holding nothing. Detached tape is the collage equivalent of a stock icon: pure decoration signalling “handmade” without doing collage work (playbook: every element needs a content reason; deletion test — remove both tapes, nothing is lost).
- Sticky notes: two identical black rectangles, same shadow (`5px 5px 0 var(--acc)`), fixed corners — a template pattern repeated on every evidence slide in the series. Note 1 («ناحیهٔ ناقص با دایره مشخص شده») is meta-commentary about the drawing, not evidence; it tells the viewer they have eyes. Note 2 carries the actual lesson but phrased awkwardly (§4).
- The sheet is centred in a sea of blank paper: `.ev-wrap` flex-centres it vertically, leaving ~220px blank above (occupied only by floating tape/sticky) and ~260px below. The arch diagram inside is the same smooth U-shape family as the cover motif but *without* teeth — a different arch anatomy for the same arch within one episode.
- «ناقص» stamp: a 999px vermilion pill with hard shadow — the generic SaaS/badge shape, rotated 3°. It is also the *same* pill component as slide 7’s «قاعدهٔ ثابت».

**Exact changes**
- Move both tapes onto the sheet: `top:-18px; right:70px; rotate(-4deg)` and `top:-14px; left:64px; rotate(3deg)`, width 132px height 36px, and give them a slight translucency (`opacity:.85`) + irregular edge (`clip-path:polygon(2% 8%,98% 0,100% 92%,0 100%)`). Tape must overlap the sheet edge it “holds”.
- Mini-scan sub-line: 19px → **24px**, colour `#1A1713`; mini-scan label 22px → **26px** Lalezar-substitute (Shabnam 700). Enlarge the arch SVG from 230×120 → **300×160**, gap circle `r24` → `r34`, marker stroke 5px → 7px. Add 3 short hatch ticks inside the gap (the cover motif’s dashed arc) so the “missing coverage” reads as *absence*, not a red target.
- Sheet width 884px → **920px**, padding 28/34 → 34/40; rows padding 8px → 12px; row value weight 400 → 500.
- Sticky notes: keep note 2 only (rewritten, §4); delete note 1 (deletion test passes). Remaining note: `max-width:248px` → `300px`, font 21px → **24px**, position overlapping the sheet’s bottom-left corner (`left:-30px; bottom:-24px`) instead of floating in the margin.
- Fill the belly: pull the sheet up (`align-items:flex-start; padding-top:36px` on `.ev-wrap`) and add, bottom-right, a torn-paper scrap (paper `#FBF5EA`, dashed 2px border, rotated −2°) containing one line in Shabnam 24px: «قبل از تولید: پوشش قوس را دور تا دور چک کن.» — i.e. move the *instruction* out of the 19px diagram caption into a legible scrap. (This duplicates bench-card item 1 by design: evidence → instruction arc.)

### Slide 4 — Compare · AI-tell 3

**What the viewer gets:** two tall paper columns, «شروع با حدس / امروز» (right) vs «توقف تا پاسخ / همان روز» (left), three rows each, a vermilion ≠ badge between them; verdict bar below. The top ~35 % of each column carries all content; the bottom ~65 % is empty paper with a giant cropped outline word («امروز» / «همان») bleeding off the bottom edge.

**Correctness fault (blocker)**
- The pink bad-row highlight (`#F7D3C4`, `.cmp-col.right .cmp-row.bad`) lands on the **right-hand column in DOM order = the left column visually = «توقف تا پاسخ»** — the *good* path. In the render, «در انتظار پاسخ» and «سؤال و پاسخ ثبت‌شده» glow pink while «در جریان، حدسی» and «یادداشت شخصی» on the bad path stay plain. A viewer skimming colour learns the opposite lesson. This must be fixed in the renderer logic (highlight by *semantic* path, not DOM `.right`), or by moving `bad:true` semantics in data. **[shared — affects all compare slides; verify every episode after]**.

**Font/rendering defects**
- Row labels 19px grey (≈7px phone) and values 22px: at the column width (~430px) the longest value «مسئول اسکن و پذیرش» fits, but the label column (`وضعیت کار / شاهد روی پرونده / مسئول پیگیری`) at 19px is the first thing to dissolve.
- Ghost words: `.cmp-ghost` 190px Lalezar outline, positioned `bottom:-36px` — «امروز» is cropped mid-letter at the column’s bottom border; «همان روز» loses «روز» almost entirely off-edge. Cropped display type reads as an overflow bug (the renderer even has an overflow-warning path that evidently doesn’t cover decorative overflow).

**AI-tells / composition**
- Perfect bilateral symmetry: equal columns, mirrored ±1.3° rotations, equal shadows, centred ≠ badge on a dashed thread. It is a comparison *component*, and it is empty: each column has ~550px of blank paper under three rows. The ghost words are filler occupying the void the layout created.
- The redesign opportunity is obvious and missed: the bottom of each column is where the *consequence* belongs (bad path → ساخت دوباره; good path → پاسخ همان روز). The data already contains this («توقف کوتاه، جلوی ساخت دوباره را می‌گیرد») but it is exiled to a bar *below* both columns instead of landing inside the bad column where it hurts.

**Exact changes**
- Fix highlight semantics (above). After fix: bad rows on «شروع با حدس» get `#F7D3C4` fill + `#9E2A0E` value text (keep existing bad colours; they pass on paper at 22px bold).
- Delete `.cmp-ghost` for this slide (episode override `display:none`); if the series keeps ghosts, set `font-size:120px; bottom:14px; opacity` via stroke alpha .10 so the word is *inside* the column, uncropped.
- Add a consequence strip inside each column, pinned to the column bottom (`margin-top:auto`): height ~92px, Shabnam 700 24px, top dashed border 2px. Bad column: «نقص بعد از ساخت پیدا می‌شود؛ فایل اصلاح‌شده دیر می‌رسد.» Good column: «پاسخ و فایل اصلاحی کنار همان سؤال می‌ماند.» (Strings §4; requires renderer support for a per-column footer field — **[shared, additive]**.)
- Column content: rows padding 13px → 16px; label 19px → **22px** `#5C5448`; value 22px → **25px**; head `h3` 43px keep; tag pill 18px keep (non-load-bearing… actually «امروز/همان روز» tags *are* load-bearing; → 20px).
- Break the symmetry: left column (good path, visual left) `box-shadow:8px 8px 0 #1A1713` (ink, not vermilion — the good path should not wear the alarm colour’s shadow); right column keeps vermilion shadow. Rotations: +1.3°/−1.3° → **+0.8°/−1.8°**.

### Slide 5 — Root-cause map · AI-tell 2

**What the viewer gets:** two-line Lalezar statement at top («ابهام بی‌جواب وارد خط تولید شد…»), then ~400px of blank newsprint, then four identical node boxes in a row pinned to the bottom, a dashed break-band, and the vermilion verdict line — which is slide 7’s rule sentence verbatim.

**Font/rendering defects**
- Statement 64px/1.35 Lalezar: legible, but «و آن‌جا» breaks awkwardly (line 1 ends «و آن‌جا», line 2 is the short «تبدیل به حدس شد.») — a conjunction orphaned at line-end. Rewrite/shrink in §4 (statement → one breath, sized to break after «خط تولید»).
- Node subs 20px grey (≈7px phone): «بدون پاسخ کلینیک» and «اسکن در صف» at 20px, and on the vermilion broken node cream-on-vermilion ≈3.5:1 at 20px — the single least legible load-bearing line on the slide, and it is the *cause*.
- Node numerals ۰۱–۰۴ at 17px vermilion: tiny, and positioned top-left of each box (in RTL flow they read as trailing debris). → 22px, and move to the inline-start (right) edge.
- The ✕ connector between nodes 02→03 is a 42px Manrope glyph in vermilion, overlapping the box borders; at render size it is a small red smudge on the seam. The ← connectors are hairlines. The “break” — the slide’s whole point — is the least visible element.

**AI-tells / composition**
- Four equal rectangles, equal padding, equal shadows, ±1° alternating rotations so regular you can set a metronome by it. Classic identical-card row (playbook §4: identical 3-column grid), here 4 across with no hierarchy: node 3 (the break) is marked only by fill colour.
- The map reads right-to-left correctly (۰۱ دریافت فایل at right → ۰۴ کشف دوباره at left) — good — but the vertical void above it makes the flow feel like a footer, not a map. There is no drawn path: no line connects the boxes except vestigial arrows; the “map” is a row.
- Verdict duplicates slide 7 (see §4): the viewer reads the rule twice, once as conclusion, once as heading, with slides’ worth of content between that adds nothing to it.

**Exact changes**
- Redistribute vertical space (kill the belly): `.root-statement` 64px → **68px**, `line-height:1.4`; `.root-map{margin-top:56px}` (remove `auto`); `.rnode{min-height:206px}` → **250px**; `.rnode .l` 38px → **42px**; `.rnode .s` 20px → **24px** colour `#5C5448` (on broken node: `#1A1713` on vermilion, 24px bold — ink-on-vermilion ≈4.6:1 beats cream); `.rnode .n` 17px → **22px** `#B43A1A`.
- Make the break *drawn*: connector 02→03 becomes a 64px-wide jagged break — an inline SVG polyline (two offset segments + gap), stroke `#B43A1A` 6px, replacing the ✕ glyph. Other connectors: ← at 30px ink, `opacity:.6`. **[shared renderer change, additive]**
- Break-band: `.bt` 24px → **26px**; label «نقطهٔ شکست» keep but 20px → **22px**.
- Verdict: replace text (§4) so it is not slide 7’s headline; size 62px → **54px** (it currently shouts as loud as the statement, flattening hierarchy), `margin-top:28px` fixed (not auto-pinned beyond the map).

### Slide 6 — Cost poster · AI-tell 2

**What the viewer gets:** black field; «توقف» in vermilion Lalezar at auto-size (232px) top-right; cream lead right; a small paper impacts card left-of-centre; bottom 45 % of the slide is empty black down to «یک سؤال، دو روز اختلاف».

**Conceptual fault (before typography)**
- The giant word *is* the slide’s claim, and it is wrong: this slide’s cost is **ساخت دوباره** (rework); توقف is the *remedy* the whole episode recommends. The lead then argues «توقف کوتاه… از ساخت دوباره ارزان‌تر است» — so the poster’s one-word headline asserts the opposite of its own paragraph. A viewer who reads only the big type (most viewers) takes away “the cost is stopping”. → Change the word (§4).

**Font/rendering defects**
- Lead 31px/1.85 cream on ink: passes size/contrast, but breaks with «عجله دارد.» stranded on line 3 because the lead column is only ~47 % of the width.
- Impacts card: 25px Shabnam on paper — passes; but the three items are sentence fragments in passive past tense with no actor (§4 rewrites), and «زمان ساخت صرف حدس شد» word order («زمان ساخت» as subject of «صرف حدس شد») momentarily parses as “construction time was spent [by/on] a guess” — technically the meaning, but it takes a second read.
- Auto-fit word size: `wordSize = min(232, max(84, 940/(visible*0.44)))` — for a 2-word replacement («ساخت دوباره», 11 visible chars incl. space handling) the formula returns ~194px; verify after change that it does not overflow the 1000px content width in Lalezar (wide glyphs). Cap at 180px for two-word costs. **[shared formula guard]**

**AI-tells / composition**
- Bottom 45 % pure black void. The `.halftone` element exists in the base CSS but the zine layer sets `.halftone{display:none}` — so the one texture that belonged in this void is suppressed series-wide. **[shared]** Either restore a halftone patch here (bottom-left, `radial-gradient(var(--acc) 1.6px, transparent 1.8px)`, size 11px, opacity .18, 520×220 as in base CSS) or fill with content (below).
- Impacts card mirrors slide 3/8 paper-card anatomy (same border, same hard shadow, +1.2° rotation): by slide 6 the viewer has seen this exact card three times.

**Exact changes**
- Word: «توقف» → «ساخت دوباره» (§4), size capped 180px, colour keep vermilion (large-display use is legitimate), `text-shadow` 5px → 3px (current 236px-era shadow smears at smaller size).
- Reflow to fill: `.cost-grid` two-column → **stacked**: lead full-width 940px at 32px/1.8 (2 lines, no orphan — verify break after «پرسیدن،»); impacts card below, width 100%, `margin-top:36px`, items at 27px with 14px vertical padding; note pinned bottom keep. This fills ~85 % of the slide without decoration.
- Restore halftone patch behind the impacts card only (episode override `.z-cost .halftone{display:block}`), offset left:-40px so it peeks from behind the card’s left edge.
- Note line: «یک سؤال، دو روز اختلاف» → §4 replacement (no invented days).

### Slide 7 — Rule · AI-tell 2

**What the viewer gets:** the rule in Lalezar 106px across two lines; a 2×2 grid of numbered points (سؤال/مسئول/انتظار/پاسخ) pinned to the bottom; ~330px blank between headline and grid; «قاعدهٔ ثابت» pill top-left.

**Font/rendering defects**
- Headline (106px/1.24) is strong and clean — the best typography on the slide. The grid descriptions (Shabnam 23px `#4F473D`) orphan readers with line-2 fragments: point 01 strands «کافی نیست.», point 03 strands «جریان».» — both are the *negation* half of the sentence, i.e. the part you must not miss visually.
- Numerals ۰۱–۰۴: Lalezar 34px vermilion — legible, but vermilion-on-paper at 34px is large-text territory (passes). Keep.
- Point titles (سؤال/مسئول/انتظار/پاسخ, Lalezar 45px) are single nouns floating over 23px descriptions — heading:body ratio 2:1 with a 330px gap above the grid makes the grid feel like a footer caption to the headline.

**AI-tells / composition**
- A perfectly equal 2×2 grid with identical top-rules, identical gaps, identical anatomy = the SaaS feature-grid with the cards’ fills removed. The de-carding (lines only) does not save it; the *equal-cell grid* is the tell.
- The statement is a stock “Not X, but Y” construction (playbook §5b staging pattern, Persian form): «ابهام را قبل از تولید بنویس، نه بعد از آن.» It is also slide 5’s verdict verbatim (§5) and the caption’s thesis — said three times, emphasised zero times by variety. The *content* of the rule (log it, own it, hold it, file the answer) is good episode content; the packaging is a template cell.
- «قاعدهٔ ثابت» pill: same 999px component as slide 3’s stamp. Two pill-stamps per episode is a system; the same pill on *every* evidence+rule slide of *every* episode is a template stamp (pun intended).

**Exact changes**
- Kill the void: `.rule-points{margin-top:auto}` → `margin-top:64px`; increase cell padding-top 8px → 16px; description 23px → **26px**, `line-height:1.65` keep; add `text-wrap:balance` to `.pd`.
- Break the equal grid asymmetrically (episode override): make the grid `grid-template-columns:1.08fr .92fr`, and give cell 03 («انتظار» — the episode’s core status) a vermilion top-rule 3px → 7px and its title in `#B43A1A` instead of ink. One cell must dominate (playbook: one dominant element per beat).
- Rewrite the two orphan-prone descriptions shorter (§4) so each fits ≤2 balanced lines at 26px in a ~440px cell: target ≤72 chars.
- Foot line «این اسلاید را نگه دار» (19px grey): raise to **22px** `#5C5448` or delete (the bench card on slide 9 is the save object; this is a second, competing save instruction — keep one save CTA per episode, see §7).

### Slide 8 — Morvariz record · AI-tell 3

**What the viewer gets:** Latin kicker («ONE CASE RECORD · CR-002 / MORVARIZ», MORVARIZ in vermilion Lalezar-Latin), two-line statement, a huge cropped «RECORD» outline ghost mid-slide, and a four-row ledger table pinned to the bottom with red time stamps, dots, names, text, and vermilion pills.

**Font/rendering defects**
- Ledger microtype stack: times Shabnam **19px** vermilion (≈5.2:1 on paper — ratio passes, size fails), who 22px, text 22px, pills **17px** cream-on-vermilion (≈3.5:1 at 17px — both size and ratio fail). The pills («سؤال/پیگیری/پاسخ/تولید») carry the row semantics and are the least legible text on the slide.
- Row 1 who-cell «مسئول اسکن» wraps to two lines, making row 1 ~35 % taller than rows 2–4 and stuttering the dot-column rhythm. Column widths are fixed (`92px 26px 126px 1fr 88px`); 126px at 22px bold Shabnam cannot hold «مسئول اسکن» on one line. → who column 126px → **168px** (take from the text column), or shorten the name in data to «اسکن». (§4 keeps the name; renderer widen is cleaner.) **[shared]**
- Statement 60px two lines is fine; the footer («در انتظار پاسخ»…) at 25px is fine size-wise, flawed copy-wise (§4).
- Kicker: «/ ONE CASE RECORD · CR-002» bidi salad — slash-separated Latin reading LTR inside an RTL flex row; renders acceptably but the eye stumbles. And the grayscale circular Morvariz icon appears *again* here (28px) — third appearance (masthead every slide + here).

**AI-tells / composition**
- This is the episode’s most “screenshot-logic” slide: a data table with status chips, dot timeline, and mono-ish timestamps, dressed in paper colours. The playbook’s core ban is “screenshot + big headline + rounded card”; a fake-UI ledger is the same skeleton with the corners squared. Worse, it is **identical in anatomy across all 18 episodes** (same columns, same pill, same ghost word slot) — the single most repetitive slide in the series.
- «RECORD» ghost: 190px outline Latin, rotated −4°, cropped at the left edge, sitting in the void between statement and ledger. It occupies the exact space where episode-specific evidence should be.
- The void again: statement ends ~35 %, ledger starts ~72 %.

**Exact changes**
- Ledger: row padding 13px → **17px**; times 19px → **23px** weight 700 colour `#B43A1A`; who 22px → **25px**; text 22px → **25px**; pills 17px → **21px**, padding `3px 14px 2px`, colour `#1A1713` text on vermilion (≈4.6:1) **or** vermilion outline + `#B43A1A` text on paper (preferred: pills stop shouting). Dot 15px keep.
- Widen who column 126→168px; shrink time column 92→88px (times are short: ۰۹:۱۰). **[shared]**
- Delete `.mv-ghost` for this episode, or replace «RECORD» with the episode-specific Persian word «پاسخ» outline at 150px, fully inside the slide, stroke alpha .12. A Persian ghost at least belongs to this episode.
- Pull the ledger up: `.mv-ledger{margin-top:auto}` → `margin-top:48px`; fill the freed bottom space by enlarging the footer callout into a proper card: footer text 25px → **28px**, add paper background + 2px ink border + `6px 6px 0 #E4491F` shadow, padding 18px 22px. The statement («در انتظار پاسخ» is a real status) deserves a card; currently it is a footnote.
- Kicker: Latin strings to Manrope 800 20px (`letter-spacing:.06em` *on Latin only*), Persian «در Morvariz» label already in data `morvariz.label` — render the kicker as Persian-first: «در Morvariz · پروندهٔ CR-002» and drop «ONE CASE RECORD» (English filler that says nothing a Persian lab viewer needs).

### Slide 9 — Bench card · AI-tell 1 (the save object; protect it)

**What the viewer gets:** vermilion field; a tilted paper card centre-frame with tape on top, three punch dots, Lalezar title, four checkbox lines (first pre-ticked in vermilion), barcode bottom-right. This is the slide most likely to be screenshotted/saved — and the only one whose *job* is utility.

**Defects**
- **First box is pre-checked.** Semantically the card is a *before-you-start* checklist (title: «قبل از شروع… چک کن»); a ticked first item teaches “item 1 is already done for you”, which either confuses the ticking gesture or implies the example is partially completed. Either remove the tick (all four empty — clean checklist) or tick *all* in the style of a filled example (but then it is not a checklist, it is a record). Recommendation: **all empty**, tick drawn by the user’s pen — the save/screenshot gesture *is* the tick.
- Items are written in completed-passive («چک شد / ثبت شد / معلوم است / آزاد نشد») while the title is imperative («چک کن»). A checklist you tick *before* starting cannot be phrased in the past tense. Rewrite imperative (§4) — this is also the only slide where copy precision directly determines utility.
- Card occupies ~55 % of slide height, floating in vermilion with ~300px empty above and ~320px below. For a *save-and-print* object this is wasteful: on a phone screenshot the card’s text (28px items → ≈10px phone) is legible, but the card could be 15 % larger for free. Barcode bottom-right: pure decoration, and a generic “product” cliché; on a bench card it implies a scannable code that does not exist. Replace with the episode’s real footer («اتاق پرونده · پروندهٔ ۲») set larger, or a hand-drawn arrow annotation «قبل از تولید».
- The vertical side text «CUT HERE · SAVE THIS CARD · CR-002» (`.bench-side`, rotated −90° at `right:-34px`) is **off-slide / invisible** in the render — dead CSS in this render. Either bring it inside (`right:18px`, cream on vermilion, 16px) or delete the element. An invisible save instruction is worse than none.
- Punch dots: three perfect vermilion circles top-centre of the card — binder holes as decoration, evenly spaced, identical. Harmless but generic; keep (they read as “card stock”) — lowest priority.

**Exact changes**
- Card width 884px → **940px**; padding 36/42 → **44/48**; title 64px → **68px**; items 28px → **30px** (`line-height:1.55` keep); item padding 13px → **17px**; boxes 34px keep, radius 4px keep. Remove the first-item `:after` tick for this episode (episode override `.bench-item:first-child .box:after{display:none}`) — or series-wide if the team agrees pre-ticked semantics are wrong everywhere. **[flag shared]**
- Tape: keep, but move to overlap the card’s top edge asymmetrically: currently top-centre-right; set `right:120px; top:-16px; rotate:-3deg; width:150px`.
- Delete barcode (`.bench-foot .bar{display:none}` episode override); bench-foot span 19px → **22px**.
- `.bench-side`: `right:-34px` → **`right:16px`**, colour cream, or remove element entirely. Choose one; do not ship invisible text.
- Reduce float: `.bench-wrap{align-items:center}` keep, but with the larger card the vermilion margins shrink to ~180px top/bottom — acceptable breathing room for a screenshot object.

### Slide 10 — Closing · AI-tell 2

**What the viewer gets:** black field; cream Lalezar quote; one-line CTA; ~50 % empty black; cropped «CASE ROOM» outline ghost along the bottom; next-episode line in vermilion.

**Defects**
- Quote break: line 1 «توقف یک روز، ارزان‌تر از ساخت» / line 2 «دوباره است.» — the second line is two words hanging at the right edge over a void. And «یک روز» is the third invented duration (§0, blocker 3). Rewrite (§4) and set `text-wrap:balance`.
- CTA (Shabnam 28px, cream, vermilion right-border 8px): «این را برای مسئول پذیرش یا اسکن لابراتوار بفرست.» — specific share target is good practice; but «پذیرش یا اسکن» (either/or) dilutes it, and پذیرش is the story’s pressure character — forwarding *to* پذیرش reads as blame assignment. The natural recipient is the scan lead (the person with their finger on the start button). → single role (§4).
- Ghost «CASE ROOM»: 236px outline, `left:-18px`, cropped at right («M» cut). Same cropped-ghost bug as slides 1/4/8. On a closing slide whose job is a clean brand sign-off, a cropped brand name is careless.
- Next-episode block: «قسمت بعد» label 18px grey (≈6px phone) over «پروندهٔ بعدی: سفارش ۱۷:۵۰» Lalezar 39px vermilion — the time in Lalezar at 39px is legible, but the duplicated label (قسمت بعد + پروندهٔ بعدی) says the same thing twice at two sizes. Drop the small label.
- Brand block bottom-left duplicates the masthead «CASE ROOM» + foot «CASE ROOM / اتاق پرونده · ۰۰۲» — the slide ends by saying its own name three times (ghost, brand, foot).

**Exact changes**
- Quote: replace per §4; size 92px → **84px** if the new string is longer, `line-height:1.3`, `text-wrap:balance`, `max-width:940px`.
- CTA: 28px → **30px**, keep right-border, shorten per §4 to one role.
- Ghost: `font-size:236px` → **190px**, `left:24px` (fully inside), `opacity:.42` → stroke alpha equivalent ~.30, or delete for this episode. A closing ghost that fits the frame is a sign-off; cropped, it is an overflow error.
- Fill the void with a *recap*, not decoration: a 3-item mini-recap in Shabnam 26px cream with vermilion ticks (سؤال روی پرونده · مسئول معلوم · تولید تا پاسخ در انتظار), `margin-top:56px`, right-aligned like the CTA. The closing then re-teaches the rule instead of centring a slogan over emptiness — and gives the share recipient a reason to forward.
- Next-episode: delete «قسمت بعد» span; keep «پروندهٔ بعدی: سفارش ۱۷:۵۰» at 39px, colour → `#F4EDDF` with «۱۷:۵۰» in vermilion? Simpler: keep all-vermilion (large text, passes) but align right with the CTA block instead of floating opposite the brand block.

---

## 4. Persian copy — exact replacement strings (old → new)

Conventions: «ـهٔ» ezafe-hamza spellings are retained (they are correct); fixes are register, verb choice, actor clarity, consistency, and length-for-layout. **ZWNJ (‌) must be preserved exactly as shown** in every new string. Locations name the `case-room-data.cjs` EP-02 field unless marked **[hardcoded]** (renderer string — implementation must edit `compose-case-room.cjs`).

### 4.1 Title & cover (blocker: title promises a physical returned impression; content is a scan file)

| # | Location | Old | New |
|---|---|---|---|
| 1 | `coverTitle` | قالب برگشتی | **اسکنِ نصفه در صف تولید** ⚠ cross-ref: CR-001 `closing.next` («پروندهٔ بعدی: قالب برگشتی») must change in the same commit to «پروندهٔ بعدی: اسکنِ نصفه در صف تولید». If the team prefers keeping the series title, the fallback is to keep «قالب برگشتی» and accept the mismatch — but then slide 9 must not hedge with «یا قالب» (see #14). |
| 2 | `coverHook` | اسکن در صف بود، اما یک گوشهٔ قوس پوشش نداشت. کسی سؤال را نپرسید. | **اسکن در صف بود؛ یک گوشهٔ قوس پوشش نداشت. کسی نپرسید چرا.** (shorter, no «را» orphan; break falls after «نداشت.») |
| 3 | **[hardcoded, `coverSlide` fact rows]** | ۱۰ اسلاید · ۱۰ شاهد | *(delete row — duplicates footer folio; see slide 1 changes)* |
| 4 | `scene.place` | اتاق اسکن ← پذیرش | **اتاق اسکن · پذیرش** (arrow removed — direction was ambiguous in RTL) |

### 4.2 Scene (slide 2)

| # | Location | Old | New |
|---|---|---|---|
| 5 | `scene.lead` | فایل اسکن رسیده و در صف تولید است. مسئول اسکن می‌بیند یک سمت قوس ناقص است. اگر امروز کار شروع شود، فردا دیر است؛ اگر امروز بپرسد، شاید امروز حل شود. | **فایل اسکن رسیده و توی صف تولید است. مسئول اسکن می‌بیند یک سمت قوس پوشش ندارد. اگر امروز شروع کنیم، فردا دیر می‌شود؛ اگر امروز بپرسد، شاید امروز حل شود.** (adds explicit subject «اگر امروز بپرسد» → anchored to مسئول اسکن from previous sentence; «دیر می‌شود» completes the idiom. Still 3 lines at 30px — acceptable once lead is no longer orphaned: verify break does not strand «شود.»; if it does, use the shorter fallback: «فایل اسکن رسیده و در صف تولید است. یک سمت قوس پوشش ندارد. امروز بپرسد، شاید امروز حل شود؛ شروع کند، فردا دیر است.») |
| 6 | `scene.lines[1]` (پذیرش) | دکتر عجله دارد. | *(keep — best dialogue in the episode)* |
| 7 | `scene.lines[2]` | عجله‌اش با حدس من حل نمی‌شود. | *(keep verbatim everywhere, incl. caption — it is the episode’s voice)* |

### 4.3 Evidence (slide 3)

| # | Location | Old | New |
|---|---|---|---|
| 8 | **[hardcoded, `evidenceVisual('scan')` lab]** | پوشش قوس کامل نیست<br>ناحیهٔ مشخص‌شده باید قبل از تولید بررسی شود | **ناحیهٔ باز در گوشهٔ قوس**<br>**این قسمت باید قبل از تولید بررسی شود** (kills the verbatim repeat of the sheet title; sub-line shortened to fit 24px) |
| 9 | `evidence.rows[0].v` | Lower_Arch_v2 (نمونه) | **نمونهٔ نمایشی: Lower_Arch_v2** — and wrap `Lower_Arch_v2` in `<span class="mono" dir="ltr">` at render (renderer: `evidenceVisual`/rows escape — **[shared, check existing escaping]**). If markup in data is not allowed, alternative plain string: **Lower_Arch_v2 ـ نمونه** (keeps Latin run intact, examplesuffix after a visible dash; still needs the isolate span to be safe). |
| 10 | `evidence.notes[0]` (n1) | ناحیهٔ ناقص با دایره مشخص شده | *(delete — meta-commentary; the circle is visible)* |
| 11 | `evidence.notes[1]` (n2) | ادامه ندادن، تصمیم است؛ ثبتش کن | **شروع نکردن هم یک تصمیم است؛ ثبتش کن.** (infinitive «ادامه ندادن» → finite contrast شروع نکردن; register now consistent colloquial-imperative throughout) |

### 4.4 Compare (slide 4)

| # | Location | Old | New |
|---|---|---|---|
| 12 | `compare.rows[0].a` | در جریان، حدسی | **در جریان است؛ جواب ندارد** |
| 13 | `compare.rows[2].b` | مسئول اسکن و پذیرش | **مسئول اسکن** (one owner — two owners contradicts the episode’s own rule, slide 7 point 02; پذیرش *sends*, اسکن *owns* the wait) |
| 14 | `compare.note` | هر روزی که ابهام بی‌جواب بماند، اصلاح فایل سخت‌تر و دیرتر می‌شود. | *(keep — plain, true, correctly sized once raised to 26px)* |
| 15 | *(new, renderer)* per-column consequence strip, bad column | — | **نقص بعد از ساخت دیده می‌شود و کار از اول شروع می‌شود.** |
| 16 | *(new, renderer)* per-column consequence strip, good column | — | **پاسخ و فایل اصلاحی کنار همان سؤال می‌ماند.** |

### 4.5 Root map (slide 5)

| # | Location | Old | New |
|---|---|---|---|
| 17 | `root.statement` | ابهام بی‌جواب وارد خط تولید شد و آن‌جا تبدیل به حدس شد. | **یک سؤالِ بی‌جواب رفت توی خط تولید و همان‌جا تبدیل به حدس شد.** (names the missing object — a *question*, not abstract «ابهام» travelling by itself; breaks cleanly after «تولید» at 68px) |
| 18 | `root.breakNote` | بین مشاهدهٔ نقص و تولید، یک سؤال ثبت‌نشده فاصله انداخت. | **بین دیدنِ نقص و شروعِ تولید، یک سؤالِ بی‌جواب جا افتاد.** («فاصله انداخت» is a verb-calque; «جا افتاد» is the idiom. «ثبت‌نشده» → «بی‌جواب» to match the statement’s term.) |
| 19 | `root.verdict` | ابهام را قبل از تولید بنویس، نه بعد از آن. | **سؤال را قبل از تولید بنویس؛ بعدش دیگر دیر است.** — no: still repeats the rule. Use a *consequence*, since the rule gets its own slide: **سؤالِ جاافتاده، وسط تولید برمی‌گردد.** (sets up slide 7 instead of pre-empting it) |
| 20 | `root.nodes[0].sub` | اسکن در صف | **فایل در صف تولید** (matches scene/caption vocabulary) |

### 4.6 Cost (slide 6)

| # | Location | Old | New |
|---|---|---|---|
| 21 | `cost.word` | توقف | **ساخت دوباره** (the cost *is* the remake; توقف is the cure — see §3 slide 6. Two-word word → cap size 180px, verify fit.) |
| 22 | `cost.lead` | توقف کوتاه برای پرسیدن، از ساخت دوباره ارزان‌تر است؛ حتی وقتی دکتر عجله دارد. | **یک سؤالِ کوتاه قبل از شروع، از یک ساختِ دوباره ارزان‌تر است؛ حتی وقتی دکتر عجله دارد.** (subject now parallel: سؤال vs ساخت; sized for full-width 2-line break after «ارزان‌تر است؛») |
| 23 | `cost.impacts[0]` | زمان ساخت صرف حدس شد | **وقت تکنسین صرفِ حدس شد** (named actor, unambiguous word order) |
| 24 | `cost.impacts[1]` | فایل اصلاح‌شده دیرتر رسید | **فایل اصلاح‌شده بعد از شروع ساخت رسید** (concrete, no invented duration) |
| 25 | `cost.impacts[2]` | فشار به تکنسین و پذیرش منتقل شد | **پذیرش ماند برای توضیحِ جوابِ دیررسیده** (actor + action instead of agentless passive «منتقل شد») |
| 26 | `cost.note` | یک سؤال، دو روز اختلاف | **یک سؤالِ صبح، یا یک ساختِ دوباره** (removes the invented «دو روز»; aligns with ۰۹:۱۰→۰۹:۳۵) |

### 4.7 Rule (slide 7)

| # | Location | Old | New |
|---|---|---|---|
| 27 | `rule.statement` | ابهام را قبل از تولید بنویس، نه بعد از آن. | *(keep here only — its one legitimate home; slide 5’s copy is changed per #19. The «نه بعد از آن» stock contrast is tolerated once, as the episode’s single placard sentence, provided it no longer appears twice.)* |
| 28 | `rule.points[0].text` (سؤال) | سؤال را با جزئیات روی پرونده ثبت کن؛ «مشکل دارد» کافی نیست. | **جزئیات سؤال را روی پرونده بنویس؛ «مشکل دارد» کافی نیست.** (shorter by 8 chars; still resolved negation «کافی نیست» must not strand — with `text-wrap:balance` at 26px it will sit on line 2 *with* «مشکل دارد») |
| 29 | `rule.points[1].text` (مسئول) | معلوم باشد چه کسی منتظر پاسخ است و چه کسی پیگیری می‌کند. | **یک نفر در لابراتوار منتظر پاسخ کلینیک باشد، یک نفر هم پیگیری کند.** (assigns the two roles to sides of the handoff, which the old string left floating) |
| 30 | `rule.points[2].text` (انتظار) | وضعیت کار تا رسیدن پاسخ «در انتظار» بماند، نه «در جریان». | **تا پاسخ نیامده، وضعیت کار «در انتظار» بماند، نه «در جریان».** (17 chars shorter; negation pair stays together at 26px balanced) |
| 31 | `rule.points[3].text` (پاسخ) | جواب و فایل اصلاحی هم روی همان پرونده بماند. | *(keep)* |

### 4.8 Morvariz record (slide 8)

| # | Location | Old | New |
|---|---|---|---|
| 32 | `morvariz.statement` | سؤال و پاسخ کنار همان پرونده می‌مانند و آزادسازی تولید به پاسخ گره می‌خورد. | **سؤال و پاسخ کنار همان پرونده می‌مانند و شروع تولید منوط به پاسخ کلینیک است.** («آزادسازی تولید… گره می‌خورد» is bureaucratic metaphor; «شروع تولید منوط به پاسخ» is what a lab actually says. Length +6 chars — statement at 60px/2 lines absorbs it; verify break after «پرونده».) |
| 33 | `morvariz.rows[3].text` (تولید ۰۹:۳۶) | فقط پس از پاسخ آزاد شد | **تولید فقط بعد از پاسخ شروع شد** (adds the missing subject; «آزاد شد» → «شروع شد» matches #32’s verb) |
| 34 | `morvariz.footer` | «در انتظار پاسخ» یک حالت واقعی است، نه تأخیر پنهان. | **«در انتظار پاسخ» یک وضعیتِ ثبت‌شده است؛ یعنی کار عمداً نگه داشته شده است.** (playbook §5b: kill the stock «نه…» pivot; say the positive claim once.) |
| 35 | `morvariz.rows[0].who` | مسئول اسکن | *(keep; renderer widens column per §3 slide 8 rather than abbreviating the role)* |

### 4.9 Bench card (slide 9) — imperative rewrite (see §3)

| # | Location | Old | New |
|---|---|---|---|
| 36 | `bench.title` | قبل از شروع با اسکن یا قالب، این چهار خط را چک کن. | **قبل از شروعِ کار با فایل اسکن، این چهار خط را چک کن.** (removes the «یا قالب» hedge; aligns with the episode’s actual subject — a file. If #1’s title change is rejected and «قالب» stays in the title, keep «با اسکن یا قالب» here and accept the hedge knowingly.) |
| 37 | `bench.items[0]` | کامل بودن پوشش قوس و لبه‌ها چک شد | **پوشش قوس و لبه‌ها را دور تا دور چک کن** |
| 38 | `bench.items[1]` | سؤال با توضیح و تصویر روی پرونده ثبت شد | **سؤال و عکسِ ناحیهٔ ناقص را روی پرونده ثبت کن** («تصویر» → «عکس» is the lab’s word; object now concrete) |
| 39 | `bench.items[2]` | مسئول پیگیری پاسخ معلوم است | **نامِ مسئولِ پیگیریِ پاسخ را روی پرونده بنویس** |
| 40 | `bench.items[3]` | تولید تا رسیدن پاسخ آزاد نشد | **تا پاسخ نیامده، تولید را شروع نکن** (imperative, active; «آزاد نشد» passive-negative impossible to tick prospectively) |

### 4.10 Closing (slide 10)

| # | Location | Old | New |
|---|---|---|---|
| 41 | `closing.quote` | توقف یک روز، ارزان‌تر از ساخت دوباره است. | **توقفِ صبح، ارزان‌تر از ساختِ دوباره است.** (kills invented «یک روز»; ties to the ۰۹:۱۰ scene and the 25-minute resolution on slide 8) |
| 42 | `closing.cta` | این را برای مسئول پذیرش یا اسکن لابراتوار بفرست. | **این را برای مسئول اسکن لابراتوار بفرست.** (one role, the person who can act on it; پذیرش removes the blame-reading) |
| 43 | `closing.next` | پروندهٔ بعدی: سفارش ۱۷:۵۰ | *(keep — but render without the duplicate «قسمت بعد» label, §3 slide 10)* |

### 4.11 Hardcoded strings that must change with the above

- `compose-case-room.cjs:617` mini-scan label — see #8. **[shared file, episode-specific string in shared code — the `scan` visual is used by this episode; check no other episode uses `visual:'scan'` before editing in place.]**
- `compose-case-room.cjs` cover fact rows — see #3.
- `compose-case-room.cjs` rule-foot «این اسلاید را نگه دار» — keep only if slide-7 footer raised per §3; otherwise delete (one save CTA policy, §7).

---

## 5. Caption audit (`texts.fa`, identical in draft JSON and `case-room-data.cjs`)

**Current fa caption (abridged):** «فایل اسکن رسیده و در صف تولید است. مسئول اسکن متوجه می‌شود یک گوشهٔ قوس پوشش ندارد. پذیرش می‌گوید دکتر عجله دارد؛ اما عجله با حدس حل نمی‌شود. ¶ اگر کار همین امروز شروع شود، نقص بعد از ساخت کشف می‌شود… ¶ مسیر دوم به یک عادت ساده نیاز دارد: … ¶ در Morvariz سؤال و پاسخ روی همان پرونده ثبت می‌شوند… اسلایدها را ببین و کارت میز آخر را ذخیره کن.» + hashtags `#Morvariz #اتاق_پرونده #لابراتوار_دندانسازی`.

Findings:

1. **First line earns nothing.** It opens in flat present-tense narration with no time, no tension, no voice. The episode’s hook material — ۰۹:۱۰, the dialogue «عجله‌اش با حدس من حل نمی‌شود.» — exists in the slides and is *edited down* in the caption («اما عجله با حدس حل نمی‌شود» is the same line with the person removed). SKILL §2: “first line is a concrete hook that earns the tap.”
2. **It is a slide transcript.** Paragraph 1 = slide 2 lead; ¶2 = slides 4–5; ¶3 = slide 7 points in order; ¶4 = slide 8. SKILL §4: “write the caption as the expanded article, not a repeat of the slides.” A reader who has swiped gets zero new information; a reader who has not swiped gets the whole episode spoiled in prose, removing the reason to swipe.
3. **Structure tells.** A colon-introduced three-item habit list (rule-of-three, playbook §5) that mirrors slide 7’s grid exactly; every paragraph ends with a tidy transition (the “every paragraph ends on a transition” self-check item).
4. **CTA is factually fuzzy.** «کارت میز آخر» — the bench card is slide **9 of 10**, not the last slide. A saver hunting the “last slide” lands on the closing quote. Name the slide number.
5. **Two competing end-actions** are actually present in the wider post (slide 10 CTA = share; caption end = save) with no hierarchy. Per playbook: one natural action per caption; let slide 10 carry the share (it is physically adjacent to the content that motivates sharing) and let the caption carry the save (its bench-card reference is concrete).
6. **Goodhart check:** no banned lexicon (no جامع/یکپارچه/هوشمند), no fake counts, no emoji, 3 hashtags (house style) — these pass. The fa disclaimer («این کاروسایل از دادهٔ نمایشی…») exists in the draft and should stay attached per pipeline, not edited into the caption text itself.
7. **Alt texts (draft):** slide 2’s alt is exemplary (full scene transcription). Slide 4’s alt omits the note and — because it was presumably written from intent, not the broken render — describes the highlight correctly, i.e. the alt now *contradicts the pixels* until §3 slide 4 is fixed. Slide 1’s alt repeats the hook including the orphaned phrasing; update to #2’s new hook when copy changes. Alt texts must be re-checked after re-render, not assumed.

### Revised fa caption (replacement `texts.fa.text`; hashtags unchanged)

```
صبح ساعت ۰۹:۱۰ اسکن رسید و مستقیم رفت توی صف تولید. مسئول اسکن یک گوشهٔ قوس را دید که پوشش ندارد. پذیرش گفت دکتر عجله دارد. جواب مسئول اسکن هم همان یک جمله بود: «عجله‌اش با حدس من حل نمی‌شود.»

مسئله صبر کردن یا عجله کردن نیست؛ مسئله این است که نقصِ همین الان، یا با یک سؤال حل می‌شود، یا بعد از ساخت برمی‌گردد و کار از اول شروع می‌شود. فرقش فقط یک ردیف روی پرونده است: سؤال کجا ثبت شده، چه کسی منتظر پاسخ است، و فایل اصلاحی دقیقاً کنار همان سؤال نشسته یا توی یک گفت‌وگوی جدا گم شده.

در Morvariz سؤال، پاسخ و اسکن اصلاح‌شده روی همان پرونده می‌مانند و تولید وقتی شروع می‌شود که پاسخ رسیده باشد؛ «در انتظار پاسخ» یک وضعیت ثبت‌شده است، نه معطلیِ بی‌خبر.

کارت میز اسلاید ۹ را ذخیره کن؛ دفعهٔ بعد که اسکنِ نصفه رسید، قبل از شروع تولید همان چهار خط را نگاه کن.
```

Why this shape: line 1 = time + scene + the episode’s best spoken line, verbatim from slide 2 (voice survives the trip from slide to caption). ¶2 = the *idea* (one row on the file) stated abstractly — new information beyond the slides, no slide-by-slide recap, no three-item list. ¶3 = product truth in one breath, using corrected #32/#34 language. Final line = **one** action (save), with the correct slide number (۹). ~120 words; matches the length class of sibling captions without copying their paragraph skeleton. No em-dash staging, no «نه فقط… بلکه», no hashtags in body. (The en/ar/de captions in the draft mirror the old fa structure and should be re-translated from this text in the same change — out of scope for the fa-first audit, flagged as follow-up.)

---

## 6. Cover thumbnail & save/share mechanics

**Thumbnail (feed, ~240px):** Title passes (132px Lalezar, «قالب برگشتی» identifiable). Hook bar fails (28px cream-on-vermilion, orphan break — at 240px it is a red rectangle with white noise). Story visual fails (arch motif + red gap too small to read as “missing corner”; nothing in the thumb says *scan*). Net: a viewer taps for the title’s curiosity, not for a understood problem. After §3 slide-1 changes (520px arch, gap ≥36px at full size, hook shortened #2, hook background changed to ink `#171512` with cream text and a vermilion underline rule — contrast ≈12:1 at 28px, readable at thumb size), re-test at 240px.

**Save trigger:** slide 9 bench card is a real utility object (checklist) — the strongest save mechanic in the episode. Reinforcement needed: (a) imperative items (#37–40) so the screenshot is *usable*, (b) no pre-ticked box, (c) larger card, (d) caption names «اسلاید ۹». Slide 7’s «این اسلاید را نگه دار» footer is a competing save instruction for a weaker object (a slogan) — remove it (§3 slide 7) so the episode has exactly one save target.

**Share trigger:** slide 10 CTA (#42) forwards to a named role — correct instinct, diluted by «پذیرش یا». With #42 (single role) + the new 3-item recap on slide 10 (§3), the share has a self-contained payload: a forwarded closing slide alone still teaches the rule. Currently the closing is a bare slogan over a void; forwarding it forwards a mood, not a lesson.

**Series-level note (for episodes beyond EP-02):** slides 5/8/10 voids and ghost-cropping are renderer behaviours (`margin-top:auto` pinning + uncropped ghost positioning), so every episode in Vol 1 likely exhibits them. Fixing them per-episode with overrides would bake in divergence; the **[shared]** items in §8 should be done once, series-wide, then EP-02 re-rendered as the proof case.

---

## 7. Renderer/data facts an implementer must know (verified in code)

1. **Episode accent is currently dead code for colour.** `case-room-data.cjs` EP-02 sets `accent:'#7FE0D4'`, but `frame()` ignores `ep.accent` and uses `VOLUMES[]` (Vol 1 = `#E4491F`, cream fg). That is why the render is vermilion despite the data saying teal. Editing `accent` in data will change *nothing* visually. Either wire `ep.accent` through (and decide Vol-1 colour policy) or delete the field’s pretence. **[shared decision]**
2. **Compare highlight follows DOM order, not semantics** (§3 slide 4). Fix once, re-render all compare slides, eyeball each.
3. **Cost word auto-size** can overflow for two-word costs — cap added in §3 slide 6.
4. **Noise layer** sits at z-40 over all text (§1.4).
5. **Ghost elements** (cover/cmp/mv/close) are positioned to crop by design (`bottom:-36px`, `left:-34px`…). Either position inside or remove — cropping is the bug, repeated four times.
6. **Bench side-text** is positioned off-slide (§3 slide 9) — invisible in every bench render, presumably.
7. **Overflow warnings** in `compose-case-room.cjs` deliberately skip decorative pages (`cover`, `close`) — which is how slide 1’s stamp clipping shipped without a warning. After fixing, consider extending the check to absolute-positioned elements’ bounding boxes on cover/close. **[shared, optional]**

---

## 8. Consolidated design-change list (exact values, implementable)

**Global / [shared] (apply once, proof on EP-02):**
- Noise: `.slide:after{opacity:.16}` → **`.07`**; `z-index:40` → **`1`**.
- Text-colour discipline: `#E4491F` text only at ≥43px or as fill; text ≤30px vermilion → **`#B43A1A`**; small text *on* vermilion → **`#1A1713`** (not cream). Unify muted greys to **`#5C5448`**.
- Floor: no Shabnam below **24px** except masthead/footer folio (18–19px, non-load-bearing); load-bearing minimum **26px**.
- `text-wrap:balance` on `.cover-hook`, `.scene-lead`, `.cost-lead`, `.rule-point .pd`, `.close-quote`, `.cmp-note`.
- Rail case number: `۰۰۲` → **`۲`** at 19px (keep padded form only ≥30px Lalezar). **[shared]**
- Latin display strings (mast, mv-kicker span, close-brand): Lalezar → **Manrope 800**, `letter-spacing:.04em` Latin-only.
- Ghosts: position fully inside slide or `display:none` per class; never negative-offset cropped. **[shared]**
- Compare highlight semantics by path, not DOM class. **[shared, blocker]**
- Bench side-text inside frame (`right:16px`) or element removed. **[shared]**

**EP-02 episode overrides (in `compose-case-room.cjs` scene functions or a per-episode CSS block — implementer’s choice, but do not fork the shared CSS values above):**
- S1: stamp `bottom:10px`; art-cap inside box; cover-art **520×520**, teeth r19±jitter, gap circle r64/sw7, gap arc sw10; cover ghost off; fact rows 23px, «سندها» row out; hook bg `#171512` (data hook text #2), hook 28px→**30px** Shabnam 700, max-width 880px.
- S2: clock deleted (or hands 275°/60°); scene-time **186px/lh1**; kicker ink-on-vermilion 24px; lead/dialogue no longer bottom-pinned (`margin-top:44px`); strip shadows/rotations varied per §3; who-labels 22px bold ink (cream on black strip).
- S3: tapes on sheet corners (clipped edges, §3); mini-scan SVG 300×160, label 26px, sub 24px ink; sheet 920px; rows padding 12px; note-1 deleted, note-2 24px/300px overlapping sheet corner; instruction scrap bottom-right 24px.
- S4: consequence strips in-column (§4 #15–16); ghost off; labels 22px, values 25px, rows padding 16px; good column shadow ink, bad column vermilion; rotations +0.8°/−1.8°.
- S5: statement **68px** (new string #17); nodes min-height **250px**, label 42px, sub **24px** (ink-on-vermilion on broken node), numeral **22px `#B43A1A`** inline-start; drawn jagged break connector; verdict 54px, new string #19.
- S6: word «ساخت دوباره» ≤180px; grid stacked (lead 940px/32px, card full-width, items 27px/14px padding); halftone patch restored behind card.
- S7: points `margin-top:64px`; descriptions **26px** balanced (new strings #28–30); cell-03 accent (7px vermilion rule, `#B43A1A` title); footer save line deleted or 22px.
- S8: ledger who-col **168px**, times **23px `#B43A1A`**, who/text **25px**, pills **21px** outline-style; rows padding 17px; ghost «RECORD» → «پاسخ» 150px inside or off; ledger `margin-top:48px`; footer becomes bordered card 28px.
- S9: card **940px**, padding 44/48, title 68px, items **30px**/17px padding, **no pre-tick**, barcode off, foot span 22px, tape overlap top edge.
- S10: quote 84px balanced (string #41); CTA 30px (string #42); ghost 190px fully inside; 3-item recap block added (26px, vermilion ticks, `margin-top:56px`); «قسمت بعد» label removed.

---

## 9. Top-5 must-fix (in order; re-render + full visual re-read after each batch)

1. **Unclip slide 1 and make the thumb tell the story.** Stamp/caption off the rail (§8 S1); enlarge the arch so the red-circled missing corner is identifiable at 240px; ink hook bar. *Why first:* the cover is the only slide most people will ever see.
2. **Fix slide 4’s inverted highlight + fill the columns.** Semantic bad-row styling; consequence strips inside each column; ghost words out. *Why:* a correctness inversion on the slide whose entire job is comparison.
3. **Kill the three-duration contradiction.** Apply #26 («یک سؤال، دو روز اختلاف» → no-days), #41 («توقف یک روز» → «توقفِ صبح»), keep slide 8’s 25-minute resolution as the canonical timeline. *Why:* internal fake specificity (C6) — the episode’s credibility in one detail.
4. **De-void the episode.** Slides 1, 2, 5, 6, 7, 8, 10: remove `margin-top:auto` bottom-pinning where §3 specifies, redistribute to ≥75 % ink coverage, remove/uncrop all four ghosts, delete slide 2’s lying clock. *Why:* the empty belly is the dominant AI-tell and it starves every beat it touches; fixing it per-slide (§3 values) is most of the redesign.
5. **Raise the floor + rewrite the bench card + caption.** No Shabnam <24px load-bearing (§8); bench items imperative (#37–40), no pre-tick, bigger card; caption replaced (§5) with slide-9 save CTA; single-role share CTA (#42). *Why:* phone legibility is binary — below the floor the episode’s best content (mini-scan instruction, ledger pills, node subs) simply does not exist for the viewer.

**Acceptance check before staging a re-render of EP-02:** render all 10, view at 100 % *and* at 240px-wide thumbnails; confirm (i) no element intersects a rail, (ii) pink sits only on «شروع با حدس», (iii) the only durations in the episode are ۰۹:۱۰/۰۹:۱۲/۰۹:۳۵/۰۹:۳۶, (iv) every text block ≥24px Shabnam except folio, (v) no orphan last-lines on slides 1/2/6/7/10, (vi) bench card tickable (all boxes empty, imperative items), and re-run `validate.mjs` + `slop-audit.mjs` on the updated draft (copy changes in §4 touch both the data file and the draft JSON — they must move together).

---

*Blockers & honesty note:* the draft for this episode was found at `tools/social-studio/content/drafts/2026-12-27-case-room-002-impression.json` (the `*cr-002-impression*.json` glob as briefed did not match because the filename carries the date prefix — content verified by reading the file and cross-checking its caption/altTexts against the data file; they agree). No render was regenerated for this audit (read-only brief); all “after” values are prescriptions against the current 01–10.jpg renders. Contrast figures are computed from CSS hex values, not a WCAG tool pass on the JPEGs.
