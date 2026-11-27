# 3D sample asset manifest — landing illustrative dentition

This file is the provenance record for the ONLY third-party 3D asset in the
product. It is referenced by `frontend/src/landing/bodyPartsArch.ts` and
`frontend/public/models/ATTRIBUTION.md`.

## Asset: human dentition (BodyParts3D, DBCLS)

- **Files (vendored, served locally — never hotlinked):**
  - `frontend/public/models/bodyParts3D-teeth.stl` (1,986,484 bytes)
  - `frontend/public/models/bodyParts3D-teeth.mapping.json` (triangle ranges → FDI)
  - `frontend/public/models/ATTRIBUTION.md` (human-readable credit)
- **Source:** `https://commons.wikimedia.org/wiki/File:BodyParts3D_Tooth.stl`
  (BodyParts3D, Database Center for Life Science, Japan).
- **Author:** Database Center for Life Science (DBCLS).
- **License:** Creative Commons Attribution-ShareAlike 2.1 Japan
  (`https://creativecommons.org/licenses/by-sa/2.1/jp/`).
  Commercial use is permitted; attribution + license link are rendered next to
  every display of the model (landing showcase + journey canvas).
- **Content:** 28 permanent teeth, FDI 11–17 / 21–27 / 31–37 / 41–47 (third
  molars absent), roots included. No gingiva, no bone, no segmentation
  metadata in the source.

## Verification performed (2026-10-24, numeric, from the vendored bytes)

- STL is binary; header count = 39,728 triangles; file size = 84 + 50 × count
  exactly; mapping ranges cover precisely 39,728 (no overlap, no overrun).
- Original download was 1,987,284 bytes; the vendored file is 800 bytes
  (16 triangles) smaller: 2 degenerate sub-millimetre shells excluded as noise.
- Per-tooth centroid analysis in viewer space (x = src.x, y = src.z, z = −src.y):
  upper arch centroid y ≈ +10.4 mm, lower ≈ −10.4 mm; midline pairs 11/21 and
  31/41 adjacent (8.5 mm / 5.1 mm); posterior spread ≈ 50 mm; anterior teeth at
  +z; max bilateral asymmetry 0.71 mm (natural scan asymmetry, not a mirror copy).
- **Correction applied:** the initial mapping labelled the lower jaw mirrored
  (31 at +x). Lower FDI labels 3x↔4x were swapped so +x = patient's left holds
  for both jaws (face-to-face convention, same as upper). Triangle ranges were
  not touched — only the 14 lower labels moved.

## Documented limitations (do NOT claim beyond these)

1. The shell → FDI mapping is a **positional derivation** (connected-component
   shells ordered along the arch), not source metadata and not a clinical
   segmentation. Labels are illustrative only.
2. The model is an **explicitly labelled sample**. It must never be presented
   as a patient scan and must never load in the authenticated Studio.
3. The authenticated Studio (`frontend/src/pages/Studio.tsx`) loads ONLY
   case-associated attachments (STL/OBJ/PLY via the authorized API), local
   files, or its own tiny bundled placeholder — verified by import graph
   (zero references to `landing/`).
4. CC-BY-SA-2.1-jp applies to the asset, not to the application's own code.
5. Units are millimetres as published; the viewer recenters the whole-body
   coordinate offset only (no scaling, no deformation).
