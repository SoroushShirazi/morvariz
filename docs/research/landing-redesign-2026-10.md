# Landing redesign research — 2026-10-24

Accessed via web search/fetch on 2026-10-24. No competitor assets, text, or
identity copied; used only to confirm the review-vs-CAD boundary and honest
marketing language.

## 1. exocad DentalCAD — https://exocad.com/our-products/dentalcad
- Facts: open-platform lab CAD; core version + add-on modules (Implant, Bar,
  Model Creator, Bite Splint, PartialCAD, Full Denture, Virtual Articulator,
  TruSmile, Smile Creator); wizard + expert modes; perpetual or Flex license
  via partners. Latest release line: DentalCAD 3.3 Chemnitz (AI multi-unit).
- Why it matters: confirms professional CAD = indications + articulator +
  libraries + manufacturing output. Morvariz has none of these; the
  landing keeps "review-only, no CAD authoring" (faq3A) and lists CAD/CAM
  connectors as Planned, not Available.

## 2. Medit Link / Case Talk — https://support.medit.com/hc/en-us/articles/360033086012--Case-Talk
- Facts: Case Talk shares case files via expiring links (up to 90 days, PIN
  option), web-viewer 3D, annotations/comments, download permission flags.
- Why it matters: reference model for honest collaboration claims. DentalLab
  OS has no dentist portal or share-links; faq4A states collaboration = org
  roles + history, portal on roadmap. No share-link UI invented.

## 3. 3Shape — https://www.3shape.com/ (search-level, not deep-linked)
- Facts: vendor suite spans scanners + CAD + planning; license-gated.
- Why it matters: same conclusion as exocad — CAD is a licensed engine, not a
  viewer feature. Supports the BLOCKED status for margin/occlusion/thickness
  tooling in the CAD-gap analysis.

## 4. W3C WCAG 2.2 — https://www.w3.org/TR/WCAG22/
- Applied: native buttons/tabs, aria-expanded/selected, focus-visible rings,
  focus return on dialogs (journey expand), 44px touch targets, reduced-motion
  single-frame 3D, text equivalents for canvas content.

## 5. Google Search Central / Core Web Vitals
- Applied: title/description from visible copy, single relative og:image,
  SoftwareApplication WITHOUT offers/ratings/prices, FAQPage mirroring visible
  FAQ buttons; lazy three.js chunks; layout space reserved for stages.

## 6. three.js docs — https://threejs.org/docs/
- Applied: single WebGL renderer per live viewer, ResizeObserver sizing,
  IntersectionObserver pause, disposal on unmount, DPR clamp 2,
  renderer.localClippingEnabled for the visual-only section plane.

## Status
- VERIFIED_LIVE: STL/OBJ/PLY parse + stats + presets + picking + measurement +
  version chain (code + M10 tests + E2E).
- PLANNED: GLB, CAD/CAM connectors, dentist portal, spatial annotations.
- No fake CAD, AI diagnosis, integrations, metrics, or testimonials claimed.
