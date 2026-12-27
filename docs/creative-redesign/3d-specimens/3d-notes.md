# Agent 07 — 3D Specimens (Three.js, procedural)

**ILLUSTRATIVE / CONCEPTUAL — not to scale, no clinical accuracy claimed.**
Blender is not installed; everything below is generated in code with Three.js
(`frontend/node_modules/three`, r186) and rendered with Playwright/Chromium.
No downloads, no AI image generation, no fabricated measurements or labels.

## Deliverables (all 1080×1350, sRGB)

| File | View | Background | Use |
|---|---|---|---|
| `illustrative-arch-hero-paper.jpg` | Arch, ¾ high diagonal | Paper `#EFE5D4` (Case Room bone) | Cover / evidence slide hero |
| `illustrative-arch-front-dark.jpg` | Arch, front elevation | Midnight `#07121E` (Case Room `.dark`) | Dark cover, negative space top/bottom for titles |
| `illustrative-arch-hero-transparent.png` | Arch, ¾ hero | Transparent (RGBA) + soft ground shadow | Composite onto any slide bg |
| `illustrative-crown-still-life-paper.jpg` | Seated molar crown on titanium abutment + loose premolar crown + blank shade tab | Paper | Product-style still life |
| `illustrative-crown-still-life-dark.jpg` | Same, front-low | Midnight | Dark variant |
| `illustrative-crown-still-life-transparent.png` | Same, hero | Transparent (RGBA) | Composite |

Every still carries burned-in specimen labels (top-left code chip, top-right
`ILLUSTRATIVE` stamp, bottom notes). To use a still label-free, crop roughly
the top 95 px and bottom 95 px, or cover with slide rails — the chips sit at
40 px insets in those bands. Re-render label-free variants by hiding `.plate`
in the HTML if preferred (see below).

## Scene files

- `arch-geometry.mjs` — procedural builders: lofted-ring tooth crowns
  (central/lateral/canines with incisal-ridge pinch and a canonical tip;
  premolars with 2 cusp domes; molars with 4), swept gum ridge, solid plaster
  model-base slab, plinth, lathe-turned abutment with hex base + screw hint.
- `dental-arch-scene.mjs` — upper-arch form: 14 crowns (7 per side, wisdom
  teeth omitted) along an elliptical arch on a gum ridge + plaster base,
  teeth-up bench presentation as on a study model.
- `crown-still-life-scene.mjs` — molar crown seated low on a titanium
  abutment, one loose premolar crown tipped toward camera, blank shade-tab
  prop (no markings).
- `studio.mjs` — renderer/lighting/environment shared setup.
- `dental-arch.html`, `crown-still-life.html` — 1080×1350 shells with the
  label overlay; URL params `?view=hero|front&bg=paper|dark|alpha`.
- `render-stills.cjs` — Playwright renderer (chromium `channel:'chrome'`,
  viewport 1080×1350, `deviceScaleFactor:1`, same pattern as
  `compose-case-room.cjs`). Re-run all: `node docs/creative-redesign/3d-specimens/render-stills.cjs`
  or `--only=arch-hero-paper,…`. Any view/bg combination can be rendered by
  adding a job or opening the HTML with those params.

## Materials & lighting (as built)

- Enamel: `MeshPhysicalMaterial` ivory `#F1E7CF`, roughness 0.38, clearcoat
  0.5, sheen — seeded per-tooth tint jitter (fixed seed `20261227`, fully
  reproducible).
- Gum: muted rose `#B26B5C`, roughness 0.58, slight sheen. Plaster:
  `#E7DCC4`, roughness 0.95. Plinth: charcoal `#161A1E`, roughness 0.82.
- Ceramic crowns: `#EEDFC2`, roughness 0.28, clearcoat 0.9. Titanium:
  metalness 0.95, roughness 0.36. Dark steel screw hint.
- Environment: three.js `RoomEnvironment` (no downloaded HDR), intensity 0.38.
- Lights: warm key directional (shadows, 2048 PCF-soft), cool rim, soft fill,
  hemisphere. ACES tone mapping, exposure 1.0 (paper) / 1.12 (dark),
  sRGB output, seamless same-colour ground + fog. Transparent variants use a
  shadow-catcher plane only.

## Limitations (read before publishing)

- Proportions are authored relative units, **not millimetres**; tooth forms
  are anatomically plausible but stylised. Cusps are blended domes (a soft
  crease is visible at very close crop); incisal edges are a pinched-ring fan
  cap, not true cutting edges.
- Arch is shown teeth-up on its model base (presentation choice); there is no
  palate/rugae anatomy — the plaster base top shows inside the horseshoe.
- Crowns are solid (no hollow intaglio); do not use a view looking into the
  neck opening of the loose crown. Abutment screw is a surface hint only.
- Wisdom teeth omitted from the arch (14 teeth). No depth of field.
- The dark plinth disc is part of each specimen (a tabletop, cropped by the
  frame edges in hero views) — transparent PNGs are not "floating teeth".

## Integration notes for the main agent

- Paper JPGs drop straight onto `bone` slides (`#EFE5D4`); dark JPGs onto
  `.dark` slides (`#07121E`) — backgrounds match by construction.
- For compositing, prefer the transparent PNGs and place the specimen in the
  middle band of the 4:5 frame; their soft shadow is already baked on the
  alpha channel. Keep the burned `ILLUSTRATIVE/CONCEPTUAL` caption visible
  (or crop only the corner chips and re-add the caption in-layout).
- To re-render without the plinth or labels: edit the scene files (plinth is
  one `buildPlinth` group per scene; labels are the `.plate` div) and re-run
  `render-stills.cjs`. No other assets are needed.
