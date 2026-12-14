# Batch81 — Remaining Risk Register

| # | Risk | Severity | Status |
|---|---|---|---|
| R1 | Route exit-animation stall under headless SwiftShader (URL changes, outlet swap delayed) | P2 | Pre-existing shell behavior; needs real-browser repro before any change; tests assert destinations + use full loads where flaky |
| R2 | Vertex-sampled deviation misread as true surface | P2 | Mitigated (labeled, capped, gated); residual = user education |
| R3 | Units mistaken for millimetres | P2 | Mitigated (unconfirmed-unit copy, calibration flow, per-figure units) |
| R4 | Local-only models lost on refresh | P2 | Mitigated (banner + panel copy + corrective action) |
| R5 | No server workspaces / review states / fan-out | P3 | Documented human/business decisions |
| R6 | No physical-device or large-model verification | P3 | Stated limitation |
| R7 | `any` casts in tests only (`as unknown as`) for duck-typed geometry | P3 | Test-only; production code stays typed |
| R8 | Full 47-spec E2E gate not run | P3 | Scoped verification instead (all Studio-adjacent suites green) |
