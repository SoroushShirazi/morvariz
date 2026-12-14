# Visual evidence (MP15)

`docs/product/precision-measurement/evidence/` — real application, isolated Test stack, seeded org/case, light theme.
The mesh is the repo-owned `bodyParts3D-teeth.stl` (BodyParts3D/DBCLS, CC-BY-SA-2.1-jp). Synthetic fixtures are used only where stated. No patient data.

| File | Viewport / locale / scenario | Proves |
|---|---|---|
| `pm-overview-desktop-en.png` | 1280×800 EN, real case asset, no measurements | Source identity, exact v1 + SHA, raw-coordinate unit state, mesh-local space, real loaded mesh, tool rail, honest unimplemented-method list |
| `pm-live-distance-overlay-desktop-en.png` | 1280×800 EN, two real raycast picks | Actual surface markers and the live Euclidean segment on the loaded source mesh |
| `pm-live-distance-desktop-en.png` | 1280×800 EN, inspector | Concrete picked coordinates, live distance in coordinate units, name/feature-key/tooth/note controls, Save only after two valid picks |
| `pm-provenance-desktop-en.png` | 1280×800 EN, saved angle selected | Persisted history with v1, method/algorithm/space/unit/version/SHA provenance, 3 stored anchors |
| `pm-bounds-desktop-en.png` | 1280×800 EN, bounds selected | Axis extents X/Y/Z from the mesh and raw-unit label; no anatomical claim |
| `pm-surface-distance-desktop-en.png` | 1280×800 EN, two real picks | Real mesh-edge Dijkstra preview, 2.556-unit path, nearest-vertex projection notice; explicitly not a continuous geodesic |
| `pm-declared-units-desktop-en.png` | 1280×800 EN, operator declaration | Version/SHA-scoped operator-declared millimetres, audit provenance, historical raw record still raw, explicit “not independently verified” wording |
| `pm-comparison-desktop-en.png` | 1280×800 EN, two same-source distances | Explicit base/compare controls, earlier/later/difference, relative difference, same-source note, user-declared correspondence disclaimer |
| `pm-comparison-cross-version-desktop-en.png` | 1280×800 EN, v1 vs v2 | Different-source comparison, filename/version in selector, explicit “no anchor remap / no registration” note |
| `pm-section-result-desktop-en.png` | 1280×800 EN, axis Y section | 365 real intersection segments, 150.837 coordinate-unit curve length, computed 2D section profile (real tooth cross-sections), no clipping-preview claim |
| `pm-section-overlay-desktop-en.png` | 1280×800 EN, viewport during section | Section tool state on the real mesh; the separate profile screenshot carries the computed curve evidence |
| `pm-unsaved-discard-desktop-en.png` | 1280×800 EN, one real pick then tool switch | Explicit localized confirmation before discarding unsaved points; cancel keeps the selection |
| `pm-provenance-desktop-fa.png` | 1280×800 FA RTL, bounds record | RTL layout, localized unit/UI terms, LTR technical values/SHA, geometry not mirrored |
| `pm-history-mobile-fa.png` | 390×844 FA RTL | Mobile review layout with source/unit/mobile picking limitation; no unusably small picking workstation |
| `pm-design-entry-en.png` | 1280×800 EN, MP13 Design canvas | “Precision measurement →” entry in the Restoration Design Workspace for the selected source asset |

Inspected for hierarchy, clipping, label overlap, raw-unit honesty, angle formatting, comparison eligibility, surface-path wording, declared-unit provenance, RTL, mobile containment, and section-profile legibility. Two defects found during inspection were fixed and the screenshots regenerated: the declared-millimetres panel repeated its declaration sentence in a second box, and the asset filename broke mid-word instead of at its hyphen. Screenshots demonstrate only the implemented capabilities; no independently verified physical unit, curvature, registration, deviation, clinical or manufacturing claim is made.
