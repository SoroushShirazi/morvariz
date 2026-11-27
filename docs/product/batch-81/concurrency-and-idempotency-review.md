# Batch81 — Concurrency & Idempotency Review

Inspected (source), not load-tested (stated limitation):

- Measurement POST: no idempotency key. Double-click is blocked by the
  `saving` busy flag; a deliberate double submit creates two rows.
  Verdict: acceptable — no duplicate-creation *contract* exists, the UI
  guards the accidental path, and rows are explicitly user-authored
  facts (not ledger entries). Documented, not changed.
- Review note POST: same shape (busy guard, no key). Same verdict.
- Bulk ops (collections/visibility): single `pushHistory` + sequential
  `updateModel` calls in one handler — atomic from the user's
  perspective; no interleaving within a tick.
- Alignment apply: idempotent by construction (absolute
  position/quaternion overwrite); repeated apply converges, never
  compounds. Reset restores the exact pre-pose.
- Deviation compute: read-only over loaded buffers; safe to repeat.
- File upload races: server guards (identical-SHA reject + bytes
  cleanup; successor-chain reject; concurrency-conflict cleanup) —
  covered by existing suites.
- Outbox/notification: Studio adds no producers and no fan-out, so no
  duplicate-notification surface exists. Case-note path has no
  notification at all (review-workflow.md).
- No RowVersion on measurements (append/delete-only design) — no
  lost-update hazard by construction.

No concurrency defects found. No changes made (correctly — inventing
idempotency keys without a domain contract would be speculative).
