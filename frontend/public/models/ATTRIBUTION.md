# Third-party 3D asset attribution

## bodyParts3D-teeth.stl (+ .mapping.json)

- **What:** human dentition, 28 permanent teeth (FDI 11–17, 21–27, 31–37, 41–47;
  third molars absent), roots included, no gingiva or bone.
- **Source:** `https://commons.wikimedia.org/wiki/File:BodyParts3D_Tooth.stl`
  (BodyParts3D, Database Center for Life Science (DBCLS)).
- **Author:** Database Center for Life Science (DBCLS).
- **License:** Creative Commons Attribution-ShareAlike 2.1 Japan
  (`https://creativecommons.org/licenses/by-sa/2.1/jp/`).
- **Changes made:** triangles are byte-identical to the published file and have
  only been reordered/grouped by tooth; 2 degenerate shells (<50 triangles,
  sub-millimetre specks) were excluded as noise. The mapping from shells to FDI
  numbers is a documented positional derivation (see
  `docs/3d-assets/asset-manifest.md`), not source metadata, and the model is
  used only as an explicitly labelled illustrative sample — never as patient
  data and never as a clinical segmentation.
- **Attribution requirement:** credit DBCLS/BodyParts3D and link the license
  wherever the model is displayed (the landing showcase renders this credit).
- **Units:** millimetres, as published. Viewer recenters the whole-body
  coordinate offset; geometry is otherwise unscaled and unmodified.
