# Reference specification — https://3dmodels.org/s/5e1273/ (exact supplied reference)

Status: page NOT directly inspectable from this environment (HTTP 403 to
automated fetch, same bot-wall as the catalog pages). No paywall bypass, no
scraping, no download attempted. Findings below come from indexed mirrors of
the same catalog and carry explicit confidence labels. Nothing inferred is
presented as verified.

## Reference identity

- Supplied URL: `https://3dmodels.org/s/5e1273/` (`/s/` = catalog share link).
- Final resolved URL: Unknown (redirect target unobservable — 403).
- Most probable product (converging evidence, NOT confirmed): “Human Teeth”,
  catalog ID `h3dA215327`, `https://3dmodels.org/3d-models/human-teeth/`.
  Why: the only full-dentition “Human Teeth” product in that catalog; price
  $39–40, rating 5.00/5 (4 votes), “360-view — drag to rotate”, author
  3DModels.org. The `/s/` id cannot be mapped to a product id without resolving
  the redirect, so this remains `Inferred`, not fact.
- Related-but-different products explicitly NOT substituted: Human Mouth,
  Tooth Molars, Human Teeth Molars, Realistic Mouth Teeth, Dental Implant,
  Single Tooth Implant (catalog lists them as separate products).
- Inspection limitations: product page, preview images, embedded 360 viewer
  and downloadable file all unobservable from here. No authentication or
  payment was available or used.

## Reported product data (ReportedByProductPage, via indexed mirrors)

- Price ~$39–40, “In stock”; license selector: Standard / Extended ($60) /
  AI ($120). For the exact reference link, license status is Unknown.
- Geometry: Polygonal, 21,820 polygons / 21,884 vertices.
- Materials: yes. Textured: yes (4K texture claimed). UV mapped: yes.
- Renders “with V-Ray plugin (lighting and environment NOT included)”.
- Formats listed: .3ds, .max (many variants), .dxf/.dwg, .fbx, .blend, .c4d,
  .dae, .duf, .aep, .glb, .gltf, .bip, .lwo, .mxs, .mb, .psd, .3dm, .skp, .xsi,
  .stl, .usd, .usdz, .obj. Which of these ship with THIS product is
  Unknown (catalog advertises the union across products).
- Mesh grouping / separate teeth / jaws / gingiva: Unknown (single textured
  mesh suggested by “21,820 polygons” total, but segmentation unproven).

## Observed viewer behavior (ObservedInReferenceImages / Inferred)

- The catalog offers a “360-view — drag to rotate” embedded viewer
  (ObservedInReferenceImages on sibling product pages of the same catalog).
- Presumed: orbit by drag; zoom/presets/selection grips NOT observed for this
  product — Unknown. No interaction is reproduced on assumption.

## Confidence ledger

- Product-title match to h3dA215327: Inferred.
- Price/format/spec numbers above: ReportedByProductPage.
- 360-viewer drag-rotate pattern: ObservedInReferenceImages (sibling pages).
- Anything about the actual mesh hierarchy, teeth separation, materials in
  the downloadable file: Unknown.

## Decision (evidence-based, per asset-selection rule)

- The reference file is NotAcquired (paid + login + no payment facility) and
  its web-bundle license is LicensePending with a known risk: 3DModels
  Commercial License §3.5/§3.9 requires the product be inseparable from the
  project with no end-user model export — a web viewer serving a downloadable
  GLB arguably violates it (recorded in docs/3d-assets/asset-manifest.md).
- Integrated instead: BodyParts3D dentition (CC-BY-SA-2.1-jp, free, verified
  file inspected: 28 shells, roots, no gingiva — Class B). This is documented
  as the closest VERIFIED candidate, not as the reference product.
- Replaceable architecture: `frontend/src/landing/bodyPartsArch.ts` isolates
  STL fetch → slice → transform → mesh. If the reference file is ever acquired
  with clarified web rights, it drops into the same loader path (GLB would
  need the GLTFLoader addition, currently honestly unclaimed).
- Visual comparison against the reference: BLOCKED (no observable reference
  views from here). Comparison was performed instead against anatomical
  plausibility criteria with real screenshots (iso/front/left/right/top/occlusal,
  jaw isolation, mobile, journey marker, RTL) — see TEST_EVIDENCE 2026-10-24.
