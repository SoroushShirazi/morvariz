# Login Molar — Art-Direction Spec

Reference style: white wireframe upper-molar illustration, luminous thin lines,
technical-measurement vibe, floating over a midnight studio backdrop.
Applies to `frontend/src/auth/LoginStage.tsx` + `frontend/src/components/AuthFrame.tsx`
(fa RTL + en LTR). This is a spec only — no code edits.

Current implementation anchors (do not drift without updating this spec):
crown `SphereGeometry(1, 128, 96)` authored detail, login display proxy
`composeMolar(36, 28)`, roots `RADIAL_SEGMENTS 16 × RINGS 20` (cubic-bezier spines),
tooth `0xf2f9ff / 0.82` + colourless depth prepass (far-side occlusion, no shell),
ring `Torus(4.6, 0.03) 0x8edfff / 0.5 @ y 3.2`,
glow sprite `22×22 @ (side×0.55, GROUP_Y+4·scale, −9) / 0.5`, particles `150 / 0.14 / 0.45`,
camera `fov 33, CAM_Z 40`, group `x ±7.3, y −9.2 (mobile banner −4.2), scale 0.68`,
settled rotation `(0.2, −0.42, 0)`. Tooth is crown-UP (no flip).
Look/trims live in `molarStageLook.ts` factories, wired by LoginStage (assembler-owned).
AuthFrame story: grid `1.02fr/1fr`, copy `max-w-[24rem] xl:[25rem]`, headline `17ch`,
sub `36ch`, ticks `0.87rem/py-3`, double scrim veil (see AuthFrame.tsx:139-141).

## 1. Tooth placement in frame (roots NEVER cross headline text)

- Desktop 1600×900 (two-column grid `1.12fr / 1fr`, story column `max-w-[30rem]`,
  headline `max-w-[20ch]` at ~2.1–2.5rem):
  - LTR (`mirror=false`): group x = **−7.3** (specimen leans to the visual-left
    story side). Camera lookAt x = `side × 0.55` = **−4.0**.
  - RTL (`mirror=true`, fa default): group x = **+7.3** (mirrored to visual-start
    = right side where the story column sits). Camera lookAt x = **+4.0**.
  - Never center the tooth at x = 0 on desktop — the form sheet occupies the
    opposite half and the headline occupies the story half; centered placement
    guarantees a roots-behind-text collision.
  - Vertical: group y idle = **−9.2 ± 0.3** float (7.2 s period), mobile banner
    **−4.2 ± 0.3** (story hidden below `lg`, so the crown recentres in the
    banner). Crown must sit BELOW the ticks block in the free band above the
    secure-session note; roots bleed off the bottom edge, never upward into
    the headline block.
  - Crown is the hero: the occlusal table (cusp tips ~y +5.9) must read
    fully in the open band; root apices (~y −6.0) bleed off-canvas — that is
    acceptable, even desirable.
- Mobile 390×844 (stage = `34dvh / min-h 240px` banner above the sheet,
  sheet overlaps with `−mt-6` + rounded top):
  - Keep the same ±7.3 side offset logic, but the banner is narrow: the fit
    threshold `h < 560 → fit 0.8` fires (banner ≈ 287 px tall), dollying
    `CAM_Z 40 → 32`. This is a deliberate cinematic crop: crown monumental
    and centered-ish in the banner, roots bleeding off the bottom edge behind
    the sheet overlap. Do NOT "fix" this by shrinking the tooth further.
  - The story column is `hidden` below `lg` — there is no headline to collide
    with on mobile. The only constraint is: crown fully visible, roots may crop.
- Story-column scrim (`auth-story-scrim`) stays between tooth and text at all
  times; if roots ever read through headline glyphs, increase scrim density —
  never move the text.
- Focus dolly (`focusMix → CAM_Z − 2.4`, lookAt stays `side × 0.55`) must not
  push roots laterally into the headline: dolly is z-only plus rim/key/glow
  brightening, no x-pan.

## 2. Camera (fov / position / fit thresholds)

- FOV: **33** (long-lens, near-orthographic technical-illustration feel).
  Do not go wider than 35 — wide FOV bends the roots and breaks the
  measurement-drawing look. Do not go below 28 — the tooth flattens into a plate.
- Base position: **(0, 0.5, 40)**, lookAt **(side × 0.55, −0.5, 0)**.
  The 0.55 tracking factor keeps the specimen framed while leaving breathing
  room on the form-sheet side.
- Entrance dolly: **48 → 40 over 1.5 s**, cubic-out (`1 − (1−t)³`).
  No faster than 1.2 s (jarring), no slower than 1.8 s (login feels laggy).
- Fit thresholds (single breakpoint, keep it):
  - `h ≥ 560 → fit 1.0` (full specimen, desktop + landscape).
  - `h < 560 → fit 0.8` (phones, portrait tablets: closer base distance,
    crown-monumental crop, roots bleed).
  - Do not add width-based fit branches — aspect is already handled by
    `camera.aspect = w / h`; a second axis of fit logic causes oscillation on
    window resize.
- Parallax: **±1.2 x / ±0.8 y** on camera, smoothed at rate 5 (`expK`),
  fine-pointers only (`hover:hover + pointer:fine`). Rotation coupling
  **0.14 yaw / 0.08 pitch** on top of idle
  (yaw 0.09 @ 33.4 s, pitch 0.05 @ 21.6 s). Never exceed ±2.0 camera units —
  the roots would swing into the text.
- Settled static frame (reduced-motion / fallback parity): group
  **(0.2, −0.42, 0)** at scale **TOOTH_SCALE = 1.0**, ring `rotation.y = 0.4`,
  camera `(0, 0.5, 40 × fit)`, lookAt `(side × 0.55, −0.5, 0)`.

## 3. Wireframe density balance (dense crown detail vs sparser roots)

Goal: crown reads as precision instrument; roots read as elegant scaffolding.
Current geometry is crown-heavy already (128×96 sphere ≈ 12.5k verts vs
3 × 20×16 tubes ≈ 1.0k verts) — keep that ratio, trim the roots slightly.

- Crown: keep **`SphereGeometry(1, 128, 96)`** (128 width × 96 height segments).
  - Floor: never below **72 × 48** — the 5 cusps + central fossa + cross
    fissures + Carabelli bump collapse into mush below that.
  - Ceiling: never above **128 × 96** — wireframe lines merge into a solid
    white mass under ACES tone mapping and kill the "thin luminous line" look.
  - Micro-noise amplitude stays **±0.02** (`(hash − 0.5) × 0.04`); larger noise
    reads as damage, not anatomy.
- Roots: reduce each tube to **`RADIAL_SEGMENTS 14 × RINGS 16`**
  (from 20 × 20). Three roots × 224 quads ≈ 672 quads total — airy, elegant,
  still smooth along the bezier spine.
  - Floor: never below **10 × 12** — flutes + elliptical cross-section
    (z-radius 0.85×) start faceting visibly below 10 radial.
  - Keep the longitudinal flute term (**0.09 × cos²θ × sin(πt)**) — it is the
    only root detail that survives wireframe; dropping it makes roots look
    like plain cones.
  - Keep apex radii **0.06–0.08** and `rStart` 1.05–1.6: hairline tips are the
    intended elegance; blunt tips look broken at wireframe density.
- Density ratio target: crown wireframe edges : all-root edges ≈ **4:1 to 5:1**.
  If a future geometry change breaks this ratio, thin the roots first —
  never thin the crown.

## 4. Line color / opacity / glow (luminous-but-legible over midnight `#070b16`)

- Tooth wireframe: `MeshBasicMaterial`, **color `0xf2f9ff`, opacity 0.82**,
  unlit (every strand reads at full brightness — this is the reference look).
  A colourless depth prepass (`colorWrite: false`, same geometry, renderOrder
  below the wire) occludes far-side strands so the specimen reads as a solid
  form instead of a fuzzy superposition.
  - Allowed band: opacity **0.75–0.90**. Below 0.75 the crown goes grey against
    the scrim; above 0.90 the cusp cluster blows out to pure white under
    `toneMappingExposure 0.85`.
  - Color must stay blue-white (`0xeef6ff`–`0xf6fbff`); never pure `0xffffff`
    (blooms) and never warm white (fights the clinical-teal accents).
- Lights exist for shadow-catcher + halo response only (wireframe is unlit):
  key `1.55 + focus × 0.3`, rim `0x648bff 1.0 + focus × 0.8`,
  fill `0x8972ff 0.45`, ambient `0xdbeafe 0.22`. Focus brightening is the
  "room leans in" cue — keep the rim-dominant ratio.
- Glow disc: sprite scale **22×22 at (side×0.55, −2.6, −9)**, opacity
  **0.50 + focus × 0.35** (max 0.85), additive, texture alpha peak 0.55 with
  `pow(1−d, 2.4)` falloff. Never larger than 40 — it fogs the form sheet edge.
- Particles: **150 points, `0x8edfff`, size 0.14, opacity 0.45**, additive,
  drift **+0.55 units/s**, wrap ±17. Never above 200 points or 0.6 opacity —
  dust must not read as snow over the headline.
- Floor shadow: `ShadowMaterial` opacity **0.28**, plane 60×60 at y = −15.5.
  Shadow camera box ±16, near 1 / far 90, bias −0.0004, normalBias 0.4.
- Legibility scrims (in `AuthFrame`, not the stage) are load-bearing:
  top radial `teal/0.10` glow + vertical `07_0b_16/0.25 → transparent →
  07_0b_16/0.88` melt. Never flatten the bottom stop below 0.8 — the sheet
  edge needs the melt.

## 5. Measurement ring size / position relative to the crown

- Geometry: **`TorusGeometry(4.6, 0.03, 12, 180)`**, rotated flat (`rotateX π/2`),
  `0x8edfff` at opacity **0.50**.
- Position: **y = 3.2** — girdles the crown at the waist (crown spans roughly
  y 0.8 to 7 post-sculpt; ring sits mid-crown so the occlusal table reads
  above it and the roots exit below it).
  The ring must encircle the crown's waist, NOT the root mid-shaft and NOT the
  occlusal table.
  - Allowed vertical band: **2.6 to 3.8**. Higher chokes the cusps; lower
    slides onto the divergent roots where the 4.6 radius no longer clears them.
- Radius: **4.6 vs crown RX 3.9** → ~0.7 units of clearance. Tighten to 4.5
  minimum (grazes the mesial/distal bulge); loosen to 5.4 maximum (loses the
  "measured specimen" read and drifts toward the text).
- Tube thickness **0.03** (hairline) — never above 0.05; the ring is annotation,
  not jewelry. Segments (12 × 180) stay — a faceted ring breaks the metaphor.
- Motion: slow rotation `0.4 + t × 0.05` rad/s. Keep ≤ 0.1 rad/s — faster reads
  as a spinner, not a gauge. Static settled value: `rotation.y = 0.4`.
- Relationship to `StageAnnotations`: the 3D ring is the crown's gauge; the
  2D `FDI 16` badge (`start-[6%] top-[12%]`) and tick motif
  (`bottom-[10%] end-[8%]`, heights 10/14 alternating) are page furniture.
  Never align the ring to the badge — they live in different depth planes and
  forced alignment breaks on every aspect ratio.

## 6. What must stay untouched

- Form sheet: porcelain `var(--bg)` work sheet, header (`BrandGlyph` +
  `LanguageSelect`), eyebrow + `h1` + children flow, sheet footer note.
  No tooth, ring, glow, or particle may render above sheet content or intercept
  pointer events (stage is `absolute inset-0`, `aria-hidden`, pointer-inert).
- Story copy: headline (`authHeadline`), sub (`authSub`), three ticks
  (`authTick1–3`), secure-session note (`authSecure`) — all dictionary-backed
  in fa/en/ar/de. No new English-only strings, no raw keys, no lorem ipsum,
  no invented metrics/vendors/certifications. Story column stays
  `aria-hidden`-decorative (the form owns the only `h1`); ticks stay numerals/
  unitless motif, never a measurement claim (the specimen is a stylized
  illustration, not a clinical model).
- Reduced-motion + fallback behavior (contract, do not weaken):
  - `prefers-reduced-motion`: one static settled frame, no loop, no parallax,
    no entrance dolly — plus CSS entrances collapse to `{}` via
    `useReducedMotion` and motion stays `transform`/`opacity` only.
  - WebGL/context/scene failure → `MolarEngraving` SVG plate fallback
    (`h-[86%]`, cyan, 0.40), centered, `aria-hidden`, no motion. Lazy-load
    boundary (`Suspense` + plate fallback) stays so three.js never enters the
    login entry chunk.
  - Pause when tab hidden or stage off-viewport; full GL dispose on unmount
    (StrictMode double-mount safe); per-frame context-lost poll → `failOver()`.
- Accessibility: stage canvas + fallback + annotations are `aria-hidden`;
  every action lives in the form column. Touch targets ≥ 44 px, visible focus,
  semantic headings (single `h1` in the form). `FDI 16` badge is numerals-only
  with `dir="ltr"` so it never flips/mangles in RTL.
- Layout skeleton: `lg:grid-cols-[1.12fr_minmax(0,1fr)]`, mobile banner +
  `−mt-6` sheet overlap, desktop fixed full-bleed stage. Direction mirroring
  via `dir`/`start`/`end` logical properties only — no hardcoded left/right
  swaps that break fa RTL.
