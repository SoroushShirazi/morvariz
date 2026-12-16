// Panel copy from existing dictionary keys (no dictionary edits).
//
// Every label below reuses a key that already exists in all four locales, so
// the panels are fully localized without touching `strings.ts`. Genuinely new
// concepts (scope labels beyond the reused ones, sampled-vertex labelling,
// renderer-limit rows) fall back to documented English defaults and MUST be
// replaced when the reported keys land — both panels already accept a `copy`
// override for exactly that.
//
//   panel default              existing key reused        reported new key
//   title                      renderMode                 meshModeTitle
//   modeSolid                  renderSolid                —
//   modeWireframe              renderWireframe            —
//   modePoints                 renderPoints               —
//   modeNormals                renderNormals              —
//   modeDensity                renderDensity              —
//   scopePerModel              selectModel                meshModeScopePerModel
//   scopeGlobal                bulkActions                meshModeScopeGlobal
//   opacity                    opacityLabel               meshModeTransparent
//   overlaysTitle              diagnostics                meshModeOverlaysTitle
//   showBoundary               showBoundary               —
//   showDegenerate             showDegenerate             —
//   overlayNote                diagOverlayNote            —
//   limitsTitle                — (English default)        meshModeLimitsTitle
//   extWireOverlay             — (English default)        meshModeExtWireOverlay
//   extFlatShading             — (English default)        meshModeExtFlatShading
//   extNormalArrows            — (English default)        meshModeExtNormalArrows
//   extVertexMarkers           — (English default)        meshModeExtVertexMarkers
//   extFaceOrientation         — (English default)        meshModeExtFaceOrientation
//   supportedFlag              stAvailable                —
//   unsupportedFlag            stUnavailable              meshModeUnsupportedFlag
//   metadataTitle              geometry                   meshModeMetadataTitle
//   triangles                  triangles                  —
//   vertices                   vertices                   —
//   verticesBufferQ            — (English default)        meshModeVerticesBuffer
//   verticesUniqueQ            — (English default)        meshModeVerticesUnique
//   surfaceArea                surfaceArea                —
//   meshVolume                 meshVolume                 —
//   volumeOpenNote             preflightOpen              meshModeVolumeOpen
//   volumeUnknownNote          unavailable                meshModeVolumeUnknown
//   shellCount                 shellCount                 —
//   degenerateFaces            degenerateFaces            —
//   boundaryEdges              boundaryEdges              —
//   normalsPresent             normalsPresent             —
//   uvsPresent                 uvsPresent                 —
//   colorsPresent              colorsPresent              —
//   units                      modelUnits                 —
//   sampledTemplate            — (English default)        meshModeSampledNote
//   empty                      noLoadedModels             —
//   readoutEmpty               loadModelForStats          —
//   permissionNote             unavailable                meshModePermission
//   loading / retry            loading / retry            —

import type { Dict } from '../../../i18n/strings';

export interface MeshModeCopy {
  title: string;
  modeSolid: string;
  modeWireframe: string;
  modePoints: string;
  modeNormals: string;
  modeDensity: string;
  scopePerModel: string;
  scopeGlobal: string;
  opacity: string;
  overlaysTitle: string;
  showBoundary: string;
  showDegenerate: string;
  overlayNote: string;
  limitsTitle: string;
  extWireOverlay: string;
  extFlatShading: string;
  extNormalArrows: string;
  extVertexMarkers: string;
  extFaceOrientation: string;
  supportedFlag: string;
  unsupportedFlag: string;
  metadataTitle: string;
  triangles: string;
  vertices: string;
  verticesBufferQ: string;
  verticesUniqueQ: string;
  surfaceArea: string;
  meshVolume: string;
  volumeOpenNote: string;
  volumeUnknownNote: string;
  shellCount: string;
  degenerateFaces: string;
  boundaryEdges: string;
  normalsPresent: string;
  uvsPresent: string;
  colorsPresent: string;
  units: string;
  sampledTemplate: string;
  empty: string;
  readoutEmpty: string;
  permissionNote: string;
  loading: string;
  retry: string;
}

export function makeMeshModeCopy(t: Dict): MeshModeCopy {
  return {
    title: t.renderMode,
    modeSolid: t.renderSolid,
    modeWireframe: t.renderWireframe,
    modePoints: t.renderPoints,
    modeNormals: t.renderNormals,
    modeDensity: t.renderDensity,
    scopePerModel: t.selectModel,
    scopeGlobal: t.bulkActions,
    opacity: t.opacityLabel,
    overlaysTitle: t.diagnostics,
    showBoundary: t.showBoundary,
    showDegenerate: t.showDegenerate,
    overlayNote: t.diagOverlayNote,
    limitsTitle: 'Renderer limits',
    extWireOverlay: 'Solid + wireframe overlay',
    extFlatShading: 'Flat shading',
    extNormalArrows: 'Sampled normal arrows',
    extVertexMarkers: 'Sampled vertex markers',
    extFaceOrientation: 'Face-orientation review',
    supportedFlag: t.stAvailable,
    unsupportedFlag: t.stUnavailable,
    metadataTitle: t.geometry,
    triangles: t.triangles,
    vertices: t.vertices,
    verticesBufferQ: '(buffer)',
    verticesUniqueQ: '(unique)',
    surfaceArea: t.surfaceArea,
    meshVolume: t.meshVolume,
    volumeOpenNote: t.preflightOpen,
    volumeUnknownNote: t.unavailable,
    shellCount: t.shellCount,
    degenerateFaces: t.degenerateFaces,
    boundaryEdges: t.boundaryEdges,
    normalsPresent: t.normalsPresent,
    uvsPresent: t.uvsPresent,
    colorsPresent: t.colorsPresent,
    units: t.modelUnits,
    sampledTemplate: 'Sampled {shown} of {total} (stride {stride})',
    empty: t.noLoadedModels,
    readoutEmpty: t.loadModelForStats,
    permissionNote: t.unavailable,
    loading: t.loading,
    retry: t.retry,
  };
}
