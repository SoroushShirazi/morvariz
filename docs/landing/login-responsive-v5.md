# Login responsive v5 — per-breakpoint assembler instructions

> Status (assembler, post-verification): PARTIALLY ADOPTED as analysis. The
> mobile-banner framing (MOB_GROUP_Y, monumental crop) was adopted as built;
> the `bandFor()` per-width sideX ladder (0/3.6/7.3/7.6/8.0) was REJECTED —
> uniform SIDE_X ±7.3 already verifies zero text overlap at 1366/1600/1920
> fa+en via screenshot, and a width ladder adds resize-oscillation risk.

> Source-grounded in `frontend/src/auth/LoginStage.tsx` (lines below = current file)
> and `frontend/src/components/AuthFrame.tsx`. Do not invent new constants;
> every number below is a delta on a constant you can already read.

## 0. Constants you are editing (do not rename)

From `LoginStage.tsx:168-176`:

```ts
const camera = new THREE.PerspectiveCamera(33, 1, 0.5, 240);
const CAM_Z = 40;
const SIDE_X = 7.3;
const GROUP_Y = -9.2;
const MOB_GROUP_Y = -4.2;
const TOOTH_SCALE = 0.68;
```

From `LoginStage.tsx:245-247` (ring), `:254-257` (floor), `:272-274` (glow):

```ts
const ring = new THREE.Mesh(new THREE.TorusGeometry(4.6, 0.03, 12, 180), ringMaterial);
ring.position.y = 3.2; // crown centre sits at y≈4 (comment line 243)
floor.position.y = -15.5;
glow.scale.set(22, 22, 1);
glow.position.set(0, -1, -9); // then per-frame: (side*0.55, gy + 4*SCALE, -9)
```

From `LoginStage.tsx:301-311` (current binary fit):

```ts
fit.current = h < 560 ? 0.8 : 1;
```

From `LoginStage.tsx:353-360` (`renderSettled`) and `:396-423` (`loop`):

```ts
const gy = fit.current < 1 ? MOB_GROUP_Y : GROUP_Y;
group.position.set(side, gy, 0);                       // settled
group.rotation.set(0.2, -0.42, 0);
group.scale.setScalar(TOOTH_SCALE);
camera.position.set(0, 0.5, CAM_Z * fit.current);       // settled: z = 40 / 32
camera.lookAt(side * 0.55, -0.5, 0);
glow.position.set(side * 0.55, gy + 4 * TOOTH_SCALE, -9);

// loop per-frame:
group.position.y = (fit.current < 1 ? MOB_GROUP_Y : GROUP_Y) + sin(TWO_PI/7.2*t)*0.3;
const s = TOOTH_SCALE * (0.94 + 0.06*introEase + sin(TWO_PI/19.2*t)*0.005);
const z = (48 - (48 - (CAM_Z - 2.4*focusMix)) * introEase) * fit.current; // 48→40 dolly, −2.4 focus dolly
camera.position.set(smooth.x * -1.2, 0.5 + smooth.y * -0.8, z);
```

From `AuthFrame.tsx:118`, `:139`, `:184`:

```tsx
// banner (stage mount): h-[34dvh] min-h-[240px] sm:h-[38dvh] lg:absolute lg:inset-0
// story column: hidden lg:flex  (hidden below lg — nothing collides on banner)
// sheet: -mt-6 lg:mt-0 (mobile overlap), rounded-t-[1.75rem]
```

Light rig (do not touch): `key 1.55 @ (10,14,12)`, `rim 1.0 0x648bff @ (-12,5,-10)`,
`fill 0.45 0x8972ff @ (-6,3,16)`, `ambient 0xdbeafe 0.22`, `exposure 0.85`,
`pixelRatio min(dpr,2)`.

## 1. Mount math (why the numbers below)

Half-height at distance `d` with fov 33°: `tan(16.5°)·d ≈ 0.2962·d`.
`halfW = halfH · (w/h)`.

| Viewport | Mount (`AuthFrame.tsx:118`) | Aspect | `fit.current` today | halfH / halfW at working z |
|---|---|---|---|---|
| 390×844 | 390×287 (`34dvh`) | 1.36 | 0.8 → z=32 | 9.48 / 12.89 |
| 768×1024 | 768×389 (`38dvh`) | 1.97 | 0.8 → z=32 | 9.48 / 18.71 |
| 1366×768 | 1366×768 (full-bleed) | 1.78 | 1 → z=40 | 11.85 / 21.08 |
| 1600×900 | 1600×900 (full-bleed) | 1.78 | 1 → z=40 | 11.85 / 21.08 |
| 1920×1080 | 1920×1080 (full-bleed) | 1.78 | 1 → z=40 | 11.85 / 21.08 |

Takeaway: `SIDE_X=7.3` is safe on desktop (35% of halfW, parks the crown
behind the story column, clear of the sheet). On the 390 banner it wastes
~57% of halfW on empty centre and pushes ring edge (`7.3+4.6=11.9` vs
halfW 12.89) to within 1 unit of clip. On the 768 banner it leaves the
centre empty (`7.3` vs halfW 18.7). Hence: centre on narrow banner,
half-offset on tablet banner, full offset on desktop.

## 2. Step 0 — replace the binary fit with a band (all breakpoints)

Edit `LoginStage.tsx:110` + `LoginStage.tsx:301-312`.

Keep `const fit = { current: 1 }`. Replace:

```ts
fit.current = h < 560 ? 0.8 : 1;
```

with:

```ts
const w = mount.clientWidth || 1;
// h is already read above as mount.clientHeight.
const isBanner = window.matchMedia('(max-width: 1023.5px)').matches;
if (!isBanner) fit.current = 1;            // desktop full-bleed, all heights
else if (w < 640) fit.current = 0.8;        // phone banner (390×287)
else fit.current = 0.82;                    // tablet banner (768×389)
```

Keep the `h < 560` comment intent (short-banner cinematic crop, roots may
bleed) but do not keep `h` as the selector: banner height alone cannot tell
390×287 from a short desktop window. `isBanner` (matches `lg` at 1024 in
`AuthFrame.tsx:118/139`) is the correct selector; `w` picks the phone vs
tablet sub-band. Thresholds `0.8 / 0.82` preserve the current look (z=32 /
32.8 vs `CAM_Z=40`); do not add new zoom levels.

Also replace every `fit.current < 1 ? MOB_GROUP_Y : GROUP_Y` (lines 354, 400,
423 — two in `loop`, one in `renderSettled`) with a helper that also takes
`w`, defined next to `CAM_Z/SIDE_X` (see §3). settled and loop must call the
same helper.

## 3. Per-breakpoint table (the actual edits)

Define once near `LoginStage.tsx:169-176` (after `TOOTH_SCALE`):

```ts
// Resolved per frame from mount width. Desktop keeps shipped constants;
// banners recenter because the story column is hidden below lg.
function bandFor(w: number) {
  if (w < 640)  return { sideX: 0,   groupY: -4.2, scale: 0.62, fit: 0.8  }; // 390×844
  if (w < 1024) return { sideX: 3.6,  groupY: -4.6, scale: 0.66, fit: 0.82 }; // 768×1024
  if (w < 1500) return { sideX: 7.3,  groupY: -9.2, scale: 0.68, fit: 1    }; // 1366×768
  if (w < 1750) return { sideX: 7.6,  groupY: -9.2, scale: 0.68, fit: 1    }; // 1600×900
  return               { sideX: 8.0,  groupY: -9.2, scale: 0.68, fit: 1    }; // 1920×1080
}
```

Then in `renderSettled` and `loop`, replace `SIDE_X` → `band.sideX`,
`TOOTH_SCALE` → `band.scale`, `gy` → `band.groupY`, `fit.current` → `band.fit`
(or keep `fit.current = bandFor(w).fit` in `reframe` and read the other three
per frame — either way, one source of truth). `camera.lookAt` stays
`(side*0.55, -0.5, 0)`; `glow` stays `(side*0.55, gy + 4*scale, -9)`;
`ring.position.y = 3.2` does not move (it rides inside `group`).

### 3a. 390×844 — monumental-but-fully-framed banner

* `sideX: 0` (was ±7.3). Banner has no story column (`hidden lg:flex`), so
  park the crown dead-centre. Ring extent `0+4.6=4.6 ≪ halfW 12.89` — fully
  framed with margin; `side*0.55 = 0` so `lookAt(0,-0.5,0)` and glow centre
  themselves automatically.
* `groupY: -4.2` (= `MOB_GROUP_Y`, unchanged). Lifts the crown into the
  287px banner centre instead of the desktop free band below the ticks.
* `scale: 0.62` (was `TOOTH_SCALE 0.68`). −9% so wireframe + ring (radius
  4.6) + glow sprite (22×22) clear the `-mt-6` sheet overlap and the
  `FDI 16` chip (`StageAnnotations`, `hidden sm:block` — visible here).
  Do not go below 0.60 or the crown stops being monumental.
* `fit: 0.8` → settled z `40·0.8=32`, intro `48·0.8=38.4→32`. Unchanged.
* `lookAt(0, -0.5, 0)`, glow `(0, -4.2+4·0.62=-1.72, -9)`. No edit beyond
  sideX=0 flowing through the existing formulas.
* Idle float `±0.3` and intro `0.94+0.06·ease` stay; at this band they move
  ±0.3 around −4.2, never into the sheet.

### 3b. 768×1024 — tablet banner (same mount row, wider aspect)

* `sideX: 3.6` (≈ `SIDE_X/2`). Centred looks lost at halfW 18.7; full 7.3
  pushes the ring toward the `38dvh` edge. 3.6 keeps a cinematic off-centre
  without nearing clip (`3.6+4.6=8.2 ≪ 18.7`).
* `groupY: -4.6` (−0.4 below `MOB_GROUP_Y`). The `sm:h-[38dvh]` banner is
  100px taller than the phone banner and the sheet still overlaps `-mt-6`;
  −0.4 recentres the crown between banner top and sheet edge.
* `scale: 0.66` (−3% vs 0.68). Compensates the taller banner; keeps cusp
  wires readable at 768 wide.
* `fit: 0.82` → z `32.8`, intro `39.4→32.8`. +2.5% vs phone: negligible zoom
  change, just enough headroom for the extra banner height.
* `lookAt(3.6·0.55≈1.98, -0.5, 0)` (sign flips with mirror, see §5),
  glow `(1.98, -4.6+4·0.66=-1.96, -9)`.

### 3c. 1366×768 — baseline desktop, text-clear

* `sideX: 7.3` (= `SIDE_X`, unchanged), `groupY: -9.2` (= `GROUP_Y`),
  `scale: 0.68`, `fit: 1` → z=40. This is the shipped desktop look; the
  crown sits behind the story column (`lg:grid-cols-[1.12fr_minmax(0,1fr)]`,
  story `max-w-[30rem]`), clear of the sheet. `lookAt(±4.02, -0.5, 0)`,
  glow `(±4.02, -9.2+2.72=-6.48, -9)`.
* Ring `y=3.2`, floor `−15.5`, glow sprite `22` all unchanged.
* Focus dolly `−2.4·focusMix` (line 420: `CAM_Z − 2.4·focusMix`) unchanged —
  this is what leans the room in while typing; verify the sheet text stays
  legible, do not increase it.

### 3d. 1600×900 — wide desktop

* `sideX: 7.6` (+0.3 vs `SIDE_X`). At halfW 21 the `max-w-7xl` grid centres
  with side margins; +0.3 tracks the story column centre rightward. Ring
  extent `7.6+4.6=12.2 < 21` — safe.
* `groupY −9.2`, `scale 0.68`, `fit 1`, `lookAt(±4.18, −0.5, 0)`,
  glow `(±4.18, −6.48, −9)`. All else per §3c.

### 3e. 1920×1080 — full-HD desktop

* `sideX: 8.0` (+0.7 vs `SIDE_X`). Same reason as §3d, one step further.
  `8.0+4.6=12.6 < 21` — safe. `lookAt(±4.4, −0.5, 0)`,
  glow `(±4.4, −6.48, −9)`.
* `groupY −9.2`, `scale 0.68`, `fit 1`. Do not raise scale with screen size:
  the specimen is already 11.85 half-height at z=40; larger would push roots
  under the sheet and fight the story text.

## 4. Ring / glow / floor (all breakpoints)

* Ring: `TorusGeometry(4.6, 0.03, 12, 180)`, `position.y=3.2`,
  `rotation.y = 0.4 + t·0.05` — unchanged. It is a child of `group`, so it
  inherits `sideX/groupY/scale` automatically. Do not rescale per breakpoint.
* Glow: keep formula `glow.position.set(side·0.55, gy + 4·scale, −9)`,
  sprite `22×22`, `opacity 0.5 + focusMix·0.35`. Per-band values:
  390 → `(0,−1.72,−9)`; 768 → `(±1.98,−1.96,−9)`; 1366 → `(±4.02,−6.48,−9)`;
  1600 → `(±4.18,−6.48,−9)`; 1920 → `(±4.4,−6.48,−9)`.
* Floor: `y=−15.5`, `ShadowMaterial opacity 0.28` — unchanged (out of frame
  on banners, grounds the desktop).
* Particles `150`, spread `x ±26 / y −17…17`, drift `+0.55/s` — unchanged.

## 5. RTL (`fa`) vs LTR (`en`) — no new logic

* `mirror = dir === 'rtl'` (`AuthFrame.tsx:126`) → `mirrorRef`
  (`LoginStage.tsx:82-84`, refs-not-state so prop changes never restart GL).
* `side = mirror ? +sideX : −sideX` (lines 353, 396). `fa` parks the crown
  at visual-start (right, behind the mirrored story column);
  `en` mirrors it left. `lookAt`/`glow` use `side·0.55`, so they follow for
  free. The `bandFor` table only sets the magnitude; the sign line stays
  exactly as shipped.
* On the 390 band `sideX=0`, mirror is a no-op by construction — correct,
  because the story column (the thing mirroring exists for) is hidden.
* Numerals (`FDI 16`) stay `dir="ltr"` (`AuthFrame.tsx:76,83`); no locale
  copy in the stage.

## 6. What MUST NOT change

1. **Lazy boundary** — `LoginStage` stays `React.lazy` in `AuthFrame.tsx:27-29`
   inside `Suspense` with the `MolarEngraving h-[80%]` fallback; three.js must
   never enter the login entry chunk.
2. **Fallbacks** — `Suspense` fallback + `LoginStage` engraved-plate branch
   (`LoginStage.tsx:456-465`, `key="plate-fallback"`, `h-[86%]`, `opacity-40`,
   keyed opposite `key="stage-live"` so React replaces, never adopts, the
   imperative canvas).
3. **Disposal** — `teardownGL` (lines 115-132: cancel frame, disconnect both
   observers, dispose all `disposables`, `renderer.dispose()` + remove canvas),
   `failOver` owning the GL→fallback transition, `webglcontextlost` listener +
   per-frame `isContextLost()` poll, `IntersectionObserver` + `document.hidden`
   pause, StrictMode-safe `disposed` flag and full `cleanup` (lines 437-449).
4. **Mirror plumbing** — `mirrorRef`, `side = mirrorRef.current ? SIDE_X :
   −SIDE_X`, `lookAt`/`glow` at `side·0.55`. Magnitude comes from `bandFor`;
   the sign expression is untouchable.
5. **Motion contract** — `prefers-reduced-motion` → single `renderSettled`
   frame, no loop, no parallax (lines 427-431); parallax only when
   `(hover:hover) and (pointer:fine)` (line 326); entrance `48→40 / 1.5s`
   cubic-out, float/idle-yaw/pitch amplitudes, focus lean
   (`rim +0.8`, `key +0.3`, `glow +0.35`, dolly `−2.4`); camera `33°`,
   `CAM_Z 40`, `SIDE_X` family, rig intensities, `exposure 0.85`,
   `pixelRatio ≤ 2`, `antialias = pixelRatio<2`.
6. **Frame chrome** — banner `34dvh/38dvh/min-240`, sheet `-mt-6` overlap +
   `rounded-t-[1.75rem]`, story `hidden lg:flex`, annotations
   `hidden sm:block` / ticks `hidden lg:flex`. Fix framing in GL constants,
   not in Tailwind.

## 7. Assembler verification (no servers, no suites)

* `cd frontend && npm run verify` (typecheck) + `npm run build`.
* Resize check (DevTools, no Playwright): 390×844 crown centred, ring fully
  visible above the sheet; 768×1024 crown slightly off-centre, no clip;
  1366/1600/1920 crown behind story text, sheet text untouched; toggle
  `fa`/`en` — crown swaps sides on desktop, stays centred on 390.
* `prefers-reduced-motion: reduce` → one static frame; block WebGL → engraved
  plate, form still usable.
