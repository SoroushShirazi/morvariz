# Batch84 — Digital Studio Dental Integration

- Measurement tooth context: optional FDI `Tooth` on save (validated
  server-side; invalid → 422, nothing stored), displayed in the saved
  list, persisted across reload like the rest of the row. Never inferred.
- Handoff panel: optional prescription-revision pin (validated against
  case revisions; shown with count) — links transfer to intake history.
- Viewer: unchanged (no tooth-from-geometry inference, no clinical
  deviation thresholds; deviation stays a labeled approximation).
