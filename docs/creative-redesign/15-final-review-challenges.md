# 15 — Final Creative Review: challenges, pilot bar, and ranking (Agent 18/20)

**Role:** independent Final Creative Reviewer. I am allowed to reject work that is
technically compliant (validates, renders at 1080×1350, passes the word-level scanner)
and still reads as template-made. That is exactly the situation here.

**Sources read (read-only):** `docs/creative-redesign/EXECUTION-PLAN.md`; all 18 covers
`Morvariz-Content-Studio/03-Processed-Assets/posts/fa/case-room/cr-001…018/01.jpg`;
full pilot episodes CR-001, CR-004, CR-017 (01–10 each); sampled scene/evidence/cost/bench
slides across all three volumes (e.g. CR-002/09, CR-006/06, CR-008/03, CR-010/06,
CR-013/09, CR-018/09); current drafts for CR-001/004/017 plus caption-formula counts
across all 18 drafts; `compose-case-room.cjs`, `case-room-zine-style.cjs`,
`05-Audits/case-room-redesign/qa-antislop-and-pack.md`, `font-system.md`, and
`02-brand-and-design-system.md` where cited. No shared files edited; no git.

## Verdict

**REJECT the current 18 as publish-ready. NO-GO for bulk v2 rollout until the three pilots pass §3.**

The word-level gates are genuinely green (prior audit: 18/18 validate + slop-audit pass,
zero banned vocabulary, no emoji/exclamation/hashtag walls). That compliance is hiding
the real problem: **at series level this is one template photographed 18 times.** A viewer
who has seen two episodes can predict slides 2–10 of the third to the pixel. Recolouring
the skeleton (beige → porcelain, orange demoted) without breaking the skeleton will
produce a cleaner template, not a premium editorial system. The pilot must prove the
skeleton can break — different cover archetypes, different scene/evidence/bench
anatomies, dental-specific artefacts instead of office icons — or v2 should not scale.

Two corrections to older audit claims, verified on today's files (do not re-flag):
CR-001's cover now reads «نسخهٔ دوم را کی دید؟» with a `v2` motif (the old v3/«نسخهٔ سوم»
contradiction is gone), and CR-018's fa draft now says «هجده پرونده». The remaining
defects below are all visible in the current JPEGs/drafts.

---

## 1. Strongest remaining AI-slop tells

### 1.1 Template rhythm — 180 slides are 10 templates × 18

This is the dominant tell and it is structural, not lexical. Every episode uses the
identical 10-beat sequence with identical anatomy per beat:

| Beat | Identical anatomy in all 18 (verified on pilots + samples) |
|---|---|
| 01 Cover | Masthead top; genre eyebrow; giant right-aligned title; rotated accent hook bar; **~40% empty middle**; identical fact-sheet bottom-left; motif bottom-right in a fixed box; `CR-xxx / 10 EXHIBITS` tag |
| 02 Scene | Full accent flood; giant time top-right; **small clock top-left**; place pill; lead card centre; **three dialogue strips pinned to the bottom** in a staircase, third strip black punchline |
| 03 Evidence | Status pill top-left; two black note cards (top-right, bottom-left); one taped sheet centred at the same −1.2° rotation; title + dashed rows |
| 04 Compare | Twin columns, `≠` badge on dashed thread, ghost word sliced at column foot, accent verdict bar |
| 05 Root cause | Statement top; **four identical boxes in a row** pinned low, one accent-filled; dashed break band; slogan verdict at bottom (often restating slide 07) |
| 06 Cost | Black field; one giant Lalezar word; short accent rule; lead right + impacts card bottom-left; slogan footer |
| 07 Rule | Giant statement; numbered points in the same stepped grid; «این اسلاید را نگه دار» foot |
| 08 Morvariz record | English header `ONE CASE RECORD · CR-xxx / MORVARIZ`; statement; **4-row ledger table with time • who • text • pill** |
| 09 Bench card | Accent flood; one cream card at the same −1.6° rotation, tape top-right, **exactly four checkboxes** |
| 10 Closing | Black field ~50% void; cream quote; accent rule; CTA right; outlined `CASE ROOM` ghost; next-episode pointer |

Only three things vary by episode: words, volume accent (Vol.1 vermilion / Vol.2 teal /
Vol.3 ochre, six each), and a small motif. Rotation (±1–2°), tape rectangles, hard offset
shadows, halftone corners, dashed rules, and bottom-pinning (`margin-top:auto`) are the
same every time. By episode 011 a returning viewer can recite the skeleton — the prior
audit's completion-fatigue warning — and the 3-hour cadence guarantees they will.

The voids are part of the rhythm, not accidents on individual slides: covers ~40% empty
centre, scene slides ~35% flat accent between lead card and strips, cost/closing slides
~45–50% black, evidence sheets floating in cream with corner notes disconnected from the
sheet they annotate. Empty space that is identical in position on every slide reads as
unfilled template slots, however "zine" the texture.

### 1.2 Motif sameness — office icons wearing dental words

Cover motifs (bottom-right, ~390px, illegible at feed-thumbnail size): stacked papers
(CR-001), dental-arch outline (CR-002), clock (CR-003), shade tabs + unexplained star
(CR-004), gauge + warning triangle (CR-005), parcel box (CR-006), receipt (CR-007),
shelf grid (CR-008), generic device outline with a house glyph (CR-009), price tag
(CR-010), circular-arrows-over-paper (CR-011), clipboard tally (CR-012), document with
sticky notes (CR-013), tooth-ish blob + `?` (CR-014), clock again (CR-015), form +
signature squiggle (CR-016), phone + page (CR-017), document timeline (CR-018).

Most of these are swap-anywhere SaaS/office line icons: box, clock, receipt, clipboard,
document, phone, price tag, circular arrows. Cover-swapped, the words would still fit.
Only CR-002's arch, CR-004's shade tabs, and CR-008's shelf/LOT evidence are
domain-adjacent — and even there the drawing is smooth-vector generic: perfect rounded
rectangles, ruled lines, dotted arc arrows, a `feTurbulence` roughness too weak to
register as hand-made at phone size (prior ep audits, confirmed on pilots).

Worse motifs repeated back-to-back at 3-hour cadence: clocks in CR-003 and CR-015;
«بیـ…» titles in CR-006 («تحویل بی‌امضا») and CR-007 («فاکتور بی‌شاهد»); «که…» relative-clause
titles in CR-004, 009, 011, 017, 018. The motif is the *only* differentiator the system
allows, and it is placed smallest, lowest, and least legible. That priority order is
backwards for a cover.

Inside the slides the same sameness repeats: CR-004's "shade guide" is five flat tan
rectangles (A1–B2); CR-001's version artefact is three stacked rounded papers; CR-017's
file artefact is a phone outline with a picture glyph. None of these could only have
been made by a dental lab. A premium lab's artefacts — shade guide in hand, zirconia
block, impression/scan mesh, bench slip with handwriting — are absent.

### 1.3 Typography defaults — one voice, shouted; second voice, whispered; third voice, cartoon

- **One display voice at one weight everywhere.** Estedad Black/ExtraBold carries cover,
  evidence, root, rule, bench, and closing headlines alike. Hierarchy is size-only.
  Every headline is right-aligned, huge, and tight — after three episodes the eye stops
  seeing individual titles and sees one repeated mass.
- **Manual-break failures are systematic, not incidental.** CR-001 cover orphans
  «دید؟» alone on line 2; CR-001/004 rule and bench titles orphan their final verb
  («ببند.»); evidence titles break mid-phrase. Auto-fit chose the breaks; nobody edited
  them. Orphaned single words on almost every episode read as auto-laid-out.
- **Hamza float.** Estedad's ؤ/ئ sits high at display sizes («نسخهٔ», «پروندهٔ»); with
  tight leading the diacritic visually detaches between lines (documented in
  `font-system.md`; visible on CR-001/004 covers). It is the kind of flaw a proofreader
  catches in one pass — its persistence across 18 covers signals no proof pass happened.
- **Lalezar appears only as a shouting guest.** The cost poster word (236px, chunky
  rounded orange/teal/ochre on black) is in a different visual voice from everything
  else — closer to a children's workbook or sticker than to a clinical-editorial brand.
  It is also the *only* Lalezar moment, so it reads as a template slot ("insert big word
  here, slide 6"), not as brand expression. Prior font audit flagged Lalezar-everywhere
  as the largest template tell; the current system inverted it into Lalezar-once, which
  is equally mechanical.
- **Latin/Persian digit friction inside single lines.** Persian prose digits vs Latin
  codes (`A2`, `V1/V2`, `CR-001`, `EX-01`) in the same sentence/row cause visible
  direction jumps and pill/headline collisions (CR-004 title «رنگ A2 که A1 شد» works only
  because the breaks happen to fall kindly). The digit rule exists on paper
  (`font-system.md` rules 1–5); the renders still mix systems inside neighbouring
  elements without isolation discipline.
- **Microtype floor violated as a style.** Fact-sheet rows ~20–22px, ledger pills
  17–19px, evidence subtitles ~20px grey, footer folio 16–17px on accent floods
  (ink-60%-on-teal ≈ 2:1 in the prior contrast computations). At feed width these are
  not "small text", they are texture. A system that needs three text sizes below
  legibility on every slide has too much furniture, not too little space.
- **Documentation drift.** The skill says "Lalezar display + Shabnam body"; the zine
  CSS actually sets Estedad display with Lalezar reserved for cost/ghosts; the font
  audit recommends Estedad/Shabnam/Manrope with Lalezar ≥120px only. Three documents,
  three systems. The renders follow the CSS, but a v2 built on contradictory specs will
  drift again.

### 1.4 Caption formulas — the scanner passes, the corpus confesses

Counted across all 18 drafts (fa primary; en/ar/de inherit):

- **`در Morvariz … روی همان پرونده می‌ماند/می‌مانند`** as paragraph 3: **18/18.**
  Always the same position, same claim shape ("X stays on the same case"), every 3 hours.
- **Save-the-bench-card CTA** («کارت میز اسلاید ۹ را ذخیره کن» / "save the bench card on
  slide 9"): **16/18 fa, 17/18 en**, wording nearly verbatim. By episode 010 this is
  banner-blindness bait; it also trains readers that the CTA is furniture, which devalues
  the genuinely saveable bench cards.
- **Skeleton scene → consequence-triplet → Morvariz paragraph → CTA: 17/18**
  (CR-001 adds a second send-action, i.e. two CTAs — the playbook sanctions one).
- **Rule-of-three consequences** in most episodes (CR-001 «نوبت بیمار عقب می‌افتد،
  تکنسین دوباره… و اعتماد… ترک می‌خورد»; CR-004 «اختلاف رنگ، پرداخت دوباره و بحث
  من گفتم، تو گفتی»). Individually defensible; as a default rhythm it is the loudest
  AI cadence in Persian business prose.
- **Absolution tic** «هیچ‌کس دروغ نمی‌گوید» in CR-001, 006, 014, 016 — once is voice,
  four times is a tic. Paired with **not-X-but-Y antithesis** on slides and captions
  (CR-004 closing «"همان قبلی" مرجع نیست؛ کد و تصویر مرجع‌اند», CR-017 compare verdict
  «فایل روی گوشی، پیوست پرونده نیست», CR-015 «تحویل شیفت یعنی…، نه خداحافظی»): the
  staged-reveal shape the playbook explicitly warns against, now decoratively repeated.
- **Fake forensic specificity.** Every scene opens with an invented clock time
  (۱۶:۴۲، ۱۷:۵۰، ۱۱:۲۰، ۱۷:۱۰…) presented inside "exhibit" furniture (`EX-01`, taped
  evidence sheets, dossier stamps). The footer demo label («دادهٔ نمایشی · سناریوی
  ساختگی», 16px) and the identical closing caption sentence («این پرونده نمایشی است و
  داده‌هایش ساختگی‌اند» in all 18) are boilerplate that goes unread — while the invented
  dialogue reads as a real case. CR-014's caption even says «امروز هم همین اتفاق افتاد»
  ("this happened again today") about a synthetic scene. That is the exact failure the
  demo-label rule exists to prevent.
- **Hashtag sameness:** en repeats `#Morvariz #CaseRoom #DentalLab` in 14+ episodes —
  perfect series identity, zero per-episode discoverability. Acceptable, but combined
  with identical CTA + identical brand paragraph, nothing in the caption block is
  episode-specific except the first two sentences.

### 1.5 Lying instruments and edge damage (template tells with sharp edges)

- **Scene clocks do not tell the printed time.** The base CSS hard-codes hand rotations
  (`.scene-clock i{rotate(118deg)}`, `i+i{rotate(205deg)}`) regardless of episode time;
  on the pilots the little clock does not read as ۱۶:۴۲ / ۱۱:۲۰ at a glance beside the
  giant printed time inviting comparison. In a *forensic* series, a decorative instrument
  that disagrees with its own caption is a credibility wound.
- **Edge-clipped furniture.** Cover stamp/caption and compare-slide ghost words are
  sliced by slide/column edges (ghosts visibly cropped mid-letter at column feet on
  CR-001/004/017 slide 04; motif captions half-swallowed by the footer rule on covers).
  Cropping that reads as accident, not bleed-by-design, on every volume.
- **Floating tape, ghost words, star badges, barcode stripes with no number** — collage
  gestures whose referents are missing. Each alone is garnish; together, in identical
  positions on 180 slides, they are the fingerprint of programmatic zine styling.

---

## 2. What a premium dental lab brand would never ship

1. A lying clock next to a 214px printed time, in a series whose premise is evidence.
2. A cover whose bottom third is production metadata about itself («۱۰ اسلاید · ۱۰ شاهد»,
   genre/status/series rows at 20px) instead of the case. Premium covers sell the case;
   they do not ship the slug sheet.
3. Slide 08 in its current form: an English-headed (`ONE CASE RECORD`) fake-UI ledger
   table with status pills and a 300px empty gutter — screenshot logic in zine clothing,
   pretending to be the product record. This is precisely the "screenshot + headline"
   failure the anti-slop system was built to replace.
4. Generic office icons (box, clock, clipboard, phone, circular arrows) as the visual
   identity of a *dental laboratory* series. No hands, no materials, no shade guide, no
   scan mesh, no bench surface anywhere in 180 slides.
5. Shade represented as five flat tan rectangles. Colour accuracy is the entire subject
   of CR-004; a lab that fakes its shade tabs undermines its own lesson. (Schematic is
   fine — unlabelled schematic pretending to be a guide is not.)
6. A mustard/orange accent flood carrying body-size text, a teal word on black below
   large-text contrast (prior computations: Vol.2 on-dark and Vol.1-solid pairs at
   2.7–3.6:1 used for more than display), and 16px footers on saturated grounds.
7. Invented dialogue with invented times dressed as taped "exhibits" (`EX-01`), with the
   synthetic-data disclosure only in a 16px footer and a boilerplate caption tail.
   Premium means the demo nature is unmistakable at first glance, or the scene is not used.
8. The same bench card, word for word in structure («قبل از شروع ساخت، این چهار خط را
   چک کن», four boxes, same tape corner), 18 times — a checklist that cannot be bothered
   to look like it was made for *this* case will not be trusted at *this* bench.
9. A logo rendered at 24px, greyscaled, and circle-cropped (prior brand audit) — below
   the repo's own 40px minimum and in violation of its own mark rules.
10. Empty middles. A premium editorial system spends its voids deliberately (one poster
    slide can withhold; a cover, a scene, a root-cause map, and a closing cannot all
    withhold in the same place). Uniform emptiness is not minimalism; it is unfinished layout.
11. Title breaks that orphan single words («دید؟», «ببند.», «را») across a flagship series.
    Any one is a typo-class error; eighteen is a proofing-process absence.
12. Identical CTA + identical brand paragraph + identical disclaimer sentence pasted
    into 18 consecutive posts at 3-hour intervals, then calling the resulting pattern
    recognition "consistency". Consistency is the folio, the palette discipline, and the
    voice. Repetition of sentences is just repetition.

What premium *would* ship, and what v2 must prove it can do: one real surface per
episode (photographed or faithfully schematised dental artefact), typographic restraint
with edited breaks, slide anatomies that follow the evidence instead of a beat chart,
and copy where the brand paragraph, the CTA, and the consequence count actually vary
because the case demanded it.

---

## 3. Minimum pilot bar — CR-001 / CR-004 / CR-017 (go / no-go per dimension)

**Rule:** all dimensions must pass on all three pilots. One dimension failing on one
pilot = NO-GO for bulk rollout (fix the system, re-render pilots, re-review). "Pass" is
judged at full size **and** at 240px-wide thumbnail, on the rendered JPEGs, not on CSS intent.

| # | Dimension | GO threshold (measurable) | NO-GO trigger | Pilot-specific must-pass |
|---|---|---|---|---|
| 1 | Cover hook & thumbnail | At 200px wide: title fully legible, ≤7 words carry the whole promise; motif/artefact identifiable without the hook bar; no unique information below 30px-equivalent | Title needs the strip to make sense; artefact is generic icon or <25% of cover width floating in void | 001: «نسخهٔ دوم» version split visible (two versions, one marked active/frozen). 004: A1 vs A2 contrast legible as *shade codes*, not decoration. 017: phone-vs-case split readable at thumbnail |
| 2 | Persian typography | Estedad 900/800 display + Shabnam body per `font-system.md` FINAL table (or documented superseding system, frozen in one place); manual breaks reviewed — zero single-word orphans; hamza lines ≥1.18 leading; digit systems per rules (no mixed-system numbers); zero letter-spacing on Persian | Any orphan word («دید؟»-class), any <44px Lalezar informational text, any tracked Persian, any mixed-digit number | All: headings ≥44px-equivalent carry the takeaway; footer ≥17px Shabnam; no informational text <19px |
| 3 | Layout & void | Ink coverage ≥70% of canvas on content slides (poster slides 06/10 exempt only if the withholding is the design, once per episode); no `margin-top:auto` graveyards; every element inside safe area — zero clipped stamps, captions, ghosts | Any slide with a ~⅓-canvas empty band in the same position as its template twin; any element intersecting a rail/edge accidently | Covers: artefact moved up beside/below hook, middle band <15% empty. Scenes: lead and dialogue connected, no 300px void between them |
| 4 | Motif / artefact specificity | Each episode's hero artefact fails the swap test: it could not front a different episode unchanged. Dental-specific form (scan arch mesh, shade guide, file/version stamps on a case folder, bench slip) drawn or photographed with intent | Generic office icon (box/clock/phone/document/clipboard) as hero; unexplained badges/stars; bars pretending to be colour-accurate shades | 001: version artefacts must show *active vs superseded* state. 004: shade artefact labelled schematic + lighting note, or real guide photo. 017: three channels must look like three *different* places, not one phone icon |
| 5 | Narrative logic | Zero internal contradictions across the 10 slides (times, version numbers, who-saw-what, durations appear once, consistently); each beat adds information the previous beat did not state; verdict/slogan lives on exactly one slide (07 owns the rule) | Clock hands ≠ printed time (or clock present decoratively); slide 05 verdict = slide 07 statement; slide 03 note = slide 04 verdict; any "who/when" question the episode itself never answers | 001: one canonical timeline (16:42 scene; ledger times must not contradict who saw V2 when). 004: ledger must be framed counterfactual («اگر روی پرونده بود») since scene says photo was never seen. 017: no claim a file was attached before the attachment beat |
| 6 | Caption anti-slop & truth | Corpus check passes: no sentence ≥6 words repeats in ≥8 of 18 captions; brand paragraph position/form varies; exactly one CTA action; consequence lists break the triplet default in ≥2 of 3 pilots; demo sentence present in caption body; no «امروز هم همین اتفاق افتاد»-class unlabeled synthetic anecdote; no «هیچ‌کس دروغ نمی‌گوید» more than once across the three pilots | Identical save-CTA sentence in all three pilots; two CTAs; R3 + antithesis + absolution all present in one caption | 001: drop double CTA (save *or* send). 004: kill «نتیجه می‌شود… من گفتم تو گفتی» triplet or admit it as the one allowed case, not the default. 017: keep concrete triple-place opening (specificity earns it) — pilot for what "earned R3" looks like |
| 7 | Legibility & contrast | Body/label text ≥4.5:1 on its actual ground (computed pairs in `02-brand-and-design-system.md` §4); display ≥3:1; Vol.1 solid and Vol.3-cream restrictions honoured; no accent-coloured small text on its own solid | Teal-on-black, cream-on-ochre, ink-on-accent-flood small text anywhere in pilots; footer <17px or <4.5:1 | 004/001 (Vol.1): scene floods only if every text element is display-sized, else midnight/teal ground with accent focal. 017 (Vol.3): dark fg on ochre, mandatory |
| 8 | Series differentiation | The three pilots must not be mutual clones: ≥2 distinct cover archetypes across the three; ≥2 distinct scene anatomies; bench cards differ in placement/structure beyond colour; a viewer shown the three covers side-by-side can name episode-specific artefacts, not just colours | Three pilots differ only by accent colour + words (current state) | 001 vs 004 vs 017 contact sheet at thumbnail must pass the "which is which without reading" test |
| 9 | Brand premium | Palette per Agent 02 refine: porcelain/midnight fields, case-paper only as stock, accent ≤5% field except constrained scene floods; logo ≥40px, unmodified, or dropped from masthead; no greyscale/circle-crop | Beige ground + accent flood as default field (current state); logo violations; legacy per-episode accents still in data | Covers are midnight or porcelain fields with accent as signal — if pilots keep beige+vermilion floods unchanged, brand dimension fails even if everything else passes |
| 10 | Demo-truth labelling | Synthetic nature legible without squinting: caption-body demo sentence + slide label ≥19px-equivalent on evidence slides; diagrams labelled schematic where they imitate instruments/documents; no exhibit framing that implies real patient/case data | Disclosure only in 16px footer / boilerplate tail; `EX-01` tape-and-stamp theatre around invented dialogue with no in-frame label | 004 shade tabs: «نمایشی/شماتیک» on the artefact itself. 001/017 evidence sheets: demo label inside the sheet, not only in the rail |

**Pilot verdicts on today's files (for calibration — these are the NO-GO evidence):**
CR-001 fails 1 (orphan «دید؟», papers illegible), 2 (orphans, microtype), 3 (voids,
clipped caption), 4 (generic papers), 5 (clock, timeline risk), 6 (R3 + double CTA +
absolution), 8 (clone). CR-004 fails 2, 3, 4 (flat tabs + star), 5 (07 statement repeats
05/cache; ledger counterfactual only half-framed), 7 (Vol.1 flood small text), 10
(tabs unlabelled as schematic). CR-017 is the strongest pilot today (caption specificity,
compare pink correctly on the problem column) but still fails 3 (voids), 4 (phone icon),
6 (identical CTA/brand paragraph), 8 (clone bench/ledger), 9 (ochre flood field).

---

## 4. Publish-readiness ranking today (relative — none is GO as-is)

Ranked by closeness to salvageable: caption craft + cover specificity + artefact
specificity + factual/logic defects visible today. Tiers: **A** = closest, minor-system
rescue; **B** = salvageable story, systemic defects; **C** = weak hook/generic, needs
re-think; **D** = do not lead with it. All 18 share the systemic defects in §1; ranking
is about episode-specific distance, not exemption.

| Rank | Ep | Tier | Why here (one line) |
|---|---|---|---|
| 1 | CR-007 invoice | A | Cleanest caption in the series (prior audit PASS); concrete balance-vs-estimate boundary is real utility; receipt artefact specific. Known system defects (teal-on-black cost, compare) are renderer-class, not story-class. |
| 2 | CR-017 files | A | Caption specificity earns its triple-place opening; universally recognisable situation; strongest pilot story. Artefact/void/CTA defects are system-class. |
| 3 | CR-004 shade | A− | #2 cover hook (A2→A1 codes); only episode whose evidence visual is inherently dental. Flat-tab artefact + counterfactual ledger are the fixes that make it the pilot to beat. |
| 4 | CR-003 urgent | B+ | Strongest thumbnail (۱۷:۵۰ + clock) but caption antithesis, de register/«Slide» errors, and slide-reference errors need a copy pass before any upload. |
| 5 | CR-001 version | B+ | Foundational episode; best scene copy («هر کس فقط تکه‌ای…»); cover question works. Orphans, double CTA, R3, generic papers keep it out of A. |
| 6 | CR-014 status | B | Best slide-2 beat in the series («دیروز هم همین را گفتید»); direct-speech cover. Caption's unlabeled «امروز هم همین اتفاق افتاد» must be fixed — a truth defect, not a style one. |
| 7 | CR-002 impression | B | Arch artefact and scan-coverage story are genuinely dental; but prior ep audit verdict was do-not-publish (clock lie, inverted compare in that render, three competing durations). Verify current render beat-by-beat before trusting the story. |
| 8 | CR-008 stock | B | Barcode/LOT evidence is the most artefact-like sheet in the set and the scene copy is strong; cover promises little («قفسهٔ خالی») and the «موجودی بدون رزرو، موجودی نیست» absolute overclaims — a storekeeper will catch it. |
| 9 | CR-006 delivery | B− | Lifecycle content (draft→ready→transit→delivered/returned) is real domain sequence; box motif and «مشکل این است که» staging are the generic parts. |
| 10 | CR-005 release | C+ | Clear stakes (۷/۸ + open warning) and a legible triangle, but prior audit: do-not-publish as-is (evidence self-contradiction, inverted compare, duplicated rule). Story salvageable, slides not. |
| 11 | CR-009 equipment | C+ | Vivid verb («دستگاهی که خوابید») and concrete calibration story; wrong-noun defect («کارگاه‌های وابسته») and house-glyph device motif undercut a technical episode. |
| 12 | CR-010 price | C | Honest confession hook («قیمت را بعد از کار گفتیم») is long and the tag motif faint; aphorism caption («هر ردیف… مذاکره») is staging, and prior audit found hard-coded compare cells ignoring data. |
| 13 | CR-011 rework | C | Money strip («سه بار دوباره ساخته شد») is stronger than the long relative-clause title; loop motif generic; caption double-leaves antithesis («از گزارش حذف می‌شود اما از جیب… می‌رود»). |
| 14 | CR-016 signature | C | Concept fits an audit-trail visual best of all episodes, but cover is descriptive not conflictual, motif generic, caption stacks two antitheses + the who/when/which triplet. |
| 15 | CR-013 newtech | C− | Vol.3 opener with the volume's weakest title (two nouns, no tension verb) and the most generic caption (fails the stranger test — any case software could run it). Bench card is its best slide. |
| 16 | CR-015 shift | D+ | Topic label instead of a hook («تحویل شیفت»); real hook («سه کار نیمه‌کاره… از یاد رفت») is in 30px strip text; clock repeats CR-003's device; textbook «یعنی… نه…» caption staging. |
| 17 | CR-012 count | D | Names an activity, promises nothing; slide-2 lead is an anti-climax («عددها با سیستم می‌خوانند») — highest swipe-away risk in the set; clipboard-tally motif least distinctive. |
| 18 | CR-018 finale | D (standalone) | Abstract cover, near-zero cold hook. Legitimate only as a closer *after* a redesigned series exists to close; as a standalone publish today it is the weakest artefact. (Draft count now reads هجده — verified; the defect is creative, not factual.) |

---

## 5. Top 15 cross-cutting fixes for the v2 renderer (ranked by impact)

1. **Break the 10-template skeleton.** Introduce ≥3 anatomies per beat family (cover,
   scene, evidence, bench at minimum), assigned per episode in data, not by if-else
   accidents. *Impact:* this single change removes the largest slop tell (§1.1/§3-dim.8).
   *Proof:* three-pilot contact sheet passes the without-reading test.
2. **Kill bottom-pinning voids.** Remove `margin-top:auto` graveyards on beats 01/02/05/
   07/08/10; redistribute to ≥70% ink coverage; move cover artefacts up into the dead
   middle beside the hook. *Proof:* void audit per slide (no ~⅓-canvas band in template position).
3. **Rebuild the cover as a hook, not a form.** Title alone must survive at 200px;
   artefact at ≥⅓ cover width and identifiable; delete the 4-row fact-sheet (or ≤2 rows
   ≥24px); stamp/caption inside safe area, ≥19px, zero clipping. *Proof:* thumbnail test + edge test.
4. **Delete the scene clock — or compute it.** Either remove the decorative clock
   (the giant time already carries the beat) or set hands from `scene.time` data.
   Hard-coded rotations must fail review. *Proof:* hand-angle check against printed time on pilots.
5. **Replace generic icons with dental artefacts (data-driven motif slots).**
   Per-episode artefact briefs: scan-arch mesh (002), labelled shade-guide schematic or
   photo (004), version-stamped case folder (001), three-channel file cluster (017),
   LOT-labelled zirconia block (008). Swap test as a review gate. *Proof:* dims. 1/4.
6. **Redesign slide 08 or cut it.** No English `ONE CASE RECORD` header, no pill-table
   ledger, no 300px gutter. Options: a paper record stamped onto the episode's own
   artefact, or fold the record into the bench card and free a beat for evidence.
   *Proof:* no slide reads as a product screenshot; header Persian-first.
7. **Freeze one typography system in one place.** Implement `font-system.md` FINAL
   (Estedad 900/800 display, Shabnam 400/500 body, Manrope Latin; Lalezar only ≥120px
   single-word poster/ghost; sizes/leading per role table; hamza ≥1.18; footer ≥17px;
   nothing informational <19px). Delete contradictory skill/CSS claims. *Proof:* specimens re-rendered from v2 CSS.
8. **Manual Persian line-breaks as data.** Renderer must accept per-slide forced breaks;
   QA fails on single-word orphan lines and on ligature-hostile breaks. Auto-fit may
   size, never break. *Proof:* orphan scan over pilot JPEGs = 0.
9. **Semantic colour driven by data, tested in RTL.** Compare-slide "bad" wash must
   follow the data flag on the correct (first-read) column — add a render-time assertion
   + visual check on all 18, since prior audits documented inversions (003/005/007/008/
   009/010-class). Pilots 004/017 currently place pink correctly; the fragility is the defect. *Proof:* colour-first reading test per episode.
10. **Make slide 06 argue, not shout.** Cost word + consequence must price something
    concrete the earlier slides have not already stated (no invented numbers — specific
    knock-ons: re-count, re-finish, re-send, discovery call). Fill the black half or
    withhold deliberately once per episode, not 18 times. Contrast: on-dark variants only.
11. **De-duplicate verdicts across beats.** Rule owns its sentence (slide 07); slides
    03/04/05 must not restate it in other words; cost note must not restate slide 05.
    Enforce in data review: each slogan string exists exactly once per episode. *Proof:* string-duplication scan.
12. **Vary the bench card.** Keep it as the save asset (it works), but vary placement,
    rotation sign, tape position, and item verbs per volume/episode; imperative,
    consistent verbs; no pre-ticked box, no numberless barcode, no invisible side-rail
    save instruction — Persian «این کارت را ذخیره کن» visible on the card. *Proof:* three-pilot bench sheets not interchangeable.
13. **De-template captions at corpus level.** Vary paragraph order/length, brand-mention
    position, and CTA form (rotate save / send / write-down-the-four-lines — one action
    per post); break R3/antithesis defaults except where specificity earns them (017 model);
    bench lines written into caption where honest (007 model). Add corpus-mode slop
    audit (sentence n-grams in ≥8 files = warn; identical CTA in >12 = warn). *Proof:* corpus report on revised drafts.
14. **Apply the Agent-02 brand refine in the renderer, not on paper.** Porcelain/midnight
    fields, case-paper confined to stock, accent ≤5% (scene-flood exceptions per §7.3 of
    that spec, Vol.1 display-only), forbidden contrast pairs rejected by QA script,
    logo ≥40px unmodified or dropped, legacy data accents deleted (single `VOLUMES` owner). *Proof:* dim. 7/9 checks on pilots.
15. **Truth layer in-frame.** Demo/schematic labelling inside artefacts (≥19px-equivalent),
    caption-body demo sentence in every locale, no unlabeled "today" anecdotes, shade/
    instrument schematics labelled as schematics. Exporter must carry the disclaimer
    into pasted captions (prior B2) and approval state into `info.txt` (prior B3). *Proof:* dim. 10 + pack inspection.

---

## 6. What would change this verdict

A GO requires: (a) the three pilots re-rendered in v2 passing **every** dimension in §3
at full size and thumbnail; (b) a side-by-side contact sheet of CR-001/004/017 that a
stranger can tell apart without reading, and a cover sheet where the artefact — not the
accent colour — identifies the episode; (c) corpus caption report showing the formulas
in §1.4 actually broken, not synonym-shuffled; (d) zero lying clocks, zero clipped
elements, zero orphan words across the pilots.

Until then: **do not roll v2 to the other fifteen, and do not publish the current
eighteen on schedule pressure.** The episodes with real stories (007, 017, 004, 001)
deserve a system that looks like it was made by the lab that made the work — not a
beige workbook with better HEX values.
