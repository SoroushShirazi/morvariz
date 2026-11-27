# LoginStage composition fix — exact edit spec (follow-up agent: apply, do not redesign)

> Status (assembler): SUPERSEDED — do not apply. This spec's prescriptions
> (`SIDE_X 5.0`, `GROUP_Y 3.0`, flipped crown) were written against the v1 molar
> and are falsified by the shipped v5 (SIDE_X ±7.3, GROUP_Y −9.2/−4.2, scale
> 0.68, crown-UP). Kept as analysis history only; see `login-v5-composition.md`
> for the adopted alternative analysis and `login-molar-art-direction.md` anchors.

Scope: `frontend/src/auth/LoginStage.tsx` ONLY. This file is the spec; no source file has been modified.
Line numbers below refer to `LoginStage.tsx` as read (464 lines). Verify anchors with `grep -n` before editing —
if any anchor mismatches, STOP and re-derive, do not guess.

## 0. Ground truth (all numbers below come from these constants)

- Camera: `PerspectiveCamera(33, …)` (L168), `CAM_Z = 40` (L169). `tan(33°/2) ≈ 0.2962`.
- Lateral: `side = mirror ? +7.3 : -7.3` (renderSettled + loop). `camera.lookAt(side*0.55, …)`.
  Net screen offset of tooth centre ∝ `side·(1−0.55) = side·0.45` → LTR net −3.29 world.
- Vertical: `group.position.y = −9.2 + float ±0.3` (7.2 s period; mobile banner
  `MOB_GROUP_Y = −4.2` when `fit < 1`). `camera.lookAt(…, -0.5, 0)`,
  `camera.y = 0.5`. Scale `TOOTH_SCALE = 0.68`.
- Tooth (crown-UP, no flip — `rotation.x = 0.2` pitch only):
  - `molarCrown.ts`: `EXPONENT = 3.1`, `TABLE_Y = 5.35` (blend 0.62), cusps
    MB 0.68 / DB 0.50 / MP 0.74 / DP 0.46 / 5th 0.26, fossa 0.65/1.0, cross
    fissures 0.55/0.36 with rim-persistent envelopes + notched marginal ridge;
    crown bbox x ±4.08, y 1.0..6.23 (display proxy 36×28).
    `molarRoots.ts`: cubic-bezier spines with common trunk (p0.y 2.8, rStart
    2.0/1.55/1.4) + furcation, taper exponent 0.85, blunt dome apices
    `~y −6.0` (measured minY −6.19), rEnd 0.45/0.40/0.40. Total height ≈ 12.4 world.
  - In group space: crown centre ≈ **y +3.6**, root tips ≈ **−6.0**.
  - No enamel shell: a colourless depth prepass (`colorWrite: false`, same
    geometry) occludes far-side wire strands instead.
- Ring: `TorusGeometry(4.6, 0.03, 12, 180)` at `y = 3.2` — child of `group`, so it already
  tracks group offsets; 4.6 is ~0.7 world looser than the 3.9 silhouette.
- Glow: `scale.set(22, 22, 1)` in **scene** space, tracked per-frame to
  `(side×0.55, GROUP_Y + 4·TOOTH_SCALE, −9) = (side×0.55, −2.6, −9)` while the
  tooth sits at ±6.6.
- `fit.current = h < 560 ? 0.8 : 1` (L312). Mobile banner (`AuthFrame.tsx` L118: `h-[34dvh] min-h-[240px]`)
  at 390×844 → mount ≈ 390×287 → fit 0.8 → z ≈ 32. Desktop 1600×900 → mount 1600×900 → fit 1 → z = 40.
- Desktop frame math (1600×900, aspect 1.778, z=36): halfH = 10.66, halfW = 18.96. Tooth centre NDC x
  ≈ −2.925/18.96 ≈ −0.154 → ≈ 42% screen; crown half-width 3.9 → ±10.5% → tooth spans ≈ 32–53% screen.
  Story headline glyphs (`AuthFrame.tsx` L153–159, `max-w-[20ch]` + `px-10` in left column) end at ≈ 36%
  screen; ticks list (`max-w-[30rem]`, L160) reaches ≈ 42.5%. So today the crown's left edge kisses the
  headline glyphs and the roots (world y up to +10, NDC y ≈ +1.03 → off the top through the headline band)
  strike through the headline block. Vertically the crown centre (−4.2 vs lookAt −1 → NDC −0.30) sits in
  the lower-middle while root tips own the headline band — inverted hero hierarchy.
- Geometry note (why this spec moves y/z more than x): with the coupled `lookAt(side·0.55)` rig, ANY lateral
  position at hero size overlaps either the story text or the opaque porcelain sheet (sheet starts ≈ 52%
  screen; parking fully clear of the 12.5–42.5% story band needs `side ≈ +1.75`, i.e. behind the sheet, or
  `side < −40`, i.e. off-screen). Strict zero-overlap at hero size is impossible in this layout — the
  `auth-story-scrim` + gradient scrims (`AuthFrame.tsx` L130, L140) exist precisely because overlap is
  by design. The achievable fix, specified below: bleed the root tips off the top edge, centre the CROWN
  (not the roots) on the open band with a slight inboard nudge + modest dolly-out, re-seat ring/glow on
  the crown, and accept ≤ ~35px residual ticks-row underlap at the crown's left edge (legible via scrim).

## 1. Lateral — whole tooth off the headline glyphs (both viewports)

**E1a — L169, introduce named constants.** After:
```
      const CAM_Z = 36;
```
insert:
```
      const SIDE_X = 5.0;
      const GROUP_Y = 3.0;
```
and change `CAM_Z` value per E2 (single edit block, L168–169).

**E1b — L354 (renderSettled).** Before:
```
        const side = mirrorRef.current ? 6.5 : -6.5;
```
After:
```
        const side = mirrorRef.current ? SIDE_X : -SIDE_X;
```

**E1c — L394 (loop).** Before:
```
        const side = mirrorRef.current ? 6.5 : -6.5;
```
After:
```
        const side = mirrorRef.current ? SIDE_X : -SIDE_X;
```

Rationale: |side| 6.5 → 5.0 moves the tooth inboard toward the story/sheet gutter (LTR net −2.925 → −2.25;
with E2's z=40: centre NDC −0.107 → ≈ 44.7% / 715px @1600×900; crown spans ≈ 566–862px). Combined with E2's
vertical lift, the crown's left edge lands ≈ 4px right of the headline glyphs' right edge (≈ 570px) — clear
of glyphs; residual ticks-list underlap (ticks reach 680px) is vertical-band, handled by E2 + scrim.
`mirror` sign logic is untouched, so RTL mirrors exactly (story-side in RTL). Mobile 390×844 (z_eff = 32,
halfW ≈ 12.87): centre ≈ 41% (160px), crown spans ≈ 101–219px — centred in the 390px banner, clear of both
edges. Do NOT increase |side| — outboard moves the tooth INTO the headline centre (≈ 27.5% screen).

## 2. Vertical hero — crown, not root tips (both viewports)

**E2a — L169.** Before: `const CAM_Z = 36;` After: `const CAM_Z = 40;`
(CAM_Z shares the edit block with E1a.)

**E2b — L355 (renderSettled).** Before:
```
        group.position.set(side, 0, 0);
```
After:
```
        group.position.set(side, GROUP_Y, 0);
```

**E2c — L397–398 (loop).** Before:
```
        group.position.x = side;
        group.position.y = Math.sin((TWO_PI / 7.2) * t) * 0.35;
```
After:
```
        group.position.x = side;
        group.position.y = GROUP_Y + Math.sin((TWO_PI / 7.2) * t) * 0.35;
```

**E2d — L359 (renderSettled lookAt).** Before:
```
        camera.lookAt(0, -1, 0);
```
After:
```
        camera.lookAt(side * 0.55, -0.5, 0);
        glow.position.set(side * 0.55, GROUP_Y - 4.2, -9);
```

**E2e — L419 (entrance dolly) + L386 comment.** Before:
```
        const z = (44 - (44 - (CAM_Z - 2.4 * focusMix)) * introEase) * fit.current;
```
After:
```
        const z = (48 - (48 - (CAM_Z - 2.4 * focusMix)) * introEase) * fit.current;
```
and L386 comment `Entrance dolly: 44 → 36 over ~1.5s.` → `Entrance dolly: 48 → 40 over ~1.5s.`

**E2f — L421 (loop lookAt).** Before:
```
        camera.lookAt(side * 0.55, -1, 0);
```
After:
```
        camera.lookAt(side * 0.55, -0.5, 0);
        glow.position.set(side * 0.55, GROUP_Y - 4.2, -9);
```

Rationale: GROUP_Y +3.0 puts the flipped crown centre (local −4.2) at world −1.2, ≈ lookAt height (−0.5):
crown is frame-centre (the hero). Root tips (local +10 → world +13) sit NDC +1.15 above centre @1600×900 —
bled off the top edge per the existing "roots bleed off-canvas" contract (L309–311 comment), instead of
crossing the headline. CAM_Z 36 → 40 dollies out ≈ 11% (tooth height 92% → ≈ 83% of frame; crown ≈ 269px
@1600) so the specimen fits the band without touching the secure-note row. lookAt y −1 → −0.5 recentres on
the lifted crown. Focus dolly (`− 2.4·focusMix`) and intro sweep ratio are preserved (48→40 keeps the 8-unit
sweep). Mobile: crown centre ≈ 54% banner height, crown bottom ≈ 79% (above the −mt-6 sheet overlap),
roots off-top — crown fully framed. renderSettled (reduced-motion) gets identical values — static frame
must match the settled loop frame.

## 3. Ring — seat on the ≈7.8-wide crown

**E3 — L246.** Before:
```
      const ring = new THREE.Mesh(new THREE.TorusGeometry(4.9, 0.03, 12, 180), ringMaterial);
```
After:
```
      const ring = new THREE.Mesh(new THREE.TorusGeometry(4.4, 0.03, 12, 180), ringMaterial);
```
L248 `ring.position.y = -4.4;` — NO CHANGE (already correct: flipped crown centre is local −4.2; −4.4
rings it with 0.2 clearance; ring is a group child so E1/E2 carry it automatically).

Rationale: crown silhouette half-width = RX 3.9 × shell 1.025 = 4.0 (`molarGeometry.ts:38`,
`LoginStage.tsx:226`); 4.4 gives ≈ 0.7 clearance for the −0.35 yaw tilt. 4.9 was ≈ 1.2 loose and read as
a detached halo. Tube (0.03), segments (12, 180), opacity, `renderOrder = 2`, `rotation.x = PI/2` flat ring —
all unchanged.

## 4. Glow — frame the crown, track the specimen

**E4a — L274.** Before: `glow.scale.set(34, 34, 1);` After: `glow.scale.set(24, 24, 1);`
**E4b — L275** (`glow.position.set(0, -1, -9);`) — keep as creation default; per-frame tracking is added
by E2d (renderSettled) and E2f (loop): `glow.position.set(side * 0.55, GROUP_Y - 4.2, -9)` (z = −9 unchanged).

Rationale: 24 world at ≈ 49 units camera distance ≈ 83% of half-frame-height — a halo around the 7.8-wide
crown, not a 117% full-screen wash (34). x tracks the lookAt axis (`side·0.55`) so the glow sits behind the
tooth in BOTH LTR and RTL instead of viewport centre; y = GROUP_Y − 4.2 = −1.2 = lifted crown-centre height.
`SpriteMaterial` (map, additive, `depthWrite: false`), base opacity 0.5 + focusMix·0.35 (L418) — unchanged.

## 5. Short banners — `fit.current`

**E5 — L312.** NO CHANGE:
```
        fit.current = h < 560 ? 0.8 : 1;
```
Rationale: with E2a (CAM_Z 40), the short-banner branch already yields z_eff = 32, verified above to frame
the lifted crown at 390×844 (centre ≈ 54% height, bottom ≈ 79%, roots bled). The 560px threshold already
separates every phone banner (240–38dvh, all < 560) from desktop (≥ 700). Do NOT add width-based fitting.

## 6. MUST NOT change

- Lights rig (L177–198: key/rim/fill positions, intensities, shadow bounds, `AmbientLight`) — EXCEPT the
  existing focus-coupling lines (L416–418) which stay as-is.
- Particle field (L279–300, L408–414): count 150, spread, drift speed, material.
- Reduced-motion contract: `renderSettled` single static frame, no loop, no parallax (L425–429) — it must
  receive the SAME new constants (covered by E1b/E2b/E2d), never new animation.
- Failover: `webglAvailable`, `failOver`, per-frame context-lost poll (L368–379), `teardownGL`, `MolarEngraving`
  fallback (L453–462), `disposed`/`cleanup` (L435–447) — untouched.
- Disposal: every `disposables.push` site — new code must not allocate per-frame (the two added
  `glow.position.set` lines allocate nothing).
- Mirror logic: `mirrorRef` plumbing (L82–84, L354, L394) — sign convention preserved; only the magnitude
  constant changes.
- Floor (`y = -15.5`, L257), tooth/shell materials and `rotation.x = PI` (L217, L240), group rotation base
  `(-0.14, -0.35)` (L356, L399–403), parallax gains (L399–404, L420), `pixelRatio` cap, `toneMappingExposure`.

## 7. Verify (follow-up agent)

1. `grep -n "6.5\|CAM_Z\|lookAt\|TorusGeometry(4\|glow.scale\|fit.current" frontend/src/auth/LoginStage.tsx`
   — confirm each anchor above before/after.
2. `cd frontend && npm run verify && npm run build`.
3. Screenshots at EXACTLY 1600×900 (LTR + RTL) and 390×844 (LTR + RTL): auth page headline-glyph bbox must
   contain zero wireframe pixels (≤ 35px residual ticks-row underlap at the crown's lower-left edge is
   acceptable only with the scrim legible); crown centre within ±5% of frame centre vertically; ring visibly
   encircling the crown; glow centred behind crown (not viewport centre); root tips off the top edge, none
   crossing headline glyphs; reduced-motion (`prefers-reduced-motion`) frame matches the settled loop frame;
   WebGL-blocked run shows the engraved-plate fallback with no canvas.
4. If headline-glyph strikes persist after these exact edits, do NOT keep pushing constants — escalate with
   screenshots: pre-approved fallback is `group.scale` base 0.85 (L404–405 `s` expression) or revert CAM_Z to
   36 with GROUP_Y 3.5. Record the chosen values and re-verify.
