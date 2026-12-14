# Batch79 — Scene & Model Management (Group B, 3D-06–10)

## 3D-06 Collections (new)

User-named groups (create/rename/delete; delete keeps models as
uncategorized). Models move via per-card select or bulk move. Persisted
only in the undo snapshot (session scope) — no server claims.

## 3D-07 Scene tree (new)

Models panel is now hierarchical: uncategorized + collapsible collections
with counts; cards show single-merged-mesh vs N-parts note (from
`geometry.groups`), triangle counts, lock state. No fake Three internals.

## 3D-08 Lock & protection (new)

Per-model `locked` flag: lock/unlock with visible "Locked" marker; gizmo
buttons disabled; numeric inputs disabled; gizmo retarget refused;
`onGizmoChange` commits refused + gizmo detached; reset disabled. Every
blocked action shows the `lockedModel` explanation. Visibility, framing,
inspection explicitly unaffected.

## 3D-09 Multi-select (new)

Per-card checkboxes → bulk bar: show/hide/isolate/restore-all/move-to-
collection/clear. Non-destructive only (no bulk delete/transform).
Single `pushHistory` per bulk op.

## 3D-10 Precision inspector (improved)

Existing XYZ + yaw/pitch retained; added per-card uniform scale input
(reset button, lock-guarded) wired to the scene via ViewportModel.scale,
unchanged units labeling; transform matrix readout added to the Transform
panel (3D-32). Per-axis locks folded into model lock (documented).

## Verification

- Mocked: collections/lock/bulk test (create → move → collapse; lock
  explanation; bulk hide).
- Undo covers scale/collection/lock via extended SceneSnapshot visuals.
- i18n: newCollection/addCollection/bulkActions/showAll/hideAll/
  isolateSelected/restoreVisibility/moveToCollection/clearSelection/
  rename/delete/collection/modelScale/resetScale/locked(+Model)/lockModel/
  unlockModel/uncategorized/singleMeshNote/meshPartsNote (×4).
