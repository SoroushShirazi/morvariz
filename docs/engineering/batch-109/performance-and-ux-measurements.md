# Performance & UX Measurements (Batch109)

Baselines on this machine (Demo stack, seeded DB, Chromium headless-ish, 1440px):
- Dashboard first paint with data: <3.5s cold nav in E2E (spec timeouts 15–20s never hit in green runs).
- Cases list (8 rows + filters): <2.5s. Studio with 1.9MB STL: model visible <4s after Load click (parse + fit client-side).
- Full mocked suite: 3.9 min (102 tests). Real shell trio: ~50s. Dashboard trio: ~1.7 min. No test retries needed in final runs.

No invented targets; no optimization performed (no slow path found: lists are paged ≤200, geometry is GPU-resident, no N+1 observed in seeded flows). No skeleton-spinners masking slowness; no fidelity reductions. Memory: single-model scenes; multi-model compare reuses geometry (no duplication per pane).
