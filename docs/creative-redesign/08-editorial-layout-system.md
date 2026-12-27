# 08 — Editorial Layout System v2 (Agent 10/20, Editorial Designer)

Status: **specification for the main agent's v2 renderer.** No renderer, data or
image file is changed by this document. Class names, data fields and QA gates
below are written to be implemented as-is.

Inputs read (full): `docs/creative-redesign/EXECUTION-PLAN.md`;
`Morvariz-Content-Studio/00-Brand-System/templates/compose-case-room.cjs`
(canvas, `frame()`, all 10 scene functions, `evidenceVisual()`, `motif{}`,
overflow check) and `case-room-zine-style.cjs` (zine override layer);
all 18 audits `Morvariz-Content-Studio/05-Audits/case-room-redesign/ep-*.md`,
with their Top-5 lists extracted and cross-counted (§0.2).

Series context inherited, not redesigned here: 1080×1350 (4:5), 10-slide
forensic dossier per episode, Persian-first RTL, Estedad/Shabnam display+body
(zine layer; Lalezar only for poster/ghost words), newsprint/paper/accent/ink
grounds, 3 volume accents resolved by `VOLUMES[]` in the renderer
(episode `accent` in data is dead config — audits ep-01 §1, ep-09 blockers),
synthetic-demo disclaimer on every slide. Typography choices belong to
Agent 03, colour tokens to Agent 02; this document only fixes **where things
go, how much room each gets, and what may never shrink below the floor**.

---

## 0. Diagnosis: what v1 does, and what the 18 audits actually repeat

### 0.1 v1 anatomy (one skeleton, words swapped)

- `frame()` (`compose-case-room.cjs:579-589`): identical masthead rail +
  identical bottom rail on all 10 slides of all 18 episodes; variant is only
  the ground class. `Z_CLASS` rhythm is frozen for every episode:
  `paper, scene(accent), paper, paper, paper, cost(ink), paper, paper,
  bench(accent), close(ink)` (`:576-577`).
- Every scene function is a single fixed composition: cover = title+hook over
  art/fact bottom row; scene = giant time + clock + lead + 3 dialogue strips;
  evidence = one rotated sheet 884px wide centred in a wrap; compare = mirrored
  duo `1fr 72px 1fr`; root = statement over a bottom-pinned 4-node row; cost =
  giant word over lead/impacts; rule = statement over a 2×2 equal grid;
  ledger = 5-column table; bench = one rotated card 884px centred; closing =
  quote over CTA over next/brand row.
- Vertical distribution is by `margin-top:auto` / `justify-content:
  space-between` in scene after scene (`zine-style:229-232` is lifted into a
  global rule). Content pins to the top rail and the bottom rail; the belly
  between them is empty.

### 0.2 Top-5 frequency across the 18 audits (counted from each Top-5 list)

| # | Recurring Top-5 defect | Episodes (of 18) | Structural cause in v1 |
|---|---|---|---|
| 1 | Sub-floor type (15–21px) and accent-as-text contrast failures | 16 | No floor in CSS; `--acc` used as small text on every ground (vermilion ≈3.4:1, teal-on-ink ≈2.8:1, ochre-on-paper ≈2.1:1) |
| 2 | Dead-centre void from `margin-top:auto` pinning | 15 | Global `space-between` + `margin-top:auto` (`zine-style:229-232`) |
| 3 | Compare slide highlights the *good* column pink/red | 13 | `.bad` loop bound to DOM column, which RTL mirrors (`compose:752` vs `:758`; zine `:133-134`) |
| 4 | Orphaned single-word last lines in display text | ~13 | Titles wrap by `max-width` only; no manual-break data field |
| 5 | Clipped cover stamp/caption and cropped ghost words | 12 | Negative `bottom` offsets, `overflow:hidden`, and cover/close explicitly exempted from the overflow check (`compose:905`) |
| 6 | Thesis sentence repeated verbatim on slides 4, 5 and 7 | 8 (Top-5) | Verdict/statement slots are styled identically, so copy repeats to fill them |
| 7 | Lying decorative clock (hands ≠ printed time) | 11 (Top-5 in 6) | Scene clock rotations hardcoded 118°/205° (`compose:119-120`) instead of using `parseSceneTime()` (`:312-316`), which only the motif uses |
| 8 | Bench card arrives pre-ticked / fake barcode filler | 6 | Hardcoded first-box tick + decorative barcode in zine CSS |
| 9 | Floating tape/notes that touch nothing | 7 | Tape positioned in the wrap, not on the sheet; notes `right:-22px` disconnected |
| 10 | Evidence slide with `visual:'none'` shows no evidence | 4+ | `evidenceVisual()` returns `''`; the sheet then contains only rows |

Design response, in one sentence: **v2 keeps the 10 beats and the zine
surface, but each beat gets 3–5 named compositional variants chosen per
episode (§6–§7), vertical space is distributed by fixed rhythm instead of
`margin-top:auto` (§1.3), compare semantics come from data not DOM order
(§6.4), and every text element has a hard floor (§2).**

---

## 1. Canvas, safe margins, grid, baseline rhythm

### 1.1 Canvas and safe area

Canvas is fixed: **1080 × 1350**. All measurements below are canvas px.

```
+----------------------------------------------------------+  y=0 trim
|  bleed-only zone: background colour / halftone may touch |
|  +------------------- SAFE CONTENT BOX ----------------+ |
|  | rail-top (40px)                                     | |
|  |                                                     | |
|  | content region                                      | |  <- nothing
|  | (variants compose inside this box)                  | |     essential
|  |                                                     | |     may cross
|  | rail-bottom / folio (variant-dependent, §5)         | |
|  +-----------------------------------------------------+ |
+----------------------------------------------------------+
  |<-48-><------------- 984 content width -------------><-48->|
```

Tokens (implement exactly):

| Token | Value | Meaning |
|---|---|---|
| `--pad-x` | 48px | Side inset of the safe box. (v1 zine used 40px; 48 buys back the stamp-clip failures.) |
| `--pad-top` | 28px | Top inset above rail-top |
| `--pad-bottom` | 20px | Bottom inset below folio |
| `--rail-top-h` | 40px | Masthead row height |
| `--content-w` | 984px | 1080 − 2×48. All grids below divide this width. |
| `--gutter` | 24px | Column gutter everywhere |
| `--critical-inset` | 24px | Minimum distance from any rail/rule/edge to a stamp, caption, note, ghost glyph box, tape tip |

Rules:

1. **Bleed is background-only.** Grounds, halftone fields and accent bands may
   bleed to trim. No glyph, diagram subject, stamp, tape or fact row may enter
   the 48px side zones or cross a rail. Ghost words (§4.3) are glyphs: either
   fully inside with ≥24px inset, or deleted.
2. **No negative offsets.** `bottom:-14px`-style positioning (the cover-stamp
   clips in ep-01/02/05/06/11/14/16/17/18) is banned in v2 CSS. Stamps sit
   *inside* their parent sheet/card (static flow or `bottom:10px` minimum).
3. **The overflow exemption is removed.** v1 exempted cover/closing from the
   content-overflow warning (`compose:905`, `decorativePage`). v2 checks every
   slide: slide box, content box, and the bounding boxes of `.stamp`,
   `.ev-note`, `.ghost`, `.tape` must lie within the safe box (§7.3).

### 1.2 Column / grid options

One 6-column mental grid over `--content-w` (984px, 24px gutters ⇒ column
≈144px). Implemented as fractions, so per-variant templates are:

| Grid class | Template | Use |
|---|---|---|
| `.g-single` | `1fr` (max text measure 880px, start-aligned) | rule poster, closing quote, cost lead |
| `.g-duo` | `1fr 1fr` | compare CM-A, bench BN-B items |
| `.g-split-63` | `63fr 37fr` (start column wider; in RTL the start column is at the right) | COV-D, SC-D, EV-C |
| `.g-split-37` | `37fr 63fr` | EV-C/CM-D where the visual column leads |
| `.g-trio` | `1fr 1fr 1fr` with unequal option `1.15fr 1fr .85fr` | RL-A points, CL-B recap |
| `.g-duo-spine` | `1fr 72px 1fr` | compare CM-A only (the ≠ spine) |
| `.g-ledger` | `110px 26px 140px 1fr 96px` (time, dot, who, text, pill) | LG-A (v1 grid, kept) |
| `.g-band` | single column, full-bleed band rows | COV-E timeline, EV-B header, CL-D next-card |

RTL reminder for the implementer: CSS grid column 1 renders at the **right**
in RTL. Any "first/left/right column" logic in v2 must be expressed as
**start/end** (`badSide`, §6.4), never as DOM index — that is the exact bug
behind defect #3 above.

Max measures (Persian readability at 1080): body text 880px, statement text
920px, bench/card text 800px. Never centre long Persian body copy; start-align
everything except the poster variants (CT-A, CL-A, RL-D), which centre or
start-align by variant definition, not by accident.

### 1.3 Baseline rhythm and vertical distribution (the anti-void system)

Persian line-heights (1.6–1.85 for Shabnam body) do not lock to a strict
pixel baseline without clipping ascenders/descenders, so v2 uses a
**spacing rhythm**, not a baseline grid:

| Token | Value | Use |
|---|---|---|
| `--sp-1` | 12px | inside-component gaps (label→value, dot rows) |
| `--sp-2` | 24px | kicker→heading, block→block minimum |
| `--sp-3` | 36px | section gaps inside a slide |
| `--sp-4` | 48px | major block gaps (heading→diagram, diagram→verdict) |
| `--sp-6` | 72px | poster breathing room (CT-A/CL-A only) |

Distribution rules (these replace every `margin-top:auto`):

1. **Flow from the top.** Blocks stack from the content-box top with
   `--sp-2/3/4` gaps. The folio sits at the bottom; leftover space falls
   *below the last block*, as ground field — never as a hole between two
   pinned blocks.
2. **Ink-coverage budget.** A text/diagram slide must reach **≥65% ink
   coverage** (elements + their cards occupy ≥65% of the content height).
   A single contiguous void may not exceed **264px** (22% of 1350) on
   non-poster slides. Poster variants (CT-A, RL-D, CL-A) may exceed this only
   if their three anchors (top statement / mid field / bottom note) are
   placed with fixed `--sp-6` rhythm and the field colour itself carries a
   halftone/ghost element defined by the variant.
3. **Grow, don't pin.** When a slide is short, grow in this order: type size
   within its variant range → diagram height → card padding → `--sp-3/4`
   gaps. `margin-top:auto` and `justify-content:space-between` on `.content`
   are deleted in v2. Bottom-anchored elements (H4 verdicts, CL next-cards)
   use fixed gaps from the preceding block, so a short slide simply ends
   earlier and the ground shows below the folio — visually calm, not broken.
4. **Cards hug content.** Compare columns, bench cards and evidence sheets
   size to their rows (`flex:none`), never `flex:1` stretch. v1's 60%-empty
   stretched columns (ep-02 s4, ep-17 s4) become impossible.

### 1.4 Heading placement variants (H-codes)

Every slide's heading (kicker + optional statement) uses exactly one:

| Code | Placement | Typical beats |
|---|---|---|
| `.h-top-start` | Kicker + heading at top-start (right in RTL) — the default | scene, root, rule points |
| `.h-band` | Heading inside a full-width accent/paper band; band is the slide's top block | EV-B, COV-C caption band, LG-D header |
| `.h-rail` | Heading block in the narrow start column; content flows in the wider end column | EV-C, SC-D, RT-B |
| `.h-bottom` | Statement/verdict anchored under the diagram (fixed gap), not pinned | RT-A verdict, CM-A verdict strip |
| `.h-overlay` | Heading as caption over/under a hero diagram (diagram first) | EV-E, COV-C |
| `.h-poster` | Centred/oversized statement as the slide itself | CT-A, RL-D, CL-A |

Rule: heading placement is **bound to the variant** (§5 lists H per variant) —
the implementer must not override a variant's H to the default top-start.
Rotation across slates follows from the variant matrix (§6); two adjacent
*episodes* must never share the visible tuple (§6.1, §7.3 gate 4). Within one
carousel, at most two consecutive slides may share an H-code, and poster
headings (`h-poster`) may not appear on consecutive slides unless the second
is the closing quote (CT-A→RL-D in ep-09 is the one deliberate exception:
the cost poster word and the rule poster are the episode's thesis pair).

---

## 2. Accessibility floors at the 1080 canvas

Instagram serves the 1080px-wide canvas at roughly 360–390px, i.e. a scale of
≈0.36. A 24px canvas glyph is ≈8.6px on the phone; 16px is ≈5.8px — the dicey
17–20px inventory in every audit. Floors are therefore set on the canvas:

### 2.1 Minimum type sizes (hard floors, Persian)

| Tier | Floor (canvas px) | Applies to |
|---|---|---|
| Display statement | ≥48px (poster words exempt, they are larger) | `.root-statement`, `.rule-statement`, `.mv-statement`, close quote |
| Heading / card title | ≥38px | evidence title, compare column `h3`, bench title |
| Lead paragraph | ≥30px | scene lead, cost lead, compare note, ledger footer |
| Body / rows | ≥27px | ev rows, cmp rows, node subs, rule descriptions, ledger text |
| Save-critical (bench items, rule "keep this" line) | ≥28px | bench items, RL foot line |
| Labels (kickers, row keys, timestamps, node/point numbers, speaker labels) | ≥24px, bold | all kicker/label classes |
| Diagram captions, pill tags | ≥24px | art caption, ledger pills, compare tags |
| Folio (rail-bottom incl. disclaimer, case-tag) | ≥22px | the repetitive furniture — allowed below 24 **only** because it repeats identically and is never the sole carrier of a message; the disclaimer («دادهٔ نمایشی · سناریوی ساختگی») must additionally meet contrast §2.2 |
| Latin codes (`CR-001`, `EX-01`, `A1/A2`) | ≥20px bold, isolated `dir=ltr` | codes only; never Persian words at this size |

Absolute rules:

- **No Persian text below 22px anywhere in v2.** If content cannot fit at the
  floor, the variant must change (stack, §6) or copy must shorten — never
  shrink. v2 ships with a grep gate: no `font-size` under 22px except the
  Latin-code class at 20px (§7.3).
- **Numerals ≤40px are set in Shabnam Bold, never Lalezar** (ep-08: «رزرو»
  disintegrates in Lalezar below display sizes; ep-17: Lalezar Persian
  numerals collapse to specks; ep-02: «۰۰۲» padding reads as dust).
  Zero-padded folios show «پروندهٔ ۲», not «۰۰۲», below 30px.
- **Colour is never the only signal.** Good/bad compare columns also carry a
  text tag and ✓/✕; the hot shade A2 is ring + raised + labelled; broken node
  is fill + ✕ connector + label. (ep-04 shade visibility, ep-02 s4.)
- **Orphan control is layout, not taste.** Every display string carries an
  optional manual break (§8.1 `titleLines`). Renderer joins with `<br>` and
  `text-wrap:balance`. QA heuristic: last line must contain ≥2 words or ≥35%
  of the widest line's width, unless the data explicitly flags a deliberate
  punch-word (`punch:true`, e.g. ep-01 s10 «نیست.» is the only defensible
  historical case — and even there the audit preferred a balanced break).

### 2.2 Colour-as-text tokens (per volume; fills ≠ text)

The single most repeated contrast defect is using the volume accent *fill* as
small text. v2 separates three tokens; these values already exist in
`VOLUMES[]` (`compose:878-882`) and are confirmed by the audits' computed
ratios — QA (Agent 15/17) must re-verify ≥4.5:1 for ≤30px text and ≥3:1 for
≥48px display before ship:

| Volume | `--acc-fill` (fills, ≥48px display only) | `--acc-text` (text ≤30px on paper) | `--acc-on-dark` (text on ink `--zbg:#171512`) | Ink-on-fill pairing |
|---|---|---|---|---|
| Vol 1 vermilion | `#E4491F` | `#A62B0C` | `#E4491F` (display ≥48px only; small text on ink uses cream) | ink `#1A1713` on fill (≈4.6:1) preferred over cream (3.6:1) for anything ≤30px |
| Vol 2 teal | `#0E6B63` | `#0B4F48` | `#2FA89B` — if QA computes <4.5:1 at the used size, bump token to `#35B3A5` (ep-10 proposal) | cream on fill for ≥24px bold only |
| Vol 3 ochre | `#C8891B` | `#7A4D0B` | `#C8891B` (≈6:1 on ink, passes) | ink `#1B1712` on ochre fill (≈6:1) — ochre is a fill-behind-ink colour, never text on paper (2.1:1) |

Rules: `--acc-fill` may be text only at ≥48px. Everything smaller that needs
accent colour uses `--acc-text` (light grounds) or `--acc-on-dark` (ink
ground). Cream-on-vermilion text is restricted to ≥30px bold (hook bars,
badges); below that use ink-on-fill. The legacy hardcoded `#B43A1A`/`#F7D3C4`
pink may remain **only** as the semantic "bad" wash token in CM-A/CM-D,
bound by `badSide` data (§6.4) — never leaked into ochre episodes as a stray
step colour (ep-18 s3 red leak).

Grain: newsprint noise sits **below** text (`z-index` under `.content`),
opacity ≤0.08 on paper grounds. v1's multiply-over-glyphs at .16 freckled
every small label (ep-02 §1.4). On ink grounds use screen blend ≤0.13 as now.

Digits: Persian digits in Persian sentences (times, counts); Latin only in
isolated codes. Page numbers are wrapped `dir="ltr"` with `unicode-bidi:
isolate` so «۰۱ / ۱۰» always reads page/total visually (§5).

---

## 3. Image / diagram / text ratio rules

Every slide declares its ratio; the variant defines it, the episode data only
fills it. Ratios are of the **content region** (inside rails).

| Ratio class | Text : visual | When required |
|---|---|---|
| `r-text` | ≥85 : ≤15 | rule, closing, cost-ledger slides — the words are the exhibit |
| `r-balanced` | 55–65 : 35–45 | scene, root chain, ledger |
| `r-diagram` | 35–45 : 55–65 | evidence macro, cover object |
| `r-poster` | statement-field : field | cost poster, rule poster — one word/statement dominates, field is ground |

Hard rules:

1. A diagram-led slide's diagram subject must be **≥480px wide and ≥280px
   tall** at canvas (ev-visual mini-scan/shades/gauge in v1 were ~120px tall —
   invisible at thumbnail, ep-17 s1). If the honest diagram is smaller, the
   slide is `r-balanced`, not `r-diagram`.
2. **Every diagram gets a caption or in-diagram label at ≥24px** adjacent to
   it (≤24px gap), stating what to look at — the ep-02 scan sub-line carried
   the slide's only instruction at 19px; in v2 that instruction is a caption
   at floor size, or the diagram fails the deletion test and is cut.
3. **No evidence slide without an artifact.** `visual:'none'` is abolished as
   a data value. v2 `evidenceVisual` dispatcher accepts
   `scan|shades|gauge|order|shipping|invoice|stock|steps|chat|chatrows|quote|diagram`
   where `diagram` renders the episode's motif diagram (the ep-01/03/11
   `none` cases become chat-flow or motif-diagram slides, §7). A sheet that
   contains only rows is a ledger slide, not an evidence slide.
4. Motif diagrams (`motif{}` in v1) are **subject matter, not decoration**:
   on covers they occupy their variant's visual zone (§5.1); inside evidence
   they are the artifact. A motif that cannot be recognised at 240px wide
   thumbnail must be redrawn larger/simpler (ep-02 arch corner, ep-14 phone
   blob) — layout cannot save an unreadable drawing.

### 3.1 Diagram positioning codes (P-codes)

| Code | Position | Rule |
|---|---|---|
| `.p-top-band` | Full-width band under heading | band height ≥300px; caption inside band bottom |
| `.p-center-hero` | Centred, dominant | subject ≥55% of content width; tape/notes touch it |
| `.p-bottom-band` | Band above folio, heading+rows above | for step-lines (shipping/steps) |
| `.p-start-side` | In the start column (right, RTL) | column ≥37% width; text column wraps beside it |
| `.p-end-side` | In the end column (left, RTL) | mirror of above |
| `.p-inline-sheet` | Inside the evidence sheet, between header and rows | the v1 default, kept for EV-A only |

Attachment rules (fix defect #9): tape must overlap its sheet/card edge by
≥50% of tape length and sit at the sheet's top corners (`top:-16px` relative
to the sheet, as in v1 evidenceSlide — but never positioned in the wrap).
Sticky notes must either touch the sheet edge or carry a 24px leader line;
floating notes in empty ground are deleted. Rotations: commit ≥2° with
contact, or 0°. Sub-degree tilts (±0.5–1.3°) read as misalignment at phone
size (ep-17 §3) — v2 removes the `nth-child(even/odd)` ±1° recipes.

### 3.2 Ghost words

Default in v2: **deleted.** A ghost (giant outline word behind content) may
appear only in poster variants (CT-A word echo, CL-A) and must pass: fully
inside the safe box (≥24px inset), behind content (`z-index` under cards),
and carrying meaning (the slide's one word). Cropped Latin ghosts
(`RECORD`, `CASE ROOM`, `V1/V2`) are banned — they were filler in 12+ audits
and the deletion test removed nothing when they were cut.

---

## 4. Footer / page-number variants (F-codes)

The folio is furniture, but audits repeatedly found the **compliance label**
(«دادهٔ نمایشی · سناریوی ساختگی») to be the least legible text on the slide
(16px muted). In v2 the disclaimer is part of the folio contract at ≥22px
with §2.2 contrast on every F-code. Page number: `<span dir="ltr">۰۱ / ۱۰</span>`
always (fixes the bidi-flipped «۱۰ / ۱» ambiguity, ep-01 §3.3).

| Code | Layout | Use |
|---|---|---|
| `.f1-folio` | `[pg]  ·  disclaimer (centre)  ·  CASE code (end)` under a 2px rule | default on paper slides |
| `.f2-folio-dark` | same, cream/muted-on-ink tokens | ink slides (cost, closing) |
| `.f3-folio-min` | `[pg] · disclaimer` only; case identity already in masthead | bench & cost slides whose variant carries its own bottom note |
| `.f4-folio-band` | accent band 44px tall, ink text, pg + disclaimer inside | accent-ground slides (scene/bench) — replaces murky muted-on-accent text (ep-01 §3.4: 60%-ink on vermilion) |
| `.f5-folio-cover` | disclaimer + case code only, **no page number** | slide 1 — the cover's identity is in its eyebrow/fact block; removing pg frees the bottom row that v1 clipped |

Masthead is unchanged in content (`MORVARIZ × CASE ROOM` + «دفتر … پروندهٔ …»)
but case-tag rises to the 22px folio floor, and volume name uses the
unpadded number (ep-02 §1.1a). Footer variant rotates by ground, not by
episode whim: paper→F1, ink→F2, accent→F4, cover→F5, bench/cost-with-note→F3.

---

## 5. Variant catalogue

Reading the wireframes: boxes are the safe content region; **R** marks the
reading-start edge (right in the rendered RTL slide). Wireframes are drawn
left-to-right for legibility of the ASCII — mirror horizontally when
rendering. `[H]` = heading block, `[D]` = diagram/artifact, `[T]` = text
block, `[>]` = fixed rhythm gap. Every variant lists: class, H/P/grid codes,
ratio, ground default, and the v1 defect it retires.

### 5.1 Cover — 5 families (`.cov-*`, beat 1)

All covers: eyebrow (genre · case) at top-start, title with manual breaks,
hook line, folio F5. What changes is where the middle weight sits — this is
what makes adjacent episodes feel different at thumbnail size.

**COV-A `.cov-a-masthead`** — masthead + artifact bottom row (v1 cover, fixed).
H=`h-top-start`, grid=`g-split-63` bottom row, ratio `r-balanced`, ground=paper.
Stamp is in-flow inside the fact block; art caption has its own chip background;
ghost deleted; fact-sheet trimmed to ≤3 rows at ≥24px or the sheet is cut.

```
+------------------------------+
| R eyebrow: genre . case      |
| [H] TITLE (2-3 balanced ln)  |
| [T] hook bar                 |
|                              |   <- rhythm gap sp-4, not void:
|        [D artifact]  [fact]  |      bottom row grows to fill
| R stamp inside fact block    |
+------------------------------+
```

**COV-B `.cov-b-poster`** — the title *is* the poster (a time, a number, a
one-word verdict). H=`h-poster`, ratio `r-poster`, ground=paper or accent.
For time/urgency/count episodes (ep-03 «۱۷:۵۰», ep-09 machine-down, ep-15 shift).

```
+------------------------------+
| R eyebrow                    |
|        ۱۷:۵۰                 |
|      [H] POSTER TITLE        |
|      (180-240px, centred)    |
| [T] hook, one line, centred  |
| - - - artifact strip - - -   |
+------------------------------+
```

**COV-C `.cov-c-object`** — evidence object hero. H=`h-overlay` (title band on
top, object centre, hook as caption under object), P=`p-center-hero`,
ratio `r-diagram` (object ≥55% width), ground=paper. For scan/shade/shelf/
invoice episodes where the object tells the story at 240px (ep-02 arch,
ep-04 shades, ep-08 shelf, ep-13 notes).

```
+------------------------------+
| R eyebrow            [stamp] |
| [H] TITLE band               |
| +--------------------------+ |
| | [D] OBJECT (hero, >=600w)| |
| +--------------------------+ |
| [T] hook = caption under D   |
+------------------------------+
```

**COV-D `.cov-d-split`** — split desk 63/37: title+hook in the wide start
column, artifact in the narrow end column (full height of the content
region). H=`h-rail` neighbour, grid=`g-split-63`, ratio `r-balanced`,
ground=paper. For dialogue/question titles (ep-06 parcel, ep-10 tag,
ep-14 phone question, ep-17 scattered files).

```
+------------------------------+
| R [H] TITLE     | [D artif.] |
| R [T] hook      |  full-     |
| R [T] 2-3 lines |  height    |
| R fact mini-row |            |
+------------------------------+
```

**COV-E `.cov-e-timeline`** — timeline band cover: title top, a horizontal
3–5 step strip (the episode's actual chain: V1→change→V2; six places→one
case) fills the middle, fact/stamp row bottom. H=`h-top-start`,
P=`p-bottom-band` (strip), ratio `r-balanced`, ground=paper. For
chain/process/finale episodes (ep-01, ep-11 loop, ep-18 finale).

```
+------------------------------+
| R eyebrow                    |
| [H] TITLE                    |
| [T] hook                     |
| [step]-[step]-[step]-[step]  |  <- timeline strip sp-4 below hook
| R stamp           [fact row] |
+------------------------------+
```

### 5.2 Scene / cold open — 4 variants (`.sc-*`, beat 2)

The printed time is the beat's anchor. A decorative clock is allowed only in
SC-A/SC-D and only with hands computed from `scene.time` via the existing
`parseSceneTime()` (v1 bug: CSS hardcoded 118°/205°). Prefer deletion — SC-B/C
have no clock at all.

**SC-A `.sc-a-time`** — time hero + lead + dialogue strips, flowed (no
bottom-pinning; strips follow the lead with sp-3 gaps). H=`h-top-start`
(time is the heading), ratio `r-balanced`, ground=accent (v1) or paper.
Clock: computed or absent.

```
+------------------------------+
| R kicker                     |
| [H] TIME (giant)   (clock?)  |
| R place chip                 |
| [T] lead card                |
| [stripped dialogue x3]       |  <- flowed, equal rhythm
+------------------------------+
```

**SC-B `.sc-b-dialogue`** — dialogue first: short lead line, then the three
speaker strips become the slide's body (larger, ≥30px), time demoted to a
chip in the kicker row. H=`h-top-start`, ratio `r-text`, ground=paper.
For call/dialogue-driven episodes (ep-04, ep-07, ep-14, ep-17).

```
+------------------------------+
| R kicker   [time chip]       |
| [T] lead (2 lines max)       |
| [speaker strip 1]            |
| [speaker strip 2]            |
| [speaker strip 3, ink]       |
+------------------------------+
```

**SC-C `.sc-c-place`** — place/object led: place chip + a small diagram or
the motif object leads; time is a stamp; lead card below; one dialogue strip
maximum (the rest moves to evidence). H=`h-overlay`, P=`p-center-hero`,
ratio `r-diagram`, ground=paper. For room/object episodes (ep-02 scan room,
ep-06 delivery desk, ep-10 pricing desk, ep-16 signing desk).

```
+------------------------------+
| R kicker        [time stamp] |
| [place chip]                 |
| [D] place/object diagram     |
| [T] lead card                |
| [one dialogue strip]         |
+------------------------------+
```

**SC-D `.sc-d-split`** — split: start column = time + place (tall), end
column = lead + strips. Grid=`g-split-37`, H=`h-rail`, ratio `r-balanced`,
ground=accent→F4 folio. For split-attention scenes (ep-03 urgent intake,
ep-08 stock, ep-15 shift handover).

```
+------------------------------+
| R [H] TIME     | [T] lead    |
| R place        | [strip 1]   |
| R (clock comp.)| [strip 2]   |
|                | [strip 3]   |
+------------------------------+
```

### 5.3 Evidence — 5 variants (`.ev-*`, beat 3)

Sheet header (title + code `EX-01`) is constant; composition changes. Tape
sits on the sheet (§3.1); notes touch or are cut; `visual:'none'` abolished
(§3 rule 3). Ground=paper default.

**EV-A `.ev-a-sheet`** — centred sheet (v1, fixed): sheet ≤920px, header,
visual `p-inline-sheet`, rows below; notes anchored to sheet corners.
H=`h-band` (sheet header), ratio `r-balanced`.

```
+------------------------------+
| kicker              [stamp]  |
|    +--------------------+    |
|    | [H] title  EX-01   |n1--+
|    | [D] visual         |    |
|    | rows x3-4          |    |
|    +--------------------+    |
+------------------------------+
```

**EV-B `.ev-b-document`** — full-width document: sheet spans `--content-w`,
header band on top, visual top half (`p-top-band` ≥300px), rows bottom half.
Fills the slide by construction. H=`h-band`, ratio `r-diagram`→`r-balanced`.
For order/invoice/count documents (ep-03, ep-07, ep-12, ep-18 six-place map).

```
+------------------------------+
| [H] band: title    EX-01     |
| [D] visual (full width)      |
| rows (2-col if short)        |
| rows                         |
+------------------------------+
```

**EV-C `.ev-c-dossier`** — two-column dossier: visual column (start, 37%) +
rows/notes column (63%). Grid=`g-split-37`, H=`h-rail`, P=`p-start-side`,
ratio `r-balanced`. For shade/gauge/steps hybrids (ep-04 shades, ep-09 steps).

```
+------------------------------+
| R [H] title      | rows      |
| R [D] visual     | rows      |
| R (tall)         | note-chip |
+------------------------------+
```

**EV-D `.ev-d-chat`** — transcript flow: no sheet card; chat bubbles/chatrows
flow full height, timestamps ≥24px Persian digits, hot line marked + labelled
(not colour alone). H=`h-top-start`, ratio `r-text`. For chat/quote episodes
(ep-01, ep-10 quote — data-driven rows, fixing the hardcoded `quote` table
in ep-10 Top-5 #1 — ep-13, ep-17).

```
+------------------------------+
| R kicker                     |
| [H] title                    |
|  [bubble] [bubble]           |
|  [bubble HOT + label]        |
|  [bubble]                    |
+------------------------------+
```

**EV-E `.ev-e-macro`** — artifact macro: diagram hero ≥600px wide, title as
caption band under it, rows as a margin strip beside/below. H=`h-overlay`,
P=`p-center-hero`, ratio `r-diagram`. For scan/shades/gauge/stock/signature
objects (ep-02, ep-05, ep-08, ep-16).

```
+------------------------------+
| R kicker                     |
| [D] MACRO artifact           |
| [H] title band (caption)     |
| [rows strip x2-3]            |
+------------------------------+
```

### 5.4 Compare — 4 variants (`.cm-*`, beat 4) — semantics first

**Non-negotiable fix:** data carries `badSide: "start" | "end" | "none"`
(start = right column in RTL renders first). The tint, wash and ✓/✕ are
bound to `badSide`, never to DOM order or to a `.right` selector. This one
field retires Top-5 defect #3 in all 18 episodes. Verdict strip is a distinct
function from the rule slide's statement (§0 defect #6): compare verdict =
one-line consequence, rule = the canonical sentence, root verdict = cause
consequence. Copy must not repeat the rule sentence on beats 4–5.

**CM-A `.cm-a-duo`** — mirrored duo + spine (v1, fixed): columns hug their
rows (`flex:none`), bad column washed per `badSide`, good column pale tint +
✓ tags, consequence strip at each column foot, verdict band below (H=`h-bottom`).
Grid=`g-duo-spine`, ratio `r-balanced`.

```
+------------------------------+
| R kicker                     |
| [col A bad wash]≠[col B good]|
| [col A rows    ] [col B rows]|
| [consequence A ][conseq. B]  |
| [verdict band               ]|
+------------------------------+
```

**CM-B `.cm-b-stacked`** — stacked comparison table: header row (A | B),
one row per attribute, bad cells washed per row. Grid=`g-single` rows,
ratio `r-text`. For long values/many rows (ep-01 versions, ep-05 checks,
ep-09 maintenance, ep-13, ep-17 file locations).

```
+------------------------------+
| R kicker                     |
| [H] A          | B           |
| row1           | row2(bad)   |
| row3(bad)      | row4        |
| [verdict]                    |
+------------------------------+
```

**CM-C `.cm-c-sequence`** — sequential before/after: one column-width stack,
"قبل" block then arrow then "بعد" block, each with its mini-rows. Ratio
`r-balanced`, H=`h-top-start`. For narrative transformations (ep-06 delivery
chain, ep-11 rework loop, ep-16 signature, ep-02 stop-vs-start as sequence
where preferred).

```
+------------------------------+
| R kicker                     |
| [BEFORE block + rows]        |
|        v (break)             |
| [AFTER block + rows]         |
| [verdict]                    |
+------------------------------+
```

**CM-D `.cm-d-stubs`** — duo with evidence stubs: CM-A plus a small visual
stub (mini-scan/gauge/invoice glyph ≥260px wide) at each column head, so the
comparison is anchored in artifacts. Ratio `r-diagram` (stubs) inside
`r-balanced`. For ep-03 intake, ep-08 stock, ep-15 handover.

```
+------------------------------+
| R kicker                     |
| [stub A]  ≠  [stub B]        |
| [col A   ]   [col B   ]      |
| [verdict band               ]|
+------------------------------+
```

### 5.5 Root cause — 3 variants (`.rt-*`, beat 5)

Statement (≥56px, manual breaks) stays; the map below it changes shape.
Broken node: enlarged (≥1.25× width in RT-A, full-width band in RT-B/C),
accent fill + ✕ + ink text (cream-on-accent only at ≥24px bold for its
sub — or ink, per §2.2). Break-band directly under the broken joint.

**RT-A `.rt-a-chain`** — horizontal chain, unequal nodes (broken node wider),
connectors ≥40px glyphs. Grid=`g-single` row, ratio `r-balanced`, verdict H=`h-bottom`.

```
+------------------------------+
| R kicker                     |
| [H] statement (2-3 lines)    |
| [n1]-[n2]-[BROKEN]-[n4]      |
| [break-band]                 |
| [verdict]                    |
+------------------------------+
```

**RT-B `.rt-b-vertical`** — vertical chain top→bottom (RTL reading order),
each node a full-width row with number rail; broken node is an accent band
row. Fills height by construction (the ep-03/06/09/12/15 fix). Ratio `r-balanced`.

```
+------------------------------+
| R kicker                     |
| [H] statement                |
| [node 01 row               ] |
| [node 02 row (broken band) ] |
| [node 03 row               ] |
| [verdict]                    |
+------------------------------+
```

**RT-C `.rt-c-funnel`** — funnel/gap: statement top, a converging diagram
(many inputs → one gap → one broken joint, drawn per episode: ep-02 question
gap, ep-05 single warning, ep-08 missing slot, ep-14 status gap, ep-17 files
converging) middle, verdict bottom. P=`p-center-hero`, ratio `r-diagram`.

```
+------------------------------+
| R kicker                     |
| [H] statement                |
| \  [D funnel -> GAP]  /      |
| [break-band]                 |
| [verdict]                    |
+------------------------------+
```

### 5.6 Cost — 4 variants (`.ct-*`, beat 6, ink ground default)

Giant word ≠ always the answer: ep-02's «توقف» was the *solution*, so the
poster word must be the problem's noun, chosen in data (`cost.word`), and
CT-B/D exist for episodes where a word-poster would lie.

**CT-A `.ct-a-poster`** — poster word (v1): kicker, word 160–236px (≥84px
floor formula kept from v1 `costSlide`), rule, lead+impacts split
(`g-split-63`), note anchored with fixed sp-4 (not auto). H=`h-poster`,
ratio `r-poster`, folio F3.

```
+------------------------------+
| R kicker                     |
| [WORD poster]                |
| lead        | impacts list   |
| [note]                       |
+------------------------------+
```

**CT-B `.ct-b-ledger`** — cost ledger: word as a 56px heading band, then a
ruled list of consequences (each ≥27px with a concrete noun: time, money,
trust — no fake numbers, per ep-01 s6 honesty). Ratio `r-text`.

```
+------------------------------+
| R kicker                     |
| [H] word band                |
| [lead]                       |
| - consequence 1              |
| - consequence 2              |
| - consequence 3              |
+------------------------------+
```

**CT-C `.ct-c-split`** — split equation: lead column vs impacts card
(48/52), halftone field behind the card, word small at top-start. Ratio
`r-balanced`. For ep-04, ep-08, ep-13, ep-16.

```
+------------------------------+
| R kicker  [word small]       |
| [lead      ][impacts card]   |
|             [halftone field] |
| [note]                       |
+------------------------------+
```

**CT-D `.ct-d-receipt`** — receipt/tally card on ink: a paper receipt sheet
(≤760px, centred-start) carrying itemised costs/blanks, master note below.
For ep-03 (order receipt), ep-07 (invoice), ep-11 (rework tally). H=`h-band`
(receipt header).

```
+------------------------------+
| R kicker                     |
|   +----------------------+   |
|   | receipt: title     |   |
|   | item....cost       |   |
|   | item....blank      |   |
|   +----------------------+   |
| [note]                       |
+------------------------------+
```

### 5.7 Rule — 4 variants (`.rl-*`, beat 7, paper ground)

This slide is the canonical statement + the save instruction. It must read
different from CM verdict and RT verdict (§0 #6): rule points are imperatives
with owners, at ≥27px body / ≥28px save line.

**RL-A `.rl-a-trio`** — statement (≥72px) + trio band: 3 unequal points in a
bottom band with fixed sp-4 (not auto). H=`h-top-start`, grid=`g-trio` unequal.

```
+------------------------------+
| R kicker        [stamp]      |
| [H] STATEMENT (big)          |
| [pt1      ][pt2     ][pt3]   |
| [save line >=28px]           |
+------------------------------+
```

**RL-B `.rl-b-stack`** — single-column stack: statement, then full-width
numbered points stacked (for long points, ep-02/05/10/15). Ratio `r-text`.

```
+------------------------------+
| R kicker                     |
| [H] statement                |
| 01 - point text..............|
| 02 - point text..............|
| 03 - point text..............|
+------------------------------+
```

**RL-C `.rl-c-ledger`** — numbered ledger rows (like LG-A grammar but
imperative rows with owner chips). Ratio `r-text`. For ep-03, ep-07,
ep-12, ep-17.

```
+------------------------------+
| R kicker   [stamp]           |
| [H] statement                |
| 01 | point | [owner chip]    |
| 02 | point | [owner chip]    |
+------------------------------+
```

**RL-D `.rl-d-poster`** — poster statement fills the slide (≥92px, 3 lines
balanced); points compressed to a 3-column footnote strip at the bottom
(≥24px). H=`h-poster`, ratio `r-poster`. For ep-04, ep-09, ep-13, ep-16.

```
+------------------------------+
| R kicker                     |
| [H] POSTER                   |
| STATEMENT                    |
| [pt1][pt2][pt3 footnote]     |
+------------------------------+
```

### 5.8 Morvariz record / ledger — 4 variants (`.lg-*`, beat 8)

One case record, four grammars. Rows use `g-ledger`; pills ≥24px ink-on-fill
or fill-on-ink per §2.2 (v1's 17px cream-on-vermilion pills are banned).
Ghost `RECORD` deleted everywhere (§3.2).

**LG-A `.lg-a-ledger`** — timeline ledger rows (v1, de-voided): statement,
then rows flowed with sp-2 gaps, footer line. Ratio `r-balanced`.

```
+------------------------------+
| R brand kicker               |
| [H] statement                |
| time dot who text [pill]     |
| time dot who text [pill]     |
| [footer line]                |
+------------------------------+
```

**LG-B `.lg-b-roles`** — role columns: 3 columns by owner role (پذیرش/تولید/
مالی…), each column a mini-list with its entries. For ep-03, ep-08, ep-15.

```
+------------------------------+
| R brand kicker               |
| [H] statement                |
| [role A list][role B][role C]|
| [footer line]                |
+------------------------------+
```

**LG-C `.lg-c-rail`** — vertical rail timeline: start-side rail with dots,
entries stacked full height (the ep-02/05/11/14/18 fill fix). H=`h-rail`.

```
+------------------------------+
| R brand kicker               |
| [H] statement                |
| R*dot entry                  |
|  *  entry                    |
|  *  entry                    |
| [footer]                     |
+------------------------------+
```

**LG-D `.lg-d-record`** — record card: paper sheet (header band + ruled rows
+ footer stamp), distinct from EV-A by its ledger grammar inside. For
ep-06 delivery record, ep-10 price approvals, ep-16 signature record.

```
+------------------------------+
| R brand kicker               |
| [H] statement                |
| +--------------------------+ |
| | record rows...         | |
| | [stamp]                | |
| +--------------------------+ |
+------------------------------+
```

### 5.9 Bench card — 4 variants (`.bn-*`, beat 9) — the save asset

Bench rules for all variants: **all boxes empty** (no pre-tick — 6 audits),
no fake barcode/punch-hole filler (delete unless data supplies a real code
string), items imperative ≥28px, card carries a ≥24px save instruction
(«این کارت را نگه دار / روی میز بچسبان») and the slide number reference is
«اسلاید ۹» in caption copy (caption-owned, Agent 04). Tape touches the card.

**BN-A `.bn-a-card`** — centred card (v1, fixed): card ≤920px, hug-content,
tape on top edge, side text (if any) inside the safe box as a caption chip.
Ground=accent→F4 or paper.

```
+------------------------------+
|      [tape on card edge]     |
|    +--------------------+    |
|    | kicker / title     |    |
|    | [ ] item           |    |
|    | [ ] item           |    |
|    | save instruction   |    |
|    +--------------------+    |
+------------------------------+
```

**BN-B `.bn-b-sheet`** — full-width bench sheet: card spans `--content-w`,
items in 2 columns when ≤4 short items, else single column tall. For
ep-02, ep-04, ep-07, ep-10, ep-13, ep-17.

```
+------------------------------+
| +--------------------------+ |
| | title                  | |
| | [ ] item   [ ] item    | |
| | [ ] item   [ ] item    | |
| | save instruction       | |
| +--------------------------+ |
+------------------------------+
```

**BN-C `.bn-c-poster`** — save poster: title ≥56px, items numbered large
(≥30px), save instruction as an ink band at bottom. The slide *is* the saved
object. For ep-03, ep-08, ep-11, ep-15, ep-18.

```
+------------------------------+
| R kicker                     |
| [H] bench title (big)        |
| 1. item...........           |
| 2. item...........           |
| [save band: نگه دار..........]|
+------------------------------+
```

**BN-D `.bn-d-pocket`** — annotated pocket card: small card (≤640px) at
start-top, with two large annotation arrows/labels (≥24px) pointing to
exactly where/how to use it, filling the remaining field. Use sparingly —
only ep-06 (sign-here annotation) and ep-14 (where the clinic reads) in the
current assignment; a small card in a void without annotations is a defect.

```
+------------------------------+
| +-----------+  -> annotation |
| | pocket    |  -> annotation |
| | notes     |                |
| +-----------+                |
| [wide instruction line]      |
+------------------------------+
```

### 5.10 Closing — 4 variants (`.cl-*`, beat 10, ink ground default)

Closing must (a) land one quote/CTA, (b) point explicitly at slide 9 by
number when asking to save (ep-18 Top-5 #5), (c) carry the next-episode line
at ≥28px in `--acc-on-dark`. Ghost only per §3.2.

**CL-A `.cl-a-quote`** — quote dark (v1, fixed): quote ≥72px balanced,
rule, CTA start-aligned with accent edge, next/brand bottom row flowed
(not pinned void). H=`h-poster` (quote), ratio `r-text`, folio F2.

```
+------------------------------+
| R kicker                     |
| [quote big 2-3 lines]        |
| --- rule                     |
| [CTA text]                   |
| next-episode      brand      |
+------------------------------+
```

**CL-B `.cl-b-recap`** — recap + next: quote shortens to 1–2 lines, a 3-item
recap list (concrete nouns from the episode, ≥27px) fills the middle, CTA
names slide 9, next-episode band bottom. For ep-01, ep-05, ep-10, ep-15, ep-17.

```
+------------------------------+
| R kicker                     |
| [quote]                      |
| recap: item / item / item    |
| [CTA: اسلاید ۹ را نگه دار]     |
| [next band]                  |
+------------------------------+
```

**CL-C `.cl-c-letter`** — forward letter: CTA as an addressed note card
(«برای تیمی که…») on ink, quote above it, signature line = brand. For
ep-02, ep-06, ep-09, ep-13.

```
+------------------------------+
| R kicker                     |
| [quote]                      |
| +--------------------------+ |
| | برای تیمی که ...        | |
| | [letter body]          | |
| +--------------------------+ |
| next-episode                 |
+------------------------------+
```

**CL-D `.cl-d-series`** — series map: episode's one-line takeaway on top,
a mini next-episode preview card (title + motif chip) dominating the lower
half, series folio. For ep-04, ep-08, ep-12, ep-16, and the finale ep-18
(with look-back over the series instead of a next teaser).

```
+------------------------------+
| R kicker                     |
| [takeaway line]              |
| +--------------------------+ |
| | NEXT: title  [motif]   | |
| | پروندهٔ بعد            | |
| +--------------------------+ |
| brand                        |
+------------------------------+
```

---

## 6. Per-episode assignment matrix (all 18 episodes × 10 beats)

Codes: Cover `cov-a…e`, Scene `sc-a…d`, Evidence `ev-a…e`, Compare `cm-a…d`,
Root `rt-a…c`, Cost `ct-a…d`, Rule `rl-a…d`, Ledger `lg-a…d`,
Bench `bn-a…d`, Closing `cl-a…d` (§5). Assignment logic: content veto first
(scan/shade objects must be COV-C/EV-E; chat evidence must be EV-D; six-place
finale must be EV-B full-width), then rotation so neighbours differ.

| Ep | Cov | Sc | Ev | Cm | Rt | Ct | Rl | Lg | Bn | Cl | Why (hero choice) |
|---|---|---|---|---|---|---|---|---|---|---|---|
| 001 version | E | A | D | B | A | A | A | A | A | B | Version chain timeline cover; chat evidence (visual none→transcript); rebuilt V1→V2 strip resolves the numbering contradiction visually |
| 002 impression | C | C | E | A | C | B | B | C | B | C | Arch scan macro is the thumbnail story; توقف is the solution so no poster word (CT-B) |
| 003 urgent | B | D | B | D | B | D | C | B | C | A | ۱۷:۵۰ poster; order document full-width with blanks data-driven |
| 004 shade | C | B | C | A | A | C | D | A | B | D | Shade fan object hero; dossier pairs tabs+rows; rule-poster is the save line |
| 005 release | A | A | E | B | C | A | B | C | A | B | Gauge macro + open warning; ۲۰:۰۵ time hero |
| 006 delivery | D | C | A | C | B | B | A | D | D | C | Split desk parcel; signed-chain sequence compare; sign-here pocket bench |
| 007 invoice | A | B | B | A | A | D | C | A | B | A | Invoice document full-width; receipt cost card |
| 008 stock | C | D | E | D | C | C | A | B | C | D | Shelf with one empty slot as hero (audit rebuild); stock macro |
| 009 equipment | B | A | C | B | B | A | D | A | A | C | «دستگاه خوابید» poster; dossier steps+status |
| 010 price | D | C | D | A | A | B | B | D | B | B | Price-tag split cover; quote becomes data-driven chat flow |
| 011 rework | E | B | A | C | C | D | A | C | C | A | Loop timeline cover; tally receipt cost; sheet-centred loop artifact |
| 012 count | A | D | B | A | B | A | C | B | A | D | Tally sheet masthead; count document full-width |
| 013 newtech | C | A | D | B | A | C | D | A | B | C | Handover notes object; chatrows flow |
| 014 status | D | B | A | A | C | B | A | C | D | A | Question-title split cover (phone); status-gap funnel |
| 015 shift | B | D | C | D | B | A | B | B | C | B | Shift-time poster; handover dossier |
| 016 signature | A | C | E | C | A | C | D | D | A | D | Signature-line macro evidence; sequence compare unsigned→signed |
| 017 files | D | B | D | B | C | B | C | A | B | B | Scattered-files split cover; funnel = files converging into one case |
| 018 finale | E | A | B | A | A | A | A | C | C | D | Six-places→one timeline; full-width six-row document (count integrity); series-map close |

### 6.1 No-two-adjacent-identical proof

"Feel identical" is operationalised as the visible tuple
(cover, scene, evidence, compare, closing) plus the full 10-beat tuple.
From the matrix, **every adjacent pair differs in all 10 beats** except where
noted — verified by reading the columns (each column is a Latin rotation with
content vetoes landing on already-different cells):

- Cover sequence: `E C B C A D A C B D E A C D B A D E` — no repeats adjacent.
- Scene: `A C D B A C B D A C B D A B D C B A` — none adjacent.
- Evidence: `D E B C E A B E C D A B D A C E D B` — none adjacent.
- Compare: `B A D A B C A D B A C A B A D C B A` — none adjacent.
- Closing: `B C A D B C A D C B A D C A B D B D` — none adjacent.
- Bench (the save asset, most likely to be recognised): `A B C B A D B C A B
  C A B D C A B C` — none adjacent; BN-D pocket used only twice, 8 apart.

The QA gate (§7.3) computes this from the data file so future episodes cannot
regress it silently. Heading placement is bound to each variant (§1.4), so
the tuple difference above is also a heading-placement difference in practice.

Pilots per EXECUTION-PLAN (CR-001 + CR-004 + CR-017) exercise COV-E / COV-C /
COV-D, EV-D / EV-C / EV-D(chat differs by ground+heading), CM-B / CM-A / CM-B
with different `badSide`, RT-A / RT-A / RT-C — i.e. the three pilots already
span timeline, object, split and funnel families before rollout.

---

## 7. Renderer v2 implementation contract (for the main agent)

### 7.1 Data additions (per episode, in `case-room-data*.cjs` successors)

```js
layout: {
  cover: 'cov-e-timeline', scene: 'sc-a-time', evidence: 'ev-d-chat',
  compare: 'cm-b-stacked', root: 'rt-a-chain', cost: 'ct-a-poster',
  rule: 'rl-a-trio', ledger: 'lg-a-ledger', bench: 'bn-a-card',
  closing: 'cl-b-recap', footer: 'auto' // derived from ground, §4
},
badSide: 'start',        // compare semantics; 'start' = RTL first column
titleLines: ['نسخهٔ دوم را', 'کی دید؟'], // manual breaks; renderer <br>-joins
punch: false,            // true only for deliberate 1-word last line
diagram: { kind: 'scan', caption: 'ناحیهٔ باز در گوشهٔ قوس' } // evidence artifact
```

`visual:'none'` is removed from all data; episodes that had it map per §6
(001→EV-D chat, 003→EV-B order cells, 011→EV-A loop diagram, 015→EV-C
handover notes, 016→EV-E signature macro, 018→EV-B six-row document).

### 7.2 Renderer structure

Keep `frame()`, `parseSceneTime()`, `motif{}`, `VOLUMES[]`. Replace the fixed
`scenes[]` array with dispatchers keyed by `ep.layout`:

- `coverSlide(ep)` → switch on `cov-a…e` (5 small functions sharing
  eyebrow/title/hook partials).
- `sceneSlide(ep)` → `sc-a…d`; clock rendered only in sc-a/sc-d with hands
  from `parseSceneTime(ep)` (delete the hardcoded CSS rotations).
- `evidenceSlide(ep)` → `ev-a…e`; `evidenceVisual()` gains the `diagram`
  kind and loses the hardcoded `quote` table (rows come from data — ep-10 fix).
- `compareSlide(ep)` → `cm-a…d`; wash bound to `badSide` via a
  `data-bad-side` attribute + CSS `[data-bad-side="start"] .col-start.bad{…}`.
- `rootSlide/costSlide/ruleSlide/morvarizSlide/benchSlide/closingSlide` →
  `rt-*/ct-*/rl-*/lg-*/bn-*/cl-*` per §5.
- `frame(ep, page, …)` gains footer-variant selection (§4) and the LTR
  page-number span; cover uses F5.

CSS: new file `case-room-v2-style.cjs` beside the zine layer (do not edit v1
files in place until pilots pass — main agent decides cutover). Delete in v2:
global `space-between` pinning, `margin-top:auto` anchors, `nth-child` tilt
recipes, cropped ghosts, hardcoded clock rotations, black `contentOverflow`
exemption, first-box tick, decorative barcode (unless `diagram` supplies one).

### 7.3 QA gates (blockers, checked in the render loop)

1. **Overflow, every slide** — slide/content scroll overflow ≤2px **and**
   bounding boxes of `.stamp/.ev-note/.ghost/.tape/.bench-card` inside the
   safe box (§1.1). No `decorativePage` exemption.
2. **Font floor** — grep v2 CSS: no `font-size` <22px except `.code-latin`
   at 20px; no Lalezar below 40px.
3. **Orphan heuristic** — for each display element, last-line word count ≥2
   or width ≥35% of widest line, unless `punch:true` in data.
4. **Adjacency** — adjacent episodes differ in ≥4 of the 5 visible beats
   (cover/scene/evidence/compare/closing); matrix §6 achieves 5/5.
5. **Compare semantics** — rendered wash column's visual side equals
   `badSide` (screenshot pixel check or DOM rect vs `dir`).
6. **Clock honesty** — if `.scene-clock` present, hand rotations equal
   `parseSceneTime` output for `scene.time`.
7. **Ink coverage** — non-poster slides ≥65% content-height coverage;
   contiguous void >264px fails (poster variants CT-A/RL-D/CL-A exempt only
   when their halftone/ghost field is present).
8. **Contrast tokens** — `--acc-text`/`--acc-on-dark` pairs computed ≥4.5:1
   at used sizes (Agent 15 script + Agent 17 review).

### 7.4 Pilot order

Render CR-001 (COV-E/EV-D), CR-004 (COV-C/EV-C/RL-D) and CR-017
(COV-D/EV-D/RT-C) first per EXECUTION-PLAN §Main-agent integration, inspect
at 100% and at 240px-wide thumbnails, then apply §6 to the remaining 15.
Do not change copy in the pilot pass beyond what the layout requires
(manual breaks, `badSide`, diagram captions) — copy revisions belong to
Agents 04/12/13/14.

---

## 8. Explicit non-goals / handoff notes

- This system does not redesign typefaces, colours, motifs or copy; it gives
  them a grammar. Wait for Agents 02/03/06/08/09 outputs before finalising
  token hexes and motif redraws (ep-02 arch, ep-14 phone, ep-08 shelf are
  named redraws this layout cannot fix alone).
- New episode onboarding = pick row in §6 pattern (content veto → rotation),
  fill `layout/badSide/titleLines/diagram`, run §7.3 gates. If an episode
  needs a composition not in §5, add a variant (`cov-f-*` etc.) with a
  wireframe in this document's style — do not invent a one-off inline layout.
- Honest limit: coverage/orphan gates are heuristics computed in the render
  loop; they catch the v1 defect classes mechanically, but the 240px
  thumbnail read and full-size visual pass (per pilot plan) remain mandatory.
  Contrast ratios quoted from audits are computed from hex values, not
  sampled from JPEGs.

*End of Agent 10 deliverable. Only this file was written.*
