# 08 — Mesh Safety Review

## Pipeline (read-only; no engine rewrite)
Upload (allowlist 11 types + `MaxBytes` 200MB + Kestrel/Form alignment + per-type magic sniff incl. STL binary/ASCII,
OBJ/PLY/GLB/3MF-OPC) → tenant-keyed store (random keys, `..`/rooted rejection, `TryResolve` tenant check, streaming
SHA-256 + size-before-commit) → service blind-404/org checks + version chain (identical-SHA reject, single successor) →
in-browser parse (STL/OBJ/GLTF/PLY/3MF loaders, bake + `toNonIndexed` + `mergeGeometries`) → viewport (DPR cap, RAF
suspend, `webglAvailable` cached probe, `forceContextLoss` + full traversal dispose).

## Verdicts
- Type/size/malformed handling: SOUND (sniff-before-commit, exact-length STL check, empty→`no-mesh`, 64MB/4M-vertex/2M-tri
  `MeshLimits` server-side, 100MB local-preview cap, honest 422/limit errors, never silent truncation).
- Isolation/ownership: SOUND (tenant keys, blind 404s, `PortalVisible` gates, caller-owned buffers never disposed by viewport).
- Lifecycle: SOUND (dispose paths + context-loss handling verified in code; reduced-motion on-demand render).
- Gaps (P1–P2, see 06-B4/B14): full-mesh buffering per measure/compare (up to 200MB ×2 for compare → LOH/OOM under
  concurrency); storage I/O mis-mapped to 404 (must be 503); no AV/scan gate on read path; config-added types bypass
  sniff (`_ => true`); 3MF/ZIP decompression limits live in consumers (confirm); TXT sniff 12B window; SHA verified on
  measure/compare, not on download; no retention/orphan sweeper.
- Malformed/oversized/invalid-input tests: EXIST in `geometry.test.ts` (tetra/degenerate/boundary/cube area-6/volume-1/
  empty) + server `MeshInspector` + honest `Unsupported/Failed` rows; dedicated bomb/DoS fault tests: MISSING (add:
  64MB STL measure, 2× compare concurrency, truncated GLB/3MF, polyglot TXT, ZIP bomb via consumer limits).

## No-go lines (held)
No silent repair/simplify/remesh; no scale auto-fitting; no unit assumption; no source mutation (transforms visual-only
per Studio header). Any future healing must be explicit, reversible, versioned — out of scope here.
