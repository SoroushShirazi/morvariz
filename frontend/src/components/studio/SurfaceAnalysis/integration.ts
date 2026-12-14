// ITEM 08 — renderer + backend integration (adapter, no scene ownership).
//
// Viewport contract (ModelViewport already implements the pieces; documented
// here so the host never works around them):
//   * diagnostic overlays: showBoundary / showDegenerate render on the stats
//     model in local space (ModelViewport props). The host may reuse them
//     alongside surface-analysis runs — they stay read-only diagnostics.
//   * heatmaps follow the density-mode ownership rule: colours live on a
//     viewport-owned geometry CLONE; the source buffer is never rewritten.
//     Restore = drop the clone (see heatmap.ts HEATMAP_OWNERSHIP_NOTE).
//   * heat values come ONLY from runIntegrity / runNormals / runArea
//     outputs (per-face discontinuity angles, per-region areas, per-vertex
//     incident counts). No value may be invented for unsupported metrics.
//   * camera never changes values; clipping hides fragments visually only and
//     never rewrites saved regions; mesh modes change shading only.
//   * region picking reuses the existing faceSelectMode / onFaceSelect
//     contract (overlay model only); region ownership + staleness live in
//     regionSelection.ts.
//
// Backend contract (reuse only — NO new endpoint, NO new persistence):
//   * MeshIntelligence: GET /assets/{id}/mesh-analysis (history + detail) is
//     the server-side integrity reference (analyzer mp14.1). Client runs are
//     labelled with SURFACE_ANALYZER_VERSION (`sa.1`) and never presented as
//     server results.
//   * Comparison / Precision endpoints are read for context (structure rows,
//     saved measurements) — never written by this module.
//   * No new persistence is proposed: runs are client working-set records
//     (analysis-only). Server persistence would need an additive, versioned,
//     stale-marked table — not justified for a read-only client analysis, so
//     none is created. Auth/tenant/branch enforcement stays server-side on
//     the reused endpoints (assets.read / design.upload, org + branch scope,
//     audit) — this module performs no authorization itself.

export interface BackendReuse {
  method: 'GET' | 'POST' | 'PATCH';
  path: string;
  purpose: string;
}

export const REUSED_ENDPOINTS: BackendReuse[] = [
  { method: 'GET', path: '/api/v1/assets/{assetId}/mesh-analysis', purpose: 'server-integrity-reference' },
  { method: 'GET', path: '/api/v1/assets/{assetId}/mesh-analysis/{analysisId}', purpose: 'server-analysis-detail' },
  { method: 'GET', path: '/api/v1/cases/{caseId}/model-comparison', purpose: 'structure-context' },
  { method: 'GET', path: '/api/v1/cases/{caseId}/precision-measurements?assetId={assetId}', purpose: 'measurement-context' },
];

/** No new endpoint is proposed: every read reuses the rows above. */
export const NO_NEW_ENDPOINT = true;

/**
 * No new persistence is proposed: surface-analysis runs are ephemeral client
 * working-set records. A server table would have to be additive, versioned
 * (analyzer `sa.*`), and stale-marked against asset version + SHA — not
 * justified for a read-only client analysis, so none is created.
 */
export const NO_NEW_PERSISTENCE = true;

/** Viewport overlay contract the host wires (ModelViewport props). */
export const VIEWPORT_CONTRACT = {
  boundary: 'showBoundary',
  degenerate: 'showDegenerate',
  regionPicking: 'faceSelectMode/onFaceSelect',
  heatmapOwnership: 'viewport-owned-clone',
} as const;

/** Visible-vs-source declaration for the panel footer. */
export const VISIBLE_VS_SOURCE_NOTE =
  'Overlays follow the mesh transform. Regions stay in source face indices; exploded offsets and clipping never rewrite them.';
