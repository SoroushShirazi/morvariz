# EP-10 — CR-010 «قیمت را بعد از کار گفتیم» — Anti-AI-Slop Redesign Audit

- **Episode:** CR-010 · دفتر دوم (Vol 2) · accent deep teal `#0E6B63` · motif `tag`
- **Files inspected:** all 10 JPGs in `Morvariz-Content-Studio/03-Processed-Assets/posts/fa/case-room/cr-010-price/01.jpg` … `10.jpg` (read individually, full size); entry `cr-010-price` in `Morvariz-Content-Studio/00-Brand-System/templates/case-room-data-extra.cjs` (lines 133–256); draft `tools/social-studio/content/drafts/2026-12-28-case-room-010-price.json`; skill `anti-slop-instagram` SKILL.md + `references/anti-slop-playbook.md`; skimmed `compose-case-room.cjs` (scene/evidence/compare/root/cost/rule/morvariz/bench/closing builders, lines 585–867) and `case-room-zine-style.cjs` (full).
- **Scope discipline:** shared renderer/data/draft/calendar/images were read-only. Nothing was edited, re-rendered, validated, staged or committed by this audit. Every implementable change below is a specification for whoever owns the shared files.
- **Severity scale (AI-tell / template defect):** `0` crafted & specific · `1` mild template residue · `2` clear template/generic repetition · `3` severe — misleading, contradictory, inverted or physically broken.

---

## 1. Overall verdict

**DO NOT PUBLISH AS-IS — redesign pass required. Concept is strong; execution is broken in two load-bearing places.**

The idea passes the playbook's first tests: one sentence («قیمت را بعد از کار گفتیم»), a concrete audience moment (invoice arrives, clinic rejects two lines), a point of view (price belongs on the case *before* work, not in a phone call), no aspirational puffery, no invented metrics. The bench card (slide 9) is a genuine save artifact and the closing CTA names real roles (مدیر مالی، مسئول پذیرش).

What fails is craft and renderer honesty:

1. **Slide 3 contradicts itself.** A hard-coded mini-table in the renderer (not the episode data) says قیمت پایه از قرارداد/کاتالوگ, while the real rows directly underneath say قیمت پایه فقط در پیام شخصی. The slide simultaneously tells the good story and the bad story.
2. **Slide 4 colours the wrong side.** The pink/red "bad" highlight lands on the *good* column (قیمت روی پرونده) and leaves the bad column (قیمت شفاهی) clean cream. Semantics are inverted.
3. **Deep teal on ink black fails contrast** (~2.9:1) exactly where the design shouts loudest: the slide-6 poster word and slide-10 next-episode line.
4. **Orphan line breaks are systemic** (گفتیم / ببند. / باشد. alone on their lines; شده. torn from هماهنگ on slide 2), and the cover's stamp physically collides with and clips the fact sheet.
5. **Dead voids dominate slides 2, 5, 6, 7, 8, 10** — content is pinned to top or bottom, 35–55% of each slide is empty paper/black. This is the single most "generated template" tell in the episode: identical skeleton, content sprinkled at the edges.

Episode-level AI-tell severity: **2** (clear template), with slides 3 and 4 at **3** because the template there actively misinforms. The concept, copy voice and bench-card idea are salvageable without a rewrite — the fixes are renderer logic, spacing distribution, contrast tokens and ~15 precise string swaps.

---

## 2. Cross-cutting typography findings (all slides)

Canvas is 1080×1350. A phone feed renders it at ~390px wide (scale ≈ 0.36) and a profile-grid thumbnail at ~120px (scale ≈ 0.11). Sizes below are quoted at 1080px with phone equivalents.

### 2.1 Lalezar (display — `case-room-zine-style.cjs` lines 27–36, 64, 82, 104, 125, 144, 159, 170, 184, 201, 216)

- At 90–236px Lalezar is legible and distinctive; single weight 400 is forced (`font-weight:400 !important`), so there is no faux-bold smearing. Good.
- At 34–46px (rule-point titles, root-node labels slide 5, compare headings slide 4) Lalezar's counters fill in: teeth of س/ش and the bowls of ص/ع merge at phone size. `تغییر` and `ردیف` (slide 7, 45px → ~16px on phone) are borderline; their dots are visible but the skeleton is muddy.
- **Persian digits in Lalezar are the weakest glyphs in the deck.** U+06F0 `۰` is a small lozenge that reads as Latin `o`/`0` at any size below ~60px: slide 7 numerals `۰۱ ۰۲ ۰۳` render as `o1 o2 o3`; slide 5 node numerals `۰۱–۰۴` (17px Shabnam, worse) are unreadable on a phone. Slide 2's `۱۱:۱۵` at 214px survives only because context (clock) disambiguates: the two `۱`s are plain vertical bars indistinguishable from Latin `11`, and `۵` is the heart-shaped glyph — a reader could genuinely parse the time as "11:15" Latin, which is harmless here but proves the digit system is accidental, not designed.
- **Hamza/ezafe:** `دامنهٔ`, `پروندهٔ`, `سؤال‌دار` — the `ٔ` sits above the ه/ل and merges with neighbouring dots at ≤28px (top-left folio `پروندهٔ ۰۱۰` at 19px is the worst case in the deck; it renders as near-gibberish `پروندهٔ olo`-like). At display sizes (≥54px) it is clear.

### 2.2 Shabnam (body — regular/medium/bold woff2, zine lines 10–13)

- Shabnam itself is correctly joined, ZWNJ-aware and highly legible **at ≥23px**. The deck repeatedly drops below that: folio/meta at 16–20px (`rail-bottom` 16px, `case-tag` 19px, evidence subtitle 20px, compare row labels 19px, Morvariz pills 17px, cover art caption 16px). At 0.36 scale those are 5.8–7.2px — below comfortable reading size without pinch-zoom. The skill floor is body ≥22px; several elements violate it (see §5 for exact bumps).
- **ZWNJ (نیم‌فاصله) is preserved in almost all data strings** (`می‌گوید`, `صورت‌حساب`, `تغییرهای`, `ردیف‌ها`, `دوباره‌کاری`) and renders correctly in Shabnam. **One exception, and it is in the biggest word in the episode:** data `cost.word = 'صورتحساب سؤال‌دار'` is missing the ZWNJ — slide 6 prints `صورتحساب` as one over-joined blob. (Precision note: the renderer does *not* strip ZWNJ from the rendered word — `compose-case-room.cjs:786` strips it only from the length count used for auto-sizing. The defect is in the data string.) Slide 4's label `صورت‌حساب نهایی` *does* carry ZWNJ in data, so the deck is also internally inconsistent.
- **Digit system is mixed without a rule.** Latin: `CR-010`, `EX-01`, `10 EXHIBITS`, masthead. Persian: case numbers `۰۱۰`, all times `۱۱:۱۵`, `۰۹:۱۰`… in the slide-8 ledger at 19px Shabnam, where `۰` again reads as `o` (`09:10` looks like `o9:1o`). Recommendation in §5: ledger timestamps switch to Latin digits in an LTR span (the `.mv-row .t` class already sets `direction:ltr`); the big scene time stays Persian (display context protects it); case numbers in folios bump to ≥22px or switch to Latin to match `CR-010` beside them.
- **Punctuation:** Persian `،؛؟` are correct throughout. Guillemets `«»` render acceptably in Shabnam at ≥24px (`«قیمت همان قبلی است»`, cover hook) but degrade to `((…))`-looking brackets at 22px in slide 4's `«همان قبلی»`. No ellipsis abuse, no exclamation stacks, no em-dash chains in Persian copy — clean on this axis.

### 2.3 Contrast (computed, sRGB)

| Pair | Ratio (approx.) | Verdict |
|---|---|---|
| Ink `#1A1713` on newsprint `#F3EBDD` | ~13 : 1 | AAA — pass everywhere |
| Paper `#FBF5EA` on deep teal `#0E6B63` | ~5.7 : 1 | AA normal — pass (slides 2, 9) |
| Deep teal `#0E6B63` on newsprint/paper | ~5.4 : 1 | AA normal — pass for ≥22px bold kickers |
| **Deep teal `#0E6B63` on ink `#171512`** | **~2.9 : 1** | **FAIL — even AA large-text (3:1). Affects slide 6 word, slide 10 next-line, slide 2 black-strip speaker label** |
| Muted `#645B4F` on paper | ~5.9 : 1 | Pass AA; legibility limited by size (19–20px), not contrast |
| Red-brown `#9E2A0E` on pink `#F7D3C4` | ~6.5 : 1 | Contrast passes; **semantics inverted** (slide 4) |

---

## 3. Severity per slide

| Slide | Beat | Severity | One-line rationale |
|---|---|---:|---|
| 01 | Cover | **3** | Stamp overlaps + clips fact sheet; گفتیم orphan; 35% void; generic tag doodle + perfect halftone grid |
| 02 | Cold-open scene | **2** | Clock hands hard-coded to ~6:20 while time reads ۱۱:۱۵; 40% void; identical qstrips |
| 03 | Evidence A (invoice) | **3** | Hard-coded mini-table contradicts the real rows beneath it; floating tapes; red off-palette values |
| 04 | Comparison slips | **3** | "Bad" pink/red highlight applied to the *good* column; ghost words fill a 50% void |
| 05 | Root-cause map | **2** | Four identical boxes in perfect row; ببند. orphan; verdict repeats slide 7 verbatim |
| 06 | Cost poster | **2** | Teal-on-black ~2.9:1; صورتحساب missing ZWNJ in largest type; bottom 55% pure black void |
| 07 | Rule page | **2** | Same imperative as slide 5 verdict (3rd repetition); 3rd point stranded; mid-slide void |
| 08 | Morvariz record | **2** | باشد. orphan; RECORD ghost template; double masthead branding; 17px pills |
| 09 | Bench card | **2** | Best slide, but first box is pre-ticked by CSS, fake uniform barcode, tape/punch-dot decorations |
| 10 | Closing | **2** | Aphorism near-duplicates slide 4 verdict; CASE ROOM ghost cropped at right edge; teal-on-black next-line |

No slide scores 0 or 1. That is the template problem in one table: every beat is filled by the same skeleton (folio → kicker → big block pinned top/bottom → ghost/stamp decoration), so even the good slides (9) carry template residue.

---

## 4. Slide-by-slide findings

### Slide 1 — Cover (severity 3)

**What renders:** Lalezar title `قیمت را بعد از کار گفتیم` at 132px in two lines; teal hook bar with the coverHook; bottom collage = fact sheet (left, rotated 2°) + price-tag motif SVG (right) + halftone dots; stamp `پروندهٔ ۰۱۰ · دفتر دوم`.

- **Thumbnail hook — title PASS, everything else FAIL.** At feed size the title (~44px glyph height) and the black-on-newsprint contrast are unmistakable, and the hook itself is concrete first-person scene text, not puffery — this is the strongest cover line in Vol 2. But at thumbnail size the hook bar's second line, the entire fact sheet (20px → 7px) and the tag doodle collapse into noise occupying the bottom third, competing with the title instead of supporting it. In a ~120px profile grid only `قیمت را بعد از کار` survives as word-shapes; `گفتیم` alone on line 2 reads as a second, weaker headline.
- **Orphan breaks (2):** `گفتیم` alone on line 2 (right-aligned, ~40% of line width); hook bar breaks after `دو` — "…بعد معلوم شد دو / ردیف خارج از توافق بوده" — the numeral is torn from its noun. Both are pure auto-wrap accidents of `max-width` + wide Lalezar glyphs; there is no `text-wrap: balance` and no manual break anywhere in the renderer.
- **Physical collision (render defect):** `.cover-stamp` is absolutely positioned `bottom:-14px` over `.cover-facts`; in the render it sits on top of the fact sheet's last row (`سری`) and is clipped by the slide's bottom padding/rail. The black stamp text is half-consumed. This is not a design choice, it is overlap of two template blocks that were never measured against each other at this title length.
- **Void:** ~35% of the slide (between hook bar and collage) is empty newsprint. The collage is pinned to the bottom; the title block floats at top. Nothing carries the middle beat.
- **AI tells:** perfect 3×3 halftone dot grid beside the tag; the tag motif itself is a smooth single-weight line doodle with a squiggle and tiny `قیمت؟` (the `؟` in teal at ~20px inside a 392px box → ~7px on phone, illegible); generic `۰۱۰` ghost (340px, 13% opacity) hiding behind the collage doing nothing. The folio `پروندهٔ ۰۱۰` at 19px is the deck's least legible Persian string.
- **Save/share:** none on cover. A viewer cannot know a bench card exists at slide 9 — the save promise is never made until the caption.

### Slide 2 — Cold-open scene (severity 2)

**What renders:** full deep-teal field; giant time `۱۱:۱۵`; place pill `مالی ← کلینیک`; lead paragraph in a cream sheet; three dialogue strips (دکتر / مالی / پذیرش) staggered at the bottom; thin circle clock at left.

- **The clock lies.** `compose-case-room.cjs:119–120` hard-codes both hands (`rotate(118deg)`, `rotate(205deg)`) for every episode — the rendered clock shows roughly 6:20 next to a ۲۱۴px `۱۱:۱۵`. A perfect thin circle with two straight hands is also the most generic icon in the deck. Either compute the angles from `scene.time` or delete the clock (the time already carries the beat). See §5.
- **Void:** ~40% empty teal between lead sheet and dialogue strips. `.scene` is not a flex column, so `scene-lines` cannot anchor (`margin-top:auto` absent); the strips sit at the bottom because the frame's column layout pushes them there, leaving the hole in the middle.
- **Speaker label on black strip fails contrast:** third strip is ink-black with white text (good), but its `پذیرش` label is deep teal `#0E6B63` on black (~2.9:1) with a teal underline — illegible at phone size. Same token failure as slides 6/10, smaller and easier to miss.
- **Lead orphan:** line 2 ends `…شفاهی هماهنگ` and line 3 begins `شده.` — the participle is torn from its verb across the break. Auto-wrap again.
- **Place pill arrow:** `مالی ← کلینیک` is ambiguous in RTL (who acts on whom?). The scene is finance chasing the clinic about the invoice; as printed it can be read either way. Neutral separator advised (§6).
- Typography otherwise good: lead at 30px Shabnam on paper with 8px offset shadow is the most readable body block in the deck; ZWNJ in `می‌گوید` renders correctly.

### Slide 3 — Evidence A: invoice (severity 3) ⚠ load-bearing defect

**What renders:** stamp `دو ردیف اختلافی`; sheet titled `فاکتور دو ردیف بیشتر دارد`; a boxed mini-table (قیمت پایه قرارداد/کاتالوگ · تغییر متریال بدون تأیید · تحویل فوری شفاهی · فاکتور نهایی سؤال‌دار); then the real evidence rows (قیمت پایه فقط در پیام شخصی · تغییر متریال خارج از توافق نوشته‌شده · تحویل فوری شفاهی، بدون تأییدیه · تأییدکننده نامعلوم); two black notes and two floating tape rectangles.

- **Contradiction (the worst defect in the episode):** the mini-table is not data — it is a hard-coded literal inside `evidenceVisual()` for `visual:'quote'` (`compose-case-room.cjs:595–601`), emitted for *any* episode using that visual. Its first cell asserts the base price comes from contract/catalogue (the *resolved* state), while the rows 40px below assert it existed only in a personal message (the *dispute* state). A viewer who reads top-to-bottom is told both stories; a viewer who screenshots the mini-table alone exports a false claim. The renderer then **duplicates** the content because `evidenceSlide()` suppresses `ev-rows` only for `chatrows` (line 733), not for `quote`.
- **Off-palette red:** `.order-cell.empty b{color:#B43A1A}` (`compose-case-room.cjs:167`) prints `بدون تأیید / شفاهی / سؤال‌دار` in Vol-1 vermilion-brown inside a Vol-2 teal episode. Palette discipline breaks exactly where the eye lands.
- **Floating decoration:** two beige tape rectangles hang in empty space top-left and top-right, touching nothing (the sheet's own tapes are the inline-styled ones at `right:110px/left:90px` — in the render they clear the sheet entirely because the sheet is narrower than the wrap). Notes are marooned: n1 top-right, n2 bottom-left, neither adjacent to the sheet corner they supposedly annotate. Note n1 breaks `…فاکتور می‌آید قیمت / نیست` — `قیمت` orphaned at line end, `نیست` alone at line start of its line.
- **Void:** ~25% above and ~18% below the sheet. The sheet is correctly sized for its content; the slide around it is not.
- **Good:** title/subtitle hierarchy, dashed rules, `فاکتور نمایشی — مبالغ ساختگی` honesty label (but see §7: no amounts are shown, so the disclaimer dangles).

### Slide 4 — Comparison slips (severity 3) ⚠ load-bearing defect

**What renders:** two tall columns — قیمت شفاهی / حافظه (right, RTL-first) vs قیمت روی پرونده / سند (left) — joined by a dashed thread with `≠` badge; verdict bar `فاکتوری که سند ندارد، دعوا دارد`; note line below.

- **Inverted highlight:** data marks rows 1–3 `bad:true` to mean "the left-hand (oral) value is bad". The renderer applies the `bad` class **only to the right column** (`compose-case-room.cjs:758`) and the zine CSS paints `.cmp-col.right .cmp-row.bad` pink `#F7D3C4` with red-brown text `#9E2A0E` (zine lines 129–130). Result: the *good* documented prices glow alarm-pink as if they were the problem, and the oral prices sit in calm cream. A fast scroller will encode exactly the wrong moral. This is a systemic renderer bug, not a copy choice — it presumably affects all 18 episodes.
- **Void + ghost filler:** columns are full-height but their content ends at ~45%; the bottom half is occupied by giant outlined ghost words `حافظه` / `سند` (Lalezar, stroke-only, clipped by the column borders). Ghosts duplicate the pill tags already at the column heads — pure template filler, identical in every compare slide.
- **Badge:** perfect teal circle with `≠` dead-centre on the thread — the most SaaS-diagram element in the episode, untouched by the zine rotation applied to everything else.
- **Copy notes:** row label `صورت‌حساب نهایی` vs everywhere else `فاکتور` (terminology drift, §6); `«همان قبلی»` guillemets degrade at 22px; verdict bar itself (white Lalezar on teal, `✕` prefix) has good contrast and is the slide's best element.

### Slide 5 — Root-cause map (severity 2)

**What renders:** statement `توافق قیمت از پرونده جدا بود…` (Lalezar 64px, two clean lines); four node boxes in a row (سفارش شفاهی ← تغییر حین کار ✕ فاکتور ← اختلاف) with node 03 filled teal; dashed break-band; verdict `قیمت و دامنهٔ کار را قبل از شروع روی پرونده ببند.` in teal Lalezar.

- **Void:** ~45% of the slide between statement and node row is empty paper — the largest single dead area in the deck. The map is pinned to the bottom by the frame, the statement to the top, and nothing mediates.
- **Identical boxes:** four equal `min-height:206px` rectangles with ±1° token rotations, equal padding, equal shadows — a flow-chart drawn by a template. The broken node (teal fill) is the only hierarchy signal, and its connector `✕` is small and easy to miss between nodes 02–03. Node numerals at 17px teal are sub-legible (§2.1).
- **Orphan:** verdict wraps `…روی پرونده / ببند.` — the imperative verb alone on line 2, right-aligned, at 62px. Most damaging orphan in the deck because it is the slide's punchline.
- **Repetition:** the verdict is word-for-word the slide-7 rule statement. The root-cause slide and the rule slide therefore carry the same beat twice; per the playbook's deletion test, slide 5's verdict (or slide 7's statement) is deletable. Distinct replacement in §6.
- Arrows `←` between nodes read correctly in RTL flow (rightmost node = step 01). Break-band text at 24px is well set.

### Slide 6 — Cost poster (severity 2)

**What renders:** ink-black field; poster word `صورتحساب سؤال‌دار` in deep teal Lalezar (~176px by auto-fit); lead text right; impacts card (cream, rotated 1.2°) left with three bullets; footnote `قیمت بدون سند = دعوای بعدی` pinned bottom.

- **Contrast failure at maximum size:** teal `#0E6B63` on `#171512` ≈ 2.9:1 — below WCAG AA large-text 3:1 and far below the 4.5:1 the small footnote needs (footnote is cream, fine; the *word* is the failure). On an outdoor phone screen this headline is the first thing to wash out. The cream 5px text-shadow halo helps the silhouette but does not fix the fill.
- **Orthography failure at maximum size:** `صورتحساب` lacks ZWNJ in data (§2.2) — in the largest type in the episode the compound is over-joined. Also the only place the deck prefers the formal `صورتحساب` over its spoken `فاکتور` everywhere else.
- **Void:** bottom ~55% is uninterrupted black. Lead + card occupy the top third; the footnote anchors the bottom; the middle is simply absent. A poster slide is the one place a void could be drama — here it reads as unfinished because the card is small relative to its zone.
- **Copy:** `اعتماد کلینیک به عددها کم شد` ("trust in the numbers decreased") is abstract consultant-speak; `وقت مالی و پذیرش صرف دفاع شد` nominalises the scene away. Both are replaceable with the concrete phone-call texture the scene slide already established (§6).
- The `=` equation in the footnote renders LTR-neutral inside RTL text; acceptable as poster shorthand but `یعنی` is more Persian and equally short.

### Slide 7 — Rule page (severity 2)

**What renders:** rule statement (same sentence as slide 5 verdict) at 106px in two well-broken lines; stamp `قاعدهٔ ثابت`; three points (پایه / تغییر / ردیف) in a 2-column grid pinned to the bottom; footer `…این اسلاید را نگه دار`.

- **Grid imbalance:** points 01 (right) and 02 (left) share the top row; point 03 drops under 01, leaving the bottom-left quadrant empty and the footer's right side crowded. With only 3 points the 2-column grid guarantees a hole. Single-column stack (§5) fixes it and fills the slide.
- **Void:** ~40% between statement and points (points use `margin-top:auto`).
- **Repetition:** third iteration of the same imperative in three slides (5 verdict = 7 statement; slide 4's note is a paraphrase). The save-bait footer `این اسلاید را نگه دار` is template boilerplate identical across episodes — it *is* a save trigger, but an honest one only if the slide earns it; currently buried under repetition.
- Point body text at 23px `#4F473D` passes contrast but point 02 wraps `…تأیید و ثبت / شود.` with `شود.` orphaned — minor auto-wrap orphan, fourth instance of the systemic problem.
- Lalezar point titles (`پایه/تغییر/ردیف` 45px) are at the edge of counters-filling (§2.1) but acceptable.

### Slide 8 — Morvariz record (severity 2)

**What renders:** statement `قرارداد، قیمت پایه و تغییرهای تأییدشده کنار همان پرونده می‌مانند تا فاکتور قابل تطبیق باشد.`; giant outlined `RECORD` ghost mid-slide; ledger table (time · who · text · pill) with 4 timestamped rows; footer sentence.

- **Orphan:** `باشد.` alone on line 3 at 60px — same defect as slides 1 and 5. Three of the deck's five display statements end in a one-word line; this is now a *renderer* diagnosis, not three accidents.
- **Ghost:** `RECORD` (190px stroke outline, rotated −4°) is identical template furniture on every episode's slide 8, floating in another ~30% void between statement and ledger. It carries zero information (the kicker already says ONE CASE RECORD — duplicated, see next).
- **Double branding:** masthead already reads `CASE ROOM × MORVARIZ`; the slide adds its own `MORVARIZ` wordmark + logo + `ONE CASE RECORD · CR-010`. Two brand lockups within 100px of each other. The in-slide one should be reduced to the kicker text only.
- **Ledger legibility:** row text 22px is acceptable; pills at 17px (`قرارداد/تغییر/تولید/فاکتور`, white on teal) are ~6px on phone — decorative, not information. Times in Persian digits at 19px read as `o9:1o` (§2.2). Row 1 text `…روی پرونده نشست` ("the price *sat* on the case") is a calqued metaphor no receptionist would say — §6.
- **Claim status:** this slide (and the caption) assert a product capability — contract, base price and approved changes co-located on the case. Nothing in the audited files evidences it. Not a numeric claim, but it is the episode's only product-truth assertion and it is **unverified within scope** (§7, blocker).

### Slide 9 — Bench card (severity 2 — best slide in the episode)

**What renders:** teal field; cream card rotated −1.6° with tape strip, three punch dots, title at 64px, four checklist items with square boxes (first pre-ticked), barcode-ish footer.

- **Why it works:** it is a physical artifact with a job (ببر و بچسبان), the largest body text in the deck (28px Shabnam, high contrast), RTL-correct checkbox placement, and a title that breaks cleanly. This is the slide a lab manager photographs. Save trigger is real.
- **Pre-ticked first box:** `.bench-item:first-child .box:after` (zine line 205) hard-codes a ✓ into item 1 for every episode. A bench card the user is meant to tick themselves arrives with item 1 already done — semantically wrong and a visible template tell. Remove (§5).
- **Fake barcode:** `repeating-linear-gradient` with a regular 4-step rhythm (zine line 208) — perfectly periodic bars, the barcode equivalent of lorem ipsum. Either irregularise the rhythm or replace with the episode code as text.
- **Decoration:** three identical teal punch dots in a perfect row; tape rectangle sits *inside* the card's top edge instead of bridging it. The vertical `CUT HERE · SAVE THIS CARD` side-strip is positioned `right:-34px` and is effectively clipped/invisible in the render — the one explicit save instruction physically present in the layout does not survive rendering.
- Card occupies ~45% of slide height; teal voids above/below are tolerable here (artifact-on-desk framing) but the card could grow ~10% and fill better.

### Slide 10 — Closing (severity 2)

**What renders:** ink field; quote `فاکتوری که سند ندارد، فقط شروع یک مذاکره است.` at 92px cream (best break in the deck — two balanced lines); CTA line; giant outlined `CASE ROOM` ghost along the bottom, cropped at the right edge; next-episode line in teal; duplicated brand footers.

- **Repetition:** quote is a near-paraphrase of slide 4's verdict (`فاکتوری که سند ندارد، دعوا دارد`). Two aphorisms, same subject, same syntax, six slides apart — the closing should land a *different* sentence (§6), or slide 4's verdict should.
- **Ghost crop:** `CASE ROOM` at 236px, `left:-18px`, extends past the right edge — the final `M` is cut mid-glyph. Cropping can be intentional brutalism, but here the ghost's baseline collides with the dashed rule and next-episode block, so it reads as overflow, not crop. It also sits at the *footer's* depth, competing with the next-episode announcement instead of framing the quote.
- **Contrast:** next-episode line `پروندهٔ بعدی: دوباره‌کاری که شمرده نشد` in deep teal on black (~2.9:1) at 39px — fails AA large, and it is the series-retention hook. Same fix as slide 6.
- **Void:** ~45% black between CTA and ghost. A closing slide can breathe, but paired with the cropped ghost it reads as two half-empty zones.
- **Share trigger:** `این را برای مدیر مالی و مسئول پذیرش لابراتوار بفرست.` is the deck's strongest share cue — named roles, plausible forward targets. Keep the sentence; the template shape (`این را برای X بفرست`) is series-wide, but here X is specific enough to pass the stranger test.

---

## 5. Exact implementable design changes

All values are for the shared renderer (`compose-case-room.cjs` = CMP, `case-room-zine-style.cjs` = ZINE). This audit changes neither file; implementers apply in one pass and re-render **all 18 episodes**, because several fixes (quote visual, compare highlight, clock, first-checkbox) are systemic.

### 5.1 Renderer logic bugs (must-fix)

| # | Location | Current | Change to |
|---|---|---|---|
| D1 | CMP `evidenceVisual()` `quote` branch (lines 595–601) | Hard-coded 4 cells (قرارداد/کاتالوگ… سؤال‌دار) ignoring `e.rows` | Render from data: `e.rows.map(r => …${r.k}…${r.v}…)`; mark cell `empty` only if `r.v` includes `شفاهی` or `نامعلوم`. And in `evidenceSlide()` (line 733) suppress the duplicate `.ev-rows` for `quote` as well: condition `['chatrows','quote'].includes(e.visual) ? '' : …` |
| D2 | ZINE lines 129–130 + CMP `compareSlide()` lines 752/758 | `bad` class on right column only; pink `#F7D3C4`/`#9E2A0E` on `.cmp-col.right .cmp-row.bad` | Move highlight to the bad side: left-column rows get `${r.bad ? 'bad' : ''}`; right-column rows get no `bad`. CSS: `.cmp-col.left .cmp-row.bad{background:#F7D3C4}` `.cmp-col.left .cmp-row.bad .v{color:#9E2A0E}`; add good-side tint `.cmp-col.right .cmp-row .v{color:#0B4F48}` (no background, or `#E7F2EF` at most) |
| D3 | CMP lines 119–120 (`.scene-clock i` rotations) | Fixed `rotate(118deg)` / `rotate(205deg)` → clock always shows ~6:20 | **Primary:** delete the clock (ZINE: `.scene-clock{display:none}`) — the 214px time already carries the beat and a perfect circle is generic furniture. **Alternative:** compute from `s.time` in `sceneSlide()`: minute hand `rotate(${m*6}deg)`, hour hand `rotate(${(h%12)*30 + m*0.5}deg)` → for 11:15: minute `90deg`, hour `337.5deg` |
| D4 | ZINE line 205 (`.bench-item:first-child .box:after`) | First bench item pre-ticked in every episode | Delete the rule (all boxes empty for the reader to tick) |
| D5 | CMP line 167 (`.order-cell.empty b{color:#B43A1A}`) | Vol-1 vermilion inside Vol-2 episode | `color:#1A1713;font-weight:700` (becomes moot if D1 lands, but fix the token anyway) |
| D6 | CMP `costSlide()` line 786 | ZWNJ stripped only for length count — **rendering is correct**; defect is data-side missing ZWNJ | No renderer change. Fix data string (§6, item C11) |

### 5.2 Orphan line breaks (systemic — one fix, five slides)

Add to ZINE global display rules:

```css
.cover-title,.root-verdict,.mv-statement,.close-quote,.rule-statement{text-wrap:balance}
```

plus per-slide size trims so balance has room to work, and manual phrase breaks where balance is not enough (breaks belong at clause boundaries, never before the final verb):

| Selector | Current | New |
|---|---|---|
| `.cover-title` (ZINE 64) | `font-size:132px;max-width:960px` | `font-size:118px;max-width:980px;line-height:1.16` + manual break in hook (below) |
| `.root-verdict` (ZINE 153) | `font-size:62px` | `font-size:54px` + `text-wrap:balance` |
| `.mv-statement` (ZINE 184) | `font-size:60px;line-height:1.42` | `font-size:52px;line-height:1.38` + `text-wrap:balance` |
| `.cost-word` inline cap (CMP 787) | `Math.min(232,…)` | `Math.min(176,…)` (with the §6 shorter poster word this yields ~150px, inside margins) |

Manual breaks for the two prose orphans (apply in data strings with `<br>` — the builders interpolate raw HTML — or rely on balance + the size trims above; do not do both blindly, re-render and check):

- Slide 1 hook: break after `آمد؛` → line 1 ends `…فاکتور آمد؛`, line 2 starts `بعد معلوم شد…` (also fixes the `دو / ردیف` tear).
- Slide 2 lead: break before `قیمت پایه` (sentence boundary) so `شده.` rejoins `هماهنگ`.

### 5.3 Cover collision & clutter (slide 1)

| Selector | Current | New |
|---|---|---|
| `.cover-stamp` (ZINE 77) | `position:absolute;left:18px;bottom:-14px` (overlaps fact sheet, clipped) | `position:static;margin-top:12px;left:auto;bottom:auto` — flows under the fact sheet inside `.cover-facts` |
| `.cover-art` (ZINE 68) | `width:392px;height:392px` | `width:330px;height:330px` |
| `.cover-ghost` (ZINE 66) | `font-size:340px;opacity:.13` | `display:none` on cover (the 118px title is the ghost's job) |
| `.fact-sheet .row` (ZINE 75) | `font-size:20px;padding:7px 0` | `font-size:21px;padding:6px 0` |
| `.cover-bottom` (ZINE 67) | `gap:14px` | `gap:20px;align-items:flex-start` |
| CMP `coverSlide()` fact rows (lines 686–689) | 4 rows incl. `سندها · ۱۰ اسلاید · ۱۰ شاهد` | Drop the `سندها` row (3 rows: موضوع / وضعیت / سری) — less thumbnail noise |

### 5.4 Contrast token for ink slides (slides 2-strip, 6, 10)

Introduce an on-ink teal in ZINE and use it only on `#171512` grounds (never on teal/paper grounds, where `#0E6B63` already passes):

```css
.z-cost,.z-close{--acc-on-ink:#35B3A5} /* ≈6.4:1 on #171512 — AA pass, still reads as Vol-2 teal */
.z-cost .cost-word{color:var(--acc-on-ink)}
.z-close .close-next b{color:var(--acc-on-ink)}
.z-scene .qstrip:nth-child(3) .who{color:#8FE0D2} /* on the black strip only */
```

If `#35B3A5` reads too mint against the newsprint slides in a contact sheet, the fallback is cream `#FBF5EA` for the slide-6 word with the teal rule kept — but test mint first; it preserves volume identity.

### 5.5 Dead-void distribution (slides 2, 5, 6, 7, 8, 10)

Make each scene a full-height flex column and anchor the lower block with `margin-top:auto`, so the void is *distributed by design* (breathing around content) instead of pooled in the middle:

```css
/* slide 2 */ .z-scene .scene{display:flex;flex-direction:column;flex:1;min-height:0}
              .z-scene .scene-lines{margin-top:auto}
/* slide 5 */ .z-root .root{display:flex;flex-direction:column;flex:1;min-height:0}
              .z-root .root-map{margin-top:auto}
/* slide 6 */ .z-cost .cost{display:flex;flex-direction:column;flex:1;min-height:0}
              .z-cost .cost-grid{flex:1;align-items:center}
              .z-cost .cost-lead{max-width:540px;font-size:32px}
              .z-cost .imp{font-size:27px;padding:13px 0}
/* slide 7 */ .z-rule .rule{display:flex;flex-direction:column;flex:1;min-height:0}
              .z-rule .rule-points{margin-top:0;grid-template-columns:1fr !important;gap:20px}
              .z-rule .rule-foot{margin-top:auto}
/* slide 8 */ .z-mv .mv{display:flex;flex-direction:column;flex:1;min-height:0}
              .z-mv .mv-ledger{margin-top:auto}
/* slide 10*/ .z-close .close-bottom{margin-top:auto} /* already anchored; see ghost fix */
```

Slide-7 note: with 3 points, the 2-column grid *guarantees* the stranded third point. Single-column stack (title right, body under it, top border per point) fills the width and kills the hole in one move.

### 5.6 Per-slide furniture fixes

| Slide | Selector / location | Change |
|---|---|---|
| 2 | `.scene-clock` | `display:none` (see D3 primary) |
| 3 | CMP `evidenceSlide()` tape divs (lines 725–726) | Inline styles `right:110px;top:52px` / `left:90px;top:66px` → both `top:-14px`, one at `right:64px;transform:rotate(-3deg)`, delete the second tape (one tape holds a sheet; two floating rectangles read as debris) |
| 3 | `.ev-note` (ZINE 98) | `max-width:248px` → `270px`; `font-size:21px` → `22px`; keep rotations |
| 4 | `.cmp-ghost` (ZINE 133) | `display:none` (both columns; ghosts duplicate the head pills) |
| 4 | `.cmp-grid`/`.cmp-col`/`.cmp-row` | `.cmp-grid{flex:1}` · `.cmp-col{display:flex;flex-direction:column}` · `.cmp-row{flex:1;display:flex;align-items:center;padding-top:13px;padding-bottom:13px}` — rows distribute over full column height instead of pooling at top |
| 5 | `.rnode` (ZINE 140–145) | `.rnode.broken{flex:1.35;min-height:226px}` others `flex:1;min-height:190px`; `.rnode .n{font-size:17px}` → `20px` |
| 8 | `.mv-ghost` (ZINE 183) | `display:none` (RECORD duplicates the kicker) |
| 8 | `.mv-kicker img, .mv-kicker span` | `display:none` (masthead already brands the slide; keep only `ONE CASE RECORD · CR-010`) |
| 8 | `.mv-row .txt` / `.pill` / `.t` (ZINE 188–192) | `.txt{font-size:24px}` · `.pill{font-size:19px;padding:3px 12px 2px}` · times: data to Latin `09:10` etc. (`.t` already `direction:ltr`) |
| 9 | `.bench-card` (ZINE 198) | `width:884px;padding:36px 42px 24px;transform:rotate(-1.6deg)` → `width:940px;padding:40px 44px 26px;transform:rotate(-1.2deg)` |
| 9 | `.bench-tape` (ZINE 199) | add `top:-16px;right:64px;width:150px` (bridges the card edge instead of sitting inside it) |
| 9 | `.bench-foot .bar` (ZINE 208) | Replace periodic gradient with two-tier irregular rhythm: `repeating-linear-gradient(90deg,#1A1713 0 3px,transparent 3px 7px,#1A1713 7px 8px,transparent 8px 13px,#1A1713 13px 17px,transparent 17px 21px)` — or better, renderer-side: replace `.bar` div with text `CR-010` (Shabnam 700, 19px, left-aligned) in `benchSlide()` |
| 9 | `.bench-side` (ZINE 197) | `right:-34px` → `right:10px;z-index:5` (the CUT HERE strip must be inside the frame to exist) |
| 10 | `.close-ghost` (ZINE 215) | `font-size:236px;left:-18px;bottom:78px;opacity:.42` → `font-size:190px;left:8px;bottom:150px;opacity:.30` (full word inside frame, framing the quote instead of colliding with the footer) |

### 5.7 Small-text bumps (folio/meta tier — still below 22px body floor by design, but legible)

| Selector | Current | New |
|---|---|---|
| `.rail-bottom` (ZINE 48) | `font-size:16px` | `19px` |
| `.case-tag` (ZINE 45) | `19px` | `22px` |
| `.ev-sheet .esub` (ZINE 105) | `20px` | `22px` |
| `.cmp-row .k` (ZINE 127) | `19px` | `21px` |
| `.cover-art .art-cap` (ZINE 71) | `16px` | `19px` |
| `.rule-foot` (ZINE 176) | `19px` | `21px` |
| `.rnode .n` (ZINE 143) | `17px` | `20px` (see 5.6) |

### 5.8 Optional (P2, only if the above lands cleanly)

- Torn-paper edges on `.ev-sheet` / `.bench-card`: `clip-path:polygon(1% 0,99% 1%,100% 98%,0 100%)` with `box-shadow` swapped to `filter:drop-shadow(10px 10px 0 rgba(26,23,19,.22))` (shadows do not follow clip-path). Test text clearance at edges first; skip if it crowds the dashed rules.
- Cover save-promise: in CMP `coverSlide()` eyebrow, append `· کارت میز در اسلاید ۹` for episodes with a bench card — makes the save trigger discoverable from slide 1.

---

## 6. Exact Persian replacement strings (old → new)

Locations are data fields in `case-room-data-extra.cjs` CR-010 entry unless marked CMP (renderer literal) or DRAFT (draft JSON). Apply verbatim.

| # | Location | Old | New |
|---|---|---|---|
| C1 | `coverHook` | «قیمت همان قبلی است» تا وقتی فاکتور آمد؛ بعد معلوم شد دو ردیف خارج از توافق بوده. | «قیمت همان قبلی است» تا وقتی فاکتور آمد؛ بعد معلوم شد دو ردیف بیرون از توافقِ نوشته‌شده بوده. |
| C2 | `scene.lead` (also draft alt 02) | دکتر می‌گوید این‌ها را قبول نکرده و لابراتوار می‌گوید شفاهی هماهنگ شده. | دکتر می‌گوید این دو ردیف را قبول نکرده؛ لابراتوار می‌گوید شفاهی هماهنگ شده بود. |
| C3 | `scene.place` | مالی ← کلینیک | مالی · کلینیک |
| C4 | `evidence.stamp` | دو ردیف اختلافی | دو ردیفِ مورد اختلاف |
| C5 | `evidence.subtitle` | فاکتور نمایشی — مبالغ ساختگی | فاکتور نمایشی — بدون مبلغ واقعی |
| C6 | `evidence.notes[0]` | قیمت شفاهی، وقتی فاکتور می‌آید قیمت نیست | قیمت شفاهی پای فاکتور قیمت نیست |
| C7 | `compare.rows[3].label` | صورت‌حساب نهایی | فاکتور نهایی |
| C8 | `compare.note` | قیمت و دامنهٔ کار باید قبل از شروع، نه بعد از تحویل، روی پرونده بسته شود. | قیمت و شرح کار باید قبل از شروع روی پرونده بسته شوند، نه بعد از تحویل. |
| C9 | `root.nodes[1].sub` | متریال و فوریت | متریال · تحویل فوری |
| C10 | `root.verdict` | قیمت و دامنهٔ کار را قبل از شروع روی پرونده ببند. | توافقِ شفاهی سرِ فاکتور برمی‌گردد. |
| C11 | `rule.statement` | قیمت و دامنهٔ کار را قبل از شروع روی پرونده ببند. | قیمت و شرح کار را قبل از شروع روی پرونده ببند. |
| C12 | `cost.word` | صورتحساب سؤال‌دار | فاکتور سؤال‌دار |
| C13 | `cost.impacts[1]` | اعتماد کلینیک به عددها کم شد | اعتماد کلینیک به لابراتوار کم شد |
| C14 | `cost.impacts[2]` | وقت مالی و پذیرش صرف دفاع شد | وقت مالی و پذیرش پای تلفن گذشت |
| C15 | `cost.note` | قیمت بدون سند = دعوای بعدی | قیمت بدون سند یعنی دعوای بعدی |
| C16 | `rule.points[0].text` | قیمت پایه از کاتالوگ یا قرارداد روی پرونده بیاید. | قیمت پایه از قرارداد یا کاتالوگ روی پرونده ثبت شود. |
| C17 | `rule.points[2].text` | فاکتور فقط ردیف‌هایی را نشان دهد که به توافق وصل‌اند. | فاکتور فقط ردیف‌های توافق‌شده را نشان دهد. |
| C18 | `morvariz.rows[0].text` | قیمت پایه از قرارداد روی پرونده نشست | قیمت پایه از قرارداد روی پرونده ثبت شد |
| C19 | `morvariz.rows[*].time` | ۰۹:۱۰ / ۱۰:۰۲ / ۱۰:۰۵ / ۱۱:۱۵ | 09:10 / 10:02 / 10:05 / 11:15 (Latin, LTR span — matches `EX-01`/`CR-010` codes in the same ledger) |
| C20 | `bench.items[2]` | تغییرهای احتمالی و هزینه‌شان از قبل تأیید شده | تغییر متریال و تحویل فوری و هزینه‌شان قبل از شروع تأیید شده |
| C21 | `closing.quote` | فاکتوری که سند ندارد، فقط شروع یک مذاکره است. | هر ردیفِ فاکتور باید یک سند پشتش باشد. |
| C22 | CMP `coverSlide()` fact-sheet labels | ژانر | موضوع |
| C23 | CMP `coverSlide()` fact-sheet value | ۱۰ اسلاید · ۱۰ شاهد | ۱۰ اسلاید |

**Rationale for the non-obvious swaps**

- **C8/C11 `دامنهٔ کار` → `شرح کار`:** `دامنه` (= scope) is consultant/PM calque Persian. Nobody at a reception desk says it; `شرح کار` / `شرح سفارش` is the lab-floor term. This is the deck's one piece of translated-English stiffness.
- **C10 vs C11:** today slides 5 and 7 print the identical imperative. C10 changes slide 5's verdict to the *consequence* (the oral agreement returns at invoice time), so each slide carries one distinct beat; the imperative lives only on the rule page where it belongs.
- **C12 `فاکتور سؤال‌دار`:** unifies terminology on the spoken lab word used in 8 of 10 slides (slides 2, 3, 5, 7, 8, 9 all say فاکتور), shortens the poster word (better auto-fit), and eliminates the missing-ZWNJ defect by construction. If the formal register is preferred for the poster, the only acceptable alternative is `صورت‌حساب سؤال‌دار` **with** ZWNJ — never the current `صورتحساب`.
- **C7:** same unification for the compare row label.
- **C21:** slide 4 already owns the `فاکتور بی‌سند` aphorism as its verdict; the closing quote must say a different sentence or the carousel ends by repeating itself.
- **C5:** the current subtitle promises fabricated amounts that never appear. `بدون مبلغ واقعی` says exactly what the slide does.
- **C13/C14:** replace abstract nominalisations (`به عددها`، `صرف دفاع`) with the concrete scene the episode itself established (trust in the lab, time on the phone).

**Alt-text replacements (DRAFT assets — accessibility fixes)**

| Asset | Old altText | New altText |
|---|---|---|
| 03 | سند ۱ — فاکتور دو ردیف بیشتر دارد: فاکتور نمایشی — مبالغ ساختگی | سند ۱ فاکتور: قیمت پایه فقط در پیام شخصی ثبت شده بود، تغییر متریال خارج از توافق نوشته‌شده و تحویل فوری شفاهی بدون تأییدیه است؛ تأییدکننده نامعلوم. فاکتور نمایشی، بدون مبلغ واقعی. |
| 06 | پوستر هزینه: صورتحساب سؤال‌دار. وقتی قیمت روی پرونده نیست، هر ردیف فاکتور به یک مذاکره تبدیل می‌شود. | پوستر هزینه: فاکتور سؤال‌دار. وقتی قیمت روی پرونده نیست هر ردیف فاکتور به مذاکره تبدیل می‌شود؛ پرداخت فاکتور معلق ماند و وقت مالی و پذیرش پای تلفن گذشت. |
| 08 | ثبت روی پرونده در Morvariz: قرارداد، قیمت پایه و تغییرهای تأییدشده کنار همان پرونده می‌مانند تا فاکتور قابل تطبیق باشد. | ثبت روی پرونده در Morvariz: پذیرش قیمت پایه را از قرارداد ثبت کرد، کلینیک تغییر متریال را پیش از شروع تأیید کرد و مالی فاکتور را با ردیف‌های قابل تطبیق صادر کرد. |

---

## 7. Caption audit + revised caption

**Current fa caption** (draft `texts.fa.text`, identical to data `caption.fa`):

> کار تحویل شده و فاکتور آمده؛ دو ردیف بیشتر از حد معمول: تغییر متریال و تحویل فوری. دکتر می‌گوید قبول نکرده، لابراتوار می‌گوید شفاهی هماهنگ شده و پذیرش هم نمی‌داند قیمت پایه کجا ثبت شده بود.
>
> وقتی قیمت و دامنهٔ کار روی پرونده نباشد، هر ردیف فاکتور به یک مذاکره تبدیل می‌شود. قیمت پایه باید از کاتالوگ یا قرارداد بیاید، تغییر متریال و فوریت قبل از شروع تأیید شود و فاکتور فقط همان ردیف‌ها را نشان دهد.
>
> در Morvariz قرارداد، قیمت و تغییرهای تأییدشده کنار همان پرونده می‌مانند تا فاکتور قابل تطبیق باشد.
>
> اسلایدها را ببین و کارت میز آخر را ذخیره کن.

**Findings**

- Hook is scene-setting, not a hook: `کار تحویل شده و فاکتور آمده` could open any logistics post. The cover title (`قیمت را بعد از کار گفتیم`) is sharper and already exists — the caption's first line should spend it.
- `دو ردیف بیشتر از حد معمول` invents a baseline ("more than usual") with no source — a soft fake-specificity. The count (two) is the synthetic scenario's own count and is fine; the comparative is not.
- Paragraph 2 is slides 5+7 restated verbatim (including `دامنهٔ کار` and `بیاید`). A caption must expand, not transcribe. One rule sentence is enough; the rest should be consequence texture.
- Final CTA is series boilerplate and factually off: the bench card is slide **9 of 10**, not `آخر`. It also asks for a save with no reason ("به درد چه چیزی می‌خورد؟" unanswered).
- No synthetic-data disclaimer inside the caption text itself. The draft carries `disclaimers.fa` as a separate field and every slide footer says `دادهٔ نمایشی · سناریوی ساختگی`, so on-platform risk is low — but a copied/shared caption loses both. One short line inside the caption closes the gap.
- Hashtags: 3 tags, correct count, no wall. `#مدیریت_مالی` is over-broad corporate reach-chasing; the episode's searchable topic is pricing agreement.
- Clean on: no markdown headers, no emoji bullets, no exclamation stacks, sentence rhythm varies, no banned puffers (`جامع/یکپارچه/هوشمند` absent).

**Revised fa caption (drop-in replacement for `caption.fa` / draft `texts.fa.text`)**

> فاکتور آمد و دو ردیفش را دکتر قبول ندارد: تغییر متریال و تحویل فوری. لابراتوار می‌گوید شفاهی هماهنگ شده‌اند؛ پذیرش هم نمی‌داند قیمت پایه کجا ثبت شده بود.
>
> قیمتِ شفاهی پای فاکتور، قیمت نیست. قیمت پایه باید روی پرونده از قرارداد یا کاتالوگ بیاید، تغییر متریال و تحویل فوری قبل از شروع تأیید شوند و فاکتور فقط همان ردیف‌ها را نشان دهد؛ نه یک ردیف تازه.
>
> در Morvariz قرارداد و تغییرهای تأییدشده کنار همان پرونده می‌مانند تا فاکتور با توافق اول تطبیق داده شود.
>
> اسلاید ۹ را ذخیره کن؛ قبل از گرفتن سفارش بعدی به کارت میز نگاه کن.
> این پرونده نمایشی و ساختگی است و اطلاعات بیمار واقعی ندارد.

Hashtags: `#Morvariz #اتاق_پرونده #قیمت_گذاری` (replaces `#مدیریت_مالی`).

Note: en/ar/de captions were not line-audited (assignment scope is the Persian episode). The ar text's `ردي‌ف` spelling (with Persian yeh) looks like a transliteration artifact worth a separate native check — flagged, not audited here.

---

## 8. Unsourced-claim audit (prices especially)

| Claim | Where | Status |
|---|---|---|
| دو ردیف اضافه: تغییر متریال + تحویل فوری | Slides 1–3, caption | Synthetic scenario count, labelled on every slide footer (`دادهٔ نمایشی · سناریوی ساختگی`), in slide-3 subtitle and draft disclaimer. **Pass** — this is a story, not a statistic. |
| Any monetary amount / price level / discount | — | **None appear anywhere.** No percentage, no تومان figure, no "saves X". **Pass** — there is no unsourced price claim to strike. Corollary: subtitle `مبالغ ساختگی` (C5) is now the only dangling reference to money; fix wording per §6. |
| Times ۱۱:۱۵ / 09:10…11:15 | Slides 2, 8 | Synthetic scenario timestamps under the same demo labelling. **Pass.** |
| `قرارداد / کاتالوگ` as source of base price (slide-3 mini-table, C16) | Slide 3 top box | **Fails twice:** (a) hard-coded renderer literal contradicting the slide's own rows (D1); (b) as a *product* assertion (base price pulled from catalogue/contract onto the case) it is unverified within the audited files. |
| `در Morvariz قرارداد، قیمت پایه و تغییرهای تأییدشده کنار همان پرونده می‌مانند…` | Slides 8, caption | The episode's sole product-capability claim. Qualitative (no metric), no guarantee language — but **not evidenced by renderer/data/draft**. **Blocker:** product owner must confirm contracts + catalogue pricing + approved-change records actually live on the case in Morvariz as described, before publish. If any leg is roadmap rather than shipped, slides 8 + caption overclaim. |
| Clinical / guarantee / award / testimonial content | — | None. **Pass.** |

---

## 9. Cover thumbnail, save & share — summary judgments

- **Cover thumbnail hook:** PASS on title (132px→118px, black on newsprint, concrete scene hook), FAIL on everything below it. At profile-grid size the episode is recognised by `قیمت را بعد از کار` word-shape + teal bar colour alone — which is enough to stop a scroll *if* the bottom collage stops shouting over it. §5.3 (smaller art, 3 fact rows, no ghost, no stamp overlap) is what makes the thumbnail honest.
- **Save trigger:** real but late and shy. Slide 9 bench card is a legitimate save artifact; slide 7's footer (`این اسلاید را نگه دار`) and the caption both ask — but the cover never promises the card exists, and the card's own `CUT HERE` strip is clipped out of the render (§5.6). Fix discoverability (cover eyebrow promise, §5.8) or the save rate will rely entirely on caption-readers.
- **Share trigger:** slide 10's named-role CTA is specific and forwardable (`مدیر مالی و مسئول پذیرش` — the two people who actually fight this fight). Strongest social mechanic in the episode. Keep verbatim; fix only the teal-on-black rendering of the block below it.

---

## 10. Top-5 must-fix list (in order)

1. **Slide 3 self-contradiction (D1 + C5).** Replace the hard-coded `quote` mini-table with data-driven cells from `evidence.rows` and suppress the duplicate rows block. Until this lands, the episode's central evidence slide asserts both the dispute and its resolution simultaneously. Renderer change in `compose-case-room.cjs`; re-render all episodes using `visual:'quote'`.
2. **Slide 4 inverted highlight (D2).** Move the pink/red `bad` styling from the documented-prices column to the oral-prices column (and tint the good side teal-green). Currently the visual moral of the comparison slide is backwards.
3. **Teal-on-ink contrast (slides 2, 6, 10).** Introduce `--acc-on-ink:#35B3A5` (ZINE) for the slide-6 poster word, slide-10 next-episode line, and slide-2 black-strip speaker label. ~2.9:1 → ~6.4:1. No other colour changes needed.
4. **Orphan breaks + cover collision (§5.2, §5.3).** `text-wrap:balance` on the five display statements; size trims (cover 132→118px, verdict 62→54px, Morvariz statement 60→52px); manual clause breaks in hook/lead; `.cover-stamp` from absolute-overlap to static flow. Kills `گفتیم`/`ببند.`/`باشد.` orphans and the clipped stamp in one renderer pass.
5. **Dead voids (§5.5).** Flex-column scenes with `margin-top:auto` anchoring on slides 2, 5, 6, 7, 8; single-column rule points on slide 7. This is the difference between "zine spread" and "template with holes" — after this fix the episode's AI-tell severity drops from 2 to 1 without touching a single copy string.

Close behind (fix in the same pass, near-zero cost): slide 6 `صورتحساب`→`فاکتور سؤال‌دار` (C12, also kills the ZWNJ defect), slide 2 clock deletion/correction (D3), bench first-checkbox + barcode + side-strip (§5.6), and the §6 string swaps C8/C10/C13/C14/C18/C20/C21 plus the revised caption (§7).

---

## 11. Blockers & honest limits of this audit

- **Product-capability verification (blocker for publish, not for redesign):** slide 8 + caption assert contracts, catalogue base-pricing and approved changes co-reside on the case in Morvariz. The audited files (renderer, data, draft, images) contain no product evidence for or against this. A product owner must confirm before approval; if unshipped, reword to the shipped subset. This audit neither confirms nor denies the capability.
- **No re-render was performed** (shared files read-only per assignment). All §5 values are derived from CSS inspection + on-image measurement; the implementer must re-render CR-010 (and ideally the full 18-episode set, since D1/D2/D3/D4 are systemic) and eyeball contact sheets before staging.
- **No validation scripts were run** (`validate.mjs`, `slop-audit.mjs`): assignment was a visual/copy audit against the playbook, and running the pipeline was out of scope. The revised caption in §7 should still be passed through both scripts by the implementer.
- **en/ar/de captions** were read for structure only; Persian is the audited locale. The ar `ردي‌ف` artifact is flagged in §7 for a native-speaker pass.
- Contrast ratios in §2.3 are computed from the hex values in the zine CSS (sRGB relative luminance), quoted to one decimal as approximations; they are decision-grade, not lab measurements.
- Nothing in this audit required guessing at slide content: every finding above is traceable to a rendered pixel region, a named CSS rule, a data field, or a draft field cited in place.
