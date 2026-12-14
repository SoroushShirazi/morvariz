# Batch77 — Receiving & Reconciliation (Track 5 + Track 12)

## Receiving (Track 5): verified and preserved

Inspection of `ProcurementService` + order detail UI confirmed:

- Ordered / received / remaining per line are displayed from domain records.
- `match-receipt` links an existing receipt movement to a line (link table
  with UQ on movement); it never posts stock — receipts enter stock only via
  the inventory receipt path, so double-counting is impossible.
- Over-receipt is rejected server-side; re-match is idempotent.
- Receiving history is traceable: match dialog candidate lists show actual
  receipt movements (quantity · reference · timestamp).

Batch77 adds no second receiving ledger and no fake partial-receiving UI —
partial receiving is already honestly represented by per-line remaining
quantities (Feature: reused, verified). The request→order deep link
(Track 4) shortens the receiving workflow (find the order from the request).

## Stock count / reconciliation (Track 12): documented boundary

Inspection found no stock-count or adjustment-approval domain model:
`Adjust` movements exist but there is no count list, no count status, no
variance approval, and no count→movement posting rule. Per the batch rules
("do not create an unsafe shortcut; do not edit balances directly"), Batch77
builds no stock-count UI.

**Requires business decisions** (see
`known-limitations-and-business-decisions.md`): count workflow states,
who may approve variances, and whether adjustments post as `Adjust`
movements with reason codes.

## Data integrity rules honored throughout

- Append-only movement ledger; no history edits or deletes anywhere.
- No manual balance edits; no direct stock writes from the frontend.
- OpKey idempotency + RowVersion concurrency untouched.
- Suspended-org write blocks and blind-404s untouched (verified by the
  full backend suite: 421 integration tests green).
