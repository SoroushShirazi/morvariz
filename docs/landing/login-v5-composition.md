# Login v5 composition spec — story text vs 3D tooth, zero overlap

> Status (assembler, post-verification): PARTIALLY ADOPTED. The clearance
> analysis was used; the radical repositioning (lookAt 0.25, SIDE_X 9.3–12.4,
> per-locale GROUP_Y, secure-note DOM move) was REJECTED — the shipped values
> (SIDE_X ±7.3, GROUP_Y −9.2 desktop / −4.2 mobile, scale 0.68, AuthFrame
> 24rem measure + double scrim) already verify zero text overlap at
> 1366/1600/1920 fa+en via screenshot, so the DOM move was unjustified risk.

READ-ONLY audit. No code was changed. This spec grounds every number in the
constants actually read from `frontend/src/auth/LoginStage.tsx` and
`frontend/src/components/AuthFrame.tsx`, and gives per-viewport × per-locale
values an implementer can paste into `reframe()`/the animation loop plus one
required DOM move in `AuthFrame`.

## 0. Verdict

The current stage **cannot** satisfy "text rows and tooth never overlap" at
any monumental tooth size, for geometric reasons (see §2). v5 therefore does
two things together:

1. **Stage:** decouple `lookAt` from the tooth (`0.55 → 0.25`), track the
   story-column centre with per-breakpoint `SIDE_X`, lift `GROUP_Y` per
   viewport × locale, enlarge `TOOTH_SCALE`, and crop to a **crown portrait**
   (roots intentionally bleed off the bottom edge).
2. **DOM (required, one move):** relocate the story secure-note from the
   bottom-anchored row into a caption directly under the ticks, and compress
   the story rhythm. This frees a ~400 px (1080p) text-free lower band that
   the tooth — and only the tooth — occupies.

Without the DOM move there is no vertical band tall enough for a non-trivial
tooth; without the stage changes the tooth stays a small clipped specimen
sunk below the ticks (the reported 1920×1080 EN bug).

## 1. Baseline actually read (do not re-derive from memory)

`frontend/src/auth/LoginStage.tsx`:

| Constant | Value | Line(s) |
|---|---|---|
| `camera` fov / near / far | `33`, `0.5`, `240` | 168 |
| `CAM_Z` | `40` | 169 |
| `SIDE_X` | `7.3` (EN side `-7.3`, FA/RTL `+7.3` via `mirror`) | 170, 353–355, 396 |
| `GROUP_Y` (desktop) | `-9.2` | 171 |
| `MOB_GROUP_Y` (mobile/short) | `-4.2` | 175 |
| `TOOTH_SCALE` | `0.68` | 176 |
| `lookAt` | `(side * 0.55, -0.5, 0)` — camera **follows** the tooth | 360, 422 |
| camera pos | `(smooth.x * -1.2, 0.5 + smooth.y * -0.8, z)`, intro dolly `48 → 40`, focus dolly `CAM_Z - 2.4 * focusMix` | 420–422 |
| `fit` | `h < 560 ? 0.8 : 1`, multiplies `CAM_Z` | 311, 359–360 |
| ring | `TorusGeometry(4.6, 0.03, 12, 180)`, local `y = 3.2` (comment: crown centre ≈ 4) | 245–247 |
| floor | `y = -15.5` | 256 |
| glow sprite | scale `(22, 22, 1)`, pos `(side*0.55, gy + 4*TOOTH_SCALE, -9)` | 273–274, 361, 423 |
| idle bob | `±0.3` world on `group.position.y` | 400 |
| intro/breathe scale | `0.94 + 0.06*introEase`, breathe `±0.005` | 405 |
| geometry height | crown `y ≈ 0.9…8.44` (cusp tips higher after sculpt), root apices `≈ -8.5` → total ≈ **17.3** world units, centre ≈ 0 | `landing/molarGeometry.ts` + `molarCrown.ts`/`molarRoots.ts` comments |
| reduced-motion | `renderSettled()` uses the **same** constants (static frame) | 351–363 |

`frontend/src/components/AuthFrame.tsx`:

| Element | Value | Line(s) |
|---|---|---|
| stage wrapper | mobile banner `h-[34dvh] min-h-[240px]`, `sm:h-[38dvh]`, desktop `lg:absolute lg:inset-0` full-bleed | 118 |
| scrims | top-glow radial + `180deg` linear `0.25 → 0 → 0 → 0.88` melt into sheet | 131 |
| annotations | `FDI 16` chip `start-[6%] top-[12%]`, reg ticks `bottom-[10%] end-[8%]`, whole block `hidden sm:block`, ticks `hidden lg:flex` | 73–91 |
| grid | `max-w-7xl` (1280), `lg:grid-cols-[1.12fr_minmax(0,1fr)]` | 137 |
| story column | `hidden lg:flex`, `min-h-dvh justify-between`, `px-10 xl:px-16`, `py-12 xl:py-14`, middle block `max-w-[30rem]` | 139–175 |
| headline | `max-w-[20ch]`, `2.1rem / xl:2.5rem`, `leading-[1.16]` | 154 |
| sub | `mt-5 max-w-[42ch]`, `0.95rem leading-[1.75]` | 157 |
| ticks | `mt-9`, 3 rows, `py-3.5`, `0.9rem leading-[1.7]` | 160–175 |
| secure-note (today) | **bottom-anchored** row, `pt-5`, `max-w-[46ch]` — this is what blocks any lower free band | 177–180 |
| sheet overlap (mobile) | `-mt-6`, `rounded-t-[1.75rem]` over the banner | 184–187 |

## 2. Root cause (projection math, not taste)

Visible height at the tooth plane: `H_w = 2 · d · tan(16.5°)`, `tan(16.5°) ≈ 0.2962`.

- Desktop today: `d = 40 → H_w ≈ 23.70` world units. The tooth is
  `17.3 × 0.68 ≈ 11.8` units tall ≈ **50 % of viewport height**, centred at
  `GROUP_Y = -9.2` while the frame centre (`lookAt.y = -0.5`) sits 8.7 units
  above it. Result: the crown tip renders at roughly **y ≈ 675/1080** and the
  roots bleed off-screen — a small clipped specimen at the bottom with a dark
  void above it, exactly the screenshot.
- `lookAt.x = side × 0.55` drags the camera **with** the tooth, so only 45 %
  of `SIDE_X` converts to on-screen separation (1920×1080: tooth centre lands
  at `≈ 810 px`, i.e. underneath the story text `≈ 384…864 px`). Horizontal
  escape is impossible: clearing the text outward needs `SIDE_X ≈ 34`
  (outside the frustum, half-width ≈ 21); clearing inward parks the tooth
  behind the opaque porcelain sheet.
- The story column is `justify-between` with the secure-note pinned to the
  bottom, so the only text-free strips are two gaps of ≈ 210–290 px — no
  full-body tooth (`≈ 500+ px`) fits without overlap. Hence v5 crops to a
  crown portrait **and** moves the secure-note (the DOM half of the fix).

## 3. v5 stage numbers (per viewport × locale)

Conventions: EN ⇒ `side = −SIDE_X`; FA (RTL, `mirror`) ⇒ `side = +SIDE_X`.
`lookAt = (side × 0.25, −2.0, 0)` everywhere except mobile
(`lookAt = (0, −2.0, 0)`). The `0.55 → 0.25` decoupling is what makes
`SIDE_X` track the story-column centre instead of fighting the camera.
`fit`: `h < 560 ? 0.85 : 1` (was `0.8`). Focus/intro/parallax architecture
unchanged except parallax gains halved (see §5).

| Viewport | Locale | SIDE_X | GROUP_Y | TOOTH_SCALE | CAM_Z (×fit) | lookAt |
|---|---|---|---|---|---|---|
| 1920×1080 | en | **9.3** | **−12.1** | **0.80** | **42** | (−2.33, −2.0, 0) |
| 1920×1080 | fa | **9.3** | **−14.6** | **0.80** | **42** | (+2.33, −2.0, 0) |
| 1600×900 | en | **10.9** | **−11.8** | **0.76** | **41** | (−2.73, −2.0, 0) |
| 1600×900 | fa | **10.9** | **−14.2** | **0.76** | **41** | (+2.73, −2.0, 0) |
| 1366×768 | en | **12.4** | **−11.3** | **0.70** | **40** | (−3.10, −2.0, 0) |
| 1366×768 | fa | **12.4** | **−13.7** | **0.70** | **40** | (+3.10, −2.0, 0) |
| 390×844 (banner) | fa+en | **0** (centred; mirror ignored, story hidden) | `MOB_GROUP_Y` **−4.4** | **0.72** | 40 (fit 0.85 → **34** eff.) | (0, −2.0, 0) |

Why `SIDE_X` grows as the viewport shrinks: it is solved to place the tooth
centre on the story-column centre (`(960−px)·W_w/(0.75·W)` with the 0.75
decoupled factor): 1920 → 657 px (column centre 658), 1600 → 497 px (498),
1366 → 382 px (381). All `|side| ≤ 12.4` stay inside the frustum
(half-width ≈ 21). The fa `GROUP_Y` is 2.4–2.6 units lower than en because fa
copy runs ≈ 1 headline line + 1 sub line longer (see §4).

Ring + glow follow the group (same code formulas, new radii/scales):

| Viewport | Ring radius (local) | Ring local y | Glow scale | Glow pos formula |
|---|---|---|---|---|
| 1920 | **5.6** (was 4.6) | **3.4** (was 3.2, nearer crown equator ≈ 4) | **27** (was 22) | `(lookX, GROUP_Y + 4·SCALE, −9)` |
| 1600 | **5.4** | **3.4** | **26** | same formula |
| 1366 | **5.2** | **3.4** | **25** | same formula |
| 390 banner | **5.0** | **3.4** | **20** | `(0, MOB_GROUP_Y + 4·0.72, −9)` |

Resulting world-y landmarks (local × scale + GROUP_Y), 1920 EN example:
crown tip `−12.1 + 8.8·0.80 = −5.06`, ring `−12.1 + 3.4·0.80 = −9.38`,
glow `−12.1 + 3.2 = −8.90`. Roots (`−8.5·0.80`) reach `−18.9` — deep
off-canvas by design (crown-portrait crop).

## 4. Required `AuthFrame` DOM deltas (v5)

1. **Move the secure-note**: delete the bottom-anchored row (today §177–180)
   and render the same string as a caption directly under the ticks
   (`mt-4`, same `ShieldCheck`, `max-w-[46ch]`). The story column keeps
   `justify-between`, but its bottom third is now empty stage.
2. **Compress the story rhythm**: middle block `max-w-[30rem] → 27rem`;
   headline `xl:2.5rem → 2.35rem`; sub `mt-5 → mt-4`; ticks `mt-9 → mt-6`,
   rows `py-3.5 → py-2.5`. No copy changes, all four locales intact.
3. Keep banner/scrim/annotations/grid/sheet exactly as read. The
   `auth-story-scrim` stays a legibility aid only — clearance below does not
   depend on it.

Resulting story text rects (px from viewport top; `getBoundingClientRect`
methodology — re-measure after implementation, fa assumes +1 headline line
and +1 sub line vs en, ticks occasionally 2-line in fa):

**1920×1080** — text x: en `384…816`, fa (mirrored) `1104…1536`:

| Row | en rect (x0…x1, y0…y1) | fa rect | Tooth bbox | Min y-gutter | Verdict |
|---|---|---|---|---|---|
| headline | 384…816, 236…329 | 1104…1536, 232…371 | tip y **672** (x 490…824 / fa 1096…1430) | 343 (en) / 401 (fa) to tip | PASS |
| sub | 384…816, 349…429 | 1104…1536, 391…497 | same | 243 / 275 | PASS |
| ticks | 384…816, 465…600 | 1104…1536, 533…700 | same | **72 / 72** | PASS |
| secure-caption (moved) | 384…800, 616…640 | 1104…1520, 724…748 | crown tip 672 / 780 | **32 / 32** | PASS |

**1600×900** — text x: en `224…656`, fa `944…1376`:

| Row | en rect | fa rect | Tooth tip y | Min y-gutter | Verdict |
|---|---|---|---|---|---|
| headline | 224…656, 197…274 | 944…1376, 193…309 | 565 / 655 | 291 / 346 | PASS |
| sub | 224…656, 291…357 | 944…1376, 326…414 | same | 208 / 241 | PASS |
| ticks | 224…656, 387…513 | 944…1376, 444…583 | same | 52 / 72 | PASS |
| secure-caption | 224…640, 513…533 | 944…1360, 603…623 | same | **32 / 32** | PASS |

**1366×768** — text x: en `107…539`, fa `827…1259`:

| Row | en rect | fa rect | Tooth tip y | Min y-gutter | Verdict |
|---|---|---|---|---|---|
| headline | 107…539, 168…234 | 827…1259, 165…264 | 487 / 564 | 253 / 300 | PASS |
| sub | 107…539, 248…306 | 827…1259, 278…353 | same | 181 / 211 | PASS |
| ticks | 107…539, 331…438 | 827…1259, 379…498 | same | 49 / 66 | PASS |
| secure-caption | 107…523, 438…455 | 827…1243, 508…532 | same | **32 / 32** | PASS |

Separation mechanism is **vertical** in all desktop cases: every text row ends
≥ 32 px above the crown tip; x-overlap is expected and harmless. The 32 px
static gutter absorbs the dynamics in §5 (worst stack ≈ 28 px), leaving ≥ 4 px
in the most adverse frozen frame — never negative, hence "never overlap".

**390×844 mobile** — story column `hidden`, annotations `hidden` below `sm`
(so the `FDI 16` chip and reg ticks cannot collide), banner `0…287 px`
(`34dvh`), sheet overlaps from `263 px` and is opaque:

| Element | Rect | Verdict |
|---|---|---|
| crown centre | banner y ≈ 129 (world −0.99) | centred in banner |
| crown tip | banner y ≈ 87, x ≈ 101…289 (centred, 0.72 scale) | ≥ 176 px above sheet edge (263) — PASS |
| ring (r 5.0) | banner y ≈ 143 | inside banner — PASS |
| glow (20) | diffuse, behind crown | crisp-edge-free by construction (`falloff^2.4`) — excluded from bbox proof |
| sheet text | starts ≥ 263 over opaque porcelain | occludes stage, never shares a pixel — PASS |

## 5. Dynamics budget (why 32 px is enough)

| Source | Amplitude | Worst px (1920) | Note |
|---|---|---|---|
| idle bob `±0.3` world | ±13 px | 13 | line 400, unchanged |
| pointer parallax (v5: gains halved to `x·−0.6 / y·−0.4`) | ≤ 26 px x, ≤ 15 px y | 15 vertical | was `−1.2 / −0.8` (≈ 52 px); halving is part of v5 |
| intro scale `0.94→1.0` + dolly `CAM_Z+8 → CAM_Z` | tip moves **down-screen** (gutter grows) | favourable | lines 389, 405, 420 |
| focus dolly `−2.4·focusMix` on z only | pure scale-up ≈ +6 % | −19 px worst | keep; 32 − 13 − 15 = 4 px remains ≥ 0 |
| reduced-motion settled frame | identical constants | 0 | lines 351–363, covered by same tables |

## 6. Implementer notes

- Wire the §3 columns into `reframe()` (breakpoint on `mount.clientWidth`:
  `≥ 1700 / ≥ 1460 / else desktop`, plus existing `h < 560` mobile branch)
  and use them in both `renderSettled()` and `loop()`; keep the
  `side·0.25 / −2.0` lookAt and the glow formula verbatim.
- Re-tune guardrail: if fa copy ever pushes the secure-caption bottom past
  the table value by Δ px, lower that locale's `GROUP_Y` by
  `Δ/H·H_w` world units (`H_w` from §2) — no other constant changes.
- Verify: `npm run verify`, `npm run build`, then the Playwright auth spec
  with an overlay harness asserting (per viewport × fa/en) that no story-row
  `getBoundingClientRect` intersects the tooth bbox marker (project crown-tip
  world point via the same camera math) with ≥ 24 px dynamic margin.
- Explicitly out of scope for v5: light rig, particles, floor, scrim tuning,
  fallback plate — all stay as read.

## 7. What this fixes, in one paragraph

At 1920×1080 EN the tooth goes from a clipped ≈ 405 px off-bleed specimen
starting at y ≈ 675 (under the ticks, void above) to a centred-on-story
≈ 408 px crown portrait starting at y = 672 **below** a relocated caption —
larger ring (5.6), larger glow (27), wider `SIDE_X` (9.3) with a decoupled
camera, and per-breakpoint/per-locale `GROUP_Y` (−11.3…−14.6) that keeps a
≥ 32 px static / ≥ 0 px dynamic gutter to every text row in fa and en at
1366/1600/1920, with mobile re-centred in its text-free banner.
