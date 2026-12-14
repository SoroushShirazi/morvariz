# Batch84 — Remaining Risk Register

| # | Risk | Severity | Status |
|---|---|---|---|
| R1 | `M77` backfills `NumberingSystem='FDI'` for historic rows — correct today (FDI-only intake), but a future system must migrate, not reinterpret | P3 | Documented default; validation still FDI-only |
| R2 | `ProsthesisGroupId` is an opaque Guid with no group entity — grouping is associative only, no group-level lifecycle | P3 | Deliberate (no invented group aggregate) |
| R3 | Observations reference (free text) is not a tolerance table — misuse as acceptance criteria is a human-process risk | P2 | UI + docs state evaluation-only; criteria remain human-defined |
| R4 | Equipment calibration dates are recorded-only; nothing blocks using uncalibrated equipment | P2 | Explicit non-enforcement (Batch82 OQ pattern); needs human calibration SOP |
| R5 | No vendor CAD/CAM integration, no DICOM, no QR labels | P3 | External dependency / hardware required; documented blockers |
| R6 | R-shell exit-animation stall (Batch81 R1) | P2 | Untouched, pre-existing |
| R7 | FA/AR/DE copy unreviewed; no device pass | P3 | EN verified only |
| R8 | Parallel-race proof for operations/observations (unique paths covered by RowVersion; no concurrent test) | P2 | Same posture as prior batches |
