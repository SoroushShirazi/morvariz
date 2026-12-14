# Selected Improvements (Limited Selection — Evidence-Gated)

Verification performed in-batch: full build 0 errors; unit 77/77; arch 8/8; targeted integration selection 13/13 (Stabilization 3 + SecurityAssurance 6 + Scale 4); prior full-suite states (361, 365) unchanged by tree state (no `src/` changes since). Fresh-eyes review of carried P3/FUTURE items found no reproducible defect: theme copy already correct in UI strings, chunk warning is cosmetic, receipts already idempotent, `UserManager` ct is appearance-only, portal perm/AV/CSP/quotas are decision-gated by prior batches.

Selected for implementation: NONE. Every P1 candidate from the opportunity register fails the selection bar (verified problem + existing-surface extension + no new decisions + testable criteria): each either lacks user evidence or requires an unresolved decision. Implementing any of them would be speculative feature work, explicitly forbidden by this batch's scope.

This is a legitimate outcome, not an omission: the batch's job is to resist feature expansion without evidence (Batch 53 and 54 reached the same documented conclusion for code changes). The roadmap carries the gated items; the governance process (§15) keeps the bar for future selection.
