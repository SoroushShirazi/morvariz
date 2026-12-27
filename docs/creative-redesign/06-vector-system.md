# MORVARIZ CASE ROOM — Vector System (Agent 08)

Status: specification + 3 original specimen plates. Companion files in
`docs/creative-redesign/vector-specimens/` (the only other outputs of this agent).

| File | Figure | Register |
|---|---|---|
| `01-tooth-cross-section-conceptual.svg` | FIG. 01 Tooth cross-section, labelled layers | Technical |
| `02-crown-abutment-exploded.svg` | FIG. 02 Crown / abutment exploded assembly | Technical |
| `03-production-flow.svg` | FIG. 03 Laboratory production flow | Technical (diagram) |

Sources read: `docs/creative-redesign/EXECUTION-PLAN.md`;
`Morvariz-Content-Studio/00-Brand-System/templates/compose-case-room.cjs`
(motif object, lines 318–570, plus `svgWrap` line 572 and evidence mini-SVGs
lines 607–661); `case-room-zine-style.cjs` (resolved palette).
No renderer, data, draft, or shared file was edited. All specimen geometry is
hand-authored for this task; no icon library, tracing, or downloaded asset.

---

## 1. Audit of the current motif system

The existing system is an **editorial** line-icon set, and a good one at that job.
It is not yet a **technical illustration** system. The gap is precision, not talent.

### 1.1 What exists

- 18 cover motifs in the `motif` object: `version, arch, clock, shades, release,
  parcel, ledger, shelf, machine, tag, loop, tally, notes, phone, shift, sign,
  filephone, record` — all `viewBox="0 0 600 600"`, all wrapped by `svgWrap`
  with a `feTurbulence` + `feDisplacementMap scale="5"` rough filter.
- Two evidence mini-SVGs (`scan`, `gauge`) at smaller viewBoxes.
- Shared habits: `stroke-linecap/linejoin="round"` everywhere; primary drawing in
  `currentColor`, focal marks in `var(--acc)`; flat fills rare (`shades` tabs,
  `V2` block, warning triangles); a dotted accent arrow is the signature motion
  device; dot-grid clusters (r 3–4, opacity .5–.55) recur in ~10 motifs;
  hand-written labels inside the art (`V2`, `A1…B2`, `LOT`, `؟`, Persian words).

### 1.2 Measured inconsistencies (motif object only)

| Property | Counted range | Why it hurts technical use |
|---|---|---|
| Distinct `stroke-width` values | ≥12 values, 2.5 → 24 (`release` ring 24, parcel tape 14, machine slash 11, warning `!` 10, clock hands 9/7) | Weight currently encodes "importance" ad hoc per motif; no hierarchy a reader can learn. |
| Distinct `stroke-dasharray` values | 14 patterns (`2 12` alone ×10 as signature; also `2 14`, `4 10`, `9 10`, `2 15`, `3 11`, `3 13`, `10 9`, `8 12`, `3 14`, `2 10`, `9 11`, `7 9`, gauge `804 918`) | Dash has no fixed meaning; a reader cannot tell hidden edge from motion from emphasis. |
| Opacity steps used as hierarchy | ≥9 steps (.22 .5 .55 .6 .65 .7 .75 .85 .9) | Opacity over different slide backgrounds changes contrast unpredictably; hierarchy vanishes in print/grayscale. |
| Group rotations | −17°…+22° (`shades` fan, `sign` pencil, tilted papers −10°…+8°) | Fine for collage energy; destroys alignment/axes in diagrams. |
| Rough filter | Applied to **every** motif (`scale=5`) | Displacement breaks exact dot-on-target annotation, dimension ticks, and symmetric parts. |
| Accent (`var(--acc)`) jobs | arrow, highlight, warning, fill, check, tape — all at once | One colour cannot mean five things in a technical plate. |
| Anatomy | `arch` teeth are 8 equal circles (r13) on an ellipse | Symbolic, not anatomical; unsafe as a teaching diagram. |
| Annotation | None: no leaders, badges, dimensions, legends, figure numbers | Claims inside art (e.g. scan coverage) have no pointing device. |

### 1.3 What to keep (strengths to carry forward)

1. Round caps/joins and a hand-confident single-weight contour — keep the *feel*,
   discipline the *numbers* (§3).
2. The two-role colour idea (`currentColor` structure + one accent) — keep, but
   resolve accent to fixed hexes in standalone plates and give accent **one** job per plate.
3. `shades` motif: the only systematic flat-fill logic in the set (A1 `#F3E6CF` →
   B2 `#C99B66`). Its tans become the dentin/material palette (§5).
4. Dot-grid texture and dotted motion arrows — keep in the **editorial register only** (§2).
5. Small in-art labels (`LOT`, `۷/۸`) — the instinct is right; formalise it as §6 annotation.

---

## 2. Two registers (the core upgrade)

| | Editorial register (existing motifs) | Technical register (new plates) |
|---|---|---|
| Job | Cover energy, metaphor, episode identity at ~392–438 px | Explain structure/sequence on evidence sheets at ≥700 px |
| Rough filter | Keep (`scale 5`, seed 7) | **Forbidden** — crisp geometry only |
| Rotation | ±10° collage tilts allowed | **0° only** (arrows follow their path) |
| Stroke | Legacy weights tolerated during migration | 4 tiers only (§3) |
| Colour | `currentColor` + `var(--acc)` | Fixed hexes (§5); accent = volume colour, one focal job |
| Text in art | Persian display words, episode data | Latin technical micro-labels in specimens; localised by text-node swap (§6.4) |
| Placement today | `.cover-art` 392–438 px | Evidence sheet inner width (~800 px); bench card (~780 px inner) acceptable, cover art **never** |

A technical plate shrunk to cover-art size is illegible by arithmetic (12u label ×
438/800 ≈ 6.6 px). If a cover needs the subject, derive a **label-free mini-motif**
(tooth outline, crown dome, flow chevrons) using tiers S1+S2 only — never shrink a plate.

---

## 3. Stroke system

Specimens are authored at `viewBox="0 0 800 600"`. Four weights, nothing else:

| Tier | Weight @800 | Role | Examples in specimens |
|---|---|---|---|
| **S1 Contour** | **4** | Object silhouette, plate frame, stage boxes, badge rings | tooth outline, crown shell, box borders |
| **S2 Structure** | **2.5** | Internal edges that carry meaning, layer boundaries, icon strokes | DEJ line, pulp outline, abutment grooves, Fig.03 icons |
| **Leader** | **2** | Annotation leaders, dimension lines, break ticks | all elbow leaders, dimension at x=745 |
| **S3 Fine** | **1.5** | Hatch, centreline, alignment guides, extension lines, fine icon detail | dentin hatch, axis `16 5 4 5`, guides `6 4`, Fig.03 muted icon lines |

Rules:

1. **No fifth weight.** If a mark feels too weak at S2, redraw it larger — do not bump to 3.5.
   (Legacy motifs may keep one focal exception, e.g. clock hands, labelled as focal.)
2. **Scale honestly:** effective weight = tier × (display width / 800).
   At evidence width ~800 px, S1 renders ≈4 px — comparable to today's motif
   contours (5u @600 shown at ~420 px ≈ 3.5 px). At 600 px display, S3 ≈ 1.1 px:
   fine detail must be merged away, not merely shrunk (§8 conversion).
3. **Caps/joins by shape family, not by habit:**
   - Organic forms (tooth, crown dome, gum): `round` join, `round` cap.
   - Machined/metal forms (abutment, screw, implant, stage boxes): `bevel` join, `butt` cap on straight runs.
   - Leaders/dimensions: `round` join at elbows, `butt` cap at ticks.
   Current motifs use round everywhere; bevel is the one deliberate change, so metal reads machined, not inflated.
4. **Fills are flat and opaque** (`fill-opacity` 1). Hierarchy comes from tier + value, never from opacity.
5. **No stroke on a fill's duplicate edge.** Technique used in Fig.01: draw enamel as a
   fill-only band, then draw the DEJ as a separate S2 line — one visible boundary, one weight.

### 3.1 Dash taxonomy (semantic only — 4 patterns total)

| Pattern | Meaning | Stroke | Where |
|---|---|---|---|
| `16 5 4 5` | Centreline / axis of symmetry | S3 muted | Fig.01 axis x=340, Fig.02 axis x=400 |
| `6 4` | Alignment guide (in gaps only) | S3 muted | Fig.02 between crown and abutment |
| `6 4` | Status stamp border | Leader ember | Plate header stamp |
| *(solid)* | Everything else: hidden detail is **omitted or ghosted**, never dashed-invented | — | Inset assembled stack (Fig.02) is the one ghost: dashed `5 4` S2 muted, explicitly "reference only" |

Retired: the `2 12` dotted arrow and all one-off dashes stay available **only** in the
editorial register. In technical plates a dotted line must never mean motion.

### 3.2 Arrowheads

- Filled triangle, ink (or ember when the path itself is the focal loop):
  length 9–11u, half-width 5u. Fig.03 flow arrows: `polygon (tip, ±5)`.
- Dimension lines use **45° ticks** (diagonal cuts ~14u), never arrowheads (Fig.02 right edge).
- Open chevron heads (current motifs) are editorial-only.

---

## 4. Geometry rules

1. **Plate:** 800×600. Outer mat `#EFE6D7`; frame inset 24u, S1 ink.
   Header band y 44–74; footer baseline y 560; text safe-start x 48; right text edge ≤ 752.
2. **Grid:** anchor points snap to a 5u grid. Curves between anchors are freehand Béziers,
   but every anchor is a deliberate, listed coordinate (see §7 construction notes).
3. **Symmetry by construction:** bilateral parts are drawn once and mirrored by formula
   (`x' = 2·axis − x`), never eyeballed twice. Fig.01: axis 340 (roots/canals mirror at `680−x`).
   Fig.02: axis 400 = plate centre. Fig.03: module pitch 122 (box 108 + gap 14), centres listed in file.
4. **One axis per plate**, drawn **behind** fills so it disappears inside solid parts and
   reappears in gaps — the reader sees where alignment matters and where it doesn't.
5. **Exploded views:** parts stay on-axis; gaps are exaggerated and stated in the footer.
   Alignment guides appear only where the gap ≥ 24u (shorter gaps get no guide — a 8u dash stub reads as noise; learned on Fig.02 first pass).
6. **Crop/context:** truncated context (gum band, Fig.01) ends with a straight cut + short
   diagonal break tick, extends behind the subject, and is labelled "context only".
   Context is never drawn as a complete anatomical structure.
7. **Radii:** organic corners r ≈ 12–20u at this scale; machined corners r 0–4u (bevel join).
   No mixed radius on the same part family within a plate.
8. **Rotation:** technical groups 0°. The only rotated element permitted is a vertical
   dimension label (−90°, Fig.02) — text rotation, never object rotation.
9. **Draw order (fixed):** mat → frame → centreline/guides → context fills → part fills →
   hatch → S1 contours → S2 internal lines → leaders → dots/badges → labels → header/footer.
   Violating this once hid Fig.02's implant label behind the inset panel (found in render QA, §9);
   filled panels must be drawn before labels **or** their zone must be kept label-free.

---

## 5. Palette (fixed hexes for standalone plates)

Renderer motifs use `currentColor`/`var(--acc)`; standalone plates resolve everything to hex
so they survive copy-paste, print, and export. On inline integration, map back (§8).

| Token | Hex | Source in current system | Role in plates |
|---|---|---|---|
| INK | `#1A1713` | Zine `--paper-fg`/`--zfg` (legacy base ink `#10151A` folds into this) | S1/S2 strokes, titles, badge fills |
| PAPER | `#FBF5EA` | Zine `--card`/`--paper` | Plate ground, badge numerals |
| PAPER-DEEP | `#EFE6D7` | Zine `--panel` | Outer mat, inset panel fill |
| MUTED | `#6B6254` | Zine `--zmuted` | Secondary text, centreline, guides, extension lines |
| GUIDE | `#B7A98F` | Derived (darkened tape `#D9C79E` family) | Legend rule only (Fig.01) |
| EMBER (Vol.1 focal) | `#E4491F` | Volume 1 `--acc` (text `#A62B0C`) | Single focal job per plate: stamp, letter badges, loop |
| TEAL (Vol.2 focal) | `#0E6B63` | Volume 2 `--acc` (on-dark `#2FA89B`, text `#0B4F48`) | Swap-in focal when episode is Vol.2 |
| OCHRE (Vol.3 focal) | `#C8891B` | Volume 3 `--acc` (text `#7A4D0B`) | Swap-in focal when episode is Vol.3 |
| ENAMEL | `#F7F0E4` | Plate tint of PAPER (near shade-tab A1 `#F3E6CF`) | Fig.01 enamel band; Fig.03 box fill |
| DENTIN | `#E7C796` | `shades` motif A3 tab, exact | Fig.01 dentin fill |
| DENTIN-HATCH | `#C7A06B` | Derived between A3 `#E7C796` and B1 `#D9B27E` | Fig.01 hatch lines only |
| PULP | `#DE8B6B` | Derived soft ember tint | Fig.01 pulp chamber/canals |
| GUM (context) | `#D3A28E` | Derived muted rose-tan | Fig.01 cropped band, context only |
| CERAMIC | `#F2EDE3` | Derived near-white grey | Fig.02 crown shell |
| TITANIUM | `#B9C4C2` | Derived grey-teal | Fig.02 abutment/implant bodies, screw shaft |
| METAL-DARK | `#778A87` | Derived | Fig.02 screw head |
| CHANNEL | `#5F716E` | Derived darkest metal | Fig.02 screw-access channel (a hole reads dark) |

Rules:

- **Focal colour = volume accent, resolved to hex, exactly one job per plate.**
  Fig.01 focal job: the CONCEPTUAL stamp (labels stay ink). Fig.02: stamp + letter badges A/B.
  Fig.03: stamp + letter badges + QC loop + check — one semantic family ("attention/gate"), not decoration.
  If everything is ember, nothing is.
- **Retire rust `#B43A1A`** (legacy warning ink): it differs from Vol.1 ember by a shade and splits
  the warning role. Warnings in plates = ember + words ("QC FAIL"), never colour alone.
- **No gradients, no shadows, no texture** inside plates. The zine hard-shadow is a layout device
  (CSS), not an SVG device.
- **Grayscale safety:** meaning is never carried by fill alone — every fill region also has a
  contour, a hatch, or a label. Fill luminance ordering (light→dark: ceramic/enamel → dentin →
  titanium → pulp/gum → metal-dark/channel) stays distinguishable in mono print.
- **Dark slides:** technical plates are light-ground only (they live on paper evidence sheets).
  Never place a plate on the dark/cost/close themes by inverting hexes ad hoc; if a future
  dark variant is commissioned, it needs its own spec revision.

---

## 6. Annotation style

### 6.1 Plate furniture (all plates)

- **FIG badge:** ink rect 92×30 at (48,44), paper text 15px/800.
- **Title:** 21px/800 ink, after the badge. **Stamp:** dashed ember rect (600,44,152×30),
  one-word status (CONCEPTUAL / SCHEMATIC) 12px/800, letter-spacing 1.
  *Lesson recorded:* the first pass stamped "CONCEPTUAL — NOT TO SCALE" and overflowed its box in both render and bbox QA; the disclaimer belongs in the footer, the stamp carries one word.
- **Footer:** left = disclaimer sentence (≤ ~72 chars at 12px), right = `MORVARIZ VECTOR PLATE · FIG. 0X`.
  Both footers collided in pass 1; measure text width before placing (§6.3).

### 6.2 Badges, leaders, dimensions

- **Number badges = identity/sequence:** ink-solid circle r14, paper numeral 16px/800.
  Used for layers (Fig.01) and components (Fig.02); Fig.03 stage numbers are the same device (r15).
- **Letter badges = editorial notes:** paper fill, ember S2 ring, ember letter 13px/800.
  A/B on Fig.02 (interface, channel), A/B/C/D on Fig.03 (gates). Numbers and letters never mix jobs in one plate.
- **Leaders:** filled dot r3.5 ink **on** the target → stroke-2 **Manhattan elbow** (H–V–H)
  through clear space → badge. No diagonal leaders, no curved leaders, no leader crosses
  more than one contour. Elbow x-positions are staggered per leader so verticals never overlap.
- **Labels:** title 17px/800 ink (letter-spacing .5) + sub 12px muted, 18u line pitch.
  Two-line titles are mandatory once a title would cross the dimension line or frame
  (Fig.02 `ABUTMENT / SCREW`, `IMPLANT / FIXTURE` — learned by collision in pass 1).
- **Dimensions:** extension lines S3 muted → dimension line Leader ink → 45° ticks → optional
  −90° label 19u from the line. Always suffixed "schematic" when the extent is not a real measurement.
- **Insets:** filled PAPER-DEEP panel, S2 ink border, 10px panel title, contents dashed-muted
  ghost with **no numbers/labels inside** (Fig.02 assembled stack). An inset is reference, not a second figure.

### 6.3 Text measurement (do the arithmetic before drawing)

Approximate Arial/Manrope widths at these sizes: bold caps ≈ 0.62 × font-size per char,
regular ≈ 0.50 × font-size per char (add letter-spacing × chars). Budget every label
against its zone (frame edge 776, dimension line 745, badge edge) **on paper first**.
Three pass-1 defects (stamp overflow, covered implant label, footer collision) were all
this failure; all were caught by rendering, none by reading the SVG source.

### 6.4 Type in specimens vs. localisation

- Specimens set Latin technical terms in `Manrope, Arial, Helvetica, sans-serif`
  (presentation attributes, no external font refs) so files are self-contained everywhere.
- Persian localisation = **swap text nodes only**; geometry, badges, leaders unchanged.
  Font for fa/ar/de variants is the typography system's decision (Agent 03) — do not
  bake a Persian font path into these files. Badge numerals: keep Latin digits in the
  technical register for now (consistent with `FIG. 01`, dimensions, and codes like A1/LOT
  already in the motifs); flag for Agent 03/17 if a Persian-digit badge variant is wanted.
- SVG `<text>` is real text (selectable, translatable, screen-reader via `<title>/<desc>`);
  never outline label text to paths.

---

## 7. Specimen construction notes

### FIG. 01 — `01-tooth-cross-section-conceptual.svg`
Axis x=340 (mirrors at `680−x`). Silhouette: crown y124–322, two roots to y~470,
furcation notch at (340,352). Enamel = fill-only band (outer crown contour to neck y322)
+ separate DEJ S2 line inset ~17–18u. Dentin = silhouette fill `#E7C796` + hatch overlay
(pattern 10u, 45°, `#C7A06B` 1.5) under the enamel. Pulp = chamber (305–375, y188–268) +
tapered canal ribbons mirroring to root tips. Gum = cropped band x92–540, y292–338, **behind**
the tooth, break ticks at both cuts, labelled context-only. Badges 1–3 right (y205/285/380),
badge 4 left (150,245).
**Simplifications (stated in footer):** single molar-like form, layer spacing exaggerated,
canal taper schematic. **Deliberately omitted:** cementum, ligament, bone, nerves/vessels —
adding them would make clinical claims this plate must not make (Agent 05 to review wording).
Labelled **CONCEPTUAL** in the stamp. This is an educational shape, not anatomy.

### FIG. 02 — `02-crown-abutment-exploded.svg`
Axis x=400. Stack on-axis: crown y98–198 (concave underside + inner cavity line),
abutment y238–328 (stepped frustum, top channel trapezoid, 2 groove lines),
screw y352–420 (head + tapered shaft, diagonal thread ticks), implant y442–522
(collar + tapered body, 3 chevron thread hints). Guide dashes only in the 40u crown gap.
Dimension at x=745 from y98 to y532 (exploded extent, ticks, rotated label).
Inset (48,382,176×148): dashed assembled ghost. Badges 1–4: crown/abutment left-right
balanced, screw + implant stacked right after pass-1 collisions.
**Simplifications:** generic profiles only — no brand geometry, no mating tolerances,
thread/channel forms are schematic. Footer: "not manufacturing dims."

### FIG. 03 — `03-production-flow.svg`
Pitch 122: boxes 108×134 at y168–302, centres x 124/246/368/490/612; DISPATCH pill
(684,214,68×42) after an arrow. Stage icons (S2, ≤48u): clipboard, scan arch + brackets,
crown + pencil, machine housing, circled check (ember = focal). Number badges r15 ink on
top border; letter badges A/B/C ember-outline on top-left corners; D interrupts the QC loop
line itself. Loop: (612,302)→(612,395)→(368,318) with filled ember arrowhead into Design.
Sequence axis y430 with centre ticks at every stage incl. dispatch; notes grid A–D below.
**Simplifications:** generic stage verbs only; axis states "ORDER ONLY · NOT TIME · NOT TO SCALE";
no durations, capacities, or software features are claimed or implied.

---

## 8. Integration into the current renderer (for the main agent)

Specimens are standalone (fixed hexes, `viewBox 800×600`, attributes not classes, one
`<pattern id="hatch-dentin-01">`). To inline into `compose-case-room.cjs`-style HTML:

1. **Colour remap (optional, for theme harmony):** INK→`currentColor`, PAPER→`var(--bg)`/
   `var(--paper)`, focal hex→`var(--acc)`, MUTED→`var(--muted)`. Keep all other hexes fixed —
   material fills must not change with episode volume.
2. **Scale conversion if placed in a 600-wide motif viewBox:** multiply all stroke widths by
   0.75 (S1 4→3, S2 2.5→1.9, Leader 2→1.5, S3 1.5→1.1) **and delete S3 detail** (hatch spacing
   10→7.5 minimum, guides removed). Below ~600px display width, prefer the label-free mini-motif route (§2).
3. **IDs:** rename pattern IDs per inline instance (`hatch-dentin-01` → unique per slide) or
   collisions will silently re-target the first definition.
4. **Placement:** evidence sheet visual zone (~872px wide sheet, plate scales ≈1:1) is the
   primary home; bench card inner ~780px is acceptable. Never `.cover-art`.
5. **Filter:** do **not** run technical plates through `svgWrap`'s rough filter. If a plate
   must sit inside a rough-filtered sibling group, exempt it explicitly.
6. **Localisation:** swap `<text>` contents per §6.4; keep `<title>/<desc>` in sync per language.

### 8.1 Per-motif migration map (editorial set)

Verdict key: **Keep** = editorial use unchanged · **Adjust** = keep motif, normalise to tiers
at 600-scale (S1≈3.5–4 display-equivalent… renderer conversion per §8.2) ·
**Technical-retire** = never use as explanation; replace with a FIG plate where relevant.

| Motif | Verdict | Notes |
|---|---|---|
| `version` | Keep | Papers/versions metaphor; dotted arrow is editorial-register legal. |
| `arch` | **Technical-retire** | Circle-teeth are not anatomy. Cover use only, never beside anatomy claims; FIG.01 replaces it for teaching. |
| `clock` / `shift` | Adjust | Hands 9/7 are the focal exception; ticks 6/3 → S1/S2. Time-rings fine (data-free). |
| `shades` | Keep (+palette) | Fill system adopted in §5. Highlight width 7 → S1. Rotated fan is editorial-legal. |
| `release` | Adjust | Gauge ring 24 → max 6 data-viz weight with opaque track (use MUTED at full opacity, not .22 opacity). `!` triangle keep. |
| `parcel` | Adjust | Tape 14 → S1. Isometric box cues are clear; keep. |
| `ledger` | Keep | Receipt/tally forms read well at tier weights. |
| `shelf` | Adjust | Dashed reserve box `10 9` → editorial only; fine as-is on covers. |
| `machine` | Adjust | Slash 11 → S1. Machine+crown idea is the seed of Fig.03 stage-4 icon. |
| `tag` | Keep | Price-tag metaphor strong; swoosh 7 → S2. |
| `loop` | Keep | Circular-arrow reads instantly; Fig.03 loop borrows its logic at Leader weight. |
| `tally` | Keep | Tally marks are data-honest (countable). |
| `notes` | Keep | Document stack; tilt is collage-legal. |
| `phone` | Keep | Ear/`؟` motif; question badge idea aligns with letter-badge system. |
| `sign` | Adjust | Signature squiggle 8 → S2; pencil 22° tilt editorial-legal. |
| `filephone` | Keep | File+phone pairing clear. |
| `record` | Keep | Dossier-with-dots; dotted path becomes legal only here (editorial). |
| evidence `scan` | **Technical-retire → FIG.01/02** | Mini arch repeats circle-arch problem at small size; dashes `3 7` undefined. Replace in evidence visuals. |
| evidence `gauge` | Adjust | Keep pattern (ring + warning triangle) but S-weights per `release` row; rust `#B43A1A` → ember. |

---

## 9. Do / Don't checklist (distilled from the current motifs)

**Do**
- Draw structure in one ink, reserve one accent for one meaning (§5).
- Let fills be flat, few, and systematic (`shades` is the model).
- Use counted marks for counted things (`tally`, shade tabs A1–B2).
- Keep round caps/joins for organic drawing; keep dot-grids and dotted arrows — in the editorial register.
- Put a small label in the art when a thing needs a name (`LOT`, `۷/۸`) — then formalise it (§6).

**Don't**
- Don't let stroke weight wander (13 values today). Four tiers, §3.
- Don't encode hierarchy in opacity; use tier + muted ink at full opacity.
- Don't give a dash pattern a new meaning per motif; four patterns total, §3.1.
- Don't apply the rough filter to anything with a dimension, a dot target, or a symmetry claim.
- Don't rotate a diagram; don't mirror by eye; don't shrink a labelled plate to cover size.
- Don't draw anatomy from symbols (circle teeth) or product geometry from memory (brand profiles).
- Don't place labels before measuring them, and never draw a filled panel over live labels (§4.9, §6.3).
- Don't use colour alone for warnings or states — ember **plus words**, always.

---

## 10. QA performed on the specimens

- XML well-formedness: parsed OK (DOMParser `image/svg+xml`) for all 3 files.
- Rendered in headless Chrome at 800×600 and inspected visually; defects fixed in passes:
  stamp text overflowing its dashed box (all plates) → one-word stamp; Fig.01 gum label
  crossing the crown and dentin sub crossing the gum band; Fig.02 implant label hidden
  behind the inset panel (draw-order bug, label moved right); Fig.02 screw/B titles
  colliding with the rotated dimension text (stacked/shortened); Fig.03 `FABRICATION`
  overflowing its 108u box (13px tier for long titles); footer text collisions (all plates);
  guide stubs in <24u gaps removed.
- Text-bbox overflow scan per file (the one remaining flag is the rotated dimension label's
  pre-transform bbox — a false positive confirmed visually).
- Weight/dash audit across all plates against §3/§3.1: removed Fig.03's rogue 3.5 check
  stroke and `4 3` scan-arch dash; final inventory is exactly tiers {4, 2.5, 2, 1.5} and
  patterns {`16 5 4 5`, `6 4`, inset ghost `5 4`}, and every hex in the specimens appears in §5.
- Not verified here (owners elsewhere): Persian/Arabic/German string lengths in badges
  (Agents 03/04/12/13/14), dental wording accuracy (Agent 05), contrast certification (Agent 17),
  print proof (Agent 16). Specimen Latin strings are the measurand for those checks.
