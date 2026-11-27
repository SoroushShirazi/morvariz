# Competitive viewer research — 3D dental collaboration UX (observed 2026-10-24)

Question: how do established dental vendors scope their web/scan viewers, and what
does that imply for Morvariz Studio claims and IA?

## Sources (official first)

- 3Shape support: “Low quality of Scans Previewed on Communicate Portal”
  (support.3shape.com, updated 2026-03-20, observed 2026-10-24):
  portal shows 3D models at 10% quality for fast loading; “The portal’s 3D view
  is not intended for clinical evaluation”; it exists only to confirm scans
  were sent correctly and does not alter original scan quality.
- 3Shape TRIOS manual (acmerevival mirror of official manual, observed 2026-10-24):
  Analyze tools (margin line, clearance color scale in mm, annotations, snapshots,
  post-processing) live in desktop CAD, with explicit Done-gated workflows —
  not in the web portal. Communicate review flow = rotate model → read comments
  → approve, or reject with comment.
- 3Shape Dx UI pattern (support.3shape.com UI guide, observed 2026-10-24):
  workflow bar (top), left function tabs (Diagnose/Analyze/Present), right
  visualization tools (texture toggle, trim gingiva, occlusal/buccal/lingual
  views, show/hide upper/lower jaws), timeline (bottom), central 3D view.
- Dents-Soft Communicate guide (third party, observed 2026-10-24): portal is a
  communication tool, not design software; cannot edit scans or design
  restorations; mobile approval/reject with comment exists.

## Decisions for Morvariz (with rationale)

1. KEEP the honesty boundary: Studio is a case-visualization/operations tool,
   not clinical CAD. Industry precedent (3Shape's own statement) supports
   stating viewer limits plainly. Do NOT add occlusion/contact/“clinical”
   analysis without a validated pipeline (prompt §12/§5.5).
2. Our existing review flow (design approval + revision request with version
   pinning + comment) already matches the Communicate approve/reject-with-comment
   pattern — no workflow invention needed; keep enforcing version binding.
3. IA reference only: Dx's left-tabs/right-tools/center-canvas layout is a sane
   model for a future Studio IA pass, but NO rebuild now (running gates + risk;
   current Studio IA is functional and tested).
4. Do NOT copy: 10% decimation preview (we render full parsed geometry with
   honest load behavior), TRIOS Analyze tools (require desktop CAD pipelines
   we do not have), AI diagnostics (blocked: no provider/consent).
5. Predictions/ETAs/probabilities: same rule as our G03 stance — rule-based
   reasons only, no invented percentages.

## Validity scope

Applies to web-viewer scoping and review-workflow shape. Vendor UIs change;
re-check before any IA rebuild. No patient data involved in this research.
