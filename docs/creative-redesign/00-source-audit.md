# MORVARIZ CASE ROOM — Source Audit (Agent 01/20, Creative Director)

Scope: judge what exists today — the rendered finals — before any redesign. Sources are
read-only; everything below is evidence from files actually opened, not from summaries.

## Method (what was actually done)

- Read `docs/creative-redesign/EXECUTION-PLAN.md` first.
- Inventoried `Morvariz-CaseRoom-18x10.zip` and the extracted tree with Node; hashed all
  180 extracted JPGs against the current finals.
- Built contact sheets with PowerShell `System.Drawing` (only under
  `docs/creative-redesign/contact-sheets/`): `covers-all-18.jpg`, `finals-all-18.jpg`,
  `all-180-overview.jpg`, `pilot-cr-001.jpg`, `pilot-cr-004.jpg`, `pilot-cr-017.jpg` —
  and opened every sheet.
- Opened at full size: CR-001 slides 01 + 09, CR-004 slide 03, CR-017 slides 04 + 10,
  CR-002 slide 04. All other slides were judged from the pilot sheets (full sets for
  CR-001/004/017) and the all-180 overview.
- Read the canonical data (`case-room-data.cjs`, 18 episodes), the renderer structure
  (`compose-case-room.cjs`: 10 scene functions, 18 SVG motifs, `VOLUMES`, overflow check),
  the zine style layer, and the 18 prior per-episode audits + `font-system.md` +
  `qa-antislop-and-pack.md` in `Morvariz-Content-Studio/05-Audits/case-room-redesign/`.
- No re-render was performed, no shared file was edited, nothing was downloaded.

**Critical context — audit lag.** Several prior audits describe an earlier render batch.
The current renderer/data already contain partial fixes (volume text tokens, CR-001
renumbered to «نسخهٔ دوم», CR-018 caption corrected to «هجده پرونده», bench boxes blank).
Where a prior-audit claim contradicts the current pixels, this audit says so explicitly
(§6) and trusts the pixels. Scores below judge the current finals + current code.

---

## 1. Inventory (verified by execution)

| Item | Verified fact |
|---|---|
| Zip | `Morvariz-CaseRoom-18x10.zip` = 53,001,595 bytes (50.55 MB), **308 entries** (counted via `ZipFile`) |
| Extracted tree | `Morvariz-CaseRoom-18x10/Morvariz-CaseRoom-Upload-Packs/`: 18 episode dirs × 16 files (10 JPG + `caption-fa/en/ar/de.txt` + `alt-texts.txt` + `info.txt`) = 288 files, + `00-START-HERE.txt` = 289 files (308 entries incl. directories) |
| Finals | `Morvariz-Content-Studio/03-Processed-Assets/posts/fa/case-room/`: 18 episodes × 10 JPG = **180 slides**, 1080×1350 (verified on samples), JPEG q97 (`compose-case-room.cjs:916`) |
| Zip ↔ finals | **Byte-identical: 180/180 SHA-256 match.** The extracted copy and the processed finals are the same pictures. |
| System | 3 volumes × 6 episodes. Vol 1 vermilion `#E4491F` (CR-001…006), Vol 2 deep teal `#0E6B63` (CR-007…012), Vol 3 ochre `#C8891B` (CR-013…018) — `VOLUMES[]` in `compose-case-room.cjs:878-882`, with text/onDark tokens (`#A62B0C` / `#0B4F48` / `#7A4D0B`) already wired as `--acc-text`/`--acc-on-dark` |
| Structure | Every episode is the same 10 beats (`compose-case-room.cjs:869`): 01 cover · 02 scene · 03 evidence · 04 compare · 05 root-cause · 06 cost poster (black) · 07 rule · 08 Morvariz ledger · 09 bench card (volume colour) · 10 closing (black) |
| Imagery | **18 flat SVG motifs** (`motif{version, arch, clock, shades, release, parcel, ledger, shelf, machine, tag, loop, tally, notes, phone, shift, sign, filephone, record}`), roughened by one shared `feTurbulence` filter (fixed seed 7). **Zero photographs and zero 3D objects in all 180 slides.** |
| Fonts | Lalezar display + Shabnam body (zine layer over base CSS). Prior `font-system.md` recommends Estedad 900/800 display + Shabnam body — not yet applied. |
| Data | Canonical: `case-room-data.cjs` (18 eps, required by composer line 15). `case-room-data-extra.cjs` duplicates CR-009…018 and is **JSON-identical today** — pure duplication risk, no divergence yet. |
| Captions/packs | 4 locales × 18; schedule 3-hour steps Dec 27 18:00 → Dec 29 21:00 (+03:30), data = drafts (per prior QA audit). `CR-008` caption still says «این هشت پرونده یک روز کامل…» (wrong: Dec 28 carried 6 posts) — verified in current data. |

## 2. Scores (1–10, current finals)

| # | Dimension | Score | One-line basis |
|---|---|---:|---|
| 1 | Typography | **5** | Joins correct, poster titles strong; orphan breaks, sub-floor sizes, Latin-looking Persian digits |
| 2 | Visual identity | **6** | Recognisable newsprint + 3 volume colours; identity achieved by repetition, SaaS pills, English ghosts |
| 3 | Art direction | **4** | One skeleton × 10 beats × 18 episodes; vacant centres; no per-episode direction beyond colour + motif swap |
| 4 | Illustration | **4** | 18 motifs exist; smooth-vector sameness, tiny evidence objects, detached notes/tape, rotated illegible ghosts |
| 5 | Photography | **1** | Absent — 0 photos in 180 slides; evidence objects (shade tabs) are CSS bars pretending to be objects |
| 6 | 3D | **1** | Absent — no 3D; fake volume is CSS offset shadows only |
| 7 | Content | **7** | Specific lab moments, real workflow nouns, no invented metrics; rule repeated 3–4× per episode, synonym drift |
| 8 | Storytelling | **5** | Sound arc (scene→evidence→cause→cost→rule→record→bench); identical order and repeated rule blunt escalation |
| 9 | Readability | **4** | Titles/posters read well; 15–20px micro-type = 6–7px on phone, orphan lines, grain over dots |
| 10 | Brand consistency | **7** | Folio/masthead/volume system disciplined; dead `accent` fields, duplicate data file, code-switched kickers |
| 11 | Credibility | **5** | Honest demo labelling, no fake numbers; wrong scene clocks, continuity contradictions, caption count error (CR-008) |
| 12 | Instagram suitability | **5** | Cover titles survive thumbnails, bench cards saveable; hook bars illegible at grid size, rhythm fatigue at 3h cadence |

Mean ≈ 4.3 including the two absent disciplines; ≈ 4.9 excluding photography/3D.
Photography/3D scores record *absence*, not failed quality — the redesign must decide
(Agents 07/09) whether they enter at all, and must never claim they exist today.

## 3. Evidence per dimension

**Typography (5).** Pixel-verified strengths: Persian joins and ZWNJ are correct at display
sizes (CR-001 cover/full-size reads); Lalezar titles are genuinely poster-strong at
thumbnail size (all-18 cover sheet). Defects, verified on pixels and in CSS: single-word
orphan line-breaks are systemic (CR-001/09 «چک کن.» alone on line 2 — full-size confirmed;
CR-004/03, CR-017/05–08 similar); informational text sits at 15–20px on the 1080 canvas
(≈6–7px at 390px phone width) — footers, timestamps, pill tags, fact-sheet rows;
Lalezar Persian digits read as Latin (`۱۱:۲۰` on CR-004/02 renders as "11:20");
the hamza in «نسخهٔ» floats visibly detached at cover size (CR-001/01 full-size);
digit systems mix Persian prose numbers with Latin times inside the same episode
(prior audits; the shared chat/ledger strings are hardcoded in the renderer);
grain layer sits above text and speckles ی/ش dots at JPEG quality.

**Visual identity (6).** The newsprint sheet, ink, hard offset shadow and three volume
colours form a real, ownable identity — a stranger can recognise a Case Room cover in a
feed (cover sheet). What taxes it: the identical masthead/folio rails on all 180 slides
(≈6px on phone — decoration priced as information), `border-radius:999px` SaaS pills for
stamps/tags, dashed rules doing all structural work, and outlined English ghost words
(`RECORD`, `CASE ROOM`) as a foreign typographic voice.

**Art direction (4).** The all-180 overview is the single most damning piece of evidence:
every row is the identical colour rhythm (cream · colour · cream · cream · cream ·
black · cream · cream · colour · black), the same top-headline + bottom-pinned-body
anatomy, the same ±1–2° card rotations from constants. Per-episode variation is exactly
two variables: volume colour and a small bottom-right motif. Slides 02/05/07/08/10
repeatedly pin content to opposite rails (`margin-top:auto`) leaving 35–55% vacant
centre — visible on every pilot sheet. This is one layout, not eighteen art-directed
episodes.

**Illustration (4).** Best motifs by pixel evidence: clock (CR-003 cover), shade fan
(CR-004 cover), arch (CR-002 cover) — legible shapes at thumbnail size. Weaknesses:
motifs render at ≈15% of frame width on covers, so they decorate rather than evidence;
smooth rounded-rect vector sameness (the `feTurbulence` roughness at scale 5 does not
register at phone size — CR-017 phone motif is a generic icon-cloud, full-size confirmed
on sheet); evidence-slide black sticky notes float detached in void (CR-004/03 full-size:
both notes touch nothing); compare-slide ghost words are rotated −8°-ish, cropped by
column edges and strike through the last data row (CR-017/04 full-size: «متمرکز» glyphs
overlap «مشخص و قابل برگشت»); tape pieces on CR-004/03 do touch the sheet edge in the
current render (prior audits overstate this — see §6).

**Photography (1) / 3D (1).** Neither exists. The cost is concrete on CR-004/03 (full-size):
the episode's hero evidence — the shade guide — is five flat horizontal CSS bars; A1 vs
A2 fills differ by a barely visible step, so the slide whose entire job is "tell A1 from
A2" cannot show it. CR-006's parcel and CR-009's machine are outline icons. Any future
photographic or 3D treatment is new production (Agents 07/09), not restoration.

**Content (7).** The strongest dimension. Copy is specific to dental-lab workflow
(voice note vs bench slip vs production queue; lot-to-case traceability; calibration
date), names real roles, invents no metrics/testimonials/clinical claims, and labels
every slide «دادهٔ نمایشی · سناریوی ساختگی». Deductions: the thesis sentence is printed
3–4 times per episode (CR-004: slides 05/07/09; CR-017 currently reduced but slide 08
still carries scope-creep «تصمیم‌ها» never set up); terminology drifts within episodes
(عکس مرجع / تصویر مرجع / مرجع رنگ / مرجع تصویری in CR-004); captions repeat one corpus
skeleton in 18/18 («در Morvariz…» paragraph, save-the-bench-card CTA in 16/18 — per prior
QA audit, spot-consistent with data); CR-008 caption count error (verified above);
CR-012's stored rule statement is a past-tense fragment, not a rule
(«مسیر قلم تا پرونده گم شده بود» — verified in canonical data).

**Storytelling (5).** The 10-beat arc is a legitimate case-file narrative and individual
beats land (CR-001/02 staircase dialogue; CR-014 slide-2 third line «دیروز هم همین را
گفتید» per prior audit). But identical beat order in all 18 means a returning viewer
learns the rhythm by episode 3 and merely pattern-matches thereafter; several slide-2
scenes pre-answer later slides (CR-002, CR-005 per prior audits); the repeated rule
sentence spends suspense instead of building it. Nothing escalates that didn't escalate
in episode 1.

**Readability (4).** Poster elements (cover titles, giant scene times, cost words,
closing quotes, bench checklists at 28px) read well. Everything secondary fails on
phone: 16px footer (the compliance label is the least legible text on every slide),
17px timestamps/pills, 19–20px labels — all ≈6–7px rendered. Credit already due: the
current code wires `--acc-text` dark tokens (e.g. `#7A4D0B` for ochre text on paper in
CR-017/05 verdict pixels now read dark brown, not failing ochre) — contrast is better
than prior audits describe, though accent-as-text at small sizes still needs per-slide
verification after any re-render (Agent 16).

**Brand consistency (7).** Volume system, folio, «CASE ROOM × MORVARIZ» masthead and
honest demo labelling are disciplined across 180 slides. Leaks: dead per-episode
`accent` fields in data (renderer silently overrides via `VOLUMES` — editing data
accent alone changes nothing, a trap confirmed in code at `frame()`); the duplicate
`case-room-data-extra.cjs`; English kickers («ONE CASE RECORD · CR-001 / MORVARIZ»)
alternating with Persian for no content reason; triple branding on closing slides
(masthead + ghost + colophon block — CR-017/10 full-size).

**Credibility (5).** Honest where it counts most: no invented numbers anywhere
(CR-001/06 even refuses them on-slide), demo data labelled in every footer, bench
items are real checks. Credibility leaks are craft-level: the decorative scene clock
shows the same ~7:20-ish hands regardless of the printed scene time (CR-001/02 shows
≈9 o'clock against giant «۱۶:۴۲» — intended hands are static CSS, never computed from
data); per-episode continuity contradictions (CR-002 durations 25 min vs «دو روز
اختلاف» vs «توقف یک روز»; CR-004 ledger timeline vs scene claim — prior audits,
directionally consistent with data); CR-008 caption count error. Each is small; together
they read as "generated" to exactly the expert audience the series targets.

**Instagram suitability (5).** Covers: title + colour bar survive at grid size
(cover sheet); hook-bar text (28px) does not — at thumbnail it is an orange/teal smudge,
and motif + fact-sheet are noise. The ~40% empty cover middle is the largest wasted
hook surface in the set. Bench cards (slide 09) are the genuine save asset and read as
such. Finals: quote strong, CTA micro-line + ghost occupy a 45% void (CR-017/10
full-size). At 3-hour cadence × 18, identical rhythm risks completion decay from
episode ~010 onward (prior QA audit) — unmeasured, stated as risk, not as data.

## 4. Systemic problems (fix once, in the system — not per slide)

1. **One skeleton, ten beats, eighteen times.** Same rails, same pinning anatomy,
   same shadow/rotation constants, same dashed-rule grammar. The all-180 sheet proves it.
2. **Vacant-centre pinning.** `margin-top:auto` clusters on slides 02/05/07/08/10 leave
   35–55% empty mid-frame in most episodes (pilot sheets, all-180 sheet).
3. **Micro-type floor breach.** 15–20px informational text across rails, timestamps,
   pills, fact rows, compare keys (CSS-counted in zine layer; phone math ×0.36).
4. **Orphan line-breaks.** No manual-break/balance control for display lines; single-word
   last lines recur in nearly every episode.
5. **Ghost-word decoration.** Outlined Latin/Persian ghosts on compare/ledger/closing
   slides: rotated, edge-cropped, striking through data rows (CR-017/04), carrying no
   information a heading doesn't already carry.
6. **Dead evidence objects.** Motifs at cover ≈15% width; shade tabs as CSS bars
   (CR-004/03); floating sticky notes detached from the sheets they annotate.
7. **Static wrong clock.** Scene-clock hands are fixed CSS rotations, never derived from
   `scene.time`; every episode's clock disagrees with its printed time.
8. **Rule-sentence repetition.** Thesis printed 3–4× per episode (05 verdict ≈ 07
   statement ≈ 09 title), spending the reveal.
9. **QA blind spot by design.** `compose-case-room.cjs:905-909` zeroes the content-overflow
   check on cover/closing pages; in-canvas collisions (CR-001/01 motif caption half-eaten
   by the footer zone — full-size confirmed) are invisible to the checker.
10. **Data debt.** Dead `accent` fields; `case-room-data-extra.cjs` full duplication;
    CR-004 scene line 3 has `who: undefined` (renders a naked glyph — pilot sheet);
    CR-012 rule statement is a fragment; hardcoded chat/ledger strings in renderer that
    can drift from data (prior audits).
11. **Caption corpus templating.** Same paragraph skeleton and CTA in 16–18/18 captions
    (prior QA audit) — invisible to per-file scanners, obvious to a feed viewer.

## 5. Per-episode problems (notable; pilot episodes judged at full size)

| Ep | Title (hook strength) | Verified / notable defect | Keep |
|---|---|---|---|
| CR-001 | نسخهٔ دوم را کی دید؟ (strong) | Cover motif caption collides with footer zone (full-size); orphan «چک کن.» on 09; 04 columns half-empty; bench item 3 jargon «ردیف» still in data | Scene text, cost poster, bench concept |
| CR-002 | قالب برگشتی (medium — «برگشتی» ambiguous) | Duration contradictions across slides 06/08/10 (data); cost word «توقف» names the solution, not the cost | Arch motif, bench card |
| CR-003 | سفارش ۱۷:۵۰ (strongest cover) | Slogan repetition («فوری یعنی واضح…» family); widow breaks in body (prior audit) | Clock motif, 4-blank structure |
| CR-004 | رنگ A2 که A1 شد (strong) | **Shade tabs cannot show A1≠A2** (full-size); undefined speaker on slide 02; term drift عکس/تصویر مرجع; rule ×3 | Two-code title, «من گفتم، تو گفتی» impact line |
| CR-005 | ترخیص با یک هشدار (medium) | Slide-3 title «بررسی‌ها کامل» vs 7/8 gauge (prior audit); slide 2 argues the verdict early | 7/8 gauge idea — needs a real gauge visual |
| CR-006 | تحویل بی‌امضا (medium) | «بیـ…» title pair with CR-007 back-to-back; lifecycle list repeated ×4 (prior audits) | «فرستادیم» hook — genuinely specific |
| CR-007 | فاکتور بی‌شاهد (medium) | Cleanest caption of the 18 (prior QA audit); execution same skeleton | Estimate-vs-balance honesty — reference tone |
| CR-008 | قفسهٔ خالی (weak-medium) | Caption «هشت پرونده یک روز کامل» wrong (verified); «رزرو» in Lalezar reportedly mushy (prior audit, unverified by me) | Zirconia-block-on-shelf specificity |
| CR-009 | دستگاهی که خوابید (strong verb) | Teal muted footer on teal scenes sinks (prior audit); generic machine outline | Calibration/queue specifics |
| CR-010 | قیمت را بعد از کار گفتیم (medium-long) | Hardcoded contradictory mini-table on slide 3 (prior audit — recheck before quoting) | Confession hook |
| CR-011 | دوباره‌کاری که شمرده نشد (medium) | Title repeats CR-001's cost word «دوباره‌کاری» conceptually | Loop motif idea, cost ledger |
| CR-012 | انبارگردی آخر ماه (weak — activity name) | Rule statement is a fragment (verified in data); teal-on-black cost word low contrast (all-180 sheet: Vol-2 cost column visibly dimmer) | Count-vs-trace distinction |
| CR-013 | تکنسین جدید، پروندهٔ قدیمی (weak — no tension verb) | Weakest title opens Vol 3; slide 2 restates cover (prior audits) | «بدون صاحب قبلی‌اش هم خوانده شود» rule |
| CR-014 | کلینیک زنگ می‌زند: کارم کجاست؟ (strong — direct speech) | Best slide-2 beat in series (prior audit); capability question flagged, unresolved (can clinic read status? Agent 05 must verify before any claim) | The question itself |
| CR-015 | تحویل شیفت (weak — topic label) | Cover strip carries the actual hook at small size; clock motif repeats CR-003's device | Three-half-finished-cases scene |
| CR-016 | امضای پایین فرم (weak-medium) | Descriptive title, tension only in strip | Who/when/which-version rule |
| CR-017 | فایلی که فقط در گوشی توست (strong) | Slide 04 ghost strikes through last row (full-size); slide 06 note «فایل گم‌شده = زمان دوباره» equation-slogan; slide 08 «تصمیم‌ها» scope-creep still present; owner map drift (data) | Cover title, bench card, poster word «دنبال فایل» |
| CR-018 | پرونده‌ای که فردا هم هست (weak cold, fine finale) | Caption count already fixed to «هجده» (verified — prior audit outdated here); abstract cover | Anthology/finale function |

## 6. Prior-audit claims contradicted by current pixels (trust pixels)

These matter because the redesign brief must not "fix" things that are already fixed —
or chase bugs that were misread. All items below were checked on the current finals.

| Prior claim | Current pixels (verified) |
|---|---|
| CR-001 cover asks about a *third* version; motif stamped `v3` | Title is «نسخهٔ دوم را کی دید؟», motif tag reads `v2` (full-size CR-001/01). Renumber already applied in data + render. |
| CR-001/09 first bench box pre-ticked; fake barcode; punch dots | All four boxes empty; no barcode; no punch dots (full-size CR-001/09). |
| CR-001/01 cover stamp sliced by bottom rail | Stamp sits on the fact-sheet top edge, fully visible. The real collision is the motif caption at bottom-right, half-eaten by the footer zone. |
| CR-017/10 ghost cropped to «CASE ROON» | «CASE ROOM» complete, M fully inside frame (full-size CR-017/10). |
| CR-002/04, CR-017/04 pink "bad" wash on the *good* column (series-wide inversion) | In CR-002/04 the pink is on «شروع با حدس» (bad); in CR-017/04 on «گوشی‌ها و پیام‌ها» (bad); CR-001/04 and CR-004/04 likewise bad-side. **No inversion in the four episodes checked at full size.** Remaining 14 episodes still need per-episode visual verification (Agent 16) — do not assert either way without looking. |
| CR-004/08 ledger word order reversed (bidi) | CR-004/08 rows read in correct RTL order on the pilot sheet. Treat as unverified; recheck at full size post-render. |
| CR-004/03 tapes float free of the sheet | Both tapes touch the sheet's top edge (full-size). The detached elements are the two black sticky notes. |
| CR-018 caption says "ten dossiers" | Current data says «این هجده پرونده» (verified). The live count error is CR-008's «هشت پرونده یک روز کامل». |
| Ochre/vermilion accent text fails contrast everywhere | Partially fixed in current code: `--acc-text` dark tokens are wired and visible (CR-017/05 verdict now dark brown). Remaining small accent text still needs post-render measurement, not assumption. |

## 7. Assets: preserve vs replace

**Preserve (the redesign builds on these):**
- The 10-beat case-file *concept* and every episode's bench card (slide 09) as the save asset.
- Cover titles with proven thumbnail strength: CR-003, CR-004, CR-014, CR-001, CR-009, CR-017.
- Scene dialogue and leads in most episodes (specific, voiced, honest) — edit, don't rewrite.
- Cost-poster concept (one giant word on black) and closing-quote concept.
- Volume colour system + folio/demo-labelling honesty; upload-pack structure (verified complete).
- Motif *concepts*: clock (CR-003), shade fan (CR-004), arch (CR-002) — redrawn larger, not discarded.

**Replace / rebuild:**
- All motif *executions* (larger, object-true evidence visuals; shade guide as physical
  tabs on an ink strip at minimum — Agents 07/08/09 to decide illustration vs photo vs 3D).
- Compare-slide ghosts, ledger `RECORD` ghosts, closing ghost treatment (delete or make honest).
- Scene clock: delete, or compute hands from `scene.time` (never another static wrong clock).
- Cover fact-sheet: cut boilerplate rows; move motif up into the vacant middle; fix caption collision.
- Micro-type scale, orphan-break control, and digit policy — per `font-system.md` FINAL table (Agent 03 owns).
- Caption corpus: vary skeleton/CTA per episode (Agent 04 owns; CR-008 count fix is mandatory).
- Data hygiene: delete dead `accent` fields and the duplicate extra file (main-agent integration);
  fix CR-004 undefined speaker, CR-012 rule fragment.
- QA: remove/narrow the cover/closing overflow exemption; add in-canvas collision check
  (Agent 15/16 own the gate).

## 8. Risks

1. **Template fatigue is the ceiling, not the floor.** Even a polished re-skin of the same
   skeleton will decay by episode ~010 at 3-hour cadence. The redesign must vary structure
   per topic (see `16-storyboard.md`), not just restyle.
2. **Editing the wrong data file.** `case-room-data-extra.cjs` is identical today; the first
   divergent edit silently desyncs. Integration must delete or freeze it.
3. **Audit lag.** Prior audits mix pre-fix and post-fix renders. Any implementer working
   from them alone will "fix" fixed things (renumbering, unticking) and miss live ones
   (CR-008 caption, CR-012 rule fragment, cover caption collision).
4. **Unverified product claims.** Morvariz-record slides assert case/version behaviours
   (e.g. attachments bound to a version, clinic-readable status in CR-014) that content
   files cannot prove. Agent 05 must verify against the product before captions/slides
   repeat them; until then phrase at case-record level only. No capability is claimed in
   either document by this agent.
5. **Bidi/ledger correctness is render-dependent.** Several audits disagree with pixels on
   word order and highlight side. Only post-render full-size inspection (Agent 16) settles it.
6. **Publication gate (outside visuals, flagged from prior QA):** drafts were `state: drafted`
   (unapproved) and the exporter dropped the synthetic-demo disclaimer from pasted captions
   (prior QA audit B2/B3). The current zip's `00-START-HERE.txt` asserts the demo sentence is
   inside the fa caption — verify per-locale in the final pack, don't assume.
7. **No photography/3D exists to "restore".** Budget/schedule must treat any photographic or
   3D specimen as new production with dental-accuracy review (Agent 05), not as asset reuse.

## 9. Honest limits of this audit

- Full-size pixel inspection covered CR-001 (01, 09), CR-002 (04), CR-004 (03), CR-017
  (04, 10) plus all covers/finals/pilot sets as sheets. Non-pilot middles (slides 03/05/07/08
  of CR-002/003/005…016/018) were judged from the all-180 overview + prior audits; individual
  claims about them are marked as such above.
- Contrast statements rely on code hex tokens + visible rendering, not instrumented
  measurement; Agent 16/17 own measured checks.
- No reach/save/completion data was available or invented; Instagram judgements are
  thumbnail/phone-size reasoning from the images themselves.
- Scores are a Creative Director's comparative grading for redesign prioritisation,
  not a publish/no-publish verdict on the existing upload packs.

**Bottom line:** the writing is better than the design system carrying it. Preserve the
cases, the bench cards, the volume identity and the honesty; rebuild the skeleton's
execution — vacant centres, micro-type, ghosts, dead evidence objects, static clocks —
and vary the structure per topic so eighteen episodes stop reading as one episode eighteen times.
