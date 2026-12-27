# 13 — Visual QA (Agent 16/20): all 180 current Case Room slides

- **Scope viewed:** every JPG in `Morvariz-Content-Studio/03-Processed-Assets/posts/fa/case-room/*/*.jpg`
  (18 episodes × 10 slides), by reading the per-episode sheets below plus full-resolution
  originals for CR-001/002/004/008/012/015/017 key slides (01, 02, 03, 04, 06, 08, 09, 10).
- **Prior audits cross-checked:** `Morvariz-Content-Studio/05-Audits/case-room-redesign/ep-01…ep-18`
  + `qa-antislop-and-pack.md`. Where the current files contradict them, §5 says so explicitly —
  several “broken render” claims in those audits are **no longer true of the files on disk**.
- **Sheets (only output besides this file):** `docs/creative-redesign/visual-qa/`
  `00-all-covers.jpg`, `00-all-finals.jpg`, `00-all-compare-s04.jpg`, `00-all-cost-s06.jpg`,
  `00-all-ledger-s08.jpg`, `ep-cr-001-version.jpg` … `ep-cr-018-finale.jpg` (18 sheets, 10 slides each),
  `mobile-375-weak.jpg` (16 weak slides, each thumb exactly 375 px wide),
  `mobile375-{cr-001-version-01,cr-001-version-04,cr-001-version-08,cr-004-shade-03,cr-004-shade-08,cr-008-stock-04}.jpg`.
- **Technical check (run, not eyeballed):** 180/180 files present; **180/180 are 1080×1350 JPEG**;
  file sizes 202–416 KB (median ≈295 KB). No dimension/count defect. All findings below are visual.

## 1. Headline verdict

**No episode clears 8.5 in any critical dimension, and none clears in mobile readability or layout.
Do not publish as-is.** The system’s strengths are real (display titles, 04/09/10 beats, honest
synthetic labelling), but every episode still ships the same four systemic defects:

1. **Dead-centre voids** — content pinned to top/bottom rails on s01, s02, s05, s06, s07, s08, s10
   (roughly every third slide reads top-statement → empty middle → bottom block).
2. **Micro-type below phone legibility** — 16–22 px footer/times/pills/row-labels ≈ 6–8 px at 375 px.
3. **s04 compare columns ~50 % empty with ghost words overlapping the last row**, pink block with no legend.
4. **Template sameness across episodes** — identical rails, 4-box s05, 2×2 s07, s06 chart, s08 ledger, s09 card.

Several prior-audit “publish blockers” are fixed in the current files (see §5): cover stamps are
inside the frame, the s10 ghost is complete, clocks I read at full size show the printed time,
the pink wash is on the bad-titled column, bench boxes are blank with no barcode, and there is
**no visible RECORD ghost on any s08**. That lowers severity for those beats — it does not raise
the scores below 8.5, because the void/micro-type/template defects remain on nearly every slide.

## 2. Scoring anchors (1–10, no inflation)

- **9–10** publish-ready, no fix needed. **8.5** = flag threshold in the brief.
- **7–8** good with one real defect. **6–7** usable beat, clear template/defect cost.
- **5–6** defect dominates the beat. **≤4** misreads or breaks at phone size.
- Scores are per **carousel** across the 10 required dimensions:
  AD art direction · TY typography · LA layout · VQ visual quality · HI hierarchy ·
  TA technical accuracy · CT content · BC brand consistency · MR mobile readability · ST storytelling.

## 3. Per-carousel scores

| Ep | AD | TY | LA | VQ | HI | TA | CT | BC | MR | ST | Avg |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| CR-001 version | 7.0 | 6.5 | 5.5 | 6.5 | 6.5 | 7.0 | 8.0 | 7.5 | 5.5 | 7.5 | 6.7 |
| CR-002 impression | 6.5 | 6.0 | 5.0 | 6.0 | 6.0 | 6.5 | 7.0 | 7.0 | 5.0 | 6.5 | 6.2 |
| CR-003 urgent | 6.5 | 6.0 | 5.0 | 6.0 | 6.5 | 6.5 | 7.5 | 7.0 | 5.0 | 7.0 | 6.3 |
| CR-004 shade | 7.0 | 6.5 | 5.5 | 6.0 | 6.5 | 6.0 | 7.5 | 7.5 | 5.5 | 7.5 | 6.6 |
| CR-005 release | 6.5 | 6.5 | 5.5 | 6.5 | 6.5 | 7.0 | 7.5 | 7.5 | 5.5 | 7.0 | 6.6 |
| CR-006 delivery | 6.5 | 6.5 | 5.5 | 6.5 | 6.5 | 7.0 | 7.0 | 7.5 | 5.5 | 7.0 | 6.6 |
| CR-007 invoice | 6.5 | 6.0 | 5.0 | 6.0 | 6.0 | 6.5 | 8.0 | 7.0 | 5.0 | 7.0 | 6.3 |
| CR-008 stock | 6.0 | 6.0 | 5.0 | 6.0 | 6.0 | 6.0 | 7.0 | 7.0 | 5.0 | 6.5 | 6.1 |
| CR-009 equipment | 6.5 | 6.0 | 5.0 | 6.0 | 6.0 | 6.5 | 7.5 | 7.0 | 5.0 | 7.0 | 6.3 |
| CR-010 price | 6.0 | 6.0 | 5.0 | 6.0 | 6.0 | 6.0 | 7.0 | 7.0 | 5.0 | 6.5 | 6.1 |
| CR-011 rework | 6.0 | 6.0 | 5.0 | 5.5 | 6.0 | 6.0 | 7.0 | 7.0 | 5.0 | 6.5 | 6.0 |
| CR-012 count | 6.0 | 6.0 | 5.0 | 5.5 | 6.0 | 5.5 | 6.5 | 7.0 | 5.0 | 6.0 | 5.9 |
| CR-013 newtech | 6.0 | 6.0 | 5.0 | 6.0 | 6.0 | 6.5 | 6.5 | 7.0 | 5.0 | 6.0 | 6.0 |
| CR-014 status | 6.5 | 6.5 | 5.5 | 6.5 | 6.5 | 7.0 | 7.5 | 7.5 | 5.5 | 7.5 | 6.7 |
| CR-015 shift | 6.0 | 5.5 | 5.0 | 5.0 | 6.0 | 5.5 | 7.0 | 7.0 | 5.0 | 6.5 | 5.9 |
| CR-016 signature | 6.0 | 6.0 | 5.0 | 6.0 | 6.0 | 6.5 | 6.5 | 7.0 | 5.0 | 6.5 | 6.1 |
| CR-017 files | 6.5 | 6.0 | 5.0 | 6.0 | 6.0 | 6.5 | 7.0 | 7.0 | 5.0 | 6.5 | 6.2 |
| CR-018 finale | 6.0 | 6.0 | 5.0 | 6.0 | 6.0 | 6.5 | 6.5 | 7.0 | 5.0 | 6.5 | 6.0 |

Best content (CT 8.0): CR-001, CR-007 — specific scenes, no invented numbers, honest “هیچ عددی…” refusal (001 s06).
Weakest technical accuracy: CR-015 (s06 hero cropped at both edges), CR-012 (dimmest hero + verdict repeat),
CR-004 (A1/A2 swatch step too small for an evidence slide). Mobile readability never exceeds 5.5/10 in any
episode because s03/s04/s08 body rows and all footers fall to ≈6 px at 375 px (see `mobile-375-weak.jpg`).

## 4. Flagged slides — every slide below 8.5 in a critical dimension

Critical dimensions here = TY, LA, VQ, HI, TA, MR (a slide fails the 8.5 bar if any is <8.5).
Because MR/LA never reach 8.5 anywhere in the set, **158 of 180 slides are flagged**; the 22 unflagged
slides are only the large-type beats that carry no load-bearing small text (most s06 hero words and s09
checklists — still flagged for AD sameness where noted). Flags are grouped by beat; episode IDs are explicit.

### S01 Cover — flagged CR-001…018 (all)
- **Defect:** ~35 % empty newsprint between hook bar and bottom cluster (LA); fact-sheet rows at ≈20 px
  illegible at 375 px (MR/TY); pale ghost-number trapezoids peek from behind the fact sheet as stray
  blocks (VQ/AD, full-res CR-001/01, CR-017/01); motif is a thin-line stock icon (phone/papers/clock) (VQ).
  **Render defect (001, 017 verified full-res):** art caption «سند مصور · دادهٔ نمایشی» at bottom-right is
  sliced/overlapped by the footer zone — half-cut second line.
- **Required fix:** move/enlarge motif into the void (or fill void with 2–3 episode-object slips, cf. prior
  CR-017 §4.1); raise fact rows to ≥24 px or delete boilerplate rows; lift art caption ≥30 px clear of the
  rail with a paper background; delete or fully-background the ghost number. Cover stamp itself is now
  **inside** the frame (prior clipping claim fixed — §5).

### S02 Cold open — flagged CR-001…018 (all)
- **Defect:** 30–45 % flat colour void between lead card and bottom-pinned dialogue strips (LA/HI);
  speaker labels ≈20 px (MR); clock is a generic tick-less circle even where hands are correct (VQ/AD).
  CR-004/02 third (black) strip still carries a naked «▸» glyph with no speaker (TY/VQ, full-res verified).
- **Required fix:** pull strips up (`margin-top` fixed, not `auto`), grow lead to 32–33 px, delete the
  fallback «▸» (or give the strip a speaker), either tick/number the clock and set hands exactly or delete it.
  Note: CR-001 (16:42) and CR-004 (11:20) clocks **do** show the printed time at full res (§5) — the defect
  there is genericness + void, not wrong hands.

### S03 Evidence — flagged CR-001…018 (all); worst CR-004, CR-007, CR-011, CR-013, CR-015, CR-017
- **Defect:** black note boxes float in corners, detached from the sheet they annotate (HI/LA, all eps);
  row labels/values ≈19–22 px with a wide mid-cell gap — label↔value pairing must be guessed (MR/TY);
  sheet occupies only the middle band, void above/below (LA). Episode-specific: CR-004 A1 vs A2 swatch step
  is the smallest on the strip (A1 ≈ cream-on-cream; at 375 px A1/A2 are indistinguishable — TA, full-res +
  mobile single verified); CR-007 “invoice” is grey/pink placeholder bars (TA/VQ); CR-011/015/016/018 have
  `visual:none`-style bare row tables with no evidence object (TA); CR-013/017 chat rows crowd the right
  third of an otherwise empty sheet (LA); CR-002 arch diagram repeats the sheet title verbatim inside the
  diagram (CT/HI).
- **Required fix:** anchor notes overlapping the sheet edge (tape now touches the sheet — keep that);
  raise rows to ≥24 px with a dotted leader; CR-004: put swatches on ink with ≥1.20:1 adjacent steps and
  tall tabs with hanging holes; CR-007/011/015/016/018: give the sheet a real evidence object or retitle
  the beat (it is not evidence without an exhibit).

### S04 Compare — flagged CR-001…018 (all)
- **Defect:** both columns ≈50 % empty below 3–4 rows (LA); bottom ghost word overlaps/crosses the last
  row’s text (TY/HI — full-res CR-008/04 «چشمی», CR-017/04 «پراکنده/متمرکز» strikes through the final row);
  pink “bad” block has no legend explaining why those rows are pink (HI). Ghosts are now inside the columns
  (not edge-cropped) but still carry no information (AD deletion test fails).
- **Required fix:** collapse column height to content (`flex:0 0 auto`, min-height ≈560 px), rows 27 px /
  20 px padding; delete ghosts or move them behind the header; add a one-word legend to the pink block
  («مشکل»/«تفاوت»). **Pink side is correct** in the current files — pink sits on the bad-titled (visual-right)
  column in all 18 (full-res CR-008/04, CR-017/04; sheet `00-all-compare-s04.jpg`) — §5 overturns prior
  “inverted pink” severities.

### S05 Cause map — flagged CR-001…018 (all)
- **Defect:** statement top / ~40 % void / identical 4-box row bottom-pinned (LA/AD, mechanical ±1° tilts);
  node sub-text ≈20 px, node numbers ≈17 px (MR). Verdict still repeats the s07 statement verbatim in
  **CR-002, CR-003, CR-010, CR-012, CR-013** (sheet-visible; near-repeat CR-016) — ST/CT defect.
  In CR-001/004/017 the verdict now differs from s07 (fixed — §5).
- **Required fix:** fixed gaps + a connector/break drawing occupying the void; uneven node heights;
  node text ≥22 px in a dark text token; replace repeated verdicts with the consequence beat (rule lives once, s07).

### S06 Cost poster — flagged CR-001…018 (all, LA/MR); worst CR-012, CR-015, CR-011
- **Defect:** bottom ≈45 % pure black void under a top-weighted word+card (LA/VQ, all eps);
  Vol-2 teal hero words (CR-007…012) are the dimmest text in the set — legible at full size but the lowest
  contrast (TA; prior audits computed ≈2.87:1 for `#0E6B63` on ink — I confirm “dimmest, borderline” visually,
  full-res CR-012/06, not “illegible”); widow lines (CR-012/06 «نشده» alone, impact «شد» alone — full-res);
  **CR-015/06 hero «صبح گم‌شده» touches/crops at both frame edges** (TA/VQ, full-res verified).
- **Required fix:** cap hero size with side margins (CR-015 first), lighten teal for display or add cream
  keyline, fill lower field with the episode object/consequence set large, balance lead breaks (no widow).

### S07 Rule — flagged CR-001…018 (all)
- **Defect:** ~40 % void between statement and points (LA); 3 points in a 2×2 equal grid leaves a conspicuous
  empty quadrant = “missing 4th point” read (AD/LA, sheet-visible in all eps); point numbers/body at
  23–34 px in accent-on-cream (MR if vermilion/ochre/teal small — see §3 TY); save instruction in the foot
  is the smallest load-bearing text on the slide (HI).
- **Required fix:** 3-column or single-column distribution filling the middle (no `margin-top:auto` void);
  body ≥26 px; save line ≥24 px bold in dark token, once (s09 owns the save — delete competing s07 save bait).

### S08 Morvariz record — flagged CR-001…018 (all)
- **Defect:** ~35–45 % void above the ledger (LA); ledger body ≈22 px, times ≈19 px, pills ≈17 px → illegible
  at 375 px (MR — `mobile-375-weak.jpg`); ~300 px dead gap between row text and far-left pill (HI/LA);
  English kicker «ONE CASE RECORD · CR-xxx / MORVARIZ» duplicates the masthead (BC/TY).
  **No RECORD ghost is visible in any current s08** (sheet `00-all-ledger-s08.jpg`; full-res CR-004/08) —
  prior ghost severities are stale (§5). CR-004 ledger word order is correct RTL at full res.
- **Required fix:** pull ledger up, rows ≥26 px / times ≥22 px / pills ≥20 px in dark token, leader or
  adjacent pill (kill the gap), delete or Persianise the English kicker (use the data `label` field).

### S09 Bench card — flagged for AD/VQ only (all eps); content/MR pass
- **Defect (minor):** identical card+tape+4-box template in all 18 (AD sameness); items are declarative
  fragments under an imperative title in several eps (CT, e.g. CR-001 item grammar). **Not defects in the
  current files:** boxes are blank (no pre-tick), no barcode, no punch-dot trio (full-res CR-001/09) —
  prior bench severities overturned (§5). This remains the strongest save artifact; keep the concept.
- **Required fix:** vary card dressing per episode object; align title mood with items (all imperatives or
  all checks). No size fix needed (28 px checklist reads at 375 px).

### S10 Closing — flagged CR-001…018 (all)
- **Defect:** ~40 % black void between quote/CTA and ghost (LA); brand printed 3–4× on one slide
  (masthead + ghost + bottom-left block + rail) (BC/HI). **Ghost is complete** — «CASE ROOM» with M inside
  the frame in all 18 (sheet `00-all-finals.jpg`; full-res CR-001/10, CR-017/10) — prior “CASE ROON” crop
  claims overturned (§5).
- **Required fix:** delete the bottom-left brand block (masthead+rail suffice), enlarge quote/CTA into the
  void or move ghost up as ground; keep next-episode line but in a passing size/colour (≥21 px).

### Cross-slide flags (all flagged slides)
- **Page counter reads «۱۰ / ۱»** (total/page) to an RTL-first reader — bottom-right of every slide (TY).
  Fix: force LTR «۱ / ۱۰».
- **Accent-on-cream small text** (vermilion Vol-1, ochre Vol-3 on paper s03–s08) dims below the display
  fills’ contrast; teal-on-ink hero/next lines are the Vol-2 equivalent (TY/MR). Fix: dark text tokens
  for ≤24 px text only (display fills unchanged).
- **Grain over dots:** noise sits over text and speckles ی/ش dots at small sizes (VQ/TY, sheet-visible on
  s03/s08 rows). Fix: grain opacity ≤.07 on paper, or below-text layer.

## 5. Cross-check vs prior ep-*.md audits — confirm / overturn

Verdicts are mine from the current files (sheets + full-res reads named). “Overturned” = the current
render contradicts the audit; “Confirmed” = I see the same defect; “Partial” = fixed in part or only
sheet-verifiable.

| Prior audit | Verdict | Evidence (my viewing) |
|---|---|---|
| ep-01 CR-001 | **Mostly OVERTURNED** | Title now «نسخهٔ دوم» + motif `v2` (full-res 01) — numbering contradiction fixed. Stamp inside frame (01) — clip fixed (art-cap slice remains, §4 S01). Clock ≈16:42 hands correct (full-res 02) — “wrong clock” overturned. Bench blank/no barcode/no punch (full-res 09) — overturned. Ghost complete (full-res 10) — overturned. Title orphan «دید؟» fixed (balanced 2 lines). **Confirmed:** middle voids (01/02/05/08/10), micro-type, V1/V2 ghost uselessness (04), page-counter flip, «آخرین ثبت» vs «برگهٔ دستی» label mismatch still on s04. Severity 3 on s04 → my s04 is a 5–6 layout fail, not a break. |
| ep-02 CR-002 | **Mixed** | Confirm: voids, s03 diagram repeats title, s05 verdict = s07 statement, s06 word «توقف» still contradicts its own lead (sheet). Overturn/partial: pink is on «شروع با حدس» (bad, visual-right) — not inverted (sheet). Clock hands ≈9:10–9:15 at sheet scale — “≠ ۰۹:۱۰” not confirmed as a break. S04 ghosts now inside columns (overlap last row instead of cropping). |
| ep-03 CR-003 | **Mixed** | Overturn: pink on «ورودی فوری ناقص» (bad) — correct side (sheet). Confirm: s03 double-stated facts pattern, s05=s07 repeat («هر حدس، وسط کار برمی‌گردد»), voids, s06 widows/equation note, s10 void. Bench “works” confirmed (blank boxes). |
| ep-04 CR-004 | **Partial — s03 downgraded** | Overturned: tape now touches sheet (full-res 03); title break balanced (no «است» orphan); s08 word order correct RTL (full-res 08); s08 now counterfactual «اگر روی پرونده بود…» — contradiction fixed. Confirmed (still flag): A1/A2 step too small (full-res + 375 single), floating black notes, s04/s05/s07 voids + grid sameness, s02 naked «▸» (full-res). My s03 severity: 2/3-equivalent (flagged), not 3 — object is weak, not broken. |
| ep-05 CR-005 | **Mixed** | Overturn: pink on «ترخیص با هشدار پنهان» (bad) — correct (sheet). Confirm: voids, «۷/۸» vs «کامل» tension on s03 (sheet), s06 void. Clock claim not full-verified by me — sheet shows generic tick-less clock; treat as VQ flag, not proven wrong-hands. |
| ep-06 CR-006 | **Mostly confirmed** | Voids, s04 empty columns/clipped-overlap ghosts, s05=s07 near-repeat (sheet), s10 orphan/void pattern all visible. No new full-res contradiction found to overturn its core severities. |
| ep-07 CR-007 | **Mixed** | Confirm: s03 placeholder-bar “invoice” (sheet — the audit’s strongest point stands), voids, teal hero dimmest (sheet). Overturn: pink on «جدول دستی» (bad) — correct side, not inverted (sheet). |
| ep-08 CR-008 | **Mixed** | Overturn: pink on «قفسه بدون رزرو» (bad) full-res 04 — correct; «رزرو» at display size is **legible** full-res 04 — “does not render” overturned at large sizes (small pill instances remain MR-flagged). Confirm: voids, thesis repeat (s05=s07 sheet), ghost-overlap on s04 last row (full-res). |
| ep-09 CR-009 | **Mixed** | Overturn: pink on «دفترچه کاغذی دستگاه» side (bad) — correct (sheet). Confirm: voids, 4-box s05, teal dimness, bench strengths. |
| ep-10 CR-010 | **Mixed** | Overturn: cover stamp complete at sheet scale (not “overlaps+clips” as rendered now); pink on «قیمت شفاهی» (bad) — correct. Confirm: s03 mini-table/real-row duplication pattern (sheet), s04= s05=s07 price-rule repeats (sheet: s05 verdict = s07 statement), voids. |
| ep-11 CR-011 | **Confirmed** | s03 bare rows/no exhibit (sheet), voids, s06 teal dim + >50 % void (sheet), triplet chant visible across beats. Bench blank-box fix noted (sheet) — minor downgrade only. |
| ep-12 CR-012 | **Mixed** | Partial overturn: s06 hero is **legible at full res** (full-res 06) — “illegible” overstates; confirmed as dimmest hero + widow «نشده»/«شد» + repeat s05=s07 (sheet). Overturn: pink on «شمارش عددی» (bad) — correct side. |
| ep-13 CR-013 | **Confirmed** | Chat rows squeezed right on s03 (sheet), voids, s05=s07 repeat (sheet — verdict ochre line = s07 statement), ochre-on-cream small text dim (sheet). Pink salmon clash in ochre volume confirmed as palette friction (s04 sheet), side itself is bad-correct. |
| ep-14 CR-014 | **Mixed** | Confirm: voids, s04 empty columns, s07 empty quadrant (sheet). Overturn: pink on «تماس برای هر پرسش» (bad side) — correct, not inverted (sheet). |
| ep-15 CR-015 | **Mixed — one full overturn** | **Overturned full-res:** s08 statement reads «…می‌ماند» (full-res 08) — no «نمی‌ماند» typo in current file. **Confirmed full-res:** s06 «صبح گم‌شده» cropped at both edges (full-res 06). Confirm: s03 no visual (sheet), voids. Overturn: pink on «تحویل شفاهی» (bad) — correct (sheet). |
| ep-16 CR-016 | **Confirmed** | Largest-void s05 pattern (sheet), s07 near-repeat, s03 bare sheet (sheet). Pink on «امضای کاغذی» (bad) — correct side (sheet; audit did not need inverted-pink severity). |
| ep-17 CR-017 | **Mixed — headline claims overturned** | **Overturned full-res:** pink on «گوشی‌ها و پیام‌ها / پراکنده» (bad) 04 — correct side; s10 ghost complete «CASE ROOM» 10 — no «CASE ROON» crop; s01 stamp inside frame 01. **Partial:** rule×4 — s05 verdict and s03 note no longer print the rule verbatim (sheet: s05 verdict is the mechanism line; rule now mainly s07 + s10 paraphrase) — repeat reduced, not eliminated. **Confirmed:** voids, s03 right-crowded chat rows, s04 ghost striking last row (full-res), CTA still omits مدیر (full-res 10), art-cap slice (full-res 01). |
| ep-18 CR-018 | **Mixed** | Overturn (sheet): s03 lists six places (پذیرش/طراحی/تولید/کیفیت/تحویل/مالی) — “six claimed, four shown” not confirmed. Overturn: pink on «پرونده تکه‌تکه» (bad) — correct (sheet). Confirm: voids, s04 empty columns, s08 gap/micro-type. Caption “ten dossiers” error is text-layer (qa audit) — not visible in slides, out of visual scope here. |
| qa-antislop-and-pack | **Mostly confirmed** | Cover ranking spot-checks match my sheet (003 time-title, 004 A1/A2, 014 direct speech strongest; 015/016/018 weakest hooks). Empty-middle cover diagnosis confirmed. **Overturned:** “black episode pill clipped on all Vol-1 covers” — stamps are inside the frame on current covers (full-res 001/017); the persisting slice defect is the smaller art caption (§4 S01). Corpus caption findings (16/18 save sentence etc.) are text-layer — not re-scored visually. |

**Pattern in the overturns:** the ep-audits were written against an earlier render generation.
Stamp/ghost/bench/clock/pink-side fixes have since landed in the files on disk, while the
layout-system defects (voids, micro-type, s04 emptiness, s05/s07 sameness) were not touched.
Any redesign brief should therefore retire the “broken render” list and fund the layout fixes.

## 6. Mobile (375 px) evidence

At exactly 375 px wide (`mobile-375-weak.jpg`, singles): s01 titles/hooks and s02 lead cards and
s06 heroes and s09 checklists survive; **s03 rows, s04 row text, s08 ledger text/times/pills,
fact-sheet rows, footers and page numbers do not** (≈6–8 px effective). CR-004/03 at 375 px is the
clearest single proof: A1/A2 indistinguishable, row values unreadable, black notes borderline.
Required floor for any re-render: no load-bearing text below 22 px at 1080 px canvas
(≈8 px at 375 px), secondary rows ≥24 px, ledger/pill/time text ≥20–26 px in dark tokens.

## 7. Priority fix order for the redesign (visual only)

1. **Kill the void system** (s01/02/05/06/07/08/10): fixed gaps, content-sized blocks, deliberate
   fills — this alone lifts LA/HI/AD in every episode.
2. **Raise the type floor + dark text tokens** (§6) — lifts TY/MR everywhere; fix CR-004 swatches
   and CR-015 hero crop in the same pass.
3. **s04:** shrink columns, delete/move ghosts, legend the pink block.
4. **S07 3-point distribution** (no empty quadrant) and single save owner (s09).
5. **De-duplicate verdicts** in CR-002/003/010/012/013 (rule once, on s07).
6. **Cover art-caption slice + ghost trapezoids** (s01, all eps) and page-counter LTR fix.

*Sheets verified loaded (18/18 covers, 18/18 finals, 10/10 per episode sheet, 16/16 mobile thumbs).*
