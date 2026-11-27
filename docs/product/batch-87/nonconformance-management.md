# Batch87 — Nonconformance Management (implemented)

`Nonconformance` grounds in a FAILED inspection (generic labels
refused at the service boundary). Record: case + inspection +
optional task/operation/equipment/material-movement refs (all
validated same-case/org), org-vocabulary category (free text, never
a clinical conclusion), title/description, case-linked evidence,
reporter/owner, idempotency key (replays return the original row),
linear status Open → UnderInvestigation → ActionRequired → InRework
→ AwaitingVerification → Resolved → Closed.

Guards with teeth: jumps/skips rejected; rework link requires the
exact rework task created from the grounding inspection; InRework
requires the link; AwaitingVerification requires completed rework;
Resolved requires a passing reinspection after the rework plus an
explicit note; resolve/close require `quality.override`, everything
else `quality.inspect`. Every transition records actor + audit +
case history; rows are never deleted, never rewritten.
