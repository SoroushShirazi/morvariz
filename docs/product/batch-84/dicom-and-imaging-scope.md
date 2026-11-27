# Batch84 — DICOM & Imaging Scope

Not implemented, deliberately. No imaging workflow exists in the
product; no DICOM storage, parsing, or viewer was added. Rationale:
adding DICOM without a use case would create privacy surface (PHI in
metadata) with zero benefit, and any interpretation feature would be a
clinical device claim. If a future batch demonstrates a real workflow
(scan-linked planning with consent + retention policy), the boundary is:
preserve source files, preserve study/series/instance identities, preview
without conversion, never diagnose. Status: Blocked (no use case).
