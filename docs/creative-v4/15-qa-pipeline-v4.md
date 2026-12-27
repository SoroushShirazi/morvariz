# 15 — V4 QA Pipeline (Agent 15, Production Engineer)

Spec only — no code. Reuses two existing instruments, adds the gates they cannot
provide:

| Instrument | Source | What it proves | Exit |
|---|---|---|---|
| File/tree checker | `docs/creative-redesign/scripts/qa-check.mjs` (v1.0.0) | Tree shape, JPEG validity, manifest–file agreement | 0 pass / 1 fail |
| Render-time DOM checker | end of render loop in `docs/morvariz-creative-v3/engine/compose-v3.cjs:89-109` | Text-block collisions, out-of-canvas, slide overflow **at final size** | 0 clean / **2 layout warnings** / 1 crash |

V4 deliverable tree assumed: `deliverables/MORVARIZ-CREATIVE-V4/<NN>-<topic>/`
× 18 episodes, each `{01..10.jpg, caption-fa.txt, caption-en.txt,
caption-ar.txt, caption-de.txt, alt-texts.txt, info.txt}`, plus root
`manifest.json` + `00-START-HERE.txt` (288 manifested episode files, as in V3).
Canvas 1080×1350 (4:5), JPEG q94, sRGB/RGB.

**Pipeline order is fixed:** specimen/pilot → render (DOM gate) → package →
file QA + identity grep → typography/codepoint audit → 375 px audit →
contact sheets + per-slide register → final gate. A later gate never
compensates for an earlier failure; regenerating any slide invalidates its
register row and every sheet that contains it.

---

## 1. Exact automated checks and thresholds

### 1.1 Technical file checks (existing `qa-check.mjs`, unchanged defaults)

Run: `node docs/creative-redesign/scripts/qa-check.mjs
deliverables/MORVARIZ-CREATIVE-V4 --json` → must print `ok:true`, exit 0.

| # | Check (code on fail) | Threshold / rule | Source |
|---|---|---|---|
| T1 | Episode count (`EPISODE_COUNT`) | exactly **18** episode dirs; plain root files (e.g. `00-START-HERE.txt`) are not episodes | qa-check:66,304 |
| T2 | Slide set (`SLIDE_MISSING`, `SLIDE_UNEXPECTED`) | exactly `01.jpg…10.jpg` per episode; any extra `*.jpg` fails | :67,332-341 |
| T3 | JPEG magic (`JPEG_MAGIC`, `JPEG_NO_SOF`) | SOI `FF D8` … EOI `FF D9`; a Start-Of-Frame segment must parse | :365-373,116-141 |
| T4 | Dimensions (`JPEG_DIMENSIONS`) | SOF exactly **1080×1350** | :68-69,376 |
| T5 | Colour (`JPEG_NOT_RGB`) | SOF components **== 3** (1 = greyscale, 4 = CMYK/YCCK rejected) | :381-385 |
| T6 | Size floor (`SLIDE_TOO_SMALL`) | **≥ 32,768 bytes** (`--min-bytes` default). Real V2/V3 renders measure 202,296–416,197 B, so this only trips on blank/truncated files | :71,388-391; rationale :39-42 |
| T7 | Byte-entropy floor (`SLIDE_LOW_ENTROPY`) | **≥ 6.5 bits/byte** (`--min-entropy` default). Real renders: 7.930–7.988 | :72,392-395 |
| T8 | Duplicates (`SLIDE_DUPLICATE_HASH`) | **0** duplicate SHA-256 across all 180 slides, globally | :396-403 |
| T9 | Captions (`CAPTION_MISSING`/`CAPTION_EMPTY`) | `caption-{fa,en,ar,de}.txt` present, non-empty after BOM strip + trim | :70,407-423 |
| T10 | Alt texts (`ALT_MISSING`, `ALT_LINES`, `ALT_EMPTY_LINE`) | `alt-texts.txt` present, **exactly 10** non-empty lines; optional leading `NN.jpg —` prefix stripped before the emptiness test | :425-457 |
| T11 | Info (`INFO_MISSING`/`INFO_EMPTY`) | `info.txt` present, non-empty | :459-475 |
| T12 | Manifest (`MANIFEST_MISSING`) | a manifest **must** exist at root (`manifest.json`/`asset-manifest.json`/`*.csv`, or `--manifest=`); absence fails even if every file is perfect | :515-521 |
| T13 | Manifest completeness (`MANIFEST_INCOMPLETE`) | manifest lists **288/288** expected episode files (18 × 16); root files outside episode dirs are not counted | :555-573 |
| T14 | Manifest pairs (`MANIFEST_HASH_MISMATCH`, `MANIFEST_SIZE_MISMATCH`) | every carried `sha256`/`bytes` pair equals the actual file | :575-592 |
| T15 | Unexpected files (`UNEXPECTED_FILE`, warning) | non-JPEG extras in an episode dir warn (do not fail); any extra JPEG fails under T2 | :337-340 |

Manifest format accepted: JSON (path-like keys collected recursively) or CSV
(first column = path) — qa-check:78-81,147-219. V4 builder must emit JSON with
explicit `{path, bytes, sha256}` per file (V3 form, `build-package-v3.cjs:99-109`)
so T14 is actually exercised; a manifest that lists paths but carries no
hash/byte pairs is a **warning-level hollow manifest and fails Gate G3**
(§7) even though qa-check alone would pass it.

### 1.2 Render-time checks (V4 DOM audit — extends compose-v3 loop)

All run in Chromium at viewport **1080×1350, deviceScaleFactor 1**, after
`document.fonts.ready` + settle (V3: 120 ms; V4 keeps 120 ms as a *minimum*
and adds the image-complete precondition in §2.1). Thresholds inherited from
compose-v3 unless marked **V4-new**.

| # | Check (code) | Threshold |
|---|---|---|
| R1 | Pairwise collision (`COLLISION`) | any pair of `[data-check]` rects with overlap **ox > 4 px AND oy > 4 px** (both axes), excluding ancestor/descendant pairs → FAIL. 4 px is the sub-pixel/antialias tolerance, not a design allowance |
| R2 | Out-of-canvas (`OUT_OF_CANVAS`) | any `[data-check]` rect with `left < −1`, `top < −1`, `right > 1081`, or `bottom > 1351` → FAIL (1 px tolerance) |
| R3 | Slide overflow (`SLIDE_OVERFLOW`) | `.slide.scrollHeight − 1350 > 2 px` → FAIL |
| R4 | Safe-margin breach (`SAFE_MARGIN`) **V4-new** | any text rect outside the safe box of §2.3 → FAIL (stricter than R2) |
| R5 | Broken media (`IMG_BROKEN`) **V4-new** | any `<img>` not `complete` or `naturalWidth == 0`, or brand-icon/3D frame with zero rendered size → FAIL. (V3 pilot defect #1: icon + 3D silently missing — file bytes were fine.) |
| R6 | Untagged text (`UNTAGGED_TEXT`) **V4-new** | any element bearing direct text that is neither `[data-check]` nor inside one, and not explicitly `data-decor` → FAIL. The V3 detector is blind to untagged text (§2.4) |
| R7 | Font-size floor (`TYPE_TOO_SMALL`) **V4-new** | computed `font-size` of every text-bearing `[data-check]` element vs the role floors in §5.2 → FAIL/WARN per tier |
| R8 | Tracking on Persian (`FA_TRACKING`) **V4-new** | computed `letter-spacing != 0` on any element whose text contains Arabic-script characters (U+0600–06FF) → FAIL (tracking breaks cursive joining; Latin-only exceptions .06–.32em as in V3) |
| R9 | Hamza line-height (`HAMZA_LH`) **V4-new** | element text contains `ؤ ئ أ` or `ةٔ` (ة + U+0654) **and** is multi-line display/editorial **and** computed `line-height/font-size < 1.25` → FAIL (§3) |
| R10 | Body line-height (`BODY_LH`) **V4-new** | multi-line body/rows computed lh **< 1.55** → FAIL (V3 Vazirmatn rows run 1.55–1.85; V2 Shabnam law was ≥1.65 — V4 inherits whichever face its typography spec freezes, floor 1.55) |
| R11 | Single-word overflow (`WORD_OVERFLOW`) **V4-new** | any `[data-check]` element with `scrollWidth > clientWidth + 1` or a poster word whose rect touches both safe edges → FAIL (the CR-015/06 cropped-hero class) |
| R12 | Void suspect (`VOID_SUSPECT`, warning only) **V4-new** | zero `[data-check]` rects intersecting the middle band (y ≈ 450–900) on beats 01/02/05/06/07/08/10 → WARN for human review. Deliberate structural whitespace is legal (V3 chain/rule/closing) **only if** the register says so per slide; a WARN cannot auto-pass |

R1–R3 with any hit ⇒ compose exits **2**, packaging is forbidden until a
re-render after the fix is clean (exit 0). Warnings are printed per slide as
`slug slide-NN overflow=… collisions="A × B (ox×oy)" outside=…` (V3 form,
compose-v3:107-108) and copied into the register (§6).

### 1.3 Source-text audits (data + captions, pre-render and on final text files)

| # | Check | Rule (fail) | Basis |
|---|---|---|---|
| S1 | Persian codepoints in `fa` strings | Arabic `ك` U+0643 or `ي` U+064A anywhere in fa copy; ASCII `, ; ?` inside Persian runs; Arabic-Indic digits U+0660–0669 in fa fields; tatweel `ـ`; vocalisation marks other than the permitted `ةٔ` ezafe hamza | Typography system freeze, `03-typography-system.md:124-128`. Arabic-Indic digits/letters are correct in `ar:` fields — scope the grep to fa fields only |
| S2 | ZWNJ integrity | ZWNJ must be U+200C, never a space (space-substituted `می شود` compounds fail); **no ZWNJ compound set in Lalezar/poster-ghost face** (cost word = single ZWNJ-free word) | `03-typography-system.md:65-68,95,127,135` |
| S3 | Digit systems | prose = Persian digits U+06F0–06F9; Latin digits only in isolated codes (`A1`, `CR-…`-class identifiers) inside `direction:ltr; unicode-bidi:isolate` spans; mixed numbers (`17:۵۰`, `۱۷:50`) fail; `٪` U+066A and `٫` U+066B in Persian prose | `:117-122,138` |
| S4 | Draft/slug lines | any caption line matching `case-room-\|CR-\d{3}` (the V3 builder's line filter, `build-package-v3.cjs:83`) — in V4 this is a **fail**, not a filter-then-ship: presence means upstream data is contaminated | V3 `06-VISUAL-QA-REPORT.md` defect #10 |
| S5 | Caption/alt/info identity | §4 grep over the *finished* `.txt` files (not just source data) | §4 |
| S6 | Alt–slide correspondence | alt line *n* describes slide *n* (human spot-check on pilot + any slide whose beat changed); line 1 must name the series as MORVARIZ only | V3 alt builder form `build-package-v3.cjs:53-68` |

### 1.4 Contrast/token audit (V4-new, computed at render)

Posters pass on size alone while failing at phone size if small text is set in
a dim accent (V2 evidence: teal hero ≈2.87:1 on ink, accent-on-cream small
text dimming — `13-visual-qa.md:134-140,177-179`). Rule:

- Text **≤ 24 px** (load-bearing): contrast vs its actual rendered background
  **≥ 4.5:1** — in practice this means ivory/ink (or the dark plate tokens),
  never a signal accent. FAIL below threshold.
- Display text **≥ 36 px bold / ≥ 48 px**: **≥ 3:1**.
- Decorative glyphs (ghost numerals/words) are exempt **only** if tagged
  `data-decor`, carry no information, and never sit behind text (V3 law:
  in-flow only, no ghost words — `04-DESIGN-SYSTEM.md:26`).
- Ratio is measured from computed colour + the element's effective background
  (plate vs ink), recorded in the register. A token table in docs is not
  evidence; the per-slide computed ratio is.

---

## 2. Collision / overlap detection method

### 2.1 Measurement preconditions

1. Page loaded from a **temp file** (file URLs for fonts/images; V3 defect #1
   was `setContent` file-access silently dropping icon/3D).
2. Wait for window `load`, then `document.fonts.ready`, then **every `<img>`
   `complete && naturalWidth > 0`** (V4-new; a broken image changes layout and
   would shift every rect measured after it loads lazily).
3. Two animation frames + ≥120 ms settle. Rects taken only after this point;
   a screenshot taken before settle is invalid evidence.
4. Viewport exactly 1080×1350, `deviceScaleFactor: 1` — rects are canvas px.

### 2.2 Pairwise rect overlap (inherited, compose-v3:91-103)

- Collect every `[data-check]` element **inside `.slide`**; rect =
  `el.getBoundingClientRect()` (border box).
- For every pair (a < b): `ox = min(rights) − max(lefts)`,
  `oy = min(bottoms) − max(tops)`. Collision iff `ox > 4 && oy > 4` and
  neither element contains the other (`el.contains()` both ways excluded —
  parent/child nesting is structure, not collision).
- Report format: `"textA" × "textB" (ox×oy)` with text truncated to 44 chars
  (V3 form). V4 additionally records both elements' class/role and rects in
  the machine log so a fix can be targeted without re-rendering blind.
- **Allowlist: empty by default.** The only legal overlaps are ancestor/
  descendant pairs. Any intentional decor-under-text overlap requires a
  per-slide waiver in the register (§6) naming slide, pair, and reason —
  and V4 layout law (in-flow only, no absolutely-positioned text, no ghost
  words behind text) means waivers should be rare enough to count on one hand.

### 2.3 Out-of-canvas + safe-margin (two nested boxes)

Canvas box (R2, inherited): no `[data-check]` rect may cross
`[−1…1081] × [−1…1351]`, and `.slide` scroll overflow ≤ 2 px (R3).
`overflow:hidden` on `html,body` (base-css:15) clips visually but does **not**
hide scrollHeight — that is why R3 reads `scrollHeight`, not the screenshot.

Safe box (R4, V4-new, from V3 `.slide` padding `60px 72px 52px`,
`base-css.cjs:17`; content width 936 px):

```
SAFE_X = [72, 1008]      (1080 − 72)
SAFE_Y = [60, 1298]      (1350 − 52)
```

General form if V4 CSS changes padding: read computed `padding` of `.slide`
at runtime; safe box = canvas inset by (top, right, bottom, left) padding.
Every `[data-check]` rect must lie inside the safe box within the same 1 px
tolerance. Backgrounds, hairlines, and full-bleed plates may bleed; **text —
including poster words, numerals-over-0.3-opacity, and stamps — may not.**
A poster word touching both safe edges (CR-015 class) fails R4/R11 even if it
is technically inside the canvas.

### 2.4 Known blind spots of rect detection (why §3 and §6 exist)

| Blind spot | Why rects miss it | Compensating check |
|---|---|---|
| Untagged text | detector only sees `[data-check]` | R6 coverage audit; builders must tag **every** text block (V3 law, `04:27`) |
| Glyph-ink collisions inside a block (hamza vs line above, ی-dots smearing, ۹ descender hitting a rule) | element rect is the whole block; internal line spacing is invisible pairwise | R9/R10 lh audits + §3 full-res human proof |
| Rect ≠ ink for large display type | descenders/ascenders and hamza float outside the nominal line box | lh rules + native-res register inspection |
| Decorative overlaps (ghost behind last row, s04 class) | decor is untagged or below text z-order | R6 forces `data-decor` tagging; decor overlapping any `[data-check]` rect = collision by definition in V4 |
| Late layout shift (font/image swap after measurement) | rects frozen at measure time | §2.1 preconditions; re-measure after any asset change |
| Empty-space defects (voids, orphaned grid cells) | nothing overlaps — the defect is *absence* | R12 warn + contact-sheet/register human gate |

---

## 3. Typography collision checks

Rect overlap is necessary, not sufficient. Persian display type fails
*inside* its own boxes. Gates (from the frozen typography evidence,
`03-typography-system.md`):

1. **Hamza (R9 + human):** any multi-line display/editorial block containing
   `ؤ ئ أ` or `ةٔ` must compute lh ≥ 1.25 (V2 specimen 04: 1.16 still
   collides, 1.25 separates; earlier 1.18 law was raised for this reason).
   Every such block is additionally proofed at 100 % in the exported JPG —
   hamza must not touch or visually attach to the line above. Single-line
   hamza words are proofed too (line-height cannot reattach Estedad-class
   floating hamza; if a face floats beyond tolerance the fix is a face/word
   change, never letter-spacing or inserted spaces).
2. **Descender clearance:** poster clocks/numerals containing `۹` (descends
   below baseline) must have clear space to the next rule/block — human
   check on the pilot scene beat + register note wherever a numeral sits
   flush to a hairline.
3. **Orphans/widows:** no single word (`را`، `کی`، `شد`…) alone at a line
   end/start in display/editorial blocks; re-break lines, never shrink type
   to fit. Automated pre-flag: last line of a block = 1 word → register WARN
   requiring human confirm. (V2 failures: CR-012/06 «نشده»/«شد» widows.)
4. **Bidi:** Latin codes/clocks inside Persian lines must sit in ltr-isolated
   spans and read as written tokens (token intact check on pilot + covers);
   page counter must read page/total LTR-first (`۱ / ۱۰`), never the RTL flip
   `۱۰ / ۱`. Human-verified on sheets; DOM text-order check as pre-flag.
5. **Grain/texture over text:** if V4 reintroduces grain, paper grain opacity
   ≤ .07 over text areas or grain layer strictly below text (V2 defect:
   noise speckling ی/ش dots at small sizes). Human check at 100 % on s03/s08-class rows.
6. **100 % proof set (minimum):** every slide whose block contains hamza
   characters, plus all covers/newsprint rows, ledger rows, and poster words —
   inspected in the exported JPG, never in-browser alone ("browser-only
   approval is not acceptance", acceptance item 9).

---

## 4. Identity gate (text + filenames + raster)

Scope: **the deliverable tree only** — `deliverables/MORVARIZ-CREATIVE-V4/**`
text files (`*.txt`, `manifest.json`, `00-START-HERE.txt`), every relative
path (dirs, files, manifest `path` values), and raster text (human, §4.3).
Engine source, scrubber patterns, and internal QA docs legitimately contain
the forbidden strings and are **out of scope** — grepping the repo proves
nothing about the package. JPG *bytes* are out of scope for grep (binary
noise); raster identity is a visual gate.

### 4.1 Forbidden patterns — Latin (case-insensitive, searched as regex)

```
CASE[\s\-_]+ROOM          CASE ROOM / Case Room / CASE-ROOM / case_room
CaseRoom                  des|dem|der Case Room   (German inflections in de captions)
\bCR-\d{3}\b              \bCR\d{3}\b              CR-001 … CR-018, CR001
cr-\d{2,3}-               (slug forms: cr-004-shade)
#CaseRoom                 #CASE[\s\-_]?ROOM        (hashtag forms)
```

### 4.2 Forbidden patterns — Persian-script forms

Normalize first (Arabic `ي→ی`, `ك→ک`, collapse ZWNJ/space/hair-space between
words), then:

```
اتاق پرونده               series name, incl. اتاق‌پرونده (ZWNJ), اتاقِ پرونده (ezafe)
قاعدهٔ اتاق پرونده         (subset of above — listed because it shipped in V2 data)
#اتاق_پرونده               #اتاق‌پرونده
پروندهٔ\s*[۰-۹0-9]{2,3}    episode-stamp form (• پروندهٔ ۰۴) — as lockup/stamp only
```

Notes: standalone `پرونده` ("dossier", ordinary noun) is **not** forbidden —
the barrier is the series lockup and the numbered stamp. V3 scrub
(compose-v3:27-51) is the reference list of shipped variants; the gate
re-greps the *output* after scrubbing, because scrubbing source ≠ clean
package (V3 defect #10 shipped via captions).

### 4.3 Filenames + raster

- Filename gate: every path component in the deliverable tree + every
  `manifest.json` path must match **none** of §4.1/§4.2. Allowed shapes:
  episode dirs `^\d{2}-[a-z0-9-]+$` (e.g. `04-shade`), slides `^\d{2}\.jpg$`,
  `caption-(fa|en|ar|de)\.txt`, `alt-texts.txt`, `info.txt`, root
  `manifest.json`, `00-START-HERE.txt`. Any `case-room`, `CR-\d`, `POST-CR`,
  or Persian-token filename fails.
- Raster gate (human): headers/footers/mastheads/ghost numerals on **all
  covers + all closings + every contact sheet** must show MORVARIZ only.
  OCR may be used as a hint during development; an OCR-clean result is never
  proof of a clean raster.
- **Threshold: 0 hits** in text, 0 in filenames, 0 raster instances. There is
  no de-minimis. (V3 precedent: "0 hits; filename gate → 0".)

---

## 5. 375 px mobile readability check

Instagram feed renders the 1080 px canvas at ≈375 px CSS width: scale factor
**375/1080 = 0.3472** (slide height → 469 px). Effective size = canvas px ×
0.3472. V2 evidence: footer/label text at 16–22 px canvas ≈ 6–8 px on phone
and unreadable; 158/180 slides flagged largely on this (`13-visual-qa.md:19-27,216-223`).

### 5.1 Method

1. **Automated floor audit (all 180 slides):** R7 computed sizes × 0.3472,
   tiered per §5.2. Runs inside the render loop; zero slides may fail FAIL tier.
2. **Downscaled renders:** every slide exported at exactly 375 px wide
   (375×469) into `docs/creative-v4/visual-qa/mobile375/` — downscale of the
   shipped JPG (not a re-render at small size, which would antialias differently).
3. **Human review:** a mobile sheet of all WARN/Fail-adjacent slides (minimum:
   every s03/s04/s08 plus all covers in every episode — the V2 weak classes)
   **and** individual 375 px singles for each episode's densest slide.
   Criterion: every load-bearing string readable without zoom at arm's length;
   reviewer records per-slide verdict in the register. "Readable at full size"
   is not a mobile pass.

### 5.2 Size tiers (canvas px → px at 375)

| Tier | Canvas floor | @375 px | Applies to | Verdict below floor |
|---|---|---|---|---|
| Primary/body | **≥ 26 px** | ≥ 9.0 | body rows, ledger text, evidence values, compare rows, bench items, save/instruction lines | FAIL |
| Secondary | **≥ 24 px** | ≥ 8.3 | row labels, times, pills/stamps carrying meaning, speaker labels, next-episode line | FAIL |
| Absolute informational floor | **≥ 22 px** | ≥ 7.6 | anything unique-to-the-slide that a reader must parse (no load-bearing text below this, ever) | FAIL |
| Decorative only | ≥ 18 px | ≥ 6.3 | page number, footer rail, image captions — **only if** the same content exists elsewhere on the slide or in alt/caption; never the sole carrier of a fact, time, label, or instruction | FAIL if load-bearing at any size < 22 |

Contrast tiers (§1.4) apply simultaneously: a 26 px accent-on-cream row that
meets the size floor but fails 4.5:1 still fails mobile.

---

## 6. Contact sheets + per-slide visual register

### 6.1 Contact-sheet generation (evidence, not approval)

Built from the **shipped JPGs only** (Chromium HTML-grid screenshot, V3
method `make-contact-sheets.cjs`): images must be `complete` before capture
(wait ≥700 ms after load or explicit image-complete check), each cell labelled
with its slide number badge, JPEG q88. Required set under
`docs/creative-v4/visual-qa/contact-sheets/`:

| Sheet | Contents | Layout (V3 precedent) |
|---|---|---|
| `contact-<NN>-<topic>.jpg` × 18 | all 10 slides of one episode | 2 cols × 5 rows, viewport ≈1120×3520, gap 10 |
| `contact-all-covers.jpg` | slide 01 of all 18 | 6 cols × 3 rows, viewport ≈1900×1280, gap 8 |
| `contact-all-finals.jpg` | slide 10 of all 18 | as covers (V2 precedent) |
| `contact-role-s<NN>-all18.jpg` × 8 | slides 02–09 across all 18 episodes | catches template sameness, repeated verdicts (s05=s07 class), per-beat void/crop classes |
| `mobile375-weak.jpg` + singles | §5.1(3) set at exactly 375 px wide | thumbs at native 375 width, no further shrink |

Sheets are reduced-size evidence: they catch system defects (voids, sameness,
crops, identity in rails) and honestly **cannot** clear micro-type, hamza, or
grain — those need §3/§5 full-res and 375 px inspection. Any regenerated slide
⇒ its sheets are stale and must be rebuilt before sign-off.

### 6.2 Per-slide visual register (format — one row per slide, 180 rows)

File: `docs/creative-v4/visual-qa/VISUAL-REGISTER-V4.md`. Machine columns
(DOM/Type/375 floors) are pre-filled from §§1–5 logs; human columns stay blank
until actually inspected. A blank ≠ a pass.

| Slide | Beat | DOM: coll / out / safe / ovf | Type: hamza·digits·ZWNJ·orphan | @375 px | Raster identity | Native-res viewed (size + file sha256[:8]) | Defect(s) found | Sev | Verdict | Fix + re-inspection (date, new hash) |
|---|---|---|---|---|---|---|---|---|---|---|

Column rules:

- **Slide:** `<NN>-<topic>/NN.jpg` (e.g. `04-shade/03.jpg`). Beat = role
  (cover/scene/evidence/compare/chain/cost/rule/morvariz/bench/closing).
- **DOM:** `0/0/0/0` clean, or exact codes+measures (e.g. `COLLISION 12×9`,
  `SAFE_MARGIN right=1015>1008`, `ovf=14`).
- **Type / @375 / Raster identity:** `pass` or the specific failure
  (hamza lh, mixed digit string, 20 px row = 6.9 px @375, old lockup in footer).
- **Native-res viewed:** the register may not claim what did not happen
  (V3 honest-limits precedent): record actual viewing size and the hash of
  the file viewed. Viewing a contact sheet is recorded as `sheet`, which
  clears system/class checks only — hamza, micro-type, and grain cells may
  only be marked pass from a native-res viewing.
- **Sev:** `Block` (unreadable, wrong identity, collision, crop),
  `Major` (legible but defective: void system, orphan, dim small text),
  `Minor` (cosmetic), `Note` (deliberate, recorded — e.g. structural
  whitespace with R12 reference).
- **Verdict:** `Pass` (no open Block/Major), `Pass-with-note` (Minor/Note
  only), `Fix-required`. Any fix ⇒ row re-opens; re-inspection records the
  **new** hash. Register summary header states counts:
  `180 rows · Pass n · Pass-with-note n · Fix-required n · Block open n`.

---

## 7. Pass/fail gates per phase

| Gate | After | Pass requires (all) | Fail behaviour |
|---|---|---|---|
| **G0 Pilot** | pilot episode (10 slides) rendered | DOM R1–R11 clean; pilot viewed 10/10 at native res (100 %) across the iteration; 375 px singles pass; identity scan of pilot texts = 0. V3 precedent: 3 pilot iterations before full render | Fix + re-render pilot; do not start the other 17 episodes on a failing template |
| **G1 Render** | full 180-slide render | compose exit **0** (0 collisions, 0 out-of-canvas, 0 safe-margin, 0 overflow on all 180); R5/R6 clean; R12 warnings each dispositioned in register | exit 2 or 1 ⇒ no packaging; fix layout/data, re-render affected slides (full re-render preferred), re-run G1 from zero |
| **G2 Package** | captions/alt/info/manifest built | manifest carries `{path, bytes, sha256}` for 288 files; S4 draft-line scan = 0 pre-package | Back to builder; a filtered-then-shipped caption is a G2 fail, not a fix |
| **G3 Technical** | packaged tree frozen | `qa-check.mjs --json` → `ok:true`, exit 0 (T1–T15); thresholds recorded in gate log | Any code ⇒ fix tree, rebuild manifest, re-run. **`MANIFEST_MISSING` alone fails G3** even with perfect slides |
| **G4 Identity** | packaged tree | §4: 0 text hits, 0 filename hits, raster verified on covers/finals/sheets | Scrub source data + rebuild affected text/slides; re-run G2–G4. Scrub-without-regrep is not a pass |
| **G5 Typography** | before sheet review | S1–S3 codepoint/digit/ZWNJ audits = 0 fails on final text files; R8–R10 clean; hamza set proofed at 100 % in exported JPGs (§3.6) | Fix data/CSS, re-render affected slides, return to G1 for those slides |
| **G6 Mobile** | 375 px exports built | §5.2 floors: 0 FAIL-tier sizes on all 180 (automated) + human pass on weak sheet and densest-slide singles | Raise type / darken token / restructure beat; re-render, return to G1 |
| **G7 Visual** | sheets + register complete | all 18+1+1+8 sheets viewed; register 180/180 rows with **0 open Block, 0 open Major**; every `Fix-required` re-inspected at native res with new hash; summary counts stated honestly (incl. how many slides were viewed natively vs sheet-only) | Sheets rebuilt after any fix; G7 re-runs from the changed slide onward |
| **G8 Final** | sign-off | G1–G7 logs attached, qa-check `ok:true` on the exact frozen tree hash, identity gate re-run on final tree = 0, ZIP/manifest regenerated from that tree | Nothing ships from a pre-G8 tree snapshot |

Evidence bundle per gate (kept, not committed by this spec): compose log,
qa-check `--json` output, grep outputs (pattern list + hit count), audit logs
for S1–S6/R7–R12, contact sheets, mobile375 set, register with summary counts.

---

## 8. What NOT to trust

1. **Byte-only QA (`qa-check.mjs` alone).** It proves files *exist and parse* —
   dimensions, RGB, size/entropy floors, hash uniqueness, manifest agreement.
   It is structurally blind to every defect that matters visually: text
   collisions, clipped/cut-off words, voids, micro-type, broken glyphs,
   wrong-identity raster, dim accent text, near-duplicate template verdicts
   (only *byte*-identical duplicates fail T8). Historical proof, twice over:
   V2's byte-only QA reported `ok:true` over a tree whose old-series identity,
   collisions ("sticky notes over titles, clipped fact-sheets"), and broken-image
   risks were all present (`07-FINAL-REPORT.md:4`); and the V2 tree was
   180/180 valid 1080×1350 JPEGs at 202–416 KB while **158 of 180 slides
   failed the 8.5 visual bar** (`13-visual-qa.md:14-15,75`). `ok:true` started
   the visual review in both cases; it never concluded it.
2. **Entropy/size floors as a quality signal.** ≥6.5 bits/byte and ≥32 KiB
   trip only on blank/truncated/placeholder files. A high-entropy photo with
   crashing text passes; a flat, correct design can false-fail (the checker
   itself documents the override, qa-check:39-42). Treat T6/T7 as corruption
   tripwires, never as "rich slide" evidence.
3. **Manifest agreement as correctness.** T14 proves the manifest describes
   the files on disk. A perfectly manifested wrong slide passes T13/T14.
4. **DOM rects as glyph proof.** Rects catch block-vs-block overlap only.
   Hamza-to-line-above, ۹ descenders, ی-dot smearing, and intra-block line
   collisions need lh audits + 100 % JPG proof (§§2.4, 3). An untagged text
   element is invisible to the detector — hence R6, and hence "0 collisions"
   is only meaningful alongside the coverage audit.
5. **Contact sheets as native-res review.** Sheets are the system-level
   instrument (voids, sameness, crops, rails). They are reduced-size by
   construction and cannot clear micro-type, hamza, grain, or 375 px
   legibility. The V3 register precedent: pilot 10/10 native ×3 + flagged
   slides native + all 180 by sheet — stated plainly, never inflated to
   "180 native viewings" (`06-VISUAL-QA-REPORT.md:27-31`).
6. **Source-data scrubbing as identity proof.** Scrubbers mutate *inputs*;
   captions, hashtags, alt lines, filenames, and **raster** text reintroduce
   identity downstream (V3 defect #10 shipped exactly this way). Only the
   §4 output-tree grep + raster viewing counts.
7. **Browser rendering as acceptance.** Fonts, images, and layout measured in
   the live page can shift after the screenshot moment; shipped evidence is
   always the exported JPG (fonts.ready + settle + image-complete, §2.1,
   then measured again in §3.6 at 100 %).
8. **A single green run after fixes to other slides.** Any regeneration
   invalidates that slide's DOM measurements, hashes, sheets, and register
   row. Gates re-run for changed slides and their downstream artifacts —
   a stale `ok:true` over a mixed-generation tree is the exact failure mode
   this pipeline exists to prevent.
