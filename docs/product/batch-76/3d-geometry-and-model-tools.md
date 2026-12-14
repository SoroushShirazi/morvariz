# Batch76 — 3D Geometry & Model Tools (Pillar B; verified, not rebuilt)

No geometry logic changed. Verified honest as-is:
- Units: `unitLabel` shows model units unless the operator asserts millimetres;
  unknown flagged (`scaleUnknown`). No silent mm labeling anywhere.
- Diagnostics from mesh data (triangles/verts/extents/degenerate/boundary/
  normals/UV/color), capped edge walk, honest empty states.
- Clipping visual-only, survives geometry swap; disabled at 0 triangles.
- Compare split = independent viewports (no sync claimed); overlay = shared
  scene (no auto-registration claimed).
- Undo/redo scoped to visual scene (labeled); camera/measurements excluded
  by design and by UI note.
- Import: 5 parsed formats, 100 MiB cap, corrupt/unsupported rejected loudly;
  server remains the authority for case assets.
