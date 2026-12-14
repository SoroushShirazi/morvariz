# Visual Evidence (MP11)

`docs/product/digital-dental-workbench/evidence/` — real app, Test stack, seeded orgs, synthetic 800-triangle calibration grid (never patient data), light theme.

| File | Route / setup | Proves |
|---|---|---|
| `wb-loaded-desktop-en.png` | /studio?caseId&assetId 1440×900 EN | case context bar (C-2026-0001 · Draft · WB ref + Back to case), fitted rendered grid + grid floor, Models panel (name, case file, STL, 39.1 KB, single merged mesh), camera presets with active dot |
| `wb-inspector-desktop-en.png` | same, tools scrolled | render mode/material/opacity/collection/scan-role controls |
| `wb-tablet-landscape-en.png` | 1180×820 EN | rail + adapted stage, no overflow |
| `wb-mobile-en.png` | 390×844 EN | stacked stage, contained preset strip, bottom nav |
| `wb-mobile-fa.png` | 390×844 FA | RTL mirror, localized presets + case bar, rendered mesh, no overflow |
| `wb-desktop-de.png` | 1440×900 DE | German workbench, long compounds unclipped |
| `wb-unsupported-en.png` | txt asset 1440×900 EN | "note.txt is not a 3D model (supported: STL, OBJ, PLY, GLB, glTF)" — no canvas, panels intact, no fake preview |

Inspected: viewer emphasis (stage dominates), hierarchy (case → asset → model → revision), honest states, no clipped text, no page overflow (asserted in tests), dark stage by design. Not captured: AR (FA covers the RTL path); tablet portrait (landscape + mobile bound it).
