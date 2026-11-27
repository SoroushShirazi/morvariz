# Batch85 — Remaining Risk Register

| # | Risk | Severity | Status |
|---|---|---|---|
| R1 | `M78` adds 6 tables + 14 indexes; large-org list endpoints are capped (50/25) but unpaginated beyond the cap | P2 | Bounded by design; cursor pagination if a customer hits caps |
| R2 | `KnowledgeProduct`↔inventory mapping is associative only — no sync if the item is renamed/retired (label resolves to "?" rather than failing) | P3 | Deliberate (display link, never identity merge) |
| R3 | Restricted-doc check is `manage ∨ verify ∨ approve`; a future least-privilege model may need a dedicated reader role | P3 | Documented; current rule tested |
| R4 | Steps replacement is clear+add in one `SaveChanges` — concurrent editors last-write-win at the set level (RowVersion on doc does not cover steps) | P2 | Same posture as prior batches; no concurrent test |
| R5 | No training-acknowledgment records; reading a procedure proves nothing about competency | P2 | Explicitly not built (HR-adjacent); human decision |
| R6 | No vendor SDKs, no DICOM use case, no QR hardware (carried from Batch84) | P3 | External dependency / hardware required |
| R7 | FA/AR/DE copy unreviewed; EN verified only | P3 | EN mocked + real; structure ×4 |
| R8 | R-shell exit-animation stall (Batch81 R1, pre-existing) | P2 | Untouched |
