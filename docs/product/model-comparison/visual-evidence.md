# MP16 — Visual Evidence

All screenshots come from the running product with the real `model-comparison` route, the real
Test API, and the real Test database. The two compared meshes are the repository dental sample
`frontend/public/models/bodyParts3D-teeth.stl` and a **synthetic translated copy** of that file
(+0.35 coordinate units on X, attributes untouched). This is disclosed on purpose: the surface
is a real 39,728-triangle mesh, while the change is a controlled translation used to verify the
sampled distance display. No dental model or comparison result was fabricated.

Environment: API `127.0.0.1:5199` (`DentalLabOs_Test`), web `127.0.0.1:5190`, Chrome, Playwright
desktop project 1280×800; mobile image 390×844. Tab screenshots wait for the 120 ms
color/border transition so the active tab and its content always match in the captured frame.

| # | File | Size | Language | Scenario | What it proves |
|---|---|---|---|---|---|
| 1 | `mc-setup-desktop-en.png` | 1280×800 | EN/LTR | Comparison setup before execution | Exact reference dropdown, exact target version and asset id, sync and difference-point controls, compatibility/limitation side panel, version chain list |
| 2 | `mc-overview-desktop-en.png` | 1280×800 | EN/LTR | Completed comparison overview | Real status `Completed`, SHA-256 identity, dual meshes, difference points, setup preserved, no fake metrics |
| 3 | `mc-dual-viewport-desktop-en.png` | 1280×800 | EN/LTR | Real dental mesh in both viewports | Both exact sources load and render; source labels and versions remain distinct; sampled difference points are visible on the target |
| 4 | `mc-geometry-desktop-en.png` | 1280×800 | EN/LTR | Geometry tab | Symmetric max 0.350, mean 0.183, RMS 0.212 coordinate units; directional mean/max; 1193 samples per direction; 3974/119184 difference points; no-registration/no-exact-Hausdorff notice |
| 5 | `mc-structure-desktop-en.png` | 1280×800 | EN/LTR | Structure tab | Real vertex/triangle/edge/component counts; localized metric labels; topology match called out separately from geometry |
| 6 | `mc-metadata-desktop-en.png` | 1280×800 | EN/LTR | Metadata tab | Only the real changed field (`fileName`) is listed; unchanged count is shown; no invented changes |
| 7 | `mc-revisions-desktop-en.png` | 1280×800 | EN/LTR | Revision lineage | Two existing MP13 revisions, change summaries, exact source versions, review-session status/title for revision 2, and design-workspace links |
| 8 | `mc-history-desktop-en.png` | 1280×800 | EN/LTR | Comparison history | Persisted comparison row with exact versions, files, signed-free sampled maximum and timestamp |
| 9 | `mc-persisted-reopen-desktop-en.png` | 1280×800 | EN/LTR | Reload and reopen historical result | Persistence survives reload; reopening shows the historical result without recalculating |
| 10 | `mc-unit-limitation-desktop-en.png` | 1280×800 | EN/LTR | Mixed unit contexts | `CompletedWithLimitations`; geometry unavailable with explicit “different unit contexts” reason; structure remains available; no converted/guessed millimetres |
| 11 | `mc-setup-desktop-fa.png` | 1280×800 | FA/RTL | Persian setup | RTL layout, mirrored controls, localized labels, stable LTR identifiers |
| 12 | `mc-dual-viewport-desktop-fa.png` | 1280×800 | FA/RTL | Persian completed comparison | Real meshes and measurements remain LTR/technical while surrounding UI is RTL; status and compatibility are localized; geometry is not mirrored |
| 13 | `mc-geometry-desktop-fa.png` | 1280×800 | FA/RTL | Persian geometry tab | Localized metric names, unit, coordinate space, alignment, unavailable reason, and heatmap legend; numeric values remain LTR |
| 14 | `mc-revisions-desktop-fa.png` | 1280×800 | FA/RTL | Persian revision lineage | Localized lineage and measurement-continuity labels, corrected RTL label/value order, RTL hierarchy |
| 15 | `mc-history-mobile-fa.png` | 390×844 | FA/RTL | Mobile review layout | Usable mobile stack: viewport, tabs wrap, history entry; no forced dual-desktop layout |
| 16 | `mc-assets-entry-en.png` | 1280×800 | EN/LTR | Assets entry point | “Model comparison” action is present beside Studio and Mesh intelligence |
| 17 | `mc-design-entry-en.png` | 1280×800 | EN/LTR | Restoration Design entry point | “Model comparison” action is integrated into the design canvas context for the selected asset |
| 18 | `mc-studio-entry-en.png` | 1280×800 | EN/LTR | Digital Studio entry point | Real loaded case model and a header “Model comparison” action for the exact active asset |
| 19 | `mc-revision-diff-desktop-en.png` | 1280×800 | EN/LTR | Structured revision comparison | Two same-design revisions with real objective/constraints/handoff values, changed/unchanged status, and no mutation of stored data |
| 20 | `mc-revision-diff-desktop-fa.png` | 1280×800 | FA/RTL | Persian structured revision diff | Localized field/status labels, RTL selector/table order, LTR technical values, same-design guard |

## Deliberate visual semantics

- Difference colours use blue → cyan → yellow. There is no red/green “pass/fail” palette.
- The legend states the range and the exact sample method; uncoloured areas are explicitly
  described as not sampled.
- Reference and target are identified by text labels and version chips, not by colour alone.
- Technical values, hashes, units, and asset ids use `dir="ltr"` inside RTL layouts.
- The geometry tab has one legend (the duplicate fixed legend is suppressed there); other tabs
  keep a compact persistent legend.
- The structured revision diff compares only persisted design text/source-version fields; it is
  not geometric registration, approval, or a clinical judgement. Review status is read-only.

## What these images do not prove

- They do not prove clinical accuracy, manufacturing fit, or production readiness.
- They do not prove registration correctness (no registration is implemented).
- They do not prove exact Hausdorff distance (the reported maximum is sampled).
- They do not prove unsupported formats can be compared.
- The controlled translation is synthetic test data and is labelled as such here.
