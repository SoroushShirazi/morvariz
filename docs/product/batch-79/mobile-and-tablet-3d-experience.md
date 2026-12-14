# Batch79 — Mobile & Tablet 3D Experience

Built on Batch76 patterns (verified, not restyled):

- All new panels live in the existing collapsible side drawer
  (`#studio-tools`, 44px targets, wrapping flex rows, scroll regions).
- Canvas keeps `touchAction:none` + DPR cap (1.5x coarse) + RAF suspend;
  hover probe is pointer-type agnostic (touch tap = click path, hover
  simply never fires — no broken state).
- Three-view stacks (`grid-cols-1 md:grid-cols-2 xl:grid-cols-3`).
- Queue/provenance/layers lists are compact cards, readable at 360px.
- New dialogs are inline panels (no oversized modals); numeric inputs
  keep 36–44px targets.

Verification: mocked specs run desktop-1280 (system Chrome); mobile
matrix via existing responsive76 + manual viewport checks at 390×844
(report layout only — no physical device; stated honestly in test
results). No gesture regressions (orbit/pinch intact — suite green).
