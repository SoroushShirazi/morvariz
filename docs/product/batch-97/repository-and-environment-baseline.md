# Repository & Environment Baseline (Batch97)

- HEAD `bacb410` (detached), tree dirty by design: 176 modified tracked + 256 untracked (432 entries; prior batches 84–96 preserved, + UX-closure edits + batch97 spec).
- No commits/pushes/resets/clean/restore/checkout/stash/rebase. No user files removed; `docs/product/batch-*` intact.
- Processes/ports at start: foreign vite `:5173` (17168, untouched); own leftovers `:5190` (21280), `:5290` (17016) verified as this worktree via command line and reused/reaped by PID only.
- Stacks used: mock `:5199` (Test) + `:5190`; isolated E2E `:5299` (Test_E2E, pid-verified) + `:5290`. No other worktree process touched.
- DB targets: Dev read-only (never connected for writes); Test/Test_E2E only; scratch pair `B95_Scratch_A/B` preserved; no drops/recreates; `has-pending-model-changes` → clean.
- Duration: single continuous session (audit → gates → live E2E → docs).
