# Workflow Improvement Roadmap (Evidence-Gated Batches)

## A. Core business correctness
None required (no P0/P1). Guard: Batch 57 note-guard proved the value of method-level re-audits; repeat the suspension-guard sweep pattern for any future writes.

## B. Case and production workflow completion
G-02 (portal 200-cap metrics): small batch (S) — per-status pageSize=1 totals following the HomePage pattern, or an explicit "first 200" note. Acceptance: metrics equal server totals for a >200-case fixture. No backend changes needed.

## C. Quality-control and rework
No work required. Idempotency + history preservation verified.

## D. Portal and customer workflows
G-01 comment fix + G-03 discoverability/CSV-guard/link target (S, frontend-only, i18n-neutral). Acceptance: existing Portal/DentistPortal suites green.

## E. Inventory and procurement integration
No work required. Ledger/match/idempotency verified incl. concurrent over-allocation test.

## F. User experience and operational usability
Batch 55/56 + UX-program items as queued (no new items from this batch).

## G. SaaS and advanced capabilities
No work approved. All entries remain DECISION REQUIRED with owners pending (commercial model, providers, automation engine, AI product surface, cross-org analytics).

Complexity is S across the actionable items; none justifies a dedicated batch alone — bundle B+D with the next frontend-touched batch that has browser verification available. No deadlines or commercial assumptions attached.
