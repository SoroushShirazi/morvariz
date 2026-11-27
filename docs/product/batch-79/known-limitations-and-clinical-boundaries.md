# Batch79 — Known Limitations & Clinical Boundaries

## Blocked (documented, not faked)

- **3D-18 contour extraction**: no robust three.js-core algorithm for
  section/mesh intersection with correct hole handling. Section shows the
  true clipped surface; no fabricated outlines.
- **3D-20 profile measurement**: depends on blocked 3D-18.

## Partial / honest approximations

- **3D-35 deviation**: vertex-sampled nearest-target-vertex distance
  (bounded 1500, O(n·m) without a BVH dependency), labeled approximation;
  requires explicit alignment; no thresholds, no fit/occlusion scores.
- **3D-37 arrows**: lines implemented; cone arrowheads cut for scope
  (documented, not screen-space faked).
- **Three-view**: synchronized preset panes, not true orthographic
  cameras (labeled as such).

## Requires future business decisions

- Server-backed workspaces/sessions; PDF export helper; arrowhead
  semantics; auto-registration (explicitly manual-only by design);
  clinical validation of any kind (never claimed).

## Never implemented (clinical safety)

No diagnosis, segmentation, margin detection, occlusion scoring, fit
tolerances, manufacturing validation, CAM/G-code, fabrication approval,
or approximate measurements presented as validated dimensions. Approved
designs are referenced, never judged manufacturable by the Studio.

## Pre-existing issues fixed or worked around

- WebGL probe leak, missing forceContextLoss, distance label suffixes,
  global-alert expectations — all fixed product-side (see test-results).
- Foreign `:5173` occupant untouched; pre-existing untracked migration
  untouched; Dev read-only; no commits.
