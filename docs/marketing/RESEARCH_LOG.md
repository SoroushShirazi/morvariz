# Marketing Research Log

Rule: question → sources (URL + access date) → what it establishes / does not → decision. No fabricated visits. If a source was unreachable, that is recorded, not worked around by guessing.

## R-01 — Competitor viewer scoping (2026-10-24)

- Q: How do established dental vendors scope their web 3D viewers, and what may we honestly claim?
- Sources:
  - 3Shape support, “Low quality of Scans Previewed on Communicate Portal” (support.3shape.com, observed 2026-10-24): portal renders at 10% quality for speed; “not intended for clinical evaluation”; only confirms scans were sent.
  - 3Shape TRIOS manual, Analyze + Communicate chapters (acmerevival mirror of official manual, observed 2026-10-24): margin line, clearance color scale (mm), annotations, snapshots live in desktop CAD with Done-gated workflows; portal = view + comment + approve/reject.
  - exocad webview (exocad.com/our-products/exocad-webview, webview.dental, App Store listing, observed 2026-10-24): free viewer, open formats STL/OBJ/PLY (+wrl/off/xyz), transparency, flat/smooth shading toggle, ortho/perspective, vertex colors, password-protected scenes.
- Establishes: industry norm = viewer confirms/transmits, CAD analyzes/designs on desktop; review = rotate + comment + approve/reject with reason.
- Does NOT establish: any license to copy UI, text, or assets; any performance numbers for us.
- Decision: keep Studio as visualization/operations tool (no clinical/CAD claims); keep version-bound approve/reject; do NOT copy vendor UI/text/assets.

## R-02 — SEO structured data + guidance availability (2026-10-24)

- Q: Canonical guidance for SoftwareApplication/FAQPage markup and SEO starter rules.
- Attempted: https://developers.google.com/search/docs/appearance/structured-data/software-app and https://developers.google.com/search/docs/fundamentals/seo-starter-guide — both HTTP 403 to automated fetch on 2026-10-24 (bot-wall, same as 3dmodels.org/free3d).
- Establishes: nothing (unreachable). NOT treated as read.
- Decision: implement only long-stable schema.org vocabulary (SoftwareApplication: name, applicationCategory, operatingSystem; FAQPage mirroring visible Q&A verbatim), no offers/ratings/price/review markup, no canonical domain invented, no hreflang without locale URLs. Record this limitation; do not cite the unreachable guides as sources.

## R-03 — PLY vertex-color handling in three.js (2026-10-24)

- Q: Why did validated 0-255 PLY colors render black under vertexColors?
- Method: local inspection with the project's own three@0.186 PLYLoader (node script, synthetic fixture), then browser screenshots. No external source needed; behavior reproduced in-repo.
- Establishes: loader may hand back raw 0-255 values; mutating the returned typed array in place did not take effect in the render path; replacing the attribute with a fresh normalized Float32Array renders correctly (RGB triangle verified visually).
- Decision: normalize-and-replace at parse time in `Studio.tsx parseModel`; keep `vertexColors` conditional on attribute presence. No three.js upgrade, no new dependency.

## R-04 — Category language (ongoing)

- Dental-lab buyer terms (case intake, preflight, chairside vs lab-side, remake/rework, shade, FCC/logbook analogues) taken from the repo's own domain language (entities, validators, preflight codes), not from competitor copy. Competitor sites used only for scoping (R-01), never for wording.

## R-05 — Vendor role separation: viewer vs CAD engine (observed 2026-10-24)

- Q: What does a real dental CAD product contain that a case-management 3D viewer
  does not? Needed for the corrective prompt's viewer-vs-CAD verdict (§6.3).
- Sources (official pages, observed 2026-10-24):
  - 3Shape Dental System (3shape.com/en/software/dental-system): dedicated CAD
    design software with named indication packages (crown & bridge, dentures,
    implant bars...), virtual articulator, Model Builder, Smile Design, sold
    via partner network (quote/demo), AI Automate proposals as paid add-on.
  - 3Shape lab solutions (3shape.com/en/lab-solutions): LMS (case/file/task
    management) is a SEPARATE product from Dental System (CAD).
  - Medit Link (support.medit.com, official help center): role-separated
    clinic/lab accounts; Case Box/Work Box status filters; Case Talk web
    viewer (no install) with annotations + comments + replies; tooth-labeling
    system switcher; export STL/OBJ/PLY minus patient info; App (scan/order/
    CAD-link) vs Web (view/comment/share) split.
  - exocad webview (exocad.com, 2026-10-24): free viewer, open formats,
    transparency, flat/smooth shading, ortho/perspective (recorded earlier).
- Establishes: (1) industry vendors ship case-management and CAD as distinct
  products; (2) web viewers = view/comment/share, never design/author;
  (3) a real CAD engine = indications + articulator + model builder +
  manufacturing export + licensed seats.
- Does NOT establish: any license/price usable by us; feature parity targets.
- Decision: Morvariz Studio is a REVIEW workspace (case-aware loading,
  real mesh parsing, orbit/zoom/presets, measurement with server recompute,
  version-bound approvals). It has no geometry authoring, margin editing,
  insertion axis, contact/clearance computation, thickness rules, tooth
  library, or manufacturing export. Recorded as FINAL verdict in
  WORKFLOW_MATRIX.md cross-cutting table and asserted in copy (faq3A,
  sc3Body) + never implied by any control.
