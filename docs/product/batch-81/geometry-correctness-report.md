# Batch81 — Geometry Correctness Report (27/27 unit)

Executed: `npm run test:unit` → 18 pre-existing + 9 new Batch81 edge
tests, all deterministic synthetic inputs, no rendering.

New edge coverage and results:
- `faceArea` collinear triple → exactly 0 (no NaN from sqrt of
  negative rounding; `0.5*sqrt(max(area2,0))`? — verified 0).
- `circumcircle` duplicated points → null (no division by zero;
  scale guard catches coincident inputs).
- `analyzeMesh` missing position → zeros + `boundaryEdges: null`
  (no throw on malformed geometry).
- `connectedComponents` 0 faces → count 0 (no crash on empty).
- `sampledDeviation` empty clouds → mean/max/sampled 0, capped false.
- `sampledDeviation` 4000-source cap 1500 → capped true, sampled ≤2000.
- `sampledDeviation` 100-source × 100k-target → capped true, distances
  length == sampled (pair budget enforced).
- Kabsch translation at 1e6 offset → recovers (10,-5,2) to 1e-3
  (centroid subtraction keeps the covariance well-conditioned).
- `angleAt` 120° obtuse → 120.0 (clamp + acos stable).

Numerical notes:
- Epsilon `1e-12·scale²` is scale-relative; absolute-world inputs
  (1e6 offsets) verified working via centroiding.
- `capped=true` is now surfaced in the UI (`sampledApprox` label)
  so the approximation is visible, not silent.
- No clinical thresholds anywhere; invalid inputs return null/0,
  never a fabricated measurement.
