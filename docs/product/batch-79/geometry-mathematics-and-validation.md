# Batch79 — Geometry Mathematics & Validation

Pure modules: `src/studio/meshAnalysis.ts` (extended), `src/studio/alignment.ts`
(new). No rendering, no state; units are model units throughout.

| Algorithm | Math | Validation |
|---|---|---|
| Degenerate test | `\|u×v\|² ≤ 1e-12·scale²`, scale `(\|u\|²+\|v\|²)/2` | unit right-triangle not flagged; collapsed index face flagged |
| Boundary edges | Cantor pairing on sorted ids, count==1 | closed tetra 0; open triangle 3 |
| Components | union-find over shared vertices | disjoint→2, shared→1 |
| Face area | `½\|u×v\|` | unit right triangle 0.5 |
| Angle | clamped acos, degrees | 90°, 60°, 0-arm→0 |
| Kabsch | Horn quaternion + Jacobi eigen (symmetric 4×4) | identity rms 0; 90°Z+t recovery ≤1e-6; collinear→null |
| Circumcircle | barycentric side-weight solution | unit circle r=1 c=(0,0); collinear→null |
| Sampled deviation | per-source-vertex min target-vertex distance, cap 1500 | identical 0; shift-2 → mean 2 |

Scale-relative epsilons adapt to triangle size (no absolute-world
constants). Full suite: `npm run test:unit` → 18/18.
