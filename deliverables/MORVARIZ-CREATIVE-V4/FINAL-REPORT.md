# MORVARIZ Creative V4 — Final Report

**Deliverable:** `deliverables/MORVARIZ-CREATIVE-V4/` + local `Morvariz-Creative-V4-18x10.zip` (no commit/push, per standing safety rule).

## What changed vs V2 (kept) and V3 (rejected)
- **Kept from V2:** warm light editorial system, Persian display type, per-volume accents, episode subjects/stories, accuracy-corrected slide data.
- **Rejected from V3:** dark Lab Noir system (user verdict: worse). V4 returns to the light system and raises its quality.
- **Removed everywhere (user screenshots addressed):** the old header lockup (icon + series name) → replaced by a **typographic `MORVARIZ` masthead only** (Space Grotesk 700, tracked — no icon, no logo image). The entire footer strip (episode code + series name + disclaimer line) is **deleted** — slides end at content. Zero old-identity strings in text, filenames, or raster (grep-verified, Latin + Persian forms).
- **Text overlaps eliminated by construction:** all layout is in-flow; previous absolute sticky-notes are now inline chips inside the sheet; sheet/ledger/card rotations removed (they caused rect-level false overlaps and visual tilt). A render-time detector measures pairwise text-rect overlap + out-of-canvas on every slide: **final run = 0 collisions, 0 overflow on all 180.**

## Images (real photography added)
The repo contained no lab photography. 25 frames from a Pexels dental-laboratory series (Ivan Babydov, Pexels License — free to use; credited in the package) were downloaded at 1600px and assigned: **all 18 covers are photo-led editorial covers** (CAD workstation, impression trays, shade work, delivery handover, powders/stock, milling interior, gloved-hands rework, materials, technician portrait, night bench, neon scan mold, lab benches, mold casting, polishing, mixing table, furnace, final inspection) + evidence insets for 7 more episodes. The five V2 handmade sketch covers (clock/gauge/chart doodles) were retired. Every photo slide carries an in-flow caption «عکس تصویری» — illustrative photos are never presented as Morvariz's own facility. Product screenshots remain labelled demo-data; shade swatches remain schematic (labelled in alt/caption accuracy notes). 3D models from the V3 library (arch/crown/bridge) remain available but V4 covers are photo-led per user direction.

## Copy (10 parallel agents)
Persian captions fully rewritten/deepened (anti-formula: no repeated «در Morvariz» openings, varied/no CTAs, concrete bench details); EN/AR/DE independently humanised. Accuracy re-audit (12 SOFTEN, 1 FALSE) applied: delivery lifecycle corrected in EN/AR/DE (no "in transit"), urgent-priority gate removed from all captions, conditional-release conditions completed, manual-tracking disclaimers added to EN/AR/DE 006, root-cause disclaimer appended to all 72 captions, slide-level replacements baked into the renderer (001 rule, 002 rule/footer, 005 bench/evidence, 006 rule/bench/row/root labels, 009 row/steps, 014 rows, 015 row, 016/017 version wording, 008 verdict fill). Typography audit froze: Estedad display/editorial + Shabnam body + Space Grotesk Latin (masthead/numerals), Lalezar restricted to single ZWNJ-free poster words. Strategy: 3 arcs of 6, Sat–Thu 09:30/20:00 Tehran, no night slots.

## Quality evidence
- Pilot CR-001/004/017 rendered and full-res reviewed first (3 iterations: header/footer removal, photo covers, in-flow notes, rotation removal, distribution fixes), then validated system applied to all 18.
- All 180 slides: collision detector clean; contact sheets (18 carousels + covers) generated and visually reviewed; flagged slides re-inspected at full resolution (covers, evidence 03s, compare 04s, scene 02s).
- Technical QA (`qa-check.mjs`): **ok:true** — 18×10, 1080×1350 RGB JPEG, 288 manifested files hash-matched, captions ×4 + alt (≤620 chars, no mid-word truncation) + info per episode.
- Identity gate: **0 hits** text + filenames.

## Remaining limitations (honest)
- Photos are Pexels stock-style lab photography (licensed, labelled illustrative) — not Morvariz's own lab; a real shoot remains the top future upgrade.
- Some scene/rule/closing slides retain deliberate breathing space (distributed, not clustered); typographic covers for 5 episodes are intentionally quieter than photo covers.
- Contact-sheet review is reduced-size; native-res inspection covered the pilot (30 slide-views across iterations), all covers, and every flagged slide — not 180 separate native viewings.
- No commit/push/release made (local only). V2/V3 packages preserved untouched.

## Reproduce
```
node docs/creative-v4/engine/compose-v4.cjs
node docs/creative-v4/engine/build-package-v4.cjs
node docs/creative-v4/visual-qa/make-contact-sheets.cjs
node docs/creative-redesign/scripts/qa-check.mjs deliverables/MORVARIZ-CREATIVE-V4 --json
```
Engine: `docs/creative-v4/engine/` (compose-v4.cjs + zine-v4.cjs). Agent docs: `docs/creative-v4/00–16`.
