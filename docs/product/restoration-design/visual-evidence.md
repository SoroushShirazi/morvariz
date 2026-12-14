# Visual evidence (MP13)

`docs/product/restoration-design/evidence/` — real app, Test stack (`:5199` API, `:5190` web),
seeded orgs/cases (`mp13ev-*`, `mp13empty-*`, `mp13fa-*`, `mp13small-*`), accepted case with
three prescription lines (11 crown, 14 abutment, 15 pontic). Asset:
`bodyParts3D-teeth.stl` — the project's existing BodyParts3D (DBCLS, CC-BY-SA-2.1-jp) sample;
not patient data, not claimed as a clinical case. Synthetic single-facet STL used only for the
empty/limited evidence paths where noted.

| File | Viewport / locale / state | Proves |
|---|---|---|
| `design-overview-desktop-en.png` | 1280×800 EN light | Case identity/status, brief summary, real counts (3 teeth, 1 source), pinned approval + active handoff, next-action area, tooth chips |
| `design-canvas-desktop-en.png` | 1280×800 EN light, bodyParts3D sample | Real authorized mesh in the existing viewport, controls (fit/front/top/side/iso/wireframe/grid/fullscreen), measured 39,728 triangles / 119,184 vertices / 65.6×57.0×57.4 model units, file integrity hash |
| `design-specs-desktop-en.png` | 1280×800 EN | Read-only prescription table (tooth/shade/material/unit role) vs technician brief (objective, constraints, handoff notes, working source) |
| `design-observations-desktop-en.png` | 1280×800 EN | Observation anchored to file v1 + tooth 11, author/time, Resolved state + resolution note |
| `design-revisions-desktop-en.png` | 1280×800 EN | Two immutable revisions, r1→r2 comparison table with changed constraint highlighted, explicit “not geometric deviation” note |
| `design-review-desktop-en.png` | 1280×800 EN | Approved decision bound to exact asset v1, pinned, author/time, reason |
| `design-handoff-desktop-en.png` | 1280×800 EN | Active handoff of v1, note, author/time; server-gate disclosure |
| `design-empty-canvas-en.png` | 1280×800 EN | Honest empty state: no source file, no fake model, no controls pretending to work |
| `design-overview-desktop-fa.png` | 1280×800 FA RTL | Persian labels, RTL layout, chart-independent case context, no mirrored data |
| `design-specs-desktop-fa.png` | 1280×800 FA RTL | RTL prescription table + brief, mixed Latin technical values readable |
| `design-overview-tablet-en.png` | 1180×820 EN | Tablet rail, single-column overview, no overflow |
| `design-specs-tablet-en.png` | 1180×820 EN | Full-width prescription table, brief below, readable technical values |
| `design-canvas-mobile-en.png` | 390×844 EN | Purpose-built mobile canvas (38dvh), real mesh, touch-sized controls, stacked stats |
| `design-specs-mobile-en.png` | 390×844 EN | Mobile form/table containment; scroll instead of page overflow |

Inspected for: clipped labels, overlapping controls, page-level horizontal overflow, unreadable
values, canvas sizing, RTL mistakes, fake states. Fixed during QA: page overflow from grid
`min-width` (added `min-w-0`), mobile page-wide horizontal shift, partial canvas framing, table
width clipping, empty-state contrast.

Not captured: mixed dentition, surfaces, 2D↔3D mapping (not implemented), multi-select (not
implemented). Arabic and German screenshots were not captured this round; FA covers the RTL
path and the locale dictionary is parity-checked across FA/EN/AR/DE. Docker/CAD export absent by
design.
