# Batch80 — Remaining Risk Register

| # | Risk | Severity | Status / Mitigation |
|---|---|---|---|
| R1 | Shell exit-animation stall under headless SwiftShader (URL changes, outlet swap delayed/stuck); unknown on real GPUs | P2 | Documented; no shell change (needs design approval + real-browser repro). Tests assert destinations via href + full loads where flaky. |
| R2 | Vertex-sampled deviation misread as true surface distance | P1 | Mitigated: labeled approximation, caps disclosed, alignment-gated UI copy, no thresholds. Residual: user education. |
| R3 | Model units mistaken for millimetres | P1 | Mitigated: unconfirmed-unit copy everywhere; scale wizard; measurements carry unit context. Residual: none in code paths. |
| R4 | Local-only models lost on refresh while annotations persist | P2 | Mitigated: explicit banner + panel notice + corrective action (link the case asset). |
| R5 | Contour/profile measurement absent | P3 | Blocked with reason; no fake substitute shipped. |
| R6 | No physical-device or large-model verification | P3 | Stated limitation; synthetic 20k-tri evidence only. |
| R7 | Review notes have no fan-out; decisions have no workflow | P3 | Intentional (no invented lifecycle); documented in review-workflow.md. |
| R8 | Stale-Bearer login 401 confusing in tests | P4 | Test-only; product behavior correct. Documented. |
