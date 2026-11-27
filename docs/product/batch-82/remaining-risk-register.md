# Batch82 — Remaining Risk Register

| # | Risk | Severity | Status |
|---|---|---|---|
| R1 | Parallel duplicate POST race relies on unique index (correct) but no parallel-race test proves the 409 path concurrently | P2 | Accepted: index is the enforcement; sequential test proves mapping |
| R2 | Handoffs with `TaskId=null` (incoming) have no owner → could accumulate unnoticed | P2 | Mitigated (per-case list); workbench bucket deferred to human decision |
| R3 | No newer-version badge on production tasks (data rule documented, UI not built) | P3 | Future work, explicitly not faked |
| R4 | Preflight→POST TOCTOU beyond the unique-index slot (e.g., asset unlinked between check and create) | P3 | Mitigated: create re-validates everything server-side; preflight is advisory by design |
| R5 | R-shell exit-animation stall (Batch81 R1) still pre-existing | P2 | Untouched, needs real-browser repro |
| R6 | No physical-device pass for the handoff panel | P3 | Standard touch targets (36–44px) reused; not device-tested |
| R7 | `taskRows` shape normalization hides future API shape changes | P3 | Deliberate robustness; type-level drift visible in tsc, not silent |
