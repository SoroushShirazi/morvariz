# 3D Landing Art Direction

One coherent visual system, three rendering tiers. No new WebGL renderers
beyond what exists today (hero tooth, journey arch, studio showcase).

## Tier 1 — Real interactive WebGL (existing, kept)

| Section | Scene | Job | Cost control |
|---|---|---|---|
| Hero | `HeroTooth` procedural incisor, lazy chunk, idle spin + pointer parallax | Instant 3D credibility; CTA never waits for it | Lazy import; single frame under reduced-motion; pauses offscreen/hidden |
| Journey | `ArchViewport` (BodyParts3D sample, marker rides upper arch) | Spatial story of the workflow stages | Lazy chunk; one renderer; marker only |
| Studio showcase | `ArchViewport` (BodyParts3D, 28 teeth, jaw toggles, presets, selection) | Primary proof: rotate/zoom/select a real mesh | Lazy chunk; sample-labeled; full disposal |

Section 2 demo board and tour tabs keep their accurate SVG line-art previews
(same tooth glyph family, cyan on midnight) — they are *illustrations of UI*,
not fake 3D, and are labeled as such.

## Tier 2 — Shared CSS-3D motif system (new, zero WebGL cost)

One `SectionMotif` component (`frontend/src/landing/SectionMotif.tsx`),
`aria-hidden`, static under reduced-motion, symmetric (RTL-safe), inline-flex
so it can never break layout or overflow:

- `layers` — stacked translucent sheets = fragmented records becoming one
  case file (problems section: disconnected → traceable).
- `orbit` — ring + satellite dot = tasks/measurements orbiting the case
  (pillars, tour anchor).
- `stack` — filed sheets = versions stacking with history (how-it-works,
  integrations/format stack, security record layers).
- `grid` — dotted lattice = coverage/checks (QC, AI rules honesty, footer).

Why CSS-3D, not more canvases: §7.7/§12 budgets (no extra WebGL contexts, no
LCP/CLS risk, no battery cost, works with JS-delayed/WebGL-blocked). Meaning
always lives in HTML copy, never inside the motif.

## Tier 3 — Static honesty (no 3D where it would lie)

AI concepts (dashed-border cards, labeled concept), planned formats/connectors
(text badges), dentist portal (text only, "planned"). No animated scene may
imply a live capability.

## Asset register (licensed, verified)

- BodyParts3D dentition: `frontend/public/models/bodyParts3D-teeth.stl`
  (1,986,484 bytes reordered) + `.mapping.json`, CC-BY-SA-2.1-jp, DBCLS
  attribution rendered under the showcase + `public/models/ATTRIBUTION.md`.
  28 shells, roots, NO gingiva (source has none; none invented). Class B.
- Hero tooth: procedural incisor in-repo (`toothGeometry.ts`), no license
  surface, stable deterministic mesh.
- OG social image: `frontend/public/og-cover.png` — a real screenshot of the
  shipped hero (1200×630), regenerated from the running app, never a mockup.
  Referenced relatively (`/og-cover.png`); absolute production URL is a
  deployment unknown — documented, not invented.

## Fallbacks (all verified in E2E or code)

WebGL missing → hero fallback panel + showcase `ViewerFallback` (actions +
copy intact). Sample fetch failure → honest fallback (tested). Reduced motion
→ single static frames, no idle spin, no marker tween, motifs static.
