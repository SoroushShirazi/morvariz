# Batch87 — Remaining Risk Register

| # | Risk | Severity | Status |
|---|---|---|---|
| R1 | One transient full-suite failure (493/494) not reproduced on reruns (494/494) — unidentified flake (Batch86 pattern) | P2 | Recorded; capture with trx logging if it recurs |
| R2 | Hold enforcement is a single gate (export packages) — shipments/handoffs do not check holds | P2 | Deliberate minimal scope; human decision to extend |
| R3 | Preventive action not modeled (would duplicate CA rows) | P3 | Explicitly deferred, not faked |
| R4 | Metrics cap at 200 rows per source; large orgs see windowed, not census, figures | P2 | Caps + exclusions disclosed in every response |
| R5 | No technician ranking, no targets (refused by design) | P3 | Requires defensible model + explicit approval |
| R6 | FA/AR/DE copy unreviewed; EN verified only | P3 | EN mocked + real; structure ×4 |
| R7 | R-shell exit-animation stall (Batch81 R1, pre-existing) | P2 | Untouched |
| R8 | No hardware/vendor/DICOM/QR (carried, external) | P3 | External dependency |
