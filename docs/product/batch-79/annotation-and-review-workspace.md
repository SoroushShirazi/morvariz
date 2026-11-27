# Batch79 — Annotations & Review Workspace (Group H, 3D-36–40)

## 3D-36 Layers (new)

Named groups with show/hide, rename, delete (members fall back to
'default'), per-pin/per-angle layer assignment. Lists filter by visible
layers; geometry never filtered. Browser-local (`LAYERS_KEY`).

## 3D-37 Markup lines (new; arrows documented limitation)

Two-point line markup (measure-path picking, model-space, local-only)
with label, per-segment length display, delete, CSV export inclusion.
Drawn in the shared measurement overlay. True arrowheads (cone meshes)
were cut for scope: lines carry the geometry; arrowheads recorded as a
known limitation, not faked with screen-space tricks.

## 3D-38 Snapshots (new)

Named snapshots: camera pose + visible-model set + section + annotation
visibility. Restore applies all four. Browser-local, labeled as such.

## 3D-39 Session presets (new)

Named bundles: lighting + nav profile + grid/axes + annotation
visibility. Apply writes through the same setters as manual controls.
Browser-local with honest scope note. (Server-backed workspace remains
a future decision — D-item.)

## 3D-40 Review package (new)

Manifest JSON (models w/ provenance + calibration + alignment, measurements,
local angles/pins/lines, viewpoints, snapshots, limitations), guarded-CSV
measurements export (formula-guard + BOM, shared convention), PNG capture
of the current viewport. No original-geometry export, no invoice/PDF
helper touched, private-user-data-free, authorized-visible-state-only.

## Verification

- Mocked: line mode arming, viewpoints persist across reload, manifest
  download.
- i18n: layer*/lineTool/lineHint/viewpoint*/snapshot*/session*/export*
  (×4). Pins/angles persistence extended with layerId (migration-safe
  default).
