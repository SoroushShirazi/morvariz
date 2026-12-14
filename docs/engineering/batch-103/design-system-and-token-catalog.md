# Design System & Token Catalog (Batch103)

Single system: CSS vars (colors incl. status/ok/err/warn/info, bg/surface/ink, borders, radii sm/md, shadows, spacing scale); ui.tsx components consume tokens only (no hard-coded hex in pages — spot-checked); SVG icon set (20px, currentColor, no emoji ops icons); focus-visible rings; disabled/hover states per component. No competing systems; no per-page token forks. No changes (coherent as-is).
