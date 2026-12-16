# 07 — Frontend Bundle Analysis

## Dependency graph (read-only)
- Single three version: `three@^0.186.1` (+ `@types/three`), one lockfile entry — no version duplication.
- Static `import * as THREE` in: `studio/ModelViewport`, `studio/parseModelBuffer`, `studio/modelParser`,
  `pages/Studio`, `pages/Design`, `pages/MeshIntelligence`, `pages/ModelComparison`, `pages/PrecisionMeasurement`,
  `pages/ReviewRoom`, landing (`ArchViewport/JourneyScenes/HeroTooth/toothGeometry/molar* /bodyPartsArch`),
  `components/studio/ExplodedView/guides`. No `manualChunks`/rollup split in `vite.config.ts` (default code-splitting only).

## Production bundle (observed, `vite build` this phase)
- `ModelViewport-*.js ~692KB (176KB gzip)`; `index-*.js ~2.08MB (630KB gzip)`; route chunks (Studio ~106KB,
  Cases ~175KB, Landing ~103KB…). "Some chunks larger than 500 kB" warning present.
- NOT measured: per-route three duplication (needs `vite build --stats` + chunk-content inspection) and
  waterfall timings on throttled network. Claim status: CONDITION CONFIRMED (many static import sites, no split
  config); duplication in output NOT VERIFIED.

## Acceptance (open)
Single `three` (+ `three/examples/jsm/*`) async chunk referenced by all 3D routes; no route chunk embeds
`three.module.js`; triple parser reduced to one `studio/` implementation (identical STL/OBJ/GLB/PLY/3MF bake+merge
logic in 3 files — fix must land 3× today); existing `geometry.test.ts` + manual Studio import still pass.
Do NOT hide with arbitrary chunk-size limits; lazy discipline (`App.tsx` comments) must match reality (today 5+
routes statically import three despite "ships ONLY to that route").

## Recommendation (P1, additive config + dedupe, no renderer change)
Add `manualChunks` (or `output.manualChunks`) isolating three + addons; delete 2 parsers; re-run stats + Lighthouse
route-transfer on throttled network for studio/design/compare/measure. Record before/after chunk tables.
