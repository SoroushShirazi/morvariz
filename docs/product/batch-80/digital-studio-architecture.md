# Batch80 — Digital Studio Architecture (verified)

## Frontend (`frontend/src/`)

- `pages/Studio.tsx` (~2900 lines): page state machine (models,
  tools, section, measurements, annotations, compare, history,
  import queue, collections, alignment, layers, viewpoints, snapshots,
  sessions, export, review notes). Talks to: `studio/` helpers,
  `/cases/*`, `/files/*`, `/orgs/*/inventory/*` (read-only filters),
  `/orgs/*/members` (names only).
- `studio/ModelViewport.tsx`: three.js scene owner (renderer, camera,
  controls, meshes, overlays, RAF, resize, cleanup). Props-driven;
  Studio owns all domain state.
- `studio/meshAnalysis.ts` + `studio/alignment.ts`: pure math, unit
  tested (`npm run test:unit`, 18 tests).
- `studio/formats.ts`: extension registry only (no parsing claims).

## Backend (pre-existing, reused unchanged)

- Measurements: `StudioService` + `StudioEndpoints`
  (`/api/v1/cases/{id}/measurements`); case-anchored, blind-404,
  server-recomputed distance, append/delete-only.
- Files: `DigitalAssetService` + `AssetEndpoints`
  (`/orgs/.../files`, `/files/{id}[/content]`, `/cases/{id}/attachments`);
  allowlist + sniffing + traversal-safe keys + sanitized names +
  version chains + soft delete.
- Notes: case notes with Message/Decision/Approval + threading +
  optional case-linked attachment (reused for Studio review notes).
- No Batch80 migration, no new tables, no new endpoints.

## Key contracts

- Source geometry immutable (viewport clones for density; scale via
  scene transform; no backend geometry writes at all).
- Units are model units unless a confirmed calibration exists;
  `scaleIsMillimetres` is an explicit operator assertion, stored verbatim.
- Browser-local: prefs, pins/angles (+layerId), viewpoints, snapshots,
  sessions, layers. Server: measurements, notes, assets.
