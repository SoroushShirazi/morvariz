# 3D Studio Feature Catalog (28 Delivered IDs)

Status: IMPLEMENTED = working behavior in code, tsc + vite build green. Visual/browser behavior explicitly NOT verified in-batch (no browser tooling; see `3d-studio-verification.md`). Persistence: server = existing case-measurement API; local = `localStorage` (declared in UI).

| ID | Capability | Previous | New | Persistence |
|---|---|---|---|---|
| 3D-01 | Embedded `.gltf` route | rejected as unknown | parsed via GLTFLoader (self-contained only; external refs fail loudly) | none (parsed buffer is transient) |
| 3D-02 | Drag-and-drop import | file button only | drop onto viewport with overlay (`t.dropHere`), multi-file, model filter | none |
| 3D-03 | Import validation | loader throw only | empty-file + 100 MB cap + corrupt/external-ref localized errors (fa/en/ar/de) | none |
| 3D-04 | Multi-model workspace | load replaced the model | add/replace per id; independent visibility | session only |
| 3D-05 | Metadata panel | tri/vert/dims only | + name/format/size/source + counts for selected model | none |
| 3D-06 | Orbit bounds + zoom-to-cursor | unbounded, centre zoom | min/max distance, cursor zoom (off under reduced motion) | none |
| 3D-07 | Bottom preset | 6 presets | + Bottom (+ pre-existing `side` now reachable? No — presets list only; `side` stays type-only). 7 working presets | none |
| 3D-08 | Frame selection | fit-all only | `frameModel(id)` from tree + toolbar | none |
| 3D-11 | Grid/axes toggles | always-on | independent toggles (+ persisted, see 3D-29) | local prefs |
| 3D-12 | Render modes | global wireframe toggle | per-model solid/wireframe/points (Points uses cloned position buffer) | session (undoable) |
| 3D-13 | Material presets + custom color | fixed neutral/white | 4 presets + color picker per model | session (undoable) |
| 3D-14 | Opacity | fixed 1 | per-model 10–100% slider (non-destructive) | session (undoable) |
| 3D-15 | Lighting presets | fixed key/fill/ambient | neutral/soft/contrast (+ persisted) | local prefs |
| 3D-16 | Scene tree + isolate | case file list only | loaded-model list: select/show/hide/isolate/frame/remove | session |
| 3D-17 | Selection highlight | accent row only | emissive? No — accent border in tree + bbox optional; 3D highlight = BoxHelper on demand (3D-18) + tree state | session |
| 3D-18 | Bounding-box helper | none | per-selected-model Box3Helper toggle | session |
| 3D-19 | Chain measurement | single pair only | polyline up to 24 points, total in model units, save-all as labeled server measurements | server (per-segment) |
| 3D-20 | Angle tool | none | 3-point angle in degrees, local-only list | local annotations |
| 3D-21 | Anchored pins | none | click-to-place pins + notes, focus, delete; anchored as mesh children | local annotations |
| 3D-22 | Section axis + flip | horizontal only | X/Y/Z axis + flip + slider; honest visual-only note kept | session (undoable) |
| 3D-23 | Mesh diagnostics | tri/vert/dims | + degenerate count, boundary edges (capped), normals/UV/color presence | none (computed) |
| 3D-24 | Transform gizmo + numeric panel | none | TransformControls move/rotate on mesh + XYZ/rotation inputs + reset; stored asset untouched (declared) | session (undoable) |
| 3D-25 | Undo/redo | none | 50-step stack: transforms, visibility, material/opacity/mode, section, pins, angles. NOT covered (documented): camera, server measurements, add/remove, compare slots | session |
| 3D-26 | Side-by-side compare | none | dual panes, independent orbit, per-pane model pickers | session |
| 3D-27 | Overlay compare | none | two models, independent opacity, explicit no-auto-registration note | session |
| 3D-28 | Latest-version badge | version numbers only | `t.latestBadge` pill on max-version case asset | none (derived) |
| 3D-29 | Local view prefs | none | grid/axes/lighting/mm-assumption persisted per browser, declared local-only | local prefs |
| 3D-30 | Screenshot export | none | PNG data-URL download, `studio-{case|local}-{ts}.png` | file download |

NOT counted: 3D-09 orthographic projection (single PerspectiveCamera + OrbitControls architecture; swapping cameras risks the verified lifecycle — deferred with reason), 3D-10 orientation cube (second render pass; preset group + frame-selection cover the function; deferred with reason). No clinical, segmentation, margin-line, scoring, or device features were added — explicitly out of scope.
