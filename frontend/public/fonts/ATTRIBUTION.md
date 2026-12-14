# Bundled UI fonts — provenance and weights

All files in this directory are SIL Open Font License (OFL) webfonts served
locally (no remote fetch at runtime). Sourced 2026-10-26 from Fontsource CDN
(`cdn.jsdelivr.net/npm/@fontsource/...`, which redistributes the upstream OFL
releases):

- Vazirmatn 400/500/700, arabic + latin subsets
  (`@fontsource/vazirmatn`) — Persian UI + headings.
- Noto Sans Arabic 400/700, arabic + latin subsets
  (`@fontsource/noto-sans-arabic`) — Arabic UI.
- Inter 400/600/700, latin (`@fontsource/inter`) — English/German UI.
- Manrope 400/500/600/700/800, latin (`@fontsource/manrope`) — marketing
  surface incl. the 800 display face.

Why this file exists: before 2026-10-26 every 500/700 file was a byte-copy
of the 400 file (identical SHA-256), so bold Persian/Arabic/Latin headings
could not render true bold. All weights were replaced with genuine
per-weight files (hashes verified distinct per family/weight).

Unused: `Manrope-latin-ext-*` remain on disk but are not referenced by
`src/index.css`; kept to avoid breaking any external reference.
